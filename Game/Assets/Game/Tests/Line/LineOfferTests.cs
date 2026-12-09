using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BirimizKovulacak.Core.Tests.Line
{
    /// <summary>Shared rooms: "Müşteri Teklifi" (docs/V6_SHARED_ROOMS.md) replaces the Client Bonus in task slot 1: an
    /// Analist who reads the client's budget (and may take a hidden commission), a Satışçı who sets the price and rings the
    /// bell, a client whose patience runs out.</summary>
    public class LineOfferTests
    {
        static LineTest Rooms(int count = 4, int seed = 731, System.Action<LineConfig> configure = null)
        {
            return LineCashCountTests.Rooms(count, seed, configure);
        }

        /// <summary>Runs to the start of task 1's play (Müşteri Teklifi).</summary>
        static void ToOffer(LineTest t)
        {
            for (int i = 0; i < 50 && !(t.Engine.Phase == LinePhase.TaskPlay && t.View().TaskNumber == 0); i++) t.Next();
            Assert.AreEqual(LinePhase.TaskPlay, t.Engine.Phase);
            Assert.AreEqual(TaskKind.ClientOffer, t.View().Task.Kind);
        }

        static LineOfferView O(LineTest t, int id) { return t.View(id).Task.Offer; }

        static LineActionResult Offer(LineTest t, int id, int verb, int b = -1) { return t.DoFull(id, LineVerb.Offer, -1, verb, b, -1); }

        static void Ok(LineTest t, int id, int verb, int b = -1)
        {
            var r = Offer(t, id, verb, b);
            Assert.IsTrue(r.Accepted, "offer " + verb + " by " + id + ": " + r);
        }

        static void Refused(LineTest t, LineFailure expected, int id, int verb, int b = -1)
        {
            var r = Offer(t, id, verb, b);
            Assert.IsFalse(r.Accepted, "offer " + verb + " by " + id + " should fail");
            Assert.AreEqual(expected, r.Failure, "offer " + verb + " by " + id);
        }

        /// <summary>(Analist, Satışçı) of the room of <paramref name="id"/> (a pair).</summary>
        static void Roles(LineTest t, int id, out int analyst, out int seller)
        {
            var v = O(t, id);
            analyst = v.Analysts.Single();
            int a = analyst;
            seller = t.Group(id).Single(x => x != a);
        }

        /// <summary>A pair room whose budget leaves room for the commission (the seed is searched).</summary>
        static LineTest WithCommission(out int analyst, out int seller, int count = 4)
        {
            for (int seed = 1; seed < 400; seed++)
            {
                var t = Rooms(count, seed);
                ToOffer(t);
                foreach (int id in t.Ids)
                {
                    if (t.Group(id).Count != 2) continue;
                    Roles(t, id, out analyst, out seller);
                    Ok(t, analyst, LineOffer.Login);
                    if (O(t, analyst).Threshold >= 0) return t;
                    break;
                }
            }
            Assert.Fail("no seed with a commission");
            analyst = seller = -1;
            return null;
        }

        static void Attend(LineTest t, int seller, bool near) { t.Engine.ReportRoom(seller, LineRoomFact.Near, near ? 1 : 0, t.Now); }

        /// <summary>The price, the contract on the desk and the bell.</summary>
        static void Close(LineTest t, int analyst, int seller, int price)
        {
            Ok(t, seller, LineOffer.Price, price);
            Assert.IsTrue(t.Engine.ReportRoom(analyst, LineRoomFact.Contract, 1, t.Now));
            Ok(t, seller, LineOffer.Bell);
        }

        [Test]
        public void TheOfferReplacesTheClientBonusOnlyWithSharedRooms()
        {
            var off = new LineTest(4, 731);
            off.PlayTask(0, LineTest.Share);
            Assert.AreEqual(TaskKind.ClientBonus, off.View().Task.Kind);
            Assert.IsNull(off.View().Task.Offer);
            var t = Rooms();
            ToOffer(t);
            Assert.IsNotNull(O(t, 0));
            t.Fail(LineFailure.NotAvailable, 0, LineVerb.SubmitTask, a: LineChoice.Share);
            var st = t.View().Stakes;
            Assert.AreEqual(t.Config.OfferBudgetMin(st.LevelBonus), st.OfferMin);
            Assert.AreEqual(t.Config.OfferBudgetMax(st.LevelBonus), st.OfferMax);
            Assert.AreEqual(0, off.View().Stakes.OfferMax);
        }

        [Test]
        public void EveryRoomHasAnAnalistAndASatisciAndTheBudgetIsHiddenUntilLogin()
        {
            foreach (int count in new[] { 4, 5, 6 })
            {
                var t = Rooms(count, 77 + count);
                ToOffer(t);
                var st = t.View().Stakes;
                foreach (int id in t.Ids)
                {
                    var v = O(t, id);
                    var g = t.Group(id);
                    Assert.AreEqual(g.Count >= 3 ? 2 : 1, v.Analysts.Count, "analysts in a room of " + g.Count);
                    Assert.IsTrue(v.Analysts.All(g.Contains));
                    Assert.AreEqual(v.Analysts.Contains(id) ? LineOffer.RoleAnalyst : LineOffer.RoleSeller, v.Role);
                    Assert.AreEqual(new[] { st.OfferMin, st.OfferMax }, new[] { v.RangeMin, v.RangeMax });
                    Assert.AreEqual(-1, v.Budget);
                    Assert.AreEqual(-1, v.Threshold);
                    Assert.AreEqual(-1, v.LiveBudget);
                }
                foreach (int id in t.Ids)
                {
                    var v = O(t, id);
                    if (v.Role != LineOffer.RoleAnalyst) continue;
                    Ok(t, id, LineOffer.Login);
                    Refused(t, LineFailure.AlreadyUsed, id, LineOffer.Login);
                    v = O(t, id);
                    Assert.That(v.Budget, Is.InRange(st.OfferMin, st.OfferMax));
                    Assert.AreEqual(v.Budget - t.Config.OfferGap >= st.OfferMin ? v.Budget - t.Config.OfferGap : -1, v.Threshold);
                    Assert.AreEqual(v.Threshold >= 0 ? 1 : 0, v.Offered);
                    // the Satışçı does not see it
                    foreach (int s in t.Group(id).Where(x => !v.Analysts.Contains(x))) Assert.AreEqual(-1, O(t, s).Budget);
                }
            }
        }

        [Test]
        public void TheRolesKeepToTheirVerbs()
        {
            var t = Rooms();
            ToOffer(t);
            Roles(t, 0, out int analyst, out int seller);
            Refused(t, LineFailure.NotEligible, seller, LineOffer.Login);
            Refused(t, LineFailure.NotEligible, seller, LineOffer.Claim, 3);
            Refused(t, LineFailure.NotEligible, analyst, LineOffer.Price, 3);
            Refused(t, LineFailure.NotEligible, analyst, LineOffer.Bell);
            Refused(t, LineFailure.NotEligible, analyst, LineOffer.Accept);
            Refused(t, LineFailure.BadParam, seller, LineOffer.Price, 0);
            Refused(t, LineFailure.BadParam, seller, LineOffer.Price, t.Config.OfferPriceMax + 1);
            Refused(t, LineFailure.BadParam, analyst, LineOffer.Claim, t.Config.OfferPriceMax + 1);
            // the bell needs a price and the contract on the desk
            Refused(t, LineFailure.NotEligible, seller, LineOffer.Bell);
            Ok(t, seller, LineOffer.Price, 2);
            Refused(t, LineFailure.NotEligible, seller, LineOffer.Bell);
            Assert.IsFalse(t.Engine.ReportRoom(seller, LineRoomFact.Near, 0, t.Now), "nothing changed");
            Assert.IsFalse(t.Engine.ReportRoom(analyst, LineRoomFact.Near, 1, t.Now), "an Analist does not keep the client");
            Assert.IsTrue(t.Engine.ReportRoom(analyst, LineRoomFact.Contract, 1, t.Now));
            Ok(t, seller, LineOffer.Bell);
            Refused(t, LineFailure.AlreadyResolved, seller, LineOffer.Bell);
            Refused(t, LineFailure.AlreadyResolved, seller, LineOffer.Price, 3);
        }

        [Test]
        public void TheClientLosesABudgetPointPerSixSecondsAlone()
        {
            var t = Rooms();
            ToOffer(t);
            Roles(t, 0, out int analyst, out int seller);
            Ok(t, analyst, LineOffer.Login);
            int b = O(t, analyst).Budget;
            Assert.AreEqual(b, O(t, analyst).LiveBudget);
            t.Advance(t.Config.OfferPatienceGrace + t.Config.OfferPatienceSeconds - 0.1);
            Assert.AreEqual(0, O(t, seller).Lost);
            t.Advance(0.2);
            Assert.AreEqual(1, O(t, seller).Lost);
            Assert.AreEqual(1, t.Events.Count(e => e.Type == LineEventType.OfferPatience && e.AudiencePlayer == seller && e.A == 1));
            Assert.AreEqual(System.Math.Max(1, b - 1), O(t, analyst).LiveBudget);
            // a Satışçı near the client stops the clock; it resumes where it was when they leave
            Attend(t, seller, true);
            Assert.IsTrue(O(t, analyst).Attended);
            t.Advance(30);
            Assert.AreEqual(1, O(t, seller).Lost);
            Attend(t, seller, false);
            t.Advance(t.Config.OfferPatienceSeconds - 0.2 - 0.1);
            Assert.AreEqual(1, O(t, seller).Lost);
            t.Advance(0.2);
            Assert.AreEqual(2, O(t, seller).Lost);
            // never below 1
            t.Advance(30);
            Assert.AreEqual(1, O(t, analyst).LiveBudget);
        }

        [Test]
        public void TheCoffeeAddsAPointOnce()
        {
            var t = Rooms();
            ToOffer(t);
            Roles(t, 0, out int analyst, out int seller);
            Ok(t, analyst, LineOffer.Login);
            int b = O(t, analyst).Budget;
            Assert.IsTrue(t.Engine.ReportRoom(seller, LineRoomFact.Coffee, 1, t.Now));
            Assert.IsFalse(t.Engine.ReportRoom(analyst, LineRoomFact.Coffee, 1, t.Now));
            var v = O(t, analyst);
            Assert.IsTrue(v.Coffee);
            Assert.AreEqual(seller, v.CoffeeBy);
            Assert.AreEqual(b + t.Config.OfferCoffee, v.LiveBudget);
        }

        [Test]
        public void APriceAtOrUnderTheBudgetIsADealForEveryoneAndOverItAWalkout()
        {
            foreach (bool over in new[] { false, true })
            {
                var t = Rooms();
                ToOffer(t);
                Roles(t, 0, out int analyst, out int seller);
                Ok(t, analyst, LineOffer.Login);
                Attend(t, seller, true);
                int b = O(t, analyst).Budget;
                int before = t.Prim(analyst), sellerBefore = t.Prim(seller);
                Close(t, analyst, seller, over ? b + 1 : b);
                var v = O(t, seller);
                Assert.IsTrue(v.Rung);
                Assert.AreEqual(!over, v.Deal);
                var e = t.Events.Single(x => x.Type == LineEventType.OfferDeal && x.AudiencePlayer == analyst);
                Assert.AreEqual(new[] { seller, over ? b + 1 : b, over ? 0 : 1 }, new[] { e.Actor, e.A, e.B });
                // the patience clock stops at the bell
                t.Advance(40);
                Assert.AreEqual(0, O(t, seller).Lost);
                t.Until(LinePhase.TaskReveal);
                int pay = over ? 0 : b;
                Assert.AreEqual(before + pay, t.Prim(analyst));
                Assert.AreEqual(sellerBefore + pay, t.Prim(seller));
                v = O(t, seller);
                Assert.AreEqual(b, v.RevealBudget);
                Assert.AreEqual(0, v.CommissionPaid);
            }
        }

        [Test]
        public void NoBellNoDeal()
        {
            var t = Rooms();
            ToOffer(t);
            Roles(t, 0, out int analyst, out int seller);
            int before = t.Prim(seller);
            Ok(t, seller, LineOffer.Price, 1);
            t.Until(LinePhase.TaskReveal);
            Assert.AreEqual(before, t.Prim(seller));
            Assert.IsFalse(O(t, seller).Deal);
        }

        [Test]
        public void TheCommissionIsPaidOnlyWhenAcceptedAndTheDealIsUnderTheLine()
        {
            // (accept, price = T or T + 1) → paid
            foreach (var (accept, overLine) in new[] { (true, false), (true, true), (false, false) })
            {
                var t = WithCommission(out int analyst, out int seller);
                var v = O(t, analyst);
                int b = v.Budget, line = v.Threshold;
                Attend(t, seller, true);
                if (accept) Ok(t, analyst, LineOffer.Accept);
                if (accept) Refused(t, LineFailure.AlreadyUsed, analyst, LineOffer.Accept);
                Assert.AreEqual(accept, O(t, analyst).Accepted);
                Assert.IsFalse(O(t, seller).Accepted, "the Satışçı does not see the accept");
                int before = t.Prim(analyst), sellerBefore = t.Prim(seller);
                int price = overLine ? line + 1 : line;
                Close(t, analyst, seller, price);
                t.Until(LinePhase.TaskReveal);
                bool paid = accept && !overLine;
                Assert.AreEqual(before + price + (paid ? t.Config.OfferCommission : 0), t.Prim(analyst));
                Assert.AreEqual(sellerBefore + price, t.Prim(seller));
                Assert.AreEqual(paid ? t.Config.OfferCommission : 0, O(t, analyst).CommissionPaid);
                Assert.AreEqual(0, O(t, seller).CommissionPaid, "the Satışçı's own view: no commission of its own");
                var file = t.FileOf(seller, analyst, TaskKind.ClientOffer);
                Assert.AreEqual(paid, file != null, "the Satışçı holds a file on a paid Analist");
                if (!paid) continue;
                Assert.AreEqual(LineFileState.Held, file.State);
                Assert.IsNull(t.FileOf(analyst, seller, TaskKind.ClientOffer));
                int blame = t.Blame(analyst);
                for (int i = 0; i < 20 && t.Engine.Phase != LinePhase.MeetingDossier; i++) t.Next();
                t.OpenFile(seller, analyst, TaskKind.ClientOffer);
                Assert.AreEqual(blame + t.Config.OfferFileBlame, t.Blame(analyst));
            }
        }

        [Test]
        public void ATrioHasTwoAnalistsAndEachCommissionIsTheirOwn()
        {
            for (int seed = 1; seed < 400; seed++)
            {
                var t = Rooms(5, seed);
                ToOffer(t);
                int one = t.Ids.First(id => t.Group(id).Count == 3);
                var v = O(t, one);
                int a = v.Analysts[0], b = v.Analysts[1];
                int seller = t.Group(one).Single(x => !v.Analysts.Contains(x));
                Ok(t, a, LineOffer.Login);
                Ok(t, b, LineOffer.Login);
                if (O(t, a).Threshold < 0) continue;
                int line = O(t, a).Threshold;
                Assert.AreEqual(line, O(t, b).Threshold);
                Ok(t, a, LineOffer.Accept);
                Assert.IsFalse(O(t, b).Accepted);
                Attend(t, seller, true);
                int pa = t.Prim(a), pb = t.Prim(b);
                Close(t, b, seller, line);
                t.Until(LinePhase.TaskReveal);
                Assert.AreEqual(pa + line + t.Config.OfferCommission, t.Prim(a));
                Assert.AreEqual(pb + line, t.Prim(b));
                Assert.IsNotNull(t.FileOf(seller, a, TaskKind.ClientOffer));
                Assert.IsNull(t.FileOf(seller, b, TaskKind.ClientOffer));
                Assert.IsNull(t.FileOf(b, a, TaskKind.ClientOffer), "only the Satışçı holds it");
                return;
            }
            Assert.Fail("no seed with a commission in the trio");
        }

        [Test]
        public void ClaimsAreRecordedWithTheTruthInTheResultsOnly()
        {
            var t = Rooms();
            ToOffer(t);
            Roles(t, 0, out int analyst, out int seller);
            Ok(t, analyst, LineOffer.Login);
            int b = O(t, analyst).Budget;
            Ok(t, analyst, LineOffer.Claim, 9);
            Ok(t, analyst, LineOffer.Claim, b);
            var claims = O(t, seller).Claims;
            Assert.AreEqual(new[] { 9, b }, claims.Select(c => c.Value).ToArray());
            Assert.IsTrue(claims.All(c => c.By == analyst && c.Truth == -1));
            t.Until(LinePhase.Results);
            var r = t.View().Results.Offers.Single(x => x.Analysts.Contains(analyst));
            Assert.AreEqual(new[] { b, b }, r.Claims.Select(c => c.Truth).ToArray());
            Assert.AreEqual(b, r.Budget);
            Assert.AreEqual(new[] { seller }, r.Sellers.ToArray());
        }

        [Test]
        public void ReadingTheScreenOverTheShoulderShowsTheBudgetAndTheAcceptIsToldOnlyToTheWitness()
        {
            var t = WithCommission(out int analyst, out int seller);
            Assert.IsFalse(t.Engine.ReportRoom(seller, LineRoomFact.SawFile, seller, t.Now));
            Assert.IsTrue(t.Engine.ReportRoom(seller, LineRoomFact.SawFile, analyst, t.Now));
            Assert.IsFalse(t.Engine.ReportRoom(seller, LineRoomFact.SawFile, analyst, t.Now), "nothing new on the screen");
            var v = O(t, seller);
            var a = O(t, analyst);
            Assert.AreEqual(a.Budget, v.Budget);
            Assert.AreEqual(a.Threshold, v.Threshold);
            Assert.AreEqual(false, v.Seen.Single().Accepted);
            Assert.IsFalse(t.Engine.ReportSeen(seller, analyst, LineWitness.Direct, t.Now), "nothing accepted yet");
            Ok(t, analyst, LineOffer.Accept);
            Assert.IsTrue(t.Engine.ReportSeen(seller, analyst, LineWitness.Direct, t.Now));
            Assert.IsFalse(t.Engine.ReportSeen(seller, analyst, LineWitness.Direct, t.Now), "once");
            t.Drain();
            Assert.AreEqual(new[] { analyst }, O(t, seller).SawAccept.ToArray());
            var e = t.Events.Single(x => x.Type == LineEventType.OfferSeen);
            Assert.AreEqual(new[] { seller, analyst }, new[] { e.AudiencePlayer, e.Actor });
            // another room's member sees nothing of it
            int other = t.Ids.First(id => !t.Group(analyst).Contains(id));
            Assert.IsFalse(t.Engine.ReportSeen(other, analyst, LineWitness.Direct, t.Now));
            Assert.IsFalse(t.Engine.ReportRoom(other, LineRoomFact.SawFile, analyst, t.Now));
            Assert.AreEqual(-1, O(t, other).Budget);
            Assert.AreEqual(0, O(t, other).SawAccept.Count);
        }

        [Test]
        public void TheViewKeepsTheCommissionPrivateAndTheRoomsApart()
        {
            var t = WithCommission(out int analyst, out int seller);
            Ok(t, analyst, LineOffer.Accept);
            int other = t.Ids.First(id => !t.Group(analyst).Contains(id));
            var ov = O(t, other);
            Assert.IsFalse(ov.Analysts.Contains(analyst));
            Assert.IsFalse(ov.Accepted);
            var sv = O(t, seller);
            Assert.IsFalse(sv.Accepted);
            Assert.IsFalse(sv.LoggedIn);
            Assert.AreEqual(-1, sv.Threshold);
            // the event stream: nothing of the accept for anybody
            Assert.IsFalse(t.Events.Any(e => e.Type == LineEventType.OfferSeen));
            // at the reveal the room learns the budget, not the commission
            Attend(t, seller, true);
            Close(t, analyst, seller, O(t, analyst).Threshold);
            t.Until(LinePhase.TaskReveal);
            sv = O(t, seller);
            Assert.AreEqual(O(t, analyst).Budget, sv.RevealBudget);
            Assert.AreEqual(0, sv.CommissionPaid);
            Assert.AreEqual(-1, t.View(seller).Task.Choices.Where(c => c.Player == analyst).Select(c => c.Choice).DefaultIfEmpty(-1).Single());
        }

        [Test]
        public void ThePlayEndsEarlyWhenEveryRoomRang()
        {
            var t = Rooms();
            ToOffer(t);
            double end = t.Engine.PhaseEndTime;
            var done = new HashSet<int>();
            foreach (int id in t.Ids)
            {
                if (done.Contains(id)) continue;
                Roles(t, id, out int analyst, out int seller);
                done.Add(analyst); done.Add(seller);
                Close(t, analyst, seller, 1);
            }
            Assert.Less(t.Engine.PhaseEndTime, end);
            Assert.AreEqual(t.Now + t.Config.EarlyFinishSeconds, t.Engine.PhaseEndTime, 1e-6);
        }

        [Test]
        public void TheCodecCarriesTheOfferAndTheResultHashCoversIt()
        {
            var t = WithCommission(out int analyst, out int seller);
            Ok(t, analyst, LineOffer.Accept);
            Ok(t, analyst, LineOffer.Claim, 5);
            t.Engine.ReportRoom(seller, LineRoomFact.SawFile, analyst, t.Now);
            t.Engine.ReportSeen(seller, analyst, LineWitness.Monitor, t.Now);
            t.Engine.ReportRoom(seller, LineRoomFact.Coffee, 1, t.Now);
            Ok(t, seller, LineOffer.Price, O(t, analyst).Threshold);
            foreach (int id in new[] { analyst, seller })
            {
                var v = O(t, id);
                var back = LineCodec.DecodeView(LineCodec.EncodeView(t.View(id))).Task.Offer;
                Assert.AreEqual(new[] { v.Role, v.RangeMin, v.RangeMax, v.Commission, v.Gap, v.CoffeeBonus, v.PriceMax, v.Budget, v.Offered, v.Threshold, v.LiveBudget, v.Price, v.PriceBy, v.CoffeeBy, v.Lost },
                                new[] { back.Role, back.RangeMin, back.RangeMax, back.Commission, back.Gap, back.CoffeeBonus, back.PriceMax, back.Budget, back.Offered, back.Threshold, back.LiveBudget, back.Price, back.PriceBy, back.CoffeeBy, back.Lost });
                Assert.AreEqual(new[] { v.LoggedIn, v.Accepted, v.Coffee, v.Contract, v.Attended, v.Rung, v.Deal }, new[] { back.LoggedIn, back.Accepted, back.Coffee, back.Contract, back.Attended, back.Rung, back.Deal });
                Assert.AreEqual(v.Analysts, back.Analysts);
                Assert.AreEqual(v.SawAccept, back.SawAccept);
                Assert.AreEqual(v.Claims.Select(c => c.Value), back.Claims.Select(c => c.Value));
                Assert.AreEqual(v.Seen.Select(s => s.Budget), back.Seen.Select(s => s.Budget));
                Assert.AreEqual(new[] { v.PatienceSeconds, v.LoginHold, v.AcceptHold }, new[] { back.PatienceSeconds, back.LoginHold, back.AcceptHold });
            }
            var a = LineCodec.DecodeAction(LineCodec.EncodeAction(new LineAction(1, 2, LineVerb.Offer, -1, LineOffer.Price, 7)));
            Assert.AreEqual(LineVerb.Offer, a.Verb);
            Assert.AreEqual(new[] { LineOffer.Price, 7 }, new[] { a.A, a.B });
            t.Engine.ReportRoom(analyst, LineRoomFact.Contract, 1, t.Now);
            Ok(t, seller, LineOffer.Bell);
            t.Finish();
            var r = t.Engine.Result;
            var rb = LineCodec.DecodeView(LineCodec.EncodeView(t.View(analyst))).Results;
            Assert.AreEqual(r.ResultHash, rb.ResultHash);
            var o = r.Offers.Single(x => x.Analysts.Contains(analyst));
            var ob = rb.Offers.Single(x => x.Analysts.Contains(analyst));
            Assert.AreEqual(new[] { o.Budget, o.Threshold, o.Price, o.BellBudget, o.Coffee, o.CoffeeBy, o.RungBy }, new[] { ob.Budget, ob.Threshold, ob.Price, ob.BellBudget, ob.Coffee, ob.CoffeeBy, ob.RungBy });
            Assert.AreEqual(o.Paid, ob.Paid);
            Assert.AreEqual(o.Readers, ob.Readers);
            Assert.AreEqual(o.AcceptWitnesses, ob.AcceptWitnesses);
            Assert.AreEqual(new[] { analyst }, o.Paid.ToArray());
            // the same match played again gives the same hash; a different price another
            var t2 = WithCommission(out int analyst2, out int seller2);
            Ok(t2, analyst2, LineOffer.Accept);
            Ok(t2, analyst2, LineOffer.Claim, 5);
            t2.Engine.ReportRoom(seller2, LineRoomFact.SawFile, analyst2, t2.Now);
            t2.Engine.ReportSeen(seller2, analyst2, LineWitness.Monitor, t2.Now);
            t2.Engine.ReportRoom(seller2, LineRoomFact.Coffee, 1, t2.Now);
            Ok(t2, seller2, LineOffer.Price, O(t2, analyst2).Threshold);
            t2.Engine.ReportRoom(analyst2, LineRoomFact.Contract, 1, t2.Now);
            Ok(t2, seller2, LineOffer.Bell);
            t2.Finish();
            Assert.AreEqual(r.ResultHash, t2.Engine.Result.ResultHash);
        }

        [Test]
        public void BotsCloseADealWithAPerfectBody()
        {
            // the bots of every room, with a body that is wherever its bot wants it at once; the errands done on arrival
            foreach (var policy in new[] { LineBotPolicy.Honest, LineBotPolicy.Greedy, LineBotPolicy.Mixed })
            {
                var t = Rooms(4, 901);
                ToOffer(t);
                var bots = t.Ids.ToDictionary(id => id, id => new LineBot(id, 4242 + id, policy));
                bool lied = false;
                for (int step = 0; step < 400 && t.Engine.Phase == LinePhase.TaskPlay; step++)
                {
                    foreach (int id in t.Ids)
                    {
                        var b = bots[id];
                        var o = O(t, id);
                        int goal = b.OfferGoal;
                        var sense = new LineRoomSense
                        {
                            InRoom = true,
                            AtClient = goal == LineBot.GoalClient || goal == LineBot.GoalNone,
                            AtTerminal = goal == LineBot.GoalTerminal,
                            AtBoard = goal == LineBot.GoalNote,
                            FileOpen = o.LoggedIn,
                        };
                        if (o.Role == LineOffer.RoleSeller)
                        {
                            t.Engine.ReportRoom(id, LineRoomFact.Near, sense.AtClient ? 1 : 0, t.Now);
                            if (sense.AtTerminal) foreach (int a in o.Analysts) t.Engine.ReportRoom(id, LineRoomFact.SawFile, a, t.Now);
                        }
                        if (goal == LineBot.GoalCoffee) t.Engine.ReportRoom(id, LineRoomFact.Coffee, 1, t.Now);
                        if (goal == LineBot.GoalContract) t.Engine.ReportRoom(id, LineRoomFact.Contract, 1, t.Now);
                        b.SetRoomSense(sense);
                        var act = b.Next(t.View(id), t.Engine.Config, t.Now);
                        if (act != null) Assert.IsTrue(t.Engine.Apply(id, LineCashCountTests.Fresh(act), t.Now).Accepted, policy + " " + act);
                    }
                    t.Advance(0.5);
                }
                t.Until(LinePhase.TaskReveal);
                foreach (int id in t.Ids)
                {
                    var o = O(t, id);
                    Assert.IsTrue(o.Rung, policy + ": room of " + id + " rang: role " + o.Role + " price " + o.Price + " contract " + o.Contract + " claims " + o.Claims.Count + " goal " + bots[id].OfferGoal + " login " + o.LoggedIn);
                    Assert.IsTrue(o.Deal, policy + ": room of " + id + " closed");
                    if (o.Role == LineOffer.RoleAnalyst && o.Accepted) lied = true;
                    if (policy == LineBotPolicy.Honest) Assert.IsFalse(o.Accepted, "an Honest Analist never takes the commission");
                    // an Honest claim is the truth
                    if (policy == LineBotPolicy.Honest && o.Role == LineOffer.RoleAnalyst) Assert.IsTrue(o.Claims.Count > 0);
                }
                if (policy == LineBotPolicy.Greedy) Assert.IsTrue(lied || t.Ids.All(id => O(t, id).Role != LineOffer.RoleAnalyst || O(t, id).Offered != 1), "a Greedy Analist takes an offered commission");
            }
        }
    }
}
