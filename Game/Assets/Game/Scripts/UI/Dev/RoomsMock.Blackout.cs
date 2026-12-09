using System.Collections.Generic;
using BirimizKovulacak.Core;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// "Elektrik Kesildi" (docs/V6_SHARED_ROOMS.md §15) for the UI mock (<c>-uimock "v5.dark*"</c>): the hall from a corner as
    /// the lights go out (the flicker, then the dark: red exit signs, moonlight, grey colleagues), the grey hall in first
    /// person with the HUD's countdown and a voice in the dark, the makas's glint at my feet (E), holding it ("Makas sende",
    /// a colleague in reach: R), the snip ring, the victim's notice, the lights back (for everyone, and for the holder with
    /// the names), the meeting's dossier line; English samples.
    /// </summary>
    public static partial class RoomsMockScenarios
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void RegisterDark()
        {
            LineMock.Register("v5.dark_1_out", () => new LineMockScenario()
                .Do(0f, () => { Reset(); LineWorldDriver.MockShowSelf = true; RoomsPresenter.MockThirdPerson = true; Show(Board(LinePhase.TaskPlay, new[] { 1, 3 })); })
                .Do(1.0f, () =>
                {
                    var r = Hall; if (r == null) return;
                    Mock(State(r, 0, false));
                    HallPoses(r, false);
                    Overview(new Vector2(7.8f, -6.2f), 2.9f, new Vector2(-3.4f, 1.2f), 0.9f, 68f);
                }, 1.2f)
                .Do(3.0f, () => Show(DarkView(new[] { 1, 3 }, 0.0, 20)), 0.18f)
                .Do(5.0f, () => { var r = Hall; if (r != null) HallPoses(r, true); }, 0.8f)
                .Do(7.0f, () => Overview(new Vector2(-7.6f, -6.0f), 2.9f, new Vector2(3.0f, 2.0f), 0.9f, 68f), 0.6f));

            LineMock.Register("v5.dark_2_grey", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(DarkView(new[] { 1, 3 }, 4.0, 16)); })
                .Do(1.0f, () =>
                {
                    var r = Hall; if (r == null) return;
                    Mock(State(r, 0, false));
                    Pose(1, new Vector2(-1.0f, -1.6f), 160f, 4f, RoomSync.FlagMoving, say: LineBot.SayDarkWho);
                    Pose(2, new Vector2(1.1f, -2.4f), 200f, 2f);
                    Pose(3, new Vector2(-3.4f, 0.6f), 120f, 6f, RoomSync.FlagMoving);
                    Pose(4, new Vector2(2.8f, 0.9f), 230f, 0f);
                    Stand(new Vector2(-0.2f, -4.6f), -10f, 2f);
                }, 2.2f));

            LineMock.Register("v5.dark_3_glint", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(DarkView(new[] { 1, 3 }, 2.0, 18, spot: 2)); })
                .Do(1.0f, () =>
                {
                    var r = Hall; if (r == null) return;
                    Mock(State(r, 0, false));
                    var m = r.MakasLocal(2);
                    Pose(1, new Vector2(m.x - 2.6f, m.z + 2.2f), 140f, 4f, RoomSync.FlagMoving);
                    Pose(3, new Vector2(m.x + 3.0f, m.z + 3.4f), 200f, 2f, say: LineBot.SayDarkLights);
                    Stand(new Vector2(m.x - 0.15f, m.z - 1.0f), 8f, 38f);
                    Aim(r.World(m));
                }, 1.6f));

            LineMock.Register("v5.dark_4_holding", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(DarkView(new[] { 1, 3 }, 6.0, 14, taken: true, holding: true)); })
                .Do(1.0f, () =>
                {
                    var r = Hall; if (r == null) return;
                    Mock(State(r, 0, false));
                    Pose(1, new Vector2(0.2f, -1.6f), 170f, 4f);
                    Pose(2, new Vector2(-2.6f, 0.4f), 120f, 2f, RoomSync.FlagMoving, say: LineBot.SayDarkWho);
                    Pose(4, new Vector2(3.0f, 1.2f), 230f, 0f);
                    Stand(new Vector2(0.1f, -2.75f), 0f, 4f);
                }, 1.4f));

            LineMock.Register("v5.dark_5_snip", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(DarkView(new[] { 1, 3 }, 8.0, 12, taken: true, holding: true)); })
                .Do(1.0f, () =>
                {
                    var r = Hall; if (r == null) return;
                    Mock(State(r, 0, false));
                    Pose(1, new Vector2(0.2f, -1.6f), 170f, 4f);
                    Pose(3, new Vector2(-3.4f, 0.8f), 100f, 2f, RoomSync.FlagMoving);
                    Stand(new Vector2(0.1f, -2.65f), 0f, 4f);
                    RoomHud.MockHold = 0.6f; RoomHud.MockHoldAct = RoomActs.Snip;
                }, 1.4f));

            LineMock.Register("v5.dark_6_victim", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(DarkView(new[] { 1, 3 }, 9.0, 11, taken: true)); })
                .Do(1.0f, () =>
                {
                    var r = Hall; if (r == null) return;
                    Mock(State(r, 0, false));
                    Pose(2, new Vector2(0.6f, -3.6f), 250f, 2f, RoomSync.FlagMoving);
                    Pose(1, new Vector2(-1.8f, -1.2f), 160f, 4f, say: LineBot.SayDarkBroke);
                    Pose(4, new Vector2(2.4f, 0.6f), 210f, 0f);
                    Stand(new Vector2(-0.1f, -4.2f), 5f, 3f);
                }, 0.3f)
                .Do(2.4f, () =>
                {
                    var v = DarkView(new[] { 1, 3 }, 10.4, 9.6, taken: true);
                    v.Task.Board.Blackout.Cut.Add(new LineSnipView { Holder = -1, Victim = 0, Amount = 2, Time = LineMock.Now });
                    v.Mine.Prim = 7;
                    Show(v);
                    var r = Hall; if (r != null) r.PlayFx(new RoomFx { Kind = RoomNoise.Snip, Pos = new Vector3(-0.1f, 1f, -4.2f), Loudness = 1f, Actor = -1 });
                }, 0.9f));

            LineMock.Register("v5.dark_7_back", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(DarkView(new[] { 1, 3 }, 18.0, 2, taken: true)); })
                .Do(1.0f, () =>
                {
                    var r = Hall; if (r == null) return;
                    Mock(State(r, 0, false));
                    HallPoses(r, true);
                    Stand(new Vector2(-0.6f, -4.4f), 10f, 2f);
                })
                .Do(3.2f, () =>
                {
                    var v = DarkView(new[] { 1, 3 }, 20.2, -0.2, taken: true, over: true, snips: 2);
                    Show(v);
                    var r = Hall; if (r != null) Pose(1, new Vector2(-1.4f, -2.4f), 160f, 4f, say: LineBot.SayDarkBack);
                }, 1.4f));

            LineMock.Register("v5.dark_8_holder", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(Holder(DarkView(new[] { 1, 3 }, 18.0, 2, taken: true, holding: true), false)); })
                .Do(1.0f, () =>
                {
                    var r = Hall; if (r == null) return;
                    Mock(State(r, 0, false));
                    HallPoses(r, true);
                    Stand(new Vector2(0.4f, -3.4f), -20f, 2f);
                })
                .Do(3.2f, () =>
                {
                    Show(Holder(DarkView(new[] { 1, 3 }, 20.2, -0.2, taken: true, holding: true, over: true, snips: 2), true));
                    var r = Hall; if (r != null) Pose(2, new Vector2(-0.9f, -1.6f), 170f, 4f, say: LineBot.SayDarkCut);
                }, 1.4f));

            LineMock.Register("v5.dark_9_dossier", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(DarkDossier()); MeetingProjector.MockDeckIndex = 0; })
                .Do(0.8f, () => MeetingUi.I?.OpenProjector(), true)
                .Do(2.4f, () => MeetingProjector.MockDeckIndex = 1, 0.8f));

            // ---------------------------------------------------------------- English samples

            LineMock.Register("v5.dark_en_1", () => new LineMockScenario()
                .Do(0f, () => { Loc.Load("en"); if (UIRoot.I != null) UIRoot.I.Rebuild(); })
                .Do(0.3f, () => { Reset(); var v = DarkView(new[] { 1, 3 }, 6.0, 14, taken: true, holding: true); LineMock.SetNames(v, true); Show(v); })
                .Do(1.2f, () =>
                {
                    var r = Hall; if (r == null) return;
                    Mock(State(r, 0, false));
                    Pose(1, new Vector2(0.2f, -1.6f), 170f, 4f);
                    Pose(2, new Vector2(-2.6f, 0.4f), 120f, 2f, RoomSync.FlagMoving, say: LineBot.SayDarkWho);
                    Stand(new Vector2(0.1f, -2.7f), 0f, 4f);
                }, 1.4f)
                .Do(3.2f, () => { RoomHud.MockHold = 0.55f; RoomHud.MockHoldAct = RoomActs.Snip; }, 0.4f)
                .Do(4.6f, () =>
                {
                    RoomHud.MockHold = -1f;
                    Reset();
                    var v = DarkView(new[] { 1, 3 }, 10.4, 9.6, taken: true);
                    v.Task.Board.Blackout.Cut.Add(new LineSnipView { Holder = -1, Victim = 0, Amount = 2, Time = LineMock.Now });
                    LineMock.SetNames(v, true);
                    Show(v);
                    var r = Hall; if (r == null) return;
                    Mock(State(r, 0, false));
                    Pose(1, new Vector2(-1.8f, -1.2f), 160f, 4f, say: LineBot.SayDarkBroke);
                    Stand(new Vector2(-0.1f, -4.2f), 5f, 3f);
                }, 1.0f));

            LineMock.Register("v5.dark_en_2", () => new LineMockScenario()
                .Do(0f, () => { Loc.Load("en"); if (UIRoot.I != null) UIRoot.I.Rebuild(); })
                .Do(0.3f, () => { Reset(); var v = Holder(DarkView(new[] { 1, 3 }, 18.0, 2, taken: true, holding: true), false); LineMock.SetNames(v, true); Show(v); })
                .Do(1.2f, () =>
                {
                    var r = Hall; if (r == null) return;
                    Mock(State(r, 0, false));
                    HallPoses(r, true);
                    Stand(new Vector2(0.4f, -3.4f), -20f, 2f);
                })
                .Do(3.4f, () =>
                {
                    var v = Holder(DarkView(new[] { 1, 3 }, 20.2, -0.2, taken: true, holding: true, over: true, snips: 2), true);
                    LineMock.SetNames(v, true);
                    Show(v);
                }, 1.4f)
                .Do(5.4f, () => { Reset(); var v = DarkDossier(); LineMock.SetNames(v, true); Show(v); MeetingProjector.MockDeckIndex = 1; })
                .Do(6.2f, () => MeetingUi.I?.OpenProjector(), 1.0f));
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Nöbet Panosu with the hall's lights out <paramref name="ago"/> seconds ago, <paramref name="left"/> to
        /// go (or back, <paramref name="over"/>); the makas at <paramref name="spot"/>.</summary>
        static LineView DarkView(int[] names, double ago, double left, int spot = 2, bool taken = false, bool holding = false, bool over = false, int snips = -1)
        {
            var v = Board(LinePhase.TaskPlay, names);
            var c = LineMock.Config();
            v.Task.Board.Blackout = new LineBlackoutView
            {
                Start = LineMock.Now - ago, End = LineMock.Now + left, Dark = !over, Over = over, Spot = spot, Taken = taken, Holding = holding,
                Snips = over ? System.Math.Max(0, snips) : -1, SnipMax = c.SnipMax, SnipAmount = c.SnipAmount, SnipHold = c.SnipHold,
                SnipRange = c.SnipRange, SightRange = c.BlackoutSightRange,
            };
            return v;
        }

        /// <summary>I hold the makas and snipped Sarı (and, when <paramref name="both"/>, Yeşil).</summary>
        static LineView Holder(LineView v, bool both)
        {
            var bo = v.Task.Board.Blackout;
            bo.Mine.Add(new LineSnipView { Holder = 0, Victim = 1, Amount = 2, Time = bo.Start + 6 });
            if (both) bo.Mine.Add(new LineSnipView { Holder = 0, Victim = 3, Amount = 2, Time = bo.Start + 12 });
            v.Mine.Prim = 9 + 2 * bo.Mine.Count;
            return v;
        }

        /// <summary>Everybody scattered over the hall (<paramref name="dark"/>: standing about in the dark).</summary>
        static void HallPoses(SharedRoom r, bool dark)
        {
            var b = r.Spot(RoomSpot.Board);
            Pose(0, new Vector2(-0.4f, -3.0f), 20f, 4f);
            Pose(1, dark ? new Vector2(-1.4f, -0.6f) : r.Spot(RoomSpot.Coffee).Stand, 0f, 10f, say: dark ? LineBot.SayDarkWho : -1);
            Pose(2, dark ? new Vector2(1.6f, -1.8f) : r.Spot(RoomSpot.Foosball).Stand, 0f, 30f);
            Pose(3, dark ? new Vector2(-4.2f, 2.0f) : b.Stand + new Vector2(1.6f, -1.2f), -30f, 2f, RoomSync.FlagMoving);
            Pose(4, dark ? new Vector2(3.6f, 1.4f) : r.Spot(RoomSpot.Hoop).Stand, 90f, -8f);
        }

        /// <summary>The meeting after the shift: the blackout's public line ("Karanlıkta makas 2 kez kesti.").</summary>
        static LineView DarkDossier()
        {
            var v = LineMock.BaseView(LinePhase.MeetingDossier, 5, 0, 12);
            v.Meeting = new LineMeetingView { Index = 1, VoteableCount = -1 };
            v.Meeting.Dossier.Add(new LineDossierEntry { Kind = DossierKind.Snips, Task = TaskKind.WeekendShift, N1 = 2 });
            v.Meeting.Dossier.Add(new LineDossierEntry { Kind = DossierKind.CountMissing, Task = TaskKind.CashCount, N1 = 3 });
            v.Stakes.CountBills = 8;
            return v;
        }
    }
}
