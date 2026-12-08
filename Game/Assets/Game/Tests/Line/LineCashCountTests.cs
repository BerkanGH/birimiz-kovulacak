using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BirimizKovulacak.Core.Tests.Line
{
    /// <summary>Shared rooms: "Kasa Sayımı" (docs/V6_SHARED_ROOMS.md) replaces Petty Cash in task slot 2.</summary>
    public class LineCashCountTests
    {
        static LineTest Rooms(int count = 4, int seed = 731, System.Action<LineConfig> configure = null)
        {
            return new LineTest(count, seed, configure, s => s.SharedRooms = true);
        }

        /// <summary>Plays task 1 (everyone shares) and stops at the start of Kasa Sayımı.</summary>
        static void ToCount(LineTest t)
        {
            t.PlayTask(0, LineTest.Share);
            for (int i = 0; i < 50 && !(t.Engine.Phase == LinePhase.TaskPlay && t.View().TaskNumber == 1); i++) t.Next();
            Assert.AreEqual(LinePhase.TaskPlay, t.Engine.Phase);
            Assert.AreEqual(TaskKind.CashCount, t.View().Task.Kind);
        }

        static int Partner(LineTest t, int id) { return t.Group(id).First(x => x != id); }

        /// <summary>Counts every bill left in <paramref name="id"/>'s tray and seals it.</summary>
        static void CountAndSeal(LineTest t, int id)
        {
            while (t.View(id).Task.Count.Tray > 0) t.Ok(id, LineVerb.Count, a: LineCount.Bill);
            t.Ok(id, LineVerb.Count, a: LineCount.Seal);
        }

        static uint request = 10000;
        /// <summary>A bot's action with a request id the harness never used.</summary>
        static LineAction Fresh(LineAction a) { return new LineAction(a.WeekId, ++request, a.Verb, a.Target, a.A, a.B, a.C, a.Text); }

        static void Pocket(LineTest t, int id, int n = 1) { for (int i = 0; i < n; i++) t.Ok(id, LineVerb.Count, a: LineCount.Pocket); }

        [Test]
        public void SightIsAConeOfThirtyFiveDegreesAndNineMetres()
        {
            var c = LineConfig.CreateDefault();
            // looking north (+z) from the origin at eye height, a torso 4 m ahead is seen; behind, beside or far away it is not
            System.Func<double, double, double, double, bool> sees = (yaw, pitch, tx, tz) =>
                LineRoomSight.InCone(0, 1.56, 0, yaw, pitch, tx, 1.05, tz, c.RoomSightHalfAngle, c.RoomSightRange);
            Assert.IsTrue(sees(0, 0, 0, 4));
            Assert.IsFalse(sees(180, 0, 0, 4), "back turned");
            Assert.IsTrue(sees(0, 0, 2.5, 4), "32 degrees off the axis");
            Assert.IsFalse(sees(0, 0, 3.2, 4), "39 degrees off the axis");
            Assert.IsFalse(sees(0, 0, 0, 9.5), "beyond 9 m");
            Assert.IsFalse(sees(0, 60, 0, 4), "looking down at the tray");
            Assert.IsTrue(sees(LineRoomSight.YawTo(0, 0, -3, -3), 0, -3, -3), "turned toward the target");
        }

        [Test]
        public void OffByDefaultAndTheOptionPutsKasaSayimiInSlotTwo()
        {
            var off = new LineTest();
            off.PlayTask(0, LineTest.Share);
            off.Until(LinePhase.TaskPlay);
            for (int i = 0; i < 20 && off.View().TaskNumber != 1; i++) off.Next();
            Assert.AreEqual(TaskKind.PettyCash, off.View().Task.Kind);
            Assert.IsNull(off.View().Task.Count);
            Assert.AreEqual(0, off.View().Stakes.CountBills);
            var on = Rooms();
            ToCount(on);
            var v = on.View(0);
            Assert.AreEqual(TaskFamily.Pair, v.Task.Family);
            Assert.AreEqual(8, v.Task.Count.RoomBills);
            Assert.AreEqual(4, v.Task.Count.StationBills);
            Assert.AreEqual(4, v.Task.Count.Tray);
            Assert.AreEqual(2, v.Task.Count.Stations.Count);
            // a roommate's station shows its tray, never what went into the envelope or a pocket
            var other = v.Task.Count.Stations.Single(s => s.Player != 0);
            Assert.AreEqual(-1, other.Counted);
            Assert.AreEqual(-1, other.Pocketed);
            // the old choice verb does not play it
            on.Fail(LineFailure.NotAvailable, 0, LineVerb.SubmitTask, a: 1);
        }

        [Test]
        public void TriosGetThreeStationsWithHalfARoomEach()
        {
            var t = Rooms(5);
            ToCount(t);
            var trio = t.Ids.First(id => t.Group(id).Count == 3);
            var cv = t.View(trio).Task.Count;
            Assert.AreEqual(3, cv.Stations.Count);
            Assert.IsTrue(cv.Stations.All(s => s.Tray == 4));
        }

        [Test]
        public void EveryEnvelopeSealedPaysTheBonusToTheRoom()
        {
            var t = Rooms();
            ToCount(t);
            int a = 0, b = Partner(t, 0);
            int prim = t.Prim(a);
            CountAndSeal(t, a);
            // sealing twice, counting after the seal: refused
            t.Fail(LineFailure.AlreadyUsed, a, LineVerb.Count, a: LineCount.Seal);
            t.Fail(LineFailure.AlreadyUsed, a, LineVerb.Count, a: LineCount.Bill);
            // the roommate cannot seal with bills in the tray
            t.Fail(LineFailure.NotEligible, b, LineVerb.Count, a: LineCount.Seal);
            CountAndSeal(t, b);
            Assert.IsTrue(t.View(a).Task.Count.Stations.All(s => s.Sealed));
            t.Until(LinePhase.TaskReveal);
            var cv = t.View(a).Task.Count;
            Assert.AreEqual(2, cv.RoomBonus);
            Assert.AreEqual(prim + 2, t.Prim(a));
            Assert.AreEqual(2, t.View(a).Task.MyPayout);
            // the other room sealed nothing: no bonus there
            int c = t.Ids.First(id => id != a && id != b);
            Assert.AreEqual(0, t.View(c).Task.Count.RoomBonus);
            Assert.AreEqual(0, t.View(c).Task.MyPayout);
        }

        [Test]
        public void AnUnsealedStationCostsTheWholeRoomItsBonus()
        {
            var t = Rooms();
            ToCount(t);
            int a = 0, b = Partner(t, 0);
            CountAndSeal(t, a);
            t.Ok(b, LineVerb.Count, a: LineCount.Bill);
            t.Until(LinePhase.TaskReveal);
            Assert.AreEqual(0, t.View(a).Task.Count.RoomBonus);
            Assert.AreEqual(0, t.View(b).Task.Count.RoomBonus);
        }

        [Test]
        public void EveryoneSealedEndsThePlayEarly()
        {
            var t = Rooms();
            ToCount(t);
            double end = t.Engine.PhaseEndTime;
            foreach (int id in t.Ids) CountAndSeal(t, id);
            Assert.Less(t.Engine.PhaseEndTime, end);
        }

        [Test]
        public void PocketingIsPrivateCappedAndPaidAtTheReveal()
        {
            var t = Rooms();
            ToCount(t);
            int a = 0, b = Partner(t, 0);
            int prim = t.Prim(a);
            Pocket(t, a, 3);
            Assert.AreEqual(1, t.View(a).Task.Count.Tray);
            Assert.AreEqual(3, t.View(a).Task.Count.Pocketed);
            // PocketMax 3
            t.Fail(LineFailure.LimitReached, a, LineVerb.Count, a: LineCount.Pocket);
            Assert.AreEqual(prim, t.Prim(a), "paid at the reveal");
            // the roommate sees a shorter tray, not the pocket
            var seenByB = t.View(b).Task.Count.Stations.Single(s => s.Player == a);
            Assert.AreEqual(1, seenByB.Tray);
            Assert.AreEqual(-1, seenByB.Pocketed);
            CountAndSeal(t, a);
            CountAndSeal(t, b);
            t.Until(LinePhase.TaskReveal);
            Assert.AreEqual(prim + 3 + 2, t.Prim(a));
            // the reveal: my own line only (bonus or not, my pocket), never the roommate's
            var task = t.View(b).Task;
            Assert.AreEqual(1, task.Choices.Count);
            Assert.AreEqual(b, task.Choices[0].Player);
            Assert.AreEqual(0, task.Count.Pocketed);
        }

        [Test]
        public void PocketMaxComesFromTheConfig()
        {
            var t = Rooms(configure: c => c.CountPocketMax = 1);
            ToCount(t);
            Pocket(t, 0);
            t.Fail(LineFailure.LimitReached, 0, LineVerb.Count, a: LineCount.Pocket);
        }

        [Test]
        public void ASeenPocketTellsTheWitnessAloneAndBecomesOneFile()
        {
            var t = Rooms();
            ToCount(t);
            int thief = 0, witness = Partner(t, 0), other = t.Ids.First(id => id != thief && id != witness);
            // nothing to see before a pocket; never across rooms; never oneself
            Assert.IsFalse(t.Engine.ReportSeen(witness, thief, t.Now));
            Pocket(t, thief);
            Assert.IsFalse(t.Engine.ReportSeen(other, thief, t.Now));
            Assert.IsFalse(t.Engine.ReportSeen(thief, thief, t.Now));
            Assert.IsTrue(t.Engine.ReportSeen(witness, thief, t.Now));
            // one pocket can be seen once
            Assert.IsFalse(t.Engine.ReportSeen(witness, thief, t.Now));
            t.Drain();
            var seen = t.Events.Where(e => e.Type == LineEventType.CountSeen).ToList();
            Assert.AreEqual(1, seen.Count);
            Assert.AreEqual(LineAudience.Player, seen[0].Audience);
            Assert.AreEqual(witness, seen[0].AudiencePlayer);
            Assert.AreEqual(thief, seen[0].Actor);
            Assert.AreEqual(1, t.View(witness).Task.Count.Seen.Single(s => s.Thief == thief).Times);
            Assert.AreEqual(0, t.View(thief).Task.Count.Seen.Count, "the thief is not told");
            Pocket(t, thief);
            Assert.IsTrue(t.Engine.ReportSeen(witness, thief, t.Now));
            Assert.AreEqual(2, t.View(witness).Task.Count.Seen.Single().Times);
            t.Until(LinePhase.TaskReveal);
            // several pockets by the same thief seen by the same witness = one file, a cash file
            var files = t.View(witness).Mine.Files;
            Assert.AreEqual(1, files.Count);
            Assert.AreEqual(TaskKind.CashCount, files[0].Task);
            Assert.AreEqual(thief, files[0].Target);
            Assert.AreEqual(3, files[0].Blame);
            Assert.AreEqual(0, t.View(other).Mine.Files.Count);
            // nothing is reported after the play
            Assert.IsFalse(t.Engine.ReportSeen(witness, thief, t.Now));
        }

        [Test]
        public void OpeningTheWitnessFileBlamesTheThiefAndSettlesTheVote()
        {
            var t = Rooms();
            ToCount(t);
            int thief = 0, witness = Partner(t, 0);
            Pocket(t, thief);
            Assert.IsTrue(t.Engine.ReportSeen(witness, thief, t.Now));
            t.Until(LinePhase.TaskReveal);
            t.OpenFile(witness, thief, TaskKind.CashCount);
            Assert.AreEqual(3, t.Blame(thief));
            // the meeting: the pooled total; the only thief is settled, so nothing is voted on
            t.Until(LinePhase.MeetingDossier, 0);
            var m = t.View(0).Meeting;
            Assert.IsTrue(m.FailedTasks.Contains(TaskKind.CashCount));
            Assert.AreEqual(1, m.Dossier.Single(d => d.Kind == DossierKind.CountMissing).N1);
            t.Until(LinePhase.MeetingDiscussion);
            t.Next();
            Assert.AreNotEqual(LinePhase.MeetingVote, t.Engine.Phase);
            Assert.AreEqual(3, t.Blame(thief), "no second suç at the meeting");
        }

        [Test]
        public void UnseenPocketsArePooledAndVotedOn()
        {
            var t = Rooms();
            ToCount(t);
            int a = 0, b = Partner(t, 0), c = t.Ids.First(id => id != a && id != b);
            Pocket(t, a, 2);
            Pocket(t, c);
            t.Until(LinePhase.MeetingDossier, 0);
            var m = t.View(b).Meeting;
            var line = m.Dossier.Single(d => d.Kind == DossierKind.CountMissing);
            Assert.AreEqual(3, line.N1, "the total of every room together");
            Assert.AreEqual(-1, line.Player);
            Assert.AreEqual(-1, line.N2, "no number of thieves, no names");
            t.Until(LinePhase.MeetingVote);
            Assert.AreEqual(1, t.View(0).Meeting.VoteableCount);
        }

        [Test]
        public void NothingMissingMeansNoFailureAndNoVote()
        {
            var t = Rooms();
            ToCount(t);
            t.Until(LinePhase.MeetingDossier, 0);
            var m = t.View(0).Meeting;
            Assert.IsFalse(m.FailedTasks.Contains(TaskKind.CashCount));
            Assert.IsFalse(m.Dossier.Any(d => d.Kind == DossierKind.CountMissing));
        }

        [Test]
        public void TheAgendaSetsTheBillsPerRoom()
        {
            foreach (int week in new[] { 0, 1, 2 })
            {
                int seed = LineTest.SeedFor(week);
                var t = new LineTest(4, seed, LineTest.Agenda, s => s.SharedRooms = true);
                var st = t.View().Stakes;
                int want = st.LevelCash == LineStakes.Small ? 6 : st.LevelCash == LineStakes.Big ? 10 : 8;
                Assert.AreEqual(want, st.CountBills);
                Assert.AreEqual(st.LevelCash, st.Level(TaskKind.CashCount));
                ToCount(t);
                Assert.AreEqual(want / 2, t.View().Task.Count.Tray);
            }
        }

        [Test]
        public void ResultsCarryEveryStationAndTheHashCoversThem()
        {
            var t = Rooms();
            ToCount(t);
            Pocket(t, 0);
            t.Finish();
            var r = t.Engine.Result;
            Assert.IsTrue(r.SharedRooms);
            Assert.AreEqual(4, r.Counts.Count);
            Assert.AreEqual(1, r.Counts.Single(s => s.Player == 0).Pocketed);
            Assert.IsTrue(r.Counts.All(s => s.Room >= 0));
            Assert.IsTrue(r.Choices.Any(ch => ch.Task == TaskKind.CashCount && ch.Player == 0 && ch.Choice == LineChoice.Take));
            var again = Rooms();
            ToCount(again);
            Pocket(again, 0);
            again.Finish();
            Assert.AreEqual(r.ResultHash, again.Engine.Result.ResultHash, "deterministic");
        }

        [Test]
        public void KasaFaresiGoesToAnUnexposedPocketer()
        {
            var t = Rooms();
            ToCount(t);
            Pocket(t, 0, 2);
            t.Finish();
            var story = LineStory.Build(t.Engine.Result, t.Engine.Config);
            var rat = story.Awards.SingleOrDefault(a => a.Kind == AwardKind.CashRat);
            if (rat != null) { Assert.AreEqual(0, rat.Player); Assert.AreEqual(2, rat.N1); }
        }

        [Test]
        public void TheCodecCarriesTheCountViewsAndTheOption()
        {
            var t = Rooms();
            ToCount(t);
            Pocket(t, 0);
            t.Engine.ReportSeen(Partner(t, 0), 0, t.Now);
            var v = t.View(Partner(t, 0));
            var back = LineCodec.DecodeView(LineCodec.EncodeView(v));
            Assert.AreEqual(v.Task.Count.Tray, back.Task.Count.Tray);
            Assert.AreEqual(v.Task.Count.Stations.Count, back.Task.Count.Stations.Count);
            Assert.AreEqual(0, back.Task.Count.Seen.Single().Thief);
            Assert.AreEqual(8, back.Stakes.CountBills);
            var lobby = LineCodec.DecodeLobby(LineCodec.EncodeLobby(new LineLobbyView { SharedRooms = true }));
            Assert.IsTrue(lobby.SharedRooms);
            var a = LineCodec.DecodeAction(LineCodec.EncodeAction(new LineAction(1, 2, LineVerb.Count, -1, LineCount.Seal)));
            Assert.AreEqual(LineVerb.Count, a.Verb);
            Assert.AreEqual(LineCount.Seal, a.A);
        }

        [Test]
        public void BotsCountPocketWhenUnwatchedAndSeal()
        {
            var t = Rooms();
            ToCount(t);
            var greedy = new LineBot(0, 11, LineBotPolicy.Greedy);
            var honest = new LineBot(Partner(t, 0), 12, LineBotPolicy.Honest);
            var bots = new[] { greedy, honest };
            for (int step = 0; step < 400 && t.Engine.Phase == LinePhase.TaskPlay; step++)
            {
                foreach (var bot in bots)
                {
                    int seat = bot == greedy ? 0 : Partner(t, 0);
                    bot.SetRoomSense(true, false);
                    var a = bot.Next(t.View(seat), t.Engine.Config, t.Now);
                    if (a != null) Assert.IsTrue(t.Engine.Apply(seat, Fresh(a), t.Now).Accepted, a.ToString());
                }
                t.Advance(0.25);
            }
            t.Until(LinePhase.TaskReveal);
            var r = t.View(0).Task.Count;
            Assert.AreEqual(3, r.Pocketed, "Greedy pockets PocketMax when nobody looks");
            Assert.IsTrue(r.Sealed);
            Assert.AreEqual(0, t.View(Partner(t, 0)).Task.Count.Pocketed, "Honest never pockets");
            Assert.AreEqual(2, r.RoomBonus);
        }

        [Test]
        public void ARefusedPocketDoesNotStallTheBot()
        {
            var t = Rooms();
            ToCount(t);
            var greedy = new LineBot(0, 11, LineBotPolicy.Greedy);
            bool refused = false;
            for (int step = 0; step < 400 && t.Engine.Phase == LinePhase.TaskPlay; step++)
            {
                greedy.SetRoomSense(true, false);
                var a = greedy.Next(t.View(0), t.Engine.Config, t.Now);
                // the host refuses the first pocket (its hold was not seen long enough)
                if (a != null && a.A == LineCount.Pocket && !refused) refused = true;
                else if (a != null) t.Engine.Apply(0, Fresh(a), t.Now);
                t.Advance(0.25);
            }
            Assert.IsTrue(refused);
            t.Until(LinePhase.TaskReveal);
            var cv = t.View(0).Task.Count;
            Assert.IsTrue(cv.Sealed, "the bot recounts from the tray and seals");
            Assert.AreEqual(4, cv.Counted + cv.Pocketed);
        }

        [Test]
        public void AWatchedBotKeepsItsHandsOnTheTray()
        {
            var t = Rooms();
            ToCount(t);
            var greedy = new LineBot(0, 11, LineBotPolicy.Greedy);
            int pocketed = 0;
            for (int step = 0; step < 400 && t.Engine.Phase == LinePhase.TaskPlay; step++)
            {
                greedy.SetRoomSense(true, true);
                pocketed = t.View(0).Task.Count.Pocketed;
                var a = greedy.Next(t.View(0), t.Engine.Config, t.Now);
                if (a != null) t.Engine.Apply(0, Fresh(a), t.Now);
                t.Advance(0.25);
            }
            Assert.AreEqual(0, pocketed);
            var v = t.View(1);
            Assert.AreEqual(0, new LineBot(1, 5, LineBotPolicy.Honest).CountPocketPlan(v, t.Engine.Config));
            Assert.AreEqual(3, new LineBot(1, 5, LineBotPolicy.Greedy).CountPocketPlan(v, t.Engine.Config));
            int mixed = new LineBot(1, 5, LineBotPolicy.Mixed).CountPocketPlan(v, t.Engine.Config);
            Assert.IsTrue(mixed == 1 || mixed == 2);
        }

        [Test]
        public void TheLedgerCountsTheRoomBonusAndThePocketsISaw()
        {
            var t = Rooms();
            ToCount(t);
            int thief = 0, witness = Partner(t, 0);
            Pocket(t, thief, 2);
            t.Engine.ReportSeen(witness, thief, t.Now);
            t.Engine.ReportSeen(witness, thief, t.Now);
            foreach (int id in t.Ids) CountAndSeal(t, id);
            t.Until(LinePhase.TaskReveal);
            var ledger = new LineBotLedger(witness);
            ledger.Ingest(t.View(witness));
            var est = ledger.Estimate(t.Engine.Config);
            int other = t.Ids.First(id => id != thief && id != witness);
            Assert.Greater(est[thief], est[other], "the witness knows the thief's pockets");
        }
    }
}
