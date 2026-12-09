using System.Collections.Generic;
using BirimizKovulacak.Core;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Müşteri Teklifi (docs/V6_SHARED_ROOMS.md §14) for the UI mock (<c>-uimock "v5.offer*"</c>): the client room from a
    /// corner, the intro card, the terminal with my open file (print / the commission), reading a file over the Analist's
    /// shoulder, the commission ring, the note board (writing / read by the Satışçı), the price board, a coffee for the
    /// client, the walk-out, the signed deal, the reveal card, the commission file in the drawer, a trio; English samples.
    /// </summary>
    public static partial class RoomsMockScenarios
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void RegisterOffer()
        {
            LineMock.Register("v5.offer_01_overview", () => new LineMockScenario()
                .Do(0f, () =>
                {
                    Reset(); LineWorldDriver.MockShowSelf = true; RoomsPresenter.MockThirdPerson = true;
                    var v = Offer(LinePhase.TaskPlay, LineOffer.RoleSeller, Pair); v.Task.Offer.Price = 4; v.Task.Offer.Attended = true;
                    Claim(v, 1, 4);
                    Show(v);
                })
                .Do(1.0f, () =>
                {
                    var r = Client(Pair); if (r == null) return;
                    var s = OfferState(r, 1);
                    Mock(s);
                    Pose(1, r.TerminalStand, -90f, 12f, act: RoomActs.Login);
                    Pose(0, r.ClientStands[0], 0f, 8f);
                    Overview(new Vector2(6.2f, -4.4f), 2.8f, new Vector2(-1.6f, 1.6f), 0.9f, 66f);
                }, 1.4f)
                .Do(3.2f, () => Overview(new Vector2(-6.3f, 4.4f), 2.8f, new Vector2(1.4f, -0.6f), 0.9f, 66f), true));

            LineMock.Register("v5.offer_02_intro", () => new LineMockScenario()
                .Do(0f, () => { Reset(); RoomHud.MockNoIntro = false; Show(Offer(LinePhase.TaskPlay, LineOffer.RoleAnalyst, Pair)); })
                .Do(1.0f, () =>
                {
                    var r = Client(Pair); if (r == null) return;
                    Mock(OfferState(r, -1));
                    Pose(1, r.ClientStands[0], 20f, 6f, say: LineBot.SayClientWait);
                    Stand(r.TerminalStand + new Vector2(1.6f, 0.2f), -95f, 8f);
                }, 1.4f));

            LineMock.Register("v5.offer_03_terminal", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(LoggedIn(Offer(LinePhase.TaskPlay, LineOffer.RoleAnalyst, Pair))); })
                .Do(1.0f, () =>
                {
                    var r = Client(Pair); if (r == null) return;
                    Mock(OfferState(r, 0));
                    Pose(1, r.ClientStands[0], 20f, 6f);
                    Stand(r.TerminalStand, -90f, 12f);
                    Aim(r.World(r.ScreenPos));
                }, 1.4f));

            LineMock.Register("v5.offer_04_shoulder", () => new LineMockScenario()
                .Do(0f, () =>
                {
                    Reset();
                    var v = Offer(LinePhase.TaskPlay, LineOffer.RoleSeller, Pair);
                    Read(v, 1, 5, 3);
                    Claim(v, 1, 3);
                    Show(v);
                })
                .Do(1.0f, () =>
                {
                    var r = Client(Pair); if (r == null) return;
                    Mock(OfferState(r, 1));
                    Pose(1, r.TerminalStand, -90f, 12f, act: RoomActs.Use);
                    Stand(r.ShoulderStand, -100f, 10f);
                    Aim(r.World(r.ScreenPos));
                }, 1.4f));

            LineMock.Register("v5.offer_05_commission", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(LoggedIn(Offer(LinePhase.TaskPlay, LineOffer.RoleAnalyst, Pair))); })
                .Do(1.0f, () =>
                {
                    var r = Client(Pair); if (r == null) return;
                    Mock(OfferState(r, 0));
                    Pose(1, r.ClientStands[0], 10f, 6f);
                    Stand(r.TerminalStand, -90f, 12f);
                    Aim(r.World(r.ScreenPos));
                    RoomHud.MockHold = 0.55f; RoomHud.MockHoldAct = RoomActs.Accept;
                }, 1.4f)
                .Do(3.0f, () =>
                {
                    // a colleague read it over my shoulder: the Satışçı's notice (seen from its side)
                    RoomHud.MockHold = -1f;
                    var v = Offer(LinePhase.TaskPlay, LineOffer.RoleSeller, Pair);
                    Read(v, 1, 5, 3, accepted: true);
                    v.Task.Offer.SawAccept.Add(1);
                    Show(v);
                    var r = Client(Pair); if (r == null) return;
                    Mock(OfferState(r, 1));
                    Pose(1, r.TerminalStand, -90f, 12f, act: RoomActs.Accept);
                    Stand(r.ShoulderStand, -100f, 10f);
                    Aim(r.World(r.ScreenPos));
                    LineClient.I.ApplyEvents(new List<LineEvent> { new LineEvent { Type = LineEventType.OfferSeen, Actor = 1, Target = 0, A = LineWitness.Direct, Audience = LineAudience.Player, AudiencePlayer = 0 } });
                }, 1.0f));

            LineMock.Register("v5.offer_06_note", () => new LineMockScenario()
                .Do(0f, () => { Reset(); var v = LoggedIn(Offer(LinePhase.TaskPlay, LineOffer.RoleAnalyst, Pair)); v.Task.Offer.Accepted = true; Show(v); })
                .Do(1.0f, () =>
                {
                    var r = Client(Pair); if (r == null) return;
                    Mock(OfferState(r, -1));
                    Pose(1, r.ClientStands[0], 30f, 6f);
                    Stand(r.NoteStand + new Vector2(0.2f, -0.6f), 0f, 6f);
                    Aim(r.NoteBoardWorld);
                    RoomHud.MockHold = 0.6f; RoomHud.MockHoldAct = RoomActs.Claim;
                }, 1.4f)
                .Do(3.0f, () =>
                {
                    // the Satışçı reads it
                    RoomHud.MockHold = -1f;
                    var v = Offer(LinePhase.TaskPlay, LineOffer.RoleSeller, Pair);
                    Claim(v, 1, 3);
                    Show(v);
                    var r = Client(Pair); if (r == null) return;
                    Mock(OfferState(r, -1));
                    Pose(1, r.NoteStand + new Vector2(1.2f, -0.4f), 150f, 4f, RoomSync.FlagMoving, say: LineBot.SayClientNote);
                    Stand(r.NoteStand + new Vector2(-0.6f, -1.9f), 15f, 2f);
                    Aim(r.NoteBoardWorld);
                }, 1.2f));

            LineMock.Register("v5.offer_07_price", () => new LineMockScenario()
                .Do(0f, () =>
                {
                    Reset();
                    var v = Offer(LinePhase.TaskPlay, LineOffer.RoleSeller, Pair); v.Task.Offer.Price = 4; v.Task.Offer.PriceBy = 0; v.Task.Offer.Attended = true;
                    Claim(v, 1, 4);
                    Show(v);
                })
                .Do(1.0f, () =>
                {
                    var r = Client(Pair); if (r == null) return;
                    Mock(OfferState(r, -1));
                    Pose(1, r.TerminalStand, -90f, 10f);
                    var up = r.Spot(RoomSpot.PriceUp);
                    Stand(up.Stand, 30f, 14f);
                    Aim(r.World(up.Point));
                }, 1.4f));

            LineMock.Register("v5.offer_08_coffee", () => new LineMockScenario()
                .Do(0f, () =>
                {
                    Reset();
                    var v = LoggedIn(Offer(LinePhase.TaskPlay, LineOffer.RoleAnalyst, Pair)); v.Task.Offer.Lost = 1; v.Task.Offer.LiveBudget = 4; v.Task.Offer.Away = 8;
                    Show(v);
                })
                .Do(1.0f, () =>
                {
                    var r = Client(Pair); if (r == null) return;
                    var s = OfferState(r, -1);
                    var cup = s.Item(RoomItem.Cup); cup.State = RoomItem.Carried; cup.Carrier = 0;
                    Mock(s);
                    Pose(1, r.Spot(RoomSpot.PriceUp).Stand, 10f, 10f);
                    var d = r.Spot(RoomSpot.ClientDesk);
                    Stand(d.Stand + new Vector2(-0.3f, -0.5f), 10f, 16f);
                    Aim(r.World(r.CoffeeSpot));
                }, 1.4f));

            LineMock.Register("v5.offer_09_walkout", () => new LineMockScenario()
                .Do(0f, () =>
                {
                    Reset();
                    var v = Offer(LinePhase.TaskPlay, LineOffer.RoleSeller, Pair); var ov = v.Task.Offer;
                    ov.Price = 5; ov.PriceBy = 0; ov.Contract = true; ov.Lost = 1;
                    Claim(v, 1, 5);
                    Show(v);
                })
                .Do(0.8f, () =>
                {
                    var r = Client(Pair); if (r == null) return;
                    var s = OfferState(r, -1); Desk(s, r);
                    Mock(s);
                    Pose(1, new Vector2(1.2f, 0.7f), -20f, 6f);
                    Stand(r.ClientStands[0] + new Vector2(0.9f, -2.2f), -25f, 4f);
                    var v = Offer(LinePhase.TaskPlay, LineOffer.RoleSeller, Pair); var ov = v.Task.Offer;
                    ov.Price = 5; ov.PriceBy = 0; ov.Contract = true; ov.Lost = 1; ov.Rung = true; ov.RungBy = 0; ov.RungAt = LineMock.Now; ov.Deal = false;
                    Claim(v, 1, 5);
                    Show(v);
                }, 0.4f)
                .Do(1.6f, () => { }, 0.4f)
                .Do(2.6f, () => { }, true));

            LineMock.Register("v5.offer_10_deal", () => new LineMockScenario()
                .Do(0f, () =>
                {
                    Reset();
                    var v = Offer(LinePhase.TaskPlay, LineOffer.RoleSeller, Pair); var ov = v.Task.Offer;
                    ov.Price = 4; ov.Contract = true; ov.Attended = true; ov.Coffee = true; ov.CoffeeBy = 1;
                    Claim(v, 1, 4);
                    Show(v);
                })
                .Do(0.8f, () =>
                {
                    var r = Client(Pair); if (r == null) return;
                    var s = OfferState(r, -1); Desk(s, r);
                    var cup = s.Item(RoomItem.Cup); cup.State = RoomItem.Placed; cup.Pos = r.CoffeeSpot;
                    Mock(s);
                    Pose(1, r.ClientStands[1], 20f, 6f, act: RoomActs.Cheer);
                    var b = r.Spot(RoomSpot.DealBell);
                    Stand(b.Stand + new Vector2(0.2f, -0.6f), -10f, 22f);
                    Aim(r.World(b.Point));
                    RoomHud.MockHold = 0.7f; RoomHud.MockHoldAct = RoomActs.Ring;
                }, 1.0f)
                .Do(2.4f, () =>
                {
                    RoomHud.MockHold = -1f;
                    var v = Offer(LinePhase.TaskPlay, LineOffer.RoleSeller, Pair); var ov = v.Task.Offer;
                    ov.Price = 4; ov.Contract = true; ov.Attended = true; ov.Coffee = true; ov.CoffeeBy = 1; ov.Rung = true; ov.RungBy = 0; ov.RungAt = LineMock.Now; ov.Deal = true;
                    Claim(v, 1, 4);
                    Show(v);
                    var r = Client(Pair); if (r == null) return;
                    Stand(r.ClientStands[0] + new Vector2(0.4f, -1.6f), -5f, 10f);
                    Aim(r.ClientWorld + Vector3.down * 0.3f);
                }, 0.5f));

            LineMock.Register("v5.offer_11_reveal", () => new LineMockScenario()
                .Do(0f, () =>
                {
                    Reset();
                    var v = Offer(LinePhase.TaskReveal, LineOffer.RoleAnalyst, Pair); var ov = v.Task.Offer;
                    LoggedIn(v); ov.Accepted = true;
                    ov.Price = 3; ov.Contract = true; ov.Rung = true; ov.RungBy = 1; ov.Deal = true; ov.Lost = 1;
                    ov.RevealBudget = 5; ov.RevealBellBudget = 4; ov.CommissionPaid = 4;
                    Claim(v, 0, 3);
                    v.Task.Revealed = true; v.Task.MyPayout = 7; v.Task.MyChoice = LineChoice.Take;
                    v.Task.Choices.Add(new LineChoiceView { TaskNumber = 0, Task = TaskKind.ClientOffer, Player = 0, Choice = LineChoice.Take, Payout = 7 });
                    Show(v);
                })
                .Do(0.8f, () =>
                {
                    var r = Client(Pair); if (r == null) return;
                    var s = OfferState(r, -1); Desk(s, r);
                    Mock(s);
                    Pose(1, r.ClientStands[0], 20f, 6f, act: RoomActs.Cheer);
                    Stand(r.ClientStands[0] + new Vector2(-1.2f, -1.8f), 20f, 6f);
                }, 1.4f));

            LineMock.Register("v5.offer_12_file", () => new LineMockScenario()
                .Do(0f, () =>
                {
                    Reset();
                    var v = Offer(LinePhase.Break, LineOffer.RoleSeller, Pair); var ov = v.Task.Offer;
                    ov.Price = 3; ov.Contract = true; ov.Rung = true; ov.RungBy = 0; ov.Deal = true; ov.RevealBudget = 5; ov.RevealBellBudget = 5;
                    v.Task.Revealed = true; v.Task.MyPayout = 3;
                    var f = LineMock.File(TaskKind.ClientOffer, 0, 1); f.Blame = LineMock.Config().OfferFileBlame;
                    LineMock.AddFile(v, f);
                    v.Features.FilesOpen = true;
                    Show(v);
                })
                .Do(1.0f, () => OfficeUi.I?.OpenComputer(OfficeComputer.App.Task), true));

            LineMock.Register("v5.offer_13_trio", () => new LineMockScenario()
                .Do(0f, () =>
                {
                    Reset(); LineWorldDriver.MockShowSelf = true; RoomsPresenter.MockThirdPerson = true;
                    var v = Offer(LinePhase.TaskPlay, LineOffer.RoleSeller, Trio); var ov = v.Task.Offer;
                    ov.Lost = 1; ov.Price = 3; ov.Away = 9;
                    Claim(v, 1, 4); Claim(v, 2, 2);
                    Show(v);
                })
                .Do(1.0f, () =>
                {
                    var r = Client(Trio); if (r == null) return;
                    var s = OfferState(r, 1);
                    var c = s.Item(RoomItem.Contract); c.State = RoomItem.Carried; c.Carrier = 2;
                    Mock(s);
                    Pose(1, r.TerminalStand, -90f, 12f, act: RoomActs.Use);
                    Pose(2, new Vector2(-1.2f, -0.6f), 60f, 8f, RoomSync.FlagMoving, carry: RoomItem.Contract, say: LineBot.SayClientContract);
                    Pose(0, r.ShoulderStand + new Vector2(0.4f, 0.3f), -100f, 6f, RoomSync.FlagMoving);
                    Overview(new Vector2(5.8f, -4.3f), 2.7f, new Vector2(-2.2f, 0.8f), 0.9f, 66f);
                }, 1.4f));

            // ---------------------------------------------------------------- English samples

            LineMock.Register("v5.offer_en_1", () => new LineMockScenario()
                .Do(0f, () => { Loc.Load("en"); if (UIRoot.I != null) UIRoot.I.Rebuild(); })
                .Do(0.3f, () => { Reset(); RoomHud.MockNoIntro = false; var v = Offer(LinePhase.TaskPlay, LineOffer.RoleSeller, Pair); LineMock.SetNames(v, true); Show(v); })
                .Do(1.2f, () =>
                {
                    var r = Client(Pair); if (r == null) return;
                    Mock(OfferState(r, -1));
                    Pose(1, r.TerminalStand, -90f, 12f, act: RoomActs.Login);
                    Stand(r.ClientStands[0] + new Vector2(0.2f, -0.4f), -60f, 6f);
                }, 1.4f)
                .Do(3.0f, () =>
                {
                    RoomHud.MockNoIntro = true;
                    var v = LoggedIn(Offer(LinePhase.TaskPlay, LineOffer.RoleAnalyst, Pair));
                    LineMock.SetNames(v, true);
                    Show(v);
                    var r = Client(Pair); if (r == null) return;
                    Mock(OfferState(r, 0));
                    Pose(1, r.ClientStands[0], 20f, 6f);
                    Stand(r.TerminalStand, -90f, 12f);
                    Aim(r.World(r.ScreenPos));
                }, 1.2f));

            LineMock.Register("v5.offer_en_2", () => new LineMockScenario()
                .Do(0f, () => { Loc.Load("en"); if (UIRoot.I != null) UIRoot.I.Rebuild(); })
                .Do(0.3f, () =>
                {
                    Reset();
                    var v = Offer(LinePhase.TaskPlay, LineOffer.RoleSeller, Pair); v.Task.Offer.Price = 4; v.Task.Offer.Attended = true;
                    Claim(v, 1, 4);
                    LineMock.SetNames(v, true);
                    Show(v);
                })
                .Do(1.2f, () =>
                {
                    var r = Client(Pair); if (r == null) return;
                    Mock(OfferState(r, -1));
                    var up = r.Spot(RoomSpot.PriceUp);
                    Stand(up.Stand, 30f, 14f);
                    Aim(r.World(up.Point));
                }, 1.2f)
                .Do(3.0f, () =>
                {
                    var v = Offer(LinePhase.TaskReveal, LineOffer.RoleSeller, Pair); var ov = v.Task.Offer;
                    ov.Price = 5; ov.Contract = true; ov.Rung = true; ov.RungBy = 0; ov.Deal = false; ov.Lost = 2;
                    ov.RevealBudget = 5; ov.RevealBellBudget = 3; ov.CommissionPaid = 0; ov.SawAccept.Add(1);
                    Claim(v, 1, 5);
                    v.Task.Revealed = true; v.Task.MyPayout = 0;
                    LineMock.SetNames(v, true);
                    Show(v);
                    var r = Client(Pair); if (r == null) return;
                    Stand(r.ClientStands[0] + new Vector2(-1.0f, -1.8f), 20f, 6f);
                }, 1.2f));
        }

        // ------------------------------------------------------------------ helpers

        static readonly int[] Pair = { 0, 1 }, Trio = { 0, 1, 2 };

        static SharedRoom Client(int[] group) { return SharedRooms.Get(SharedRooms.ClientKey0 + SharedRooms.KeyOf(new List<int>(group))); }

        /// <summary>The client room as the host starts it, with the contract still in the printer and the cup in the machine;
        /// <paramref name="fileOpenBy"/> has the file open on the terminal (-1: closed).</summary>
        static RoomState OfferState(SharedRoom r, int fileOpenBy)
        {
            var s = State(r, 0, false);
            s.Items.Add(new RoomItem { Id = RoomItem.Contract, Kind = RoomItem.KindContract, State = RoomItem.Home, Pos = r.PrintTray, Yaw = -90f });
            s.Items.Add(new RoomItem { Id = RoomItem.Cup, Kind = RoomItem.KindCoffee, State = RoomItem.Home, Pos = r.CoffeeTray });
            s.FileOpenBy = (sbyte)fileOpenBy;
            return s;
        }

        /// <summary>The contract on the client's desk.</summary>
        static void Desk(RoomState s, SharedRoom r)
        {
            var c = s.Item(RoomItem.Contract);
            if (c == null) return;
            c.State = RoomItem.Placed; c.Pos = r.ContractSpot; c.Yaw = 8f;
        }

        /// <summary>Müşteri Teklifi, task 1 (a normal week: budget 2–5): me (Mavi) as <paramref name="role"/> in a room with
        /// <paramref name="group"/>; the first other member is the Analist when I sell (the last too in a trio), else the
        /// others sell. The real budget is 5 (the commission's line 3).</summary>
        static LineView Offer(LinePhase phase, int role, int[] group)
        {
            var v = LineMock.BaseView(phase, 4, 0, phase == LinePhase.TaskPlay ? 70 : 6);
            v.TaskNumber = 0;
            v.Stakes.OfferMin = 2; v.Stakes.OfferMax = 5;
            v.Mine.Group = new List<int>(group);
            var c = LineMock.Config();
            var t = new LineTaskView
            {
                Kind = TaskKind.ClientOffer, Number = 0, Family = TaskFamily.Pair, PlayEndTime = v.PhaseEndTime, Group = new List<int>(group),
                Revealed = phase != LinePhase.TaskPlay,
            };
            var ov = new LineOfferView
            {
                Role = role, RangeMin = 2, RangeMax = 5, Commission = c.OfferCommission, Gap = c.OfferGap, CoffeeBonus = c.OfferCoffee, PriceMax = c.OfferPriceMax,
                PatienceSeconds = c.OfferPatienceSeconds, LoginHold = c.OfferLoginHold, AcceptHold = c.OfferAcceptHold, GraceEnd = LineMock.Now - 20,
            };
            if (role == LineOffer.RoleAnalyst)
            {
                ov.Analysts.Add(0);
                if (group.Length > 2) ov.Analysts.Add(group[group.Length - 1]);
            }
            else
            {
                ov.Analysts.Add(group[1]);
                if (group.Length > 2) ov.Analysts.Add(group[group.Length - 1]);
            }
            t.Offer = ov;
            v.Task = t;
            return v;
        }

        /// <summary>I logged in: my file (budget 5, the commission offered at 3).</summary>
        static LineView LoggedIn(LineView v)
        {
            var ov = v.Task.Offer;
            ov.LoggedIn = true; ov.Budget = 5; ov.Offered = 1; ov.Threshold = 3;
            ov.LiveBudget = Mathf.Max(1, ov.Budget + (ov.Coffee ? ov.CoffeeBonus : 0) - ov.Lost);
            return v;
        }

        /// <summary>I read <paramref name="analyst"/>'s file over its shoulder.</summary>
        static void Read(LineView v, int analyst, int budget, int threshold, bool accepted = false)
        {
            var ov = v.Task.Offer;
            ov.Seen.Add(new LineOfferSeenView { Analyst = analyst, Budget = budget, Threshold = threshold, Accepted = accepted, Time = LineMock.Now - 2 });
            ov.Budget = budget; ov.Offered = threshold >= 0 ? 1 : 0; ov.Threshold = threshold;
            ov.LiveBudget = Mathf.Max(1, budget + (ov.Coffee ? ov.CoffeeBonus : 0) - ov.Lost);
        }

        static void Claim(LineView v, int by, int value)
        {
            var ov = v.Task.Offer;
            ov.Claims.Add(new LineOfferClaimView { By = by, Value = value, Lost = ov.Lost, Coffee = ov.Coffee ? 1 : 0, Time = LineMock.Now - 5 });
        }
    }
}
