using System;
using System.Collections.Generic;
using BirimizKovulacak.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static BirimizKovulacak.Game.PlayKit;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Card table (docs/V6_CARD_TABLE.md): the hand at the bottom of the screen. Everything the player can do on their own is
    /// a card: the two choice cards of the task (played face down; until the reveal another card can replace it), the red
    /// "Dosya" cards (Aç / Yırt, each behind a confirmation), the one-use "Kayıt" card (during a connected call) and the
    /// "Kaydı sızdır" cards (meeting and final discussion). A grey card says when a colleague holds a file on me (private).
    /// Lowered, the cards peek from the bottom edge and the mouse looks around; raised (E on nothing, a right click, a digit,
    /// automatically when a task starts) the cursor is free. Keys: 1..N pick, Enter plays, Backspace takes back / cancels,
    /// Delete shreds the picked file. The prim chip stack sits in the bottom-right corner (private).
    /// Every action is an existing verb (<see cref="LineVerb.SubmitTask"/>, FileOpen, FileShred, Record, Leak).
    /// </summary>
    public sealed class TableHand
    {
        enum Kind { Choice, Record, Leak, File, OnMe }

        sealed class Card
        {
            public Kind Kind;
            public int Choice = -1, CallId = -1, Other = -1;
            public LineFileView File;
            public bool Playable, Played, Recording;
        }

        readonly MeetingUi _ui;
        public readonly VisualElement Root;
        readonly VisualElement _row, _confirmBox, _chips, _stack;
        readonly Label _hint, _chipNum, _confirmText;
        readonly Button _confirmYes, _confirmNo;
        readonly List<Card> _cards = new List<Card>();
        readonly List<Card> _playable = new List<Card>();
        int _selected = -1, _confirm, _taskNumber = -1, _chipCount = -1, _pending = -1;
        bool _raised, _swap, _shown;
        string _sig;
        double _taskStart = double.NaN;

        /// <summary>The hand is up (the cursor belongs to the cards).</summary>
        public bool Raised => _raised && _shown;
        public bool HasPlayable => _playable.Count > 0;
        /// <summary>UI mocks: the card picked (index among the playable cards).</summary>
        public int Selected => _selected;

        public TableHand(MeetingUi ui, VisualElement parent)
        {
            _ui = ui;
            Root = Box("tb-hand").AddTo(parent);
            Root.pickingMode = PickingMode.Ignore;
            _confirmBox = Box("tb-confirm").AddTo(Root);
            _confirmText = Bold("", "tb-confirm-text").AddTo(_confirmBox);
            var yesNo = Box("tb-confirm-row").AddTo(_confirmBox);
            _confirmYes = Btn("", () => Confirm(), "pl-danger", "pl-big").AddTo(yesNo);
            _confirmNo = Btn(T("files.no") + "  (" + T("table.key.back") + ")", () => { _confirm = 0; _sig = null; }, "pl-big").AddTo(yesNo);
            _confirmBox.Show(false);
            _hint = Bold("", "tb-hint").NoPick().AddTo(Root);
            _row = Box("tb-row").AddTo(Root);
            _row.pickingMode = PickingMode.Ignore;
            // ---- prim: a chip stack and the number, bottom right (only I see it)
            _chips = Box("tb-chips").NoPick().AddTo(parent);
            _stack = Box("tb-chip-stack").NoPick().AddTo(_chips);
            _chipNum = Title("", "tb-chip-num").NoPick().AddTo(_chips);
            Root.Show(false);
            _chips.Show(false);
        }

        public void ResetWeek() { _selected = -1; _pending = -1; _confirm = 0; _raised = false; _swap = false; _taskNumber = -1; _sig = null; _taskStart = double.NaN; }

        public void Raise(bool on)
        {
            if (on && _playable.Count == 0) on = false;
            if (on == _raised) return;
            _raised = on;
            if (!on) { _confirm = 0; }
            else if (_selected < 0 && _playable.Count > 0) _selected = 0;
            Sfx.Play(on ? "pickup" : "place", 0.35f);
            _sig = null;
        }

        // ------------------------------------------------------------------ cards

        void Collect(LineClient lc, LineView v)
        {
            _cards.Clear();
            int me = lc.MySlot;
            var t = v.Task;
            var m = v.Mine;
            var f = v.Features;
            if (t != null && v.Phase == LinePhase.TaskPlay)
            {
                int[] order = t.Kind == TaskKind.WeekendShift ? new[] { LineChoice.Volunteer, LineChoice.Skip } : new[] { 0, 1 };
                foreach (int ch in order)
                    _cards.Add(new Card { Kind = Kind.Choice, Choice = ch, Playable = true, Played = t.Submitted && t.MyChoice == ch && !_swap });
            }
            // (the recorder only matters while calls are possible: the office phases)
            if (f.RecordingsEnabled && m.RecorderUsesLeft > 0 && LineClient.IsCallsPhase(v.Phase))
            {
                bool inCall = m.Phone.Status == CallStatus.Connected;
                _cards.Add(new Card { Kind = Kind.Record, Playable = inCall && !PlayBlocks.RecordingCurrentCall(v) && f.CallsOpen, Recording = PlayBlocks.RecordingCurrentCall(v) });
            }
            if (f.RecordingsEnabled && v.Phase != LinePhase.Results)
                foreach (var r in m.Recorded)
                    if (!r.Leaked) _cards.Add(new Card { Kind = Kind.Leak, CallId = r.CallId, Other = r.Other, Playable = f.LeakOpen });
            if (f.FilesOpen && m.Files != null)
            {
                foreach (var file in m.Files)
                    if (file.Holder == me && file.State == LineFileState.Held) _cards.Add(new Card { Kind = Kind.File, File = file, Playable = true });
                foreach (var file in m.Files)
                    if (file.Target == me && file.State == LineFileState.Held) _cards.Add(new Card { Kind = Kind.OnMe, File = file });
            }
            _playable.Clear();
            foreach (var c in _cards) if (c.Playable) _playable.Add(c);
            if (_selected >= _playable.Count) _selected = _playable.Count - 1;
            if (_playable.Count == 0) { _selected = -1; _raised = false; _confirm = 0; }
        }

        Card SelectedCard => _selected >= 0 && _selected < _playable.Count ? _playable[_selected] : null;

        public void Select(int index)
        {
            // (a card that is not in the hand yet: the view of this frame has not been read; picked after the next read)
            if (index >= 0 && index >= _playable.Count) { _pending = index; return; }
            if (index < 0) return;
            if (_selected != index) { _confirm = 0; Sfx.Play("click", 0.4f); }
            _selected = index;
            if (!_raised) Raise(true);
            _sig = null;
        }

        /// <summary>Enter / a click on the picked card: play it (a file asks first).</summary>
        public void Play()
        {
            var c = SelectedCard;
            var lc = LineClient.I;
            var v = lc != null ? lc.View : null;
            if (c == null || v == null) return;
            switch (c.Kind)
            {
                case Kind.Choice:
                    if (c.Played) { Raise(false); return; }
                    Send(LineVerb.SubmitTask, a: c.Choice);
                    Sfx.Play("place", 0.7f);
                    _swap = false;
                    Raise(false);
                    break;
                case Kind.Record:
                    _ui.Record();
                    Raise(false);
                    break;
                case Kind.Leak:
                    Send(LineVerb.Leak, a: c.CallId);
                    Sfx.Play("rec_clunk", 0.6f);
                    Raise(false);
                    break;
                case Kind.File:
                    if (_confirm == 0) { _confirm = 1; Sfx.Play("click", 0.4f); }
                    else Confirm();
                    break;
            }
            _sig = null;
        }

        void Confirm()
        {
            var c = SelectedCard;
            if (c == null || c.Kind != Kind.File || _confirm == 0) return;
            if (_confirm == 2) PlayBlocks.ShredFile(c.File);
            else PlayBlocks.OpenFile(c.File); // (the projector stamps it with its own thud)
            _confirm = 0;
            Raise(false);
            _sig = null;
        }

        /// <summary>Delete on a picked file: shred it (asks first).</summary>
        public void Shred()
        {
            var c = SelectedCard;
            if (c == null || c.Kind != Kind.File) return;
            _confirm = 2;
            Sfx.Play("click", 0.4f);
            _sig = null;
        }

        /// <summary>Backspace: cancel a question, else take the played task card back into the hand (the other card is picked;
        /// the face-down card stays on the table until another one is played).</summary>
        public bool Back()
        {
            if (_confirm != 0) { _confirm = 0; _sig = null; return true; }
            var lc = LineClient.I;
            var v = lc != null ? lc.View : null;
            var t = v != null ? v.Task : null;
            if (v != null && v.Phase == LinePhase.TaskPlay && t != null && t.Submitted && !_swap)
            {
                _swap = true;
                Collect(lc, v);
                for (int i = 0; i < _playable.Count; i++)
                    if (_playable[i].Kind == Kind.Choice && _playable[i].Choice != t.MyChoice) _selected = i;
                if (!_raised) Raise(true);
                Sfx.Play("pickup", 0.5f);
                _sig = null;
                return true;
            }
            return false;
        }

        /// <summary>Esc: a question first, then the raised hand goes down.</summary>
        public bool Escape()
        {
            if (_confirm != 0) { _confirm = 0; _sig = null; return true; }
            if (_raised) { Raise(false); return true; }
            return false;
        }

        /// <summary>Hand keys (digits, Enter, Backspace, Delete). Digits are skipped while a bot in my call takes 1 / 2 / 3.</summary>
        public bool Keys(bool digits)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null || !_shown) return false;
            if (digits)
            {
                var top = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key, kb.digit6Key, kb.digit7Key, kb.digit8Key, kb.digit9Key };
                var pad = new[] { kb.numpad1Key, kb.numpad2Key, kb.numpad3Key, kb.numpad4Key, kb.numpad5Key, kb.numpad6Key, kb.numpad7Key, kb.numpad8Key, kb.numpad9Key };
                for (int i = 0; i < top.Length; i++)
                    if (top[i].wasPressedThisFrame || pad[i].wasPressedThisFrame)
                    {
                        if (i < _playable.Count) { Select(i); return true; }
                        return false;
                    }
            }
            bool enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
            if (enter && _raised && SelectedCard != null) { Play(); return true; }
            if (kb.backspaceKey.wasPressedThisFrame && Back()) return true;
            if (kb.deleteKey.wasPressedThisFrame && _raised && SelectedCard != null && SelectedCard.Kind == Kind.File) { Shred(); return true; }
            return false;
        }

        // ------------------------------------------------------------------ per frame

        public void Tick(LineClient lc, LineView v, double now, bool hidden)
        {
            // a task starts: the hand comes up by itself (the cursor is free to pick a card)
            if (v.Phase == LinePhase.TaskPlay && v.Task != null && v.PhaseStartTime != _taskStart)
            {
                _taskStart = v.PhaseStartTime;
                _swap = false;
                _selected = -1;
                if (_taskNumber != v.Task.Number && !v.Task.Submitted) { _taskNumber = v.Task.Number; _raised = true; }
            }
            if (v.Phase != LinePhase.TaskPlay) _swap = false;
            Collect(lc, v);
            if (_pending >= 0)
            {
                if (_pending < _playable.Count) { _selected = _pending; _raised = true; _confirm = 0; }
                _pending = -1;
                _sig = null;
            }
            if (_raised && _selected < 0 && _playable.Count > 0) _selected = 0;
            bool show = !hidden && _cards.Count > 0 && v.Phase != LinePhase.Results;
            if (show != _shown)
            {
                _shown = show;
                Root.Show(show);
                if (show) UiMotion.SlideIn(Root, new Vector2(0f, 60f), 0.25f);
                if (!show) { _raised = false; _confirm = 0; }
            }
            UpdateChips(v, hidden);
            if (!show) return;
            string sig = Signature(lc, v);
            if (sig == _sig) return;
            _sig = sig;
            Build(lc, v);
        }

        string Signature(LineClient lc, LineView v)
        {
            var sb = new System.Text.StringBuilder(96);
            sb.Append(Loc.Language).Append('|').Append((int)v.Phase).Append('|').Append(_raised).Append(_selected).Append(_confirm).Append(_swap);
            if (v.Task != null) sb.Append("|t").Append(v.Task.Number).Append(v.Task.Submitted).Append(v.Task.MyChoice);
            foreach (var c in _cards)
                sb.Append('|').Append((int)c.Kind).Append(c.Choice).Append(c.CallId).Append(c.Playable).Append(c.Played).Append(c.Recording)
                  .Append(c.File != null ? c.File.Target + ":" + (int)c.File.Task + ":" + c.File.Holder : "");
            return sb.ToString();
        }

        void Build(LineClient lc, LineView v)
        {
            Root.EnableInClassList("tb-hand-up", _raised);
            _row.Clear();
            int key = 0;
            foreach (var c in _cards)
            {
                int index = c.Playable ? key++ : -1;
                var el = BuildCard(lc, v, c, index);
                el.AddTo(_row);
            }
            // hint over the cards: what the keys do now
            var sel = SelectedCard;
            string hint;
            if (_confirm != 0 && sel != null && sel.Kind == Kind.File) hint = T("table.hand.hint.confirm");
            else if (!_raised) hint = _playable.Count > 1 ? F("table.hand.hint.lowered", OfficeText.Key(GameInput.Interact), _playable.Count)
                : _playable.Count == 1 ? F("table.hand.hint.lowered_one", OfficeText.Key(GameInput.Interact)) : "";
            else if (sel != null && sel.Kind == Kind.File) hint = T("table.hand.hint.file");
            else if (sel != null && sel.Kind == Kind.Choice && sel.Played) hint = F("table.hand.hint.played", PlayText.Choice(v.Task.Kind, sel.Choice));
            else if (_swap && v.Task != null) hint = F("table.hand.hint.swap", PlayText.Choice(v.Task.Kind, v.Task.MyChoice));
            else if (sel != null && sel.Kind == Kind.Record) hint = T("table.hand.hint.rec");
            else hint = _playable.Count > 1 ? F("table.hand.hint.pick", _playable.Count) : T("table.hand.hint.pick_one");
            _hint.SetText(hint);
            _hint.Show(hint.Length > 0);
            // the file question sits over the hand
            bool ask = _confirm != 0 && sel != null && sel.Kind == Kind.File;
            _confirmBox.Show(ask);
            if (ask)
            {
                var f = sel.File;
                _confirmText.SetText(_confirm == 2 ? F("table.card.file.confirm_shred", Name(f.Target), PlayText.Task(f.Task))
                    : F("table.card.file.confirm_open", Name(f.Target), f.Blame, PlayText.Task(f.Task)));
                _confirmYes.text = T(_confirm == 2 ? "table.card.file.yes_shred" : "files.yes_open") + "  (Enter)";
                _confirmBox.EnableInClassList("tb-confirm-shred", _confirm == 2);
            }
        }

        VisualElement BuildCard(LineClient lc, LineView v, Card c, int index)
        {
            bool sel = index >= 0 && index == _selected && _raised;
            var card = Box("tb-card").Cls(KindClass(c), c.Playable ? null : "tb-card-off", sel ? "tb-card-sel" : null, c.Played ? "tb-card-played" : null);
            card.RegisterCallback<ClickEvent>(e =>
            {
                // (the Aç / Yırt buttons on a picked file handle their own click)
                var hit = e.target as VisualElement;
                if (index < 0 || hit is Button || (hit != null && hit.GetFirstAncestorOfType<Button>() != null)) return;
                if (_selected == index && _raised) Play();
                else Select(index);
                e.StopPropagation();
            });
            card.RegisterCallback<PointerEnterEvent>(_ => { if (_raised) card.AddToClassList("tb-card-hover"); });
            card.RegisterCallback<PointerLeaveEvent>(_ => card.RemoveFromClassList("tb-card-hover"));
            var head = Box("tb-card-head").NoPick().AddTo(card);
            if (index >= 0) UiKit.KeyCap((index + 1).ToString(), "tb-card-key").NoPick().AddTo(head);
            Bold(Loc.Upper(T("table.hand.kicker." + KindId(c.Kind))), "tb-card-kicker").NoPick().AddTo(head);
            var art = Box("tb-card-art").NoPick().AddTo(card);
            var t = v.Task;
            var cfg = lc.Config;
            string title, rule, number = null;
            switch (c.Kind)
            {
                case Kind.Choice:
                    UiArt.ApplyIcon(art, TableText.ChoiceArt(t.Kind, c.Choice));
                    title = PlayText.Choice(t.Kind, c.Choice);
                    rule = TableText.ChoiceRule(t, cfg, c.Choice);
                    number = TableText.ChoiceNumber(t, cfg, c.Choice);
                    if (TableText.Bad(t.Kind, c.Choice)) card.AddToClassList("tb-card-bad");
                    break;
                case Kind.Record:
                    UiArt.ApplyIcon(art, "icons_v3/recording");
                    title = T("table.card.rec.title");
                    rule = c.Recording ? T("office.phone.recording_on") : T(c.Playable ? "table.card.rec.rule_call" : "table.card.rec.rule");
                    number = F("table.card.rec.left", v.Mine.RecorderUsesLeft);
                    break;
                case Kind.Leak:
                    UiArt.ApplyIcon(art, "icons_v3/record_app");
                    title = F("focus.leak_btn", Name(c.Other));
                    rule = c.Playable ? F("table.card.leak.rule", Mathf.RoundToInt(cfg.LeakSeconds)) : T("table.card.leak.later");
                    break;
                case Kind.File:
                    UiArt.ApplyIcon(art, "icons_v3/warning_letter");
                    title = F("table.card.file.title", Name(c.File.Target));
                    rule = F("table.card.file.rule", PlayText.Task(c.File.Task), c.File.Blame);
                    number = F("table.card.blame", c.File.Blame);
                    break;
                default:
                    UiArt.ApplyIcon(art, "icons_v3/blame");
                    title = F("table.card.onme.title", Name(c.File.Holder));
                    rule = F("table.card.onme.rule", PlayText.Task(c.File.Task), c.File.Blame);
                    break;
            }
            Bold(title, "tb-card-title").NoPick().AddTo(card);
            Text(rule, "tb-card-rule").NoPick().AddTo(card);
            if (!string.IsNullOrEmpty(number)) Title(number, "tb-card-num").NoPick().AddTo(card);
            if (c.Played)
            {
                var back = Box("tb-card-back").NoPick().AddTo(card);
                UiArt.Apply(back, "cards/card_back");
                Bold(Loc.Upper(T("table.hand.played")), "tb-card-back-text").NoPick().AddTo(back);
                Text(title, "tb-card-back-sub").NoPick().AddTo(back);
            }
            // a picked file shows its two actions on the card (mouse)
            if (sel && c.Kind == Kind.File && _confirm == 0)
            {
                var row = Box("tb-card-acts").AddTo(card);
                Btn(T("table.card.file.open"), () => { _confirm = 1; _sig = null; }, "pl-danger", "pl-small").AddTo(row);
                Btn(T("table.card.file.shred"), () => { _confirm = 2; _sig = null; }, "pl-small").AddTo(row);
            }
            return card;
        }

        static string KindId(Kind k)
        {
            switch (k)
            {
                case Kind.Choice: return "task";
                case Kind.Record: return "rec";
                case Kind.Leak: return "leak";
                case Kind.File: return "file";
                default: return "onme";
            }
        }

        static string KindClass(Card c) { return "tb-card-" + KindId(c.Kind); }

        void UpdateChips(LineView v, bool hidden)
        {
            bool show = !hidden && v.Phase != LinePhase.Results;
            if (_chips.IsShown() != show) _chips.Show(show);
            if (!show) return;
            int prim = Math.Max(0, v.Mine.Prim);
            if (prim == _chipCount) return;
            bool up = _chipCount >= 0 && prim > _chipCount;
            _chipCount = prim;
            _stack.Clear();
            // one chip per prim up to 12, then fives (a taller stack is a richer seat)
            int chips = prim <= 12 ? prim : 12 + Math.Min(8, (prim - 12 + 4) / 5);
            for (int i = 0; i < chips; i++)
            {
                var chip = Box("tb-chip", i >= 12 ? "tb-chip-five" : (i % 2 == 0 ? null : "tb-chip-alt")).NoPick().AddTo(_stack);
                chip.style.bottom = i * 7f;
                chip.style.left = ((i * 37) % 7 - 3) * 1f;
            }
            _stack.style.height = 26f + Math.Max(0, chips - 1) * 7f;
            _chipNum.SetText(F("table.chips", prim));
            if (up) UiMotion.Pulse(_chips, 0.12f, 0.3f);
        }
    }

    /// <summary>
    /// Card table: the task card. When a task starts the manager announces it: the card comes up big in the middle of the
    /// screen ("Müşteri Bonusu · havuz 6", the level, "Ortağın: X"), then moves to the left edge and stays there for the task,
    /// its reveal and the break: who has played (face-down cards on the table, public), my card, and at the reveal my
    /// group-mates' cards flipping with my payout (the group only; others see nothing of them). The shift's roster is public.
    /// </summary>
    public sealed class TableTask
    {
        public readonly VisualElement Root;
        readonly VisualElement _art, _flips, _body;
        readonly Label _kicker, _title, _stake, _level;
        double _key = double.NaN, _bigUntil, _flipAt = double.NaN;
        string _sig;
        bool _shown;
        readonly List<VisualElement> _minis = new List<VisualElement>();
        readonly List<bool> _flipped = new List<bool>();

        /// <summary>UI mocks: keep the card big in the middle.</summary>
        public static bool MockBig;

        public TableTask(VisualElement parent)
        {
            Root = Box("tb-task").NoPick().AddTo(parent);
            var top = Box("tb-task-top").NoPick().AddTo(Root);
            _art = Box("tb-task-art").NoPick().AddTo(top);
            var names = Box("tb-task-names").NoPick().AddTo(top);
            _kicker = Bold("", "tb-task-kicker").NoPick().AddTo(names);
            _title = Title("", "tb-task-title").NoPick().AddTo(names);
            var stakeRow = Box("tb-task-stake-row").NoPick().AddTo(Root);
            _stake = Title("", "tb-task-stake").NoPick().AddTo(stakeRow);
            _level = Bold("", "tb-task-level").NoPick().AddTo(stakeRow);
            _body = Box("tb-task-body").NoPick().AddTo(Root);
            _flips = Box("tb-flips").NoPick().AddTo(Root);
            Root.Show(false);
        }

        public void ResetWeek() { _key = double.NaN; _sig = null; _flipAt = double.NaN; }

        public void Tick(LineClient lc, LineView v, double now, bool hidden)
        {
            var t = v.Task;
            bool show = !hidden && t != null && (v.Phase == LinePhase.TaskPlay || v.Phase == LinePhase.TaskReveal || v.Phase == LinePhase.Break);
            if (show != _shown)
            {
                _shown = show;
                Root.Show(show);
                if (show) UiMotion.PopIn(Root, 0.3f, 0f, 0.85f);
            }
            if (!show) return;
            if (v.PhaseStartTime != _key)
            {
                _key = v.PhaseStartTime;
                // the manager announces a new task: big in the middle for a moment
                if (v.Phase == LinePhase.TaskPlay) _bigUntil = Time.unscaledTime + 3.4f;
                if (v.Phase == LinePhase.TaskReveal) _flipAt = Time.unscaledTime + 0.7f;
                _sig = null;
            }
            Root.EnableInClassList("tb-task-big", MockBig || Time.unscaledTime < _bigUntil);
            string sig = Signature(lc, v);
            if (sig != _sig) { _sig = sig; Build(lc, v); }
            Flip();
        }

        string Signature(LineClient lc, LineView v)
        {
            var t = v.Task;
            var sb = new System.Text.StringBuilder(64);
            sb.Append(Loc.Language).Append((int)v.Phase).Append(t.Number).Append(t.Kind).Append(t.Submitted).Append(t.MyChoice).Append(t.Revealed).Append(t.MyPayout);
            foreach (var p in v.Players) sb.Append(p.Submitted ? 's' : '-');
            foreach (var c in t.Choices) sb.Append(c.Player).Append(':').Append(c.Choice).Append(',');
            foreach (int r in t.Roster) sb.Append('r').Append(r);
            return sb.ToString();
        }

        void Build(LineClient lc, LineView v)
        {
            var t = v.Task;
            var c = lc.Config;
            int me = lc.MySlot;
            UiArt.Apply(_art, TableText.TaskArt(t.Kind));
            _kicker.SetText(Loc.Upper(F("table.task.kicker", t.Number + 1, LineTasks.Count)));
            _title.SetText(PlayText.Task(t.Kind));
            _stake.SetText(TableText.Stake(t, c));
            string level = TableText.Level(v.Stakes, t.Kind);
            _level.SetText(level ?? "");
            _level.Show(level != null);
            _level.EnableInClassList("tb-level-big", v.Stakes != null && v.Stakes.Level(t.Kind) == LineStakes.Big);
            _body.Clear();
            var partners = TableText.Partners(lc, v);
            if (t.Kind == TaskKind.WeekendShift) Line(_body, F("table.task.everyone", t.Needed >= 0 ? t.Needed : LineConfig.ShiftNeeded(v.Players.Count)), "tb-task-line");
            else if (partners.Count > 0) Bold(F(partners.Count > 1 ? "table.task.partners" : "table.task.partner", PlayText.Names(partners)), "tb-task-partner").NoPick().AddTo(_body);
            if (v.Phase == LinePhase.TaskPlay)
            {
                int down = 0, all = 0;
                foreach (var p in v.Players) { if (p.Fired) continue; all++; if (p.Id == me ? t.Submitted : p.Submitted) down++; }
                Line(_body, F("table.task.down", down, all), "tb-task-line");
                if (t.Submitted) Bold(F("table.task.mine", PlayText.Choice(t.Kind, t.MyChoice)), "tb-task-mine").NoPick().AddTo(_body);
                else Line(_body, F("table.task.none", PlayText.Choice(t.Kind, 0)), "tb-task-line", "tb-task-warn");
                _flips.Clear(); _minis.Clear(); _flipped.Clear();
                return;
            }
            if (!t.Revealed) { _flips.Clear(); _minis.Clear(); _flipped.Clear(); return; }
            // ---- reveal: my group-mates' cards flip (the shift: everyone's choice is public anyway)
            _flips.Clear(); _minis.Clear(); _flipped.Clear();
            var shown = new List<LineChoiceView>();
            foreach (var ch in t.Choices) if (ch.Player != me && (t.Kind == TaskKind.WeekendShift || partners.Contains(ch.Player))) shown.Add(ch);
            if (shown.Count > 0)
            {
                Bold(Loc.Upper(T(t.Kind == TaskKind.WeekendShift ? "table.task.flip_all" : shown.Count > 1 ? "table.task.flip_many" : "table.task.flip")), "tb-flips-kicker").NoPick().AddTo(_flips);
                var row = Box("tb-flips-row").NoPick().AddTo(_flips);
                foreach (var ch in shown)
                {
                    var mini = Box("tb-mini").NoPick().AddTo(row);
                    mini.userData = ch;
                    var face = Box("tb-mini-face", TableText.Bad(t.Kind, ch.Choice) ? "tb-mini-bad" : "tb-mini-good").NoPick().AddTo(mini);
                    Bold(Name(ch.Player), "tb-mini-name").NoPick().AddTo(face);
                    Text(PlayText.Choice(t.Kind, ch.Choice), "tb-mini-choice").NoPick().AddTo(face);
                    var back = Box("tb-mini-back").NoPick().AddTo(mini);
                    UiArt.Apply(back, "cards/card_back");
                    Bold(Name(ch.Player), "tb-mini-back-name").NoPick().AddTo(back);
                    bool done = double.IsNaN(_flipAt) || Time.unscaledTime > _flipAt + 0.6;
                    face.Show(done); back.Show(!done);
                    _minis.Add(mini);
                    _flipped.Add(done);
                }
            }
            if (t.MyPayout >= 0) Bold(F("table.task.payout", t.MyPayout), "tb-task-payout").NoPick().AddTo(_body);
            if (t.Kind == TaskKind.WeekendShift)
            {
                Line(_body, F("table.task.roster", PlayText.Names(t.Roster), t.Roster.Count, t.Needed >= 0 ? t.Needed : LineConfig.ShiftNeeded(v.Players.Count)), "tb-task-line");
                string shortShift = PlayText.ShiftShort(t, c, v.Players.Count);
                if (shortShift != null) Line(_body, shortShift, "tb-task-line", "tb-task-bad");
            }
            else Line(_body, T("table.task.others_gone"), "tb-task-line", "tb-task-dim");
            if (t.Takers >= 0) Line(_body, F("task.public_takers", t.Takers), "tb-task-line", "tb-task-dim");
        }

        /// <summary>The mini cards turn over one after another (a squeeze to nothing, then the face grows back).</summary>
        void Flip()
        {
            if (double.IsNaN(_flipAt) || _minis.Count == 0) return;
            float now = Time.unscaledTime;
            for (int i = 0; i < _minis.Count; i++)
            {
                float start = (float)_flipAt + i * 0.35f;
                float k = Mathf.Clamp01((now - start) / 0.5f);
                var mini = _minis[i];
                float sx = Mathf.Abs(Mathf.Cos(k * Mathf.PI));
                mini.style.scale = new Scale(new Vector3(Mathf.Max(0.02f, sx), 1f, 1f));
                bool face = k >= 0.5f;
                if (face != _flipped[i])
                {
                    _flipped[i] = face;
                    if (mini.childCount >= 2) { mini[0].Show(face); mini[1].Show(!face); }
                    if (face) Sfx.Play("click", 0.5f);
                }
            }
        }

        static Label Line(VisualElement p, string text, params string[] cls) { return Text(text, cls).NoPick().AddTo(p); }
    }
}
