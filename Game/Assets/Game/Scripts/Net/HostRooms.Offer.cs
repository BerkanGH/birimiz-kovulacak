using System;
using System.Collections.Generic;
using BirimizKovulacak.Core;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Host side of Müşteri Teklifi's client rooms (docs/V6_SHARED_ROOMS.md). The terminal: an Analist logs in with a 2 s
    /// hold (the Login verb), the client's file then stays open while that Analist stands at the terminal facing it (E
    /// closes it; a later E opens it again); one file at a time. Whoever else can read the screen (≤ 4 m, in front of it,
    /// in the view cone, nothing in between: <see cref="SharedRoom.ReadsScreen"/>) is reported to the engine
    /// (<see cref="LineRoomFact.SawFile"/>); an accept (R held at my own open file) is seen by exactly those readers. From
    /// the open file the Analist prints the contract (3 s), which then lies in the printer's tray; carried to the client's
    /// desk and put down (E) it is reported (<see cref="LineRoomFact.Contract"/>; taken away again: 0). The coffee machine
    /// brews a cup (3 s) once; put on the desk it is the coffee (<see cref="LineRoomFact.Coffee"/>). A Satışçı within
    /// <see cref="LineConfig.OfferNearRange"/> of the client's head is near (<see cref="LineRoomFact.Near"/>, reported on
    /// every change). The price board and the bell need the body at them (<see cref="OfferAllow"/>).
    /// </summary>
    public sealed partial class HostRooms
    {
        readonly bool[] _loggedIn = new bool[N], _fileClosed = new bool[N];
        readonly double[] _fileAway = new double[N];
        /// <summary>How far from the terminal's stand the Analist may be with the file open.</summary>
        const float TerminalReach = 1.3f;

        void OfferClear()
        {
            for (int i = 0; i < N; i++) { _loggedIn[i] = false; _fileClosed[i] = true; _fileAway[i] = -1; }
        }

        void OfferItems(Sim s, SharedRoom room)
        {
            s.State.Items.Add(new RoomItem { Id = RoomItem.Contract, Kind = RoomItem.KindContract, State = RoomItem.Home, Pos = room.PrintTray, Yaw = -90f });
            s.State.Items.Add(new RoomItem { Id = RoomItem.Cup, Kind = RoomItem.KindCoffee, State = RoomItem.Home, Pos = room.CoffeeTray });
            s.State.FileOpenBy = -1;
            s.State.BrewLeft = 0f;
        }

        /// <summary>How an observer sees an act: the commission's accept only on the open file's screen (whoever reads it),
        /// anything else the room's sight (<see cref="SharedRoom.Witness"/>). -1: not at all.</summary>
        int SeenHow(Sim sim, int observer, int actor, byte act)
        {
            if (!_has[observer] || !_has[actor]) return -1;
            var o = _pose[observer];
            if (act == RoomActs.Accept)
                return sim.State.FileOpenBy == actor && sim.Room.ReadsScreen(o.Pos, o.Yaw, o.Pitch, _config) ? LineWitness.Direct : -1;
            return sim.Room.Witness(o, _pose[actor].Pos, sim.State.CameraTurned, _config);
        }

        static bool OfferMayPick(RoomItem it)
        {
            if (it.Kind != RoomItem.KindContract && it.Kind != RoomItem.KindCoffee) return true;
            if (it.State == RoomItem.Home) return false; // not printed / brewed yet
            return !(it.Kind == RoomItem.KindCoffee && it.State == RoomItem.Placed); // the client has its coffee
        }

        // ------------------------------------------------------------------ the verbs need the body

        bool OfferAllow(int slot, LineAction a, double now)
        {
            var sim = SimOf(slot);
            if (sim == null || !_has[slot] || sim.Room.Kind != SharedRoom.KindClient) return false;
            var p = _pose[slot];
            var room = sim.Room;
            var c = _config;
            switch (a.A)
            {
                case LineOffer.Login:
                    return RoomAgent.AtTerminal(room, p, 1.6f) && HoldSeen(slot, RoomActs.Login, -1, c != null ? c.OfferLoginHold : 2f, now);
                case LineOffer.Accept:
                    return sim.State.FileOpenBy == slot && HoldSeen(slot, RoomActs.Accept, -1, c != null ? c.OfferAcceptHold : 1.5f, now);
                case LineOffer.Claim:
                {
                    var s = room.Spot(RoomSpot.NoteBoard);
                    return s != null && Flat(p.Pos, s.Point) <= 3.4f && HoldSeen(slot, RoomActs.Claim, a.B, 1f, now);
                }
                case LineOffer.Price:
                {
                    var s = room.Spot(RoomSpot.PriceUp);
                    return s != null && Flat(p.Pos, s.Point) <= 3.0f;
                }
                case LineOffer.Bell:
                {
                    var s = room.Spot(RoomSpot.DealBell);
                    return s != null && Flat(p.Pos, s.Point) <= 2.7f;
                }
            }
            return false;
        }

        void OfferAfter(ILineEngine e, Sim sim, int slot, LineAction a, double now)
        {
            var room = sim.Room;
            switch (a.A)
            {
                case LineOffer.Login:
                    _loggedIn[slot] = true;
                    _fileClosed[slot] = false;
                    Noise(sim, RoomNoise.Keys, room.ScreenPos, 0.35f, slot);
                    Log("host: offer login room={0} p={1} t={2:0.0}", sim.Key, slot, now);
                    ClearHold(slot);
                    return;
                case LineOffer.Claim:
                {
                    var s = room.Spot(RoomSpot.NoteBoard);
                    Noise(sim, RoomNoise.Marker, s != null ? s.Point : Vector3.zero, 0.35f, slot);
                    Log("host: offer claim room={0} p={1} value={2} t={3:0.0}", sim.Key, slot, a.B, now);
                    ClearHold(slot);
                    return;
                }
                case LineOffer.Price:
                {
                    var s = room.Spot(RoomSpot.PriceUp);
                    Noise(sim, RoomNoise.Flap, s != null ? s.Point : Vector3.zero, 0.4f, slot);
                    Log("host: offer price room={0} p={1} value={2} t={3:0.0}", sim.Key, slot, a.B, now);
                    return;
                }
                case LineOffer.Bell:
                {
                    var v = e.BuildView(slot, now);
                    var ov = v.Task != null ? v.Task.Offer : null;
                    bool deal = ov != null && ov.Deal;
                    var s = room.Spot(RoomSpot.DealBell);
                    Noise(sim, RoomNoise.DealBell, s != null ? s.Point : Vector3.zero, 1f, slot, (byte)(deal ? 1 : 0));
                    Log("host: offer bell room={0} p={1} price={2} deal={3} t={4:0.0}", sim.Key, slot, ov != null ? ov.Price : -1, deal ? "yes" : "no", now);
                    return;
                }
                case LineOffer.Accept:
                {
                    // the secret act: whoever reads the screen right now sees it (and those who look within the grace)
                    Collect(sim, slot);
                    foreach (var kv in _holdSeen[slot])
                    {
                        bool ok = e.ReportSeen(kv.Key, slot, kv.Value, now);
                        Log("host: offer seen analyst={0} witness={1} source={2} t={3:0.0} accepted={4}", slot, kv.Key, Source(kv.Value), now, ok ? "yes" : "no");
                    }
                    Log("host: offer accept room={0} analyst={1} seen_by={2} t={3:0.0}", sim.Key, slot, _holdSeen[slot].Count, now);
                    _secretSeen[slot].Clear();
                    foreach (var kv in _holdSeen[slot]) _secretSeen[slot].Add(kv.Key);
                    _secretAt[slot] = now;
                    _secretKind[slot] = RoomActs.Accept;
                    _secretTarget[slot] = -1;
                    ClearHold(slot);
                    _pose[slot].Act = RoomActs.None;
                    return;
                }
            }
        }

        // ------------------------------------------------------------------ commands in a client room

        /// <summary>E on a client room's spot: the terminal (open / close my file), the client's desk (put the contract or
        /// the coffee down), the coffee machine (a cup, once). False: not handled here (the generic toys).</summary>
        bool OfferUse(Sim sim, int slot, int spot, float t)
        {
            var st = sim.State;
            var room = sim.Room;
            var p = _pose[slot];
            double now = HostNow();
            bool play = _engine != null && _engine.Phase == LinePhase.TaskPlay;
            switch (spot)
            {
                case RoomSpot.Terminal:
                {
                    if (!_loggedIn[slot] || !RoomAgent.AtTerminal(room, p, 1.6f)) return true;
                    if (st.FileOpenBy == slot)
                    {
                        _fileClosed[slot] = true;
                        st.FileOpenBy = -1;
                        Log("host: offer file close room={0} p={1} t={2:0.0}", sim.Key, slot, now);
                        return true;
                    }
                    if (st.FileOpenBy >= 0) return true; // the screen shows a colleague's file
                    _fileClosed[slot] = false;
                    Noise(sim, RoomNoise.Keys, room.ScreenPos, 0.3f, slot);
                    return true;
                }
                case RoomSpot.ClientDesk:
                {
                    var it = st.CarriedBy(slot);
                    if (it == null || it.Kind != RoomItem.KindContract && it.Kind != RoomItem.KindCoffee) return true;
                    var s = room.Spot(RoomSpot.ClientDesk);
                    if (s == null || Flat(p.Pos, s.Point) > 2.4f) return true;
                    it.State = RoomItem.Placed;
                    it.Carrier = -1;
                    sim.Vel.Remove(it.Id);
                    if (it.Kind == RoomItem.KindContract)
                    {
                        it.Pos = room.ContractSpot;
                        it.Yaw = 8f;
                        Noise(sim, RoomNoise.Paper, it.Pos, 0.4f, slot);
                        bool ok = play && _engine.ReportRoom(slot, LineRoomFact.Contract, 1, now);
                        Log("host: offer contract room={0} p={1} on=1 t={2:0.0} accepted={3}", sim.Key, slot, now, ok ? "yes" : "no");
                    }
                    else
                    {
                        it.Pos = room.CoffeeSpot;
                        it.Yaw = 200f;
                        Noise(sim, RoomNoise.Glug, it.Pos, 0.3f, slot);
                        bool ok = play && _engine.ReportRoom(slot, LineRoomFact.Coffee, 1, now);
                        Log("host: offer coffee room={0} p={1} t={2:0.0} accepted={3}", sim.Key, slot, now, ok ? "yes" : "no");
                    }
                    return true;
                }
                case RoomSpot.Coffee:
                {
                    if (t < sim.CoffeeNext) return true;
                    sim.CoffeeNext = t + 3f;
                    sim.Coffees++;
                    var s = room.Spot(RoomSpot.Coffee);
                    Noise(sim, RoomNoise.Coffee, s != null ? s.Point : room.CoffeeTray, 0.5f, slot);
                    var cup = st.Item(RoomItem.Cup);
                    if (cup != null && cup.State == RoomItem.Home && st.BrewLeft <= 0f)
                    {
                        st.BrewLeft = 3f;
                        sim.Brews++;
                        Log("host: offer brew room={0} p={1} t={2:0.0}", sim.Key, slot, now);
                    }
                    return true;
                }
            }
            return false;
        }

        /// <summary>From my open file: the contract (once; it comes out of the printer 3 s later).</summary>
        void OfferPrint(Sim sim, int slot)
        {
            var st = sim.State;
            if (sim.Room.Kind != SharedRoom.KindClient || st.FileOpenBy != slot || sim.PrintAt > 0) return;
            var c = st.Item(RoomItem.Contract);
            if (c == null || c.State != RoomItem.Home) return;
            double now = HostNow();
            sim.PrintAt = now + 3.0;
            st.PrinterLeft = 3f;
            sim.ContractPrints++;
            var ps = sim.Room.Spot(RoomSpot.Printer);
            Noise(sim, RoomNoise.Printer, ps != null ? ps.Point : sim.Room.PrintTray, 0.8f, slot);
            Log("host: offer print room={0} p={1} t={2:0.0}", sim.Key, slot, now);
        }

        /// <summary>The contract picked up: off the desk it no longer counts.</summary>
        void OfferContractTaken(Sim sim, int slot, bool fromDesk)
        {
            if (!fromDesk) return;
            double now = HostNow();
            bool ok = _engine != null && _engine.Phase == LinePhase.TaskPlay && _engine.ReportRoom(slot, LineRoomFact.Contract, 0, now);
            Log("host: offer contract room={0} p={1} on=0 t={2:0.0} accepted={3}", sim.Key, slot, now, ok ? "yes" : "no");
        }

        // ------------------------------------------------------------------ per frame

        void OfferTick(ILineEngine e, Sim sim, float dt, double now, bool play)
        {
            var room = sim.Room;
            var st = sim.State;
            // the open file follows its Analist: at the terminal, facing it, not closed (a moment's grace to turn round)
            int open = st.FileOpenBy;
            if (open >= 0)
            {
                bool there = _has[open] && !_fileClosed[open] && RoomAgent.AtTerminal(room, _pose[open], TerminalReach);
                if (there) _fileAway[open] = -1;
                else
                {
                    if (_fileAway[open] < 0) _fileAway[open] = now;
                    if (_fileClosed[open] || now - _fileAway[open] > 0.8)
                    {
                        st.FileOpenBy = -1;
                        _fileClosed[open] = true;
                        _fileAway[open] = -1;
                        Log("host: offer file close room={0} p={1} t={2:0.0}", sim.Key, open, now);
                    }
                }
            }
            if (st.FileOpenBy < 0)
                foreach (int m in sim.Members)
                {
                    if (!_loggedIn[m] || _fileClosed[m] || !_has[m] || !RoomAgent.AtTerminal(room, _pose[m], TerminalReach)) continue;
                    st.FileOpenBy = (sbyte)m;
                    sim.FileOpens++;
                    Log("host: offer file open room={0} p={1} t={2:0.0}", sim.Key, m, now);
                    break;
                }
            // the printer and the coffee machine
            if (sim.PrintAt > 0 && now >= sim.PrintAt)
            {
                sim.PrintAt = -1;
                var c = st.Item(RoomItem.Contract);
                if (c != null && c.State == RoomItem.Home)
                {
                    c.State = RoomItem.Free;
                    c.Pos = room.PrintTray;
                    c.Yaw = -90f;
                    sim.Vel.Remove(c.Id);
                    Noise(sim, RoomNoise.Paper, c.Pos, 0.4f, -1);
                }
            }
            if (st.BrewLeft > 0f)
            {
                st.BrewLeft = Mathf.Max(0f, st.BrewLeft - dt);
                var cup = st.Item(RoomItem.Cup);
                if (st.BrewLeft <= 0f && cup != null && cup.State == RoomItem.Home)
                {
                    cup.State = RoomItem.Free;
                    cup.Pos = room.CoffeeTray;
                    sim.Vel.Remove(cup.Id);
                    Noise(sim, RoomNoise.MachineDing, cup.Pos, 0.4f, -1);
                }
            }
            if (!play || sim.Members.Count == 0) return;
            var v = e.BuildView(sim.Members[0], now);
            var ov = v.Task != null ? v.Task.Offer : null;
            if (ov == null) return;
            if (!ov.Rung)
            {
                // a Satışçı near the client (every change)
                foreach (int m in sim.Members)
                {
                    if (ov.Analysts.Contains(m)) continue;
                    bool near = _has[m] && room.NearClient(_pose[m].Pos, _config);
                    if (near == sim.Near.Contains(m)) continue;
                    if (near) sim.Near.Add(m); else sim.Near.Remove(m);
                    bool ok = e.ReportRoom(m, LineRoomFact.Near, near ? 1 : 0, now);
                    Log("host: offer near room={0} p={1} near={2} t={3:0.0} accepted={4}", sim.Key, m, near ? 1 : 0, now, ok ? "yes" : "no");
                }
                // reading over the shoulder (the engine keeps the latest reading; it says when it changed)
                int by = st.FileOpenBy;
                if (by >= 0)
                    foreach (int o in sim.Members)
                    {
                        if (o == by || !_has[o] || !room.ReadsScreen(_pose[o].Pos, _pose[o].Yaw, _pose[o].Pitch, _config)) continue;
                        if (!e.ReportRoom(o, LineRoomFact.SawFile, by, now)) continue;
                        sim.Reads++;
                        if (sim.ReadPairs.Add(o * 8 + by)) Log("host: offer read room={0} reader={1} analyst={2} t={3:0.0}", sim.Key, o, by, now);
                    }
            }
            // the client lost patience again: a sigh
            if (ov.Lost > sim.LastLost)
            {
                sim.LastLost = ov.Lost;
                sim.Sighs++;
                Noise(sim, RoomNoise.Sigh, room.ClientHead, 0.6f, -1);
                Log("host: offer patience room={0} lost={1} t={2:0.0}", sim.Key, ov.Lost, now);
            }
        }

        void OfferSummary(Sim s)
        {
            var st = s.State;
            var c = st.Item(RoomItem.Contract);
            var cup = st.Item(RoomItem.Cup);
            Log("host: offer room room={0} file_opens={1} reads={2} sighs={3} prints={4} brews={5} contract={6} cup={7}", s.Key, s.FileOpens, s.Reads, s.Sighs,
                s.ContractPrints, s.Brews, c == null ? "-" : c.State == RoomItem.Placed ? "desk" : c.State == RoomItem.Home ? "none" : "loose",
                cup == null ? "-" : cup.State == RoomItem.Placed ? "desk" : cup.State == RoomItem.Home ? "none" : "loose");
        }
    }
}
