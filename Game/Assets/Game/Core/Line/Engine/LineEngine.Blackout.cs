using System;
using System.Collections.Generic;

namespace BirimizKovulacak.Core
{
    /// <summary>
    /// "Elektrik Kesildi" (shared rooms, docs/V6_SHARED_ROOMS.md §15): an event inside Nöbet Panosu. With
    /// <see cref="LineConfig.BlackoutChance"/> the hall's lights go out once during the board's play, at a seeded moment
    /// between <see cref="LineConfig.BlackoutStartMin"/> and <see cref="LineConfig.BlackoutStartMax"/> of it, for
    /// <see cref="LineConfig.BlackoutSeconds"/>, and come back at least <see cref="LineConfig.BlackoutLockMargin"/> before the
    /// board locks (a window that does not fit is shortened, down to <see cref="LineConfig.BlackoutMinSeconds"/>). In the
    /// dark the board cannot be used; everyone looks the same; voices stay. One makas lies at a seeded spot of the hall: the
    /// first to pick it up (<see cref="LineBlackout.Grab"/>; the host checks the body stands at it) holds it in secret and
    /// may snip (<see cref="LineBlackout.Snip"/>; the host checks the reach and the held R): the victim loses
    /// <see cref="LineConfig.SnipAmount"/> prim (never below 0) and the holder gains what was cut; at most
    /// <see cref="LineConfig.SnipMax"/> snips, each on a different colleague. Only the victim (never who) and the holder learn
    /// of a snip; no file comes of it. When the lights are back everyone learns how many snips there were (the dossier line
    /// <see cref="DossierKind.Snips"/>); the host may report who a player found standing near a snip it heard
    /// (<see cref="LineRoomFact.SnipNear"/>, the bots' weak suspicion). The results show everything.
    /// The draws come from a generator of its own (seeded by the match), so the rest of the match draws as before.
    /// </summary>
    internal sealed partial class LineEngine
    {
        private sealed class BlackoutState
        {
            internal double Start, End;
            internal int Spot;
            /// <summary>Tick has passed the start / the end (the events and the views went out); the dossier has its line.</summary>
            internal bool Started, Ended, Listed;
            internal int Holder = -1;
            internal double GrabAt = -1;
            internal readonly List<LineSnipView> Snips = new List<LineSnipView>();
            /// <summary>Suspicions the host reported (observer * 8 + suspect), in order.</summary>
            internal readonly List<int> Noted = new List<int>();
        }

        private BlackoutState blackout;

        /// <summary>The lights are out at <paramref name="time"/> (during the board's play).</summary>
        private bool Dark(double time)
        {
            return BoardPlay && blackout != null && blackout.Started && !blackout.Ended && time >= blackout.Start && time < blackout.End;
        }

        /// <summary>Whether, when and where: drawn when the board starts (the lock is known by then).</summary>
        private void StartBlackout(TaskState t, double time)
        {
            blackout = null;
            var r = new LineRandom(unchecked(setup.Seed * 1566083941 + 0x0B1AC7));
            double roll = r.Unit(), at = r.Unit();
            int spot = r.Index(LineBlackout.Spots);
            if (c.BlackoutChance <= 0 || roll >= c.BlackoutChance) return;
            double play = Math.Max(0, t.PlayEnd - time);
            double latestEnd = board.LockAt - Math.Max(0f, c.BlackoutLockMargin);
            double lo = time + Math.Max(0f, c.BlackoutStartMin) * play;
            double hi = time + Math.Max(c.BlackoutStartMin, c.BlackoutStartMax) * play;
            double length = Math.Max(0f, c.BlackoutSeconds);
            hi = Math.Min(hi, latestEnd - length);
            double start;
            if (hi >= lo) start = lo + at * (hi - lo);
            else
            {
                // too short a play for the whole window at its earliest moment: the darkness is shortened to fit
                start = lo;
                length = Math.Min(length, latestEnd - lo);
            }
            if (length < Math.Max(1.0, c.BlackoutMinSeconds) || start < time) return;
            blackout = new BlackoutState { Start = start, End = start + length, Spot = spot };
        }

        /// <summary>The blackout's next moment (+∞ when none is coming).</summary>
        private double BlackoutDue()
        {
            if (!BoardPlay || blackout == null || blackout.Ended) return double.PositiveInfinity;
            return blackout.Started ? blackout.End : blackout.Start;
        }

        /// <summary>The lights go out / come back (part of the rooms' clock).</summary>
        private void BlackoutStep(double time)
        {
            if (!BoardPlay || blackout == null) return;
            if (!blackout.Started && blackout.Start <= time)
            {
                blackout.Started = true;
                Emit(LineEventType.BlackoutStarted, blackout.Start, a: (int)Math.Round(blackout.End - blackout.Start));
                Changed();
            }
            if (blackout.Started && !blackout.Ended && blackout.End <= time) EndBlackout(blackout.End);
        }

        private void EndBlackout(double time)
        {
            blackout.Ended = true;
            Emit(LineEventType.BlackoutEnded, time, a: blackout.Snips.Count);
            Changed();
        }

        /// <summary>The play ends (the reveal): a darkness still running ends with it.</summary>
        private void BlackoutAtReveal(double time)
        {
            if (blackout == null) return;
            BlackoutStep(time);
            if (blackout.Started && !blackout.Ended) EndBlackout(time);
        }

        private LineFailure BlackoutAction(int id, LineAction a, double time)
        {
            if (!BoardShift || blackout == null) return LineFailure.NotAvailable;
            if (!Dark(time)) return LineFailure.WrongPhase;
            switch (a.A)
            {
                case LineBlackout.Grab:
                    if (blackout.Holder >= 0) return blackout.Holder == id ? LineFailure.AlreadyUsed : LineFailure.AlreadyResolved;
                    blackout.Holder = id;
                    blackout.GrabAt = time;
                    Emit(LineEventType.MakasTaken, time, actor: id, recipient: id);
                    break;
                case LineBlackout.Snip:
                {
                    if (blackout.Holder != id) return LineFailure.NotEligible;
                    var tf = TargetFailure(id, a.Target);
                    if (tf != LineFailure.None) return tf;
                    if (blackout.Snips.Count >= c.SnipMax) return LineFailure.LimitReached;
                    foreach (var s in blackout.Snips) if (s.Victim == a.Target) return LineFailure.AlreadyUsed;
                    int cut = -AddPrim(a.Target, -Math.Max(0, c.SnipAmount), PrimReason.Snip, time, id);
                    if (cut > 0) AddPrim(id, cut, PrimReason.Snip, time, a.Target);
                    blackout.Snips.Add(new LineSnipView { Holder = id, Victim = a.Target, Amount = cut, Time = time });
                    // the victim learns how much (never who); the holder whom and how much
                    Emit(LineEventType.Snipped, time, target: a.Target, a: cut, recipient: a.Target);
                    Emit(LineEventType.Snipped, time, id, a.Target, cut, recipient: id);
                    break;
                }
                default:
                    return LineFailure.BadParam;
            }
            Changed();
            return LineFailure.None;
        }

        /// <summary>The host: <paramref name="observer"/> found <paramref name="suspect"/> standing near a snip it heard (once
        /// per pair; only after a snip, during the board's play).</summary>
        private bool BlackoutNoted(int observer, int suspect, double time)
        {
            if (!BoardPlay || blackout == null || !blackout.Started || blackout.Snips.Count == 0) return false;
            if (!HasSeat(suspect) || suspect == observer) return false;
            int key = observer * 8 + suspect;
            if (blackout.Noted.Contains(key)) return false;
            blackout.Noted.Add(key);
            Changed();
            return true;
        }

        /// <summary>The blackout as a player sees it (null before the lights went out).</summary>
        private LineBlackoutView BlackoutView(int player)
        {
            var b = blackout;
            if (b == null || !b.Started) return null;
            var v = new LineBlackoutView
            {
                Start = b.Start, End = b.End, Dark = !b.Ended && now >= b.Start && now < b.End, Over = b.Ended, Spot = b.Spot,
                Taken = b.Holder >= 0, Holding = b.Holder == player, Snips = b.Ended ? b.Snips.Count : -1,
                SnipMax = c.SnipMax, SnipAmount = c.SnipAmount, SnipHold = c.SnipHold, SnipRange = c.SnipRange, SightRange = c.BlackoutSightRange,
            };
            foreach (var s in b.Snips)
            {
                if (s.Holder == player) v.Mine.Add(new LineSnipView { Holder = s.Holder, Victim = s.Victim, Amount = s.Amount, Time = s.Time });
                if (s.Victim == player) v.Cut.Add(new LineSnipView { Holder = -1, Victim = s.Victim, Amount = s.Amount, Time = s.Time });
            }
            foreach (int key in b.Noted) if (key / 8 == player) v.Suspects.Add(key % 8);
            return v;
        }

        /// <summary>The public dossier line (once, in the first meeting room segment after the shift).</summary>
        private void BlackoutDossier(double time)
        {
            if (blackout == null || !blackout.Started || blackout.Listed) return;
            blackout.Listed = true;
            Line(DossierKind.Snips, time, n1: blackout.Snips.Count, task: TaskKind.WeekendShift);
        }

        /// <summary>Results: the blackout in full (none when the lights never went out).</summary>
        private void BlackoutResults(LineWeekResult r)
        {
            var b = blackout;
            if (b == null || !b.Started) return;
            var x = new LineBlackoutResult { Start = b.Start, End = b.End, Spot = b.Spot, Holder = b.Holder, GrabAt = b.GrabAt };
            foreach (var s in b.Snips) x.Snips.Add(new LineSnipView { Holder = s.Holder, Victim = s.Victim, Amount = s.Amount, Time = s.Time });
            x.Noted.AddRange(b.Noted);
            r.Blackout = x;
        }
    }
}
