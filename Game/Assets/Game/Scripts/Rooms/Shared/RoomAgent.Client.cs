using System;
using System.Collections.Generic;
using BirimizKovulacak.Core;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// A bot's body in Müşteri Teklifi's client room (docs/V6_SHARED_ROOMS.md). Its <see cref="LineBot"/> picks the goal
    /// (<see cref="LineBot.OfferGoal"/>) and sends the verbs; the body walks there and runs the errands: the terminal (log
    /// in with the held E, read, maybe the commission's held R; a Satışçı stands behind the Analist and reads over the
    /// shoulder), the note board (the claim's held E), the contract (reopen the file a moment, print, fetch it from the
    /// printer, put it on the client's desk), the coffee (brew, carry, put it down), the client (a Satışçı stands by it,
    /// turns the price board's knobs, rings the bell). The room's sense for the bot is <see cref="OfferSense"/> (the host's
    /// bots and the -bot clients alike).
    /// </summary>
    public sealed partial class RoomAgent
    {
        static readonly int[] ClientToys = { 0, 0, 1, 2, 4 };
        /// <summary>Seconds a bot Analist keeps its reopened file on the screen before it prints the contract (the sim's
        /// reopen + print wait: a Satışçı checking a claim gets its look).</summary>
        public const float ReopenSeconds = 3.5f;
        float _reopenAt = -1f, _printAt = -1f;
        bool _saidWait, _saidNote, _saidContract, _saidPrice, _saidCheck, _saidDeal;

        void ResetClient() { _reopenAt = _printAt = -1f; _saidWait = _saidNote = _saidContract = _saidPrice = _saidCheck = _saidDeal = false; }

        /// <summary>A room line once per task (on a coin, so not every bot says it).</summary>
        void SayOnce(ref bool said, int line, double chance = 0.6)
        {
            if (said) return;
            said = true;
            if (_rng.NextDouble() < chance) Say(line);
        }

        /// <summary>The body stands at the terminal (within <paramref name="reach"/> of its stand) facing the screen.</summary>
        public static bool AtTerminal(SharedRoom room, RoomPose p, float reach)
        {
            if (room == null || room.Kind != SharedRoom.KindClient) return false;
            if ((p.Pos - room.TerminalStand).magnitude > reach) return false;
            float want = Mathf.Atan2(room.ScreenPos.x - p.X, room.ScreenPos.z - p.Z) * Mathf.Rad2Deg;
            return Mathf.Abs(Mathf.DeltaAngle(p.Yaw, want)) < 60f;
        }

        /// <summary>The body stands at the note board facing it.</summary>
        public static bool AtNoteBoard(SharedRoom room, RoomPose p)
        {
            var s = room != null ? room.Spot(RoomSpot.NoteBoard) : null;
            if (s == null) return false;
            if (Mathf.Abs(p.Z - s.Point.z) > 2.0f || Mathf.Abs(p.X - s.Point.x) > 1.4f) return false;
            return Mathf.Abs(Mathf.DeltaAngle(p.Yaw, 0f)) < 60f;
        }

        /// <summary>What the client room tells a bot: at the terminal / near the client / at the note board, my file open
        /// on the screen, and whether a roommate reads that screen right now (an accept would be seen).</summary>
        public static void OfferSense(SharedRoom room, RoomState st, int me, RoomPose p, IList<int> members, Func<int, RoomPose?> poseOf, LineConfig c, LineRoomSense sense)
        {
            sense.AtTerminal = AtTerminal(room, p, 0.9f);
            sense.FileOpen = st != null && st.FileOpenBy == me;
            sense.AtClient = room.NearClient(p.Pos, c);
            sense.AtBoard = AtNoteBoard(room, p);
            bool read = false;
            if (sense.FileOpen && members != null)
                foreach (int o in members)
                {
                    if (o == me) continue;
                    var op = poseOf(o);
                    if (op.HasValue && room.ReadsScreen(op.Value.Pos, op.Value.Yaw, op.Value.Pitch, c)) read = true;
                }
            sense.Watched = read;
            sense.Carrying = -1;
            sense.AtMachine = false;
        }

        void Client(RoomAgentInput c, RoomState st, RoomItem carried, bool play, ref Vector2? goal, ref Vector3? face)
        {
            var room = c.Room;
            var bot = c.Bot;
            var ov = c.View.Task.Offer;
            if (ov == null) return;
            if (!play)
            {
                // the reveal: a cheer for a deal, else a shrug in place
                if (ov.Deal && _rng.NextDouble() < 0.02) _actUntil = _clock + 1.6f;
                if (_clock < _actUntil) _act = RoomActs.Cheer;
                return;
            }
            bool analyst = ov.Role == LineOffer.RoleAnalyst;
            // a toy in the hands while there is work: throw it away first
            if (carried != null && carried.Kind != RoomItem.KindContract && carried.Kind != RoomItem.KindCoffee) { ThrowAt(c, room.HoopRim); return; }
            // the coffee or the contract in my hands: onto the client's desk
            if (carried != null)
            {
                var d = room.Spot(RoomSpot.ClientDesk);
                if (d == null) return;
                // (west of the Satışçı's spot: a stand next to it was never reached, the bodies keep apart)
                var stand = d.Stand + new Vector2(carried.Kind == RoomItem.KindCoffee ? -0.45f : -0.2f, 0f);
                goal = stand;
                if (carried.Kind == RoomItem.KindContract) SayOnce(ref _saidContract, LineBot.SayClientContract);
                float toDesk = new Vector2(Pose.Pos.x - d.Point.x, Pose.Pos.y - d.Point.z).magnitude;
                if (Near(stand, 0.45f) || toDesk <= 1.9f) // the host puts it within 2.4 m
                {
                    face = d.Point;
                    if (_clock >= _cmdNext) { _cmdNext = _clock + 0.8f; c.Command(RoomCmd.Use, RoomSpot.ClientDesk, Vector3.zero, Pose.Yaw, Pose.Pitch); }
                }
                return;
            }
            if (ov.Rung)
            {
                if (ov.Deal) SayOnce(ref _saidDeal, LineBot.SayClientDeal, 0.5);
                Toys(c, st, ref goal, ref face);
                return;
            }
            switch (bot.OfferGoal)
            {
                case LineBot.GoalTerminal:
                    if (analyst)
                    {
                        goal = room.TerminalStand;
                        if (!Near(room.TerminalStand, 0.4f)) return;
                        face = room.ScreenPos;
                        if (bot.RoomAct == LineBot.ActLogin) _act = RoomActs.Login;
                        else if (bot.RoomAct == LineBot.ActAccept) _act = RoomActs.Accept;
                        else if (ov.LoggedIn && st.FileOpenBy < 0) OpenFile(c);
                    }
                    else
                    {
                        // over the Analist's shoulder
                        SayOnce(ref _saidCheck, LineBot.SayClientCheck, 0.5);
                        goal = room.ShoulderStand;
                        if (Near(room.ShoulderStand, 0.45f)) face = room.ScreenPos;
                    }
                    return;
                case LineBot.GoalNote:
                {
                    var s = room.Spot(RoomSpot.NoteBoard);
                    var stand = room.NoteStand + new Vector2(0.5f * (_myIndex % 2 == 0 ? -1 : 1), 0f);
                    goal = stand;
                    if (s != null && Near(stand, 0.4f))
                    {
                        face = s.Point;
                        if (bot.RoomAct == LineBot.ActClaim) { _act = RoomActs.Claim; _actTarget = (byte)Mathf.Clamp(bot.RoomActTarget, 0, 255); SayOnce(ref _saidNote, LineBot.SayClientNote); }
                    }
                    return;
                }
                case LineBot.GoalContract: ContractErrand(c, st, ov, ref goal, ref face); return;
                case LineBot.GoalCoffee: CoffeeErrand(c, st, ref goal, ref face); return;
                case LineBot.GoalClient:
                {
                    int k = analyst ? 1 + (_myIndex % Mathf.Max(1, room.ClientStands.Count - 1)) : 0;
                    var stand = room.ClientStands.Count > k ? room.ClientStands[k] : room.Spawn;
                    goal = stand;
                    if (!Near(stand, 0.45f)) return;
                    if (!analyst) SayOnce(ref _saidWait, LineBot.SayClientWait, 0.5);
                    if (bot.RoomAct == LineBot.ActPrice)
                    {
                        SayOnce(ref _saidPrice, LineBot.SayClientPrice, 0.5);
                        var s = room.Spot(ov.Price < bot.RoomActTarget || ov.Price == 0 ? RoomSpot.PriceUp : RoomSpot.PriceDown);
                        if (s != null) face = s.Point;
                        _act = RoomActs.Knob;
                        _actTarget = (byte)Mathf.Clamp(bot.RoomActTarget, 0, 255);
                    }
                    else if (bot.RoomAct == LineBot.ActBell)
                    {
                        var s = room.Spot(RoomSpot.DealBell);
                        if (s != null) face = s.Point;
                        _act = RoomActs.Ring;
                    }
                    else face = room.ClientHead;
                    return;
                }
                default:
                    Toys(c, st, ref goal, ref face);
                    return;
            }
        }

        void OpenFile(RoomAgentInput c)
        {
            if (_clock < _cmdNext) return;
            _cmdNext = _clock + 1.0f;
            c.Command(RoomCmd.Use, RoomSpot.Terminal, Vector3.zero, Pose.Yaw, Pose.Pitch);
        }

        /// <summary>The contract: reopen the file a moment, print, fetch it from the printer (or wherever it lies), and the
        /// carrying branch takes it to the desk.</summary>
        void ContractErrand(RoomAgentInput c, RoomState st, LineOfferView ov, ref Vector2? goal, ref Vector3? face)
        {
            var room = c.Room;
            var it = st.Item(RoomItem.Contract);
            if (it == null) return;
            if (it.State == RoomItem.Home)
            {
                if (_printAt >= 0f && _clock - _printAt < 7f)
                {
                    // printing: wait at the printer
                    var ps = room.Spot(RoomSpot.Printer);
                    if (ps == null) return;
                    goal = ps.Stand;
                    if (Near(ps.Stand, 0.5f)) face = ps.Point;
                    return;
                }
                goal = room.TerminalStand;
                if (!Near(room.TerminalStand, 0.4f)) { _reopenAt = -1f; return; }
                face = room.ScreenPos;
                if (st.FileOpenBy != c.Slot) { _reopenAt = -1f; if (st.FileOpenBy < 0 && ov.LoggedIn) OpenFile(c); return; }
                if (_reopenAt < 0f) _reopenAt = _clock;
                if (_clock - _reopenAt >= ReopenSeconds && _clock >= _cmdNext)
                {
                    _cmdNext = _clock + 1f;
                    c.Command(RoomCmd.Print, 0, Vector3.zero, Pose.Yaw, Pose.Pitch);
                    _printAt = _clock;
                    _reopenAt = -1f;
                }
                return;
            }
            if (it.State == RoomItem.Free) { Fetch(c, it, ref goal, ref face); return; }
            // carried by a colleague or already on the desk: back to the client
            var stand = room.ClientStands.Count > 1 ? room.ClientStands[1] : room.Spawn;
            goal = stand;
            if (Near(stand, 0.45f)) face = room.ClientHead;
        }

        void CoffeeErrand(RoomAgentInput c, RoomState st, ref Vector2? goal, ref Vector3? face)
        {
            var room = c.Room;
            var cup = st.Item(RoomItem.Cup);
            if (cup == null) return;
            if (cup.State == RoomItem.Home)
            {
                var s = room.Spot(RoomSpot.Coffee);
                if (s == null) return;
                goal = s.Stand;
                if (!Near(s.Stand, 0.45f)) return;
                face = s.Point;
                if (st.BrewLeft <= 0f && _clock >= _cmdNext)
                {
                    _cmdNext = _clock + 3.5f;
                    c.Command(RoomCmd.Use, RoomSpot.Coffee, Vector3.zero, Pose.Yaw, Pose.Pitch);
                    _actUntil = _clock + 3f;
                }
                if (_clock < _actUntil) _act = RoomActs.Brew;
                return;
            }
            if (cup.State == RoomItem.Free) { Fetch(c, cup, ref goal, ref face); return; }
            var stand = room.ClientStands.Count > 1 ? room.ClientStands[1] : room.Spawn;
            goal = stand;
        }

        /// <summary>Walk to an item lying somewhere and pick it up.</summary>
        void Fetch(RoomAgentInput c, RoomItem it, ref Vector2? goal, ref Vector3? face)
        {
            Vector2 at = new Vector2(it.Pos.x, it.Pos.z);
            Vector2 toMe = Pose.Pos - at;
            Vector2 stand = at + (toMe.sqrMagnitude > 1e-4f ? toMe.normalized * 0.6f : Vector2.right * 0.6f);
            goal = c.Room.Resolve(stand);
            if ((Pose.Pos - at).magnitude < 1.4f)
            {
                face = it.Pos;
                if (_clock >= _cmdNext) { _cmdNext = _clock + 0.7f; c.Command(RoomCmd.PickUp, it.Id, Vector3.zero, Pose.Yaw, Pose.Pitch); }
            }
        }
    }
}
