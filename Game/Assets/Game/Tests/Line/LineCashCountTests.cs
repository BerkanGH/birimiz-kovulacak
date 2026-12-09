using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BirimizKovulacak.Core.Tests.Line
{
    /// <summary>Shared rooms: "Kasa Sayımı" v2 (docs/V6_SHARED_ROOMS.md) replaces Petty Cash in task slot 2: a pool of
    /// bundles per room, one counting machine, pockets slipped out of bundles before they go in.</summary>
    public class LineCashCountTests
    {
        internal static LineTest Rooms(int count = 4, int seed = 731, System.Action<LineConfig> configure = null)
        {
            return new LineTest(count, seed, configure, s => s.SharedRooms = true);
        }

        /// <summary>Plays task 1 (everyone shares) and stops at the start of Kasa Sayımı.</summary>
        internal static void ToCount(LineTest t)
        {
            t.PlayTask(0, LineTest.Share);
            for (int i = 0; i < 50 && !(t.Engine.Phase == LinePhase.TaskPlay && t.View().TaskNumber == 1); i++) t.Next();
            Assert.AreEqual(LinePhase.TaskPlay, t.Engine.Phase);
            Assert.AreEqual(TaskKind.CashCount, t.View().Task.Kind);
        }

        static int Partner(LineTest t, int id) { return t.Group(id).First(x => x != id); }

        static LineActionResult Count(LineTest t, int id, int verb, int bundle) { return t.DoFull(id, LineVerb.Count, -1, verb, bundle, -1); }

        static void Feed(LineTest t, int id, int bundle)
        {
            var r = Count(t, id, LineCount.Feed, bundle);
            Assert.IsTrue(r.Accepted, "feed " + bundle + " by " + id + ": " + r);
        }

        static void Pocket(LineTest t, int id, int bundle)
        {
            var r = Count(t, id, LineCount.Pocket, bundle);
            Assert.IsTrue(r.Accepted, "pocket " + bundle + " by " + id + ": " + r);
        }

        static void Refused(LineTest t, LineFailure expected, int id, int verb, int bundle)
        {
            var r = Count(t, id, verb, bundle);
            Assert.IsFalse(r.Accepted, verb + "/" + bundle + " by " + id + " should fail");
            Assert.AreEqual(expected, r.Failure, verb + "/" + bundle + " by " + id);
        }

        /// <summary>Feeds every bundle of <paramref name="id"/>'s room still in the pool (waiting for the machine when it is
        /// full) and waits until the room is sealed.</summary>
        static void CountRoom(LineTest t, int id, int leave = 0)
        {
            for (int guard = 0; guard < 400; guard++)
            {
                var cv = t.View(id).Task.Count;
                var pool = cv.Bundles.Where(b => b.State == LineBundle.Pool).ToList();
                if (pool.Count <= leave) break;
                var r = Count(t, id, LineCount.Feed, pool[0].Id);
                if (!r.Accepted)
                {
                    Assert.AreEqual(LineFailure.LimitReached, r.Failure);
                    t.Advance(0.5);
                }
            }
            for (int guard = 0; guard < 400 && t.Engine.Phase == LinePhase.TaskPlay; guard++)
            {
                var cv = t.View(id).Task.Count;
                if (cv.Bundles.All(b => b.State != LineBundle.Machine)) break;
                t.Advance(0.5);
            }
        }

        /// <summary>A bot's action with a request id the harness never used.</summary>
        static uint request = 10000;
        internal static LineAction Fresh(LineAction a) { return new LineAction(a.WeekId, ++request, a.Verb, a.Target, a.A, a.B, a.C, a.Text); }

        [Test]
        public void SightIsAConeOfThirtyFiveDegreesAndTwelveMetres()
        {
            var c = LineConfig.CreateDefault();
            // looking north (+z) from the origin at eye height, a torso 4 m ahead is seen; behind, beside or far away it is not
            System.Func<double, double, double, double, bool> sees = (yaw, pitch, tx, tz) =>
                LineRoomSight.InCone(0, 1.56, 0, yaw, pitch, tx, 1.05, tz, c.RoomSightHalfAngle, c.RoomSightRange);
            Assert.IsTrue(sees(0, 0, 0, 4));
            Assert.IsFalse(sees(180, 0, 0, 4), "back turned");
            Assert.IsTrue(sees(0, 0, 2.5, 4), "32 degrees off the axis");
            Assert.IsFalse(sees(0, 0, 3.2, 4), "39 degrees off the axis");
            Assert.IsTrue(sees(0, 0, 0, 11), "across the vault room");
            Assert.IsFalse(sees(0, 0, 0, 12.5), "beyond 12 m");
            Assert.IsFalse(sees(0, 60, 0, 4), "looking down at the table");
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
            Assert.AreEqual(LineFailure.NotAvailable, Count(off, 0, LineCount.Feed, 0).Failure);
            var on = Rooms();
            ToCount(on);
            var v = on.View(0);
            Assert.AreEqual(TaskFamily.Pair, v.Task.Family);
            // its own play length (people walk and carry)
            Assert.AreEqual(90.0, on.Engine.PhaseEndTime - v.PhaseStartTime, 1e-6);
            Assert.AreEqual(v.Task.PlayEndTime, on.Engine.PhaseEndTime, 1e-6);
            var cv = v.Task.Count;
            Assert.AreEqual(7, cv.RoomBundles);
            Assert.AreEqual(7, cv.Bundles.Count);
            Assert.IsTrue(cv.Bundles.Select((b, i) => b.Id == i && b.State == LineBundle.Pool && b.FedBy == -1).All(x => x));
            Assert.AreEqual(new[] { 0, 0, 0, 0 }, new[] { cv.Counted, cv.Fed, cv.MyFed, cv.Pocketed });
            Assert.IsFalse(cv.Sealed);
            Assert.AreEqual(-1, cv.SealedAt);
            Assert.AreEqual(new[] { 2, 1, 3, 1, 3 }, new[] { cv.Bonus, cv.PocketPay, cv.PocketMax, cv.PocketPerBundle, cv.MachineQueue });
            Assert.AreEqual(2f, cv.MachineSeconds);
            Assert.AreEqual(1.5f, cv.PocketHold);
            Assert.AreEqual(-1, cv.RoomBonus);
            Assert.IsNull(v.Task.Board);
            // the old choice verb does not play it, nor does the board
            on.Fail(LineFailure.NotAvailable, 0, LineVerb.SubmitTask, a: 1);
            Assert.AreEqual(LineFailure.NotAvailable, on.DoFull(0, LineVerb.Board, -1, LineBoard.Write, -1, -1).Failure);
        }

        [Test]
        public void ThePlayIsNeverShorterThanTheMinimum()
        {
            var t = Rooms(configure: c => c.Durations.Scale(0.1f));
            ToCount(t);
            Assert.AreEqual(60.0, t.Engine.PhaseEndTime - t.View().PhaseStartTime, 1e-6);
        }

        [Test]
        public void TriosGetARoomAndAHalf()
        {
            var t = Rooms(5);
            ToCount(t);
            var trio = t.Ids.First(id => t.Group(id).Count == 3);
            var pair = t.Ids.First(id => t.Group(id).Count == 2);
            Assert.AreEqual(10, t.View(trio).Task.Count.RoomBundles);
            Assert.AreEqual(7, t.View(pair).Task.Count.RoomBundles);
        }

        [Test]
        public void TheMachineCountsOneBundleAtATimeAndTakesAFewAtMost()
        {
            var t = Rooms();
            ToCount(t);
            int a = 0, b = Partner(t, 0);
            double t0 = t.Now;
            Feed(t, a, 0);
            Feed(t, b, 5);
            Feed(t, a, 1);
            // queue of 3: the fourth waits
            Refused(t, LineFailure.LimitReached, a, LineCount.Feed, 2);
            // fed already, out of range, an unknown verb
            Refused(t, LineFailure.AlreadyUsed, b, LineCount.Feed, 0);
            Refused(t, LineFailure.BadParam, a, LineCount.Feed, 7);
            Refused(t, LineFailure.BadParam, a, LineCount.Feed, -1);
            Refused(t, LineFailure.BadParam, a, 7, 2);
            var cv = t.View(b).Task.Count;
            Assert.AreEqual(3, cv.Fed);
            Assert.AreEqual(1, cv.MyFed);
            Assert.AreEqual(0, cv.Counted);
            // public in the room: who fed which bundle and when the machine is done with it
            var b0 = cv.Bundles[0];
            Assert.AreEqual(LineBundle.Machine, b0.State);
            Assert.AreEqual(a, b0.FedBy);
            Assert.AreEqual(t0, b0.FedAt, 1e-9);
            Assert.AreEqual(t0 + 2, b0.DoneAt, 1e-9);
            Assert.AreEqual(t0 + 4, cv.Bundles[5].DoneAt, 1e-9);
            Assert.AreEqual(t0 + 6, cv.Bundles[1].DoneAt, 1e-9);
            // the other room sees none of it
            int other = t.Ids.First(id => id != a && id != b);
            Assert.AreEqual(0, t.View(other).Task.Count.Fed);
            Assert.IsTrue(t.View(other).Task.Count.Bundles.All(x => x.State == LineBundle.Pool));
            // the machine works by itself
            t.Advance(2.0);
            cv = t.View(a).Task.Count;
            Assert.AreEqual(1, cv.Counted);
            Assert.AreEqual(LineBundle.Counted, cv.Bundles[0].State);
            Feed(t, a, 2);
            Assert.AreEqual(t0 + 8, t.View(a).Task.Count.Bundles[2].DoneAt, 1e-9, "after the queue");
            t.Advance(10.0);
            cv = t.View(a).Task.Count;
            Assert.AreEqual(4, cv.Counted);
            Assert.AreEqual(4, cv.Fed);
            // an idle machine starts at once
            double t1 = t.Now;
            Feed(t, b, 3);
            Assert.AreEqual(t1 + 2, t.View(a).Task.Count.Bundles[3].DoneAt, 1e-9);
        }

        [Test]
        public void EveryBundleCountedSealsTheRoomAndPaysTheBonus()
        {
            var t = Rooms();
            ToCount(t);
            int a = 0, b = Partner(t, 0);
            int prim = t.Prim(a);
            CountRoom(t, a);
            var cv = t.View(b).Task.Count;
            Assert.IsTrue(cv.Sealed);
            Assert.AreEqual(7, cv.Counted);
            Assert.Greater(cv.SealedAt, 0);
            Assert.AreEqual(cv.Bundles.Max(x => x.DoneAt), cv.SealedAt, 1e-9);
            // nothing more goes in or out of a sealed room
            Refused(t, LineFailure.AlreadyUsed, b, LineCount.Feed, 0);
            Refused(t, LineFailure.AlreadyUsed, b, LineCount.Pocket, 0);
            t.Until(LinePhase.TaskReveal);
            Assert.AreEqual(2, t.View(a).Task.Count.RoomBonus);
            Assert.AreEqual(2, t.View(b).Task.Count.RoomBonus);
            Assert.AreEqual(prim + 2, t.Prim(a));
            Assert.AreEqual(2, t.View(a).Task.MyPayout);
            // the other room counted nothing: no bonus there
            int c = t.Ids.First(id => id != a && id != b);
            Assert.AreEqual(0, t.View(c).Task.Count.RoomBonus);
            Assert.AreEqual(0, t.View(c).Task.MyPayout);
        }

        [Test]
        public void ABundleLeftOutCostsTheRoomItsBonus()
        {
            var t = Rooms();
            ToCount(t);
            int a = 0, b = Partner(t, 0);
            CountRoom(t, a, leave: 1);
            Assert.IsFalse(t.View(a).Task.Count.Sealed);
            t.Until(LinePhase.TaskReveal);
            Assert.AreEqual(0, t.View(a).Task.Count.RoomBonus);
            Assert.AreEqual(0, t.View(b).Task.Count.RoomBonus);
        }

        [Test]
        public void EveryRoomSealedEndsThePlayEarly()
        {
            var t = Rooms();
            ToCount(t);
            double end = t.Engine.PhaseEndTime;
            int a = 0, c = t.Ids.First(id => !t.Group(0).Contains(id));
            CountRoom(t, a);
            Assert.AreEqual(end, t.Engine.PhaseEndTime, 1e-9, "one room is not every room");
            Feed(t, c, 0);
            Feed(t, c, 1);
            Feed(t, c, 2);
            for (int i = 0; i < 200 && !t.View(c).Task.Count.Sealed; i++)
            {
                var pool = t.View(c).Task.Count.Bundles.Where(x => x.State == LineBundle.Pool).ToList();
                if (pool.Count > 0 && Count(t, c, LineCount.Feed, pool[0].Id).Accepted) continue;
                t.Advance(0.25);
            }
            var cv = t.View(c).Task.Count;
            Assert.IsTrue(cv.Sealed);
            Assert.AreEqual(cv.SealedAt + t.Engine.Config.EarlyFinishSeconds, t.Engine.PhaseEndTime, 1e-9);
            Assert.Less(t.Engine.PhaseEndTime, end);
            t.Next();
            Assert.AreEqual(LinePhase.TaskReveal, t.Engine.Phase);
            Assert.AreEqual(2, t.View(c).Task.Count.RoomBonus);
        }

        [Test]
        public void ABundleTheMachineFinishesAsTheTimerEndsStillCounts()
        {
            // a long machine: the last bundle is done exactly when the play ends
            var t = Rooms(configure: c => { c.CountMachineSeconds = 10f; c.CountMachineQueue = 10; });
            ToCount(t);
            double end = t.Engine.PhaseEndTime;
            int a = 0;
            t.Advance(end - t.Now - 70.0);
            for (int i = 0; i < 7; i++) Feed(t, a, i);
            Assert.AreEqual(end, t.View(a).Task.Count.Bundles[6].DoneAt, 1e-9);
            t.Until(LinePhase.TaskReveal);
            Assert.AreEqual(2, t.View(a).Task.Count.RoomBonus);
        }

        [Test]
        public void PocketingIsPrivateCappedPerPlayerAndPerBundle()
        {
            var t = Rooms();
            ToCount(t);
            int a = 0, b = Partner(t, 0);
            int prim = t.Prim(a);
            Pocket(t, a, 0);
            // one bill per bundle (whoever took it)
            Refused(t, LineFailure.NotEligible, a, LineCount.Pocket, 0);
            Refused(t, LineFailure.NotEligible, b, LineCount.Pocket, 0);
            Pocket(t, a, 1);
            Pocket(t, a, 2);
            // PocketMax 3
            Refused(t, LineFailure.LimitReached, a, LineCount.Pocket, 3);
            // a bundle in the machine is out of reach
            Feed(t, b, 4);
            Refused(t, LineFailure.AlreadyUsed, b, LineCount.Pocket, 4);
            var mine = t.View(a).Task.Count;
            Assert.AreEqual(3, mine.Pocketed);
            Assert.AreEqual(new[] { 0, 1, 2 }, mine.MyPockets.ToArray());
            Assert.AreEqual(LineChoice.Take, t.View(a).Task.MyChoice);
            Assert.AreEqual(prim, t.Prim(a), "paid at the reveal");
            // the roommate sees the same bundles and nothing of the pockets
            var theirs = t.View(b).Task.Count;
            Assert.AreEqual(0, theirs.Pocketed);
            Assert.AreEqual(0, theirs.MyPockets.Count);
            Assert.AreEqual(mine.Bundles.Select(x => new { x.Id, x.State, x.FedBy, x.FedAt, x.DoneAt }),
                theirs.Bundles.Select(x => new { x.Id, x.State, x.FedBy, x.FedAt, x.DoneAt }));
            // the pocketed bundles still go into the machine
            Feed(t, a, 0);
            CountRoom(t, b);
            t.Until(LinePhase.TaskReveal);
            Assert.AreEqual(prim + 3 + 2, t.Prim(a));
            // the reveal: my own line only (bonus or not, my pocket), never the roommate's
            var task = t.View(b).Task;
            Assert.AreEqual(1, task.Choices.Count);
            Assert.AreEqual(b, task.Choices[0].Player);
            Assert.AreEqual(0, task.Count.Pocketed);
        }

        [Test]
        public void PocketLimitsComeFromTheConfig()
        {
            var t = Rooms(configure: c => { c.CountPocketMax = 1; c.CountPocketPerBundle = 2; });
            ToCount(t);
            int b = Partner(t, 0);
            Pocket(t, 0, 0);
            Refused(t, LineFailure.LimitReached, 0, LineCount.Pocket, 1);
            Pocket(t, b, 0);
            Assert.AreEqual(1, t.View(b).Task.Count.Pocketed);
        }

        [Test]
        public void ASeenPocketTellsTheWitnessAloneAndBecomesOneFile()
        {
            var t = Rooms();
            ToCount(t);
            int thief = 0, witness = Partner(t, 0), other = t.Ids.First(id => id != thief && id != witness);
            // nothing to see before a pocket; never across rooms; never oneself; an unknown source
            Assert.IsFalse(t.Engine.ReportSeen(witness, thief, t.Now));
            Pocket(t, thief, 0);
            Assert.IsFalse(t.Engine.ReportSeen(other, thief, t.Now));
            Assert.IsFalse(t.Engine.ReportSeen(thief, thief, t.Now));
            Assert.IsFalse(t.Engine.ReportSeen(witness, thief, 2, t.Now));
            Assert.IsTrue(t.Engine.ReportSeen(witness, thief, t.Now));
            // one pocket can be seen once
            Assert.IsFalse(t.Engine.ReportSeen(witness, thief, LineWitness.Monitor, t.Now));
            t.Drain();
            var seen = t.Events.Where(e => e.Type == LineEventType.CountSeen).ToList();
            Assert.AreEqual(1, seen.Count);
            Assert.AreEqual(LineAudience.Player, seen[0].Audience);
            Assert.AreEqual(witness, seen[0].AudiencePlayer);
            Assert.AreEqual(thief, seen[0].Actor);
            Assert.AreEqual(1, seen[0].A);
            Assert.AreEqual(LineWitness.Direct, seen[0].B);
            var sv = t.View(witness).Task.Count.Seen.Single(s => s.Thief == thief);
            Assert.AreEqual(new[] { 1, 0 }, new[] { sv.Times, sv.Monitor });
            Assert.AreEqual(0, t.View(thief).Task.Count.Seen.Count, "the thief is not told");
            Assert.AreEqual(0, t.View(other).Task.Count.Seen.Count);
            // the second pocket, on the safe camera's monitor
            Pocket(t, thief, 1);
            Assert.IsTrue(t.Engine.ReportSeen(witness, thief, LineWitness.Monitor, t.Now));
            t.Drain();
            Assert.AreEqual(LineWitness.Monitor, t.Events.Last(e => e.Type == LineEventType.CountSeen).B);
            sv = t.View(witness).Task.Count.Seen.Single();
            Assert.AreEqual(new[] { 2, 1 }, new[] { sv.Times, sv.Monitor });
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
            Pocket(t, thief, 3);
            Assert.IsTrue(t.Engine.ReportSeen(witness, thief, LineWitness.Monitor, t.Now));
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
            Pocket(t, a, 0);
            Pocket(t, a, 1);
            Pocket(t, c, 0);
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
        public void TheAgendaSetsTheBundlesPerRoom()
        {
            foreach (int week in new[] { 0, 1, 2 })
            {
                int seed = LineTest.SeedFor(week);
                var t = new LineTest(4, seed, LineTest.Agenda, s => s.SharedRooms = true);
                var st = t.View().Stakes;
                int want = st.LevelCash == LineStakes.Small ? 5 : st.LevelCash == LineStakes.Big ? 9 : 7;
                Assert.AreEqual(want, st.CountBills);
                Assert.AreEqual(st.LevelCash, st.Level(TaskKind.CashCount));
                ToCount(t);
                Assert.AreEqual(want, t.View().Task.Count.RoomBundles);
            }
        }

        [Test]
        public void ResultsCarryEveryPlayerAndTheHashCoversThem()
        {
            System.Func<LineTest> play = () =>
            {
                var x = Rooms();
                ToCount(x);
                Pocket(x, 0, 2);
                CountRoom(x, 0);
                x.Finish();
                return x;
            };
            var t = play();
            var r = t.Engine.Result;
            Assert.IsTrue(r.SharedRooms);
            Assert.AreEqual(4, r.Counts.Count);
            var me = r.Counts.Single(s => s.Player == 0);
            Assert.AreEqual(new[] { 7, 7, 1 }, new[] { me.Tray, me.Counted, me.Pocketed });
            Assert.IsTrue(me.Sealed);
            var mate = r.Counts.Single(s => s.Player != 0 && s.Room == me.Room);
            Assert.AreEqual(new[] { 7, 0, 0 }, new[] { mate.Tray, mate.Counted, mate.Pocketed });
            Assert.IsTrue(mate.Sealed);
            Assert.IsTrue(r.Counts.Where(s => s.Room != me.Room).All(s => !s.Sealed && s.Counted == 0));
            Assert.IsTrue(r.Choices.Any(ch => ch.Task == TaskKind.CashCount && ch.Player == 0 && ch.Choice == LineChoice.Take));
            Assert.AreEqual(0, r.Erases.Count, "no board without its erases");
            Assert.AreEqual(r.ResultHash, play().Engine.Result.ResultHash, "deterministic");
        }

        [Test]
        public void KasaFaresiGoesToAnUnexposedPocketer()
        {
            var t = Rooms();
            ToCount(t);
            Pocket(t, 0, 0);
            Pocket(t, 0, 1);
            t.Finish();
            var story = LineStory.Build(t.Engine.Result, t.Engine.Config);
            var rat = story.Awards.SingleOrDefault(a => a.Kind == AwardKind.CashRat);
            if (rat != null) { Assert.AreEqual(0, rat.Player); Assert.AreEqual(2, rat.N1); }
        }

        [Test]
        public void TheCodecCarriesTheCountViewsTheConfigAndTheOption()
        {
            var t = Rooms(configure: c =>
            {
                c.CountPocketPerBundle = 2; c.CountMachineSeconds = 1.25f; c.CountMachineQueue = 4; c.RoomMonitorRange = 3.5f;
                c.RoomCountMinPlay = 61f; c.RoomBoardMinPlay = 51f; c.ShiftEraseMax = 2; c.ShiftEraseBlame = 4; c.BoardLockSeconds = 6f;
                c.BoardWriteHold = 1.1f; c.BoardEraseHold = 2.2f; c.Durations.RoomCount = 91f; c.Durations.RoomBoard = 76f;
            });
            var cfg = t.Engine.Config;
            Assert.AreEqual(new[] { 2, 4, 2, 4 }, new[] { cfg.CountPocketPerBundle, cfg.CountMachineQueue, cfg.ShiftEraseMax, cfg.ShiftEraseBlame });
            Assert.AreEqual(new[] { 1.25f, 3.5f, 61f, 51f, 6f, 1.1f, 2.2f, 91f, 76f }, new[] { cfg.CountMachineSeconds, cfg.RoomMonitorRange,
                cfg.RoomCountMinPlay, cfg.RoomBoardMinPlay, cfg.BoardLockSeconds, cfg.BoardWriteHold, cfg.BoardEraseHold, cfg.Durations.RoomCount, cfg.Durations.RoomBoard });
            ToCount(t);
            int w = Partner(t, 0);
            Pocket(t, 0, 2);
            Feed(t, w, 5);
            t.Engine.ReportSeen(w, 0, LineWitness.Monitor, t.Now);
            foreach (int id in new[] { 0, w })
            {
                var v = t.View(id);
                var back = LineCodec.DecodeView(LineCodec.EncodeView(v)).Task.Count;
                var cv = v.Task.Count;
                Assert.AreEqual(new[] { cv.RoomBundles, cv.Counted, cv.Fed, cv.MyFed, cv.Pocketed, cv.Bonus, cv.PocketPay, cv.PocketMax, cv.PocketPerBundle, cv.MachineQueue, cv.RoomBonus },
                    new[] { back.RoomBundles, back.Counted, back.Fed, back.MyFed, back.Pocketed, back.Bonus, back.PocketPay, back.PocketMax, back.PocketPerBundle, back.MachineQueue, back.RoomBonus });
                Assert.AreEqual(cv.Sealed, back.Sealed);
                Assert.AreEqual(cv.SealedAt, back.SealedAt);
                Assert.AreEqual(cv.MachineSeconds, back.MachineSeconds);
                Assert.AreEqual(cv.PocketHold, back.PocketHold);
                Assert.AreEqual(cv.MyPockets, back.MyPockets);
                Assert.AreEqual(cv.Bundles.Select(x => new { x.Id, x.State, x.FedBy, x.FedAt, x.DoneAt }), back.Bundles.Select(x => new { x.Id, x.State, x.FedBy, x.FedAt, x.DoneAt }));
                Assert.AreEqual(cv.Seen.Select(x => new { x.Thief, x.Times, x.Monitor }), back.Seen.Select(x => new { x.Thief, x.Times, x.Monitor }));
            }
            var seen = LineCodec.DecodeView(LineCodec.EncodeView(t.View(w))).Task.Count.Seen.Single();
            Assert.AreEqual(new[] { 0, 1, 1 }, new[] { seen.Thief, seen.Times, seen.Monitor });
            Assert.AreEqual(7, LineCodec.DecodeView(LineCodec.EncodeView(t.View(0))).Stakes.CountBills);
            var lobby = LineCodec.DecodeLobby(LineCodec.EncodeLobby(new LineLobbyView { SharedRooms = true }));
            Assert.IsTrue(lobby.SharedRooms);
            var a = LineCodec.DecodeAction(LineCodec.EncodeAction(new LineAction(1, 2, LineVerb.Count, -1, LineCount.Pocket, 7)));
            Assert.AreEqual(LineVerb.Count, a.Verb);
            Assert.AreEqual(new[] { LineCount.Pocket, 7 }, new[] { a.A, a.B });
            var events = LineCodec.DecodeEvents(LineCodec.EncodeEvents(new List<LineEvent> { new LineEvent { Type = LineEventType.EraseSeen, B = 1 } }));
            Assert.AreEqual(LineEventType.EraseSeen, events[0].Type);
        }

        // ---- bots

        /// <summary>A body for each bot: it carries the lowest (first bot) or highest (second) bundle still in the pool and
        /// stands at the machine; <paramref name="watched"/> / <paramref name="camera"/> say who can see it.</summary>
        static void RunBots(LineTest t, LineBot[] bots, int[] seats, System.Func<int, bool> watched = null, System.Func<int, bool> camera = null,
            System.Func<LineAction, bool> host = null, double seconds = 200)
        {
            var carry = new int[bots.Length];
            for (int i = 0; i < carry.Length; i++) carry[i] = -1;
            for (int step = 0; step < seconds * 4 && t.Engine.Phase == LinePhase.TaskPlay; step++)
            {
                for (int i = 0; i < bots.Length; i++)
                {
                    var v = t.View(seats[i]);
                    var pool = v.Task.Count.Bundles.Where(b => b.State == LineBundle.Pool).Select(b => b.Id).ToList();
                    if (carry[i] >= 0 && !pool.Contains(carry[i])) carry[i] = -1;
                    if (carry[i] < 0)
                    {
                        var free = pool.Where(id => !carry.Contains(id)).ToList();
                        if (free.Count > 0) carry[i] = i == 0 ? free.First() : free.Last();
                    }
                    bots[i].SetRoomSense(new LineRoomSense
                    {
                        InRoom = true, Carrying = carry[i], AtMachine = true, Watched = watched != null && watched(i), OnCamera = camera != null && camera(i),
                    });
                    var a = bots[i].Next(v, t.Engine.Config, t.Now);
                    if (a == null) continue;
                    if (host != null && !host(a)) continue;
                    var r = t.Engine.Apply(seats[i], Fresh(a), t.Now);
                    if (a.A == LineCount.Pocket) Assert.IsTrue(r.Accepted, a + ": " + r);
                }
                t.Advance(0.25);
            }
        }

        [Test]
        public void BotsFeedTheMachinePocketWhenUnwatchedAndSealTheRoom()
        {
            var t = Rooms();
            ToCount(t);
            int mate = Partner(t, 0);
            var greedy = new LineBot(0, 11, LineBotPolicy.Greedy);
            var honest = new LineBot(mate, 12, LineBotPolicy.Honest);
            RunBots(t, new[] { greedy, honest }, new[] { 0, mate });
            t.Until(LinePhase.TaskReveal);
            var r = t.View(0).Task.Count;
            Assert.AreEqual(3, r.Pocketed, "Greedy pockets PocketMax when nobody looks");
            Assert.AreEqual(3, r.MyPockets.Distinct().Count(), "one bill per bundle");
            Assert.IsTrue(r.Sealed);
            Assert.AreEqual(0, t.View(mate).Task.Count.Pocketed, "Honest never pockets");
            Assert.AreEqual(7, r.MyFed + t.View(mate).Task.Count.MyFed);
            Assert.AreEqual(2, r.RoomBonus);
        }

        [Test]
        public void ABotShowsItsPocketHoldAndDropsItWithTheBundle()
        {
            var t = Rooms();
            ToCount(t);
            var greedy = new LineBot(0, 11, LineBotPolicy.Greedy);
            var v = t.View(0);
            Assert.AreEqual(3, greedy.CountPocketPlan(v, t.Engine.Config));
            greedy.SetRoomSense(new LineRoomSense { InRoom = true, Carrying = 4 });
            Assert.IsNull(greedy.Next(v, t.Engine.Config, t.Now));
            Assert.IsTrue(greedy.CountWantsPocket);
            Assert.AreEqual(LineBot.ActPocket, greedy.RoomAct);
            Assert.AreEqual(4, greedy.RoomActTarget);
            Assert.AreEqual(t.Now, greedy.RoomActStart, 1e-9);
            Assert.AreEqual(t.Now + 1.5, greedy.WakeAt, 1e-6);
            // the bundle left its hands: no hold
            t.Advance(0.5);
            greedy.SetRoomSense(new LineRoomSense { InRoom = true, Carrying = -1 });
            Assert.IsNull(greedy.Next(t.View(0), t.Engine.Config, t.Now));
            Assert.AreEqual(LineBot.ActNone, greedy.RoomAct);
            Assert.AreEqual(-1, greedy.RoomActTarget);
            // a hold begun unseen is finished even if somebody turns round
            greedy.SetRoomSense(new LineRoomSense { InRoom = true, Carrying = 4 });
            Assert.IsNull(greedy.Next(t.View(0), t.Engine.Config, t.Now));
            t.Advance(1.5);
            greedy.SetRoomSense(new LineRoomSense { InRoom = true, Carrying = 4, Watched = true });
            var a = greedy.Next(t.View(0), t.Engine.Config, t.Now);
            Assert.IsNotNull(a);
            Assert.AreEqual(LineVerb.Count, a.Verb);
            Assert.AreEqual(new[] { LineCount.Pocket, 4 }, new[] { a.A, a.B });
            Assert.IsTrue(t.Engine.Apply(0, Fresh(a), t.Now).Accepted);
        }

        [Test]
        public void ARefusedPocketDoesNotStallTheBot()
        {
            var t = Rooms();
            ToCount(t);
            var greedy = new LineBot(0, 11, LineBotPolicy.Greedy);
            int refusedBundle = -1;
            RunBots(t, new[] { greedy }, new[] { 0 }, host: a =>
            {
                // the host refuses the first pocket (its hold was not seen long enough)
                if (a.A != LineCount.Pocket || refusedBundle >= 0) return true;
                refusedBundle = a.B;
                return false;
            });
            Assert.GreaterOrEqual(refusedBundle, 0);
            t.Until(LinePhase.TaskReveal);
            var cv = t.View(0).Task.Count;
            Assert.IsTrue(cv.Sealed, "the bot goes on feeding and the room is sealed");
            Assert.AreEqual(3, cv.Pocketed);
            Assert.IsFalse(cv.MyPockets.Contains(refusedBundle), "not tried again on the refused bundle");
        }

        [Test]
        public void AWatchedOrFilmedBotKeepsItsHandsOff()
        {
            foreach (bool film in new[] { false, true })
            {
                var t = Rooms();
                ToCount(t);
                var greedy = new LineBot(0, 11, LineBotPolicy.Greedy);
                RunBots(t, new[] { greedy }, new[] { 0 }, watched: i => !film, camera: i => film);
                Assert.AreEqual(0, t.View(0).Task.Count.Pocketed);
                Assert.AreEqual(LineBot.ActNone, greedy.RoomAct);
            }
            var v = new LineTest().View(1);
            var c = LineConfig.CreateDefault();
            Assert.AreEqual(0, new LineBot(1, 5, LineBotPolicy.Honest).CountPocketPlan(v, c));
            Assert.AreEqual(3, new LineBot(1, 5, LineBotPolicy.Greedy).CountPocketPlan(v, c));
            int mixed = new LineBot(1, 5, LineBotPolicy.Mixed).CountPocketPlan(v, c);
            Assert.IsTrue(mixed == 1 || mixed == 2);
        }

        [Test]
        public void ACarelessMixedThiefPocketsInTheCamerasFrame()
        {
            var t = Rooms();
            ToCount(t);
            var v = t.View(0);
            LineBot careless = null, wary = null;
            for (int seed = 1; seed < 200 && (careless == null || wary == null); seed++)
            {
                var b = new LineBot(0, seed, LineBotPolicy.Mixed);
                if (b.CountCameraWary(v)) wary = wary ?? b; else careless = careless ?? b;
            }
            Assert.IsNotNull(careless);
            Assert.IsNotNull(wary);
            Assert.IsTrue(new LineBot(0, 1, LineBotPolicy.Greedy).CountCameraWary(v));
            var filmed = new LineRoomSense { InRoom = true, Carrying = 4, OnCamera = true };
            careless.SetRoomSense(filmed);
            Assert.IsNull(careless.Next(v, t.Engine.Config, t.Now));
            Assert.AreEqual(LineBot.ActPocket, careless.RoomAct, "it minds the eyes in the room, not the camera");
            wary.SetRoomSense(filmed);
            Assert.IsNull(wary.Next(v, t.Engine.Config, t.Now));
            Assert.AreEqual(LineBot.ActNone, wary.RoomAct);
        }

        [Test]
        public void AnHonestBotLooksRoundAndChecksTheMonitor()
        {
            var t = Rooms();
            ToCount(t);
            var honest = new LineBot(0, 12, LineBotPolicy.Honest);
            bool watched = false, monitor = false;
            var said = new HashSet<int>();
            bool idle = false;
            for (int step = 0; step < 240 && t.Engine.Phase == LinePhase.TaskPlay; step++)
            {
                // nobody near a pocket (the first seconds): nothing to look at; then a roommate carrying, then one at the vault
                bool carrying = step >= 20 && step % 40 < 20, atVault = step >= 20 && step % 40 >= 20;
                honest.SetRoomSense(new LineRoomSense { InRoom = true, RoommateCarrying = carrying, RoommateAtVault = atVault });
                if (step < 20) idle |= honest.CountWatching(t.Now) || honest.CountMonitorCheck(t.Now);
                Assert.IsNull(honest.Next(t.View(0), t.Engine.Config, t.Now));
                watched |= honest.CountWatching(t.Now);
                monitor |= honest.CountMonitorCheck(t.Now);
                int line = honest.RoomSay(t.Now);
                if (line >= 0) said.Add(line);
                Assert.IsFalse(honest.CountWantsPocket);
                t.Advance(0.25);
            }
            Assert.IsFalse(idle, "no look round and no monitor while nobody could pocket");
            Assert.IsTrue(watched);
            Assert.IsTrue(monitor);
            Assert.IsTrue(said.All(x => x >= 0 && x < LineBot.SayLines));
            Assert.IsTrue(said.Contains(LineBot.SayMonitor));
        }

        [Test]
        public void TheLedgerCountsTheRoomBonusAndThePocketsISaw()
        {
            var t = Rooms();
            ToCount(t);
            int thief = 0, witness = Partner(t, 0);
            Pocket(t, thief, 0);
            Pocket(t, thief, 1);
            t.Engine.ReportSeen(witness, thief, t.Now);
            t.Engine.ReportSeen(witness, thief, t.Now);
            foreach (int id in t.Ids) CountRoom(t, id);
            t.Until(LinePhase.TaskReveal);
            var ledger = new LineBotLedger(witness);
            ledger.Ingest(t.View(witness));
            var est = ledger.Estimate(t.Engine.Config);
            int other = t.Ids.First(id => id != thief && id != witness);
            Assert.Greater(est[thief], est[other], "the witness knows the thief's pockets");
        }
    }
}
