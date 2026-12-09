using System.Collections.Generic;
using BirimizKovulacak.Core;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Shared rooms v2 (docs/V6_SHARED_ROOMS.md) for the UI mock (<c>-uimock "v5.rooms*"</c>, <c>"v5.hall*"</c>).
    /// Kasa Odası (me, Sarı and Pembe): the room from a corner, the two locks turned together and the vault opening, carrying a
    /// bundle to the counting machine, the pocket ring, the safe camera's monitor (a colleague pocketing on it, the camera
    /// turned to the wall), a colleague turning the camera, paper balls at the hoop, the witness notices (directly and on the
    /// monitor), the reveal card, the meeting's pooled line. Ortak Salon (five of us): the hall from a corner, the board with
    /// names, the erase ring, the erase-witness notice, the lock banner, the roster card. English samples.
    /// </summary>
    public static partial class RoomsMockScenarios
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Register()
        {
            // ---------------------------------------------------------------- Kasa Odası

            LineMock.Register("v5.rooms_01_overview", () => new LineMockScenario()
                .Do(0f, () =>
                {
                    Reset(); LineWorldDriver.MockShowSelf = true; RoomsPresenter.MockThirdPerson = true;
                    Show(Count(LinePhase.TaskPlay, 0, 0));
                })
                .Do(1.0f, () =>
                {
                    var r = Vault; if (r == null) return;
                    var s = State(r, Bundles, false);
                    s.LockL = 0; s.LockProgress = 0.3f;
                    Mock(s);
                    Pose(0, r.Spot(RoomSpot.LockL).Stand, 0f, 30f, act: RoomActs.Lock, target: RoomSpot.LockL);
                    Pose(1, new Vector2(-2.4f, 0.4f), -40f, 4f, RoomSync.FlagMoving, say: LineBot.SayVault);
                    Pose(2, new Vector2(3.9f, -2.6f), 90f, -6f, act: RoomActs.Throw);
                    Overview(new Vector2(5.6f, -4.3f), 2.7f, new Vector2(-2.4f, 2.0f), 0.9f, 64f);
                }, 1.4f)
                .Do(3.2f, () => Overview(new Vector2(-6.2f, -4.3f), 2.7f, new Vector2(2.0f, 1.8f), 0.9f, 64f), true));

            LineMock.Register("v5.rooms_02_vault", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(Count(LinePhase.TaskPlay, 0, 0)); })
                .Do(1.0f, () =>
                {
                    var r = Vault; if (r == null) return;
                    var s = State(r, Bundles, false);
                    s.LockL = 0; s.LockR = 1; s.LockProgress = 0.55f;
                    Mock(s);
                    var l = r.Spot(RoomSpot.LockL); var rr = r.Spot(RoomSpot.LockR);
                    Pose(1, rr.Stand, 0f, 30f, act: RoomActs.Lock, target: RoomSpot.LockR, say: LineBot.SayVault);
                    Pose(2, new Vector2(-3.2f, 1.4f), -20f, 4f);
                    Stand(l.Stand + new Vector2(0.35f, -0.55f), 0f, 10f);
                    Aim(r.World(l.Point));
                    RoomHud.MockHold = 0.55f; RoomHud.MockHoldAct = RoomActs.Lock;
                }, 1.2f)
                .Do(3.0f, () =>
                {
                    var r = Vault; if (r == null) return;
                    RoomHud.MockHold = -1f;
                    var s = State(r, Bundles, true);
                    Mock(s);
                    Pose(1, r.Spot(RoomSpot.Vault).Stand + new Vector2(0.5f, 0f), -10f, 20f, act: RoomActs.Cheer, say: LineBot.SayVault);
                    Pose(2, new Vector2(-3.6f, 2.4f), 0f, 10f, RoomSync.FlagMoving);
                    Stand(new Vector2(-4.4f, 1.3f), 0f, 6f);
                    Aim(r.World(new Vector3(-4.6f, 1.25f, 5.0f)));
                }, 2.2f));

            LineMock.Register("v5.rooms_03_carry", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(Count(LinePhase.TaskPlay, 2, 1)); })
                .Do(1.0f, () =>
                {
                    var r = Vault; if (r == null) return;
                    var s = State(r, Bundles, true);
                    Carry(s, 3, 0); Carry(s, 4, 1);
                    Mock(s);
                    Pose(1, new Vector2(-2.0f, 1.6f), 150f, 8f, RoomSync.FlagMoving, carry: 4, say: LineBot.SayHeavy);
                    Pose(2, new Vector2(1.6f, 1.2f), -90f, 12f);
                    Stand(new Vector2(-3.4f, 2.5f), 150f, 12f);
                }, 1.2f)
                .Do(2.6f, () =>
                {
                    var r = Vault; if (r == null) return;
                    var m = r.Spot(RoomSpot.Machine);
                    Pose(1, m.Stand + new Vector2(-0.7f, -0.3f), 30f, 14f, carry: 4);
                    Stand(m.Stand + new Vector2(0.25f, -0.35f), 0f, 20f);
                    Aim(r.World(r.MachineIn) + Vector3.down * 0.05f);
                }, true));

            LineMock.Register("v5.rooms_04_machine", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(Count(LinePhase.TaskPlay, 2, 3)); })
                .Do(1.0f, () =>
                {
                    var r = Vault; if (r == null) return;
                    var s = State(r, Bundles, true);
                    Carry(s, 6, 1);
                    Mock(s);
                    var m = r.Spot(RoomSpot.Machine);
                    Pose(1, m.Stand + new Vector2(-0.6f, -0.2f), 20f, 10f, act: RoomActs.Feed, carry: 6, say: LineBot.SayCounting);
                    Pose(2, new Vector2(1.4f, -0.8f), -60f, 8f, act: RoomActs.Cheer);
                    Stand(m.Stand + new Vector2(0.9f, -1.0f), -20f, 16f);
                    Aim(r.World(r.MachineIn + new Vector3(0.45f, -0.1f, 0f)));
                }, 1.4f)
                .Do(3.0f, () =>
                {
                    var r = Vault; if (r == null) return;
                    var v = Count(LinePhase.TaskPlay, 0, Bundles); v.Task.Count.Sealed = true; v.Task.Count.SealedAt = LineMock.Now - 0.5;
                    Show(v);
                    Mock(State(r, Bundles, true));
                    Pose(1, r.Spot(RoomSpot.Machine).Stand + new Vector2(-0.6f, -0.2f), 20f, 10f, act: RoomActs.Cheer, say: LineBot.SaySealed);
                    r.Burst(r.World(r.MachineOut + Vector3.up * 0.4f), 40);
                }, 0.6f));

            LineMock.Register("v5.rooms_05_pocket", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(Count(LinePhase.TaskPlay, 3, 2)); })
                .Do(1.0f, () =>
                {
                    var r = Vault; if (r == null) return;
                    var s = State(r, Bundles, true);
                    Carry(s, 2, 0);
                    Mock(s);
                    Pose(1, r.Spot(RoomSpot.Machine).Stand, 0f, 18f, act: RoomActs.Feed);
                    Pose(2, new Vector2(-4.2f, 3.4f), 0f, 20f);
                    Stand(new Vector2(3.5f, -0.6f), 215f, 18f);
                    RoomHud.MockHold = 0.6f; RoomHud.MockHoldAct = RoomActs.Pocket;
                }, 1.2f));

            LineMock.Register("v5.rooms_06_monitor", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(Count(LinePhase.TaskPlay, 3, 1)); })
                .Do(1.0f, () =>
                {
                    var r = Vault; if (r == null) return;
                    var s = State(r, Bundles, true);
                    Carry(s, 5, 1);
                    Mock(s);
                    Pose(1, new Vector2(-3.7f, 2.4f), 180f, 40f, act: RoomActs.Pocket, target: 5, carry: 5);
                    Pose(2, r.Spot(RoomSpot.Machine).Stand, 0f, 18f);
                    Stand(r.Spot(RoomSpot.Monitor).Stand + new Vector2(-0.25f, 0f), 90f, 20f);
                    Aim(r.World(r.MonitorPos));
                }, 1.4f)
                .Do(3.0f, () =>
                {
                    var v = Count(LinePhase.TaskPlay, 3, 1);
                    v.Task.Count.Seen.Add(new LineSeenView { Thief = 1, Times = 1, Monitor = 1 });
                    Show(v);
                    Seen(1, LineWitness.Monitor);
                }, 0.9f));

            LineMock.Register("v5.rooms_07_camera", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(Count(LinePhase.TaskPlay, 3, 2)); })
                .Do(1.0f, () =>
                {
                    var r = Vault; if (r == null) return;
                    var s = State(r, Bundles, true);
                    s.CamHolder = 2; s.CamProgress = 0.55f;
                    Mock(s);
                    var c = r.Spot(RoomSpot.Camera);
                    Pose(2, c.Stand, -90f, -35f, act: RoomActs.Camera, target: RoomSpot.Camera, say: LineBot.SayCamera);
                    Pose(1, new Vector2(-0.4f, 2.6f), 200f, 10f, RoomSync.FlagMoving);
                    Stand(new Vector2(-2.0f, -0.6f), -70f, -12f);
                    Aim(r.World(r.CameraPos) + Vector3.down * 0.6f);
                }, 1.4f)
                .Do(3.0f, () =>
                {
                    var r = Vault; if (r == null) return;
                    var s = State(r, Bundles, true);
                    s.CameraTurned = true;
                    Mock(s);
                    Pose(2, new Vector2(-3.2f, 1.8f), 40f, 20f, RoomSync.FlagMoving);
                    Stand(r.Spot(RoomSpot.Monitor).Stand + new Vector2(-0.25f, 0f), 90f, 20f);
                    Aim(r.World(r.MonitorPos));
                }, 1.6f));

            LineMock.Register("v5.rooms_08_hoop", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(Count(LinePhase.TaskPlay, 3, 2)); })
                .Do(1.0f, () =>
                {
                    var r = Vault; if (r == null) return;
                    var s = State(r, Bundles, true);
                    s.HoopTally = 3;
                    Carry(s, RoomItem.FirstBall + 2, 0);
                    var rim = r.HoopRim;
                    Free(s, RoomItem.FirstBall, rim + new Vector3(-1.1f, 0.55f, 0.05f));
                    Free(s, RoomItem.FirstBall + 1, new Vector3(rim.x - 0.6f, 0.06f, rim.z + 0.7f));
                    Free(s, RoomItem.Duck, new Vector3(rim.x - 1.6f, 0.05f, rim.z - 0.9f), 40f);
                    s.Chairs[0].Yaw += 120f;
                    Mock(s);
                    Pose(2, new Vector2(rim.x - 2.6f, rim.z + 0.9f), 100f, -10f, act: RoomActs.Throw, say: LineBot.SayHoop);
                    Pose(1, new Vector2(rim.x - 3.2f, rim.z - 1.2f), 60f, 0f, act: RoomActs.Cheer, say: LineBot.SayNiceThrow);
                    Stand(new Vector2(rim.x - 4.4f, rim.z - 0.1f), 90f, -6f);
                    Aim(r.World(rim) + new Vector3(0f, 0.1f, 0f));
                }, 1.0f));

            LineMock.Register("v5.rooms_09_witness", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(Count(LinePhase.TaskPlay, 3, 2)); })
                .Do(1.0f, () =>
                {
                    var r = Vault; if (r == null) return;
                    var s = State(r, Bundles, true);
                    Carry(s, 3, 1);
                    Mock(s);
                    Pose(1, new Vector2(1.0f, 2.8f), 200f, 40f, act: RoomActs.Pocket, target: 3, carry: 3);
                    Pose(2, r.Spot(RoomSpot.Machine).Stand, 0f, 18f);
                    Stand(new Vector2(1.6f, -0.6f), -10f, 8f);
                    Aim(r.World(new Vector2(1.0f, 2.8f), 1.05f));
                }, 1.0f)
                .Do(2.6f, () =>
                {
                    var v = Count(LinePhase.TaskPlay, 3, 2);
                    v.Task.Count.Seen.Add(new LineSeenView { Thief = 1, Times = 1 });
                    Show(v);
                    Seen(1, LineWitness.Direct);
                }, 0.9f));

            LineMock.Register("v5.rooms_10_intro", () => new LineMockScenario()
                .Do(0f, () => { Reset(); RoomHud.MockNoIntro = false; Show(Count(LinePhase.TaskPlay, 0, 0)); })
                .Do(1.0f, () =>
                {
                    var r = Vault; if (r == null) return;
                    Mock(State(r, Bundles, false));
                    Pose(1, r.Spawn + new Vector2(-1.4f, 1.8f), -30f, 6f, RoomSync.FlagMoving, say: LineBot.SayVault);
                    Pose(2, r.Spawn + new Vector2(-2.6f, 2.6f), -50f, 6f, RoomSync.FlagMoving);
                }, 1.4f));

            LineMock.Register("v5.rooms_11_reveal", () => new LineMockScenario()
                .Do(0f, () =>
                {
                    Reset();
                    var v = Count(LinePhase.TaskReveal, 0, Bundles, 1, 2);
                    v.Task.Count.Sealed = true;
                    v.Task.Count.Seen.Add(new LineSeenView { Thief = 1, Times = 1, Monitor = 1 });
                    Show(v);
                })
                .Do(1.0f, () =>
                {
                    var r = Vault; if (r == null) return;
                    Mock(State(r, Bundles, true));
                    Pose(1, r.Spot(RoomSpot.Machine).Stand + new Vector2(-0.6f, -0.4f), 180f, 8f);
                    Pose(2, r.Spot(RoomSpot.Machine).Stand + new Vector2(0.6f, -0.5f), 200f, 8f, act: RoomActs.Cheer);
                    Stand(r.Spot(RoomSpot.Machine).Stand + new Vector2(1.5f, -2.6f), -25f, 10f);
                }, 1.4f));

            LineMock.Register("v5.rooms_12_dossier", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(Dossier()); MeetingProjector.MockDeckIndex = 0; })
                .Do(0.8f, () => MeetingUi.I?.OpenProjector(), true)
                .Do(2.4f, () => MeetingProjector.MockDeckIndex = 1, 0.8f)
                .Do(3.6f, () => MeetingProjector.MockDeckIndex = 2, 0.8f));

            // ---------------------------------------------------------------- Ortak Salon (Nöbet Panosu)

            LineMock.Register("v5.hall_1_overview", () => new LineMockScenario()
                .Do(0f, () => { Reset(); LineWorldDriver.MockShowSelf = true; RoomsPresenter.MockThirdPerson = true; Show(Board(LinePhase.TaskPlay, new[] { 1, 3 })); })
                .Do(1.0f, () =>
                {
                    var r = Hall; if (r == null) return;
                    var s = State(r, 0, false);
                    Carry(s, RoomItem.FirstBall, 4);
                    Mock(s);
                    var b = r.Spot(RoomSpot.Board);
                    Pose(0, b.Stand + new Vector2(-0.4f, 0f), 0f, 4f, act: RoomActs.Write, target: 0);
                    Pose(1, r.Spot(RoomSpot.Coffee).Stand, 0f, 10f, act: RoomActs.Brew, say: LineBot.SayCoffee);
                    Pose(2, r.Spot(RoomSpot.Foosball).Stand, 0f, 30f, act: RoomActs.Use);
                    Pose(3, b.Stand + new Vector2(1.6f, -1.2f), -30f, 2f, say: LineBot.SayWhoStays);
                    Pose(4, r.Spot(RoomSpot.Hoop).Stand, 90f, -8f, carry: RoomItem.FirstBall);
                    Overview(new Vector2(-8.2f, -6.2f), 2.8f, new Vector2(1.5f, 2.5f), 0.9f, 66f);
                }, 1.4f)
                .Do(3.0f, () => Overview(new Vector2(7.8f, -6.2f), 2.8f, new Vector2(-1.0f, 3.0f), 0.9f, 66f), true));

            LineMock.Register("v5.hall_2_board", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(Board(LinePhase.TaskPlay, new[] { 1, 3 })); })
                .Do(1.0f, () =>
                {
                    var r = Hall; if (r == null) return;
                    Mock(State(r, 0, false));
                    var b = r.Spot(RoomSpot.Board);
                    Pose(1, b.Stand + new Vector2(1.3f, -0.2f), -10f, 8f, say: LineBot.SayWriteName);
                    Pose(3, b.Stand + new Vector2(-1.5f, -0.6f), 20f, 6f);
                    Pose(2, b.Stand + new Vector2(2.6f, -2.2f), -40f, 4f, RoomSync.FlagMoving);
                    Stand(b.Stand + new Vector2(0.1f, -0.35f), 0f, 4f);
                    Aim(r.BoardCellWorld(2));
                }, 1.2f));

            LineMock.Register("v5.hall_3_erase", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(Board(LinePhase.TaskPlay, new[] { 1, 3, 0 })); })
                .Do(1.0f, () =>
                {
                    var r = Hall; if (r == null) return;
                    Mock(State(r, 0, false));
                    var b = r.Spot(RoomSpot.Board);
                    Pose(4, b.Stand + new Vector2(3.4f, -3.2f), 200f, 4f, RoomSync.FlagMoving);
                    Stand(b.Stand + new Vector2(0.1f, -0.35f), 0f, 4f);
                    Aim(r.BoardCellWorld(1));
                    RoomHud.MockHold = 0.5f; RoomHud.MockHoldAct = RoomActs.Erase;
                }, 1.2f));

            LineMock.Register("v5.hall_4_seen", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(Board(LinePhase.TaskPlay, new[] { 1, 3 })); })
                .Do(1.0f, () =>
                {
                    var r = Hall; if (r == null) return;
                    Mock(State(r, 0, false));
                    var b = r.Spot(RoomSpot.Board);
                    Pose(2, b.Stand + new Vector2(-0.7f, 0f), 0f, 4f, act: RoomActs.Erase, target: 1);
                    Pose(1, r.Spot(RoomSpot.Coffee).Stand, 0f, 10f, act: RoomActs.Brew);
                    Stand(b.Stand + new Vector2(-2.6f, -3.4f), 30f, -4f);
                    Aim(r.World(b.Stand + new Vector2(-0.7f, 0f), 1.4f));
                }, 0.9f)
                .Do(2.6f, () =>
                {
                    var v = Board(LinePhase.TaskPlay, new[] { 3 });
                    v.Task.Board.Seen.Add(new LineEraseView { Eraser = 2, Victim = 1, Time = LineMock.Now, Source = LineWitness.Direct });
                    Show(v);
                    LineClient.I.ApplyEvents(new List<LineEvent> { new LineEvent { Type = LineEventType.EraseSeen, Actor = 2, Target = 1, A = LineWitness.Direct, Audience = LineAudience.Player, AudiencePlayer = 0 } });
                    Pose(2, Hall.Spot(RoomSpot.Board).Stand + new Vector2(-0.7f, -0.6f), 180f, 4f, RoomSync.FlagMoving, say: LineBot.SayNotMe);
                }, 0.9f));

            LineMock.Register("v5.hall_5_lock", () => new LineMockScenario()
                .Do(0f, () => { Reset(); var v = Board(LinePhase.TaskPlay, new[] { 3, 0 }, 3); v.Task.Board.Locked = true; v.Task.Board.LockAt = LineMock.Now - 0.4; Show(v); })
                .Do(1.0f, () =>
                {
                    var r = Hall; if (r == null) return;
                    Mock(State(r, 0, false));
                    var b = r.Spot(RoomSpot.Board);
                    Pose(1, b.Stand + new Vector2(1.4f, -0.8f), -20f, 4f, say: LineBot.SayNameGone);
                    Pose(4, b.Stand + new Vector2(-1.6f, -1.0f), 20f, 4f);
                    Stand(b.Stand + new Vector2(0.2f, -1.7f), 0f, 0f);
                    Aim(r.World(new Vector3(0.15f, 1.55f, 6.9f)));
                }, 0.9f));

            LineMock.Register("v5.hall_6_reveal", () => new LineMockScenario()
                .Do(0f, () =>
                {
                    Reset();
                    var v = Board(LinePhase.TaskReveal, new[] { 3, 0 }, 3);
                    v.Task.Board.Locked = true;
                    v.Task.Roster.AddRange(new[] { 3, 0 });
                    v.Task.Board.Seen.Add(new LineEraseView { Eraser = 2, Victim = 1, Time = LineMock.Now - 30, Source = LineWitness.Direct });
                    Show(v);
                })
                .Do(1.0f, () =>
                {
                    var r = Hall; if (r == null) return;
                    Mock(State(r, 0, false));
                    var b = r.Spot(RoomSpot.Board);
                    Pose(3, b.Stand + new Vector2(1.0f, -0.8f), 180f, 4f);
                    Pose(2, b.Stand + new Vector2(-1.4f, -1.4f), 160f, 4f, act: RoomActs.Cheer);
                    Stand(b.Stand + new Vector2(0f, -3.2f), 0f, -2f);
                }, 1.4f));

            // ---------------------------------------------------------------- English samples

            LineMock.Register("v5.rooms_en_1", () => new LineMockScenario()
                .Do(0f, () => { Loc.Load("en"); if (UIRoot.I != null) UIRoot.I.Rebuild(); })
                .Do(0.3f, () => { Reset(); var v = Count(LinePhase.TaskPlay, 3, 2); LineMock.SetNames(v, true); Show(v); })
                .Do(1.2f, () =>
                {
                    var r = Vault; if (r == null) return;
                    var s = State(r, Bundles, true);
                    Carry(s, 2, 0);
                    Mock(s);
                    Pose(1, r.Spot(RoomSpot.Machine).Stand, 0f, 18f, say: LineBot.SayCounting);
                    Stand(new Vector2(3.5f, -0.6f), 215f, 18f);
                    RoomHud.MockHold = 0.4f; RoomHud.MockHoldAct = RoomActs.Pocket;
                }, 1.2f)
                .Do(3.0f, () =>
                {
                    var r = Vault; if (r == null) return;
                    RoomHud.MockHold = -1f;
                    var s = State(r, Bundles, true);
                    Carry(s, 5, 1);
                    Mock(s);
                    Pose(1, new Vector2(-3.7f, 2.4f), 180f, 40f, act: RoomActs.Pocket, target: 5, carry: 5);
                    Stand(r.Spot(RoomSpot.Monitor).Stand + new Vector2(-0.25f, 0f), 90f, 20f);
                    Aim(r.World(r.MonitorPos));
                    var v = Count(LinePhase.TaskPlay, 3, 2);
                    LineMock.SetNames(v, true);
                    v.Task.Count.Seen.Add(new LineSeenView { Thief = 1, Times = 1, Monitor = 1 });
                    Show(v);
                    Seen(1, LineWitness.Monitor);
                }, 1.0f));

            LineMock.Register("v5.rooms_en_2", () => new LineMockScenario()
                .Do(0f, () => { Loc.Load("en"); if (UIRoot.I != null) UIRoot.I.Rebuild(); })
                .Do(0.3f, () => { Reset(); var v = Board(LinePhase.TaskPlay, new[] { 1, 3, 0 }); LineMock.SetNames(v, true); Show(v); })
                .Do(1.2f, () =>
                {
                    var r = Hall; if (r == null) return;
                    Mock(State(r, 0, false));
                    var b = r.Spot(RoomSpot.Board);
                    Pose(1, b.Stand + new Vector2(1.3f, -0.4f), -10f, 8f, say: LineBot.SayWhoStays);
                    Stand(b.Stand + new Vector2(0.1f, -0.35f), 0f, 4f);
                    Aim(r.BoardCellWorld(1));
                    RoomHud.MockHold = 0.5f; RoomHud.MockHoldAct = RoomActs.Erase;
                }, 1.2f)
                .Do(3.0f, () =>
                {
                    RoomHud.MockHold = -1f;
                    var v = Board(LinePhase.TaskPlay, new[] { 3, 0 }, 3);
                    LineMock.SetNames(v, true);
                    v.Task.Board.Locked = true; v.Task.Board.LockAt = LineMock.Now - 0.3;
                    v.Task.Board.Seen.Add(new LineEraseView { Eraser = 2, Victim = 1, Time = LineMock.Now, Source = LineWitness.Direct });
                    Show(v);
                    LineClient.I.ApplyEvents(new List<LineEvent> { new LineEvent { Type = LineEventType.EraseSeen, Actor = 2, Target = 1, A = LineWitness.Direct, Audience = LineAudience.Player, AudiencePlayer = 0 } });
                    var r = Hall; if (r != null) { Stand(r.Spot(RoomSpot.Board).Stand + new Vector2(0.2f, -1.7f), 0f, 0f); Aim(r.World(new Vector3(0.15f, 1.55f, 6.9f))); }
                }, 0.9f));
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>A trio room: 1.5 × the week's 8 bills.</summary>
        const int Bundles = 12;

        static RoomsPresenter World => RoomsPresenter.Instance;
        static SharedRoom Vault => SharedRooms.Get(0);
        static SharedRoom Hall => SharedRooms.Get(SharedRooms.HallKey);

        static void Reset()
        {
            RoomsPresenter.ForceLookInput = true;
            RoomsPresenter.MockThirdPerson = false;
            LineWorldDriver.MockSpeech = null;
            LineWorldDriver.MockShowSelf = false;
            RoomHud.MockHold = -1f;
            RoomHud.MockHoldAct = 0;
            RoomHud.MockNoIntro = true;
            MeetingProjector.MockDeckIndex = -1;
            RoomSync.Clear();
            if (World != null) { World.ClearCutscenePose(); World.SetPovMode(PovMode.Office); }
            // (the hall's lights on again: RoomsMock.Blackout.cs)
            if (Hall != null) Hall.ClearDark();
            if (World != null && World.Lighting != null) World.Lighting.SetBlackout(0f);
        }

        /// <summary>A room's state as the host starts it: the bundles on the vault's shelves, the balls in the basket, the duck,
        /// the chairs at home.</summary>
        static RoomState State(SharedRoom r, int bundles, bool open)
        {
            var s = new RoomState { Key = r.Key, VaultOpen = open };
            for (int i = 0; i < bundles && i < r.BundleHome.Count; i++)
                s.Items.Add(new RoomItem { Id = (byte)i, Kind = RoomItem.KindBundle, State = RoomItem.Home, Pos = r.BundleHome[i] });
            for (int i = 0; i < RoomItem.Balls; i++)
                s.Items.Add(new RoomItem { Id = (byte)(RoomItem.FirstBall + i), Kind = RoomItem.KindBall, State = RoomItem.Home, Pos = r.BallHome });
            s.Items.Add(new RoomItem { Id = RoomItem.Duck, Kind = RoomItem.KindDuck, State = RoomItem.Home, Pos = r.DuckHome, Yaw = 200f });
            s.Chairs = new RoomChair[r.ChairHome.Count];
            for (int i = 0; i < r.ChairHome.Count; i++) s.Chairs[i] = new RoomChair { Pos = new Vector2(r.ChairHome[i].x, r.ChairHome[i].y), Yaw = r.ChairHome[i].z };
            return s;
        }

        static void Carry(RoomState s, int id, int slot)
        {
            var it = s.Item(id);
            if (it == null) return;
            it.State = RoomItem.Carried;
            it.Carrier = (sbyte)slot;
        }

        static void Free(RoomState s, int id, Vector3 at, float tilt = 0f)
        {
            var it = s.Item(id);
            if (it == null) return;
            it.State = RoomItem.Free;
            it.Pos = at;
            it.Tilt = tilt;
        }

        static void Mock(RoomState s) { RoomSync.SetMockState(s); }

        static void Pose(int slot, Vector2 at, float yaw, float pitch, byte flags = 0, byte act = 0, int target = 0, int carry = -1, int say = -1)
        {
            RoomSync.SetMock(slot, new RoomPose { X = at.x, Z = at.y, Yaw = yaw, Pitch = pitch, Flags = flags, Say = (sbyte)say, Act = act, ActTarget = (byte)target, Carry = (sbyte)carry });
        }

        static void Stand(Vector2 at, float yaw, float pitch) { if (World != null) World.StandShared(at, yaw, pitch); }

        static void Aim(Vector3 world) { if (World != null) World.AimAt(world); }

        /// <summary>A view from above a corner (room-local eye and aim).</summary>
        static void Overview(Vector2 eye, float eyeY, Vector2 aim, float aimY, float fov)
        {
            var r = World != null ? World.Shared : null;
            if (r == null) return;
            Vector3 pos = r.World(eye, eyeY), at = r.World(aim, aimY);
            World.SetCutscenePose(pos, Quaternion.LookRotation(at - pos, Vector3.up), fov);
            World.SetPovMode(PovMode.Cutscene);
        }

        /// <summary>The private notice: I saw <paramref name="thief"/> pocket a bill (directly or on the monitor).</summary>
        static void Seen(int thief, int source)
        {
            LineClient.I.ApplyEvents(new List<LineEvent> { new LineEvent { Type = LineEventType.CountSeen, Actor = thief, A = 1, B = source, Audience = LineAudience.Player, AudiencePlayer = 0 } });
        }

        /// <summary>Kasa Sayımı v2, task 2: me (Mavi), Sarı and Pembe in one room (12 bundles); <paramref name="machine"/> in the
        /// machine still counting (fed by Sarı), <paramref name="counted"/> counted.</summary>
        static LineView Count(LinePhase phase, int machine, int counted, int pocketed = 0, int roomBonus = -1)
        {
            var v = LineMock.BaseView(phase, 4, 0, phase == LinePhase.TaskPlay ? 64 : 6);
            v.TaskNumber = 1;
            v.Stakes.CountBills = 8;
            var group = new List<int> { 0, 1, 2 };
            v.Mine.Group = group;
            var c = LineMock.Config();
            var t = new LineTaskView
            {
                Kind = TaskKind.CashCount, Number = 1, Family = TaskFamily.Pair, PlayEndTime = v.PhaseEndTime, Group = new List<int>(group),
                Submitted = false, MyChoice = pocketed > 0 ? 1 : 0, Revealed = phase != LinePhase.TaskPlay,
            };
            var cv = new LineCountView
            {
                RoomBundles = Bundles, Counted = counted, Fed = counted + machine, Bonus = c.CountBonus, PocketPay = 1, PocketMax = 3, PocketPerBundle = 1,
                MachineQueue = c.CountMachineQueue, MachineSeconds = c.CountMachineSeconds, PocketHold = c.CountPocketHold, Pocketed = pocketed, RoomBonus = roomBonus,
                Sealed = counted >= Bundles,
            };
            // counted first (from the top of the list), then the queue, then the rest in the pool (as the shelves empty)
            for (int i = 0; i < Bundles; i++)
            {
                var b = new LineBundleView { Id = i };
                int k = Bundles - 1 - i;
                if (k < counted) { b.State = LineBundle.Counted; b.FedBy = k % 2 == 0 ? 0 : 1; b.FedAt = LineMock.Now - 40 + k; b.DoneAt = b.FedAt + 2; }
                else if (k < counted + machine) { b.State = LineBundle.Machine; b.FedBy = 1; b.FedAt = LineMock.Now - 1; b.DoneAt = LineMock.Now + 600; }
                cv.Bundles.Add(b);
            }
            for (int i = 0; i < pocketed; i++) cv.MyPockets.Add(i);
            if (t.Revealed)
            {
                t.MyPayout = (roomBonus > 0 ? roomBonus : 0) + pocketed;
                t.Choices.Add(new LineChoiceView { TaskNumber = 1, Task = TaskKind.CashCount, Player = 0, Choice = t.MyChoice, Payout = t.MyPayout });
            }
            t.Count = cv;
            v.Task = t;
            return v;
        }

        /// <summary>Nöbet Panosu, task 3: five of us in the hall, <paramref name="needed"/> volunteers needed, the names on the board.</summary>
        static LineView Board(LinePhase phase, int[] names, int needed = 2)
        {
            var v = LineMock.BaseView(phase, 5, 0, phase == LinePhase.TaskPlay ? 34 : 6);
            v.TaskNumber = 2;
            var c = LineMock.Config();
            var all = new List<int>();
            foreach (var p in v.Players) all.Add(p.Id);
            var t = new LineTaskView
            {
                Kind = TaskKind.WeekendShift, Number = 2, Family = TaskFamily.All, PlayEndTime = v.PhaseEndTime, Group = all, Needed = needed,
                Revealed = phase != LinePhase.TaskPlay,
            };
            var b = new LineBoardView
            {
                Needed = needed, LockAt = v.PhaseEndTime - c.BoardLockSeconds, EraseMax = c.ShiftEraseMax, WriteHold = c.BoardWriteHold, EraseHold = c.BoardEraseHold,
                ErasesLeft = c.ShiftEraseMax,
            };
            b.Names.AddRange(names);
            t.Board = b;
            v.Task = t;
            return v;
        }

        /// <summary>The meeting after Kasa Sayımı: the pooled total ("Kasalardan toplam 3 prim eksik") and a vote coming.</summary>
        static LineView Dossier()
        {
            var v = LineMock.BaseView(LinePhase.MeetingDossier, 4, 0, 12);
            v.Meeting = new LineMeetingView { Index = 0, VoteableCount = -1 };
            v.Meeting.FailedTasks.Add(TaskKind.CashCount);
            v.Meeting.Dossier.Add(new LineDossierEntry { Kind = DossierKind.BonusTakers, Task = TaskKind.ClientBonus, N1 = 0 });
            v.Meeting.Dossier.Add(new LineDossierEntry { Kind = DossierKind.TaskFailed, Task = TaskKind.CashCount, N1 = 1 });
            v.Meeting.Dossier.Add(new LineDossierEntry { Kind = DossierKind.CountMissing, Task = TaskKind.CashCount, N1 = 3 });
            v.Stakes.CountBills = 8;
            return v;
        }

        static void Show(LineView v)
        {
            LineMock.SyncMessageSeq(v);
            LineClient.I.ApplyView(v);
        }
    }
}
