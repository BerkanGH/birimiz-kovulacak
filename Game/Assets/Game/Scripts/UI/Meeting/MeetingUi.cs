using System;
using System.Collections.Generic;
using BirimizKovulacak.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static BirimizKovulacak.Game.PlayKit;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// v5 meeting room layer (docs/V5_INTERACTION.md §3): everything on screen while the player sits at the meeting table
    /// (meetings, the crisis vote, the final, the results). Step 3a: seated first-person look, the same thin top strip as
    /// the office (phase, time, prim, one "Şimdi: …" line) and toasts; looking at a colleague shows their name tag; the live
    /// suç tahtası on the whiteboards (<see cref="MeetingBoard"/>, E zooms in); the folder (<see cref="MeetingFolder"/>:
    /// Soruştur, Kaydı sızdır, chat, texts, Havale; E or Q); the ballot paper during a vote (<see cref="MeetingBallot"/>).
    /// Step 3b: the projector is the public display (<see cref="MeetingProjector"/>: the dossier, a leaked recording, the
    /// votes, the defence, the desk opening, the results); Tab or E on the screen zooms in; the desk opening and the
    /// results bring the camera to the projector by themselves (any key gives control back); everyone without a fresh
    /// gaze looks at the screen while a recording plays. On screen stay only the results bar (<see cref="MeetingSlide"/>)
    /// and a small "on the projector" note when something happens there out of view.
    /// Replaces the one-window meeting screen (PlayUi stays only as the fallback without the rooms scene).
    /// </summary>
    public sealed class MeetingUi : UiKit.Screen
    {
        public static MeetingUi I { get; private set; }

        readonly VisualElement _strip, _prompt, _nameTag, _mic, _boardHint, _pjBack, _pjHint;
        readonly Label _phase, _timer, _prim, _now, _promptKey, _promptText, _promptAlt, _nameText, _nameInfo, _nameAct, _micText, _boardHintText, _pjBackText, _pjHintText;
        readonly ToastStack _toasts;
        readonly MeetingFolder _folder;
        readonly MeetingBallot _ballot;
        readonly MeetingSlide _slide;
        readonly MeetingBoard _board = new MeetingBoard();
        readonly MeetingProjector _projector = new MeetingProjector();
        readonly MeetingSubtitles _subs;
        readonly MeetingPranks _pranks;
        readonly MeetingDeclare _declare;
        // card table (docs/V6_CARD_TABLE.md): the hand, the task card and the people menu with the call HUD
        readonly TableHand _hand;
        readonly TableTask _task;
        readonly TablePeople _people;
        readonly TableSeats _seats;
        readonly PlayState _st = new PlayState();
        bool _bound, _dirty = true, _boardZoom, _projZoom, _projAuto;
        int _week = int.MinValue;
        float _nextLive;
        double _autoKey = double.NaN;
        string _pendingPhaseToast, _promptSig, _pjHintKey;

        public bool FolderOpen => _folder.IsOpen;
        public bool BallotOpen => _ballot.IsOpen;
        public bool BoardOpen => _boardZoom;
        public bool ProjectorOpen => _projZoom;
        public MeetingFolder Folder => _folder;
        /// <summary>The meeting room's local selections (transfer target, the file waiting for its confirmation, …).</summary>
        public PlayState State => _st;
        public MeetingBallot Ballot => _ballot;
        public MeetingProjector Projector => _projector;
        public MeetingSubtitles Subs => _subs;
        public MeetingPranks Pranks => _pranks;
        public MeetingDeclare Declare => _declare;
        public TableHand Hand => _hand;
        public TablePeople People => _people;
        /// <summary>The folder, the ballot paper or the results bar is up: the cursor is free (no mouse-look).</summary>
        public bool WantsCursor => !_pranks.Aiming && (_folder.IsOpen || _ballot.IsOpen || _slide.WantsCursor || _pranks.WantsCursor || _declare.WantsCursor
                                                       || _hand.Raised || _people.WantsCursor);
        /// <summary>UI mocks / automated runs: the desk opening and the results do not move the camera by themselves.</summary>
        public static bool NoAutoCamera;

        public MeetingUi(VisualElement parent) : base(parent, "mt-screen")
        {
            I = this;
            foreach (var n in new[] { "ui/styles/play", "ui/styles/office", "ui/styles/meeting", "ui/styles/table" })
            {
                var sheet = Resources.Load<StyleSheet>(n);
                if (sheet != null) Root.styleSheets.Add(sheet);
            }
            Root.pickingMode = PickingMode.Ignore;
            Root.AddToClassList("of-screen");
            _st.Dirty = () => _dirty = true;
            _st.Toast = t => Toast(t, "of-toast-warn");

            _slide = new MeetingSlide(Root, (t, k, s) => { Toast(t, k, s); return true; }, () => OpenReveal(null), ToggleProjector);
            _folder = new MeetingFolder(this, Root, _st);
            _st.FocusMessageField = _folder.FocusField;
            _ballot = new MeetingBallot(this, Root);

            // ---- top strip (same as the office)
            _strip = Box("of-strip").NoPick().AddTo(Root);
            var main = Box("of-strip-main").NoPick().AddTo(_strip);
            _phase = Bold("", "of-phase").NoPick().AddTo(main);
            _timer = Title("", "of-timer").NoPick().AddTo(main);
            Box("of-sep").NoPick().AddTo(main);
            _prim = Bold("", "of-prim").NoPick().AddTo(main);
            var nowRow = Box("of-now-row").NoPick().AddTo(_strip);
            Bold(T("office.now_label"), "of-now-label").NoPick().AddTo(nowRow);
            _now = Text("", "of-now").NoPick().AddTo(nowRow);

            // v5 bot talk: a bot's chat line over its head (the defence: a subtitle over the standing character); under the toasts
            _subs = new MeetingSubtitles(Root);
            _toasts = new ToastStack(Root);

            // ---- push-to-talk
            _mic = Box("of-mic").NoPick().AddTo(Root);
            Box("of-mic-dot").NoPick().AddTo(_mic);
            _micText = Bold("", "of-mic-text").NoPick().AddTo(_mic);
            _mic.Show(false);

            // ---- use prompt and the colleague's name tag under the crosshair
            _prompt = Box("of-prompt").NoPick().AddTo(Root);
            _promptKey = UiKit.KeyCap("E", "of-prompt-key").NoPick().AddTo(_prompt);
            _promptText = Bold("", "of-prompt-text").NoPick().AddTo(_prompt);
            _promptAlt = Text("", "of-prompt-alt").NoPick().AddTo(_prompt);
            _prompt.Show(false);
            _nameTag = Box("mt-name").NoPick().AddTo(Root);
            _nameText = Title("", "mt-name-text").NoPick().AddTo(_nameTag);
            _nameInfo = Text("", "mt-name-info").NoPick().AddTo(_nameTag);
            _nameAct = Bold("", "mt-name-act").NoPick().AddTo(_nameTag);
            _nameTag.Show(false);
            _boardHint = Box("of-board-hint").NoPick().AddTo(Root);
            _boardHintText = Bold("", "of-board-hint-text").NoPick().AddTo(_boardHint);
            _boardHint.Show(false);
            // ---- step 3b: back from the projector; "on the projector" when something happens there out of view
            _pjBack = Box("of-board-hint", "mt-pj-back").NoPick().AddTo(Root);
            _pjBackText = Bold("", "of-board-hint-text").NoPick().AddTo(_pjBack);
            _pjBack.Show(false);
            _pjHint = Box("mt-pj-hint").NoPick().AddTo(Root);
            Box("mt-pj-hint-lamp").NoPick().AddTo(_pjHint);
            _pjHintText = Bold("", "mt-pj-hint-text").NoPick().AddTo(_pjHint);
            _pjHint.Show(false);
            // v5 Yaramazlıklar: the wheel, aiming, the word / note card, a plane's note, the splashes
            _pranks = new MeetingPranks(this, Root);
            // v5.2: a candidate's prim declaration card (and its chip)
            _declare = new MeetingDeclare(Root);
            // card table: the task card (left), the hand (bottom), the people menu and the call HUD (over everything else)
            _seats = new TableSeats(Root);
            _task = new TableTask(Root);
            _hand = new TableHand(this, Root);
            _people = new TablePeople(this, Root);
        }

        public void Toast(string text, string kind = null, float seconds = 5f) { _toasts.Show(text, kind, seconds); }

        // ------------------------------------------------------------------ lifecycle

        protected override void OnShow() { _dirty = true; _slide.MarkDirty(); _projector.MarkDirty(); }

        protected override void OnHide()
        {
            CloseAll(false);
            _declare.Close();
            _people.Close();
            _people.StopLoops();
            _hand.Raise(false);
            _prompt.Show(false);
            _nameTag.Show(false);
            _pjHint.Show(false);
            MeetingGaze.LookingDown = false;
        }

        void Bind()
        {
            var lc = LineClient.I;
            if (_bound || lc == null) return;
            _bound = true;
            lc.ViewChanged += OnView;
            lc.MessagesReceived += OnMessages;
            lc.EventReceived += OnEvent;
            lc.ResultReceived += OnResult;
            lc.PhaseChanged += OnPhase;
            Rooms.MeetingClicked += OnMeetingClicked;
            Rooms.SeatClicked += OnSeatClicked;
            BotSpeech.ShoutHeard += OnShout;
        }

        /// <summary>UIRoot.Rebuild (language switch) drops this screen and builds a new one: stop listening then.</summary>
        bool Detached()
        {
            if (Root.panel != null) return false;
            var lc = LineClient.I;
            if (_bound && lc != null)
            {
                lc.ViewChanged -= OnView;
                lc.MessagesReceived -= OnMessages;
                lc.EventReceived -= OnEvent;
                lc.ResultReceived -= OnResult;
                lc.PhaseChanged -= OnPhase;
            }
            if (_bound) { Rooms.MeetingClicked -= OnMeetingClicked; Rooms.SeatClicked -= OnSeatClicked; BotSpeech.ShoutHeard -= OnShout; }
            _bound = false;
            _board.Release();
            _ballot.Release();
            _projector.Release();
            return true;
        }

        void OnView(LineView o, LineView n) { if (!Detached()) { _dirty = true; } }

        /// <summary>v5 Yaramazlıklar: a bot's reaction out loud (over its head, with its mumble).</summary>
        void OnShout(int from, string text)
        {
            if (Detached() || !Visible) return;
            var lc = LineClient.I;
            if (lc != null && lc.View != null) _subs.Say(lc, lc.View, from, text);
        }

        void OnMessages(IReadOnlyList<LineMessage> list)
        {
            if (Detached()) return;
            _dirty = true;
            var lc = LineClient.I;
            if (!Visible || lc == null) return;
            foreach (var m in list)
            {
                if (m.From == lc.MySlot) continue;
                string botKey;
                List<int> botArgs;
                // a bot's line shown over its head needs no corner note as well
                bool seen = m.Kind == MessageKind.MeetingChat && BotSpeech.IsBotLine(m, out botKey, out botArgs)
                            && _subs.Say(lc, lc.View, m.From, BotSpeech.Text(botKey, botArgs)) && !_folder.IsOpen && !_ballot.IsOpen && !_boardZoom && !_projZoom;
                if (seen) { Sfx.Play("email_ding", 0.3f); continue; }
                string text = BotSpeech.MessageText(m);
                if (text.Length > 70) text = text.Substring(0, 68) + "…";
                string who = m.Kind == MessageKind.System ? T("msg.system")
                    : m.Kind == MessageKind.MeetingChat ? F("meeting.toast_chat", Name(m.From)) : F("meeting.toast_text", Name(m.From));
                bool open = _folder.IsOpen && _folder.Current == MeetingFolder.Tab.Chat;
                if (!open) Toast(who + " " + text + "  ·  " + F("meeting.toast_open_folder", OfficeText.Key(GameInput.Computer)), "of-toast-msg", 6f);
                Sfx.Play("email_ding", 0.55f);
            }
        }

        void OnEvent(LineEvent e)
        {
            if (Detached()) return;
            _dirty = true;
            _slide.MarkDirty();
            var lc = LineClient.I;
            int me = lc != null ? lc.MySlot : -1;
            if (e.Type == LineEventType.VoteCast)
            {
                // someone dropped a paper (never whose name is on it); my own drop is already flying. Step 3b: a blank paper
                // in the final counts as "pusula attı" too (the engine keeps an abstention as an empty ballot)
                if (lc != null) BallotDrops.Dropped(lc.View, e.Actor);
                var room = RoomsPresenter.Instance != null && RoomsPresenter.Instance.InMeeting ? RoomsPresenter.Instance.Meeting : null;
                if (room != null && e.Actor != me) room.OtherDrop(e.Actor);
                return;
            }
            if (!Visible) return;
            if (LaunchArgs.Table) _people.OnEvent(e, me);
            switch (e.Type)
            {
                case LineEventType.Prank:
                case LineEventType.Patience:
                case LineEventType.Tutanak:
                    if (lc != null) _pranks.OnEvent(e, lc);
                    break;
                case LineEventType.TransferReceived:
                    Toast(PlayText.Event(e, me), "of-toast-money", 6f);
                    Sfx.Play("complete", 0.6f);
                    break;
                case LineEventType.FileOpened:
                case LineEventType.FileShredded:
                case LineEventType.FileNotice:
                case LineEventType.Leaked:
                case LineEventType.BlameAdded:
                case LineEventType.CrisisResolved:
                case LineEventType.Fired:
                case LineEventType.Presence:
                case LineEventType.RecordingPlayed:
                case LineEventType.DeclarationsRevealed:
                {
                    // the firing is the projector's moment (the desk opening): no toast on top of it
                    if (e.Type == LineEventType.Fired) break;
                    string line = PlayText.Event(e, me);
                    if (line != null) Toast(line, e.Type == LineEventType.Presence ? null : e.Type == LineEventType.BlameAdded ? "of-toast-warn" : "of-toast-call", 6f);
                    if (e.Type == LineEventType.DeclarationsRevealed) Sfx.Play("stamp", 0.6f);
                    // (an opened file stamps itself onto the projector with its own thud; my own shredding made its noise already)
                    if (e.Type == LineEventType.FileNotice || e.Type == LineEventType.FileShredded && e.Actor != me) Sfx.Play("shred", 0.6f);
                    if (e.Type == LineEventType.FileOpened || e.Type == LineEventType.FileShredded || e.Type == LineEventType.FileNotice) _folder.MarkDirty();
                    break;
                }
            }
        }

        void OnResult(LineActionResult r, LineAction req)
        {
            if (Detached() || !Visible || r == null || r.Accepted || r.Failure == LineFailure.Duplicate) return;
            Toast(F("toast.rejected", req != null ? T("verb." + req.Verb) : "?", PlayText.Failure(r.Failure)), "of-toast-warn");
            Sfx.Play("deny", 0.6f);
        }

        void OnPhase(LinePhase from, LinePhase to)
        {
            if (Detached()) return;
            _slide.MarkDirty();
            _projector.MarkDirty();
            if (to == LinePhase.None)
            {
                CloseAll(false);
                _pranks.Close();
                _declare.Close();
                _people.Close();
                _people.StopLoops();
                _hand.ResetWeek();
                _task.ResetWeek();
                _pendingPhaseToast = null;
                _toasts.Clear();
                _subs.Clear();
                BotSpeech.ResetVoices();
                _projector.Release();
                BallotDrops.Clear();
                _autoKey = double.NaN;
                return;
            }
            var lc = LineClient.I;
            var v = lc != null ? lc.View : null;
            // (card table: the office phases are at the table too; the intro has the manager's agenda instead)
            bool table = LaunchArgs.Table && LineClient.IsCallsPhase(to) && to != LinePhase.Intro && from != to;
            if (v == null || !(LineClient.IsMeetingPhase(to) || to == LinePhase.Results || table)) return;
            // a vote starts or ends: the board / projector zoom goes back to the table (the paper is in front of you)
            if ((_boardZoom || (_projZoom && !_projAuto)) && (to == LinePhase.MeetingVote || to == LinePhase.CrisisVote || to == LinePhase.FinalVote)) CloseAll();
            _pendingPhaseToast = PlayText.PhaseTitle(v);
        }

        // ------------------------------------------------------------------ objects

        void OnMeetingClicked(MeetingTarget t)
        {
            if (Detached() || !Visible) return;
            switch (t)
            {
                case MeetingTarget.Folder: OpenFolder(); break;
                case MeetingTarget.Ballot: OpenBallot(); break;
                case MeetingTarget.Board: OpenBoard(); break;
                case MeetingTarget.Projector: OpenProjector(); break;
                case MeetingTarget.Plane:
                    var rooms = RoomsPresenter.Instance;
                    _pranks.OpenNote(rooms != null && rooms.Meeting != null ? rooms.Meeting.MyPlaneIndex : -1);
                    break;
            }
        }

        /// <summary>E on a colleague: during a vote their name gets your X; otherwise the folder opens on a text to them.</summary>
        void OnSeatClicked(int slot)
        {
            if (Detached() || !Visible) return;
            var v = LineClient.I != null ? LineClient.I.View : null;
            if (v == null) return;
            // v5 Yaramazlıklar: aiming a prank (the armed prank goes at whoever I clicked)
            if (_pranks.SeatClicked(slot)) return;
            if (MeetingBallot.Available(v)) { _ballot.MarkFromLook(slot); return; }
            // card table: the people menu (call, send prim, text)
            if (LaunchArgs.Table) { _hand.Raise(false); _people.OpenFor(slot); return; }
            if (v.Features.TextsOpen)
            {
                _st.MsgTarget = slot;
                OpenFolder(MeetingFolder.Tab.Chat);
                _folder.FocusField();
            }
        }

        public void OpenFolder(MeetingFolder.Tab? tab = null)
        {
            var rooms = RoomsPresenter.Instance;
            var v = LineClient.I != null ? LineClient.I.View : null;
            if (rooms == null || !rooms.InMeeting || v == null) return;
            if (_ballot.IsOpen) _ballot.Close();
            LeaveZoom(rooms);
            bool was = _folder.IsOpen;
            _folder.Open(tab ?? (was ? _folder.Current : MeetingFolder.Suggested(v)));
            rooms.Meeting.SetFolderHeld(true);
            if (!was) Sfx.Play("pickup", 0.5f);
        }

        /// <summary>v5 step 3b: the folder on the full reveal of the results (Dosya), on a tab or where it was.</summary>
        public void OpenReveal(string tab)
        {
            OpenFolder(MeetingFolder.Tab.Dossier);
            if (_folder.IsOpen) _folder.ShowReveal(tab);
        }

        public void OpenBallot()
        {
            var rooms = RoomsPresenter.Instance;
            var v = LineClient.I != null ? LineClient.I.View : null;
            if (rooms == null || !rooms.InMeeting || !MeetingBallot.Available(v)) return;
            if (_folder.IsOpen) { _folder.Close(); rooms.Meeting.SetFolderHeld(false); }
            LeaveZoom(rooms);
            _ballot.Open();
        }

        public void OpenBoard()
        {
            var rooms = RoomsPresenter.Instance;
            if (rooms == null || !rooms.InMeeting) return;
            CloseAll(false);
            _boardZoom = true;
            rooms.SetPovMode(PovMode.MeetingBoard);
            Sfx.Play("click", 0.4f);
        }

        /// <summary>v5 step 3b: the camera goes to the projector screen (Tab, E on the screen); Tab / E / Esc come back.</summary>
        public void OpenProjector()
        {
            var rooms = RoomsPresenter.Instance;
            if (rooms == null || !rooms.InMeeting) return;
            CloseAll(false);
            _projZoom = true;
            rooms.SetPovMode(PovMode.MeetingProjector);
            Sfx.Play("click", 0.4f);
        }

        public void ToggleProjector() { if (_projZoom) CloseAll(); else OpenProjector(); }

        void LeaveZoom(RoomsPresenter rooms)
        {
            if (!_boardZoom && !_projZoom) return;
            _boardZoom = _projZoom = _projAuto = false;
            rooms.SetPovMode(PovMode.Meeting);
        }

        /// <summary>Back to looking around the table (Esc, the close buttons, E with the folder up).</summary>
        public void CloseAll() { CloseAll(true); }

        void CloseAll(bool sound)
        {
            var rooms = RoomsPresenter.Instance;
            bool folder = _folder.IsOpen;
            _people.Close();
            _folder.Close();
            _ballot.Close();
            if (rooms != null && rooms.Meeting != null) rooms.Meeting.SetFolderHeld(false);
            if (_boardZoom || _projZoom)
            {
                _boardZoom = _projZoom = false;
                if (rooms != null && rooms.InMeeting) rooms.SetPovMode(PovMode.Meeting);
            }
            _projAuto = false;
            if (sound && folder) Sfx.Play("place", 0.5f);
        }

        /// <summary>Esc from UIRoot: puts down what you hold; false when nothing was up (UIRoot opens the menu).</summary>
        public bool Back()
        {
            if (Visible && _pranks.Close()) return true;
            // v5.2: Esc puts the declaration card away (its chip stays; Enter brings it back)
            if (Visible && _declare.Minimise()) return true;
            // card table: the menu by a colleague, then a question on a card, then the raised hand
            if (Visible && _people.Back()) return true;
            if (Visible && !_folder.IsOpen && !_ballot.IsOpen && _hand.Escape()) return true;
            if (!Visible || !(_folder.IsOpen || _ballot.IsOpen || _boardZoom || _projZoom)) return false;
            CloseAll();
            return true;
        }

        // ------------------------------------------------------------------ per frame

        public override void Tick()
        {
            if (!Visible) return;
            Bind();
            var lc = LineClient.I;
            var v = lc != null ? lc.View : null;
            if (v == null) return;
            if (v.WeekId != _week)
            {
                _week = v.WeekId;
                _st.ResetWeek();
                _folder.ResetWeek();
                _ballot.ResetWeek();
                _slide.ResetWeek();
                _hand.ResetWeek();
                _task.ResetWeek();
                _people.ResetWeek();
                _projector.MarkDirty();
                _dirty = true;
                // card table: the manager announces the week's agenda as the match opens (the office did it at the desk)
                string agenda = LaunchArgs.Table && v.Phase == LinePhase.Intro ? PlayText.Agenda(v.Stakes) : null;
                if (agenda != null) _pendingPhaseToast = F("stakes.manager", agenda);
            }
            double now = lc.Now;
            float dt = Time.unscaledDeltaTime;
            HandleKeys(lc, v);
            // (3b polish) the results bar sits under the projector: the zoom leaves room for it at the bottom
            RoomsPresenter.ProjectorRoomBelow = v.Phase == LinePhase.Results ? 0.13f : 0f;
            Ceremony(v, now);
            var rooms = RoomsPresenter.Instance;
            var panel = rooms != null && rooms.Rig != null ? rooms.Rig.Panel : null;
            _ballot.Tick(lc, v, now, dt, panel);
            UpdateStrip(lc, v, now);
            UpdateMic(v);
            UpdatePrompt(lc, v);
            UpdateWorld(lc, v, now, dt, panel);
            bool live = Time.unscaledTime >= _nextLive;
            if (live) _nextLive = Time.unscaledTime + 0.5f;
            bool dirty = _dirty;
            _dirty = false;
            PlaceFolder(dt);
            _folder.Tick(lc, v, now, dirty, live);
            _slide.Tick(lc, v, now, dirty, _projZoom);
            if (MeetingSlide.MockResultsTab != null)
            {
                // (UI mocks: once the room is there)
                OpenReveal(MeetingSlide.MockResultsTab);
                if (_folder.IsOpen) MeetingSlide.MockResultsTab = null;
            }
            _boardHint.Show(_boardZoom);
            if (_boardZoom) _boardHintText.SetText(F("meeting.board_hint", OfficeText.Key(GameInput.Interact)));
            // (3b polish) zoomed in, the way back is written in the projector's own footer: no chip over the slide
            _pjBack.Show(false);
            _projector.Zoomed = _projZoom;
            UpdateProjectorHint(v);
            _strip.Show(!_folder.IsOpen && !_boardZoom && !_projZoom);
            // zoomed in, the corner notes start under the projector's header (its clock); the phase is in the header itself
            _toasts.Host.EnableInClassList("mt-toasts-zoom", _projZoom);
            if (_pendingPhaseToast != null && ScreenFade.Alpha < 0.5f)
            {
                if (!_projZoom) Toast(_pendingPhaseToast, "of-toast-phase", v.Phase == LinePhase.Intro ? 12f : 4f);
                Sfx.Play("phase", 0.5f);
                _pendingPhaseToast = null;
            }
            _toasts.Tick();
            TickTable(lc, v, now);
            _subs.Tick(v, Root, _folder.IsOpen || _ballot.IsOpen || _boardZoom || _projZoom || _pranks.WantsCursor);
            _declare.Tick(lc, v, now, _folder.IsOpen || _ballot.IsOpen || _boardZoom || _projZoom || _pranks.WantsCursor || _pranks.Aiming);
            _pranks.Tick(lc, v, now, UIRoot.I == null || (!UIRoot.I.TextInputFocused && !UIRoot.I.OverlayOpen));
        }

        /// <summary>Card table: the hand, the task card, the people menu and the call HUD (hidden while something else is
        /// in front of you: the folder, the ballot, a zoom, the prank wheel, the declaration card).</summary>
        void TickTable(LineClient lc, LineView v, double now)
        {
            bool on = LaunchArgs.Table;
            bool busy = _folder.IsOpen || _ballot.IsOpen || _boardZoom || _projZoom || _pranks.WantsCursor || _pranks.Aiming || _declare.WantsCursor;
            _seats.Tick(lc, v, Root, !on || busy || v.Phase == LinePhase.Results);
            _task.Tick(lc, v, now, !on || busy);
            _hand.Tick(lc, v, now, !on || busy || _people.Open);
            _people.Tick(lc, v, now, !on || _folder.IsOpen || _ballot.IsOpen || _boardZoom || _projZoom);
        }

        /// <summary>The "Kayıt" card or R during a connected call: the existing recording.</summary>
        public void Record()
        {
            var lc = LineClient.I;
            var v = lc != null ? lc.View : null;
            if (v == null) return;
            Sfx.Play("rec_clunk", 0.7f);
            var m = v.Mine;
            if (!v.Features.RecordingsEnabled) { Toast(T("office.rec_disabled"), "of-toast-warn"); return; }
            if (m.Phone.Status != CallStatus.Connected) { Toast(T("office.rec_not_in_call"), "of-toast-warn"); Sfx.Play("deny", 0.5f); return; }
            if (PlayBlocks.RecordingCurrentCall(v)) { Toast(T("office.rec_already"), null, 3f); return; }
            if (m.RecorderUsesLeft <= 0) { Toast(T("office.rec_empty"), "of-toast-warn"); Sfx.Play("deny", 0.5f); return; }
            Send(LineVerb.Record);
        }

        void HandleKeys(LineClient lc, LineView v)
        {
            if (UIRoot.I != null && (UIRoot.I.TextInputFocused || UIRoot.I.OverlayOpen)) return;
            if (ScreenFade.Alpha > 0.5f) return;
            bool e = Pressed(GameInput.Interact), q = Pressed(GameInput.Computer), tab = Pressed(GameInput.Phone), g = Pressed(GameInput.Prank);
            // v5 Yaramazlıklar: G opens / closes the quick wheel; while it, the word / note card or a note is up the keys are its own
            if (g && v.Features.PranksEnabled && v.Pranks != null) { _pranks.OpenWheel(); Consume(); return; }
            if (_pranks.WheelOpen) return;
            if (_pranks.Reading || _pranks.DialogOpen)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                bool enter = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
                if (e || enter) { _pranks.Primary(); Consume(); }
                return;
            }
            if (_pranks.Aiming)
            {
                // E on a colleague fires (RoomsPresenter raises SeatClicked); E on nothing keeps aiming; Q / Tab give up the aim
                if (e && Rooms.HoveredSeat < 0) { Consume(); return; }
                if (q || tab) _pranks.Close();
                else return;
            }
            // v5.2 prim declaration: while the card is up the arrows, the digits and Enter are its own (Q / Tab / E put it
            // away and do their usual thing); with only the chip left, Enter brings the card back from wherever I am
            if (_declare.Open)
            {
                if (_declare.Keys()) { Consume(); return; }
                if (e || q || tab) _declare.Minimise();
            }
            else if (_declare.Waiting)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                {
                    if (_folder.IsOpen || _ballot.IsOpen || _boardZoom || _projZoom) CloseAll();
                    _declare.Reopen();
                    Consume();
                    return;
                }
            }
            bool table = LaunchArgs.Table;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (table && _people.Open)
            {
                // the menu by a colleague: 1 / 2 / 3 (amounts, Enter, Backspace); E or a right click closes it
                if (_people.Keys(lc, v)) { Consume(); return; }
                if (e || (mouse != null && mouse.rightButton.wasPressedThisFrame)) { _people.Close(); Consume(); return; }
            }
            if (table)
            {
                _people.CallKeys(lc, v);
                if (Pressed(GameInput.Record) && LineClient.IsCallsPhase(v.Phase)) Record();
            }
            if (_folder.IsOpen)
            {
                if (e || q) { CloseAll(); Consume(); }
                else if (tab) { OpenProjector(); Consume(); }
                return;
            }
            if (_ballot.IsOpen)
            {
                if (e) { _ballot.Primary(); Consume(); }
                return;
            }
            if (_boardZoom || _projZoom)
            {
                if (e || (tab && _projZoom)) { CloseAll(); Consume(); }
                else if (tab) { OpenProjector(); Consume(); }
                else if (q) { OpenFolder(); Consume(); }
                return;
            }
            if (table)
            {
                // a bot on my call takes 1 / 2 / 3 (its questions); the hand takes the other digits, Enter, Backspace, Delete
                bool bot = BotCallCard.BotInCall(lc, v) >= 0;
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (bot && kb != null)
                {
                    if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) { BotCallCard.AskKey(lc, v, 0); Consume(); return; }
                    if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) { BotCallCard.AskKey(lc, v, 1); Consume(); return; }
                    if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) { BotCallCard.AskKey(lc, v, 2); Consume(); return; }
                }
                if (_hand.Keys(!bot)) { Consume(); return; }
                if (mouse != null && mouse.rightButton.wasPressedThisFrame && _hand.HasPlayable) { _hand.Raise(!_hand.Raised); Consume(); return; }
                // E with the hand up puts it down
                if (e && _hand.Raised) { _hand.Raise(false); Consume(); return; }
            }
            if (tab) { OpenProjector(); Consume(); return; }
            if (q) { OpenFolder(); Consume(); return; }
            // E with nothing under the crosshair: the paper during a vote, else the folder (nothing is more than a key away);
            // card table: the hand comes up when it has something to play
            if (e && Rooms.HoveredMeeting == MeetingTarget.None && Rooms.HoveredSeat < 0)
            {
                if (MeetingBallot.Available(v) && !(RoomsPresenter.Instance != null && RoomsPresenter.Instance.Meeting.BallotDropping)) OpenBallot();
                else if (table && _hand.HasPlayable) _hand.Raise(true);
                else OpenFolder();
                Consume();
            }
        }

        static void Consume() { RoomsPresenter.UseConsumedFrame = Time.frameCount; }

        static bool Pressed(UnityEngine.InputSystem.InputAction a) { return a != null && a.WasPressedThisFrame(); }

        /// <summary>
        /// v5 step 3b: the desk opening and the results are watched together. When one starts (and nothing is in your hands)
        /// the camera goes to the projector; for the desk opening it comes back to the table when the bundles appear at the
        /// fired colleague's place, so you see the shares slide to the voters. Any key (Tab, E, Esc, Q) takes over.
        /// </summary>
        void Ceremony(LineView v, double now)
        {
            bool ceremony = v.Phase == LinePhase.FinalVerdict || v.Phase == LinePhase.Results;
            if (!ceremony) { _projAuto = false; return; }
            // (decided once the room is there: arriving straight into a ceremony, the first frames have no room yet)
            if (v.PhaseStartTime != _autoKey && RoomsPresenter.Instance != null && RoomsPresenter.Instance.InMeeting)
            {
                _autoKey = v.PhaseStartTime;
                bool late = v.Phase == LinePhase.FinalVerdict && DeskOpening.Time(v, now) > DeskOpening.PileAt - 0.5f;
                if (!late && !NoAutoCamera && !_folder.IsOpen && !_ballot.IsOpen)
                {
                    OpenProjector();
                    _projAuto = true;
                }
            }
            if (_projAuto && v.Phase == LinePhase.FinalVerdict && DeskOpening.Time(v, now) >= DeskOpening.PileAt - 0.35f)
            {
                _projAuto = false;
                if (_projZoom)
                {
                    CloseAll(false);
                    LookAtPayout(v);
                }
            }
        }

        /// <summary>From the seat, over the middle of the table toward the fired colleague's place (the shares slide out
        /// from there to the voters on both sides).</summary>
        public static void LookAtPayout(LineView v)
        {
            var rooms = RoomsPresenter.Instance;
            var f = DeskOpening.Current(v);
            if (rooms == null || rooms.Meeting == null || f == null) return;
            var room = rooms.Meeting;
            var a = room.SeatAnchorOfSlot(f.Player);
            if (a == null) return;
            Vector3 pile = a.position + a.forward * 0.8f + Vector3.up * 0.76f;
            Vector3 centre = room.transform.TransformPoint(new Vector3(0f, 0.76f, -0.15f));
            rooms.AimAt(Vector3.Lerp(pile, centre, 0.7f) + Vector3.up * 0.1f);
        }

        void UpdateStrip(LineClient lc, LineView v, double now)
        {
            _phase.SetText(PlayText.PhaseTitle(v));
            double left = Math.Max(0, v.PhaseEndTime - now);
            _timer.SetText(v.Phase == LinePhase.Abandoned ? "" : UiKit.Clock(left));
            _timer.EnableInClassList("of-timer-low", left < 10 && left > 0 && v.Features.VoteOpen);
            _prim.SetText(F("header.my_prim", v.Mine.Prim));
            bool todo;
            // card table: the office phases have their own line (cards and colleagues instead of the computer and the phone)
            _now.SetText(LaunchArgs.Table && LineClient.IsCallsPhase(v.Phase) ? TableText.Now(lc, v, out todo) : MeetingText.Now(lc, v, _ballot.Cast(v), out todo));
            _strip.EnableInClassList("of-strip-todo", todo);
        }

        void UpdateMic(LineView v)
        {
            bool held = VoiceInput.PushToTalkHeld && (UIRoot.I == null || !UIRoot.I.TextInputFocused);
            _mic.Show(held);
            if (!held) return;
            bool heard = v.Features.OpenVoice || (v.Final != null && v.Final.Defender == v.Me);
            _micText.SetText(T(heard ? "meeting.mic_all" : "meeting.mic_muted"));
            _mic.EnableInClassList("of-mic-alone", !heard);
        }

        void UpdatePrompt(LineClient lc, LineView v)
        {
            var rooms = RoomsPresenter.Instance;
            bool looking = rooms != null && rooms.Mode == PovMode.Meeting && !_folder.IsOpen && !_ballot.IsOpen && !_boardZoom && !_projZoom && !_pranks.WantsCursor
                           && !_declare.WantsCursor && !_people.Open && !_hand.Raised;
            int seat = looking ? Rooms.HoveredSeat : -1;
            var target = looking ? Rooms.HoveredMeeting : MeetingTarget.None;
            // a colleague: name tag (name in their colour, suç and tags, what E does)
            var p = seat >= 0 ? lc.Player(seat) : null;
            if (p != null)
            {
                string sig = "n" + seat + p.Name + p.Blame + p.Candidate + p.Fired + BallotDrops.InBox(v, p) + v.Features.VoteOpen + Loc.Language + (int)_pranks.Armed + _pranks.Aiming
                             + (LaunchArgs.Table ? TableText.Status(v, p.Id, 0, out _) : "");
                if (sig != _promptSig || !_nameTag.IsShown())
                {
                    if (!_nameTag.IsShown()) UiMotion.FadeIn(_nameTag, 0.12f);
                    _promptSig = sig;
                    _nameText.SetText(p.Name);
                    _nameText.style.color = Color.Lerp(PlayerColor(p.ColorIndex), Color.white, 0.4f);
                    _nameInfo.SetText(MeetingText.NameInfo(v, p));
                    bool vote = MeetingBallot.Available(v);
                    string act = _pranks.Aiming ? F("prank.name_act", OfficeText.Key(GameInput.Interact), T("prank." + LinePranks.Id(_pranks.Armed) + ".name"))
                        : vote ? F("meeting.name.act_vote", OfficeText.Key(GameInput.Interact))
                        : LaunchArgs.Table ? F("table.name.act", OfficeText.Key(GameInput.Interact))
                        : v.Features.TextsOpen ? F("meeting.name.act_text", OfficeText.Key(GameInput.Interact)) : "";
                    _nameTag.EnableInClassList("mt-name-aim", _pranks.Aiming);
                    _nameAct.SetText(act);
                    _nameAct.Show(act.Length > 0);
                }
                _nameTag.Show(true);
                _prompt.Show(false);
                return;
            }
            _nameTag.Show(false);
            string text = target != MeetingTarget.None ? MeetingText.Use(target, v) : "";
            bool show = !string.IsNullOrEmpty(text);
            if (show != _prompt.IsShown()) { _prompt.Show(show); if (show) UiMotion.FadeIn(_prompt, 0.12f); }
            if (!show) { _promptSig = null; return; }
            string hot = target == MeetingTarget.Folder ? OfficeText.Key(GameInput.Computer) : target == MeetingTarget.Projector ? OfficeText.Key(GameInput.Phone) : null;
            string psig = "t" + text + hot;
            if (psig == _promptSig) return;
            _promptSig = psig;
            _promptKey.SetText(OfficeText.Key(GameInput.Interact));
            _promptText.SetText(text);
            _promptAlt.SetText(hot != null ? F("office.prompt_hotkey", hot) : "");
            _promptAlt.Show(hot != null);
        }

        /// <summary>
        /// A small note bottom left when the projector shows something the room watches together (a leaked recording, the
        /// defence, the desk opening, the results) and it is not in view: "Projektörde: kayıt dinletiliyor · Tab".
        /// </summary>
        void UpdateProjectorHint(LineView v)
        {
            var rooms = RoomsPresenter.Instance;
            // (the desk opening only while it is counted: then the table is the place to look)
            bool deskOver = _projector.Showing == MeetingProjector.Show.Desk && DeskOpening.Time(v, LineClient.I != null ? LineClient.I.Now : 0) >= DeskOpening.BoxAt;
            bool want = _projector.Live && !deskOver && !_projZoom && !_folder.IsOpen && !_ballot.IsOpen && !_boardZoom && rooms != null && rooms.InMeeting
                        && v.Phase != LinePhase.Results && !ProjectorInView(rooms);
            if (want != _pjHint.IsShown()) { _pjHint.Show(want); if (want) UiMotion.SlideIn(_pjHint, new Vector2(-40f, 0f), 0.25f); }
            if (!want) return;
            string key = _projector.Showing + Loc.Language + OfficeText.Key(GameInput.Phone);
            if (key == _pjHintKey) return;
            _pjHintKey = key;
            _pjHintText.SetText(F("meeting.projector_live." + _projector.Showing, OfficeText.Key(GameInput.Phone)));
        }

        /// <summary>Most of the projected picture is on screen.</summary>
        static bool ProjectorInView(RoomsPresenter rooms)
        {
            Rect r;
            if (!rooms.TryGetScreenRect(PovMode.MeetingProjector, out r)) return false;
            var scr = new Rect(0, 0, Screen.width, Screen.height);
            float x0 = Mathf.Max(r.xMin, scr.xMin), x1 = Mathf.Min(r.xMax, scr.xMax), y0 = Mathf.Max(r.yMin, scr.yMin), y1 = Mathf.Min(r.yMax, scr.yMax);
            if (x1 <= x0 || y1 <= y0) return false;
            float inside = (x1 - x0) * (y1 - y0), all = Mathf.Max(1f, r.width * r.height);
            return inside / all > 0.6f && r.width > Screen.width * 0.12f;
        }

        void UpdateWorld(LineClient lc, LineView v, double now, float dt, PanelSettings panel)
        {
            var rooms = RoomsPresenter.Instance;
            if (rooms == null || rooms.Meeting == null || !rooms.InMeeting) return;
            if (_board.Ensure(rooms.Meeting.Boards, panel)) _board.Update(lc, v);
            if (_projector.Ensure(rooms.Meeting, panel)) _projector.Tick(lc, v, now, dt);
            // everyone without a fresh shared gaze looks at the screen: a recording, the count of a desk, the results
            var show = _projector.Showing;
            rooms.Meeting.SetAttentionProjector(show == MeetingProjector.Show.Tape || show == MeetingProjector.Show.Results
                || (show == MeetingProjector.Show.Desk && DeskOpening.Time(v, now) < DeskOpening.BoxAt));
            MeetingGaze.LookingDown = _folder.IsOpen || _ballot.IsOpen;
            // the camera follows what is open (re-applied after the room re-enters)
            var want = _boardZoom ? PovMode.MeetingBoard : _projZoom ? PovMode.MeetingProjector : PovMode.Meeting;
            if (rooms.Mode != want && rooms.Mode != PovMode.Cutscene) rooms.SetPovMode(want);
        }

        void PlaceFolder(float dt)
        {
            var rooms = RoomsPresenter.Instance;
            var panel = Root.panel;
            if (!_folder.IsOpen || rooms == null || panel == null) return;
            Rect r;
            if (!rooms.Meeting.TryGetFolderScreen(rooms.PovCamera, out r)) return;
            float sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
            var size = panel.visualTree.layout.size;
            float kx = size.x / sw, ky = size.y / sh;
            var pr = new Rect(r.xMin * kx, (sh - r.yMax) * ky, r.width * kx, r.height * ky);
            _folder.Place(pr, rooms.Meeting.FolderProgress > 0.96f, dt);
        }
    }
}
