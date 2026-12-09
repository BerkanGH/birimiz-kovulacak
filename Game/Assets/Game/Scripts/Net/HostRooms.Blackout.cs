using System.Collections.Generic;
using BirimizKovulacak.Core;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// "Elektrik Kesildi" on the host (docs/V6_SHARED_ROOMS.md §15): the engine owns the event (when the lights go out, the
    /// makas's spot, who holds it, the snips and their prim); the host checks the bodies. The makas is picked up only by a
    /// body standing at it (<see cref="SharedRoom.MakasReach"/> plus a little slack); a snip needs the holder's R held on the
    /// colleague for the snip hold (<see cref="RoomActs.Snip"/>, never forwarded to anybody: nothing is seen in the hands) and
    /// the colleague within <see cref="LineConfig.SnipRange"/> (plus slack). An accepted snip is a loud ÇAT at the victim
    /// (<see cref="RoomNoise.Snip"/>, no actor) that the whole hall hears. When the lights come back the host reports what
    /// each listener could tell (<see cref="LineRoomFact.SnipNear"/>): the victim who stood next to it at the snip, everybody
    /// else who now stands near the victim (<see cref="LineConfig.BlackoutSightRange"/>). Everything is logged at the results.
    /// </summary>
    public sealed partial class HostRooms
    {
        sealed class SnipNote
        {
            public int Holder, Victim, Amount;
            public double Time;
            public Vector2 Pos;
            public readonly List<int> NearSnip = new List<int>(), Heard = new List<int>();
        }

        readonly List<SnipNote> _snips = new List<SnipNote>();
        bool _boSeen, _boNoted;

        void BlackoutClear()
        {
            _snips.Clear();
            _boSeen = _boNoted = false;
        }

        LineBlackoutView BlackoutOf(int slot, double now)
        {
            if (_engine == null || slot < 0) return null;
            var v = _engine.BuildView(slot, now);
            return v.Task != null && v.Task.Board != null ? v.Task.Board.Blackout : null;
        }

        /// <summary>The makas needs the body at it; a snip the held R and the colleague in reach.</summary>
        bool BlackoutAllow(int slot, LineAction a, double now)
        {
            var sim = SimOf(slot);
            if (sim == null || sim.Room.Kind != SharedRoom.KindHall || !_has[slot]) return false;
            var p = _pose[slot];
            if (a.A == LineBlackout.Grab)
            {
                var bo = BlackoutOf(slot, now);
                if (bo == null) return true; // (the engine says why)
                return sim.Room.ToMakas(p.Pos, bo.Spot) <= SharedRoom.MakasReach + 0.7f;
            }
            if (a.A == LineBlackout.Snip)
            {
                int t = a.Target;
                if (t < 0 || t >= N || !sim.Members.Contains(t) || !_has[t]) return false;
                float range = _config != null ? _config.SnipRange : 1.5f;
                if ((_pose[t].Pos - p.Pos).magnitude > range + 0.5f) return false;
                return HoldSeen(slot, RoomActs.Snip, t, _config != null ? _config.SnipHold : 0.8f, now);
            }
            return true;
        }

        /// <summary>After an accepted grab / snip: the log, the ÇAT, who stood near and who heard it.</summary>
        void BlackoutAfter(ILineEngine e, Sim sim, int slot, LineAction a, double now)
        {
            var p = _pose[slot];
            if (a.A == LineBlackout.Grab)
            {
                var bo = BlackoutOf(slot, now);
                Log("host: blackout grab p={0} t={1:0.0} dist={2:0.00}", slot, now, bo != null ? sim.Room.ToMakas(p.Pos, bo.Spot) : -1f);
                return;
            }
            if (a.A != LineBlackout.Snip) return;
            int victim = a.Target;
            var mine = BlackoutOf(slot, now);
            int amount = 0;
            if (mine != null) foreach (var s in mine.Mine) if (s.Victim == victim) amount = s.Amount;
            var at = _has[victim] ? _pose[victim].Pos : p.Pos;
            var note = new SnipNote { Holder = slot, Victim = victim, Amount = amount, Time = now, Pos = at };
            float sight = _config != null ? _config.BlackoutSightRange : 2.5f;
            foreach (int o in sim.Members)
            {
                if (!_has[o]) continue;
                if (o != victim && (_pose[o].Pos - at).magnitude <= sight) note.NearSnip.Add(o);
                if (o != slot && (o == victim || (_pose[o].Pos - at).magnitude <= RoomFx.HearRange)) note.Heard.Add(o);
            }
            _snips.Add(note);
            Noise(sim, RoomNoise.Snip, new Vector3(at.x, 1.0f, at.y), 1f, -1);
            Log("host: blackout snip holder={0} victim={1} amount={2} dist={3:0.00} t={4:0.0} near={5} heard={6}", slot, victim, amount,
                _has[victim] ? (_pose[victim].Pos - p.Pos).magnitude : -1f, now, Join(note.NearSnip), Join(note.Heard));
            ClearHold(slot);
            _pose[slot].Act = RoomActs.None;
        }

        static string Join(List<int> ids) { return ids.Count == 0 ? "-" : string.Join("+", ids); }

        /// <summary>Per frame in the hall: the window's start and end for the log; when the lights come back, what each
        /// listener could tell goes to the engine (the bots' weak suspicion).</summary>
        void BlackoutTick(ILineEngine e, Sim sim, double now)
        {
            if (sim.Members.Count == 0 || _engine == null) return;
            var view = _engine.BuildView(sim.Members[0], now);
            var bv = view.Task != null ? view.Task.Board : null;
            var bo = bv != null ? bv.Blackout : null;
            if (bo == null) return;
            if (!_boSeen)
            {
                _boSeen = true;
                var m = sim.Room.MakasLocal(bo.Spot);
                Log("host: blackout start={0:0.0} end={1:0.0} spot={2} at={3:0.00},{4:0.00} t={5:0.0} play={6:0.0}-{7:0.0} lock={8:0.0}", bo.Start, bo.End, bo.Spot, m.x, m.z, now,
                    view.PhaseStartTime, view.PhaseEndTime, bv.LockAt);
            }
            if (!bo.Over || _boNoted) return;
            _boNoted = true;
            float sight = _config != null ? _config.BlackoutSightRange : 2.5f;
            foreach (var n in _snips)
                foreach (int o in n.Heard)
                {
                    if (o == n.Holder) continue;
                    var near = new List<int>();
                    if (o == n.Victim) near.AddRange(n.NearSnip);
                    else if (_has[n.Victim])
                        foreach (int q in sim.Members)
                            if (q != n.Victim && q != o && _has[q] && (_pose[q].Pos - _pose[n.Victim].Pos).magnitude <= sight) near.Add(q);
                    foreach (int q in near)
                    {
                        if (q == o) continue;
                        bool ok = e.ReportRoom(o, LineRoomFact.SnipNear, q, now);
                        Log("host: blackout noted observer={0} suspect={1} victim={2} t={3:0.0} accepted={4}", o, q, n.Victim, now, ok ? "yes" : "no");
                    }
                }
            Log("host: blackout lights snips={0} t={1:0.0}", _snips.Count, now);
        }

        /// <summary>The host's bots in the dark: at the makas, who is in reach (bits), a ÇAT heard.</summary>
        void BlackoutSense(Sim sim, int slot, LineView v, LineRoomSense sense)
        {
            var bo = v != null && v.Task != null && v.Task.Board != null ? v.Task.Board.Blackout : null;
            var agent = _agents[slot];
            RoomAgent.BlackoutSense(sim.Room, bo, slot, _pose[slot], sim.Members, PoseOf, _config, agent != null && agent.HeardSnip, sense);
        }
    }
}
