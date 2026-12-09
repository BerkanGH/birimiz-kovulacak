using System;
using System.Collections.Generic;
using NUnit.Framework;
using BirimizKovulacak.Core.Tests.Line;

namespace BirimizKovulacak.Core.Tests
{
    [TestFixture]
    public sealed class LineValidationTests
    {
        [Test]
        public void VersionsAndDefaultsMatchTheSpec()
        {
            Assert.AreEqual("v5.3-kayit", LineProtocol.RulesetVersion);
            Assert.AreEqual(13, LineProtocol.Version);
            Assert.AreEqual(new[] { 3, 6, 4 }, new[] { LineProtocol.MinPlayers, LineProtocol.MaxPlayers, LineProtocol.LobbyMinPlayers });
            var c = LineConfig.CreateDefault();
            Assert.AreEqual(13, c.ConfigVersion);
            // shared rooms (docs/V6_SHARED_ROOMS.md): Kasa Sayımı numbers, off unless the lobby asks for it
            Assert.IsFalse(new LineSetup().SharedRooms);
            Assert.AreEqual(new[] { 5, 7, 9, 2, 1, 3 }, new[] { c.CountBillsSmall, c.CountBillsNormal, c.CountBillsBig, c.CountBonus, c.CountPocketPay, c.CountPocketMax });
            Assert.AreEqual(new[] { 1.5f, 2f, 35f, 12f, 4f }, new[] { c.CountPocketHold, c.CountMachineSeconds, c.RoomSightHalfAngle, c.RoomSightRange, c.RoomMonitorRange });
            Assert.AreEqual(3, c.FileBlame(TaskKind.CashCount));
            // shared rooms v2 (protocol 11): the bundle pool and the machine, the board of the hall
            Assert.AreEqual(new[] { 1, 3, 1, 3 }, new[] { c.CountPocketPerBundle, c.CountMachineQueue, c.ShiftEraseMax, c.ShiftEraseBlame });
            Assert.AreEqual(new[] { 90f, 75f, 60f, 50f, 5f, 1f, 2f }, new[] { c.Durations.RoomCount, c.Durations.RoomBoard, c.RoomCountMinPlay, c.RoomBoardMinPlay, c.BoardLockSeconds, c.BoardWriteHold, c.BoardEraseHold });
            Assert.AreEqual(3, c.AnyFileBlame(TaskKind.WeekendShift));
            Assert.AreEqual(3, c.AnyFileBlame(TaskKind.CashCount));
            // shared rooms v3 (protocol 12): Müşteri Teklifi replaces the Client Bonus
            Assert.AreEqual(new[] { 2, 4, 2, 5, 3, 6 }, new[] { c.OfferBudgetSmallMin, c.OfferBudgetSmallMax, c.OfferBudgetNormalMin, c.OfferBudgetNormalMax, c.OfferBudgetBigMin, c.OfferBudgetBigMax });
            Assert.AreEqual(new[] { 2, 4, 4, 1, 9 }, new[] { c.OfferGap, c.OfferCommission, c.OfferFileBlame, c.OfferCoffee, c.OfferPriceMax });
            Assert.AreEqual(new[] { 6f, 5f, 2f, 1.5f, 3f, 4f, 90f, 60f }, new[] { c.OfferPatienceSeconds, c.OfferPatienceGrace, c.OfferLoginHold, c.OfferAcceptHold, c.OfferNearRange, c.OfferScreenRange, c.Durations.RoomOffer, c.RoomOfferMinPlay });
            Assert.AreEqual(c.OfferFileBlame, c.AnyFileBlame(TaskKind.ClientOffer));
            // "Elektrik Kesildi" (protocol 13): the hall's blackout during Nöbet Panosu, the makas and its snips
            Assert.AreEqual(new[] { 1f, 20f, 8f, 0.3f, 0.6f, 10f }, new[] { c.BlackoutChance, c.BlackoutSeconds, c.BlackoutMinSeconds, c.BlackoutStartMin, c.BlackoutStartMax, c.BlackoutLockMargin });
            Assert.AreEqual(new[] { 2, 2 }, new[] { c.SnipAmount, c.SnipMax });
            Assert.AreEqual(new[] { 0.8f, 1.5f, 2.5f }, new[] { c.SnipHold, c.SnipRange, c.BlackoutSightRange });
            // v5.3: files instead of the one-shot rules, the week's agenda
            Assert.IsNull(c.Legacy);
            Assert.IsTrue(c.FilesOn());
            Assert.IsTrue(c.FilePublicCount);
            Assert.IsFalse(c.FileHeldBlocksVote);
            Assert.AreEqual(new[] { 4, 3, 0 }, new[] { c.FileBlame(TaskKind.ClientBonus), c.FileBlame(TaskKind.PettyCash), c.FileBlame(TaskKind.WeekendShift) });
            Assert.AreEqual(LineStakes.Permutation, c.StakesScheme);
            Assert.AreEqual(new[] { 4, 6, 8, 1 }, new[] { c.StakeBonusSmall, c.StakeBonusNormal, c.StakeBonusBig, c.StakeTakerCut });
            Assert.AreEqual(new[] { 2, 3, 5 }, new[] { c.StakeCashSmall, c.StakeCashNormal, c.StakeCashBig });
            Assert.AreEqual(new[] { 1, 2, 3 }, new[] { c.StakeSkipSmall, c.StakeSkipNormal, c.StakeSkipBig });
            // the config's own task amounts are the normal level
            Assert.AreEqual(new[] { c.StakeBonusNormal / 2, c.StakeBonusNormal - c.StakeTakerCut, c.StakeCashNormal, c.StakeSkipNormal },
                new[] { c.BonusPairShare, c.BonusPairTaker, c.CashTake, c.ShiftSkipPay });
            var old = new LineLegacyRules();
            Assert.AreEqual(new[] { 0, 0, 3, 0 }, new[] { old.InvestigationCost, old.InvestigationRefund, old.InvestigationFalseBlame, old.CashWhistleReward });
            Assert.IsTrue(old.InvestigationSharerOnly && old.CashWhistledKeeps && !old.ShiftFailVote);
            // v5.2: no meeting 2, prim declarations, the talk-time factors
            Assert.IsFalse(c.ShiftMeeting);
            Assert.IsTrue(c.DeclarationsEnabled);
            Assert.AreEqual(12f, c.DeclareSeconds);
            Assert.AreEqual(99, c.DeclareMax);
            Assert.AreEqual(new[] { 0.7f, 1f, 1.5f }, new[] { c.TalkFactor(LineTalkTime.Short), c.TalkFactor(LineTalkTime.Normal), c.TalkFactor(LineTalkTime.Long) });
            Assert.AreEqual(6, c.StartPrim);
            Assert.AreEqual(new[] { 3, 5, 0, 1 }, new[] { c.BonusPairShare, c.BonusPairTaker, c.BonusPairSharer, c.BonusPairBothTake });
            Assert.AreEqual(new[] { 3, 5, 0, 1 }, new[] { c.BonusTrioNone, c.BonusTrioTaker, c.BonusTrioOthers, c.BonusTrioMany });
            Assert.AreEqual(new[] { 3, 2, 3 }, new[] { c.CashTake, c.CashCaughtBlame, c.CashWhistleBlame });
            Assert.AreEqual(new[] { 2, 0, 2, 1 }, new[] { c.ShiftSkipPay, c.ShiftFailSkipPay, c.ShiftFailSkipBlame, c.ShiftVolunteerClean });
            Assert.AreEqual(4, c.InvestigationGuiltyBlame);
            Assert.AreEqual(1, c.CandidateMinBlame);
            Assert.AreEqual(new[] { 1, 4, 10, 1 }, new[] { c.BlamePerVote, c.CrisisBlame, c.TransferMax, c.RecorderUses });
            Assert.AreEqual(new[] { 2, 2, 3, 3 }, new[] { c.CandidatesFor(3), c.CandidatesFor(4), c.CandidatesFor(5), c.CandidatesFor(6) });
            Assert.AreEqual(new[] { 1, 1, 2, 2 }, new[] { c.FiringsFor(3), c.FiringsFor(4), c.FiringsFor(5), c.FiringsFor(6) });
            Assert.AreEqual(new[] { 2, 2, 3, 3 }, new[] { LineConfig.ShiftNeeded(3), LineConfig.ShiftNeeded(4), LineConfig.ShiftNeeded(5), LineConfig.ShiftNeeded(6) });
            var d = c.Durations;
            Assert.AreEqual(new[] { 20f, 60f, 8f, 30f, 15f, 50f, 20f, 6f, 75f, 20f, 8f, 40f, 15f, 25f, 15f, 10f, 45f, 12f },
                new[] { d.Intro, d.TaskPlay, d.TaskReveal, d.Break, d.MeetingDossier, d.MeetingDiscussion, d.MeetingVote, d.MeetingVerdict, d.CrisisCalls,
                        d.CrisisVote, d.CrisisVerdict, d.FinalDiscussion, d.FinalDefense, d.FinalVote, d.FinalRevote, d.FinalVerdict, d.Results, d.Ring });
            Assert.AreEqual(3f, c.EarlyFinishSeconds);
            Assert.AreEqual(1f, c.TransferMinInterval);
        }

        [Test]
        public void InvalidSetupsAreRejected()
        {
            Assert.Throws<ArgumentException>(() => LineEngineFactory.Create(null));
            Assert.Throws<ArgumentException>(() => LineEngineFactory.Create(LineTest.MakeSetup(2)));
            Assert.Throws<ArgumentException>(() => LineEngineFactory.Create(LineTest.MakeSetup(7)));
            var dup = LineTest.MakeSetup();
            dup.Players[1].Id = 0;
            Assert.Throws<ArgumentException>(() => LineEngineFactory.Create(dup));
            var seat = LineTest.MakeSetup();
            seat.Players[0].Id = 6;
            Assert.Throws<ArgumentException>(() => LineEngineFactory.Create(seat));
            var time = LineTest.MakeSetup();
            time.StartTime = double.NaN;
            Assert.Throws<ArgumentException>(() => LineEngineFactory.Create(time));
            var history = LineTest.MakeSetup();
            history.History = new LineSessionHistory { Wins = null };
            Assert.Throws<ArgumentException>(() => LineEngineFactory.Create(history));
            var tooMany = LineTest.MakeSetup();
            tooMany.ForceTasks = new List<TaskKind> { TaskKind.ClientBonus, TaskKind.PettyCash, TaskKind.WeekendShift, TaskKind.ClientBonus };
            Assert.Throws<ArgumentException>(() => LineEngineFactory.Create(tooMany));
        }

        [Test]
        public void GapsInSeatIdsAreFine()
        {
            var s = new LineSetup { WeekId = 1, Seed = 3 };
            foreach (int id in new[] { 0, 2, 5 }) s.Players.Add(new LinePlayerInfo { Id = id, Name = "p" + id });
            var e = LineEngineFactory.Create(s);
            Assert.AreEqual(3, e.BuildView(5, 0).Players.Count);
            Assert.Throws<ArgumentException>(() => e.BuildView(1, 0));
        }

        static void Bad(Action<LineConfig> change)
        {
            var c = LineConfig.CreateDefault();
            change(c);
            Assert.Throws<ArgumentException>(() => LineEngineFactory.Create(LineTest.MakeSetup(), c));
        }

        [Test]
        public void InvalidConfigsAreRejected()
        {
            Bad(c => c.ConfigVersion = 4);
            Bad(c => c.Durations = null);
            Bad(c => c.StartPrim = -1);
            Bad(c => c.CrisisBlame = 2000000);
            Bad(c => c.Durations.TaskPlay = 0);
            Bad(c => c.Durations.Break = float.NaN);
            Bad(c => c.Durations.FinalDefense = -1);
            Bad(c => c.EarlyFinishSeconds = float.PositiveInfinity);
            Bad(c => c.CandidatesByPlayers = new List<int> { 2, 2, 3 });
            Bad(c => c.CandidatesByPlayers = new List<int> { 4, 2, 3, 3 });
            Bad(c => c.FiringsByPlayers = new List<int> { 1, 1, 2, 4 });
            Bad(c => c.FiringsByPlayers = new List<int> { 0, 1, 2, 2 });
            Bad(c => c.TextMaxChars = 513);
            Bad(c => c.MessagesKeptPerPlayer = 0);
            Bad(c => c.PairingTries = 0);
            Assert.DoesNotThrow(() => LineEngineFactory.Create(LineTest.MakeSetup(), LineConfig.CreateDefault()));
        }

        [Test]
        public void EngineKeepsDetachedCopiesOfSetupAndConfig()
        {
            var setup = LineTest.MakeSetup();
            var config = LineConfig.CreateDefault();
            var e = LineEngineFactory.Create(setup, config);
            config.StartPrim = 99;
            setup.Players[0].Name = "changed";
            Assert.AreEqual(6, e.BuildView(0, 0).Mine.Prim);
            Assert.AreEqual("Seat 0", e.BuildView(1, 0).Players[0].Name);
            var view = e.BuildView(0, 0);
            view.Mine.Prim = 1000;
            Assert.AreEqual(6, e.BuildView(0, 0).Mine.Prim);
            e.Config.StartPrim = 1;
            Assert.AreEqual(6, e.Config.StartPrim);
        }

        [Test]
        public void UnknownVerbsAndNullActionsAreBadParams()
        {
            var m = new LineTest();
            m.Fail(LineFailure.BadParam, 0, (LineVerb)99);
            Assert.AreEqual(LineFailure.BadParam, m.Engine.Apply(0, null, 0).Failure);
            Assert.AreEqual(LineFailure.InvalidTarget, m.Engine.Apply(5, new LineAction(42, 1, LineVerb.SendText, 1, text: "x"), 0).Failure);
        }
    }
}
