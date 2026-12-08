using System;
using System.Collections.Generic;

namespace BirimizKovulacak.Core
{
    /// <summary>
    /// "Kasa Sayımı" (shared rooms, docs/V6_SHARED_ROOMS.md): task slot 2 when <see cref="LineSetup.SharedRooms"/> is on.
    /// Every group shares a room; each member has a station with half the room's bills. A bill goes into the envelope
    /// (<see cref="LineCount.Bill"/>) or, after a held R, into the pocket (<see cref="LineCount.Pocket"/>, private,
    /// +<see cref="LineConfig.CountPocketPay"/> prim at the reveal, at most <see cref="LineConfig.CountPocketMax"/>); an empty
    /// tray is sealed (<see cref="LineCount.Seal"/>). Every station of a room sealed before the timer: each member
    /// +<see cref="LineConfig.CountBonus"/>. Who saw a pocketing is the host's room sight test, reported through
    /// <see cref="ReportSeen"/> (the engine stays deterministic for its inputs); each witness holds one file on that thief
    /// from the reveal (a cash file). The meeting hears only the total missing across all rooms.
    /// </summary>
    internal sealed partial class LineEngine
    {
        private sealed class CountState
        {
            internal int RoomBills;
            internal int StationBills;
            internal readonly int[] Tray = new int[LineProtocol.MaxPlayers];
            internal readonly int[] Counted = new int[LineProtocol.MaxPlayers];
            internal readonly int[] Pocketed = new int[LineProtocol.MaxPlayers];
            internal readonly bool[] Sealed = new bool[LineProtocol.MaxPlayers];
            /// <summary>After the reveal: the bonus of each member (0 = a station of the room was not sealed).</summary>
            internal readonly int[] Bonus = new int[LineProtocol.MaxPlayers];
            /// <summary>Witness pairs in the order they were first reported: witness * 8 + thief, and how many pockets each saw.</summary>
            internal readonly List<int> SeenPairs = new List<int>();
            internal readonly Dictionary<int, int> SeenTimes = new Dictionary<int, int>();
            /// <summary>Thieves an opened file resolved (the holder who opened it).</summary>
            internal readonly Dictionary<int, int> Resolved = new Dictionary<int, int>();
            internal bool Revealed;
        }

        private CountState count;

        private void StartCount(TaskState t)
        {
            count = new CountState { RoomBills = Math.Max(0, stakes.CountBills) };
            count.StationBills = count.RoomBills / 2;
            foreach (var g in t.Groups)
                foreach (int id in g) count.Tray[id] = count.StationBills;
        }

        private bool CountPlay { get { return Phase == LinePhase.TaskPlay && Current != null && Current.Kind == TaskKind.CashCount && count != null; } }

        private LineFailure CountAction(int id, LineAction a, double time)
        {
            if (Current == null || Current.Kind != TaskKind.CashCount || count == null) return LineFailure.NotAvailable;
            if (Phase != LinePhase.TaskPlay) return LineFailure.WrongPhase;
            if (a.A != LineCount.Bill && a.A != LineCount.Pocket && a.A != LineCount.Seal) return LineFailure.BadParam;
            if (count.Sealed[id]) return LineFailure.AlreadyUsed;
            var t = Current;
            switch (a.A)
            {
                case LineCount.Bill:
                    if (count.Tray[id] <= 0) return LineFailure.LimitReached;
                    count.Tray[id]--;
                    count.Counted[id]++;
                    break;
                case LineCount.Pocket:
                    if (count.Tray[id] <= 0) return LineFailure.LimitReached;
                    if (count.Pocketed[id] >= c.CountPocketMax) return LineFailure.LimitReached;
                    count.Tray[id]--;
                    count.Pocketed[id]++;
                    t.Choice[id] = LineChoice.Take;
                    break;
                default:
                    if (count.Tray[id] > 0) return LineFailure.NotEligible;
                    count.Sealed[id] = true;
                    // sealing is my "submission": the room sees the envelope sealed, everyone that I am done
                    t.Submitted[id] = true;
                    Emit(LineEventType.TaskSubmitted, time, actor: id);
                    CheckEarlyFinish(time);
                    break;
            }
            Changed();
            return LineFailure.None;
        }

        public bool ReportSeen(int observer, int thief, double time)
        {
            Tick(time);
            if (!CountPlay || !HasSeat(observer) || !HasSeat(thief) || observer == thief) return false;
            var t = Current;
            if (t.GroupOf[observer] < 0 || t.GroupOf[observer] != t.GroupOf[thief] || count.Pocketed[thief] <= 0) return false;
            int key = observer * 8 + thief;
            int times;
            count.SeenTimes.TryGetValue(key, out times);
            if (times >= count.Pocketed[thief]) return false; // never more pockets seen than there were
            if (times == 0) count.SeenPairs.Add(key);
            count.SeenTimes[key] = ++times;
            Emit(LineEventType.CountSeen, time, thief, observer, times, recipient: observer);
            Changed();
            return true;
        }

        /// <summary>The reveal: each room's bonus, each pocket's prim (paid with the task payouts).</summary>
        private void ResolveCashCount(TaskState t)
        {
            int missing = 0;
            foreach (var g in t.Groups)
            {
                bool all = true;
                foreach (int id in g) if (!count.Sealed[id]) all = false;
                foreach (int id in g)
                {
                    count.Bonus[id] = all ? c.CountBonus : 0;
                    t.Payout[id] = count.Bonus[id] + count.Pocketed[id] * c.CountPocketPay;
                    t.Choice[id] = count.Pocketed[id] > 0 ? LineChoice.Take : LineChoice.Leave;
                    missing += count.Pocketed[id];
                }
            }
            count.Revealed = true;
            t.Failed = missing > 0;
        }

        /// <summary>Witness files: one per (witness, thief), in the order the pairs were first seen.</summary>
        private void CreateCountFiles(TaskState t, double time)
        {
            foreach (int key in count.SeenPairs) AddFile(TaskKind.CashCount, key / 8, key % 8, time);
        }

        /// <summary>An opened Kasa Sayımı file settles that thief (the other files on them become void).</summary>
        private void ResolveCountThief(int thief, int holder)
        {
            if (count != null && !count.Resolved.ContainsKey(thief)) count.Resolved[thief] = holder;
        }

        private int CountMissingPrim()
        {
            int n = 0;
            foreach (int id in ids) n += count.Pocketed[id] * c.CountPocketPay;
            return n;
        }

        /// <summary>Meeting 1: the total missing from every room together; the task failed when anything is missing.</summary>
        private void OpenCashCount(TaskState t, double time)
        {
            int missing = CountMissingPrim();
            if (missing <= 0) return;
            meeting.Failed.Add(t.Kind);
            Line(DossierKind.TaskFailed, time, n1: t.Number, task: t.Kind);
            Line(DossierKind.CountMissing, time, n1: missing, task: t.Kind);
        }

        /// <summary>A thief no opened file settled (and, with <see cref="LineConfig.FileHeldBlocksVote"/>, nobody holds one on).</summary>
        private bool CountUnresolved()
        {
            foreach (int id in ids)
                if (count.Pocketed[id] > 0 && !count.Resolved.ContainsKey(id) && !FileBlocksVote(TaskKind.CashCount, id)) return true;
            return false;
        }

        private LineCountView CountView(int player)
        {
            var t = Current;
            var v = new LineCountView
            {
                RoomBills = count.RoomBills, StationBills = count.StationBills, Tray = count.Tray[player], Counted = count.Counted[player],
                Pocketed = count.Pocketed[player], Sealed = count.Sealed[player], Bonus = c.CountBonus, PocketPay = c.CountPocketPay,
                PocketMax = c.CountPocketMax, RoomBonus = count.Revealed ? count.Bonus[player] : -1,
            };
            var g = t.GroupFor(player);
            if (g != null)
                foreach (int id in g)
                {
                    bool me = id == player;
                    v.Stations.Add(new LineStationView
                    {
                        Player = id, Tray = count.Tray[id], Sealed = count.Sealed[id],
                        Counted = me ? count.Counted[id] : -1, Pocketed = me ? count.Pocketed[id] : -1,
                    });
                }
            foreach (int key in count.SeenPairs)
                if (key / 8 == player) v.Seen.Add(new LineSeenView { Thief = key % 8, Times = count.SeenTimes[key] });
            return v;
        }

        /// <summary>Results: every station in full.</summary>
        private void CountResults(LineWeekResult r)
        {
            r.SharedRooms = setup.SharedRooms;
            if (count == null) return;
            var t = TaskOf(TaskKind.CashCount);
            foreach (int id in ids)
                r.Counts.Add(new LineStationView
                {
                    Player = id, Tray = count.Tray[id], Sealed = count.Sealed[id], Counted = count.Counted[id], Pocketed = count.Pocketed[id],
                    Room = t != null ? t.GroupOf[id] : -1,
                });
        }
    }
}
