using System.Collections.Generic;
using BirimizKovulacak.Core;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Shared rooms (docs/V6_SHARED_ROOMS.md) for the UI mock (<c>-uimock "v5.rooms*"</c>): the room with both characters
    /// (an overview from the corner), my counter while counting (the panel and the prompt), pocketing with the hold
    /// ring, my partner seen pocketing in my view (the hand going to the pocket), the witness notice, the room's intro
    /// card, the reveal card, and the meeting dossier's pooled line on the projector; an English sample.
    /// </summary>
    public static class RoomsMockScenarios
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Register()
        {
            LineMock.Register("v5.rooms_1_overview", () => new LineMockScenario()
                .Do(0f, () => { Reset(); LineWorldDriver.MockShowSelf = true; Partner(Station(1), 180f, 36f, 0); Self(Station(0), 0f, 40f, 0); Show(Count(LinePhase.TaskPlay, 3, 1, 0, false, 2, false)); })
                .Do(1.4f, () => Overview(), true)
                .Do(2.8f, () => { Partner(Station(1) + new Vector2(0.5f, 1.4f), -20f, 6f, RoomSync.FlagMoving); Self(Station(0), 175f, 6f, 0); }, true));

            LineMock.Register("v5.rooms_2_station", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Partner(Station(1), 180f, 36f, 0); Show(Count(LinePhase.TaskPlay, 3, 1, 0, false, 2, false)); })
                .Do(1.2f, () => { Stand(Station(0), 0f, 40f); AimAtTray(); }, true)
                .Do(2.8f, () => { Show(Count(LinePhase.TaskPlay, 0, 4, 0, false, 1, false)); AimAtEnvelope(); }, true)
                .Do(4.4f, () => { Show(Count(LinePhase.TaskPlay, 0, 4, 0, true, 1, false)); AimAtEnvelope(); }, true));

            LineMock.Register("v5.rooms_3_pocket", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Partner(Station(1), 180f, 36f, 0); Show(Count(LinePhase.TaskPlay, 3, 0, 1, false, 2, false)); })
                .Do(1.2f, () => { Stand(Station(0), 0f, 40f); AimAtTray(); CountHud.MockHold = 0.62f; }, true));

            LineMock.Register("v5.rooms_4_partner_seen", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Partner(Station(1), 180f, 38f, RoomSync.FlagHold); Show(Count(LinePhase.TaskPlay, 2, 2, 0, false, 2, false)); })
                .Do(1.3f, () => { Stand(Station(0) + new Vector2(0f, -0.3f), 0f, 10f); AimAtPartner(); }, 0.9f)
                .Do(3.0f, () => { }, true));

            LineMock.Register("v5.rooms_5_witness", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Partner(Station(1), 180f, 38f, RoomSync.FlagHold); Show(Count(LinePhase.TaskPlay, 2, 2, 0, false, 1, false)); })
                .Do(1.3f, () => { Stand(Station(0) + new Vector2(0f, -0.3f), 0f, 10f); AimAtPartner(); })
                .Do(2.0f, () =>
                {
                    var v = Count(LinePhase.TaskPlay, 2, 2, 0, false, 1, false);
                    v.Task.Count.Seen.Add(new LineSeenView { Thief = 1, Times = 1 });
                    Show(v);
                    LineClient.I.ApplyEvents(new List<LineEvent> { new LineEvent { Type = LineEventType.CountSeen, Actor = 1, Target = 0, A = 1, Audience = LineAudience.Player, AudiencePlayer = 0 } });
                    Partner(Station(1), 180f, 38f, 0);
                }, true));

            LineMock.Register("v5.rooms_6_intro", () => new LineMockScenario()
                .Do(0f, () => { Reset(); CountHud.MockNoIntro = false; Partner(Station(1) + new Vector2(0.6f, 1.2f), -30f, 6f, RoomSync.FlagMoving); Show(Count(LinePhase.TaskPlay, 4, 0, 0, false, 4, false, 2)); })
                .Do(1.2f, () => { Stand(new Vector2(1.1f, -1.6f), -25f, 6f); }, 1.4f));

            LineMock.Register("v5.rooms_7_reveal", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Partner(Station(1), 0f, 8f, 0); var v = Count(LinePhase.TaskReveal, 0, 3, 1, true, 0, true, 2, 2); v.Task.Count.Seen.Add(new LineSeenView { Thief = 1, Times = 1 }); Show(v); })
                .Do(1.2f, () => Stand(Station(0), 180f, 8f), 1.4f));

            LineMock.Register("v5.rooms_8_dossier", () => new LineMockScenario()
                .Do(0f, () => { Reset(); Show(Dossier()); MeetingProjector.MockDeckIndex = 0; })
                .Do(0.8f, () => MeetingUi.I?.OpenProjector(), true)
                .Do(2.4f, () => MeetingProjector.MockDeckIndex = 1, 0.8f)
                .Do(3.6f, () => MeetingProjector.MockDeckIndex = 2, 0.8f)
                .Do(4.8f, () => MeetingProjector.MockDeckIndex = 3, 0.8f));

            LineMock.Register("v5.rooms_9_en", () => new LineMockScenario()
                .Do(0f, () => { Loc.Load("en"); if (UIRoot.I != null) UIRoot.I.Rebuild(); })
                .Do(0.3f, () => { Reset(); Partner(Station(1), 180f, 38f, RoomSync.FlagHold); var v = Count(LinePhase.TaskPlay, 2, 2, 0, false, 1, false); LineMock.SetNames(v, true); Show(v); })
                .Do(1.4f, () => { Stand(Station(0), 0f, 40f); AimAtTray(); CountHud.MockHold = 0.4f; }, true)
                .Do(3.0f, () =>
                {
                    CountHud.MockHold = -1f;
                    var v = Count(LinePhase.TaskReveal, 0, 4, 0, true, 0, true, 2, 2);
                    LineMock.SetNames(v, true);
                    v.Task.Count.Seen.Add(new LineSeenView { Thief = 1, Times = 1 });
                    Show(v);
                }, true));
        }

        // ------------------------------------------------------------------ helpers

        static RoomsPresenter World => RoomsPresenter.Instance;

        static void Reset()
        {
            RoomsPresenter.ForceLookInput = true;
            LineWorldDriver.MockSpeech = null;
            LineWorldDriver.MockShowSelf = false;
            CountHud.MockHold = -1f;
            CountHud.MockNoIntro = true;
            MeetingProjector.MockDeckIndex = -1;
            RoomSync.Clear();
            if (World != null) { World.ClearCutscenePose(); World.SetPovMode(PovMode.Office); }
        }

        static CountRoom Room => World != null ? World.Shared : null;

        /// <summary>The stand spot of a station (room-local; the rooms all share one layout).</summary>
        static Vector2 Station(int i)
        {
            var r = Room ?? CountRooms.Get(0);
            return r != null && i < r.Stations.Count ? r.Stations[i].Stand : Vector2.zero;
        }

        static void Partner(Vector2 at, float yaw, float pitch, byte flags)
        {
            RoomSync.SetMock(1, new RoomPose { X = at.x, Z = at.y, Yaw = yaw, Pitch = pitch, Flags = flags, Say = (sbyte)((flags & RoomSync.FlagMoving) != 0 ? LineBot.SayCounting : -1) });
        }

        static void Self(Vector2 at, float yaw, float pitch, byte flags)
        {
            RoomSync.SetMock(0, new RoomPose { X = at.x, Z = at.y, Yaw = yaw, Pitch = pitch, Flags = flags, Say = -1 });
        }

        static void Stand(Vector2 at, float yaw, float pitch) { if (World != null) World.StandShared(at, yaw, pitch); }

        static void AimAtTray() { if (Room != null && World != null) World.AimAt(Room.Stations[0].Tray.position + Vector3.up * 0.03f); }
        static void AimAtEnvelope() { if (Room != null && World != null) World.AimAt(Room.Stations[0].Envelope.position); }
        static void AimAtPartner() { if (Room != null && World != null) World.AimAt(Room.World(Station(1), 1.15f)); }

        static void Overview()
        {
            var r = Room;
            if (r == null || World == null) return;
            Vector3 pos = r.World(new Vector2(1.95f, -0.15f), 2.45f);
            Vector3 aim = r.World(new Vector2(-0.4f, 0.1f), 0.85f);
            World.SetCutscenePose(pos, Quaternion.LookRotation(aim - pos, Vector3.up), 62f);
            World.SetPovMode(PovMode.Cutscene);
        }

        /// <summary>Kasa Sayımı, task 2, me (Mavi) and Sarı in one room (8 bills, 4 each).</summary>
        static LineView Count(LinePhase phase, int tray, int counted, int pocketed, bool sealedMe, int partnerTray, bool partnerSealed, int bonus = 2, int roomBonus = -1)
        {
            var v = LineMock.BaseView(phase, 4, 0, phase == LinePhase.TaskPlay ? 34 : 6);
            v.TaskNumber = 1;
            v.Stakes.CountBills = 8;
            v.Mine.Group = new List<int> { 0, 1 };
            v.Mine.Prim = 9;
            var t = new LineTaskView
            {
                Kind = TaskKind.CashCount, Number = 1, Family = TaskFamily.Pair, PlayEndTime = v.PhaseEndTime, Group = new List<int> { 0, 1 },
                Submitted = sealedMe, MyChoice = pocketed > 0 ? 1 : 0, Revealed = phase != LinePhase.TaskPlay,
            };
            t.Count = new LineCountView
            {
                RoomBills = 8, StationBills = 4, Tray = tray, Counted = counted, Pocketed = pocketed, Sealed = sealedMe, Bonus = bonus, PocketPay = 1, PocketMax = 3,
                RoomBonus = roomBonus,
            };
            t.Count.Stations.Add(new LineStationView { Player = 0, Tray = tray, Sealed = sealedMe, Counted = counted, Pocketed = pocketed });
            t.Count.Stations.Add(new LineStationView { Player = 1, Tray = partnerTray, Sealed = partnerSealed });
            if (t.Revealed)
            {
                t.MyPayout = (roomBonus > 0 ? roomBonus : 0) + pocketed;
                t.Choices.Add(new LineChoiceView { TaskNumber = 1, Task = TaskKind.CashCount, Player = 0, Choice = t.MyChoice, Payout = t.MyPayout });
            }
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
