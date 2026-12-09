using System.Collections;
using System.Collections.Generic;
using System.IO;
using BirimizKovulacak.Core;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Automated player for a network client (-bot): feeds its own view to the v5 <see cref="LineBot"/> and sends what it
    /// decides; its <see cref="LineBotTalker"/> (docs/V5_BOT_TALK.md) makes and answers calls, says its lines to the other
    /// end of the call (through the host), posts meeting chat lines and pays what it promised. Its talk log (who lied) is
    /// written to the match log when the results are public.
    /// </summary>
    public sealed class LineBotDriver : MonoBehaviour
    {
        LineBot _bot;
        LineBotTalker _talker;
        readonly BotTalkOutput _talk = new BotTalkOutput();
        readonly RoomAgent _body = new RoomAgent();
        readonly RoomAgentInput _input = new RoomAgentInput();
        readonly LineRoomSense _sense = new LineRoomSense();
        int _week = -1;
        float _next;

        void OnEnable() { BotSpeech.AskReceived += OnAsk; RoomSync.FxReceived += OnFx; }
        void OnDisable() { BotSpeech.AskReceived -= OnAsk; RoomSync.FxReceived -= OnFx; }
        void OnFx(RoomFx fx) { var lc = LineClient.I; if (_bot != null && lc != null) _body.Hear(fx, lc.MySlot, _bot.Policy); }
        void OnAsk(BotAsk a) { if (_talker != null) _talker.Hear(a); }

        void Update()
        {
            var lc = LineClient.I;
            var v = lc != null ? lc.View : null;
            if (v == null || lc.MySlot < 0) return;
            if (_week != v.WeekId || _bot == null)
            {
                _week = v.WeekId;
                var policy = LaunchArgs.Current.PolicyFor(lc.MySlot, false);
                int seed = LaunchArgs.Current.Seed * 131 + lc.MySlot * 7 + v.WeekId * 1009;
                _bot = new LineBot(lc.MySlot, seed, policy) { ThinkSeconds = HostLineController.BotThinkSeconds };
                // -calltest owns the calls of Intro and the crisis calls (it records and leaks one)
                _talker = new LineBotTalker(lc.MySlot, seed * 17 + 3, policy, _bot) { QuietCallPhases = LaunchArgs.Current.CallTest };
                MatchLog.Write("bottalk policy seat=" + lc.MySlot + " policy=" + policy + " week=" + v.WeekId);
            }
            Body(lc, v);
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;
            if (LaunchArgs.Current.CallTest && CallTest(lc, v)) return;
            LineAction a;
            try { a = _bot.Next(v, lc.Config, lc.Now); }
            catch (System.Exception e) { Debug.LogException(e); return; }
            if (a != null) lc.Send(a.Verb, a.Target, a.A, a.B, a.C, a.Text);
            Talk(lc, v);
        }

        /// <summary>Shared rooms: the bot's body (<see cref="RoomAgent"/>) walks, carries, holds and plays in the room; the
        /// room tells the bot what it carries, whether it stands at the machine / the board, and whether a roommate (directly
        /// or on the monitor) or the safe camera sees it — the same sight tests as the host's, on the poses this client gets.</summary>
        void Body(LineClient lc, LineView v)
        {
            var world = RoomsPresenter.Instance;
            var room = world != null ? world.Shared : null;
            if (!LineWorldDriver.SharedTask(v) || room == null || _bot == null)
            {
                RoomsPresenter.BotPose = null;
                if (_bot != null) _bot.SetRoomSense(null);
                return;
            }
            int me = lc.MySlot;
            var st = RoomSync.State;
            _input.Room = room;
            _input.State = st;
            _input.View = v;
            _input.Bot = _bot;
            _input.Slot = me;
            _input.Members.Clear();
            _input.Members.AddRange(v.Task.Group);
            if (!_input.Members.Contains(me)) _input.Members.Add(me);
            _input.PoseOf = id => { RoomPose p; if (id == me) return _body.Pose; return RoomSync.TryGet(id, out p) ? p : (RoomPose?)null; };
            _input.Command = (cmd, arg, point, yaw, pitch) => RoomSync.SendCommand(cmd, arg, point, yaw, pitch);
            _input.Now = lc.Now;
            _input.Dt = Time.deltaTime;
            bool turned = st != null && st.CameraTurned;
            bool watched = false, mateCarrying = false, mateAtVault = false;
            foreach (int id in v.Task.Group)
            {
                RoomPose p;
                if (id == me || !RoomSync.TryGet(id, out p)) continue;
                // direct sight (the monitor is the camera's business: see HostRooms.Watched)
                if (room.Sees(p.Pos, p.Yaw, p.Pitch, _body.Pose.Pos, lc.Config)) watched = true;
                var oc = st != null ? st.CarriedBy(id) : null;
                if (oc != null && oc.Kind == RoomItem.KindBundle && !RoomAgent.AtMachine(room, p)) mateCarrying = true;
                if (room.InVaultAlcove(p.Pos)) mateAtVault = true;
            }
            _input.Watched = watched;
            _input.OnCamera = room.CameraSees(_body.Pose.Pos, turned);
            _body.Tick(_input);
            var carried = st != null ? st.CarriedBy(me) : null;
            _sense.InRoom = true;
            _sense.Carrying = carried != null && carried.Kind == RoomItem.KindBundle ? carried.Id : -1;
            _sense.AtMachine = _sense.Carrying >= 0 && RoomAgent.AtMachine(room, _body.Pose);
            _sense.AtBoard = RoomAgent.AtBoard(room, _body.Pose);
            _sense.Watched = watched;
            _sense.OnCamera = _input.OnCamera;
            _sense.VaultOpen = st != null && st.VaultOpen;
            _sense.RoommateCarrying = mateCarrying;
            _sense.RoommateAtVault = mateAtVault;
            _sense.AtClient = _sense.AtTerminal = _sense.FileOpen = false;
            if (room.Kind == SharedRoom.KindClient) RoomAgent.OfferSense(room, st, me, _body.Pose, _input.Members, _input.PoseOf, lc.Config, _sense);
            RoomAgent.BlackoutSense(room, v.Task.Board != null ? v.Task.Board.Blackout : null, me, _body.Pose, _input.Members, _input.PoseOf, lc.Config, _body.HeardSnip, _sense);
            _bot.SetRoomSense(_sense);
            RoomsPresenter.BotPose = _body.Pose;
        }

        void Talk(LineClient lc, LineView v)
        {
            _talk.Clear();
            try { _talker.Tick(v, lc.Config, lc.Now, lc.Messages, _talk); }
            catch (System.Exception e) { Debug.LogException(e); return; }
            foreach (var x in _talk.Actions) lc.Send(x.Verb, x.Target, x.A, x.B, x.C, x.Text);
            foreach (var l in _talk.Lines) BotSpeech.SendLine(v.WeekId, l);
            foreach (var l in _talk.Shouts) BotSpeech.SendShout(v.WeekId, l);
            foreach (var q in _talk.Asks) BotSpeech.SendAsk(v.WeekId, q);
            foreach (var line in _talk.Log) MatchLog.Write(line);
        }

        // ---- -calltest: exercise calls, the recorder and leaks (the talker places no calls of its own in these phases).
        double _phaseKey = double.NaN;
        bool _called, _recordAsked, _hungUp, _leakAsked;

        /// <summary>
        /// Test hook for automated runs: in Intro and CrisisCalls the connected players pair up by seat order (1st calls
        /// 2nd, 3rd calls 4th, ...); callees answer at once (in those two phases); a caller records its first call and leaks
        /// it in meeting 1's discussion. Returns true when it sent something this tick.
        /// </summary>
        bool CallTest(LineClient lc, LineView v)
        {
            if (v.PhaseStartTime != _phaseKey) { _phaseKey = v.PhaseStartTime; _called = _hungUp = _leakAsked = false; }
            var m = v.Mine;
            var ph = m.Phone;
            double now = lc.Now, len = v.PhaseEndTime - v.PhaseStartTime, elapsed = now - v.PhaseStartTime;
            if (v.Phase == LinePhase.Intro || v.Phase == LinePhase.CrisisCalls)
            {
                // (the test's own calls are answered at once; in other phases the bot's talker answers after 1-3 rings)
                if (ph.Status == CallStatus.Ringing) { lc.Send(LineVerb.Answer); return true; }
                var order = new List<int>();
                foreach (var p in v.Players) if (p.Connected) order.Add(p.Id);
                order.Sort();
                int idx = order.IndexOf(lc.MySlot);
                bool caller = idx >= 0 && idx % 2 == 0 && idx + 1 < order.Count;
                if (!caller) return false;
                if (ph.Status == CallStatus.Idle && !_called && elapsed > 0.5) { _called = true; lc.Send(LineVerb.Call, order[idx + 1]); return true; }
                if (ph.Status == CallStatus.Connected)
                {
                    if (!_recordAsked && v.Features.RecordingsEnabled && m.RecorderUsesLeft > 0) { _recordAsked = true; lc.Send(LineVerb.Record); return true; }
                    if (!_hungUp && elapsed > len * 0.8) { _hungUp = true; lc.Send(LineVerb.HangUp); return true; }
                }
                return false;
            }
            if (v.Phase == LinePhase.MeetingDiscussion && v.Day == 0 && v.Features.LeakOpen && !_leakAsked)
                foreach (var r in m.Recorded)
                    if (!r.Leaked) { _leakAsked = true; lc.Send(LineVerb.Leak, a: r.CallId); return true; }
            return false;
        }
    }

    /// <summary>
    /// Saves screenshots at key moments of each match (automation: -screenshots). Office phases capture the office
    /// views a player sees: the desk, the computer on the task app, the phone panel (a call is usually running with
    /// -calltest), the cork board and a standing view; step 2: the task's object (the Petty Cash box while choosing and
    /// in its break, the Weekend Shift roster while choosing and at the reveal) and the drawer; meeting phases (step 3a)
    /// capture the meeting room: the seat view, the folder, the whiteboard zoom, the ballot paper and the ballot box;
    /// step 3b: the projector (dossier, votes, crisis, defence), the defender, the desk opening and its payout on the
    /// table, the results ceremony and the folder's full reveal.
    /// </summary>
    public sealed class LineScreenshotRecorder : MonoBehaviour
    {
        struct ShotSpec
        {
            public float Delay;
            public string Tag;
            public System.Action Setup;
            public ShotSpec(float delay, string tag, System.Action setup) { Delay = delay; Tag = tag; Setup = setup; }
        }

        void Start()
        {
            LineClient.I.PhaseChanged += (from, to) => StartCoroutine(Shot(to));
            LineClient.I.EventReceived += e =>
            {
                // shared rooms: the private notice of a pocket / an erase I saw
                if (e != null && e.Type == LineEventType.CountSeen && e.AudiencePlayer == LineClient.I.MySlot) StartCoroutine(Single(e.B == LineWitness.Monitor ? "count_seen_monitor" : "count_seen", 0.6f));
                if (e != null && e.Type == LineEventType.EraseSeen && e.AudiencePlayer == LineClient.I.MySlot) StartCoroutine(Single("board_seen", 0.6f));
            };
        }

        int _pocketShotKey = -1;

        /// <summary>Shared rooms: a roommate's secret act is in my view (the host forwards it only to those who see it):
        /// one shot of it per task.</summary>
        void Update()
        {
            var v = LineClient.I != null ? LineClient.I.View : null;
            if (!LineWorldDriver.SharedTask(v) || v.Phase != LinePhase.TaskPlay) return;
            int key = v.WeekId * 10 + v.Task.Number;
            if (_pocketShotKey == key) return;
            foreach (int id in v.Task.Group)
            {
                RoomPose p;
                if (id == LineClient.I.MySlot || !RoomSync.TryGet(id, out p) || !RoomActs.Secret(p.Act)) continue;
                _pocketShotKey = key;
                StartCoroutine(Single(p.Act == RoomActs.Pocket ? "count_partner_pocket" : "board_partner_erase", 0.5f));
                break;
            }
        }

        IEnumerator Single(string tag, float delay)
        {
            var v = LineClient.I.View;
            if (v == null) yield break;
            yield return new WaitForSecondsRealtime(delay);
            string dir = Path.GetFullPath(Path.Combine(MatchLog.Directory ?? Application.persistentDataPath, "shots"));
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, string.Format("slot{0}_w{1}_d{2}_{3}_t{4}_{5}.png", LineClient.I.MySlot, v.WeekId, v.Day, v.Phase, v.TaskNumber, tag));
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(file);
            MatchLog.Write("screenshot " + file);
        }

        static OfficeUi Office => OfficeUi.I;
        static RoomsPresenter World => RoomsPresenter.Instance;

        static void Desk(float yaw, float pitch)
        {
            if (Office != null) Office.CloseFocus();
            if (World != null) { World.SitDown(false); World.SetLook(yaw, pitch); }
        }

        static MeetingUi Meeting => MeetingUi.I;

        /// <summary>Meeting room: nothing held, looking around from the seat.</summary>
        static void Seat(float yaw, float pitch)
        {
            if (Meeting != null) Meeting.CloseAll();
            if (World != null) World.SetLook(yaw, pitch);
        }

        /// <summary>Meeting room: the ballot box with the papers dropped so far.</summary>
        static void BoxView()
        {
            if (Meeting != null) Meeting.CloseAll();
            var box = World != null && World.Meeting != null ? World.Meeting.BallotBox : null;
            if (box != null) World.AimAt(box.position + Vector3.up * 0.1f);
        }

        /// <summary>Meeting room: turned toward the projector from the seat (step 3b: every seat can turn to it).</summary>
        static void ProjectorFromSeat()
        {
            if (Meeting != null) Meeting.CloseAll();
            float y, p;
            if (World != null && World.TryGetProjectorLook(out y, out p)) World.SetLook(y, p);
        }

        /// <summary>Meeting room: the defender (on their feet, in the spotlight), or the table when I am the defender.</summary>
        static void DefenderView()
        {
            if (Meeting != null) Meeting.CloseAll();
            var v = LineClient.I != null ? LineClient.I.View : null;
            var room = World != null ? World.Meeting : null;
            int d = v != null && v.Final != null ? v.Final.Defender : -1;
            Vector3 head;
            if (room != null && d >= 0 && d != LineClient.I.MySlot && room.SeatHead(d, out head)) World.AimAt(head + Vector3.down * 0.2f);
            else World?.SetLook(0f, 8f);
        }

        /// <summary>The object that plays the task (step 2): its view, or the computer's task app for Client Bonus.</summary>
        static ShotSpec TaskObject(float delay, TaskKind kind)
        {
            if (kind == TaskKind.PettyCash) return new ShotSpec(delay, "cashbox", () => Office?.OpenObject(OfficeUi.Focus.CashBox));
            if (kind == TaskKind.WeekendShift) return new ShotSpec(delay, "roster", () => Office?.OpenObject(OfficeUi.Focus.Roster));
            return new ShotSpec(delay, "computer", () => Office?.OpenComputer(OfficeComputer.App.Task));
        }

        static ShotSpec[] Plan(LinePhase phase, LineView v)
        {
            var kind = v.Task != null ? v.Task.Kind : TaskKind.None;
            // shared rooms: what the player sees in the room (the -bot body walks, counts and turns by itself)
            if (kind == TaskKind.CashCount && phase == LinePhase.TaskPlay)
                return new[] { new ShotSpec(6f, "count_room", null), new ShotSpec(20f, "count_mid", null), new ShotSpec(34f, "count_room2", null), new ShotSpec(48f, "count_late", null) };
            if (kind == TaskKind.CashCount && phase == LinePhase.TaskReveal) return new[] { new ShotSpec(1.5f, "count_reveal", null) };
            if (kind == TaskKind.ClientOffer && v.Task.Offer != null && phase == LinePhase.TaskPlay)
                return new[] { new ShotSpec(6f, "offer_room", null), new ShotSpec(18f, "offer_mid", null), new ShotSpec(30f, "offer_room2", null), new ShotSpec(44f, "offer_late", null) };
            if (kind == TaskKind.ClientOffer && v.Task.Offer != null && phase == LinePhase.TaskReveal) return new[] { new ShotSpec(1.5f, "offer_reveal", null) };
            if (kind == TaskKind.WeekendShift && v.Task.Board != null && phase == LinePhase.TaskPlay)
                return new[] { new ShotSpec(6f, "hall", null), new ShotSpec(20f, "hall_board", null), new ShotSpec(34f, "hall2", null), new ShotSpec(46f, "hall_lock", null) };
            if (kind == TaskKind.WeekendShift && v.Task.Board != null && phase == LinePhase.TaskReveal) return new[] { new ShotSpec(1.5f, "board_reveal", null) };
            switch (phase)
            {
                case LinePhase.Intro:
                    return new[]
                    {
                        new ShotSpec(2.5f, "desk", () => Desk(0f, 15f)), new ShotSpec(9f, "phone", () => Office?.OpenPhone()),
                        new ShotSpec(15f, "drawer", () => Office?.OpenObject(OfficeUi.Focus.Drawer)),
                    };
                case LinePhase.TaskPlay:
                    return kind == TaskKind.ClientBonus
                        ? new[] { TaskObject(4f, kind), new ShotSpec(20f, "board", () => Office?.OpenBoard()) }
                        : new[] { TaskObject(4f, kind), new ShotSpec(14f, "computer", () => Office?.OpenComputer(OfficeComputer.App.Task)), new ShotSpec(24f, "board", () => Office?.OpenBoard()) };
                case LinePhase.TaskReveal:
                    return new[] { TaskObject(1.5f, kind) };
                case LinePhase.Break:
                    return new[]
                    {
                        kind == TaskKind.PettyCash ? TaskObject(3f, kind) : new ShotSpec(3f, "computer", () => Office?.OpenComputer(OfficeComputer.App.Task)),
                        new ShotSpec(12f, "standing", () => { Office?.CloseFocus(); World?.StandAt(new Vector2(-1.45f, -1.7f), 32f, 12f); }),
                        new ShotSpec(20f, "drawer", () => { World?.SitDown(false); Office?.OpenObject(OfficeUi.Focus.Drawer); }),
                    };
                case LinePhase.CrisisCalls:
                    return new[]
                    {
                        new ShotSpec(6f, "phone", () => Office?.OpenPhone()),
                        new ShotSpec(30f, "desk", () => Desk(24f, 22f)),
                        new ShotSpec(52f, "board", () => Office?.OpenBoard()),
                    };
                // v5 step 3a: the meeting room (seated look, the folder, the whiteboard, the ballot and the box); step 3b: the
                // projector (the dossier, the defence, the desk opening and the results), the defender on their feet, the payout
                case LinePhase.MeetingDossier: return new[] { new ShotSpec(5f, "room", () => Seat(0f, 6f)), new ShotSpec(9f, "projector", () => Meeting?.OpenProjector()) };
                case LinePhase.MeetingDiscussion:
                    return new[]
                    {
                        new ShotSpec(4f, "room", () => Seat(-20f, 4f)), new ShotSpec(10f, "folder", () => Meeting?.OpenFolder(MeetingFolder.Tab.Actions)),
                        new ShotSpec(16f, "board", () => Meeting?.OpenBoard()), new ShotSpec(26f, "projector", () => Meeting?.OpenProjector()),
                        new ShotSpec(32f, "pranks", () => Meeting?.OpenFolder(MeetingFolder.Tab.Pranks)),
                        new ShotSpec(38f, "projector_seat", ProjectorFromSeat),
                    };
                case LinePhase.MeetingVote:
                case LinePhase.CrisisVote:
                case LinePhase.FinalVote:
                {
                    var shots = new List<ShotSpec>
                    {
                        new ShotSpec(3f, "ballot", () => { Seat(0f, 6f); Meeting?.OpenBallot(); }), new ShotSpec(9f, "box", BoxView), new ShotSpec(15f, "projector", () => Meeting?.OpenProjector()),
                    };
                    // v5.2: a short shift's "NÖBET CEZASI" slide opens the crisis vote
                    if (phase == LinePhase.CrisisVote && v.Meeting != null && v.Meeting.Dossier.Exists(d => d.Kind == DossierKind.ShiftSkipBlame))
                        shots.Insert(0, new ShotSpec(0.5f, "penalty", () => Meeting?.OpenProjector()));
                    return shots.ToArray();
                }
                case LinePhase.MeetingVerdict: return new[] { new ShotSpec(3f, "board", () => Meeting?.OpenBoard()) };
                case LinePhase.CrisisVerdict: return new[] { new ShotSpec(0.5f, "projector", () => Meeting?.OpenProjector()), new ShotSpec(3.6f, "board", () => Meeting?.OpenBoard()) };
                case LinePhase.FinalDiscussion: return new[] { new ShotSpec(5f, "room", () => Seat(15f, 4f)), new ShotSpec(11f, "folder", () => Meeting?.OpenFolder(MeetingFolder.Tab.Chat)), new ShotSpec(22f, "projector", () => Meeting?.OpenProjector()) };
                case LinePhase.FinalDefense: return new[] { new ShotSpec(4f, "room", DefenderView), new ShotSpec(9f, "projector", () => Meeting?.OpenProjector()) };
                // the desk opening runs by itself: the camera is on the projector for the count, then back at the table
                // (v5.2: the projector shot waits for the declaration's YALAN / DOĞRU stamp)
                case LinePhase.FinalVerdict: return new[] { new ShotSpec(4.4f, "projector", null), new ShotSpec(7.2f, "payout", null), new ShotSpec(9.2f, "payout_end", null) };
                case LinePhase.Results:
                {
                    // v5.2: the ranking just before the awards slide, the folder's story and robberies, then the awards slide
                    // with every award in (and my title on the results bar). Real seconds, whatever the duration scale.
                    float k = 1f / Mathf.Max(0.3f, LaunchArgs.Current.DurationScale);
                    float at = (float)LineStory.AwardsAt(v.PhaseEndTime - v.PhaseStartTime);
                    return new[]
                    {
                        new ShotSpec(Mathf.Max(1.5f, at - 2.6f) * k, "projector", null),
                        new ShotSpec((at + 0.2f) * k, "reveal", () => Meeting?.OpenReveal(MeetingReveal.TabStory)),
                        new ShotSpec((at + 1.6f) * k, "robbed", () => Meeting?.OpenReveal(MeetingReveal.TabRobbed)),
                        new ShotSpec((at + 4.6f) * k, "awards", () => { Meeting?.CloseAll(); Meeting?.OpenProjector(); }),
                    };
                }
                default: return null;
            }
        }

        IEnumerator Shot(LinePhase phase)
        {
            var v0 = LineClient.I.View;
            if (v0 == null) yield break;
            var plan = Plan(phase, v0);
            if (plan == null) yield break;
            int week = v0.WeekId, day = v0.Day, task = v0.TaskNumber;
            double phaseStart = v0.PhaseStartTime;
            float start = Time.realtimeSinceStartup;
            float scale = Mathf.Max(0.3f, LaunchArgs.Current.DurationScale);
            foreach (var spec in plan)
            {
                while (Time.realtimeSinceStartup - start < spec.Delay * scale) yield return null;
                var v = LineClient.I.View;
                if (v == null || v.Phase != phase || v.PhaseStartTime != phaseStart) yield break;
                if (spec.Setup != null)
                {
                    try { spec.Setup(); }
                    catch (System.Exception e) { Debug.LogException(e); }
                    // the camera eases to the object, the panel fades in
                    float settle = Time.realtimeSinceStartup + 1.0f;
                    while (Time.realtimeSinceStartup < settle) yield return null;
                    v = LineClient.I.View;
                    if (v == null || v.Phase != phase || v.PhaseStartTime != phaseStart) yield break;
                }
                string dir = Path.GetFullPath(Path.Combine(MatchLog.Directory ?? Application.persistentDataPath, "shots"));
                Directory.CreateDirectory(dir);
                string extra = task >= 0 && LineClient.IsCallsPhase(phase) && phase != LinePhase.Intro && phase != LinePhase.CrisisCalls ? "_t" + task
                    : phase == LinePhase.FinalVote || phase == LinePhase.FinalVerdict ? "_r" + (v.Final != null ? v.Final.Round : 0) + (v.Final != null && v.Final.Revote ? "rv" : "") : "";
                if (!string.IsNullOrEmpty(spec.Tag)) extra += "_" + spec.Tag;
                string file = Path.Combine(dir, string.Format("slot{0}_w{1}_d{2}_{3}{4}_{5:000}.png", LineClient.I.MySlot, week, day, phase, extra, (int)(Time.realtimeSinceStartup - start)));
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(file);
                MatchLog.Write("screenshot " + file);
            }
        }
    }

    /// <summary>
    /// Client side: drives the 3D world (<see cref="Rooms.Presenter"/>) from the local <see cref="LineView"/>. v5: the
    /// calls phases (intro, tasks, breaks, crisis calls) put the player in their office (phone/monitor/recorder states,
    /// the meeting lamp over the door before a meeting, light moving from morning to evening over the three tasks);
    /// meetings, the crisis vote, the final and the results put everyone at the meeting table (talk animation,
    /// defense spotlight, fired players). A place switch happens under a short fade to black
    /// (<see cref="ShownPlace"/> flips while the screen is dark, and UIRoot shows the matching UI).
    /// </summary>
    [DefaultExecutionOrder(-100)] // before UIRoot
    public sealed class LineWorldDriver : MonoBehaviour
    {
        public enum Place { None, Office, Meeting, Shared }

        /// <summary>Shared rooms (docs/V6_SHARED_ROOMS.md): Müşteri Teklifi is played in the group's client room, Kasa
        /// Sayımı in the group's vault room, Nöbet Panosu (the Weekend Shift's board) in the hall of the whole team (their
        /// play and reveal).</summary>
        public static bool SharedTask(LineView v)
        {
            if (v == null || v.Task == null || (v.Phase != LinePhase.TaskPlay && v.Phase != LinePhase.TaskReveal)) return false;
            return v.Task.Kind == TaskKind.CashCount && v.Task.Count != null || v.Task.Kind == TaskKind.WeekendShift && v.Task.Board != null
                || v.Task.Kind == TaskKind.ClientOffer && v.Task.Offer != null;
        }

        /// <summary>The shared room of my task: the group's room (its lowest seat; a client room above
        /// <see cref="SharedRooms.ClientKey0"/>) or the hall.</summary>
        public static int SharedKey(LineView v)
        {
            if (v.Task.Kind == TaskKind.WeekendShift) return SharedRooms.HallKey;
            int key = SharedRooms.KeyOf(v.Task.Group);
            return v.Task.Kind == TaskKind.ClientOffer && key >= 0 ? SharedRooms.ClientKey0 + key : key;
        }

        /// <summary>My place in the sorted group (where I come in, side by side with the others).</summary>
        public static int StationOf(IList<int> group, int slot)
        {
            var g = new List<int>(group);
            g.Sort();
            return g.IndexOf(slot);
        }

        /// <summary>The room on screen right now (changes in the dark middle of a fade).</summary>
        public static Place ShownPlace { get; private set; }

        int _officeKey = -1, _meetingKey = -1, _sharedKey = -1, _firedShown = -2, _paidOut;
        readonly List<int> _roommates = new List<int>();
        bool _switching, _closed, _bound;
        double _boxRound = double.NaN;

        /// <summary>UI mocks: the shared room's overview shows my own character too (posed by <see cref="RoomSync.SetMock"/>).</summary>
        public static bool MockShowSelf;
                /// <summary>UI mocks: voice level per slot instead of the voice system (talk animation in screenshots).</summary>
        public static System.Func<int, float> MockSpeech;
        readonly List<MeetingSeatInfo> _seats = new List<MeetingSeatInfo>();

        void Update()
        {
            var rooms = Rooms.Presenter;
            var lc = LineClient.I;
            if (rooms == null || lc == null) return;
            if (!_bound) { _bound = true; lc.PhaseChanged += (from, to) => { if (to == LinePhase.None) _closed = true; }; }
            var v = lc.View;
            RevealMemory.Observe(v);
            LogSnipDossier(lc, v);
            if (v == null || _closed)
            {
                // the week closed (lobby; a new mock scenario may already have a view in the same frame)
                _closed = false;
                _officeKey = _meetingKey = -1; _firedShown = -2; _boxRound = double.NaN;
                if (RoomsPresenter.Instance != null && RoomsPresenter.Instance.Lighting != null) RoomsPresenter.Instance.Lighting.SetBlackout(0f);
                if (ShownPlace != Place.None) { ShownPlace = Place.None; ScreenFade.To(0f, 0f); }
                if (v == null) return;
            }
            var want = SharedTask(v) ? Place.Shared : LineClient.IsCallsPhase(v.Phase) ? Place.Office
                : LineClient.IsMeetingPhase(v.Phase) || v.Phase == LinePhase.Results ? Place.Meeting : ShownPlace;
            if (want == Place.None) return;
            if (want != ShownPlace)
            {
                if (!_switching) StartCoroutine(Switch(want));
                return;
            }
            if (_switching) return;
            if (want == Place.Office) TickOffice(rooms, lc, v);
            else if (want == Place.Shared) TickShared(lc, v);
            else TickMeeting(rooms, lc, v);
        }

        /// <summary>Fade to black, swap the room (and with it the UI), fade back in.</summary>
        IEnumerator Switch(Place want)
        {
            _switching = true;
            if (ShownPlace == Place.None) ScreenFade.To(1f, 0f);
            else
            {
                ScreenFade.To(1f, 0.28f);
                float until = Time.realtimeSinceStartup + 0.6f;
                while (ScreenFade.Alpha < 0.99f && Time.realtimeSinceStartup < until) yield return null;
            }
            if (ShownPlace == Place.Shared && want != Place.Shared) LeaveShared();
            _officeKey = _meetingKey = _sharedKey = -1;
            bool fresh = ShownPlace == Place.None;
            ShownPlace = want;
            _switching = false;
            // a new match (or the first office of this session) starts in the chair
            if (fresh && want == Place.Office && RoomsPresenter.Instance != null) RoomsPresenter.Instance.ResetOffice();
            // let the new room enter and the camera snap before the light comes back
            yield return null;
            yield return null;
            ScreenFade.To(0f, 0.45f);
        }

        /// <summary>
        /// Shared rooms: in the group's room for Kasa Sayımı or the hall for Nöbet Panosu. The roommates' characters follow
        /// their poses (<see cref="RoomSync"/>, drawn 0.15 s behind), the room shows the host's state (the vault, the camera
        /// and its monitor, the items, the machine, the chairs) and my view (the machine's count, the board's names), the
        /// roommates' voices come from their heads, the host's noises play where they happen, my pose goes to the host at 15 Hz.
        /// </summary>
        void TickShared(LineClient lc, LineView v)
        {
            var world = RoomsPresenter.Instance;
            if (world == null) return;
            int me = lc.MySlot;
            var group = v.Task.Group;
            int key = SharedKey(v);
            int wk = v.WeekId * 1000 + v.Task.Number * 100 + key;
            if (_sharedKey != wk)
            {
                _sharedKey = wk;
                _officeKey = _meetingKey = -1;
                world.EnterShared(me, key, StationOf(group, me));
                world.SetPovMode(PovMode.Office);
            }
            var room = world.Shared;
            if (room == null) return;
            _roomKey = key;
            _roommates.Clear();
            foreach (int id in group) if (id != me || MockShowSelf) _roommates.Add(id);
            room.SyncAvatars(_roommates, id => lc.ColorOf(id), id => lc.NameOf(id));
            // "Elektrik Kesildi": the lights, the grey colleagues, the makas (SharedRoom.Dark.cs)
            var bo = v.Task.Board != null && v.Phase == LinePhase.TaskPlay ? v.Task.Board.Blackout : null;
            room.ShowBlackout(bo, Time.deltaTime);
            LogBlackout(lc, v, bo);
            var cam = world.PovCamera;
            float dt = Time.deltaTime;
            float hold = lc.Config != null ? lc.Config.CountPocketHold : 1.5f;
            var voice = VoiceSystem.Instance;
            foreach (int id in _roommates)
            {
                RoomPose p;
                var a = room.AvatarOf(id);
                bool has = RoomSync.TryGet(id, out p);
                if (has) room.ShowAvatar(id); else room.HideAvatar(id);
                if (!has) continue;
                string say = p.Say >= 0 ? Loc.T("v5.room.say." + p.Say) : "";
                float speech = Mathf.Max(MockSpeech != null ? MockSpeech(id) : voice != null ? voice.GetSpeechLevel(id) : 0f, BotSpeech.Level(id));
                room.Pose(id, p, say, cam, dt, hold, speech);
                if (voice != null && a != null && a.Bean != null) voice.AttachEmitter(id, a.Bean.Head != null ? a.Bean.Head : a.Bean.transform);
            }
            room.ShowState(RoomSync.State, v.Task.Count, me, cam, dt, lc.Now);
            if (v.Task.Board != null) room.ShowBoard(v.Task.Board, id => lc.NameOf(id), id => lc.ColorOf(id), dt);
            if (v.Task.Offer != null) room.ShowOffer(v.Task.Offer, RoomSync.State, me, cam, dt, lc.Now, id => lc.NameOf(id), id => lc.ColorOf(id));
            RoomSync.TickLocal();
            RoomsPresenter.Instance.SetTimeOfDay(TimeOfDay(v, lc.Now));
        }

        int _roomKey = -1;

        void OnEnable() { RoomSync.FxReceived += OnRoomFx; }
        void OnDisable() { RoomSync.FxReceived -= OnRoomFx; }

        /// <summary>A host noise: played in my room only (a late one from a room I left is dropped).</summary>
        void OnRoomFx(RoomFx fx)
        {
            var world = RoomsPresenter.Instance;
            var room = world != null ? world.Shared : null;
            if (room == null || ShownPlace != Place.Shared || fx.Key != (room.Key & 0xFF)) return;
            room.PlayFx(fx);
        }

        /// <summary>Out of the room: the voices go back to 2D, nothing more is sent.</summary>
        void LeaveShared()
        {
            RoomSync.StopLocal();
            var voice = VoiceSystem.Instance;
            if (voice != null) foreach (int id in _roommates) voice.DetachEmitter(id);
            _roommates.Clear();
            RoomsPresenter.LocalFlags = 0;
            RoomsPresenter.LocalAct = 0;
            RoomsPresenter.LocalActTarget = 0;
            RoomsPresenter.LocalSay = -1;
            RoomsPresenter.BotPose = null;
            _roomKey = -1;
            // (the lights are on wherever I go next)
            var world = RoomsPresenter.Instance;
            if (world != null && world.Shared != null) world.Shared.ClearDark();
            if (world != null && world.Lighting != null) world.Lighting.SetBlackout(0f);
            _boLogged = 0;
        }

        // "Elektrik Kesildi" in this client's log (verify_logs.py): when the lights went out and came back as this client saw
        // them, and the voice frames it sent and received in the dark (the voices keep flowing); only what this player knows
        // (the lights line waits 1.5 s after the lights come back: the host reports who stood near me only then)
        int _boLogged, _boWeek = -1;
        long _boTx, _boRx;
        double _boOverAt;

        void LogBlackout(LineClient lc, LineView v, LineBlackoutView bo)
        {
            if (bo == null) return;
            int key = v.WeekId * 10 + v.Task.Number;
            if (_boWeek != key) { _boWeek = key; _boLogged = 0; }
            var voice = VoiceSystem.Instance;
            bool dark = bo.Dark && !bo.Over;
            if (_boLogged == 0 && dark)
            {
                _boLogged = 1;
                _boTx = voice != null ? voice.TxFramesTotal : 0;
                _boRx = voice != null ? voice.RxPacketsTotal : 0;
                MatchLog.Write("blackout: dark week=" + v.WeekId + " slot=" + lc.MySlot + " spot=" + bo.Spot + " start=" + bo.Start.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                    + " end=" + bo.End.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
            }
            else if (_boLogged == 1 && bo.Over)
            {
                _boLogged = 2;
                _boOverAt = lc.Now;
                _boTx = voice != null ? voice.TxFramesTotal - _boTx : 0;
                _boRx = voice != null ? voice.RxPacketsTotal - _boRx : 0;
            }
            else if (_boLogged == 2 && lc.Now - _boOverAt >= 1.5)
            {
                _boLogged = 3;
                long tx = _boTx, rx = _boRx;
                int cut = 0;
                foreach (var s in bo.Cut) cut += s.Amount;
                var mine = new System.Text.StringBuilder();
                foreach (var s in bo.Mine) { if (mine.Length > 0) mine.Append(','); mine.Append(s.Victim).Append(':').Append(s.Amount); }
                MatchLog.Write("blackout: lights week=" + v.WeekId + " slot=" + lc.MySlot + " snips=" + bo.Snips + " holding=" + (bo.Holding ? 1 : 0) + " mine=" + (mine.Length > 0 ? mine.ToString() : "-")
                    + " cut=" + cut + " suspects=" + (bo.Suspects.Count > 0 ? string.Join("+", bo.Suspects) : "-") + " voice_tx_frames=" + tx + " voice_rx_pkts=" + rx
                    + " voice=" + (voice != null ? "on" : "off"));
            }
        }

        // the dossier's public count of the snips as this client saw it (verify_logs.py: equals the results' snips)
        int _boDossierWeek = -1;

        void LogSnipDossier(LineClient lc, LineView v)
        {
            if (v == null || v.Meeting == null || _boDossierWeek == v.WeekId) return;
            foreach (var d in v.Meeting.Dossier)
                if (d.Kind == DossierKind.Snips)
                {
                    _boDossierWeek = v.WeekId;
                    MatchLog.Write("blackout: dossier week=" + v.WeekId + " slot=" + lc.MySlot + " n=" + d.N1 + " phase=" + v.Phase);
                    return;
                }
        }

        void TickOffice(IRoomPresenter rooms, LineClient lc, LineView v)
        {
            double now = lc.Now;
            int me = lc.MySlot;
            int key = v.WeekId * 100 + v.Day * 10 + (v.Phase == LinePhase.CrisisCalls ? 5 : 0);
            if (_officeKey != key)
            {
                _officeKey = key;
                _meetingKey = -1;
                var p = lc.Me;
                rooms.EnterOffice(me, p != null ? p.ColorIndex : me, p != null ? p.Name : "");
                rooms.SetPovMode(PovMode.Office);
            }
            rooms.SetPhoneState(PhoneState(v));
            rooms.SetMonitorState(MonitorStateOf(v, now));
            rooms.SetTimeOfDay(TimeOfDay(v, now));
            var office = RoomsPresenter.Instance != null ? RoomsPresenter.Instance.Office : null;
            if (office != null)
            {
                var m = v.Mine;
                office.SetRecorder(v.Features.RecordingsEnabled ? Mathf.Clamp(m.RecorderUsesLeft, 0, 3) : 0, PlayBlocks.RecordingCurrentCall(v), m.Recorded.Count > 0);
                office.SetDoorLamp(MeetingSoon(v, now));
            }
        }

        /// <summary>The next phase is in the meeting room and it starts within 15 s (the lamp over the door lights up).</summary>
        static bool MeetingSoon(LineView v, double now)
        {
            bool next = v.Phase == LinePhase.CrisisCalls || (v.Phase == LinePhase.Break && v.TaskNumber == 1);
            return next && v.PhaseEndTime - now < 15.0;
        }

        void TickMeeting(IRoomPresenter rooms, LineClient lc, LineView v)
        {
            int me = lc.MySlot;
            int key = v.WeekId * 100 + v.Day * 10 + (v.Phase == LinePhase.CrisisCalls ? 5 : 0);
            if (_meetingKey != key)
            {
                _meetingKey = key;
                _officeKey = -1;
                _firedShown = -2;
                _paidOut = 0;
                _seats.Clear();
                foreach (var p in v.Players) _seats.Add(new MeetingSeatInfo { Slot = p.Id, ColorIndex = p.ColorIndex, Name = p.Name, Connected = p.Connected });
                rooms.EnterMeeting(me, _seats, "");
                rooms.SetPovMode(PovMode.Meeting);
                if (RoomsPresenter.Instance != null && RoomsPresenter.Instance.Meeting != null)
                {
                    RoomsPresenter.Instance.Meeting.ClearPayouts();
                    RoomsPresenter.Instance.Meeting.ClearPranks();
                }
            }
            var voice = VoiceSystem.Instance;
            foreach (var p in v.Players)
                rooms.SetSpeaking(p.Id, Mathf.Max(MockSpeech != null ? MockSpeech(p.Id) : voice != null ? voice.GetSpeechLevel(p.Id) : 0f, BotSpeech.Level(p.Id)));
            rooms.SetSpotlight(v.Phase == LinePhase.FinalDefense && v.Final != null ? v.Final.Defender : -1);
            // v5 step 3a: shared gaze (send mine, turn the colleagues' heads) and the ballot box for the votes
            var room = RoomsPresenter.Instance != null ? RoomsPresenter.Instance.Meeting : null;
            if (room != null)
            {
                MeetingGaze.TickLocal(lc, v);
                foreach (var p in v.Players)
                {
                    float gy, gp;
                    if (p.Id != me && MeetingGaze.TryGet(p.Id, out gy, out gp)) room.SetGaze(p.Id, gy, gp, 0.4f);
                }
                bool box = v.Phase == LinePhase.MeetingVote || v.Phase == LinePhase.CrisisVote || v.Phase == LinePhase.FinalVote
                           || v.Phase == LinePhase.MeetingVerdict || v.Phase == LinePhase.CrisisVerdict;
                // a new vote (also the final's revote / second round) starts with an empty box
                bool fresh = box && v.PhaseStartTime != _boxRound && (v.Phase == LinePhase.MeetingVote || v.Phase == LinePhase.CrisisVote || v.Phase == LinePhase.FinalVote);
                if (fresh) _boxRound = v.PhaseStartTime;
                room.SetBallotBox(box, fresh);
            }
            // The room shows one fired avatar: the latest firing. v5 step 3b: during its desk opening only after the count
            // (the projector counts the drawer first; then the fired colleague takes the box)
            int fired = -1;
            if (v.Final != null && v.Final.Firings.Count > 0)
            {
                int n = v.Final.Firings.Count;
                if (!DeskOpening.BoxShown(v, lc.Now)) n--;
                if (n > 0) fired = v.Final.Firings[n - 1].Player;
            }
            if (fired != _firedShown) { _firedShown = fired; rooms.SetFired(fired); }
            if (room != null) Payouts(room, lc, v);
            // v5 Yaramazlıklar: stains, post-its, cream and the planes on the tables as the view says; the manager's mood
            if (room != null)
            {
                room.SyncPranks(v.Pranks);
                room.SetManagerMood(v.Pranks != null && v.Pranks.Session >= 0 && v.Pranks.Session < LinePranks.SessionResults ? v.Pranks.Level : 0);
            }
            rooms.SetTimeOfDay(v.Day >= 2 ? 1f : 0.9f);
        }

        /// <summary>v5 step 3b: each firing's desk is paid out on the table once: the bundles appear at the fired colleague's
        /// place after the count, then the shares slide to the voters (DeskOpening timeline). Firings that happened before
        /// this client saw them (a late join) lie where they ended up.</summary>
        void Payouts(MeetingRoom room, LineClient lc, LineView v)
        {
            if (v.Final == null) return;
            var firings = v.Final.Firings;
            while (_paidOut < firings.Count)
            {
                var f = firings[_paidOut];
                bool current = _paidOut == firings.Count - 1 && v.Phase == LinePhase.FinalVerdict;
                float k = DeskOpening.Scale(v);
                float elapsed = current ? (float)(lc.Now - v.PhaseStartTime) : float.MaxValue;
                bool skip = !current || elapsed > (DeskOpening.SlideAt + DeskOpening.SlideTime) * k;
                room.StartPayout(f.Player, f.Desk, f.Recipients, f.Share, DeskOpening.PileAt * k - elapsed, DeskOpening.SlideAt * k - elapsed,
                    Mathf.Max(0.35f, DeskOpening.SlideTime * k), skip);
                _paidOut++;
            }
        }

        static PhoneLineState PhoneState(LineView v)
        {
            switch (v.Mine.Phone.Status)
            {
                case CallStatus.Ringing: return PhoneLineState.Ringing;
                case CallStatus.Dialing: return PhoneLineState.Dialing;
                case CallStatus.Connected: return PhoneLineState.InCall;
                default: return OfficeUi.I != null && OfficeUi.I.PhoneOpen ? PhoneLineState.OffHook : PhoneLineState.Idle;
            }
        }

        static MonitorState MonitorStateOf(LineView v, double now)
        {
            if (v.Phase == LinePhase.TaskPlay && v.Task != null && !v.Task.Submitted) return MonitorState.Alert;
            // New texts blink the monitor for a few seconds (messages arrive outside the view).
            var msgs = LineClient.I != null ? LineClient.I.Messages : null;
            if (msgs != null && msgs.Count > 0 && msgs[msgs.Count - 1].Time > now - 8.0 && msgs[msgs.Count - 1].From != v.Me) return MonitorState.Alert;
            return MonitorState.Normal;
        }

        /// <summary>Morning light at the intro, evening by the crisis calls (three tasks in between).</summary>
        static float TimeOfDay(LineView v, double now)
        {
            if (v.Phase == LinePhase.Intro) return 0.05f;
            if (v.Phase == LinePhase.CrisisCalls) return 0.85f;
            float within = 0f;
            double len = v.PhaseEndTime - v.PhaseStartTime;
            if (len > 0.01) within = Mathf.Clamp01((float)((now - v.PhaseStartTime) / len));
            float stage = v.Phase == LinePhase.TaskPlay ? within * 0.8f : 1f;
            float t = Mathf.Max(0, v.TaskNumber) + stage;
            return 0.12f + 0.66f * Mathf.Clamp01(t / LineTasks.Count);
        }
    }
}
