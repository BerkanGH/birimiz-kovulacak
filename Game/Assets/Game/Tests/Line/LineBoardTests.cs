using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BirimizKovulacak.Core.Tests.Line
{
    /// <summary>Shared rooms: "Nöbet Panosu" (docs/V6_SHARED_ROOMS.md), the Weekend Shift played on the hall's board.</summary>
    public class LineBoardTests
    {
        static LineTest Hall(int count = 4, int seed = 731, System.Action<LineConfig> configure = null)
        {
            return LineCashCountTests.Rooms(count, seed, configure);
        }

        /// <summary>Clean tasks 1 and 2 (nobody pockets), meeting 1, and the start of the board.</summary>
        static void ToBoard(LineTest t)
        {
            t.PlayTask(0, LineTest.Share);
            for (int i = 0; i < 100 && !(t.Engine.Phase == LinePhase.TaskPlay && t.View().TaskNumber == 2); i++) t.Next();
            Assert.AreEqual(LinePhase.TaskPlay, t.Engine.Phase);
            Assert.AreEqual(TaskKind.WeekendShift, t.View().Task.Kind);
            Assert.IsNotNull(t.View().Task.Board);
        }

        static LineActionResult Board(LineTest t, int id, int verb, int target = -1) { return t.DoFull(id, LineVerb.Board, target, verb, -1, -1); }

        static void Ok(LineTest t, int id, int verb, int target = -1)
        {
            var r = Board(t, id, verb, target);
            Assert.IsTrue(r.Accepted, "board " + verb + " by " + id + ": " + r);
        }

        static void Refused(LineTest t, LineFailure expected, int id, int verb, int target = -1)
        {
            var r = Board(t, id, verb, target);
            Assert.IsFalse(r.Accepted, "board " + verb + " by " + id + " should fail");
            Assert.AreEqual(expected, r.Failure, "board " + verb + " by " + id);
        }

        static List<int> Names(LineTest t, int viewer = 0) { return t.View(viewer).Task.Board.Names; }

        [Test]
        public void OffKeepsTheOldWeekendShift()
        {
            var off = new LineTest();
            off.ToMeeting1();
            for (int i = 0; i < 100 && !(off.Engine.Phase == LinePhase.TaskPlay && off.View().TaskNumber == 2); i++) off.Next();
            var v = off.View(0);
            Assert.AreEqual(TaskKind.WeekendShift, v.Task.Kind);
            Assert.IsNull(v.Task.Board);
            Assert.AreEqual(off.Engine.Config.Durations.TaskPlay, off.Engine.PhaseEndTime - v.PhaseStartTime, 1e-6);
            Refused(off, LineFailure.NotAvailable, 0, LineBoard.Write);
            off.Ok(0, LineVerb.SubmitTask, a: LineChoice.Volunteer);
            // no erase files without the board
            off.Fail(LineFailure.BadParam, 0, LineVerb.FileOpen, 1, (int)TaskKind.WeekendShift);
            off.Finish();
            Assert.AreEqual(0, off.Engine.Result.Erases.Count);
            Assert.IsFalse(off.Engine.Result.SharedRooms);
        }

        [Test]
        public void TheBoardReplacesTheChoiceInTheHall()
        {
            var t = Hall();
            t.Until(LinePhase.TaskPlay);
            Refused(t, LineFailure.NotAvailable, 0, LineBoard.Write);
            ToBoard(t);
            var v = t.View(0);
            Assert.AreEqual(75.0, t.Engine.PhaseEndTime - v.PhaseStartTime, 1e-6);
            var bv = v.Task.Board;
            Assert.AreEqual(2, bv.Needed);
            Assert.AreEqual(0, bv.Names.Count);
            Assert.IsFalse(bv.Locked);
            Assert.AreEqual(v.Task.PlayEndTime - 5.0, bv.LockAt, 1e-9);
            Assert.AreEqual(new[] { 1, 1 }, new[] { bv.EraseMax, bv.ErasesLeft });
            Assert.AreEqual(new[] { 1f, 2f }, new[] { bv.WriteHold, bv.EraseHold });
            Assert.AreEqual(0, bv.Seen.Count);
            t.Fail(LineFailure.NotAvailable, 0, LineVerb.SubmitTask, a: LineChoice.Volunteer);
            Assert.AreEqual(LineFailure.NotAvailable, t.DoFull(0, LineVerb.Count, -1, LineCount.Feed, 0, -1).Failure);
            Refused(t, LineFailure.BadParam, 0, 9);
        }

        [Test]
        public void NamesGoOnAndComeOffInWritingOrder()
        {
            var t = Hall();
            ToBoard(t);
            Ok(t, 2, LineBoard.Write);
            Ok(t, 0, LineBoard.Write);
            Refused(t, LineFailure.AlreadyUsed, 2, LineBoard.Write);
            Assert.AreEqual(new[] { 2, 0 }, Names(t, 3).ToArray(), "public to everyone");
            Assert.AreEqual(LineChoice.Volunteer, t.View(2).Task.MyChoice);
            Ok(t, 2, LineBoard.Wipe);
            Refused(t, LineFailure.NotEligible, 2, LineBoard.Wipe);
            Assert.AreEqual(LineChoice.Skip, t.View(2).Task.MyChoice);
            Ok(t, 2, LineBoard.Write);
            Assert.AreEqual(new[] { 0, 2 }, Names(t, 1).ToArray(), "a rewritten name goes to the end");
        }

        [Test]
        public void AnEraseNeedsSomebodyElsesNameAndIsLimited()
        {
            var t = Hall();
            ToBoard(t);
            Ok(t, 0, LineBoard.Write);
            Refused(t, LineFailure.Self, 1, LineBoard.Erase, 1);
            Refused(t, LineFailure.InvalidTarget, 1, LineBoard.Erase, 7);
            Refused(t, LineFailure.NotEligible, 1, LineBoard.Erase, 2);
            Ok(t, 1, LineBoard.Erase, 0);
            Assert.AreEqual(0, Names(t).Count);
            Assert.AreEqual(LineChoice.Skip, t.View(0).Task.MyChoice);
            Assert.AreEqual(0, t.View(1).Task.Board.ErasesLeft);
            Assert.AreEqual(1, t.View(2).Task.Board.ErasesLeft);
            // the victim writes again; the eraser has no erase left
            Ok(t, 0, LineBoard.Write);
            Refused(t, LineFailure.LimitReached, 1, LineBoard.Erase, 0);
            Assert.AreEqual(new[] { 0 }, Names(t).ToArray());
        }

        [Test]
        public void TheBoardLocksBeforeThePlayEnds()
        {
            var t = Hall();
            ToBoard(t);
            double lockAt = t.View().Task.Board.LockAt;
            t.Advance(lockAt - 0.5 - t.Now);
            Ok(t, 0, LineBoard.Write);
            Assert.IsFalse(t.View().Task.Board.Locked);
            long version = t.Engine.StateVersion;
            t.Advance(0.5);
            Assert.Greater(t.Engine.StateVersion, version, "the lock sends the views");
            Assert.AreEqual(LinePhase.TaskPlay, t.Engine.Phase);
            Assert.IsTrue(t.View().Task.Board.Locked);
            Refused(t, LineFailure.WrongPhase, 1, LineBoard.Write);
            Refused(t, LineFailure.WrongPhase, 0, LineBoard.Wipe);
            Refused(t, LineFailure.WrongPhase, 1, LineBoard.Erase, 0);
            t.Until(LinePhase.TaskReveal);
            Refused(t, LineFailure.WrongPhase, 1, LineBoard.Write);
            Assert.AreEqual(new[] { 0 }, t.View(2).Task.Roster.ToArray());
        }

        /// <summary>The same volunteers on the board and in the old choice: the same payouts, roster and suç.</summary>
        [Test]
        public void TheNamesOnTheBoardPayExactlyAsTheWeekendShift()
        {
            foreach (var volunteers in new[] { new[] { 1, 3 }, new[] { 2 }, new int[0] })
            {
                var board = Hall();
                ToBoard(board);
                Ok(board, 0, LineBoard.Write);
                Ok(board, 0, LineBoard.Wipe);
                foreach (int id in volunteers) Ok(board, id, LineBoard.Write);
                var blameBefore = board.Ids.Select(board.Blame).ToArray();
                board.Until(LinePhase.TaskReveal);

                var old = new LineTest();
                old.ToMeeting1();
                old.PlayTask(2, id => volunteers.Contains(id) ? LineChoice.Volunteer : LineChoice.Skip);
                foreach (int id in board.Ids)
                {
                    var a = board.View(id).Task;
                    var b = old.View(id).Task;
                    Assert.AreEqual(b.MyPayout, a.MyPayout, "payout of " + id);
                    Assert.AreEqual(b.MyChoice, a.MyChoice, "choice of " + id);
                    Assert.AreEqual(b.Roster, a.Roster);
                    Assert.AreEqual(old.Blame(id), board.Blame(id) - blameBefore[id], "suç of " + id);
                }
            }
        }

        [Test]
        public void ASeenEraseTellsTheWitnessAloneAndBecomesAFile()
        {
            var t = Hall();
            ToBoard(t);
            int victim = 0, eraser = 1, witness = 2, other = 3;
            Ok(t, victim, LineBoard.Write);
            Ok(t, other, LineBoard.Write);
            // nothing to see before an erase
            Assert.IsFalse(t.Engine.ReportSeen(witness, eraser, t.Now));
            Ok(t, eraser, LineBoard.Erase, victim);
            double at = t.Now;
            t.Advance(0.5);
            Assert.IsFalse(t.Engine.ReportSeen(eraser, eraser, t.Now));
            Assert.IsFalse(t.Engine.ReportSeen(witness, other, t.Now), "the other erased nothing");
            Assert.IsFalse(t.Engine.ReportSeen(witness, eraser, 5, t.Now));
            Assert.IsTrue(t.Engine.ReportSeen(witness, eraser, t.Now));
            Assert.IsFalse(t.Engine.ReportSeen(witness, eraser, LineWitness.Monitor, t.Now), "once per witness");
            // the victim saw it too
            Assert.IsTrue(t.Engine.ReportSeen(victim, eraser, LineWitness.Monitor, t.Now));
            t.Drain();
            var seen = t.Events.Where(e => e.Type == LineEventType.EraseSeen).ToList();
            Assert.AreEqual(new[] { witness, victim }, seen.Select(e => e.AudiencePlayer).ToArray());
            Assert.IsTrue(seen.All(e => e.Audience == LineAudience.Player && e.Actor == eraser && e.Target == victim));
            Assert.AreEqual(new[] { LineWitness.Direct, LineWitness.Monitor }, seen.Select(e => e.A).ToArray());
            // the names are public, who erased whom is not
            var w = t.View(witness).Task.Board.Seen.Single();
            Assert.AreEqual(new[] { eraser, victim, LineWitness.Direct }, new[] { w.Eraser, w.Victim, w.Source });
            Assert.AreEqual(at, w.Time, 1e-9);
            Assert.AreEqual(LineWitness.Monitor, t.View(victim).Task.Board.Seen.Single().Source);
            Assert.AreEqual(0, t.View(eraser).Task.Board.Seen.Count, "the eraser is never told");
            Assert.AreEqual(0, t.View(other).Task.Board.Seen.Count);
            Assert.AreEqual(new[] { other }, Names(t, other).ToArray());
            Assert.AreEqual(0, t.View(eraser).Mine.Files.Count);
            t.Until(LinePhase.TaskReveal);
            // one file per witness on the eraser, worth ShiftEraseBlame
            var file = t.View(witness).Mine.Files.Single();
            Assert.AreEqual(TaskKind.WeekendShift, file.Task);
            Assert.AreEqual(new[] { witness, eraser, 3 }, new[] { file.Holder, file.Target, file.Blame });
            Assert.AreEqual(LineFileState.Held, file.State);
            Assert.AreEqual(1, t.View(victim).Mine.Files.Count);
            Assert.AreEqual(0, t.View(other).Mine.Files.Count);
            Assert.IsFalse(t.Engine.ReportSeen(other, eraser, t.Now), "nothing is reported after the play");
            int blame = t.Blame(eraser);
            t.OpenFile(witness, eraser, TaskKind.WeekendShift);
            Assert.AreEqual(blame + 3, t.Blame(eraser));
            Assert.IsTrue(t.Events.Any(e => e.Type == LineEventType.BlameAdded && e.Target == eraser && e.A == 3 && e.B == (int)BlameReason.ShiftErased));
            // the offence is settled: the victim's file is void
            Assert.AreEqual(LineFileState.Void, t.FileOf(victim, eraser, TaskKind.WeekendShift).State);
            Assert.AreEqual(LineFileState.Opened, t.View(other).Files.Opened.Single().State);
            t.Finish();
            var r = t.Engine.Result;
            var x = r.Erases.Single();
            Assert.AreEqual(new[] { eraser, victim, 0 }, new[] { x.Eraser, x.Victim, x.Source });
            Assert.AreEqual(at, x.Time, 1e-9);
            var line = r.Incidents.Single(d => d.Kind == DossierKind.FileOpened);
            Assert.AreEqual(TaskKind.WeekendShift, line.Task);
            Assert.AreEqual(new[] { witness, eraser, 3 }, new[] { line.Player, line.Other, line.N1 });
            Assert.IsTrue(r.BlameLog.Any(b => b.Player == eraser && b.Reason == BlameReason.ShiftErased && b.Delta == 3));
        }

        [Test]
        public void ResultsCarryTheErasesAndTheHashIsDeterministic()
        {
            System.Func<bool, LineTest> play = erase =>
            {
                var x = Hall();
                ToBoard(x);
                Ok(x, 0, LineBoard.Write);
                Ok(x, 2, LineBoard.Write);
                if (erase) Ok(x, 1, LineBoard.Erase, 0);
                else Ok(x, 0, LineBoard.Wipe);
                x.Finish();
                return x;
            };
            var a = play(true);
            Assert.AreEqual(1, a.Engine.Result.Erases.Count);
            Assert.AreEqual(a.Engine.Result.ResultHash, play(true).Engine.Result.ResultHash);
            var b = play(false);
            Assert.AreEqual(0, b.Engine.Result.Erases.Count);
            Assert.AreNotEqual(a.Engine.Result.ResultHash, b.Engine.Result.ResultHash, "the erase is in the hash");
        }

        [Test]
        public void TheCodecCarriesTheBoardAndTheErases()
        {
            var t = Hall();
            ToBoard(t);
            Ok(t, 0, LineBoard.Write);
            Ok(t, 3, LineBoard.Write);
            Ok(t, 1, LineBoard.Erase, 0);
            t.Engine.ReportSeen(2, 1, LineWitness.Monitor, t.Now);
            var v = t.View(2);
            var back = LineCodec.DecodeView(LineCodec.EncodeView(v)).Task.Board;
            var bv = v.Task.Board;
            Assert.AreEqual(bv.Names, back.Names);
            Assert.AreEqual(new[] { bv.Needed, bv.EraseMax, bv.ErasesLeft }, new[] { back.Needed, back.EraseMax, back.ErasesLeft });
            Assert.AreEqual(bv.Locked, back.Locked);
            Assert.AreEqual(bv.LockAt, back.LockAt);
            Assert.AreEqual(new[] { bv.WriteHold, bv.EraseHold }, new[] { back.WriteHold, back.EraseHold });
            var s = back.Seen.Single();
            Assert.AreEqual(new[] { 1, 0, LineWitness.Monitor }, new[] { s.Eraser, s.Victim, s.Source });
            var a = LineCodec.DecodeAction(LineCodec.EncodeAction(new LineAction(1, 2, LineVerb.Board, 3, LineBoard.Erase)));
            Assert.AreEqual(LineVerb.Board, a.Verb);
            Assert.AreEqual(new[] { 3, LineBoard.Erase }, new[] { a.Target, a.A });
            t.Until(LinePhase.TaskReveal);
            t.OpenFile(2, 1, TaskKind.WeekendShift);
            t.Until(LinePhase.Results);
            var rv = LineCodec.DecodeView(LineCodec.EncodeView(t.View(0)));
            Assert.AreEqual(1, rv.Results.Erases.Single().Eraser);
            Assert.IsTrue(rv.Results.BlameLog.Any(x => x.Reason == BlameReason.ShiftErased));
        }

        [Test]
        public void FileOpenTakesTheShiftOnlyWithSharedRooms()
        {
            var t = Hall();
            ToBoard(t);
            t.Fail(LineFailure.NotEligible, 0, LineVerb.FileOpen, 1, (int)TaskKind.WeekendShift);
            t.Fail(LineFailure.NotEligible, 0, LineVerb.FileShred, 1, (int)TaskKind.WeekendShift);
        }

        // ---- bots

        static void Step(LineTest t, LineBot bot, int seat, LineRoomSense sense, List<LineAction> sent = null)
        {
            bot.SetRoomSense(sense);
            var a = bot.Next(t.View(seat), t.Engine.Config, t.Now);
            if (a == null) return;
            sent?.Add(a);
            Assert.IsTrue(t.Engine.Apply(seat, LineCashCountTests.Fresh(a), t.Now).Accepted, a.ToString());
        }

        [Test]
        public void AnHonestBotWritesItsNameAndWritesItAgainWhenErased()
        {
            var t = Hall();
            ToBoard(t);
            var honest = new LineBot(0, 21, LineBotPolicy.Honest);
            Assert.AreEqual(LineChoice.Volunteer, honest.PlannedTaskChoice(t.View(0)));
            Step(t, honest, 0, new LineRoomSense { InRoom = true });
            Assert.IsTrue(honest.BoardWantsBoard);
            Assert.AreEqual(-1, honest.BoardEraseTarget);
            Assert.AreEqual(LineBot.ActNone, honest.RoomAct);
            Assert.AreEqual(LineChoice.Volunteer, honest.PlannedTaskChoice(t.View(0)));
            // at the board: the pen (a hold), then the name
            var at = new LineRoomSense { InRoom = true, AtBoard = true };
            Step(t, honest, 0, at);
            Assert.AreEqual(LineBot.ActWrite, honest.RoomAct);
            Assert.AreEqual(t.Now, honest.RoomActStart, 1e-9);
            Assert.AreEqual(LineBot.SayWriteName, honest.RoomSay(t.Now));
            for (int i = 0; i < 8; i++) { t.Advance(0.25); Step(t, honest, 0, at); }
            Assert.AreEqual(new[] { 0 }, Names(t).ToArray());
            Assert.IsFalse(honest.BoardWantsBoard);
            // erased: it walks back and writes again
            Ok(t, 3, LineBoard.Erase, 0);
            t.Advance(0.25);
            Step(t, honest, 0, new LineRoomSense { InRoom = true });
            Assert.IsTrue(honest.BoardWantsBoard);
            Assert.AreEqual(LineBot.SayNameGone, honest.RoomSay(t.Now));
            for (int i = 0; i < 12; i++) { t.Advance(0.25); Step(t, honest, 0, at); }
            Assert.AreEqual(new[] { 0 }, Names(t).ToArray());
        }

        [Test]
        public void AGreedyBotNeverWritesAndErasesLateWhenNobodyLooks()
        {
            var t = Hall();
            ToBoard(t);
            var greedy = new LineBot(1, 22, LineBotPolicy.Greedy);
            Ok(t, 0, LineBoard.Write);
            var at = new LineRoomSense { InRoom = true, AtBoard = true };
            var sent = new List<LineAction>();
            double lockAt = t.View().Task.Board.LockAt;
            // early in the play: nothing to do at the board
            Step(t, greedy, 1, at, sent);
            Assert.IsFalse(greedy.BoardWantsBoard);
            Assert.AreEqual(-1, greedy.BoardEraseTarget);
            Assert.AreEqual(LineChoice.Skip, greedy.PlannedTaskChoice(t.View(1)));
            Assert.AreEqual(lockAt - 12.0, greedy.WakeAt, 1e-6, "it wakes for the erase window");
            t.Advance(lockAt - 12.0 - t.Now);
            // in the window, watched: it wants the board and the name, but does not begin
            Step(t, greedy, 1, new LineRoomSense { InRoom = true, AtBoard = true, Watched = true }, sent);
            Assert.IsTrue(greedy.BoardWantsBoard);
            Assert.AreEqual(0, greedy.BoardEraseTarget);
            Assert.AreEqual(LineBot.ActNone, greedy.RoomAct);
            // unwatched: the sponge (a hold), then the erase
            t.Advance(0.25);
            Step(t, greedy, 1, at, sent);
            Assert.AreEqual(LineBot.ActErase, greedy.RoomAct);
            Assert.AreEqual(0, greedy.RoomActTarget);
            for (int i = 0; i < 10; i++) { t.Advance(0.25); Step(t, greedy, 1, at, sent); }
            Assert.AreEqual(1, sent.Count);
            Assert.AreEqual(LineVerb.Board, sent[0].Verb);
            Assert.AreEqual(new[] { LineBoard.Erase, 0 }, new[] { sent[0].A, sent[0].Target });
            Assert.AreEqual(0, Names(t).Count);
            Assert.AreEqual(0, t.View(1).Task.Board.ErasesLeft);
            Assert.IsFalse(greedy.BoardWantsBoard);
            t.Until(LinePhase.TaskReveal);
            Assert.AreEqual(LineChoice.Skip, t.View(1).Task.MyChoice);
        }

        [Test]
        public void NoEraseWhenTheShiftIsStaffedAnywayOrTheBotIsHonest()
        {
            var t = Hall();
            ToBoard(t);
            Ok(t, 0, LineBoard.Write);
            Ok(t, 2, LineBoard.Write);
            Ok(t, 3, LineBoard.Write);
            var greedy = new LineBot(1, 22, LineBotPolicy.Greedy);
            var honest = new LineBot(1, 23, LineBotPolicy.Honest);
            var at = new LineRoomSense { InRoom = true, AtBoard = true };
            t.Advance(t.View().Task.Board.LockAt - 6.0 - t.Now);
            var sent = new List<LineAction>();
            for (int i = 0; i < 12; i++) { Step(t, greedy, 1, at, sent); t.Advance(0.25); }
            Assert.AreEqual(0, sent.Count, "three names for two places: an erase would not make it short");
            Assert.AreEqual(-1, greedy.BoardEraseTarget);
            Ok(t, 3, LineBoard.Wipe);
            honest.SetRoomSense(at);
            honest.Next(t.View(1), t.Engine.Config, t.Now);
            Assert.AreEqual(-1, honest.BoardEraseTarget);
            Assert.AreNotEqual(LineBot.ActErase, honest.RoomAct);
        }

        [Test]
        public void AMixedBotDoesWhatItsPreviewSaid()
        {
            foreach (int seed in new[] { 1, 2, 3, 4, 5, 6 })
            {
                var t = Hall();
                ToBoard(t);
                var mixed = new LineBot(0, seed, LineBotPolicy.Mixed);
                int planned = mixed.PlannedTaskChoice(t.View(0));
                var at = new LineRoomSense { InRoom = true, AtBoard = true };
                for (int i = 0; i < 12; i++) { Step(t, mixed, 0, at); t.Advance(0.25); }
                Assert.AreEqual(planned == LineChoice.Volunteer, Names(t).Contains(0), "seed " + seed);
            }
        }

        /// <summary>Bots alone play a whole shared-rooms match (simple bodies: always at the machine / the board, a pocket or an
        /// erase seen by the next seat) and the files they get from it are opened or shredded like any other.</summary>
        [Test]
        public void BotsPlayAWholeSharedRoomsMatch()
        {
            int pockets = 0, erases = 0, files = 0;
            foreach (int seed in new[] { 731, 732, 733 })
            {
                var t = Hall(5, seed);
                var policies = new[] { LineBotPolicy.Greedy, LineBotPolicy.Honest, LineBotPolicy.Mixed, LineBotPolicy.Greedy, LineBotPolicy.Honest };
                var bots = t.Ids.Select(id => new LineBot(id, seed * 10 + id, policies[id])).ToArray();
                var carry = new int[5];
                for (int step = 0; step < 20000 && !t.Engine.IsFinished; step++)
                {
                    foreach (int id in t.Ids)
                    {
                        var v = t.View(id);
                        var sense = new LineRoomSense { InRoom = true, AtMachine = true, AtBoard = true };
                        if (v.Phase == LinePhase.TaskPlay && v.Task != null && v.Task.Count != null)
                        {
                            var pool = v.Task.Count.Bundles.Where(b => b.State == LineBundle.Pool).Select(b => b.Id).ToList();
                            var mates = v.Task.Group.Where(x => x != id).ToList();
                            if (!pool.Contains(carry[id]) || mates.Any(m => carry[m] == carry[id] && m < id)) carry[id] = pool.Count > 0 ? pool[(id * 3) % pool.Count] : -1;
                            sense.Carrying = carry[id];
                        }
                        bots[id].SetRoomSense(sense);
                        var a = bots[id].Next(v, t.Engine.Config, t.Now);
                        if (a == null) continue;
                        var r = t.Engine.Apply(id, LineCashCountTests.Fresh(a), t.Now);
                        if (!r.Accepted) continue;
                        // the next seat sees every pocket and every erase
                        if (a.Verb == LineVerb.Count && a.A == LineCount.Pocket || a.Verb == LineVerb.Board && a.A == LineBoard.Erase)
                            t.Engine.ReportSeen((id + 1) % 5, id, t.Now);
                    }
                    t.Advance(0.25);
                }
                Assert.IsTrue(t.Engine.IsFinished, "seed " + seed);
                var res = t.Engine.Result;
                Assert.IsTrue(res.SharedRooms);
                Assert.AreEqual(5, res.Counts.Count);
                Assert.IsTrue(res.Counts.Where(s => policies[s.Player] == LineBotPolicy.Honest).All(s => s.Pocketed == 0));
                Assert.IsTrue(res.Erases.All(x => policies[x.Eraser] != LineBotPolicy.Honest));
                Assert.IsFalse(res.Files.Any(f => f.State == LineFileState.Held), "every file was decided or expired");
                pockets += res.Counts.Sum(s => s.Pocketed);
                erases += res.Erases.Count;
                files += res.Files.Count(f => f.Task == TaskKind.WeekendShift && f.State != LineFileState.Expired);
            }
            Assert.Greater(pockets, 0);
            Assert.Greater(erases, 0);
            Assert.Greater(files, 0, "a bot decided an erase file");
        }
    }
}
