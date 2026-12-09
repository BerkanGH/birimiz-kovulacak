using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BirimizKovulacak.Core.Tests.Line
{
    /// <summary>Shared rooms: "Nöbet Panosu" (docs/V6_SHARED_ROOMS.md), the Weekend Shift played on the hall's board.</summary>
    public class LineBoardTests
    {
        /// <summary>The hall without its blackout (the board alone; "Elektrik Kesildi" has LineBlackoutTests).</summary>
        static LineTest Hall(int count = 4, int seed = 731, System.Action<LineConfig> configure = null)
        {
            return LineCashCountTests.Rooms(count, seed, c => { c.BlackoutChance = 0f; configure?.Invoke(c); });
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

        /// <summary>A bot of the policy, at the seat, whose week coins say <paramref name="erases"/> / <paramref name="rescues"/>
        /// (and, for Mixed, which volunteers when <paramref name="volunteers"/>).</summary>
        static LineBot Find(LineTest t, int seat, LineBotPolicy policy, bool? erases = null, bool? rescues = null, bool? volunteers = null)
        {
            for (int seed = 1; seed < 400; seed++)
            {
                var bot = new LineBot(seat, seed, policy);
                var v = t.View(seat);
                if (erases.HasValue && bot.BoardEraser(v) != erases.Value) continue;
                if (rescues.HasValue && bot.BoardRescuer(v) != rescues.Value) continue;
                if (volunteers.HasValue && (bot.PlannedTaskChoice(v) == LineChoice.Volunteer) != volunteers.Value) continue;
                return bot;
            }
            Assert.Fail("no seed for " + policy);
            return null;
        }

        [Test]
        public void ASignedBotErasesLateUnwatchedOnlyWhenThatMakesTheShiftShort()
        {
            var t = Hall();
            ToBoard(t);
            Assert.AreEqual(2, t.View().Task.Board.Needed);
            var mixed = Find(t, 1, LineBotPolicy.Mixed, erases: true, volunteers: true);
            var at = new LineRoomSense { InRoom = true, AtBoard = true };
            var sent = new List<LineAction>();
            double lockAt = t.View().Task.Board.LockAt;
            // early: it signs (a hold at the board, then the name)
            for (int i = 0; i < 8; i++) { Step(t, mixed, 1, at, sent); t.Advance(0.25); }
            Assert.AreEqual(new[] { 1 }, Names(t).ToArray());
            Ok(t, 0, LineBoard.Write);
            Step(t, mixed, 1, at, sent);
            Assert.IsFalse(mixed.BoardWantsBoard);
            Assert.AreEqual(-1, mixed.BoardEraseTarget);
            Assert.AreEqual(lockAt - 10.0, mixed.WakeAt, 1e-6, "it wakes for the erase window");
            t.Advance(lockAt - 10.0 - t.Now);
            // in the window, watched: it wants the board and the name, but does not begin
            Step(t, mixed, 1, new LineRoomSense { InRoom = true, AtBoard = true, Watched = true }, sent);
            Assert.IsTrue(mixed.BoardWantsBoard);
            Assert.AreEqual(0, mixed.BoardEraseTarget);
            Assert.AreEqual(LineBot.ActNone, mixed.RoomAct);
            // unwatched: the sponge (a hold), then the erase
            t.Advance(0.25);
            Step(t, mixed, 1, at, sent);
            Assert.AreEqual(LineBot.ActErase, mixed.RoomAct);
            Assert.AreEqual(0, mixed.RoomActTarget);
            for (int i = 0; i < 10; i++) { t.Advance(0.25); Step(t, mixed, 1, at, sent); }
            Assert.AreEqual(2, sent.Count);
            Assert.AreEqual(new[] { LineBoard.Erase, 0 }, new[] { sent[1].A, sent[1].Target });
            Assert.AreEqual(new[] { 1 }, Names(t).ToArray(), "its own name stays, the shift is short");
            Assert.AreEqual(0, t.View(1).Task.Board.ErasesLeft);
            Assert.IsFalse(mixed.BoardWantsBoard);
            t.Until(LinePhase.TaskReveal);
            Assert.AreEqual(LineChoice.Volunteer, t.View(1).Task.MyChoice);
        }

        [Test]
        public void NoEraseByASkipperOrWhenTheShiftIsStaffedAnywayOrByHonest()
        {
            var t = Hall();
            ToBoard(t);
            // a skipper never erases: one name off a full board would cost it its own pay and suç
            var greedy = Find(t, 1, LineBotPolicy.Greedy, erases: true, rescues: false);
            Ok(t, 0, LineBoard.Write);
            Ok(t, 2, LineBoard.Write);
            var at = new LineRoomSense { InRoom = true, AtBoard = true };
            t.Advance(t.View().Task.Board.LockAt - 9.0 - t.Now);
            var sent = new List<LineAction>();
            for (int i = 0; i < 12; i++) { Step(t, greedy, 1, at, sent); t.Advance(0.25); }
            Assert.AreEqual(0, sent.Count, "not on the board itself: no erase");
            Assert.AreEqual(-1, greedy.BoardEraseTarget);
            // three names for two places: an erase would not make it short
            var t2 = Hall();
            ToBoard(t2);
            var mixed = Find(t2, 1, LineBotPolicy.Mixed, erases: true, volunteers: true);
            for (int i = 0; i < 8; i++) { Step(t2, mixed, 1, at); t2.Advance(0.25); }
            Ok(t2, 0, LineBoard.Write);
            Ok(t2, 2, LineBoard.Write);
            t2.Advance(t2.View().Task.Board.LockAt - 9.0 - t2.Now);
            var sent2 = new List<LineAction>();
            for (int i = 0; i < 12; i++) { Step(t2, mixed, 1, at, sent2); t2.Advance(0.25); }
            Assert.AreEqual(0, sent2.Count);
            Assert.AreEqual(3, Names(t2).Count);
            // Honest never
            Ok(t2, 2, LineBoard.Wipe);
            var honest = new LineBot(1, 23, LineBotPolicy.Honest);
            Assert.IsFalse(honest.BoardEraser(t2.View(1)));
            honest.SetRoomSense(at);
            honest.Next(t2.View(1), t2.Engine.Config, t2.Now);
            Assert.AreEqual(-1, honest.BoardEraseTarget);
            Assert.AreNotEqual(LineBot.ActErase, honest.RoomAct);
        }

        [Test]
        public void AShortBoardGetsARescueSignatureLate()
        {
            var t = Hall();
            ToBoard(t);
            var greedy = Find(t, 1, LineBotPolicy.Greedy, rescues: true);
            Assert.AreEqual(LineChoice.Skip, greedy.PlannedTaskChoice(t.View(1)));
            Ok(t, 0, LineBoard.Write);
            var at = new LineRoomSense { InRoom = true, AtBoard = true };
            double lockAt = t.View().Task.Board.LockAt;
            Step(t, greedy, 1, at);
            Assert.IsFalse(greedy.BoardWantsBoard, "early: a skipper");
            Assert.AreEqual(lockAt - 18.0, greedy.WakeAt, 1e-6, "it wakes when a short board gets rescued");
            t.Advance(lockAt - 18.0 - t.Now);
            for (int i = 0; i < 8; i++) { Step(t, greedy, 1, at); t.Advance(0.25); }
            Assert.AreEqual(new[] { 0, 1 }, Names(t).ToArray());
            Assert.IsTrue(greedy.RescuedBoard(t.View(1).WeekId, 2));
            Assert.AreEqual(LineChoice.Volunteer, greedy.PlannedTaskChoice(t.View(1)));
            // a board full enough gets no rescue
            var t2 = Hall();
            ToBoard(t2);
            var other = Find(t2, 1, LineBotPolicy.Greedy, rescues: true);
            Ok(t2, 0, LineBoard.Write);
            Ok(t2, 2, LineBoard.Write);
            t2.Advance(t2.View().Task.Board.LockAt - 17.0 - t2.Now);
            for (int i = 0; i < 8; i++) { Step(t2, other, 1, at); t2.Advance(0.25); }
            Assert.AreEqual(2, Names(t2).Count);
            Assert.IsFalse(other.BoardWantsBoard);
        }

        [Test]
        public void AnHonestBotThatSaidItWouldNotSignKeepsItsWord()
        {
            var t = Hall();
            ToBoard(t);
            var at = new LineRoomSense { InRoom = true, AtBoard = true };
            double lockAt = t.View().Task.Board.LockAt;
            // seat 3 is not among the cleanest Needed + 1: an Honest skipper
            var honest = new LineBot(3, 31, LineBotPolicy.Honest);
            var keeps = new LineBot(3, 32, LineBotPolicy.Honest);
            Assert.AreEqual(LineChoice.Skip, honest.PlannedTaskChoice(t.View(3)));
            Assert.IsTrue(honest.BoardRescuer(t.View(3)), "no word given yet: it would sign a short board");
            keeps.NoteShiftSkipClaim(t.View(3).WeekId, 2);
            Assert.IsFalse(keeps.BoardRescuer(t.View(3)));
            t.Advance(lockAt - 18.0 - t.Now);
            for (int i = 0; i < 8; i++) { Step(t, keeps, 3, at); t.Advance(0.25); }
            Assert.AreEqual(0, Names(t).Count);
            for (int i = 0; i < 8; i++) { Step(t, honest, 3, at); t.Advance(0.25); }
            Assert.AreEqual(new[] { 3 }, Names(t).ToArray());
        }

        [Test]
        public void AnHonestSignerKeepsAnEyeOnTheBoardLate()
        {
            var t = Hall();
            ToBoard(t);
            var honest = new LineBot(0, 21, LineBotPolicy.Honest);
            var at = new LineRoomSense { InRoom = true, AtBoard = true };
            for (int i = 0; i < 8; i++) { Step(t, honest, 0, at); t.Advance(0.25); }
            Assert.AreEqual(new[] { 0 }, Names(t).ToArray());
            Assert.IsFalse(honest.BoardGuard(t.Now));
            double lockAt = t.View().Task.Board.LockAt;
            t.Advance(lockAt - 14.0 - t.Now);
            Step(t, honest, 0, new LineRoomSense { InRoom = true });
            Assert.IsTrue(honest.BoardGuard(t.Now));
            bool glance = false, away = false;
            for (int i = 0; i < 40; i++) { if (honest.BoardGlance(t.Now + 0.1 * i)) glance = true; else away = true; }
            Assert.IsTrue(glance && away, "it looks at the board now and then, not all the time");
            Assert.IsFalse(honest.BoardGuard(lockAt + 0.1));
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
