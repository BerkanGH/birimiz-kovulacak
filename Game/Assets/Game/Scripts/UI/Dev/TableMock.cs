using BirimizKovulacak.Core;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Card table mocks (docs/V6_CARD_TABLE.md), <c>-uimock "v5.table*"</c>: the hand at each task (pair, trio, shift) with
    /// the task card announced big and then docked, a played card and the colleagues' face-down cards on the table, the
    /// partner's card turning over at the reveal (the other groups' cards taken away unturned), the people menu (call,
    /// prim with its confirmation, text), an incoming call and a call with the handsets at the ear, the red Dosya cards
    /// with their confirmations and the card about a file on me, the Kayıt card during a call and the leak card in the
    /// meeting, the crisis calls at the table with the line board on the projector, the how-to pages and English samples.
    /// Me = seat 0; seats 2+ are bots (LineMock.BaseView).
    /// </summary>
    public static class TableMockScenarios
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Register()
        {
            // ---- the hand at each task (the card is announced big, then docks on the left)
            LineMock.Register("v5.table_hand_pair", () => new LineMockScenario()
                .Do(0f, () => { Start(); Show(Play(TaskKind.ClientBonus, 0, 4, new[] { 0, 1 }, false, 0, new[] { 2 })); Aim(0f, 18f); }, 1.0f)
                .Do(2.0f, () => { MeetingUi.I?.Hand.Select(1); }, 2.6f)
                .Do(5.4f, () => { Show(Play(TaskKind.ClientBonus, 0, 4, new[] { 0, 1 }, true, 1, new[] { 1, 2 })); Aim(0f, 26f); }, 1.4f));
            LineMock.Register("v5.table_hand_trio", () => new LineMockScenario()
                .Do(0f, () => { Start(); Show(Play(TaskKind.PettyCash, 1, 5, new[] { 0, 3, 4 }, false, 0, new[] { 1, 4 })); Aim(0f, 18f); }, 1.0f)
                .Do(2.0f, () => { MeetingUi.I?.Hand.Select(0); }, 2.6f));
            LineMock.Register("v5.table_hand_shift", () => new LineMockScenario()
                .Do(0f, () => { Start(); Show(Play(TaskKind.WeekendShift, 2, 6, null, false, 0, new[] { 1, 3, 5 })); Aim(0f, 18f); }, 1.0f)
                .Do(2.0f, () => { MeetingUi.I?.Hand.Select(0); }, 2.6f));
            // ---- a played card (face down in front of me) and the colleagues' face-down cards, then the reveal
            LineMock.Register("v5.table_played", () => new LineMockScenario()
                .Do(0f, () => { Start(); TableTask.MockBig = false; Show(Play(TaskKind.ClientBonus, 0, 5, new[] { 0, 1 }, true, 0, new[] { 1, 2, 3, 4 })); Aim(0f, 30f); }, 4.2f)
                .Do(5.0f, () => { MeetingUi.I?.Hand.Back(); }, 0.8f));
            LineMock.Register("v5.table_flip", () => new LineMockScenario()
                .Do(0f, () => { Start(); Show(Play(TaskKind.ClientBonus, 0, 5, new[] { 0, 1 }, true, 0, new[] { 1, 2, 3, 4 })); Aim(0f, 30f); }, 0.8f)
                .Do(1.6f, () => { Show(Reveal(TaskKind.ClientBonus, 5, new[] { 0, 1 }, new[] { 0, 1 }, 0)); }, 0.25f)
                .Do(2.8f, () => { }, 1.6f));
            LineMock.Register("v5.table_flip_shift", () => new LineMockScenario()
                .Do(0f, () => { Start(); Show(Play(TaskKind.WeekendShift, 2, 6, null, true, 1, new[] { 1, 2, 3, 4, 5 })); Aim(0f, 30f); })
                .Do(1.2f, () => { Show(Reveal(TaskKind.WeekendShift, 6, null, new[] { 1, 0, 1, 0, 0, 1 }, 0)); }, 2.6f)
                .Do(4.6f, () => { MeetingUi.I?.OpenProjector(); }, 1.4f));
            // ---- the people menu: the colleague's name tag, the menu, the amounts, the question
            LineMock.Register("v5.table_people", () => new LineMockScenario()
                .Do(0f, () => { Start(); Show(Calm(LinePhase.Break, 4)); MeetingMockScenarios.AimAtSlot(1); }, 1.2f)
                .Do(1.8f, () => MeetingUi.I?.People.OpenFor(1), 0.8f)
                .Do(3.0f, () => MeetingUi.I?.People.MockMode(1, 0), 0.6f)
                .Do(4.0f, () => MeetingUi.I?.People.MockMode(2, 2), 0.6f)
                .Do(5.0f, () => { MeetingUi.I?.People.Close(); var v = Calm(LinePhase.Break, 4); v.Players[1].Candidate = true; CallOn(v, 2, 3); Show(v); MeetingMockScenarios.AimAtSlot(2); MeetingUi.I?.People.OpenFor(2); }, 0.9f));
            // ---- calls at the table: ringing, then talking (handsets at the ear for everyone; the line board on the projector)
            LineMock.Register("v5.table_call", () => new LineMockScenario()
                .Do(0f, () =>
                {
                    Start();
                    var v = Calm(LinePhase.Intro, 5);
                    v.Mine.Phone.Status = CallStatus.Ringing; v.Mine.Phone.Other = 1; v.Mine.Phone.RingUntil = LineMock.Now + 12;
                    v.LineBoard.Add(new LineBoardCall { CallId = 9, Caller = 1, Callee = 0, Status = CallStatus.Ringing, Start = LineMock.Now - 2 });
                    CallOn(v, 2, 3);
                    Show(v);
                    Aim(10f, 10f);
                }, 1.2f)
                .Do(2.0f, () =>
                {
                    var v = Calm(LinePhase.Intro, 5);
                    v.Mine.Phone.Status = CallStatus.Connected; v.Mine.Phone.Other = 1; v.Mine.Phone.CallId = 9; v.Mine.Phone.Since = LineMock.Now - 23;
                    v.LineBoard.Add(new LineBoardCall { CallId = 9, Caller = 1, Callee = 0, Status = CallStatus.Connected, Start = LineMock.Now - 23 });
                    CallOn(v, 2, 3);
                    Show(v);
                    Aim(14f, 8f);
                }, 1.6f)
                .Do(4.4f, () => MeetingUi.I?.OpenProjector(), 1.4f));
            // ---- Dosya: two red cards (one picked, its confirmations) and the grey card about a file on me
            LineMock.Register("v5.table_files", () => new LineMockScenario()
                .Do(0f, () => { Start(); Show(Files(LinePhase.Break)); Aim(0f, 14f); }, 1.2f)
                .Do(1.8f, () => { MeetingUi.I?.Hand.Select(0); }, 0.8f)
                .Do(3.0f, () => { MeetingUi.I?.Hand.Play(); }, 0.8f)
                .Do(4.2f, () => { MeetingUi.I?.Hand.Back(); MeetingUi.I?.Hand.Select(1); MeetingUi.I?.Hand.Shred(); }, 0.8f));
            // ---- the Kayıt card during a call; the leak card in the meeting
            LineMock.Register("v5.table_record", () => new LineMockScenario()
                .Do(0f, () =>
                {
                    Start();
                    var v = Calm(LinePhase.Break, 4);
                    v.Mine.Phone.Status = CallStatus.Connected; v.Mine.Phone.Other = 1; v.Mine.Phone.CallId = 9; v.Mine.Phone.Since = LineMock.Now - 31;
                    v.LineBoard.Add(new LineBoardCall { CallId = 9, Caller = 0, Callee = 1, Status = CallStatus.Connected, Start = LineMock.Now - 31 });
                    Show(v);
                    MeetingMockScenarios.AimAtSlot(1);
                    MeetingUi.I?.Hand.Select(0);
                }, 1.2f)
                .Do(2.0f, () =>
                {
                    MeetingUi.I?.Hand.Raise(false);
                    var v = MeetingMockScenarios.Discussion(5);
                    v.Mine.Files.Clear(); v.Files.Held = 0;
                    Show(v);
                    Aim(0f, 10f);
                    MeetingUi.I?.Hand.Select(0);
                }, 1.2f));
            // ---- the crisis calls at the table: two calls, the line board on the projector, the people menu
            LineMock.Register("v5.table_crisis", () => new LineMockScenario()
                .Do(0f, () =>
                {
                    Start();
                    var v = LineMock.BaseView(LinePhase.CrisisCalls, 6, 2, 50);
                    foreach (var p in v.Players) p.Blame = new[] { 3, 5, 6, 4, 2, 1 }[p.Id];
                    v.LineBoard.Clear();
                    CallOn(v, 1, 4);
                    CallOn(v, 2, 5);
                    LineMock.AddFile(v, LineMock.File(TaskKind.PettyCash, 0, 3));
                    Show(v);
                    Aim(0f, 8f);
                }, 1.4f)
                .Do(2.2f, () => MeetingUi.I?.OpenProjector(), 1.4f)
                .Do(4.0f, () => { MeetingUi.I?.CloseAll(); MeetingMockScenarios.AimAtSlot(3); MeetingUi.I?.People.OpenFor(3); }, 0.9f));
            // ---- the how-to pages written for the table
            LineMock.Register("v5.table_howto", () => new LineMockScenario()
                .Do(0f, () => HowToPlayScreen.OpenAt(1), true)
                .Do(0.6f, () => HowToPlayScreen.OpenAt(7), true));
            // ---- English samples
            LineMock.Register("v5.table_en", () => new LineMockScenario()
                .Do(0f, () => MeetingMockScenarios.English())
                .Do(0.3f, () => { Start(); var v = Play(TaskKind.PettyCash, 1, 4, new[] { 0, 1 }, false, 0, new[] { 2 }); LineMock.SetNames(v, true); Show(v); Aim(0f, 18f); }, 1.0f)
                .Do(2.0f, () => MeetingUi.I?.Hand.Select(1), 2.6f)
                .Do(5.0f, () => { var v = Files(LinePhase.Break); LineMock.SetNames(v, true); Show(v); MeetingMockScenarios.AimAtSlot(1); MeetingUi.I?.People.OpenFor(1); }, 0.9f)
                .Do(6.4f, () => HowToPlayScreen.OpenAt(1), true));
        }

        // ------------------------------------------------------------------ helpers

        static void Start()
        {
            MeetingMockScenarios.Reset();
            TableTask.MockBig = false;
            MeetingUi.NoAutoCamera = true;
            MeetingUi.I?.CloseAll();
        }

        static void Show(LineView v) { MeetingMockScenarios.Show(v); }
        static void Aim(float yaw, float pitch) { MeetingMockScenarios.Aim(yaw, pitch); }

        /// <summary>A call between two colleagues on the public line board.</summary>
        static void CallOn(LineView v, int a, int b)
        {
            v.LineBoard.Add(new LineBoardCall { CallId = 20 + a, Caller = a, Callee = b, Status = CallStatus.Connected, Start = LineMock.Now - 14 - a * 9 });
        }

        /// <summary>An office phase at the table with nothing going on (no call of mine, no task).</summary>
        static LineView Calm(LinePhase phase, int players)
        {
            var v = LineMock.BaseView(phase, players, 0, 30);
            v.LineBoard.Clear();
            return v;
        }

        /// <summary>Me (seat 0) in a task: <paramref name="group"/> for the pair / trio tasks (everyone for the shift),
        /// <paramref name="downs"/> = colleagues who have played face down.</summary>
        static LineView Play(TaskKind kind, int number, int players, int[] group, bool submitted, int myChoice, int[] downs)
        {
            var v = LineMock.BaseView(LinePhase.TaskPlay, players, number == 2 ? 1 : 0, 40);
            v.TaskNumber = number;
            var t = new LineTaskView { Kind = kind, Number = number, Family = LineTasks.Family(kind), PlayEndTime = LineMock.Now + 40, Submitted = submitted, MyChoice = myChoice };
            if (kind == TaskKind.WeekendShift) { for (int i = 0; i < players; i++) t.Group.Add(i); t.Needed = LineConfig.ShiftNeeded(players); }
            else t.Group.AddRange(group);
            v.Task = t;
            v.Players[0].Submitted = submitted;
            foreach (int d in downs) v.Players[d].Submitted = true;
            v.LineBoard.Clear();
            CallOn(v, players - 1 > 3 ? 3 : 2, players - 1);
            return v;
        }

        /// <summary>The reveal: <paramref name="choices"/> of my group (seat order of <paramref name="group"/>; the shift:
        /// everyone's by seat).</summary>
        static LineView Reveal(TaskKind kind, int players, int[] group, int[] choices, int myPayout)
        {
            var v = LineMock.BaseView(LinePhase.TaskReveal, players, kind == TaskKind.WeekendShift ? 1 : 0, 12);
            int number = kind == TaskKind.WeekendShift ? 2 : kind == TaskKind.PettyCash ? 1 : 0;
            v.TaskNumber = number;
            var t = new LineTaskView { Kind = kind, Number = number, Family = LineTasks.Family(kind), Revealed = true, Submitted = true, MyChoice = choices[0] };
            if (kind == TaskKind.WeekendShift) { group = new int[players]; for (int i = 0; i < players; i++) group[i] = i; t.Needed = LineConfig.ShiftNeeded(players); }
            t.Group.AddRange(group);
            for (int i = 0; i < group.Length; i++)
            {
                t.Choices.Add(new LineChoiceView { TaskNumber = number, Task = kind, Player = group[i], Choice = choices[i], Payout = group[i] == 0 ? myPayout : -1 });
                if (kind == TaskKind.WeekendShift && choices[i] == LineChoice.Volunteer) t.Roster.Add(group[i]);
            }
            t.MyPayout = myPayout;
            if (kind == TaskKind.ClientBonus) t.Takers = 2;
            v.Task = t;
            v.LineBoard.Clear();
            return v;
        }

        /// <summary>A break with two files in my hand (in my Client Bonus trio both colleagues took) and one on me (I took the
        /// cash alone; my cash partner holds it).</summary>
        static LineView Files(LinePhase phase)
        {
            var v = Calm(phase, 5);
            v.TaskNumber = 1;
            v.Task = LineMock.TaskView(TaskKind.PettyCash, 1, 5, true, 0, true);
            LineMock.AddFile(v, LineMock.File(TaskKind.ClientBonus, 0, 1));
            LineMock.AddFile(v, LineMock.File(TaskKind.ClientBonus, 0, 2));
            LineMock.AddFile(v, LineMock.File(TaskKind.PettyCash, 3, 0));
            v.Files.Held++; // (and one more, somewhere else: the public counter is anonymous)
            return v;
        }
    }
}
