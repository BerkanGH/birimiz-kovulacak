using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using BirimizKovulacak.Core;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Host side of the shared rooms (docs/V6_SHARED_ROOMS.md) while a room task plays (its TaskPlay and TaskReveal):
    /// Kasa Sayımı in each group's "Kasa Odası" (key = the group's lowest seat), Nöbet Panosu in the "Ortak Salon" hall of
    /// the whole team. The host owns every room's state (<see cref="RoomState"/>: the vault and its two locks, the safe
    /// camera, the items and their physics, the chairs, the toys) and sends it to the room's members at 15 Hz; people send
    /// their own pose (checked here: inside the room, no faster than a brisk walk), the host's bots get a body
    /// (<see cref="RoomAgent"/>). Holds are seen in the poses (a lock, the camera, the pen, the hand at the pocket) and the
    /// engine verbs that need them are refused without them (<see cref="AllowAction"/>). "Who saw what": while a secret
    /// hold runs (a pocket, an erase) every roommate who sees the actor — directly, or (Kasa) on the camera's monitor — is
    /// noted, and when the engine accepts the act each of them is reported (<see cref="ILineEngine.ReportSeen(int, int, int, double)"/>).
    /// A secret act's animation goes only to those who see it. Room noises go to the members (sound) and to the bots
    /// (they may turn to look). Toys never touch prim or suç. The log is written only at the results (secrets).
    /// </summary>
    public sealed partial class HostRooms
    {
        const int N = LineProtocol.MaxPlayers;
        const float MaxSpeed = 3.4f;
        const double SecretGrace = 0.35;

        sealed class Sim
        {
            public int Key;
            public SharedRoom Room;
            public readonly List<int> Members = new List<int>();
            public readonly RoomState State = new RoomState();
            public readonly Dictionary<int, Vector3> Vel = new Dictionary<int, Vector3>();
            public readonly Dictionary<int, float> LastImpact = new Dictionary<int, float>();
            public readonly Dictionary<int, double> FreeSince = new Dictionary<int, double>();
            public Vector2[] ChairVel = new Vector2[0];
            public float[] ChairSpin = new float[0];
            public int CamLatch = -1;
            public sbyte LastLockL = -1, LastLockR = -1;
            public bool SealedSeen;
            public float BellNext, CoffeeNext, VendNext, FoosNext, PrinterNext;
            public int Throws, Swishes, Bells, Prints, Drinks, Spins, Coffees, Vends, Foos, CamTurns;
            // Müşteri Teklifi (client room): the contract printing, the Satışçı near the client as last reported, who read
            // whose file, the patience lost so far, the counters for the summary
            public double PrintAt = -1;
            public readonly HashSet<int> Near = new HashSet<int>();
            public readonly HashSet<int> ReadPairs = new HashSet<int>();
            public int LastLost, Reads, Sighs, FileOpens, ContractPrints, Brews;
        }

        readonly Dictionary<int, Sim> _sims = new Dictionary<int, Sim>();
        readonly RoomPose[] _pose = new RoomPose[N];
        readonly bool[] _has = new bool[N];
        readonly float[] _poseAt = new float[N];
        readonly int[] _key = new int[N];
        // the hold each body shows (from its pose): act, target, since, last seen
        readonly byte[] _holdAct = new byte[N], _holdTarget = new byte[N];
        readonly double[] _holdSince = new double[N], _holdLast = new double[N];
        readonly Dictionary<int, int>[] _holdSeen = new Dictionary<int, int>[N];
        // a secret act just accepted (late witnesses within the grace) and who was reported already
        readonly double[] _secretAt = new double[N];
        readonly HashSet<int>[] _secretSeen = new HashSet<int>[N];
        readonly byte[] _secretKind = new byte[N];
        readonly int[] _secretTarget = new int[N];
        readonly float[] _ballNext = new float[N];
        readonly RoomAgent[] _agents = new RoomAgent[N];
        readonly RoomAgentInput _input = new RoomAgentInput();
        readonly List<string> _log = new List<string>();
        readonly List<string> _boardLockLog = new List<string>();
        int _week = -1, _task = -1;
        TaskKind _kind;
        float _next;
        bool _active, _boardLocked;
        LineConfig _config;
        ILineEngine _engine;
        NetSession _session;
        HostLineController.Slot[] _slots;

        public HostRooms()
        {
            for (int i = 0; i < N; i++) { _holdSeen[i] = new Dictionary<int, int>(); _secretSeen[i] = new HashSet<int>(); }
            ClearPeople();
        }

        /// <summary>A room task is being played in the rooms right now.</summary>
        public bool Active => _active;
        public int KeyOf(int slot) { return slot >= 0 && slot < N ? _key[slot] : -1; }

        void ClearPeople()
        {
            for (int i = 0; i < N; i++)
            {
                _has[i] = false; _key[i] = -1; _holdAct[i] = 0; _holdSince[i] = -1; _holdSeen[i].Clear(); _secretSeen[i].Clear();
                _secretAt[i] = double.NegativeInfinity; _ballNext[i] = 0f; _agents[i]?.Reset();
            }
            OfferClear();
            BlackoutClear();
        }

        public void Reset()
        {
            _active = false;
            _week = _task = -1;
            _log.Clear();
            _boardLockLog.Clear();
            _sims.Clear();
            ClearPeople();
        }

        static double HostNow() { var h = HostLineController.Current; return h != null ? h.Now : Time.realtimeSinceStartupAsDouble; }

        // ------------------------------------------------------------------ which rooms

        /// <summary>Learns the rooms when a room task starts (every seat's own view names its group).</summary>
        void Refresh(ILineEngine e, double now)
        {
            if (e == null || (e.Phase != LinePhase.TaskPlay && e.Phase != LinePhase.TaskReveal)) { _active = false; return; }
            int first = -1;
            foreach (var p in e.Setup.Players) { first = p.Id; break; }
            if (first < 0) { _active = false; return; }
            var v = e.BuildView(first, now);
            bool count = v.Task != null && v.Task.Kind == TaskKind.CashCount && v.Task.Count != null;
            bool board = v.Task != null && v.Task.Kind == TaskKind.WeekendShift && v.Task.Board != null;
            bool offer = v.Task != null && v.Task.Kind == TaskKind.ClientOffer && v.Task.Offer != null;
            if (!count && !board && !offer) { _active = false; return; }
            _config = e.Config;
            if (_active && _week == v.WeekId && _task == v.Task.Number) return;
            _week = v.WeekId; _task = v.Task.Number; _kind = v.Task.Kind;
            Summarize();
            _sims.Clear();
            _boardLocked = false;
            ClearPeople();
            foreach (var p in e.Setup.Players)
            {
                var pv = e.BuildView(p.Id, now);
                if (pv.Task == null) continue;
                int key = board ? SharedRooms.HallKey : offer ? SharedRooms.ClientKey0 + SharedRooms.KeyOf(pv.Task.Group) : SharedRooms.KeyOf(pv.Task.Group);
                _key[p.Id] = key;
                Sim sim;
                if (!_sims.TryGetValue(key, out sim))
                {
                    var room = SharedRooms.Get(key);
                    if (room == null) continue;
                    sim = NewSim(key, room, board || offer ? 0 : pv.Task.Count.RoomBundles);
                    _sims[key] = sim;
                }
                sim.Members.Add(p.Id);
            }
            foreach (var kv in _sims) kv.Value.Members.Sort();
            _active = _sims.Count > 0;
        }

        Sim NewSim(int key, SharedRoom room, int bundles)
        {
            var s = new Sim { Key = key, Room = room };
            s.State.Key = key;
            for (int i = 0; i < bundles && i < room.BundleHome.Count; i++)
                s.State.Items.Add(new RoomItem { Id = (byte)i, Kind = RoomItem.KindBundle, State = RoomItem.Home, Pos = room.BundleHome[i], Yaw = 0f });
            for (int i = 0; i < RoomItem.Balls; i++)
                s.State.Items.Add(new RoomItem { Id = (byte)(RoomItem.FirstBall + i), Kind = RoomItem.KindBall, State = RoomItem.Home, Pos = room.BallHome });
            s.State.Items.Add(new RoomItem { Id = RoomItem.Duck, Kind = RoomItem.KindDuck, State = RoomItem.Home, Pos = room.DuckHome, Yaw = 200f });
            if (room.Kind == SharedRoom.KindClient) OfferItems(s, room);
            s.State.Chairs = new RoomChair[room.ChairHome.Count];
            for (int i = 0; i < room.ChairHome.Count; i++)
                s.State.Chairs[i] = new RoomChair { Pos = new Vector2(room.ChairHome[i].x, room.ChairHome[i].y), Yaw = room.ChairHome[i].z };
            s.ChairVel = new Vector2[room.ChairHome.Count];
            s.ChairSpin = new float[room.ChairHome.Count];
            room.SetDoorBlock(false);
            return s;
        }

        Sim SimOf(int slot)
        {
            Sim s;
            return slot >= 0 && slot < N && _key[slot] >= 0 && _sims.TryGetValue(_key[slot], out s) ? s : null;
        }

        // ------------------------------------------------------------------ people

        /// <summary>A person's pose: kept inside their room and no faster than a brisk walk since the last one.</summary>
        public void OnPose(int slot, byte[] packet, int weekId)
        {
            int week;
            RoomPose p;
            if (!_active || slot < 0 || slot >= N || !RoomSync.UnpackUp(packet, out week, out p) || week != (weekId & 0xFF)) return;
            var sim = SimOf(slot);
            if (sim == null) return;
            ApplyPose(sim, slot, p, Time.unscaledTime, HostNow());
        }

        void ApplyPose(Sim sim, int slot, RoomPose p, float t, double now)
        {
            var room = sim.Room;
            Vector2 want = room.Resolve(new Vector2(Mathf.Clamp(p.X, room.Min.x, room.Max.x), Mathf.Clamp(p.Z, room.Min.y, room.Max.y)));
            if (_has[slot])
            {
                float dt = Mathf.Max(0.05f, t - _poseAt[slot]);
                Vector2 from = _pose[slot].Pos;
                float max = MaxSpeed * dt + 0.3f;
                if ((want - from).magnitude > max) want = room.Resolve(from + (want - from).normalized * max);
            }
            p.X = want.x; p.Z = want.y;
            p.Pitch = Mathf.Clamp(p.Pitch, -80f, 80f);
            if (p.Say >= LineBot.SayLines) p.Say = -1;
            // a secret act needs its means: a pocket the bundle in my hands, an erase the board
            if (p.Act == RoomActs.Pocket)
            {
                var c = sim.State.CarriedBy(slot);
                if (c == null || c.Kind != RoomItem.KindBundle) p.Act = RoomActs.None;
                else p.ActTarget = c.Id;
            }
            if ((p.Act == RoomActs.Erase || p.Act == RoomActs.Write || p.Act == RoomActs.Wipe) && room.Kind != SharedRoom.KindHall) p.Act = RoomActs.None;
            // Müşteri Teklifi's acts only in a client room; the commission's R only at my own open file
            if (p.Act >= RoomActs.Login && p.Act <= RoomActs.Knob && room.Kind != SharedRoom.KindClient) p.Act = RoomActs.None;
            if (p.Act == RoomActs.Accept && sim.State.FileOpenBy != slot) p.Act = RoomActs.None;
            // "Elektrik Kesildi": the snip only in the hall
            if (p.Act == RoomActs.Snip && room.Kind != SharedRoom.KindHall) p.Act = RoomActs.None;
            var carried = sim.State.CarriedBy(slot);
            p.Carry = carried != null ? (sbyte)carried.Id : (sbyte)-1;
            _pose[slot] = p;
            _has[slot] = true;
            _poseAt[slot] = t;
            NoteHold(slot, p.Act, p.ActTarget, now);
        }

        void NoteHold(int slot, byte act, byte target, double now)
        {
            bool hold = act == RoomActs.Lock || act == RoomActs.Camera || act == RoomActs.Write || act == RoomActs.Wipe || act == RoomActs.Pocket || act == RoomActs.Erase
                        || act == RoomActs.Login || act == RoomActs.Accept || act == RoomActs.Claim || act == RoomActs.Snip;
            // a late pose of a secret hold that already ended in its act does not start a new one
            if (hold && RoomActs.Secret(act) && now - _secretAt[slot] < SecretGrace) return;
            if (hold)
            {
                if (_holdSince[slot] < 0 || _holdAct[slot] != act || _holdTarget[slot] != target)
                {
                    _holdSince[slot] = now;
                    _holdSeen[slot].Clear();
                }
                _holdAct[slot] = act;
                _holdTarget[slot] = target;
                _holdLast[slot] = now;
            }
            else if (_holdSince[slot] >= 0 && now - _holdLast[slot] > 1.0)
            {
                // a hold given up (released early): nothing happened, nothing was seen
                _holdSince[slot] = -1;
                _holdAct[slot] = 0;
                _holdSeen[slot].Clear();
            }
        }

        bool HoldSeen(int slot, byte act, int target, float seconds, double now)
        {
            if (_holdSince[slot] < 0 || _holdAct[slot] != act || (target >= 0 && _holdTarget[slot] != target)) return false;
            return now - _holdSince[slot] >= seconds * 0.5 && now - _holdLast[slot] < 1.0;
        }

        static float Flat(Vector2 p, Vector3 q) { return new Vector2(p.x - q.x, p.y - q.z).magnitude; }

        /// <summary>The room verbs need the body: a feed the bundle in my hands at the machine, a pocket the held R the room
        /// saw, the board's pen (or sponge) at the board. People and the host's bots alike.</summary>
        public bool AllowAction(int slot, LineAction a, double now)
        {
            if (a == null || !_active) return true;
            if (a.Verb == LineVerb.Offer) return OfferAllow(slot, a, now);
            if (a.Verb == LineVerb.Blackout) return BlackoutAllow(slot, a, now);
            if (a.Verb != LineVerb.Count && a.Verb != LineVerb.Board) return true;
            var sim = SimOf(slot);
            if (sim == null || !_has[slot]) return false;
            var p = _pose[slot];
            var room = sim.Room;
            float hold;
            if (a.Verb == LineVerb.Count)
            {
                var c = sim.State.CarriedBy(slot);
                if (c == null || c.Kind != RoomItem.KindBundle || c.Id != a.B) return false;
                if (a.A == LineCount.Feed)
                {
                    var m = room.Spot(RoomSpot.Machine);
                    return m != null && Flat(p.Pos, m.Point) <= 2.4f;
                }
                hold = _config != null ? _config.CountPocketHold : 1.5f;
                return HoldSeen(slot, RoomActs.Pocket, a.B, hold, now);
            }
            var board = room.Spot(RoomSpot.Board);
            if (board == null || Flat(p.Pos, board.Point) > 3.4f) return false;
            if (a.A == LineBoard.Write) return HoldSeen(slot, RoomActs.Write, -1, _config != null ? _config.BoardWriteHold : 1f, now);
            if (a.A == LineBoard.Wipe) return HoldSeen(slot, RoomActs.Wipe, -1, _config != null ? _config.BoardWriteHold : 1f, now);
            return HoldSeen(slot, RoomActs.Erase, a.Target, _config != null ? _config.BoardEraseHold : 2f, now);
        }

        /// <summary>After any accepted room verb: the bundle goes into the machine; a pocket's / an erase's witnesses go to
        /// the engine; the board's marker squeaks.</summary>
        public void AfterAction(ILineEngine e, int slot, LineAction a, LineActionResult r, double now)
        {
            if (!_active || a == null || r == null || !r.Accepted || slot < 0 || slot >= N) return;
            if (a.Verb != LineVerb.Count && a.Verb != LineVerb.Board && a.Verb != LineVerb.Offer && a.Verb != LineVerb.Blackout) return;
            var sim = SimOf(slot);
            if (sim == null) return;
            if (a.Verb == LineVerb.Offer) { OfferAfter(e, sim, slot, a, now); return; }
            if (a.Verb == LineVerb.Blackout) { BlackoutAfter(e, sim, slot, a, now); return; }
            if (a.Verb == LineVerb.Count && a.A == LineCount.Feed)
            {
                var it = sim.State.Item(a.B);
                if (it != null) { it.State = RoomItem.Machine; it.Carrier = -1; it.Pos = sim.Room.MachineIn; sim.Vel.Remove(it.Id); }
                Noise(sim, RoomNoise.Feed, sim.Room.MachineIn, 0.5f, slot);
                Log("host: count feed room={0} p={1} bundle={2} t={3:0.0}", sim.Key, slot, a.B, now);
                return;
            }
            if (a.Verb == LineVerb.Board && (a.A == LineBoard.Write || a.A == LineBoard.Wipe))
            {
                var b = sim.Room.Spot(RoomSpot.Board);
                Noise(sim, RoomNoise.Marker, b != null ? b.Point : Vector3.zero, 0.3f, slot);
                Log("host: board {0} p={1} t={2:0.0}", a.A == LineBoard.Write ? "write" : "wipe", slot, now);
                ClearHold(slot);
                return;
            }
            // the secret acts: everyone who saw the hold (directly / on the monitor) is told now
            bool pocket = a.Verb == LineVerb.Count;
            Collect(sim, slot);
            int direct = 0, monitor = 0;
            foreach (var kv in _holdSeen[slot])
            {
                bool ok = e.ReportSeen(kv.Key, slot, kv.Value, now);
                if (kv.Value == LineWitness.Monitor) monitor++; else direct++;
                if (pocket) Log("host: count seen thief={0} witness={1} source={2} t={3:0.0} accepted={4}", slot, kv.Key, Source(kv.Value), now, ok ? "yes" : "no");
                else Log("host: board seen eraser={0} witness={1} victim={2} source={3} t={4:0.0} accepted={5}", slot, kv.Key, a.Target, Source(kv.Value), now, ok ? "yes" : "no");
            }
            if (pocket) Log("host: count pocket room={0} thief={1} bundle={2} seen_by={3} direct={4} monitor={5} camera={6} t={7:0.0}", sim.Key, slot, a.B, _holdSeen[slot].Count, direct, monitor, sim.State.CameraTurned ? "turned" : "watching", now);
            else
            {
                Log("host: board erase eraser={0} victim={1} seen_by={2} t={3:0.0}", slot, a.Target, _holdSeen[slot].Count, now);
                var b = sim.Room.Spot(RoomSpot.Board);
                Noise(sim, RoomNoise.Marker, b != null ? b.Point : Vector3.zero, 0.25f, slot);
            }
            _secretSeen[slot].Clear();
            foreach (var kv in _holdSeen[slot]) _secretSeen[slot].Add(kv.Key);
            _secretAt[slot] = now;
            _secretKind[slot] = pocket ? RoomActs.Pocket : RoomActs.Erase;
            _secretTarget[slot] = pocket ? a.B : a.Target;
            ClearHold(slot);
            // (the hand on the colleagues' screens is still moving for a moment: no ghost hold after it)
            _pose[slot].Act = RoomActs.None;
        }

        static string Source(int s) { return s == LineWitness.Monitor ? "monitor" : "direct"; }

        void ClearHold(int slot)
        {
            _holdSeen[slot].Clear();
            _holdSince[slot] = -1;
            _holdAct[slot] = 0;
        }

        /// <summary>Who sees the actor of a secret hold right now (the strongest way counts: directly beats the monitor).</summary>
        void Collect(Sim sim, int actor)
        {
            if (!_has[actor]) return;
            foreach (int o in sim.Members)
            {
                if (o == actor || !_has[o]) continue;
                int w = SeenHow(sim, o, actor, _holdAct[actor]);
                if (w < 0) continue;
                int had;
                if (!_holdSeen[actor].TryGetValue(o, out had) || w < had) _holdSeen[actor][o] = w;
            }
        }

        void LateWitnesses(ILineEngine e, Sim sim, int actor, double now)
        {
            if (!_has[actor]) return;
            foreach (int o in sim.Members)
            {
                if (o == actor || !_has[o] || _secretSeen[actor].Contains(o)) continue;
                int w = SeenHow(sim, o, actor, _secretKind[actor]);
                if (w < 0) continue;
                _secretSeen[actor].Add(o);
                bool ok = e.ReportSeen(o, actor, w, now);
                if (_secretKind[actor] == RoomActs.Accept) Log("host: offer seen analyst={0} witness={1} source={2} t={3:0.0} accepted={4} late=yes", actor, o, Source(w), now, ok ? "yes" : "no");
                else if (_secretKind[actor] == RoomActs.Pocket) Log("host: count seen thief={0} witness={1} source={2} t={3:0.0} accepted={4} late=yes", actor, o, Source(w), now, ok ? "yes" : "no");
                else Log("host: board seen eraser={0} witness={1} victim={2} source={3} t={4:0.0} accepted={5} late=yes", actor, o, _secretTarget[actor], Source(w), now, ok ? "yes" : "no");
            }
        }

        // ------------------------------------------------------------------ commands (pick up, put down, throw, use)

        public void OnCommand(int slot, byte[] packet, int weekId)
        {
            int week, arg;
            byte cmd;
            Vector3 point;
            float yaw, pitch;
            if (!_active || slot < 0 || slot >= N || !RoomSync.UnpackCommand(packet, out week, out cmd, out arg, out point, out yaw, out pitch) || week != (weekId & 0xFF)) return;
            var sim = SimOf(slot);
            if (sim == null || !_has[slot]) return;
            Command(sim, slot, cmd, arg, yaw, pitch);
        }

        void Command(Sim sim, int slot, byte cmd, int arg, float yaw, float pitch)
        {
            var st = sim.State;
            var room = sim.Room;
            var p = _pose[slot];
            bool play = _engine != null && _engine.Phase == LinePhase.TaskPlay;
            float t = Time.unscaledTime;
            switch (cmd)
            {
                case RoomCmd.PickUp:
                {
                    if (st.CarriedBy(slot) != null) return;
                    if (arg >= 200) { if (arg - 200 == RoomSpot.Basket) TakeBall(sim, slot, p); return; }
                    var it = st.Item(arg);
                    if (it == null || it.State == RoomItem.Carried || it.State == RoomItem.Machine) return;
                    if (it.Kind == RoomItem.KindBundle && (!play || it.State == RoomItem.Home && !st.VaultOpen)) return;
                    if (it.Kind == RoomItem.KindBall && it.State == RoomItem.Home) return;
                    if (!OfferMayPick(it)) return;
                    if (Flat(p.Pos, it.Pos) > 2.7f) return;
                    bool fromDesk = it.State == RoomItem.Placed;
                    it.State = RoomItem.Carried;
                    it.Carrier = (sbyte)slot;
                    sim.Vel.Remove(it.Id);
                    Noise(sim, it.Kind == RoomItem.KindDuck ? RoomNoise.Squeak : RoomNoise.Pickup, it.Pos, it.Kind == RoomItem.KindDuck ? 0.55f : 0.15f, slot);
                    if (it.Kind == RoomItem.KindBundle) Log("host: count carry room={0} p={1} bundle={2} t={3:0.0}", sim.Key, slot, it.Id, HostNow());
                    if (it.Kind == RoomItem.KindContract) OfferContractTaken(sim, slot, fromDesk);
                    return;
                }
                case RoomCmd.Drop:
                case RoomCmd.Throw:
                {
                    var it = st.CarriedBy(slot);
                    if (it == null) return;
                    Vector3 dir = cmd == RoomCmd.Throw ? RoomPhysics.Dir(yaw, pitch) : RoomPhysics.Dir(p.Yaw, -10f);
                    float speed = cmd == RoomCmd.Throw ? RoomPhysics.ThrowSpeed(it.Kind) : 1.2f;
                    Vector3 from = new Vector3(p.X, RoomPhysics.HandHeight + (cmd == RoomCmd.Throw ? 0.35f : 0f), p.Z) + new Vector3(dir.x, 0f, dir.z).normalized * 0.3f;
                    it.State = RoomItem.Free;
                    it.Carrier = -1;
                    it.Pos = KeepInside(room, from);
                    sim.Vel[it.Id] = dir * speed;
                    sim.FreeSince[it.Id] = HostNow();
                    if (cmd == RoomCmd.Throw) sim.Throws++;
                    if (it.Kind == RoomItem.KindBundle) Log("host: count {0} room={1} p={2} bundle={3} t={4:0.0}", cmd == RoomCmd.Throw ? "throw" : "drop", sim.Key, slot, it.Id, HostNow());
                    return;
                }
                case RoomCmd.Use:
                {
                    var s = room.Spot(arg);
                    if (s == null) return;
                    if (Flat(p.Pos, s.Point) > s.Reach + 1.4f) return;
                    if (room.Kind == SharedRoom.KindClient && OfferUse(sim, slot, arg, t)) return;
                    if (arg == RoomSpot.Basket) { if (st.CarriedBy(slot) == null) TakeBall(sim, slot, p); return; }
                    if (arg == RoomSpot.Bell) { if (t < sim.BellNext) return; sim.BellNext = t + 0.5f; sim.Bells++; Noise(sim, RoomNoise.Bell, s.Point, 0.75f, slot); return; }
                    if (arg == RoomSpot.Printer) { if (t < sim.PrinterNext) return; sim.PrinterNext = t + 4f; st.PrinterLeft = 3f; sim.Prints++; Noise(sim, RoomNoise.Printer, s.Point, 1f, slot); return; }
                    if (arg == RoomSpot.Cooler) { sim.Drinks++; Noise(sim, RoomNoise.Glug, s.Point, 0.3f, slot); return; }
                    if (arg == RoomSpot.Coffee) { if (t < sim.CoffeeNext) return; sim.CoffeeNext = t + 3f; sim.Coffees++; Noise(sim, RoomNoise.Coffee, s.Point, 0.5f, slot); return; }
                    if (arg == RoomSpot.Vending) { if (t < sim.VendNext) return; sim.VendNext = t + 2f; sim.Vends++; Noise(sim, RoomNoise.Vend, s.Point, 0.55f, slot); return; }
                    if (arg == RoomSpot.Foosball) { if (t < sim.FoosNext) return; sim.FoosNext = t + 1f; sim.Foos++; Noise(sim, RoomNoise.Foosball, s.Point, 0.5f, slot); return; }
                    if (RoomSpot.IsChair(arg))
                    {
                        int i = arg - RoomSpot.Chair0;
                        if (i < 0 || i >= st.Chairs.Length || Flat(p.Pos, new Vector3(st.Chairs[i].Pos.x, 0f, st.Chairs[i].Pos.y)) > 2.2f) return;
                        sim.ChairSpin[i] = 900f * (UnityEngine.Random.value < 0.5f ? 1f : -1f);
                        sim.Spins++;
                        Noise(sim, RoomNoise.ChairSpin, new Vector3(st.Chairs[i].Pos.x, 0.5f, st.Chairs[i].Pos.y), 0.3f, slot);
                    }
                    return;
                }
                case RoomCmd.Print:
                    OfferPrint(sim, slot);
                    return;
            }
        }

        /// <summary>A paper ball from the basket (one each 1.5 s per person; all six out: the oldest one lying around comes back).</summary>
        void TakeBall(Sim sim, int slot, RoomPose p)
        {
            float t = Time.unscaledTime;
            if (t < _ballNext[slot]) return;
            var b = sim.Room.Spot(RoomSpot.Basket);
            if (b == null || Flat(p.Pos, b.Point) > b.Reach + 1.2f) return;
            RoomItem pick = null;
            double oldest = double.MaxValue;
            foreach (var it in sim.State.Items)
            {
                if (it.Kind != RoomItem.KindBall) continue;
                if (it.State == RoomItem.Home) { pick = it; break; }
                double since;
                if (it.State == RoomItem.Free && sim.FreeSince.TryGetValue(it.Id, out since) && since < oldest) { oldest = since; pick = it; }
            }
            if (pick == null) return;
            _ballNext[slot] = t + 1.5f;
            pick.State = RoomItem.Carried;
            pick.Carrier = (sbyte)slot;
            sim.Vel.Remove(pick.Id);
            Noise(sim, RoomNoise.Pickup, b.Point, 0.15f, slot);
        }

        static Vector3 KeepInside(SharedRoom room, Vector3 p)
        {
            p.x = Mathf.Clamp(p.x, room.Min.x + 0.1f, room.Max.x - 0.1f);
            p.z = Mathf.Clamp(p.z, room.Min.y + 0.1f, room.Max.y - 0.1f);
            p.y = Mathf.Clamp(p.y, 0.05f, SharedRoom.Ceiling - 0.1f);
            return p;
        }

        // ------------------------------------------------------------------ noises

        void Noise(Sim sim, byte kind, Vector3 at, float loud, int actor, byte arg = 0)
        {
            var fx = new RoomFx { Kind = kind, Key = sim.Key, Pos = at, Loudness = loud, Actor = actor, Arg = arg };
            // the members hear it (their client plays the sound); the host's bots may turn to look
            if (_session != null && _slots != null)
            {
                byte[] pkt = null;
                foreach (int m in sim.Members)
                {
                    var s = _slots[m];
                    if (s == null || !s.Occupied || s.Virtual || !s.Connected) continue;
                    pkt = pkt ?? fx.Pack(_week);
                    try { _session.SendRoomFx(s.ClientId, pkt); }
                    catch (Exception ex) { Debug.LogException(ex); }
                }
            }
            if (_slots != null)
                foreach (int m in sim.Members)
                {
                    var s = _slots[m];
                    if (s != null && s.Virtual && s.Bot != null && _agents[m] != null) _agents[m].Hear(fx, m, s.Bot.Policy);
                }
        }

        // ------------------------------------------------------------------ the host's bots

        /// <summary>Before a bot decides: where its body stands, what it carries, whether a roommate (or the camera) sees it.</summary>
        public void Sense(HostLineController.Slot s)
        {
            if (s == null || s.Bot == null) return;
            var sense = new LineRoomSense();
            var sim = _active ? SimOf(s.Index) : null;
            if (sim != null && _has[s.Index])
            {
                var p = _pose[s.Index];
                var c = sim.State.CarriedBy(s.Index);
                sense.InRoom = true;
                sense.Carrying = c != null && c.Kind == RoomItem.KindBundle ? c.Id : -1;
                sense.AtMachine = sense.Carrying >= 0 && RoomAgent.AtMachine(sim.Room, p);
                sense.AtBoard = RoomAgent.AtBoard(sim.Room, p);
                sense.Watched = Watched(sim, s.Index);
                sense.OnCamera = sim.Room.CameraSees(p.Pos, sim.State.CameraTurned);
                sense.VaultOpen = sim.State.VaultOpen;
                if (sim.Room.Kind == SharedRoom.KindClient) RoomAgent.OfferSense(sim.Room, sim.State, s.Index, p, sim.Members, PoseOf, _config, sense);
                if (sim.Room.Kind == SharedRoom.KindHall) BlackoutSense(sim, s.Index, s.BotView, sense);
                foreach (int o in sim.Members)
                {
                    if (o == s.Index || !_has[o]) continue;
                    var oc = sim.State.CarriedBy(o);
                    if (oc != null && oc.Kind == RoomItem.KindBundle && !RoomAgent.AtMachine(sim.Room, _pose[o])) sense.RoommateCarrying = true;
                    if (sim.Room.InVaultAlcove(_pose[o].Pos)) sense.RoommateAtVault = true;
                }
            }
            s.Bot.SetRoomSense(sense);
        }

        /// <summary>A roommate sees the body directly (the monitor is the camera's business: a thief minding the camera
        /// keeps out of its frame; a careless one is caught on the monitor).</summary>
        bool Watched(Sim sim, int slot)
        {
            foreach (int o in sim.Members)
                if (o != slot && _has[o] && sim.Room.Sees(_pose[o].Pos, _pose[o].Yaw, _pose[o].Pitch, _pose[slot].Pos, _config)) return true;
            return false;
        }

        RoomPose? PoseOf(int slot) { return slot >= 0 && slot < N && _has[slot] ? _pose[slot] : (RoomPose?)null; }

        // ------------------------------------------------------------------ per frame (15 Hz)

        public void Update(ILineEngine e, HostLineController.Slot[] slots, NetSession session, double now)
        {
            _engine = e;
            _session = session;
            _slots = slots;
            float t = Time.unscaledTime;
            if (t < _next) return;
            float dt = _next > 0f ? Mathf.Clamp(t - (_next - RoomSync.Interval), 0.02f, 0.25f) : RoomSync.Interval;
            _next = t + RoomSync.Interval;
            Refresh(e, now);
            if (!_active) return;
            bool play = e.Phase == LinePhase.TaskPlay;
            foreach (var kv in _sims)
            {
                var sim = kv.Value;
                var room = sim.Room;
                // the host's bots walk, carry, hold
                foreach (int m in sim.Members)
                {
                    var s = slots[m];
                    if (s == null || !s.Occupied || !s.Virtual || s.Bot == null) continue;
                    var agent = _agents[m] ?? (_agents[m] = new RoomAgent());
                    var view = s.BotView ?? e.BuildView(m, now);
                    _input.Room = room;
                    _input.State = sim.State;
                    _input.View = view;
                    _input.Bot = s.Bot;
                    _input.Slot = m;
                    _input.Members.Clear();
                    _input.Members.AddRange(sim.Members);
                    _input.PoseOf = PoseOf;
                    int me = m;
                    var simRef = sim;
                    _input.Command = (cmd, arg, point, yaw, pitch) => Command(simRef, me, cmd, arg, yaw, pitch);
                    _input.Now = now;
                    _input.Dt = dt;
                    _input.Watched = _has[m] && Watched(sim, m);
                    _input.OnCamera = _has[m] && room.CameraSees(_pose[m].Pos, sim.State.CameraTurned);
                    try { agent.Tick(_input); }
                    catch (Exception ex) { Debug.LogException(ex); }
                    var p = agent.Pose;
                    var c = sim.State.CarriedBy(m);
                    p.Carry = c != null ? (sbyte)c.Id : (sbyte)-1;
                    _pose[m] = p;
                    _has[m] = true;
                    _poseAt[m] = t;
                    NoteHold(m, p.Act, p.ActTarget, now);
                }
                if (play) Vault(sim, dt, now);
                Physics(sim, dt, now);
                Chairs(sim, dt);
                sim.State.PrinterLeft = Mathf.Max(0f, sim.State.PrinterLeft - dt);
                if (play) SealCheck(e, sim, now);
                if (play && sim.Room.Kind == SharedRoom.KindHall) { BoardLockCheck(e, sim, now); BlackoutTick(e, sim, now); }
                if (sim.Room.Kind == SharedRoom.KindClient) OfferTick(e, sim, dt, now, play);
                // who sees a secret hold while it runs, and who turns just in time to see its end (the grace)
                foreach (int m in sim.Members)
                {
                    if (!play) continue;
                    if (_holdSince[m] >= 0 && RoomActs.Secret(_holdAct[m]) && RoomActs.Secret(_pose[m].Act)) Collect(sim, m);
                    if (now - _secretAt[m] < SecretGrace) LateWitnesses(e, sim, m, now);
                }
            }
            if (session != null) Send(slots, session);
        }

        // ------------------------------------------------------------------ the vault and the camera

        void Vault(Sim sim, float dt, double now)
        {
            var room = sim.Room;
            var st = sim.State;
            if (room.Kind != SharedRoom.KindVault) return;
            // the locks: a body at each one, turning it (two different people at once open it; alone, one takes 3 s)
            st.LockL = Holder(sim, RoomSpot.LockL, RoomActs.Lock, 1.9f);
            st.LockR = Holder(sim, RoomSpot.LockR, RoomActs.Lock, 1.9f);
            if (st.LockL >= 0 && st.LockL != sim.LastLockL || st.LockR >= 0 && st.LockR != sim.LastLockR)
            {
                var s = room.Spot(st.LockL >= 0 && st.LockL != sim.LastLockL ? RoomSpot.LockL : RoomSpot.LockR);
                Noise(sim, RoomNoise.LockClick, s.Point, 0.3f, st.LockL >= 0 ? st.LockL : st.LockR);
            }
            sim.LastLockL = st.LockL; sim.LastLockR = st.LockR;
            if (!st.VaultOpen)
            {
                bool both = st.LockL >= 0 && st.LockR >= 0 && st.LockL != st.LockR;
                bool alone = Present(sim) <= 1 && (st.LockL >= 0 || st.LockR >= 0);
                if (both) st.LockProgress += dt / 1.0f;
                else if (alone) st.LockProgress += dt / 3.0f;
                else st.LockProgress = Mathf.Max(0f, st.LockProgress - dt * 2f);
                if (st.LockProgress >= 1f)
                {
                    st.VaultOpen = true;
                    st.LockProgress = 1f;
                    room.SetDoorBlock(true);
                    Noise(sim, RoomNoise.Vault, room.Spot(RoomSpot.Vault).Point, 1f, -1);
                    Log("host: room vault_open room={0} by={1},{2} alone={3} t={4:0.0}", sim.Key, st.LockL, st.LockR, both ? "no" : "yes", now);
                }
            }
            // the camera: held for 2 s turns it to the wall (or back); one turn per hold
            int cam = Holder(sim, RoomSpot.Camera, RoomActs.Camera, 1.9f);
            if (sim.CamLatch >= 0 && (cam != sim.CamLatch)) sim.CamLatch = -1;
            if (cam >= 0 && cam != sim.CamLatch)
            {
                st.CamHolder = (sbyte)cam;
                st.CamProgress += dt / 2f;
                if (st.CamProgress >= 1f)
                {
                    st.CameraTurned = !st.CameraTurned;
                    st.CamProgress = 0f;
                    sim.CamLatch = cam;
                    sim.CamTurns++;
                    Noise(sim, RoomNoise.CameraTurn, room.CameraPos, 0.35f, cam);
                    Log("host: room camera room={0} turned={1} by={2} t={3:0.0}", sim.Key, st.CameraTurned ? "yes" : "no", cam, now);
                }
            }
            else
            {
                st.CamHolder = cam >= 0 ? (sbyte)cam : (sbyte)-1;
                st.CamProgress = Mathf.Max(0f, st.CamProgress - dt * 2f);
                if (cam < 0) st.CamHolder = -1;
            }
        }

        /// <summary>The member holding <paramref name="act"/> at a spot (within reach of its point), -1 none.</summary>
        sbyte Holder(Sim sim, int spot, byte act, float reach)
        {
            var s = sim.Room.Spot(spot);
            if (s == null) return -1;
            int best = -1;
            float bd = reach;
            foreach (int m in sim.Members)
            {
                if (!_has[m] || _pose[m].Act != act) continue;
                if (act == RoomActs.Lock && _pose[m].ActTarget != spot) continue;
                float d = Flat(_pose[m].Pos, s.Point);
                if (d <= bd) { bd = d; best = m; }
            }
            return (sbyte)best;
        }

        int Present(Sim sim)
        {
            int n = 0;
            float t = Time.unscaledTime;
            foreach (int m in sim.Members)
            {
                var s = _slots != null ? _slots[m] : null;
                bool on = s != null && s.Occupied && (s.Virtual || s.Connected);
                if (on && _has[m] && t - _poseAt[m] < 3f) n++;
            }
            return n;
        }

        void SealCheck(ILineEngine e, Sim sim, double now)
        {
            if (sim.SealedSeen || sim.Room.Kind != SharedRoom.KindVault || sim.Members.Count == 0) return;
            var v = e.BuildView(sim.Members[0], now);
            if (v.Task == null || v.Task.Count == null || !v.Task.Count.Sealed) return;
            sim.SealedSeen = true;
            Noise(sim, RoomNoise.Seal, sim.Room.MachineOut, 1f, -1);
            Log("host: count sealed room={0} bundles={1} t={2:0.0}", sim.Key, v.Task.Count.RoomBundles, now);
        }

        void BoardLockCheck(ILineEngine e, Sim sim, double now)
        {
            if (_boardLocked || sim.Members.Count == 0) return;
            var v = e.BuildView(sim.Members[0], now);
            var b = v.Task != null ? v.Task.Board : null;
            if (b == null || !(b.Locked || now >= b.LockAt)) return;
            _boardLocked = true;
            var names = new StringBuilder();
            foreach (int id in b.Names) { if (names.Length > 0) names.Append(','); names.Append(id); }
            _boardLockLog.Add(string.Format(CultureInfo.InvariantCulture, "host: board lock needed={0} names={1} t={2:0.0}", b.Needed, names.Length > 0 ? names.ToString() : "-", now));
        }

        // ------------------------------------------------------------------ items (host physics) and chairs

        void Physics(Sim sim, float dt, double now)
        {
            var room = sim.Room;
            foreach (var it in sim.State.Items)
            {
                if (it.State == RoomItem.Carried)
                {
                    if (it.Carrier >= 0 && _has[it.Carrier])
                    {
                        var p = _pose[it.Carrier];
                        var f = RoomPhysics.Dir(p.Yaw, 0f);
                        it.Pos = new Vector3(p.X + f.x * 0.36f, RoomPhysics.HandHeight, p.Z + f.z * 0.36f);
                        it.Yaw = p.Yaw;
                    }
                    else { it.State = RoomItem.Free; it.Carrier = -1; sim.Vel[it.Id] = Vector3.zero; }
                    continue;
                }
                Vector3 v;
                if (it.State != RoomItem.Free || !sim.Vel.TryGetValue(it.Id, out v)) continue;
                const int Sub = 3;
                float h = dt / Sub;
                float r = it.Kind == RoomItem.KindBundle ? 0.06f : it.Kind == RoomItem.KindBall ? 0.065f : 0.07f;
                bool rest = false;
                for (int k = 0; k < Sub && !rest; k++)
                {
                    Vector3 prev = it.Pos;
                    v += Vector3.down * RoomPhysics.Gravity * h;
                    Vector3 pos = it.Pos + v * h;
                    float hit = 0f;
                    // walls, ceiling, floor
                    if (pos.x < room.Min.x + r) { pos.x = room.Min.x + r; hit = Mathf.Max(hit, -v.x); v.x = -v.x * 0.45f; }
                    if (pos.x > room.Max.x - r) { pos.x = room.Max.x - r; hit = Mathf.Max(hit, v.x); v.x = -v.x * 0.45f; }
                    if (pos.z < room.Min.y + r) { pos.z = room.Min.y + r; hit = Mathf.Max(hit, -v.z); v.z = -v.z * 0.45f; }
                    if (pos.z > room.Max.y - r) { pos.z = room.Max.y - r; hit = Mathf.Max(hit, v.z); v.z = -v.z * 0.45f; }
                    if (pos.y > SharedRoom.Ceiling - r) { pos.y = SharedRoom.Ceiling - r; hit = Mathf.Max(hit, v.y); v.y = -v.y * 0.3f; }
                    bool ground = false;
                    if (pos.y < r) { pos.y = r; hit = Mathf.Max(hit, -v.y); v.y = -v.y * 0.35f; v.x *= 0.75f; v.z *= 0.75f; ground = true; }
                    // furniture boxes: out along the shallowest side
                    foreach (var b in room.Solids)
                    {
                        Vector3 mn = b.min - Vector3.one * r, mx = b.max + Vector3.one * r;
                        if (pos.x <= mn.x || pos.x >= mx.x || pos.y <= mn.y || pos.y >= mx.y || pos.z <= mn.z || pos.z >= mx.z) continue;
                        float px0 = pos.x - mn.x, px1 = mx.x - pos.x, py0 = pos.y - mn.y, py1 = mx.y - pos.y, pz0 = pos.z - mn.z, pz1 = mx.z - pos.z;
                        float m = Mathf.Min(px0, px1, Mathf.Min(py0, py1, Mathf.Min(pz0, pz1)));
                        if (m == py1) { pos.y = mx.y; hit = Mathf.Max(hit, -v.y); v.y = -v.y * 0.3f; v.x *= 0.7f; v.z *= 0.7f; ground = true; }
                        else if (m == py0) { pos.y = mn.y; hit = Mathf.Max(hit, v.y); v.y = -v.y * 0.3f; }
                        else if (m == px0) { pos.x = mn.x; hit = Mathf.Max(hit, v.x); v.x = -v.x * 0.45f; }
                        else if (m == px1) { pos.x = mx.x; hit = Mathf.Max(hit, -v.x); v.x = -v.x * 0.45f; }
                        else if (m == pz0) { pos.z = mn.z; hit = Mathf.Max(hit, v.z); v.z = -v.z * 0.45f; }
                        else { pos.z = mx.z; hit = Mathf.Max(hit, -v.z); v.z = -v.z * 0.45f; }
                    }
                    // the hoop: down through the rim
                    if (it.Kind != RoomItem.KindBundle && prev.y >= room.HoopRim.y && pos.y < room.HoopRim.y && v.y < 0f
                        && new Vector2(pos.x - room.HoopRim.x, pos.z - room.HoopRim.z).magnitude < room.HoopRadius)
                    {
                        sim.State.HoopTally = (byte)Mathf.Min(255, sim.State.HoopTally + 1);
                        sim.Swishes++;
                        Noise(sim, RoomNoise.Swish, room.HoopRim, 0.55f, -1);
                        it.Pos = new Vector3(room.HoopRim.x, 0.35f, room.HoopRim.z);
                        sim.Vel.Remove(it.Id);
                        if (it.Kind == RoomItem.KindBall) it.State = RoomItem.Home;
                        rest = true;
                        break;
                    }
                    it.Pos = pos;
                    if (hit > 1.4f)
                    {
                        float last;
                        float tt = Time.unscaledTime;
                        if (!sim.LastImpact.TryGetValue(it.Id, out last) || tt - last > 0.18f)
                        {
                            sim.LastImpact[it.Id] = tt;
                            float loud = Mathf.Clamp01(hit / 7f);
                            byte kind = it.Kind == RoomItem.KindDuck ? RoomNoise.Squeak : it.Kind == RoomItem.KindBundle ? RoomNoise.BundleThud : RoomNoise.Impact;
                            Noise(sim, kind, pos, it.Kind == RoomItem.KindBall ? 0.25f + 0.35f * loud : 0.4f + 0.5f * loud, -1);
                        }
                    }
                    if (ground && v.sqrMagnitude < 0.04f) { v = Vector3.zero; rest = true; }
                }
                if (it.State != RoomItem.Free) continue;
                if (rest) sim.Vel.Remove(it.Id); else sim.Vel[it.Id] = v;
                if (v.sqrMagnitude > 0.01f) it.Yaw += 360f * dt * Mathf.Clamp01(v.magnitude / 4f);
            }
        }

        void Chairs(Sim sim, float dt)
        {
            var st = sim.State;
            var room = sim.Room;
            for (int i = 0; i < st.Chairs.Length; i++)
            {
                var c = st.Chairs[i];
                // bodies push the chair (it rolls on)
                foreach (int m in sim.Members)
                {
                    if (!_has[m]) continue;
                    Vector2 d = c.Pos - _pose[m].Pos;
                    float dist = d.magnitude;
                    const float Reach = SharedRoom.BodyRadius + 0.3f;
                    if (dist >= Reach || dist < 1e-4f) continue;
                    Vector2 push = d / dist * (Reach - dist);
                    c.Pos += push;
                    sim.ChairVel[i] += push / Mathf.Max(dt, 0.02f) * 0.6f;
                    sim.ChairSpin[i] += (UnityEngine.Random.value - 0.5f) * 90f;
                }
                if (sim.ChairVel[i].magnitude > 2.5f) sim.ChairVel[i] = sim.ChairVel[i].normalized * 2.5f;
                c.Pos += sim.ChairVel[i] * dt;
                sim.ChairVel[i] *= Mathf.Exp(-2.6f * dt);
                Vector2 before = c.Pos;
                c.Pos = room.Resolve(c.Pos, 0.3f);
                if ((c.Pos - before).sqrMagnitude > 1e-6f) sim.ChairVel[i] *= -0.3f;
                // chairs bump each other
                for (int j = 0; j < st.Chairs.Length; j++)
                {
                    if (j == i) continue;
                    Vector2 d = c.Pos - st.Chairs[j].Pos;
                    float dist = d.magnitude;
                    if (dist < 0.6f && dist > 1e-4f) c.Pos += d / dist * (0.6f - dist) * 0.5f;
                }
                c.Yaw = Mathf.Repeat(c.Yaw + sim.ChairSpin[i] * dt, 360f);
                sim.ChairSpin[i] *= Mathf.Exp(-0.9f * dt);
                st.Chairs[i] = c;
            }
        }

        // ------------------------------------------------------------------ sending

        readonly List<int> _ids = new List<int>();
        readonly List<RoomPose> _poses = new List<RoomPose>();

        void Send(HostLineController.Slot[] slots, NetSession session)
        {
            foreach (var kv in _sims)
            {
                var sim = kv.Value;
                byte[] state = null;
                foreach (int m in sim.Members)
                {
                    var s = slots[m];
                    if (s == null || !s.Occupied || s.Virtual || !s.Connected) continue;
                    _ids.Clear(); _poses.Clear();
                    foreach (int o in sim.Members)
                    {
                        if (o == m || !_has[o]) continue;
                        var p = _pose[o];
                        // a secret act only to whoever sees it right now (directly or on the monitor)
                        if (RoomActs.Secret(p.Act) && !(_has[m] && SeenHow(sim, m, o, p.Act) >= 0)) { p.Act = RoomActs.None; p.ActTarget = 0; }
                        // the makas's snip: never (nothing is seen in the holder's hands)
                        if (p.Act == RoomActs.Snip) { p.Act = RoomActs.None; p.ActTarget = 0; }
                        _ids.Add(o); _poses.Add(p);
                    }
                    state = state ?? RoomSync.PackState(_week, sim.State);
                    try
                    {
                        if (_ids.Count > 0) session.SendRoomPoses(s.ClientId, RoomSync.PackDown(_week, _ids, _poses));
                        session.SendRoomState(s.ClientId, state);
                    }
                    catch (Exception ex) { Debug.LogException(ex); }
                }
            }
        }

        // ------------------------------------------------------------------ voice and the log

        /// <summary>Room voice: a person's mouth in the world (rooms stand far apart: nobody hears another room).</summary>
        public bool TryWorldPosition(int slot, out Vector3 world)
        {
            world = default;
            if (!_active || slot < 0 || slot >= N || !_has[slot] || _key[slot] < 0) return false;
            world = SharedRooms.Origin(_key[slot]) + new Vector3(_pose[slot].X, 0f, _pose[slot].Z);
            return true;
        }

        void Log(string format, params object[] args) { _log.Add(string.Format(CultureInfo.InvariantCulture, format, args)); }

        /// <summary>One line per room of the task that ends (what happened in it, the toys included).</summary>
        void Summarize()
        {
            foreach (var kv in _sims)
            {
                var s = kv.Value;
                _log.Add(string.Format(CultureInfo.InvariantCulture, "host: room summary room={0} kind={1} members={2} vault={3} camera_turns={4} throws={5} swishes={6} bells={7} prints={8} drinks={9} spins={10} coffee={11} vend={12} foos={13}",
                    s.Key, s.Room.Kind == SharedRoom.KindHall ? "hall" : s.Room.Kind == SharedRoom.KindClient ? "client" : "vault", string.Join(",", s.Members), s.State.VaultOpen ? "open" : "closed", s.CamTurns, s.Throws, s.Swishes,
                    s.Bells, s.Prints, s.Drinks, s.Spins, s.Coffees, s.Vends, s.Foos));
                if (s.Room.Kind == SharedRoom.KindClient) OfferSummary(s);
            }
        }

        /// <summary>At the results (the secrets are public then): every room event, the witnesses, the toys.</summary>
        public void WriteLog(Action<string> write)
        {
            Summarize();
            _sims.Clear();
            _active = false;
            _week = _task = -1;
            foreach (var l in _log) write(l);
            foreach (var l in _boardLockLog) write(l);
            _log.Clear();
            _boardLockLog.Clear();
        }
    }
}
