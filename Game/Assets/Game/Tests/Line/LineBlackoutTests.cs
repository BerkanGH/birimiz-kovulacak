using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BirimizKovulacak.Core.Tests.Line
{
    /// <summary>Shared rooms: "Elektrik Kesildi" (docs/V6_SHARED_ROOMS.md §15), the hall's blackout during Nöbet Panosu
    /// with the makas.</summary>
    public class LineBlackoutTests
    {
        static LineTest Hall(int count = 4, int seed = 731, System.Action<LineConfig> configure = null)
        {
            return LineCashCountTests.Rooms(count, seed, configure);
        }

        /// <summary>Clean tasks 1 and 2 and the start of the board.</summary>
        static void ToBoard(LineTest t)
        {
            t.PlayTask(0, LineTest.Share);
            for (int i = 0; i < 100 && !(t.Engine.Phase == LinePhase.TaskPlay && t.View().TaskNumber == 2); i++) t.Next();
            Assert.AreEqual(LinePhase.TaskPlay, t.Engine.Phase);
            Assert.IsNotNull(t.View().Task.Board);
        }

        /// <summary>From the board's start to the moment the lights go out; returns the blackout as seat 0 sees it.</summary>
        static LineBlackoutView ToDark(LineTest t)
        {
            for (int i = 0; i < 400 && t.View().Task.Board.Blackout == null; i++) t.Advance(0.25);
            var bo = t.View().Task.Board.Blackout;
            Assert.IsNotNull(bo, "the lights went out");
            Assert.That(t.Now, Is.InRange(bo.Start, bo.Start + 0.25));
            return t.View().Task.Board.Blackout;
        }

        static LineActionResult Makas(LineTest t, int id, int verb, int target = -1) { return t.DoFull(id, LineVerb.Blackout, target, verb, -1, -1); }

        static void Ok(LineTest t, int id, int verb, int target = -1)
        {
            var r = Makas(t, id, verb, target);
            Assert.IsTrue(r.Accepted, "makas " + verb + " by " + id + ": " + r);
        }

        static void Refused(LineTest t, LineFailure expected, int id, int verb, int target = -1)
        {
            var r = Makas(t, id, verb, target);
            Assert.IsFalse(r.Accepted, "makas " + verb + " by " + id + " should fail");
            Assert.AreEqual(expected, r.Failure, "makas " + verb + " by " + id);
        }

        [Test]
        public void NoBlackoutWithoutTheHallOrTheChance()
        {
            var off = new LineTest();
            off.ToMeeting1();
            for (int i = 0; i < 100 && !(off.Engine.Phase == LinePhase.TaskPlay && off.View().TaskNumber == 2); i++) off.Next();
            Refused(off, LineFailure.NotAvailable, 0, LineBlackout.Grab);
            off.Finish();
            Assert.IsNull(off.Engine.Result.Blackout);
            Assert.IsFalse(off.Events.Any(e => e.Type == LineEventType.BlackoutStarted));
            // the shared rooms with no chance: the board alone
            var none = Hall(configure: c => c.BlackoutChance = 0f);
            ToBoard(none);
            for (int i = 0; i < 300 && none.Engine.Phase == LinePhase.TaskPlay; i++) { Assert.IsNull(none.View().Task.Board.Blackout); none.Advance(0.25); }
            Refused(none, LineFailure.NotAvailable, 0, LineBlackout.Grab);
            none.Finish();
            Assert.IsNull(none.Engine.Result.Blackout);
            Assert.IsFalse(none.Engine.Result.Players.Any(p => none.Engine.Result.PrimLog.Any(x => x.Reason == PrimReason.Snip)));
        }

        [Test]
        public void TheLightsGoOutOnceInsideTheWindow()
        {
            foreach (int seed in Enumerable.Range(1, 30))
            {
                var t = Hall(seed: seed);
                ToBoard(t);
                double playStart = t.View().PhaseStartTime, play = t.Engine.PhaseEndTime - playStart, lockAt = t.View().Task.Board.LockAt;
                Assert.AreEqual(75.0, play, 1e-6);
                var bo = ToDark(t);
                Assert.AreEqual(20.0, bo.End - bo.Start, 1e-6, "seed " + seed);
                Assert.GreaterOrEqual(bo.Start, playStart + 0.3 * play - 1e-6);
                Assert.LessOrEqual(bo.Start, playStart + 0.6 * play + 1e-6);
                Assert.LessOrEqual(bo.End, lockAt - 10.0 + 1e-6, "lights back at least 10 s before the lock");
                Assert.That(bo.Spot, Is.InRange(0, LineBlackout.Spots - 1));
                Assert.IsTrue(bo.Dark);
                Assert.IsFalse(bo.Over);
                Assert.AreEqual(-1, bo.Snips, "the count is told when the lights are back");
                var started = t.Events.Where(e => e.Type == LineEventType.BlackoutStarted).ToList();
                Assert.AreEqual(1, started.Count);
                Assert.AreEqual(LineAudience.All, started[0].Audience);
                Assert.AreEqual(20, started[0].A);
                Assert.AreEqual(bo.Start, started[0].Time, 1e-9);
                t.Advance(bo.End - t.Now);
                var after = t.View(2).Task.Board.Blackout;
                Assert.IsFalse(after.Dark);
                Assert.IsTrue(after.Over);
                Assert.AreEqual(0, after.Snips);
                var ended = t.Events.Single(e => e.Type == LineEventType.BlackoutEnded);
                Assert.AreEqual(LineAudience.All, ended.Audience);
                Assert.AreEqual(0, ended.A);
                t.Until(LinePhase.TaskReveal);
                Assert.AreEqual(1, t.Events.Count(e => e.Type == LineEventType.BlackoutStarted), "once");
            }
        }

        [Test]
        public void ShortRunsStillPlayTheWholeDarkness()
        {
            // -DurationScale 0.3: the board plays its floor (50 s): lights out at 15 s, back at 35 s, the lock at 45 s
            foreach (int seed in new[] { 3, 17, 99 })
            {
                var t = Hall(seed: seed, configure: c => c.Durations.Scale(0.3f));
                ToBoard(t);
                double playStart = t.View().PhaseStartTime;
                Assert.AreEqual(50.0, t.Engine.PhaseEndTime - playStart, 1e-6);
                var bo = ToDark(t);
                Assert.AreEqual(playStart + 15.0, bo.Start, 1e-6);
                Assert.AreEqual(playStart + 35.0, bo.End, 1e-6);
            }
            // a play too short for the whole window: shortened to fit; shorter than the minimum: none
            var tight = Hall(configure: c => { c.Durations.RoomBoard = 40f; c.RoomBoardMinPlay = 40f; });
            ToBoard(tight);
            var x = ToDark(tight);
            Assert.AreEqual(12.0, x.Start - tight.View().PhaseStartTime, 1e-6);
            Assert.AreEqual(13.0, x.End - x.Start, 1e-6);
            var none = Hall(configure: c => { c.Durations.RoomBoard = 30f; c.RoomBoardMinPlay = 30f; });
            ToBoard(none);
            none.Until(LinePhase.TaskReveal);
            Assert.IsFalse(none.Events.Any(e => e.Type == LineEventType.BlackoutStarted));
        }

        [Test]
        public void TheBoardRestsInTheDark()
        {
            var t = Hall();
            ToBoard(t);
            t.Ok(0, LineVerb.Board, a: LineBoard.Write);
            var bo = ToDarkFromBoard(t);
            Assert.AreEqual(LineFailure.WrongPhase, t.DoFull(1, LineVerb.Board, -1, LineBoard.Write, -1, -1).Failure);
            Assert.AreEqual(LineFailure.WrongPhase, t.DoFull(0, LineVerb.Board, -1, LineBoard.Wipe, -1, -1).Failure);
            Assert.AreEqual(LineFailure.WrongPhase, t.DoFull(1, LineVerb.Board, 0, LineBoard.Erase, -1, -1).Failure);
            Assert.AreEqual(new[] { 0 }, t.View(3).Task.Board.Names.ToArray(), "the names stay");
            t.Advance(bo.End - t.Now);
            Assert.IsTrue(t.DoFull(1, LineVerb.Board, -1, LineBoard.Write, -1, -1).Accepted, "the lights are back");
        }

        static LineBlackoutView ToDarkFromBoard(LineTest t)
        {
            for (int i = 0; i < 400 && t.View().Task.Board.Blackout == null; i++) t.Advance(0.25);
            var bo = t.View().Task.Board.Blackout;
            t.Advance(bo.Start + 0.5 - t.Now);
            return bo;
        }

        [Test]
        public void TheFirstToPickTheMakasUpHoldsItInSecret()
        {
            var t = Hall();
            ToBoard(t);
            Refused(t, LineFailure.WrongPhase, 1, LineBlackout.Grab);
            var bo = ToDarkFromBoard(t);
            Refused(t, LineFailure.BadParam, 1, 7);
            t.Events.Clear();
            Ok(t, 2, LineBlackout.Grab);
            Refused(t, LineFailure.AlreadyUsed, 2, LineBlackout.Grab);
            Refused(t, LineFailure.AlreadyResolved, 1, LineBlackout.Grab);
            var taken = t.Events.Where(e => e.Type == LineEventType.MakasTaken).ToList();
            Assert.AreEqual(1, taken.Count);
            Assert.AreEqual(LineAudience.Player, taken[0].Audience);
            Assert.AreEqual(2, taken[0].AudiencePlayer);
            Assert.AreEqual(2, taken[0].Actor);
            Assert.IsTrue(t.View(2).Task.Board.Blackout.Holding);
            foreach (int id in new[] { 0, 1, 3 })
            {
                var v = t.View(id).Task.Board.Blackout;
                Assert.IsTrue(v.Taken, "the glint is gone for everyone");
                Assert.IsFalse(v.Holding);
            }
            // the lights come back: the makas is gone with the darkness
            t.Advance(bo.End - t.Now);
            Refused(t, LineFailure.WrongPhase, 2, LineBlackout.Snip, 0);
        }

        [Test]
        public void ASnipMovesPrimAndOnlyTheTwoOfThemKnow()
        {
            var t = Hall();
            ToBoard(t);
            ToDarkFromBoard(t);
            Refused(t, LineFailure.NotEligible, 1, LineBlackout.Snip, 0);
            Ok(t, 2, LineBlackout.Grab);
            Refused(t, LineFailure.Self, 2, LineBlackout.Snip, 2);
            Refused(t, LineFailure.InvalidTarget, 2, LineBlackout.Snip, 7);
            int victim = t.Prim(0), holder = t.Prim(2), other = t.Prim(1);
            t.Events.Clear();
            Ok(t, 2, LineBlackout.Snip, 0);
            Assert.AreEqual(victim - 2, t.Prim(0));
            Assert.AreEqual(holder + 2, t.Prim(2));
            Assert.AreEqual(other, t.Prim(1));
            var snips = t.Events.Where(e => e.Type == LineEventType.Snipped).ToList();
            Assert.AreEqual(2, snips.Count, "the victim and the holder, nobody else");
            var toVictim = snips.Single(e => e.AudiencePlayer == 0);
            Assert.AreEqual(-1, toVictim.Actor, "never who");
            Assert.AreEqual(0, toVictim.Target);
            Assert.AreEqual(2, toVictim.A);
            var toHolder = snips.Single(e => e.AudiencePlayer == 2);
            Assert.AreEqual(2, toHolder.Actor);
            Assert.AreEqual(0, toHolder.Target);
            Assert.AreEqual(2, toHolder.A);
            Assert.IsFalse(t.Events.Any(e => e.Audience == LineAudience.All && e.Type != LineEventType.PhaseChanged), "nothing public");
            var cut = t.View(0).Task.Board.Blackout;
            Assert.AreEqual(1, cut.Cut.Count);
            Assert.AreEqual(-1, cut.Cut[0].Holder);
            Assert.AreEqual(2, cut.Cut[0].Amount);
            Assert.AreEqual(0, cut.Mine.Count);
            var mine = t.View(2).Task.Board.Blackout;
            Assert.AreEqual(1, mine.Mine.Count);
            Assert.AreEqual(0, mine.Mine[0].Victim);
            foreach (int id in new[] { 1, 3 })
            {
                var v = t.View(id).Task.Board.Blackout;
                Assert.AreEqual(0, v.Mine.Count + v.Cut.Count);
                Assert.AreEqual(-1, v.Snips);
            }
            // once per colleague, at most SnipMax (2)
            Refused(t, LineFailure.AlreadyUsed, 2, LineBlackout.Snip, 0);
            Ok(t, 2, LineBlackout.Snip, 3);
            Refused(t, LineFailure.LimitReached, 2, LineBlackout.Snip, 1);
            var bo = t.View(1).Task.Board.Blackout;
            t.Advance(bo.End - t.Now);
            Assert.AreEqual(2, t.View(1).Task.Board.Blackout.Snips, "the count is public when the lights are back");
            Assert.AreEqual(2, t.Events.Single(e => e.Type == LineEventType.BlackoutEnded).A);
        }

        [Test]
        public void ASnipNeverTakesMoreThanTheVictimHas()
        {
            var t = Hall(configure: c => { c.SnipAmount = 50; c.SnipMax = 3; });
            ToBoard(t);
            ToDarkFromBoard(t);
            Ok(t, 1, LineBlackout.Grab);
            int victim = t.Prim(3), holder = t.Prim(1);
            Ok(t, 1, LineBlackout.Snip, 3);
            Assert.AreEqual(0, t.Prim(3));
            Assert.AreEqual(holder + victim, t.Prim(1), "the holder gains what was cut");
            Assert.AreEqual(victim, t.View(1).Task.Board.Blackout.Mine[0].Amount);
            // a victim with nothing left: the snip happens, nothing moves
            var t2 = Hall(configure: c => c.SnipAmount = 0);
            ToBoard(t2);
            ToDarkFromBoard(t2);
            Ok(t2, 1, LineBlackout.Grab);
            int before = t2.Prim(1);
            Ok(t2, 1, LineBlackout.Snip, 3);
            Assert.AreEqual(before, t2.Prim(1));
            Assert.AreEqual(0, t2.View(3).Task.Board.Blackout.Cut[0].Amount);
        }

        [Test]
        public void SuspicionsAreTheObserversOwnAndOnlyAfterASnip()
        {
            var t = Hall();
            ToBoard(t);
            var bo = ToDarkFromBoard(t);
            Assert.IsFalse(t.Engine.ReportRoom(1, LineRoomFact.SnipNear, 2, t.Now), "no snip yet");
            Ok(t, 2, LineBlackout.Grab);
            Ok(t, 2, LineBlackout.Snip, 0);
            t.Advance(bo.End - t.Now);
            Assert.IsTrue(t.Engine.ReportRoom(1, LineRoomFact.SnipNear, 2, t.Now));
            Assert.IsFalse(t.Engine.ReportRoom(1, LineRoomFact.SnipNear, 2, t.Now), "once per pair");
            Assert.IsFalse(t.Engine.ReportRoom(1, LineRoomFact.SnipNear, 1, t.Now), "not oneself");
            Assert.IsFalse(t.Engine.ReportRoom(1, LineRoomFact.SnipNear, 9, t.Now));
            Assert.IsTrue(t.Engine.ReportRoom(0, LineRoomFact.SnipNear, 3, t.Now));
            Assert.AreEqual(new[] { 2 }, t.View(1).Task.Board.Blackout.Suspects.ToArray());
            Assert.AreEqual(new[] { 3 }, t.View(0).Task.Board.Blackout.Suspects.ToArray());
            Assert.AreEqual(0, t.View(2).Task.Board.Blackout.Suspects.Count);
            t.Until(LinePhase.TaskReveal);
            Assert.IsFalse(t.Engine.ReportRoom(1, LineRoomFact.SnipNear, 3, t.Now), "only during the play");
            // no file comes of the dark
            Assert.IsFalse(t.View(1).Mine.Files.Any(f => f.Task == TaskKind.WeekendShift));
        }

        [Test]
        public void TheDossierCountsTheSnipsAndTheResultsTellEverything()
        {
            var t = Hall();
            ToBoard(t);
            var bo = ToDarkFromBoard(t);
            Ok(t, 3, LineBlackout.Grab);
            Ok(t, 3, LineBlackout.Snip, 1);
            t.Advance(bo.End - t.Now);
            Assert.IsTrue(t.Engine.ReportRoom(0, LineRoomFact.SnipNear, 3, t.Now));
            t.Until(LinePhase.CrisisCalls);
            var lines = t.View(0).Meeting.Dossier.Where(d => d.Kind == DossierKind.Snips).ToList();
            Assert.AreEqual(1, lines.Count);
            Assert.AreEqual(1, lines[0].N1);
            Assert.AreEqual(-1, lines[0].Player, "no names");
            Assert.AreEqual(-1, lines[0].N2, "no amounts");
            t.Finish();
            var r = t.Engine.Result;
            Assert.IsNotNull(r.Blackout);
            Assert.AreEqual(3, r.Blackout.Holder);
            Assert.AreEqual(bo.Start, r.Blackout.Start, 1e-9);
            Assert.AreEqual(1, r.Blackout.Snips.Count);
            Assert.AreEqual(new[] { 3, 1, 2 }, new[] { r.Blackout.Snips[0].Holder, r.Blackout.Snips[0].Victim, r.Blackout.Snips[0].Amount });
            Assert.AreEqual(new[] { 0 * 8 + 3 }, r.Blackout.Noted.ToArray());
            Assert.AreEqual(2, r.PrimLog.Count(x => x.Reason == PrimReason.Snip));
            var story = LineStory.Build(r, t.Config);
            var h = story.Headlines.SingleOrDefault(x => x.Kind == HeadlineKind.Snip);
            Assert.IsNotNull(h);
            Assert.AreEqual(new[] { 3, 1, -1, 2, 1 }, new[] { h.Player, h.Other, h.Other2, h.N1, h.N2 });
            Assert.AreEqual("makas", LineAwards.Id(AwardKind.Makas));
            Assert.AreEqual("snip", LineHeadlines.Id(HeadlineKind.Snip));
        }

        [Test]
        public void TheMakasAwardGoesToTheHolderWhoSnipped()
        {
            var r = new LineWeekResult();
            for (int i = 0; i < 4; i++) r.Players.Add(new LineWeekPlayerResult { Player = i, Prim = 6 + i, Blame = 1 });
            r.Blackout = new LineBlackoutResult { Holder = 2 };
            Assert.IsFalse(LineStory.Build(r, null).Awards.Any(a => a.Kind == AwardKind.Makas), "held, never snipped");
            r.Blackout.Snips.Add(new LineSnipView { Holder = 2, Victim = 0, Amount = 2, Time = 1 });
            r.Blackout.Snips.Add(new LineSnipView { Holder = 2, Victim = 3, Amount = 1, Time = 2 });
            var a = LineStory.Build(r, null).Awards.Single(x => x.Kind == AwardKind.Makas);
            Assert.AreEqual(new[] { 2, 0, 3, 2 }, new[] { a.Player, a.Other, a.N1, a.N2 });
            Assert.AreEqual(LineAwards.Count, LineAwards.Priority.Length);
            Assert.Less(LineAwards.Rank(AwardKind.CashRat), LineAwards.Rank(AwardKind.Makas));
            Assert.Less(LineAwards.Rank(AwardKind.Makas), LineAwards.Rank(AwardKind.Snitch));
        }

        [Test]
        public void TheBlackoutDrawsDoNotMoveTheRestOfTheMatch()
        {
            var on = Hall(seed: 4242);
            var off = Hall(seed: 4242, configure: c => c.BlackoutChance = 0f);
            on.Finish();
            off.Finish();
            var a = on.Engine.Result;
            var b = off.Engine.Result;
            Assert.IsNotNull(a.Blackout);
            Assert.IsNull(b.Blackout);
            Assert.AreEqual(b.Groups.Select(g => string.Join(",", g.Members)).ToArray(), a.Groups.Select(g => string.Join(",", g.Members)).ToArray());
            Assert.AreEqual(b.Players.Select(p => p.Prim).ToArray(), a.Players.Select(p => p.Prim).ToArray());
            Assert.AreEqual(b.Stakes.WeekType, a.Stakes.WeekType);
            // the same seed, the same darkness
            var again = Hall(seed: 4242);
            again.Finish();
            Assert.AreEqual(a.Blackout.Start, again.Engine.Result.Blackout.Start, 1e-12);
            Assert.AreEqual(a.Blackout.Spot, again.Engine.Result.Blackout.Spot);
            Assert.AreEqual(a.ResultHash, again.Engine.Result.ResultHash);
        }

        // ---- bots

        static LineBot Find(LineTest t, int seat, LineBotPolicy policy, bool goes)
        {
            for (int seed = 1; seed < 400; seed++)
            {
                var bot = new LineBot(seat, seed, policy);
                if (bot.MakasChance(t.View(seat)) == goes) return bot;
            }
            Assert.Fail("no seed for " + policy);
            return null;
        }

        static LineAction Step(LineTest t, LineBot bot, int seat, LineRoomSense sense)
        {
            bot.SetRoomSense(sense);
            var a = bot.Next(t.View(seat), t.Engine.Config, t.Now);
            if (a == null) return null;
            var r = t.Engine.Apply(seat, LineCashCountTests.Fresh(a), t.Now);
            Assert.IsTrue(r.Accepted, a + ": " + r);
            return a;
        }

        [Test]
        public void TheMakasChancesFollowThePolicy()
        {
            var t = Hall();
            ToBoard(t);
            var v = t.View(1);
            foreach (var (policy, low, high) in new[] { (LineBotPolicy.Greedy, 0.8, 0.98), (LineBotPolicy.Mixed, 0.33, 0.57), (LineBotPolicy.Honest, 0.04, 0.22) })
            {
                int n = 0;
                for (int seed = 1; seed <= 400; seed++) if (new LineBot(1, seed, policy).MakasChance(v)) n++;
                Assert.That(n / 400.0, Is.InRange(low, high), policy.ToString());
            }
        }

        [Test]
        public void AGreedyBotGoesForTheMakasAndSnipsTheRichestInReach()
        {
            var t = Hall();
            ToBoard(t);
            var bot = Find(t, 1, LineBotPolicy.Greedy, true);
            var bo = ToDarkFromBoard(t);
            var away = new LineRoomSense { InRoom = true };
            Assert.IsNull(Step(t, bot, 1, away));
            Assert.AreEqual(LineBot.GoalMakas, bot.BlackoutGoal, "to the glint");
            var a = Step(t, bot, 1, new LineRoomSense { InRoom = true, AtMakas = true });
            Assert.IsNotNull(a);
            Assert.AreEqual(LineVerb.Blackout, a.Verb);
            Assert.AreEqual(LineBlackout.Grab, a.A);
            Assert.IsTrue(t.View(1).Task.Board.Blackout.Holding);
            Assert.IsNull(Step(t, bot, 1, away));
            Assert.AreEqual(LineBot.GoalHunt, bot.BlackoutGoal);
            int target = bot.BlackoutHuntTarget;
            Assert.That(target, Is.Not.EqualTo(1).And.InRange(0, 3));
            var reach = new LineRoomSense { InRoom = true, Reach = 1 << target };
            Assert.IsNull(Step(t, bot, 1, reach));
            Assert.AreEqual(LineBot.ActSnip, bot.RoomAct);
            Assert.AreEqual(target, bot.RoomActTarget);
            t.Advance(bo.SnipHold + 0.01);
            a = Step(t, bot, 1, reach);
            Assert.IsNotNull(a, "the hold is done");
            Assert.AreEqual(LineBlackout.Snip, a.A);
            Assert.AreEqual(target, a.Target);
            Assert.AreEqual(1, t.View(1).Task.Board.Blackout.Mine.Count);
            Assert.AreEqual(-1, bot.RoomSay(t.Now), "the holder never talks in the dark");
            // a second rival (Greedy snips up to SnipMax)
            t.Advance(0.3);
            Step(t, bot, 1, away);
            Assert.AreEqual(LineBot.GoalHunt, bot.BlackoutGoal);
            Assert.AreNotEqual(target, bot.BlackoutHuntTarget);
            // a hold stops when the target steps out of reach
            int second = bot.BlackoutHuntTarget;
            Step(t, bot, 1, new LineRoomSense { InRoom = true, Reach = 1 << second });
            Assert.AreEqual(LineBot.ActSnip, bot.RoomAct);
            t.Advance(0.3);
            Step(t, bot, 1, away);
            Assert.AreNotEqual(LineBot.ActSnip, bot.RoomAct);
        }

        [Test]
        public void AnHonestHolderNeverSnipsAndNeverDeniesIt()
        {
            var t = Hall();
            ToBoard(t);
            var bot = Find(t, 2, LineBotPolicy.Honest, true);
            var bo = ToDarkFromBoard(t);
            Step(t, bot, 2, new LineRoomSense { InRoom = true });
            Assert.AreEqual(LineBot.GoalMakas, bot.BlackoutGoal);
            Assert.IsNotNull(Step(t, bot, 2, new LineRoomSense { InRoom = true, AtMakas = true }));
            Assert.IsTrue(t.View(2).Task.Board.Blackout.Holding);
            var all = new LineRoomSense { InRoom = true, Reach = 0b1011 };
            for (int i = 0; i < 20; i++) { Assert.IsNull(Step(t, bot, 2, all)); Assert.AreNotEqual(LineBot.ActSnip, bot.RoomAct); t.Advance(0.25); }
            t.Advance(bo.End + 0.1 - t.Now);
            for (int i = 0; i < 10; i++) { Step(t, bot, 2, all); Assert.AreNotEqual(LineBot.SayNoMakas, bot.RoomSay(t.Now)); t.Advance(0.25); }
        }

        [Test]
        public void TheLedgerTakesTheSnipsAndAWeakSuspicion()
        {
            var t = Hall();
            ToBoard(t);
            var bo = ToDarkFromBoard(t);
            var cfg = t.Engine.Config;
            Ok(t, 2, LineBlackout.Grab);
            var holder = new LineBotLedger(2);
            holder.Ingest(t.View(2));
            double before = holder.Estimate(cfg)[0];
            Ok(t, 2, LineBlackout.Snip, 0);
            holder.Ingest(t.View(2));
            Assert.AreEqual(before - 2, holder.Estimate(cfg)[0], 1e-9, "the holder knows the cut");
            t.Advance(bo.End - t.Now);
            var observer = new LineBotLedger(1);
            observer.Ingest(t.View(1));
            var victim = new LineBotLedger(0);
            victim.Ingest(t.View(0));
            double o0 = observer.Estimate(cfg)[2], v0 = victim.Estimate(cfg)[3];
            Assert.IsTrue(t.Engine.ReportRoom(1, LineRoomFact.SnipNear, 2, t.Now));
            Assert.IsTrue(t.Engine.ReportRoom(0, LineRoomFact.SnipNear, 3, t.Now));
            Assert.IsTrue(t.Engine.ReportRoom(2, LineRoomFact.SnipNear, 1, t.Now));
            observer.Ingest(t.View(1));
            victim.Ingest(t.View(0));
            double h0 = holder.Estimate(cfg)[1];
            holder.Ingest(t.View(2));
            Assert.AreEqual(o0 + LineBotLedger.SuspectWeight * 2, observer.Estimate(cfg)[2], 1e-9, "a weak suspicion");
            Assert.AreEqual(v0 + LineBotLedger.VictimSuspectWeight * 2, victim.Estimate(cfg)[3], 1e-9, "near a snip on me");
            Assert.AreEqual(t.Prim(0), victim.Estimate(cfg)[0], 1e-9, "my own prim is exact");
            Assert.AreEqual(h0, holder.Estimate(cfg)[1], 1e-9, "the holder knows better than to suspect");
        }
    }
}
