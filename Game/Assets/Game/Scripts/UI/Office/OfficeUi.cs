using System;
using System.Collections.Generic;
using BirimizKovulacak.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static BirimizKovulacak.Game.PlayKit;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// v5 office layer (docs/V5_INTERACTION.md §2, §4, step 1): everything on screen while the player is in their own
    /// office (Intro, tasks, breaks, crisis calls). Permanently only a thin top strip (phase, timer, prim, recorder
    /// tapes, one "Şimdi: …" line); toasts in a corner (texts, prim received, missed calls, phase changes); the
    /// incoming-call card; the use prompt under the crosshair. Opens the desk objects: the computer
    /// (<see cref="OfficeComputer"/>, Q / E on the monitor), the desk phone (<see cref="OfficePhone"/>, Tab / E on
    /// the phone), the cork board zoom (E) and the cassette recorder (R / E). Y / N answer / decline from anywhere.
    /// Step 2: the Petty Cash box, the Weekend Shift roster and the drawer's prim stack (<see cref="OfficeObjects"/>:
    /// E on the object, or the computer's Görev app shortcut).
    /// Drives the camera through <see cref="RoomsPresenter"/> (computer and phone sit you down; Esc goes back).
    /// </summary>
    public sealed class OfficeUi : UiKit.Screen
    {
        public enum Focus { None, Computer, Phone, Board, CashBox, Roster, Drawer }

        public static OfficeUi I { get; private set; }

        readonly VisualElement _strip, _call, _ring, _toasts, _prompt, _boardHint, _mic, _tapes;
        readonly Label _phase, _timer, _prim, _now, _callText, _callTime, _callRec, _ringName, _ringHint, _ringTime, _promptKey, _promptText, _promptAlt, _micText;
        readonly OfficeComputer _computer;
        readonly OfficePhone _phone;
        readonly OfficeObjects _objects;
        readonly BotCallCard _botCard;
        /// <summary>Shared rooms: Kasa Sayımı's panel, prompt, hold ring, notice and cards (docs/V6_SHARED_ROOMS.md).</summary>
        readonly RoomHud _count;
        readonly CorkBoard _board = new CorkBoard();
        readonly PlayState _st = new PlayState();
        readonly ToastStack _toastStack;
        Focus _focus;
        bool _bound, _dirty = true, _ringLoop, _backLoop;
        int _week = int.MinValue, _tapeCount = -1;
        CallStatus _lastStatus;
        int _lastOther = LineIds.None, _lastCall = LineIds.None;
        bool _lastRecording;
        float _nextLive;
        DeskTarget _promptFor = DeskTarget.None;
        string _promptSig;

        public Focus Current => _focus;
        /// <summary>The computer, the phone panel or a task object's card is open: the cursor is free.</summary>
        public bool WantsCursor => _focus == Focus.Computer || _focus == Focus.Phone || _focus == Focus.CashBox || _focus == Focus.Roster;
        public bool PhoneOpen => _focus == Focus.Phone;
        public OfficeComputer Computer => _computer;
        /// <summary>The office's local selections (transfer target, the file waiting for its confirmation, …).</summary>
        public PlayState State => _st;

        public OfficeUi(VisualElement parent) : base(parent, "of-screen")
        {
            I = this;
            var sheet = Resources.Load<StyleSheet>("ui/styles/play");
            if (sheet != null) Root.styleSheets.Add(sheet);
            var office = Resources.Load<StyleSheet>("ui/styles/office");
            if (office != null) Root.styleSheets.Add(office);
            Root.pickingMode = PickingMode.Ignore;
            _st.Dirty = () => _dirty = true;
            _st.Toast = t => Toast(t, "of-toast-warn");

            // the computer and the phone sit under the HUD
            _computer = new OfficeComputer(this, Root, _st);
            _st.FocusMessageField = _computer.FocusField;
            _phone = new OfficePhone(this, Root);
            _objects = new OfficeObjects(this, Root);

            // ---- top strip
            _strip = Box("of-strip").NoPick().AddTo(Root);
            var main = Box("of-strip-main").NoPick().AddTo(_strip);
            _phase = Bold("", "of-phase").NoPick().AddTo(main);
            _timer = Title("", "of-timer").NoPick().AddTo(main);
            Box("of-sep").NoPick().AddTo(main);
            _prim = Bold("", "of-prim").NoPick().AddTo(main);
            Box("of-sep").NoPick().AddTo(main);
            _tapes = Box("of-tapes").NoPick().AddTo(main);
            var nowRow = Box("of-now-row").NoPick().AddTo(_strip);
            Bold(T("office.now_label"), "of-now-label").NoPick().AddTo(nowRow);
            _now = Text("", "of-now").NoPick().AddTo(nowRow);

            // ---- call pill (dialing / connected) and the incoming call card
            _call = Box("of-call").NoPick().AddTo(Root);
            Box("of-call-dot").NoPick().AddTo(_call);
            _callText = Bold("", "of-call-text").NoPick().AddTo(_call);
            _callTime = Title("", "of-call-time").NoPick().AddTo(_call);
            _callRec = Bold(T("office.phone.rec"), "of-call-rec").NoPick().AddTo(_call);
            _call.Show(false);
            _ring = Box("of-ring").NoPick().AddTo(Root);
            var ringTop = Box("of-ring-top").NoPick().AddTo(_ring);
            Box("of-ring-bell").NoPick().AddTo(ringTop);
            _ringName = Title("", "of-ring-name").NoPick().AddTo(ringTop);
            _ringTime = Bold("", "of-ring-time").NoPick().AddTo(ringTop);
            _ringHint = Bold("", "of-ring-hint").NoPick().AddTo(_ring);
            _ring.Show(false);
            // ---- v5 bot talk: the bot's lines and the question buttons while on the phone with a bot
            _botCard = new BotCallCard(Root);

            // ---- mic (push-to-talk held)
            _mic = Box("of-mic").NoPick().AddTo(Root);
            Box("of-mic-dot").NoPick().AddTo(_mic);
            _micText = Bold("", "of-mic-text").NoPick().AddTo(_mic);
            _mic.Show(false);

            // ---- toasts (top right, under the strip)
            _toastStack = new ToastStack(Root);
            _toasts = _toastStack.Host;

            // ---- use prompt under the crosshair, board hint
            _prompt = Box("of-prompt").NoPick().AddTo(Root);
            _promptKey = UiKit.KeyCap("E", "of-prompt-key").NoPick().AddTo(_prompt);
            _promptText = Bold("", "of-prompt-text").NoPick().AddTo(_prompt);
            _promptAlt = Text("", "of-prompt-alt").NoPick().AddTo(_prompt);
            _prompt.Show(false);
            _boardHint = Box("of-board-hint").NoPick().AddTo(Root);
            Bold(T("office.board_hint"), "of-board-hint-text").NoPick().AddTo(_boardHint);
            _boardHint.Show(false);
            _count = new RoomHud(Root);
        }

        static bool InShared => RoomsPresenter.Instance != null && RoomsPresenter.Instance.InShared;

        // ------------------------------------------------------------------ lifecycle

        protected override void OnShow() { _dirty = true; _objects.OnShow(); }

        protected override void OnHide()
        {
            CloseFocus(false);
            StopLoops();
            _prompt.Show(false);
        }

        void StopLoops()
        {
            if (_ringLoop) { _ringLoop = false; Sfx.StopLoop("desk_ring"); }
            if (_backLoop) { _backLoop = false; Sfx.StopLoop("ringback"); }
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
            Rooms.DeskClicked += OnDesk;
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
            if (_bound) Rooms.DeskClicked -= OnDesk;
            _bound = false;
            _board.Release();
            _objects.Release();
            StopLoops();
            return true;
        }

        void OnView(LineView o, LineView n) { if (!Detached()) _dirty = true; }

        void OnMessages(IReadOnlyList<LineMessage> list)
        {
            if (Detached()) return;
            _dirty = true;
            var lc = LineClient.I;
            if (!Visible || lc == null) return;
            foreach (var m in list)
            {
                if (m.From == lc.MySlot || m.Kind == MessageKind.MeetingChat) continue;
                string text = BotSpeech.MessageText(m);
                if (text.Length > 70) text = text.Substring(0, 68) + "…";
                string who = m.Kind == MessageKind.System ? T("msg.system") : Name(m.From) + ":";
                Toast(who + " " + text + "  ·  " + F("office.toast_open_messages", OfficeText.Key(GameInput.Computer)), "of-toast-msg", 6f);
                Sfx.Play("email_ding", 0.7f);
            }
        }

        void OnEvent(LineEvent e)
        {
            if (Detached()) return;
            _dirty = true;
            var lc = LineClient.I;
            int me = lc != null ? lc.MySlot : -1;
            if (lc != null) _objects.OnEvent(e, me, lc.Config);
            _count.OnEvent(e, me);
            if (!Visible) return;
            switch (e.Type)
            {
                case LineEventType.TransferReceived:
                    Toast(PlayText.Event(e, me), "of-toast-money", 6f);
                    Sfx.Play("complete", 0.6f);
                    break;
                case LineEventType.MissedCall:
                    Toast(PlayText.Event(e, me), "of-toast-call", 6f);
                    break;
                case LineEventType.CallBusy:
                    Toast(F("office.toast_busy", Name(e.Target)), "of-toast-call");
                    Sfx.Play("busy", 0.7f);
                    break;
                case LineEventType.CallConnected:
                    Sfx.Play("call_connect", 0.8f);
                    break;
                case LineEventType.CallEnded:
                {
                    var reason = (CallEndReason)e.A;
                    Sfx.Play("call_end", 0.7f);
                    if (reason == CallEndReason.Missed && _lastStatus == CallStatus.Ringing) Toast(F("office.toast_missed_in", Name(e.Actor)), "of-toast-call", 6f);
                    else if (reason == CallEndReason.Missed && _lastStatus == CallStatus.Dialing) Toast(F("office.toast_no_answer", Name(e.Actor)), "of-toast-call");
                    else if (reason == CallEndReason.Declined && _lastStatus == CallStatus.Dialing) Toast(F("office.toast_declined", Name(e.Actor)), "of-toast-call");
                    else if (reason == CallEndReason.HungUp && _lastStatus == CallStatus.Connected) Toast(F("office.toast_call_over", Name(e.Actor)), "of-toast-call", 3.5f);
                    break;
                }
                case LineEventType.FileOpened:
                case LineEventType.FileShredded:
                case LineEventType.FileNotice:
                case LineEventType.BlameAdded:
                case LineEventType.Presence:
                {
                    string line = PlayText.Event(e, me);
                    if (line != null) Toast(line, e.Type == LineEventType.Presence ? null : "of-toast-warn", e.Type == LineEventType.Presence ? 5f : 7f);
                    if (e.Type == LineEventType.FileOpened) Sfx.Play("stamp", 0.6f);
                    // (my own shredding already made its noise when I confirmed it)
                    if (e.Type == LineEventType.FileNotice || e.Type == LineEventType.FileShredded && e.Actor != me) Sfx.Play("shred", 0.6f);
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
            if (to == LinePhase.None)
            {
                // the match closed: nothing of it stays on screen (v5 step 3b: also the toasts, e.g. the partner card)
                CloseFocus(false); _pendingPhaseToast = null; _pendingPartnerToast = null; _hintTask = -1; _objects.Reset(); _count.Reset();
                _toastStack.Clear();
                BotSpeech.ClearTranscript();
                return;
            }
            var lc = LineClient.I;
            var v = lc != null ? lc.View : null;
            if (v == null || !LineClient.IsCallsPhase(to)) return;
            // an office phase never follows itself: the same phase again (a re-sent view) is not news
            if (from == to) return;
            _objects.OnPhase(to, lc, v);
            if (to == LinePhase.Intro) return; // the strip says what to do; the manager's agenda line comes with the week (Tick)
            _pendingPhaseToast = PlayText.PhaseTitle(v);
            if (_focus == Focus.Computer) _computer.MarkDirty();
            // v5 step 3a: a pair / trio task starts: who your partner is and how to call them
            var partners = OfficeText.Partners(lc, v);
            // (shared rooms: the room's own intro card names the partner)
            if (to == LinePhase.TaskPlay && partners.Count > 0 && !(v.Task != null && (v.Task.Kind == TaskKind.CashCount || v.Task.Kind == TaskKind.ClientOffer)))
            {
                var names = new System.Text.StringBuilder();
                foreach (int id in partners)
                {
                    if (names.Length > 0) names.Append(", ");
                    names.Append(Name(id));
                    var pl = lc.Player(id);
                    if (pl != null && pl.IsBot) names.Append(" (").Append(T("players.bot")).Append(')');
                }
                _pendingPartnerToast = F(partners.Count > 1 ? "office.partner.toast_many" : "office.partner.toast", names.ToString(), OfficeText.Key(GameInput.Phone));
            }
        }

        string _pendingPhaseToast, _pendingPartnerToast;
        int _hintTask = -1;
        bool _hintThisMatch;
        /// <summary>UI mocks: show the partner-call hint whatever the matches-played counter says.</summary>
        public static bool MockHint;
        const string PrefMatches = "v5.matches_played";

        /// <summary>The partner-call hint is for a player's first three matches (PlayerPrefs counter, not counted for
        /// UI mocks and automated players).</summary>
        void CountMatch(LineView v)
        {
            if (LineMockDriver.Active || LaunchArgs.Current.Bot) { _hintThisMatch = false; return; }
            // once per match (a language switch rebuilds this screen)
            string key = v.MatchId + "#" + v.WeekId;
            if (key == s_countedMatch) { _hintThisMatch = s_hintThisMatch; return; }
            s_countedMatch = key;
            int played = PlayerPrefs.GetInt(PrefMatches, 0);
            _hintThisMatch = s_hintThisMatch = played < 3;
            PlayerPrefs.SetInt(PrefMatches, played + 1);
            PlayerPrefs.Save();
        }

        static string s_countedMatch;
        static bool s_hintThisMatch;

        /// <summary>15 s into a pair task without having called anyone: "you can call your partner and bargain (Tab)".</summary>
        void PartnerHint(LineClient lc, LineView v, double now)
        {
            if (!(_hintThisMatch || MockHint) || v.Phase != LinePhase.TaskPlay || v.Task == null || _hintTask == v.Task.Number) return;
            if (now - v.PhaseStartTime < 15.0 || v.Mine.Phone.Status != CallStatus.Idle) return;
            var partners = OfficeText.Partners(lc, v);
            bool human = false;
            foreach (int id in partners) { var pl = lc.Player(id); if (pl != null && pl.Connected && !pl.IsBot) human = true; }
            if (!human) return;
            foreach (var c in v.Mine.CallLog) if (c.Outgoing && c.Start >= v.PhaseStartTime - 0.5) { _hintTask = v.Task.Number; return; }
            _hintTask = v.Task.Number;
            Toast(F("office.partner.hint", OfficeText.Key(GameInput.Phone)), "of-toast-partner", 9f);
            Sfx.Play("toast", 0.5f);
        }

        // ------------------------------------------------------------------ desk objects

        void OnDesk(DeskTarget t)
        {
            if (Detached() || !Visible) return;
            switch (t)
            {
                case DeskTarget.Monitor: OpenComputer(); break;
                case DeskTarget.Phone: OpenPhone(); break;
                case DeskTarget.Recorder: Record(); break;
                case DeskTarget.Board: OpenBoard(); break;
                case DeskTarget.Drawer: OpenObject(Focus.Drawer); break;
                case DeskTarget.CashBox: OpenObject(Focus.CashBox); break;
                case DeskTarget.Roster: OpenObject(Focus.Roster); break;
            }
        }

        public void OpenComputer(OfficeComputer.App? app = null)
        {
            var rooms = RoomsPresenter.Instance;
            if (rooms == null || rooms.InMeeting) return;
            if (_focus == Focus.Phone) _phone.Close();
            _focus = Focus.Computer;
            rooms.SetPovMode(PovMode.Monitor);
            _computer.Open(app ?? _computer.Current);
            Sfx.Play("click", 0.5f);
        }

        public void OpenPhone()
        {
            var rooms = RoomsPresenter.Instance;
            if (rooms == null || rooms.InMeeting) return;
            if (_focus == Focus.Computer) _computer.Close();
            var lc = LineClient.I;
            var v = lc != null ? lc.View : null;
            bool idle = v != null && v.Mine.Phone.Status == CallStatus.Idle;
            // v5 step 3a: the task partner is preselected (E / Enter calls them); never an automatic call
            int select = -1;
            if (idle && v.Features.CallsOpen)
                foreach (int id in OfficeText.Partners(lc, v)) { var pl = lc.Player(id); if (pl != null && pl.Connected) { select = id; break; } }
            _focus = Focus.Phone;
            rooms.SetPovMode(PovMode.Phone);
            _phone.Open(select);
            if (idle) Sfx.Play("offhook", 0.7f);
        }

        public void OpenBoard()
        {
            var rooms = RoomsPresenter.Instance;
            if (rooms == null || rooms.InMeeting || rooms.InShared) return;
            _computer.Close();
            _phone.Close();
            _focus = Focus.Board;
            rooms.SetPovMode(PovMode.Board);
        }

        /// <summary>v5 step 2: the Petty Cash box, the Weekend Shift roster or the drawer in front of you (camera eases to
        /// it; the computer's Görev app uses this as its one-click shortcut, so nobody has to walk).</summary>
        public void OpenObject(Focus f)
        {
            var rooms = RoomsPresenter.Instance;
            if (rooms == null || rooms.InMeeting) return;
            if (f != Focus.CashBox && f != Focus.Roster && f != Focus.Drawer || rooms.InShared) return;
            var lc = LineClient.I;
            var v = lc != null ? lc.View : null;
            if (f == Focus.CashBox && (rooms.Office == null || !OfficeObjects.CashTask(v))) { Toast(T("office.cash.not_here"), "of-toast-warn"); Sfx.Play("deny", 0.5f); return; }
            _computer.Close();
            _phone.Close();
            _focus = f;
            if (v != null) _objects.SyncNow(lc, v, f); // the box may not be on the desk yet in the frame the task starts
            rooms.SetPovMode(f == Focus.CashBox ? PovMode.CashBox : f == Focus.Roster ? PovMode.Roster : PovMode.Drawer);
            Sfx.Play(f == Focus.Drawer ? "drawer_slide" : f == Focus.CashBox ? "lid_open" : "click", 0.6f);
            _objects.MarkDirty();
        }

        /// <summary>The object that plays this task (Petty Cash: the box, Weekend Shift: the roster).</summary>
        public void OpenTaskObject(TaskKind kind)
        {
            if (kind == TaskKind.PettyCash) OpenObject(Focus.CashBox);
            else if (kind == TaskKind.WeekendShift) OpenObject(Focus.Roster);
        }

        /// <summary>Back to looking around the office (Esc, the close buttons).</summary>
        public void CloseFocus() { CloseFocus(true); }

        void CloseFocus(bool camera)
        {
            if (_focus == Focus.None) return;
            var was = _focus;
            _focus = Focus.None;
            _computer.Close();
            _phone.Close();
            var rooms = RoomsPresenter.Instance;
            if (camera && rooms != null && !rooms.InMeeting) rooms.SetPovMode(PovMode.Office);
            if (was == Focus.Phone)
            {
                var v = LineClient.I != null ? LineClient.I.View : null;
                if (v != null && v.Mine.Phone.Status == CallStatus.Idle) Sfx.Play("place", 0.6f);
            }
            if (camera && was == Focus.CashBox) Sfx.Play("lid_close", 0.6f);
            if (camera && was == Focus.Drawer) Sfx.Play("drawer_slide", 0.45f);
        }

        /// <summary>Esc from UIRoot: closes the open desk object; false when nothing was open (UIRoot opens the menu).</summary>
        public bool Back()
        {
            if (!Visible || _focus == Focus.None) return false;
            CloseFocus();
            return true;
        }

        /// <summary>R / the recorder's red key / the phone's record button.</summary>
        public void Record()
        {
            var lc = LineClient.I;
            var v = lc != null ? lc.View : null;
            var rooms = RoomsPresenter.Instance;
            if (v == null) return;
            if (rooms != null && rooms.Office != null) rooms.Office.PressRecord();
            Sfx.Play("rec_clunk", 0.7f);
            var m = v.Mine;
            if (!v.Features.RecordingsEnabled) { Toast(T("office.rec_disabled"), "of-toast-warn"); return; }
            if (m.Phone.Status != CallStatus.Connected) { Toast(T("office.rec_not_in_call"), "of-toast-warn"); Sfx.Play("deny", 0.5f); return; }
            if (PlayBlocks.RecordingCurrentCall(v)) { Toast(T("office.rec_already"), null, 3f); return; }
            if (m.RecorderUsesLeft <= 0) { Toast(T("office.rec_empty"), "of-toast-warn"); Sfx.Play("deny", 0.5f); return; }
            Send(LineVerb.Record);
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
                _computer.ResetWeek();
                _lastRecording = false;
                _dirty = true;
                _hintTask = -1;
                CountMatch(v);
                // the manager announces the week's agenda ("Haftanın gündemi") as the match opens
                string agenda = v.Phase == LinePhase.Intro ? PlayText.Agenda(v.Stakes) : null;
                if (agenda != null) _pendingPhaseToast = F("stakes.manager", agenda);
            }
            double now = lc.Now;
            float dt = Time.unscaledDeltaTime;
            if (!LineClient.IsCallsPhase(v.Phase) && _focus != Focus.None) CloseFocus(false);
            // shared rooms: the desk's objects stayed in the office
            if (InShared && (_focus == Focus.Board || _focus == Focus.CashBox || _focus == Focus.Roster || _focus == Focus.Drawer)) CloseFocus(false);
            // "Elektrik Kesildi": in the dark the phone and the computer stay shut (their screens are all names)
            bool dark = RoomHud.DarkNow;
            if (dark && (_focus == Focus.Computer || _focus == Focus.Phone)) CloseFocus(false);
            HandleKeys(lc, v);
            SyncCamera();
            UpdateStrip(lc, v, now);
            UpdateCall(lc, v, now);
            UpdateMic(v);
            UpdatePrompt(v);
            UpdateWorld(lc, v);
            bool live = Time.unscaledTime >= _nextLive;
            if (live) _nextLive = Time.unscaledTime + 0.5f;
            bool dirty = _dirty;
            _dirty = false;
            PlaceComputer(dt);
            _computer.Tick(lc, v, now, dirty, live);
            _phone.Tick(lc, v, now, dirty, live);
            _botCard.SetPlace(_focus == Focus.Phone ? BotCallCard.Place.Phone : _hudOs ? BotCallCard.Place.Os : BotCallCard.Place.Hud);
            _botCard.Tick(lc, v, _focus != Focus.Board && _focus != Focus.CashBox && _focus != Focus.Roster && !dark);
            _objects.Tick(lc, v, now, dirty, live, _focus);
            _count.Tick(lc, v, InShared, _focus != Focus.None || (UIRoot.I != null && (UIRoot.I.OverlayOpen || UIRoot.I.TextInputFocused)) || ScreenFade.Alpha > 0.5f);
            _boardHint.Show(_focus == Focus.Board);
            _strip.Show(_focus != Focus.Computer && _focus != Focus.Board && !RoomHud.DarkNow);
            // in the dark the HUD shows only the blackout's countdown: no names, no colours (the call, the ring card, the toasts)
            dark = RoomHud.DarkNow;
            if (dark) { if (_call.IsShown()) _call.Show(false); if (_ring.IsShown()) _ring.Show(false); _mic.EnableInClassList("of-mic-alone", false); }
            if (_toasts.IsShown() == dark) _toasts.Show(!dark);
            if (_pendingPhaseToast != null && ScreenFade.Alpha < 0.5f)
            {
                Toast(_pendingPhaseToast, "of-toast-phase", v.Phase == LinePhase.Intro ? 12f : 4f);
                Sfx.Play("phase", 0.5f);
                _pendingPhaseToast = null;
            }
            if (_pendingPartnerToast != null && _pendingPhaseToast == null && ScreenFade.Alpha < 0.5f)
            {
                Toast(_pendingPartnerToast, "of-toast-partner", 8f);
                _pendingPartnerToast = null;
            }
            PartnerHint(lc, v, now);
            // the box can vanish under the open card (Petty Cash is over): nothing left to look at
            var office = RoomsPresenter.Instance != null ? RoomsPresenter.Instance.Office : null;
            if (_focus == Focus.CashBox && office != null && !office.CashBoxShown) CloseFocus();
            TickToasts();
        }

        void HandleKeys(LineClient lc, LineView v)
        {
            if (UIRoot.I != null && (UIRoot.I.TextInputFocused || UIRoot.I.OverlayOpen)) return;
            if (ScreenFade.Alpha > 0.5f) return;
            var ph = v.Mine.Phone;
            bool dark = RoomHud.DarkNow;
            if (Pressed(GameInput.Computer) && !dark) { if (_focus == Focus.Computer) CloseFocus(); else OpenComputer(); }
            if (Pressed(GameInput.Phone) && !dark) { if (_focus == Focus.Phone) CloseFocus(); else OpenPhone(); }
            if (Pressed(GameInput.Record) && !_count.WantsR) Record();
            if (Pressed(GameInput.AnswerCall) && ph.Status == CallStatus.Ringing) lc.Send(LineVerb.Answer);
            if (Pressed(GameInput.HangUp))
            {
                if (ph.Status == CallStatus.Ringing) lc.Send(LineVerb.Decline);
                else if (ph.Status == CallStatus.Connected || ph.Status == CallStatus.Dialing) lc.Send(LineVerb.HangUp);
                else if (_focus == Focus.Phone) CloseFocus();
            }
            if (_focus == Focus.Phone)
            {
                // the selected contact (the task partner first): E or Enter calls, ↑ / ↓ choose
                var kb = UnityEngine.InputSystem.Keyboard.current;
                bool enter = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
                if (Pressed(GameInput.Interact) || enter) _phone.CallSelected(v);
                if (kb != null && kb.upArrowKey.wasPressedThisFrame) _phone.MoveSelection(-1);
                if (kb != null && kb.downArrowKey.wasPressedThisFrame) _phone.MoveSelection(1);
            }
            // v5 bot talk: 1 / 2 / 3 ask the bot in my call (the bubble shows the questions)
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (keys != null && ph.Status == CallStatus.Connected)
            {
                if (keys.digit1Key.wasPressedThisFrame || keys.numpad1Key.wasPressedThisFrame) BotCallCard.AskKey(lc, v, 0);
                if (keys.digit2Key.wasPressedThisFrame || keys.numpad2Key.wasPressedThisFrame) BotCallCard.AskKey(lc, v, 1);
                if (keys.digit3Key.wasPressedThisFrame || keys.numpad3Key.wasPressedThisFrame) BotCallCard.AskKey(lc, v, 2);
            }
            if (_focus == Focus.Board && Pressed(GameInput.Interact)) CloseFocus();
            else if ((_focus == Focus.CashBox || _focus == Focus.Roster || _focus == Focus.Drawer) && Pressed(GameInput.Interact)) _objects.Primary(_focus, lc, v);
        }

        static bool Pressed(UnityEngine.InputSystem.InputAction a) { return a != null && a.WasPressedThisFrame(); }

        /// <summary>The office camera follows what is open (re-applied after the world re-enters the office).</summary>
        void SyncCamera()
        {
            var rooms = RoomsPresenter.Instance;
            if (rooms == null || rooms.InMeeting || rooms.Mode == PovMode.Cutscene) return;
            var want = _focus == Focus.Computer ? PovMode.Monitor : _focus == Focus.Phone ? PovMode.Phone : _focus == Focus.Board ? PovMode.Board
                : _focus == Focus.CashBox ? PovMode.CashBox : _focus == Focus.Roster ? PovMode.Roster : _focus == Focus.Drawer ? PovMode.Drawer : PovMode.Office;
            if (rooms.Mode != want) rooms.SetPovMode(want);
        }

        void UpdateStrip(LineClient lc, LineView v, double now)
        {
            _phase.SetText(PlayText.PhaseTitle(v));
            double left = Math.Max(0, v.PhaseEndTime - now);
            _timer.SetText(UiKit.Clock(left));
            _timer.EnableInClassList("of-timer-low", left < 10 && left > 0);
            _prim.SetText(F("header.my_prim", v.Mine.Prim));
            int tapes = v.Features.RecordingsEnabled ? Math.Max(0, v.Mine.RecorderUsesLeft) : -1;
            if (tapes != _tapeCount)
            {
                _tapeCount = tapes;
                _tapes.Clear();
                _tapes.Show(tapes >= 0);
                if (tapes >= 0)
                {
                    Bold(T("office.tapes"), "of-tapes-label").NoPick().AddTo(_tapes);
                    int max = Math.Max(1, Math.Max(tapes, lc.Config.RecorderUses));
                    for (int i = 0; i < Math.Min(max, 3); i++)
                    {
                        var c = Box("of-cassette", i < tapes ? null : "of-cassette-used").NoPick().AddTo(_tapes);
                        Box("of-cassette-reel").NoPick().AddTo(c);
                        Box("of-cassette-reel").NoPick().AddTo(c);
                    }
                }
            }
            bool todo;
            string text = OfficeText.Now(lc, v, out todo);
            string onMe = v.Phase == LinePhase.Break && v.Task != null && v.Task.Kind == TaskKind.PettyCash ? OfficeObjects.FileOnMeText(v, lc.MySlot, lc.Config) : null;
            if (onMe != null) text = onMe;
            _now.SetText(text);
            _strip.EnableInClassList("of-strip-todo", todo);
        }

        void UpdateCall(LineClient lc, LineView v, double now)
        {
            var ph = v.Mine.Phone;
            // the incoming call card: visible anywhere in the office (also over the computer)
            bool ringing = ph.Status == CallStatus.Ringing;
            bool card = ringing && _focus != Focus.Phone && !RoomHud.DarkNow;
            if (card != _ring.IsShown())
            {
                _ring.Show(card);
                if (card) { UiMotion.PopIn(_ring, 0.25f, 0f, 0.8f); Sfx.Play("toast", 0.6f); }
            }
            if (ringing)
            {
                _ringName.SetText(F("office.ring_title", Name(ph.Other)));
                _ringHint.SetText(F("office.ring_hint", OfficeText.Key(GameInput.AnswerCall), OfficeText.Key(GameInput.HangUp)));
                _ringTime.SetText(UiKit.Clock(Math.Max(0, ph.RingUntil - now)));
                _ring.EnableInClassList("of-ring-pulse", Mathf.Repeat((float)now, 1f) < 0.5f);
            }
            // the ring sound comes from the phone on the desk
            var rooms = RoomsPresenter.Instance;
            Vector3 phonePos = rooms != null && rooms.InShared && rooms.PovCamera != null ? rooms.PovCamera.transform.position
                : rooms != null && rooms.Office != null && rooms.Office.Phone != null ? rooms.Office.Phone.position : Vector3.zero;
            if (ringing) { Sfx.LoopAt("desk_ring", "ringtone", phonePos, 0.75f, true); _ringLoop = true; }
            else if (_ringLoop) { _ringLoop = false; Sfx.StopLoop("desk_ring"); }
            bool dialing = ph.Status == CallStatus.Dialing;
            if (dialing && !_backLoop) { _backLoop = true; Sfx.LoopAt("ringback", "ringback", Vector3.zero, 0.35f, false); }
            else if (!dialing && _backLoop) { _backLoop = false; Sfx.StopLoop("ringback"); }

            // the call pill (dialing / talking), hidden while the phone panel shows the same
            bool pill = (ph.Status == CallStatus.Connected || dialing) && _focus != Focus.Phone && _focus != Focus.Board && !RoomHud.DarkNow;
            _call.Show(pill);
            bool rec = PlayBlocks.RecordingCurrentCall(v);
            if (pill)
            {
                _callText.SetText(dialing ? F("office.call_dialing", Name(ph.Other)) : F("office.call_talking", Name(ph.Other)));
                _callTime.SetText(dialing ? UiKit.Clock(Math.Max(0, ph.RingUntil - now)) : UiKit.Clock(Math.Max(0, now - ph.Since)));
                _callRec.Show(rec);
                _call.EnableInClassList("of-call-dialing", dialing);
            }
            if (rec && !_lastRecording && !RoomHud.DarkNow) { Toast(F("office.rec_started", Name(ph.Other)), "of-toast-rec", 5f); }
            _lastRecording = rec;
            if (ph.Status != _lastStatus || ph.Other != _lastOther || ph.CallId != _lastCall) _dirty = true;
            _lastStatus = ph.Status; _lastOther = ph.Other; _lastCall = ph.CallId;
        }

        void UpdateMic(LineView v)
        {
            bool held = VoiceInput.PushToTalkHeld && (UIRoot.I == null || !UIRoot.I.TextInputFocused);
            _mic.Show(held);
            if (!held) return;
            var ph = v.Mine.Phone;
            bool heard = ph.Status == CallStatus.Connected;
            // (in the dark: no name)
            _micText.SetText(RoomHud.DarkNow ? T("dark.mic") : heard ? F("office.mic_heard", Name(ph.Other)) : T("office.mic_nobody"));
            _mic.EnableInClassList("of-mic-alone", !heard);
        }

        void UpdatePrompt(LineView v)
        {
            var rooms = RoomsPresenter.Instance;
            DeskTarget d = rooms != null && rooms.Mode == PovMode.Office && _focus == Focus.None ? Rooms.Hovered : DeskTarget.None;
            string text = d != DeskTarget.None ? OfficeText.Use(d, v) : "";
            bool show = !string.IsNullOrEmpty(text);
            if (show != _prompt.IsShown()) _prompt.Show(show);
            if (!show) { _promptFor = DeskTarget.None; return; }
            string hot = OfficeText.Hotkey(d);
            string sig = text + "|" + hot;
            if (sig == _promptSig && d == _promptFor) return;
            _promptSig = sig;
            if (d != _promptFor) UiMotion.FadeIn(_prompt, 0.12f);
            _promptFor = d;
            _promptKey.SetText(OfficeText.Key(GameInput.Interact));
            _promptText.SetText(text);
            _promptAlt.SetText(hot != null ? F("office.prompt_hotkey", hot) : "");
            _promptAlt.Show(hot != null);
        }

        /// <summary>World state that belongs to the office UI: the handset goes up while the phone panel is open, the cork board.</summary>
        void UpdateWorld(LineClient lc, LineView v)
        {
            var rooms = RoomsPresenter.Instance;
            if (rooms == null || rooms.Office == null) return;
            if (_board.Ensure(rooms.Office.CorkSurface, rooms.Rig != null ? rooms.Rig.Panel : null)) _board.Update(lc, v);
        }

        void PlaceComputer(float dt)
        {
            if (!_computer.IsOpen) { LayoutHud(null); return; }
            var rooms = RoomsPresenter.Instance;
            var panel = Root.panel;
            if (rooms == null || panel == null) return;
            if (!rooms.TryGetScreenRect(PovMode.Monitor, out var r)) return;
            float sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
            var size = panel.visualTree.layout.size;
            float kx = size.x / sw, ky = size.y / sh;
            // screen pixels (origin bottom-left) -> panel units (origin top-left)
            var pr = new Rect(r.xMin * kx, (sh - r.yMax) * ky, r.width * kx, r.height * ky);
            // near the end of the ease the projected screen already matches: let the desktop fade in then
            bool settled = rooms.Mode == PovMode.Monitor && rooms.Rig.BlendProgress > 0.9f;
            _computer.Place(pr, settled, dt);
            LayoutHud(_computer.Shown ? pr : (Rect?)null);
        }

        bool _hudOs;

        /// <summary>While the computer is on screen the toasts and the call pill move into the desktop's right column
        /// (under the sticky note) and the incoming-call card above the taskbar, so they never cover the app window.</summary>
        void LayoutHud(Rect? os)
        {
            bool on = os.HasValue;
            if (!on && !_hudOs) return;
            _hudOs = on;
            _toasts.EnableInClassList("of-toasts-os", on);
            _call.EnableInClassList("of-call-os", on);
            _ring.EnableInClassList("of-ring-os", on);
            if (!on)
            {
                foreach (var e in new[] { _toasts, _call, _ring, _botCard.Root })
                {
                    e.style.left = StyleKeyword.Null; e.style.top = StyleKeyword.Null; e.style.right = StyleKeyword.Null; e.style.bottom = StyleKeyword.Null;
                }
                return;
            }
            var r = os.Value;
            var size = Root.layout.size;
            float colX = r.xMax - 18f - 300f;
            float y = r.y + 262f;
            _call.style.left = colX; _call.style.top = y; _call.style.right = StyleKeyword.Auto;
            if (_call.IsShown()) y += 52f;
            // the bot's speech bubble under the call pill, in the same column
            _botCard.Root.style.left = colX; _botCard.Root.style.top = y; _botCard.Root.style.right = StyleKeyword.Auto;
            if (_botCard.Shown) y += Mathf.Max(120f, _botCard.Root.layout.height + 10f);
            _toasts.style.left = colX; _toasts.style.top = y; _toasts.style.right = StyleKeyword.Auto;
            _ring.style.top = StyleKeyword.Auto;
            _ring.style.bottom = Mathf.Max(20f, size.y - r.yMax + 78f);
        }

        // ------------------------------------------------------------------ toasts

        public void Toast(string text, string kind = null, float seconds = 5f) { _toastStack.Show(text, kind, seconds); }

        void TickToasts() { _toastStack.Tick(); }
    }
}
