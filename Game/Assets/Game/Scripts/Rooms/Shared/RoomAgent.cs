using System;
using System.Collections.Generic;
using BirimizKovulacak.Core;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>What a bot's body knows each frame (filled by the host for its own bots, by the -bot client for itself).</summary>
    public sealed class RoomAgentInput
    {
        public SharedRoom Room;
        public RoomState State;
        public LineView View;
        public LineBot Bot;
        public int Slot;
        /// <summary>The roommates (me included) and where they stand now.</summary>
        public readonly List<int> Members = new List<int>();
        public Func<int, RoomPose?> PoseOf;
        /// <summary>A command to the host (pick up / put down / throw / use).</summary>
        public Action<byte, int, Vector3, float, float> Command;
        /// <summary>Engine clock (the bot's decisions) and frame time.</summary>
        public double Now;
        public float Dt;
        public bool Watched, OnCamera;
    }

    /// <summary>
    /// A bot's body in a shared room (docs/V6_SHARED_ROOMS.md): it walks around furniture (grid paths), takes a lock with a
    /// roommate, fetches a bundle from the vault, carries it to the counting machine, stops for a pocket when its
    /// <see cref="LineBot"/> says so (a Greedy one first finds a corner nobody — and no camera — looks at, may turn the safe
    /// camera to the wall or ring the bell to pull eyes away), goes and looks at the monitor (Honest), writes on the board
    /// or erases a name, turns its head to a noise, and plays with the toys when there is nothing to do (the hoop, the
    /// water cooler, the chairs, the bell, coffee). The engine verbs stay the bot's own; this only moves the body, says
    /// the body's lines (the vault, a heavy bundle, a throw, the camera, coffee, a nice throw) and sends room commands.
    /// </summary>
    public sealed partial class RoomAgent
    {
        public RoomPose Pose;
        int _key = int.MinValue;
        readonly List<Vector2> _path = new List<Vector2>();
        Vector2 _goal = new Vector2(float.NaN, float.NaN);
        float _repath, _cmdNext, _sayUntil, _lookUntil, _actUntil, _activityUntil, _waitSince = -1f, _stuckT, _lockWait = -1f, _lockPickUntil;
        int _say = -1, _activity = -1, _activityStep, _targetItem = -1, _myIndex, _lockPick;
        byte _act, _actTarget;
        Vector3 _lookAt;
        bool _camPlan, _camDone, _distractPlan, _distractDone, _saidVault, _saidCamera, _fixCamera, _pickedOnce;
        float _clock;
        System.Random _rng = new System.Random(1);

        public void Reset() { _key = int.MinValue; _path.Clear(); }

        /// <summary>Walking speed with a bundle in the hands (the same factor as a player's, RoomsPresenter.WalkShared).</summary>
        public const float CarrySlow = 0.9f;
        /// <summary>Longest wait (s) for an unwatched moment with a bundle in the hands before a thief carries it on.</summary>
        public const float QuietWait = 4f;

        double Coin(int salt) { return new System.Random(_key * 7919 + salt * 104729 + 17).NextDouble(); }

        void Say(int line, float seconds = 2.6f) { _say = line; _sayUntil = _clock + seconds; }

        /// <summary>A noise in the room: the bot may turn to look (Honest often, Greedy seldom).</summary>
        public void Hear(RoomFx fx, int me, LineBotPolicy policy)
        {
            if (fx.Actor == me) return;
            float dist = new Vector2(fx.Pos.x - Pose.X, fx.Pos.z - Pose.Z).magnitude;
            if (dist > fx.Loudness * RoomFx.HearRange) return;
            if (fx.Kind == RoomNoise.Snip) HearSnip(fx);
            double p = policy == LineBotPolicy.Honest ? 0.8 : policy == LineBotPolicy.Greedy ? 0.4 : 0.6;
            if (_rng.NextDouble() > p) return;
            _lookAt = fx.Pos;
            _lookUntil = _clock + 1.2f;
            if (fx.Kind == RoomNoise.Swish && _rng.NextDouble() < 0.5) Say(LineBot.SayNiceThrow);
        }

        public void Tick(RoomAgentInput c)
        {
            var room = c.Room;
            var v = c.View;
            var bot = c.Bot;
            if (room == null || v == null || v.Task == null || bot == null) return;
            _clock += c.Dt;
            var st = c.State ?? new RoomState();
            int key = v.WeekId * 100 + v.Task.Number * 10 + c.Slot;
            var sorted = new List<int>(c.Members);
            sorted.Sort();
            _myIndex = Mathf.Max(0, sorted.IndexOf(c.Slot));
            if (_key != key)
            {
                _key = key;
                _rng = new System.Random(key * 31 + 5);
                Vector2 spawn = room.Resolve(room.Spawn + new Vector2(-0.55f * _myIndex, 0.35f * (_myIndex % 2)));
                Pose = new RoomPose { X = spawn.x, Z = spawn.y, Yaw = room.SpawnYaw, Pitch = 6f, Say = -1, Carry = -1 };
                _path.Clear();
                _goal = new Vector2(float.NaN, float.NaN);
                _camDone = _distractDone = _saidVault = _saidCamera = _pickedOnce = false;
                _lockWait = -1f;
                _lockPick = 0;
                _lockPickUntil = 0f;
                _camPlan = bot.Policy == LineBotPolicy.Greedy ? Coin(1) < 0.6 : bot.Policy == LineBotPolicy.Mixed && bot.CountCameraWary(v) && Coin(1) < 0.3;
                _distractPlan = bot.Policy != LineBotPolicy.Honest && Coin(2) < 0.45;
                _fixCamera = bot.Policy == LineBotPolicy.Honest && Coin(3) < 0.6;
                _activity = -1;
                _activityUntil = 0f;
                _targetItem = -1;
                ResetClient();
                ResetDark();
            }
            _act = RoomActs.None;
            _walk = 1f;
            _actTarget = 0;
            bool watch = false;
            Vector3? face = null;
            Vector2? goal = null;
            float speed = 1.75f;
            var carried = st.CarriedBy(c.Slot);
            bool play = v.Phase == LinePhase.TaskPlay;
            if (room.Kind == SharedRoom.KindVault) Kasa(c, st, carried, play, ref goal, ref face, ref watch);
            else if (room.Kind == SharedRoom.KindClient) Client(c, st, carried, play, ref goal, ref face);
            else Hall(c, st, carried, play, ref goal, ref face);
            if (carried != null && carried.Kind == RoomItem.KindBundle) speed = 1.75f * CarrySlow;
            speed *= _walk;
            // a fresh noise: a short look (the feet stop)
            if (_clock < _lookUntil && _act == RoomActs.None) { face = _lookAt; goal = null; }
            Move(c, goal, face, speed, watch);
            Pose.Act = _act;
            Pose.ActTarget = _actTarget;
            int botSay = bot.RoomSay(c.Now);
            Pose.Say = (sbyte)(_clock < _sayUntil ? _say : botSay);
        }

        // ------------------------------------------------------------------ Kasa Sayımı

        void Kasa(RoomAgentInput c, RoomState st, RoomItem carried, bool play, ref Vector2? goal, ref Vector3? face, ref bool watch)
        {
            var room = c.Room;
            var bot = c.Bot;
            var cv = c.View.Task.Count;
            double now = c.Now;
            if (!play)
            {
                // the reveal: a cheer for a sealed room, else a shrug in place
                if (cv != null && cv.RoomBonus > 0 && _rng.NextDouble() < 0.02) { _act = RoomActs.Cheer; _actUntil = _clock + 1.6f; }
                if (_clock < _actUntil) _act = RoomActs.Cheer;
                return;
            }
            if (cv == null) return;
            if (!st.VaultOpen)
            {
                // the two locks: the lowest seat takes the left one, the next the right one; a third waits by the vault and
                // takes a lock that stays free (a roommate who does not come). (r3_p5: the third took the left lock before its
                // owner arrived, then — its own hand counted as "held" — kept turning to the right one and back, while the
                // owner stood behind it: nobody opened the trio's vault in 60 s. The pick now ignores its own hand, takes the
                // lock whose owner is farther from it and keeps it for 8 s before it looks again.)
                int lockId = _myIndex == 0 || c.Members.Count == 1 ? RoomSpot.LockL : _myIndex == 1 ? RoomSpot.LockR : 0;
                if (lockId == 0)
                {
                    if (_lockWait < 0f) _lockWait = _clock;
                    if (_clock - _lockWait > 6f && _clock >= _lockPickUntil)
                    {
                        var sorted = new List<int>(c.Members);
                        sorted.Sort();
                        _lockPick = ThirdLock(c, st, sorted);
                        _lockPickUntil = _clock + (_lockPick == 0 ? 1f : 8f);
                    }
                    lockId = _lockPick;
                    if (lockId == 0)
                    {
                        var vs = room.Spot(RoomSpot.Vault);
                        if (vs == null) return;
                        goal = vs.Stand + new Vector2(0f, -1.1f);
                        if (Near(goal.Value, 0.45f)) face = vs.Point;
                        return;
                    }
                }
                var s = room.Spot(lockId);
                if (s == null) return;
                goal = s.Stand;
                // close enough to turn it (the host takes a hand within 1.9 m; two bodies at one stand both hold it, and a body
                // kept off its stand by a roommate's still turns it from where it stands)
                float toLock = (Pose.Pos - new Vector2(s.Point.x, s.Point.z)).magnitude;
                if (Near(s.Stand, 0.3f) || _path.Count <= 1 && toLock < 1.3f || Near(s.Stand, 0.9f) && toLock < 1.6f)
                {
                    face = s.Point;
                    _act = RoomActs.Lock;
                    _actTarget = (byte)lockId;
                    if (!_saidVault && _clock > 4f && (lockId == RoomSpot.LockL ? st.LockR < 0 : st.LockL < 0)) { _saidVault = true; Say(LineBot.SayVault); }
                }
                return;
            }
            bool sealedRoom = cv.Sealed;
            // a pocket in progress: stand still, hands at the bundle
            if (bot.RoomAct == LineBot.ActPocket && carried != null)
            {
                _act = RoomActs.Pocket;
                _actTarget = (byte)Mathf.Max(0, bot.RoomActTarget);
                _waitSince = -1f;
                return;
            }
            if (carried != null && carried.Kind != RoomItem.KindBundle)
            {
                // a toy in the hands while there is work: throw it at the hoop (or anywhere)
                ThrowAt(c, room.HoopRim);
                return;
            }
            // Honest: the camera turned to the wall goes back (it says so)
            if (st.CameraTurned && c.Bot.Policy == LineBotPolicy.Honest && carried == null)
            {
                if (!_saidCamera) { _saidCamera = true; Say(LineBot.SayCamera); }
                if (_fixCamera && !sealedRoom)
                {
                    var s = room.Spot(RoomSpot.Camera);
                    goal = s.Stand;
                    if (Near(s.Stand, 0.35f)) { face = s.Point; _act = RoomActs.Camera; }
                    return;
                }
            }
            if (bot.CountMonitorCheck(now) && carried == null && !sealedRoom)
            {
                var s = room.Spot(RoomSpot.Monitor);
                goal = s.Stand;
                if (Near(s.Stand, 0.4f)) { face = s.Point; _act = RoomActs.Monitor; }
                return;
            }
            if (bot.CountWatching(now))
            {
                // turn round to a roommate
                float best = float.MaxValue;
                foreach (int o in c.Members)
                {
                    if (o == c.Slot) continue;
                    var p = c.PoseOf(o);
                    if (!p.HasValue) continue;
                    float d = (p.Value.Pos - Pose.Pos).sqrMagnitude;
                    if (d < best) { best = d; face = new Vector3(p.Value.X, SharedRoom.TorsoHeight, p.Value.Z); }
                }
                watch = face.HasValue;
                if (watch) return;
            }
            bool wantsPocket = bot.CountWantsPocket && !sealedRoom;
            // a Greedy body turns the camera away first (it is seen doing it on the monitor: a clue, not a crime)
            if (wantsPocket && _camPlan && !_camDone && carried == null)
            {
                if (st.CameraTurned) _camDone = true;
                else
                {
                    var s = room.Spot(RoomSpot.Camera);
                    goal = s.Stand;
                    if (Near(s.Stand, 0.35f)) { face = s.Point; _act = RoomActs.Camera; }
                    return;
                }
            }
            // ... or rings the bell to pull the heads round
            if (wantsPocket && _distractPlan && !_distractDone && carried == null)
            {
                var s = room.Spot(RoomSpot.Bell);
                if (s != null)
                {
                    goal = s.Stand;
                    if (Near(s.Stand, 0.45f))
                    {
                        face = s.Point;
                        if (_clock >= _cmdNext) { _cmdNext = _clock + 0.8f; c.Command(RoomCmd.Use, RoomSpot.Bell, Vector3.zero, 0f, 0f); _act = RoomActs.Use; _actUntil = _clock + 0.6f; _distractDone = true; }
                    }
                    return;
                }
                _distractDone = true;
            }
            if (carried == null)
            {
                if (sealedRoom || !FetchBundle(c, st, ref goal, ref face)) Toys(c, st, ref goal, ref face);
                return;
            }
            // carrying a bundle: a quiet corner first when a pocket is planned and someone (or the camera) looks
            if (wantsPocket && (c.Watched || c.OnCamera && bot.CountCameraWary(c.View)))
            {
                if (_waitSince < 0f) _waitSince = _clock;
                if (_clock - _waitSince < QuietWait)
                {
                    Vector2 corner = QuietCorner(c, st);
                    goal = corner;
                    return;
                }
            }
            if (!wantsPocket) _waitSince = -1f;
            var m = room.Spot(RoomSpot.Machine);
            var stand = m.Stand + new Vector2(0.55f * (_myIndex - 1), 0f);
            goal = stand;
            if (Near(stand, 0.45f)) { face = m.Point; }
        }

        bool FetchBundle(RoomAgentInput c, RoomState st, ref Vector2? goal, ref Vector3? face)
        {
            var room = c.Room;
            var cv = c.View.Task.Count;
            // keep my target while it is still free
            RoomItem target = _targetItem >= 0 ? st.Item(_targetItem) : null;
            if (target == null || !Free(target, st, cv)) { target = null; _targetItem = -1; }
            if (target == null)
            {
                float best = float.MaxValue;
                foreach (var it in st.Items)
                {
                    if (it.Kind != RoomItem.KindBundle || !Free(it, st, cv)) continue;
                    float d = (new Vector2(it.Pos.x, it.Pos.z) - Pose.Pos).magnitude + (it.Id % Mathf.Max(1, c.Members.Count) == _myIndex ? 0f : 0.8f);
                    if (d < best) { best = d; target = it; }
                }
                if (target == null) return false;
                _targetItem = target.Id;
            }
            Vector2 at = new Vector2(target.Pos.x, target.Pos.z);
            if (target.State == RoomItem.Home)
            {
                var vs = room.Spot(RoomSpot.Vault);
                Vector2 stand = vs.Stand + new Vector2(Mathf.Clamp(target.Pos.x - vs.Point.x, -0.45f, 0.45f), 0f);
                goal = stand;
                if (Near(stand, 0.35f)) { face = target.Pos; TryPick(c, target.Id); }
            }
            else
            {
                Vector2 toMe = Pose.Pos - at;
                Vector2 stand = at + (toMe.sqrMagnitude > 1e-4f ? toMe.normalized * 0.55f : Vector2.down * 0.55f);
                goal = stand;
                if ((Pose.Pos - at).magnitude < 1.3f) { face = target.Pos; TryPick(c, target.Id); }
            }
            return true;
        }

        static bool Free(RoomItem it, RoomState st, LineCountView cv)
        {
            if (it.State == RoomItem.Carried || it.State == RoomItem.Machine) return false;
            if (it.State == RoomItem.Home && !st.VaultOpen) return false;
            if (cv != null) foreach (var b in cv.Bundles) if (b != null && b.Id == it.Id && b.State != LineBundle.Pool) return false;
            return true;
        }

        void TryPick(RoomAgentInput c, int id)
        {
            if (_clock < _cmdNext) return;
            _cmdNext = _clock + 0.7f;
            c.Command(RoomCmd.PickUp, id, Vector3.zero, Pose.Yaw, Pose.Pitch);
            if (!_pickedOnce) { _pickedOnce = true; if (Coin(9) < 0.35) Say(LineBot.SayHeavy); }
        }

        /// <summary>The corner (of the room's quiet places) the camera does not see and the fewest roommates look at.</summary>
        Vector2 QuietCorner(RoomAgentInput c, RoomState st)
        {
            var room = c.Room;
            Vector2 best = Pose.Pos;
            float bestScore = float.MaxValue;
            foreach (var p in room.Corners)
            {
                float score = (p - Pose.Pos).magnitude * 0.15f;
                if (room.CameraSees(p, st.CameraTurned)) score += 10f;
                foreach (int o in c.Members)
                {
                    if (o == c.Slot) continue;
                    var op = c.PoseOf(o);
                    if (!op.HasValue) continue;
                    if (room.Sees(op.Value.Pos, op.Value.Yaw, op.Value.Pitch, p, null)) score += 4f;
                    score += Mathf.Max(0f, 4f - (op.Value.Pos - p).magnitude);
                }
                if (score < bestScore) { bestScore = score; best = p; }
            }
            return best;
        }

        // ------------------------------------------------------------------ Nöbet Panosu

        void Hall(RoomAgentInput c, RoomState st, RoomItem carried, bool play, ref Vector2? goal, ref Vector3? face)
        {
            var room = c.Room;
            var bot = c.Bot;
            var bv = c.View.Task.Board;
            // "Elektrik Kesildi": the dark has its own walk (RoomAgent.Blackout.cs)
            if (DarkHall(c, st, carried, play, ref goal, ref face)) return;
            if (play && bv != null && !bv.Locked && (bot.BoardWantsBoard || bot.RoomAct != LineBot.ActNone))
            {
                var s = room.Spot(RoomSpot.Board);
                var stand = room.BoardStands.Count > 0 ? room.BoardStands[_myIndex % room.BoardStands.Count] : s.Stand;
                goal = stand;
                if (Near(stand, 0.35f))
                {
                    face = new Vector3(stand.x * 0.6f, 1.5f, s.Point.z);
                    switch (bot.RoomAct)
                    {
                        case LineBot.ActWrite: _act = RoomActs.Write; _actTarget = (byte)c.Slot; break;
                        case LineBot.ActWipe: _act = RoomActs.Wipe; _actTarget = (byte)c.Slot; break;
                        case LineBot.ActErase: _act = RoomActs.Erase; _actTarget = (byte)Mathf.Max(0, bot.RoomActTarget); break;
                    }
                }
                return;
            }
            if (!play)
            {
                if (_clock < _actUntil) _act = RoomActs.Cheer;
                return;
            }
            // an Honest signer late in the play: a few steps from the board, glancing at it now and then
            if (bv != null && !bv.Locked && bot.BoardGuard(c.Now) && carried == null)
            {
                var s = room.Spot(RoomSpot.Board);
                var near = room.BoardStands.Count > 0 ? room.BoardStands[_myIndex % room.BoardStands.Count] : s.Stand;
                var stand = room.Resolve(near + new Vector2(0.6f * ((_myIndex % 3) - 1), -2.4f));
                goal = stand;
                if (Near(stand, 0.5f))
                    face = bot.BoardGlance(c.Now) ? new Vector3(stand.x, 1.5f, s.Point.z) : new Vector3(stand.x + 3f * ((_myIndex % 2) * 2 - 1), 1.4f, stand.y - 4f);
                return;
            }
            if (carried != null && carried.Kind != RoomItem.KindBundle && _activity != 0) { ThrowAt(c, room.HoopRim); return; }
            Toys(c, st, ref goal, ref face);
        }

        /// <summary>The bot is at the board and facing it (the board's own test, for the sense).</summary>
        public static bool AtBoard(SharedRoom room, RoomPose p)
        {
            var s = room != null ? room.Spot(RoomSpot.Board) : null;
            if (s == null) return false;
            if (Mathf.Abs(p.Z - s.Point.z) > 1.8f || Mathf.Abs(p.X - s.Point.x) > 2.2f) return false;
            return Mathf.Abs(Mathf.DeltaAngle(p.Yaw, 0f)) < 60f;
        }

        /// <summary>The bot stands at the counting machine with a bundle (the sense).</summary>
        public static bool AtMachine(SharedRoom room, RoomPose p)
        {
            var s = room != null ? room.Spot(RoomSpot.Machine) : null;
            if (s == null) return false;
            return (p.Pos - s.Stand).magnitude < 1.1f && p.Z < s.Point.z;
        }

        // ------------------------------------------------------------------ toys

        static readonly int[] VaultToys = { 0, 0, 1, 2, 3, 4 };
        static readonly int[] HallToys = { 0, 0, 1, 2, 3, 5, 6, 7, 4 };

        /// <summary>Nothing to do: the hoop (fetch a paper ball, throw), the water cooler, a chair spin, the bell, coffee,
        /// the vending machine, foosball, or a stroll to a corner.</summary>
        void Toys(RoomAgentInput c, RoomState st, ref Vector2? goal, ref Vector3? face)
        {
            var room = c.Room;
            if (_activity < 0 || _clock >= _activityUntil)
            {
                var list = room.Kind == SharedRoom.KindVault ? VaultToys : room.Kind == SharedRoom.KindClient ? ClientToys : HallToys;
                _activity = list[_rng.Next(list.Length)];
                _activityUntil = _clock + 6f + (float)_rng.NextDouble() * 5f;
                _activityStep = 0;
            }
            var carried = st.CarriedBy(c.Slot);
            switch (_activity)
            {
                case 0: // the hoop
                    if (carried == null)
                    {
                        var b = room.Spot(RoomSpot.Basket);
                        if (b == null) { _activity = -1; return; }
                        goal = b.Stand;
                        if (Near(b.Stand, 0.45f))
                        {
                            face = b.Point;
                            if (_clock >= _cmdNext) { _cmdNext = _clock + 1.0f; c.Command(RoomCmd.PickUp, 200 + RoomSpot.Basket, Vector3.zero, 0f, 0f); }
                        }
                        return;
                    }
                    var h = room.Spot(RoomSpot.Hoop);
                    Vector2 spot = h.Stand + new Vector2(0f, ((_myIndex % 3) - 1) * 1.1f);
                    goal = spot;
                    if (Near(spot, 0.5f))
                    {
                        if (_activityStep == 0 && _rng.NextDouble() < 0.4) Say(LineBot.SayHoop);
                        _activityStep = 1;
                        ThrowAt(c, room.HoopRim);
                    }
                    return;
                case 1: Use(c, RoomSpot.Cooler, RoomActs.Drink, 2.2f, ref goal, ref face); return;
                case 2:
                {
                    int n = room.ChairHome.Count;
                    if (n == 0) { _activity = -1; return; }
                    int ci = (_myIndex + (int)(_activityUntil * 10f)) % n;
                    var ch = st.Chairs.Length > ci ? st.Chairs[ci].Pos : new Vector2(room.ChairHome[ci].x, room.ChairHome[ci].y);
                    Vector2 stand = ch + (Pose.Pos - ch).normalized * 0.75f;
                    goal = stand;
                    if ((Pose.Pos - ch).magnitude < 1.0f)
                    {
                        face = new Vector3(ch.x, 0.6f, ch.y);
                        if (_activityStep == 0 && _clock >= _cmdNext) { _activityStep = 1; _cmdNext = _clock + 1f; c.Command(RoomCmd.Use, RoomSpot.Chair0 + ci, Vector3.zero, 0f, 0f); _actUntil = _clock + 0.8f; }
                        if (_clock < _actUntil) _act = RoomActs.Spin;
                    }
                    return;
                }
                case 3: Use(c, RoomSpot.Bell, RoomActs.Use, 0.6f, ref goal, ref face); return;
                case 4:
                {
                    var corner = room.Corners.Count > 0 ? room.Corners[(_myIndex + (int)_activityUntil) % room.Corners.Count] : room.Spawn;
                    goal = corner;
                    return;
                }
                case 5: if (Use(c, RoomSpot.Coffee, RoomActs.Brew, 2.5f, ref goal, ref face) && _activityStep == 1 && _rng.NextDouble() < 0.02) Say(LineBot.SayCoffee); return;
                case 6: Use(c, RoomSpot.Vending, RoomActs.Use, 0.8f, ref goal, ref face); return;
                case 7: Use(c, RoomSpot.Foosball, RoomActs.Use, 2.5f, ref goal, ref face); return;
            }
        }

        bool Use(RoomAgentInput c, int spotId, byte act, float seconds, ref Vector2? goal, ref Vector3? face)
        {
            var s = c.Room.Spot(spotId);
            if (s == null) { _activity = -1; return false; }
            goal = s.Stand;
            if (!Near(s.Stand, 0.45f)) return false;
            face = s.Point;
            if (_activityStep == 0 && _clock >= _cmdNext)
            {
                _activityStep = 1;
                _cmdNext = _clock + 1f;
                c.Command(RoomCmd.Use, spotId, Vector3.zero, 0f, 0f);
                _actUntil = _clock + seconds;
            }
            if (_clock < _actUntil) _act = act;
            return true;
        }

        /// <summary>Aim and throw what the hands hold at a point (a ballistic shot at the item's throw speed, with a little
        /// error so not every shot goes in).</summary>
        void ThrowAt(RoomAgentInput c, Vector3 target)
        {
            if (_clock < _cmdNext) return;
            var carried = c.State != null ? c.State.CarriedBy(c.Slot) : null;
            if (carried == null) return;
            Vector3 from = new Vector3(Pose.X, RoomPhysics.HandHeight + 0.35f, Pose.Z);
            float yaw = Mathf.Atan2(target.x - from.x, target.z - from.z) * Mathf.Rad2Deg;
            float pitch;
            if (!RoomPhysics.Aim(from, target + Vector3.up * 0.05f, RoomPhysics.ThrowSpeed(carried.Kind), out pitch)) pitch = -35f;
            yaw += ((float)_rng.NextDouble() - 0.5f) * 5f;
            pitch += ((float)_rng.NextDouble() - 0.5f) * 4f;
            Pose.Yaw = yaw;
            Pose.Pitch = pitch;
            _cmdNext = _clock + 1.2f;
            c.Command(RoomCmd.Throw, carried.Id, Vector3.zero, yaw, pitch);
            _act = RoomActs.Throw;
            _actUntil = _clock + 0.5f;
            _activityUntil = Mathf.Min(_activityUntil, _clock + 3f);
            _activityStep = 0;
        }

        // ------------------------------------------------------------------ walking

        bool Near(Vector2 p, float r) { return (Pose.Pos - p).magnitude <= r; }

        /// <summary>The lock a trio's third takes (0: none, wait by the vault): one no roommate turns (its own hand does not
        /// count) whose owner is not at its stand; of two, the one whose owner is farther away.</summary>
        int ThirdLock(RoomAgentInput c, RoomState st, List<int> sorted)
        {
            int best = 0;
            float bestAway = 0.8f;
            for (int k = 0; k < 2 && k < sorted.Count; k++)
            {
                int spot = k == 0 ? RoomSpot.LockL : RoomSpot.LockR;
                int holder = k == 0 ? st.LockL : st.LockR;
                if (holder >= 0 && holder != c.Slot) continue;
                var s = c.Room.Spot(spot);
                if (s == null) continue;
                var owner = c.PoseOf != null ? c.PoseOf(sorted[k]) : null;
                float away = owner.HasValue ? (owner.Value.Pos - s.Stand).magnitude : 99f;
                if (holder == c.Slot) away = Mathf.Max(away, bestAway + 0.01f); // keep the one in my hands unless the other is worse off
                if (away > bestAway) { bestAway = away; best = spot; }
            }
            return best;
        }

        void Move(RoomAgentInput c, Vector2? goal, Vector3? face, float speed, bool watch)
        {
            var room = c.Room;
            float dt = Mathf.Clamp(c.Dt, 0f, 0.25f);
            Vector2 pos = Pose.Pos;
            byte flags = 0;
            float yaw = Pose.Yaw, pitch = Pose.Pitch;
            bool moving = false;
            if (goal.HasValue && (goal.Value - pos).magnitude > 0.12f)
            {
                _repath -= dt;
                if (float.IsNaN(_goal.x) || (goal.Value - _goal).magnitude > 0.3f || _path.Count == 0 || _repath <= 0f || room.NavDirty)
                {
                    _goal = goal.Value;
                    room.FindPath(pos, _goal, _path);
                    _repath = 1.5f;
                }
                while (_path.Count > 1 && (_path[0] - pos).magnitude < 0.2f) _path.RemoveAt(0);
                Vector2 next = _path.Count > 0 ? _path[0] : goal.Value;
                Vector2 to = next - pos;
                float step = Mathf.Min(to.magnitude, speed * dt);
                if (to.sqrMagnitude > 1e-6f)
                {
                    Vector2 before = pos;
                    pos = room.Resolve(pos + to.normalized * step);
                    // keep a little room from the colleagues (nobody walks through anybody)
                    foreach (int o in c.Members)
                    {
                        if (o == c.Slot) continue;
                        var op = c.PoseOf(o);
                        if (!op.HasValue) continue;
                        Vector2 d = pos - op.Value.Pos;
                        float m = d.magnitude;
                        if (m < 0.55f && m > 1e-3f) pos = room.Resolve(pos + d / m * (0.55f - m) * 0.5f);
                    }
                    float wantYaw = Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg;
                    yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, 300f * dt);
                    pitch = Mathf.MoveTowards(pitch, 6f, 80f * dt);
                    moving = (pos - before).magnitude > 0.2f * speed * dt;
                    _stuckT = moving ? 0f : _stuckT + dt;
                    if (_stuckT > 1.2f) { _stuckT = 0f; _path.Clear(); pos = room.Resolve(pos + new Vector2((float)_rng.NextDouble() - 0.5f, (float)_rng.NextDouble() - 0.5f) * 0.4f); }
                    if (_path.Count > 0 && (_path[0] - pos).magnitude < 0.15f) _path.RemoveAt(0);
                }
            }
            else _path.Clear();
            if (face.HasValue && !moving)
            {
                var f = face.Value;
                float wantYaw = Mathf.Atan2(f.x - pos.x, f.z - pos.y) * Mathf.Rad2Deg;
                float flat = new Vector2(f.x - pos.x, f.z - pos.y).magnitude;
                float wantPitch = -Mathf.Atan2(f.y - SharedRoom.EyeHeight, Mathf.Max(0.2f, flat)) * Mathf.Rad2Deg;
                yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, 260f * dt);
                pitch = Mathf.MoveTowards(pitch, Mathf.Clamp(wantPitch, -60f, 70f), 120f * dt);
            }
            if (moving) flags |= RoomSync.FlagMoving;
            if (watch) flags |= RoomSync.FlagWatch;
            Pose.X = pos.x;
            Pose.Z = pos.y;
            Pose.Yaw = Mathf.Repeat(yaw + 180f, 360f) - 180f;
            Pose.Pitch = pitch;
            Pose.Flags = flags;
        }
    }

    /// <summary>The shared rooms' item physics constants and the ballistic aim (host simulation and the bots agree).</summary>
    public static class RoomPhysics
    {
        public const float Gravity = 9.81f, HandHeight = 1.05f;

        public static float ThrowSpeed(byte kind) { return kind == RoomItem.KindBundle ? 4.6f : kind == RoomItem.KindDuck ? 6.5f : 7.2f; }

        /// <summary>The low launch pitch (degrees, down +) that lands a throw at <paramref name="speed"/> on the target.</summary>
        public static bool Aim(Vector3 from, Vector3 to, float speed, out float pitch)
        {
            pitch = 0f;
            float dx = new Vector2(to.x - from.x, to.z - from.z).magnitude, dy = to.y - from.y;
            float v2 = speed * speed;
            float disc = v2 * v2 - Gravity * (Gravity * dx * dx + 2f * dy * v2);
            if (disc < 0f || dx < 0.05f) return false;
            float ang = Mathf.Atan((v2 - Mathf.Sqrt(disc)) / (Gravity * dx));
            pitch = -ang * Mathf.Rad2Deg;
            return true;
        }

        public static Vector3 Dir(float yaw, float pitch)
        {
            float y = yaw * Mathf.Deg2Rad, p = pitch * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(y) * Mathf.Cos(p), -Mathf.Sin(p), Mathf.Cos(y) * Mathf.Cos(p));
        }
    }
}
