using System;
using System.Collections.Generic;

namespace BirimizKovulacak.Core
{
    /// <summary>
    /// "Nöbet Panosu" (shared rooms, docs/V6_SHARED_ROOMS.md): the Weekend Shift when <see cref="LineSetup.SharedRooms"/> is
    /// on. Everyone stands in the hall; the board on its wall takes names (<see cref="LineBoard.Write"/>, one's own),
    /// gives them back (<see cref="LineBoard.Wipe"/>, one's own) and loses them (<see cref="LineBoard.Erase"/>: somebody
    /// else's, at most <see cref="LineConfig.ShiftEraseMax"/> per player). The names on the board are public; who erased
    /// whom is not. The board is collected <see cref="LineConfig.BoardLockSeconds"/> before the play ends: the names on it
    /// are the volunteers and the shift resolves exactly as the Weekend Shift does. Who saw an erase is the host's sight
    /// test (<see cref="ReportSeen(int, int, int, double)"/>); each witness holds one file on that eraser from the reveal
    /// (+<see cref="LineConfig.ShiftEraseBlame"/> suç when opened).
    /// </summary>
    internal sealed partial class LineEngine
    {
        private sealed class BoardState
        {
            /// <summary>The names on the board in the order they were written (a rewritten name goes to the end).</summary>
            internal readonly List<int> Names = new List<int>();
            internal double LockAt;
            /// <summary>Tick has passed the lock (the views went out).</summary>
            internal bool LockNoted;
            internal readonly int[] Erases = new int[LineProtocol.MaxPlayers];
            /// <summary>Every erase in order (Source 0).</summary>
            internal readonly List<LineEraseView> Log = new List<LineEraseView>();
            /// <summary>Witness pairs in the order they were first reported (witness * 8 + eraser) and what each saw.</summary>
            internal readonly List<int> SeenPairs = new List<int>();
            internal readonly Dictionary<int, LineEraseView> Seen = new Dictionary<int, LineEraseView>();
        }

        private BoardState board;

        private double BoardPlayLength { get { return Math.Max(c.Durations.RoomBoard, c.RoomBoardMinPlay); } }

        /// <summary>The current task is the board (its play, reveal or after).</summary>
        private bool BoardShift { get { return Current != null && Current.Kind == TaskKind.WeekendShift && board != null; } }
        private bool BoardPlay { get { return Phase == LinePhase.TaskPlay && BoardShift; } }
        private bool BoardLocked { get { return board != null && (board.LockNoted || now >= board.LockAt); } }

        private void StartBoard(TaskState t, double time)
        {
            board = new BoardState { LockAt = Math.Max(time, t.PlayEnd - c.BoardLockSeconds) };
            foreach (int id in ids) t.Choice[id] = LineChoice.Skip;
            // "Elektrik Kesildi": whether (and when) the hall's lights go out during this play
            StartBlackout(t, time);
        }

        private LineFailure BoardAction(int id, LineAction a, double time)
        {
            if (!BoardShift) return LineFailure.NotAvailable;
            if (Phase != LinePhase.TaskPlay || time >= board.LockAt) return LineFailure.WrongPhase;
            // the lights are out: too dark to write, wipe or erase
            if (Dark(time)) return LineFailure.WrongPhase;
            var t = Current;
            switch (a.A)
            {
                case LineBoard.Write:
                    if (board.Names.Contains(id)) return LineFailure.AlreadyUsed;
                    board.Names.Add(id);
                    t.Choice[id] = LineChoice.Volunteer;
                    break;
                case LineBoard.Wipe:
                    if (!board.Names.Contains(id)) return LineFailure.NotEligible;
                    board.Names.Remove(id);
                    t.Choice[id] = LineChoice.Skip;
                    break;
                case LineBoard.Erase:
                {
                    var tf = TargetFailure(id, a.Target);
                    if (tf != LineFailure.None) return tf;
                    if (!board.Names.Contains(a.Target)) return LineFailure.NotEligible;
                    if (board.Erases[id] >= c.ShiftEraseMax) return LineFailure.LimitReached;
                    board.Names.Remove(a.Target);
                    t.Choice[a.Target] = LineChoice.Skip;
                    board.Erases[id]++;
                    board.Log.Add(new LineEraseView { Eraser = id, Victim = a.Target, Time = time, Source = 0 });
                    break;
                }
                default:
                    return LineFailure.BadParam;
            }
            Changed();
            return LineFailure.None;
        }

        /// <summary>The latest erase by <paramref name="eraser"/>, or null.</summary>
        private LineEraseView LastErase(int eraser)
        {
            for (int i = board.Log.Count - 1; i >= 0; i--) if (board.Log[i].Eraser == eraser) return board.Log[i];
            return null;
        }

        /// <summary>A witness of an erase (once per witness and eraser): only the witness is told.</summary>
        private bool EraseSeen(int observer, int eraser, int source, double time)
        {
            var last = LastErase(eraser);
            if (last == null) return false;
            int key = observer * 8 + eraser;
            if (board.Seen.ContainsKey(key)) return false;
            board.SeenPairs.Add(key);
            board.Seen[key] = new LineEraseView { Eraser = eraser, Victim = last.Victim, Time = last.Time, Source = source };
            Emit(LineEventType.EraseSeen, time, eraser, last.Victim, source, recipient: observer);
            Changed();
            return true;
        }

        /// <summary>The reveal: the names on the board are the volunteers (then <see cref="ResolveWeekendShift"/> as ever).</summary>
        private void BoardChoices(TaskState t)
        {
            foreach (int id in ids) t.Choice[id] = board.Names.Contains(id) ? LineChoice.Volunteer : LineChoice.Skip;
        }

        /// <summary>Witness files: one per (witness, eraser), in the order the pairs were first seen.</summary>
        private void CreateBoardFiles(double time)
        {
            foreach (int key in board.SeenPairs) AddFile(TaskKind.WeekendShift, key / 8, key % 8, time);
        }

        /// <summary>The board as a player sees it: the names are public; the erases I saw and the ones I have left are mine.</summary>
        private LineBoardView BoardView(int player)
        {
            var v = new LineBoardView
            {
                Needed = Current.Needed, Locked = BoardLocked, LockAt = board.LockAt, EraseMax = c.ShiftEraseMax,
                WriteHold = c.BoardWriteHold, EraseHold = c.BoardEraseHold, ErasesLeft = Math.Max(0, c.ShiftEraseMax - board.Erases[player]),
            };
            v.Names.AddRange(board.Names);
            foreach (int key in board.SeenPairs)
            {
                if (key / 8 != player) continue;
                var s = board.Seen[key];
                v.Seen.Add(new LineEraseView { Eraser = s.Eraser, Victim = s.Victim, Time = s.Time, Source = s.Source });
            }
            v.Blackout = BlackoutView(player);
            return v;
        }

        /// <summary>Results: every erase (who, whose name, when).</summary>
        private void BoardResults(LineWeekResult r)
        {
            if (board == null) return;
            foreach (var x in board.Log) r.Erases.Add(new LineEraseView { Eraser = x.Eraser, Victim = x.Victim, Time = x.Time, Source = 0 });
        }
    }
}
