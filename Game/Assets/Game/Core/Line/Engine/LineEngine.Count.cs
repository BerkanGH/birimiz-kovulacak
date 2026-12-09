using System;
using System.Collections.Generic;

namespace BirimizKovulacak.Core
{
    /// <summary>
    /// "Kasa Sayımı" v2 (shared rooms, docs/V6_SHARED_ROOMS.md): task slot 2 when <see cref="LineSetup.SharedRooms"/> is on.
    /// Every group shares a vault room with a pool of bundles (<see cref="LineStakesView.CountBills"/> for a pair, 1.5× for a
    /// trio) and one counting machine. A member feeds a bundle to the machine (<see cref="LineCount.Feed"/>); the machine
    /// counts one bundle at a time (<see cref="LineConfig.CountMachineSeconds"/> each, at most
    /// <see cref="LineConfig.CountMachineQueue"/> waiting) and the room is sealed when every bundle is counted. Before a bundle
    /// goes in, a member may slip a bill out of it (<see cref="LineCount.Pocket"/>, private, +<see cref="LineConfig.CountPocketPay"/>
    /// prim at the reveal; at most <see cref="LineConfig.CountPocketMax"/> per player and
    /// <see cref="LineConfig.CountPocketPerBundle"/> per bundle). Every room sealed: the play ends early. A sealed room pays each
    /// member +<see cref="LineConfig.CountBonus"/>. Who saw a pocketing (directly or on the safe camera's monitor) is the host's
    /// room sight test, reported through <see cref="ReportSeen(int, int, int, double)"/> (the engine stays deterministic for
    /// its inputs); each witness holds one file on that thief from the reveal (a cash file). The meeting hears only the total
    /// missing across all rooms.
    /// </summary>
    internal sealed partial class LineEngine
    {
        private sealed class CountRoom
        {
            internal int Bundles;
            internal int[] State, FedBy, Pockets;
            internal double[] FedAt, DoneAt;
            /// <summary>When the machine is done with the last bundle fed to it.</summary>
            internal double MachineFree = double.NegativeInfinity;
            internal int Counted, Fed;
            internal bool Sealed;
            internal double SealedAt = -1;
        }

        private sealed class CountState
        {
            internal readonly List<CountRoom> Rooms = new List<CountRoom>();
            internal readonly int[] Pocketed = new int[LineProtocol.MaxPlayers];
            internal readonly int[] MyFed = new int[LineProtocol.MaxPlayers];
            internal readonly List<int>[] MyPockets = new List<int>[LineProtocol.MaxPlayers];
            /// <summary>After the reveal: the bonus of each member (0 = the room was not sealed).</summary>
            internal readonly int[] Bonus = new int[LineProtocol.MaxPlayers];
            /// <summary>Witness pairs in the order they were first reported: witness * 8 + thief, how many pockets each saw and
            /// how many of them on the monitor.</summary>
            internal readonly List<int> SeenPairs = new List<int>();
            internal readonly Dictionary<int, int> SeenTimes = new Dictionary<int, int>();
            internal readonly Dictionary<int, int> SeenMonitor = new Dictionary<int, int>();
            /// <summary>Thieves an opened file resolved (the holder who opened it).</summary>
            internal readonly Dictionary<int, int> Resolved = new Dictionary<int, int>();
            internal bool Revealed;
            /// <summary>Every room sealed: the early finish was applied.</summary>
            internal bool AllSealed;
        }

        private CountState count;

        private double CountPlayLength { get { return Math.Max(c.Durations.RoomCount, c.RoomCountMinPlay); } }

        private void StartCount(TaskState t, double time)
        {
            count = new CountState();
            int n = Math.Max(0, stakes.CountBills);
            foreach (var g in t.Groups)
            {
                int bundles = g.Count >= 3 ? n + n / 2 : n;
                var room = new CountRoom
                {
                    Bundles = bundles, State = new int[bundles], FedBy = new int[bundles], Pockets = new int[bundles],
                    FedAt = new double[bundles], DoneAt = new double[bundles],
                };
                for (int i = 0; i < bundles; i++) { room.State[i] = LineBundle.Pool; room.FedBy[i] = -1; room.FedAt[i] = room.DoneAt[i] = -1; }
                // (a room without bundles has nothing to count: sealed from the start)
                if (bundles == 0) { room.Sealed = true; room.SealedAt = time; }
                count.Rooms.Add(room);
            }
            for (int i = 0; i < count.MyPockets.Length; i++) count.MyPockets[i] = new List<int>();
        }

        private bool CountPlay { get { return Phase == LinePhase.TaskPlay && Current != null && Current.Kind == TaskKind.CashCount && count != null; } }

        private CountRoom CountRoomOf(int id)
        {
            var t = Current;
            if (count == null || t == null || t.Kind != TaskKind.CashCount || !HasSeat(id) || t.GroupOf[id] < 0 || t.GroupOf[id] >= count.Rooms.Count) return null;
            return count.Rooms[t.GroupOf[id]];
        }

        private LineFailure CountAction(int id, LineAction a, double time)
        {
            if (Current == null || Current.Kind != TaskKind.CashCount || count == null) return LineFailure.NotAvailable;
            if (Phase != LinePhase.TaskPlay) return LineFailure.WrongPhase;
            var room = CountRoomOf(id);
            if (room == null) return LineFailure.NotEligible;
            if (a.A != LineCount.Feed && a.A != LineCount.Pocket || a.B < 0 || a.B >= room.Bundles) return LineFailure.BadParam;
            int b = a.B;
            if (room.Sealed || room.State[b] != LineBundle.Pool) return LineFailure.AlreadyUsed;
            if (a.A == LineCount.Feed)
            {
                if (MachineLoad(room, time) >= c.CountMachineQueue) return LineFailure.LimitReached;
                room.State[b] = LineBundle.Machine;
                room.FedBy[b] = id;
                room.FedAt[b] = time;
                room.DoneAt[b] = Math.Max(time, room.MachineFree) + Math.Max(0f, c.CountMachineSeconds);
                room.MachineFree = room.DoneAt[b];
                room.Fed++;
                count.MyFed[id]++;
                Changed();
                // (a machine that counts at once: done right away)
                if (room.DoneAt[b] <= time) RoomStep(time);
                return LineFailure.None;
            }
            if (room.Pockets[b] >= c.CountPocketPerBundle) return LineFailure.NotEligible;
            if (count.Pocketed[id] >= c.CountPocketMax) return LineFailure.LimitReached;
            count.Pocketed[id]++;
            room.Pockets[b]++;
            count.MyPockets[id].Add(b);
            Current.Choice[id] = LineChoice.Take;
            Changed();
            return LineFailure.None;
        }

        /// <summary>Bundles in the machine (fed, not yet counted) at <paramref name="time"/>.</summary>
        private static int MachineLoad(CountRoom room, double time)
        {
            int n = 0;
            for (int i = 0; i < room.Bundles; i++) if (room.State[i] == LineBundle.Machine && room.DoneAt[i] > time) n++;
            return n;
        }

        // ---- the rooms' clock (Kasa Sayımı's machines, Nöbet Panosu's lock): part of Tick

        /// <summary>The next moment a room changes by itself during the play (+∞ when none).</summary>
        private double RoomDue()
        {
            double due = double.PositiveInfinity;
            if (Phase != LinePhase.TaskPlay || Current == null) return due;
            if (CountPlay)
                foreach (var room in count.Rooms)
                    for (int i = 0; i < room.Bundles; i++)
                        if (room.State[i] == LineBundle.Machine) due = Math.Min(due, room.DoneAt[i]);
            if (BoardPlay && !board.LockNoted) due = Math.Min(due, board.LockAt);
            if (BoardPlay) due = Math.Min(due, BlackoutDue());
            if (OfferPlay) due = Math.Min(due, OfferDue());
            return due;
        }

        /// <summary>Whatever the rooms do by themselves up to <paramref name="time"/>: counted bundles, sealed rooms (every
        /// room sealed: the early finish), the hall's blackout, the board's lock.</summary>
        private void RoomStep(double time)
        {
            if (Phase != LinePhase.TaskPlay || Current == null) return;
            if (CountPlay)
            {
                foreach (var room in count.Rooms)
                {
                    for (int i = 0; i < room.Bundles; i++)
                    {
                        if (room.State[i] != LineBundle.Machine || room.DoneAt[i] > time) continue;
                        room.State[i] = LineBundle.Counted;
                        room.Counted++;
                        Changed();
                        if (room.Counted >= room.Bundles && !room.Sealed)
                        {
                            room.Sealed = true;
                            room.SealedAt = room.MachineFree;
                        }
                    }
                }
                CountFinishCheck();
            }
            // the hall's blackout: the lights go out / come back
            BlackoutStep(time);
            if (BoardPlay && !board.LockNoted && board.LockAt <= time)
            {
                board.LockNoted = true;
                Changed();
            }
            OfferStep(time);
        }

        /// <summary>Every room sealed: the play ends <see cref="LineConfig.EarlyFinishSeconds"/> after the last seal.</summary>
        private void CountFinishCheck()
        {
            if (count.AllSealed || count.Rooms.Count == 0) return;
            double last = double.NegativeInfinity;
            foreach (var room in count.Rooms)
            {
                if (!room.Sealed) return;
                last = Math.Max(last, room.SealedAt);
            }
            count.AllSealed = true;
            double end = last + c.EarlyFinishSeconds;
            if (end < PhaseEndTime) { PhaseEndTime = end; shortened = true; }
            Changed();
        }

        // ---- witnesses

        public bool ReportSeen(int observer, int thief, double time) { return ReportSeen(observer, thief, LineWitness.Direct, time); }

        public bool ReportSeen(int observer, int actor, int source, double time)
        {
            Tick(time);
            if (source != LineWitness.Direct && source != LineWitness.Monitor) return false;
            if (!HasSeat(observer) || !HasSeat(actor) || observer == actor) return false;
            if (CountPlay) return CountSeen(observer, actor, source, time);
            if (BoardPlay) return EraseSeen(observer, actor, source, time);
            if (OfferPlay) return OfferSeen(observer, actor, source, time);
            return false;
        }

        private bool CountSeen(int observer, int thief, int source, double time)
        {
            var t = Current;
            if (t.GroupOf[observer] < 0 || t.GroupOf[observer] != t.GroupOf[thief] || count.Pocketed[thief] <= 0) return false;
            int key = observer * 8 + thief;
            int times;
            count.SeenTimes.TryGetValue(key, out times);
            if (times >= count.Pocketed[thief]) return false; // never more pockets seen than there were
            if (times == 0) count.SeenPairs.Add(key);
            count.SeenTimes[key] = ++times;
            if (source == LineWitness.Monitor)
            {
                int m;
                count.SeenMonitor.TryGetValue(key, out m);
                count.SeenMonitor[key] = m + 1;
            }
            Emit(LineEventType.CountSeen, time, thief, observer, times, source, recipient: observer);
            Changed();
            return true;
        }

        // ---- the reveal and after

        /// <summary>The reveal: each room's bonus, each pocket's prim (paid with the task payouts).</summary>
        private void ResolveCashCount(TaskState t)
        {
            int missing = 0;
            for (int g = 0; g < t.Groups.Count; g++)
            {
                bool sealedRoom = g < count.Rooms.Count && count.Rooms[g].Sealed;
                foreach (int id in t.Groups[g])
                {
                    count.Bonus[id] = sealedRoom ? c.CountBonus : 0;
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

        /// <summary>The room as a member sees it: the bundles and the machine are public in the room; what I pocketed and
        /// what I saw are mine alone (never whether a bill was slipped out of a bundle).</summary>
        private LineCountView CountView(int player)
        {
            var t = Current;
            int g = t.GroupOf[player];
            var room = g >= 0 && g < count.Rooms.Count ? count.Rooms[g] : null;
            var v = new LineCountView
            {
                MyFed = count.MyFed[player], Pocketed = count.Pocketed[player], Bonus = c.CountBonus, PocketPay = c.CountPocketPay,
                PocketMax = c.CountPocketMax, PocketPerBundle = c.CountPocketPerBundle, MachineQueue = c.CountMachineQueue,
                MachineSeconds = c.CountMachineSeconds, PocketHold = c.CountPocketHold, RoomBonus = count.Revealed ? count.Bonus[player] : -1,
            };
            v.MyPockets.AddRange(count.MyPockets[player]);
            if (room != null)
            {
                v.RoomBundles = room.Bundles;
                v.Counted = room.Counted;
                v.Fed = room.Fed;
                v.Sealed = room.Sealed;
                v.SealedAt = room.SealedAt;
                for (int i = 0; i < room.Bundles; i++)
                    v.Bundles.Add(new LineBundleView { Id = i, State = room.State[i], FedBy = room.FedBy[i], FedAt = room.FedAt[i], DoneAt = room.DoneAt[i] });
            }
            foreach (int key in count.SeenPairs)
            {
                if (key / 8 != player) continue;
                int monitor;
                count.SeenMonitor.TryGetValue(key, out monitor);
                v.Seen.Add(new LineSeenView { Thief = key % 8, Times = count.SeenTimes[key], Monitor = monitor });
            }
            return v;
        }

        /// <summary>Results: one line per player (its room's bundles and seal, what it fed and pocketed).</summary>
        private void CountResults(LineWeekResult r)
        {
            r.SharedRooms = setup.SharedRooms;
            if (count == null) return;
            var t = TaskOf(TaskKind.CashCount);
            foreach (int id in ids)
            {
                int g = t != null ? t.GroupOf[id] : -1;
                var room = g >= 0 && g < count.Rooms.Count ? count.Rooms[g] : null;
                r.Counts.Add(new LineStationView
                {
                    Player = id, Tray = room != null ? room.Bundles : 0, Sealed = room != null && room.Sealed, Counted = count.MyFed[id],
                    Pocketed = count.Pocketed[id], Room = g,
                });
            }
        }
    }
}
