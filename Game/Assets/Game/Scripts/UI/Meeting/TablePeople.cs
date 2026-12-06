using System;
using BirimizKovulacak.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static BirimizKovulacak.Game.PlayKit;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Card table (docs/V6_CARD_TABLE.md): the second verb, "click a colleague". E or a left click on a seated colleague opens
    /// a small menu by their name: <b>Ara</b> (the existing call verbs; "Kapat" while I talk to them, "Cevapla" while they ring
    /// me), <b>Prim gönder</b> 1 / 2 / 3 / 5 with a confirmation (the existing transfer) and <b>Mesaj</b> (the folder's chat,
    /// addressed to them). Keys 1 / 2 / 3 in the menu, Enter / Backspace in the confirmation, Esc closes.
    /// Also the call HUD that the office phone used to show: the incoming call card (Y / N or its buttons), the call pill
    /// (dialing / talking, the time, REC), the ring sounds and the bot's speech bubble (<see cref="BotCallCard"/>).
    /// While two colleagues talk their characters hold the handset at the ear (LineWorldDriver, public line board); what is
    /// said stays private (voice as before).
    /// </summary>
    public sealed class TablePeople
    {
        readonly MeetingUi _ui;
        readonly VisualElement _menu, _menuDot, _acts, _call, _ring, _ringRow;
        readonly Label _menuName, _menuStatus, _menuFoot, _callText, _callTime, _callRec, _callHint, _ringName, _ringTime, _ringHint;
        readonly BotCallCard _botCard;
        int _target = LineIds.None, _mode, _amount;
        string _sig;
        bool _ringLoop, _backLoop, _lastRecording;
        CallStatus _lastStatus;
        int _lastOther = LineIds.None, _lastCall = LineIds.None;
        static readonly int[] Amounts = { 1, 2, 3, 5 };

        public bool Open => _target >= 0;
        public int Target => _target;
        public bool WantsCursor => Open;

        public TablePeople(MeetingUi ui, VisualElement parent)
        {
            _ui = ui;
            // ---- the people menu (by the crosshair)
            _menu = Box("tb-people").AddTo(parent);
            var head = Box("tb-people-head").NoPick().AddTo(_menu);
            _menuDot = Box("tb-people-dot").NoPick().AddTo(head);
            var names = Box("tb-people-names").NoPick().AddTo(head);
            _menuName = Title("", "tb-people-name").NoPick().AddTo(names);
            _menuStatus = Text("", "tb-people-status").NoPick().AddTo(names);
            var x = new Button(() => Close()) { text = "×" }.Cls("os-win-close");
            x.AddTo(head);
            _acts = Box("tb-people-acts").AddTo(_menu);
            _menuFoot = Text("", "tb-people-foot").NoPick().AddTo(_menu);
            _menu.Show(false);

            // ---- call pill and the incoming call card (same look as the office)
            _call = Box("of-call", "tb-call").NoPick().AddTo(parent);
            Box("of-call-dot").NoPick().AddTo(_call);
            _callText = Bold("", "of-call-text").NoPick().AddTo(_call);
            _callTime = Title("", "of-call-time").NoPick().AddTo(_call);
            _callRec = Bold(T("office.phone.rec"), "of-call-rec").NoPick().AddTo(_call);
            _callHint = Text("", "tb-call-hint").NoPick().AddTo(_call);
            _call.Show(false);
            _ring = Box("of-ring", "tb-ring").AddTo(parent);
            var ringTop = Box("of-ring-top").NoPick().AddTo(_ring);
            Box("of-ring-bell").NoPick().AddTo(ringTop);
            _ringName = Title("", "of-ring-name").NoPick().AddTo(ringTop);
            _ringTime = Bold("", "of-ring-time").NoPick().AddTo(ringTop);
            _ringHint = Bold("", "of-ring-hint").NoPick().AddTo(_ring);
            _ringRow = Box("tb-ring-row").AddTo(_ring);
            Btn(T("phone.answer") + "  (" + OfficeText.Key(GameInput.AnswerCall) + ")", () => Send(LineVerb.Answer), "pl-primary", "pl-big").AddTo(_ringRow);
            Btn(T("phone.decline") + "  (" + OfficeText.Key(GameInput.HangUp) + ")", () => Send(LineVerb.Decline), "pl-danger", "pl-big").AddTo(_ringRow);
            _ring.Show(false);
            _botCard = new BotCallCard(parent);
        }

        public void ResetWeek() { Close(); }

        // ------------------------------------------------------------------ menu

        public void OpenFor(int slot)
        {
            var lc = LineClient.I;
            if (lc == null || slot < 0 || slot == lc.MySlot || lc.Player(slot) == null) return;
            bool was = Open;
            _target = slot;
            _mode = 0;
            _sig = null;
            _menu.Show(true);
            if (!was) UiMotion.PopIn(_menu, 0.18f, 0f, 0.9f);
            Sfx.Play("click", 0.45f);
        }

        public void Close()
        {
            if (!Open) return;
            _target = LineIds.None;
            _mode = 0;
            _menu.Show(false);
        }

        /// <summary>UI mocks: the amounts (1) or the question for <paramref name="amount"/> prim (2).</summary>
        public void MockMode(int mode, int amount) { if (!Open) return; _mode = mode; _amount = amount; _sig = null; }

        /// <summary>Esc: the amounts / the question step back first.</summary>
        public bool Back()
        {
            if (!Open) return false;
            if (_mode > 0) { _mode = _mode == 2 ? 1 : 0; _sig = null; return true; }
            Close();
            return true;
        }

        bool CanCall(LineView v, out string why)
        {
            why = null;
            var ph = v.Mine.Phone;
            if (!v.Features.CallsOpen) { why = T("phone.closed"); return false; }
            if (ph.Status != CallStatus.Idle && ph.Other != _target) { why = T("table.people.busy_me"); return false; }
            bool free;
            TableText.Status(v, _target, 0, out free);
            if (ph.Status == CallStatus.Idle && !free) { why = T("table.people.busy_them"); return false; }
            return true;
        }

        bool CanPay(LineClient lc, LineView v, out string why)
        {
            why = null;
            if (!v.Features.TransfersOpen) { why = T("table.people.no_transfers"); return false; }
            if (CannotSend(lc)) { why = T("table.people.sealed"); return false; }
            if (v.Mine.Prim < 1) { why = T("table.people.no_prim"); return false; }
            return true;
        }

        void CallAct(LineView v)
        {
            var ph = v.Mine.Phone;
            if (ph.Status == CallStatus.Ringing && ph.Other == _target) { Send(LineVerb.Answer); Close(); return; }
            if (ph.Status != CallStatus.Idle && ph.Other == _target) { Send(LineVerb.HangUp); Close(); return; }
            string why;
            if (!CanCall(v, out why)) { _ui.Toast(why, "of-toast-warn"); Sfx.Play("deny", 0.5f); return; }
            Sfx.Play("tip_dial", 0.6f);
            Send(LineVerb.Call, _target);
            Close();
        }

        void PayAct(LineClient lc, LineView v)
        {
            string why;
            if (!CanPay(lc, v, out why)) { _ui.Toast(why, "of-toast-warn"); Sfx.Play("deny", 0.5f); return; }
            _mode = 1;
            _sig = null;
        }

        void Amount(LineView v, int n)
        {
            if (n > v.Mine.Prim) { Sfx.Play("deny", 0.5f); return; }
            _amount = n;
            _mode = 2;
            _sig = null;
        }

        void SendPrim()
        {
            if (_mode != 2 || _target < 0 || _amount <= 0) return;
            Send(LineVerb.Transfer, _target, _amount);
            Sfx.Play("complete", 0.5f);
            _ui.Toast(F("table.people.sent", _amount, Name(_target)), "of-toast-money", 4f);
            Close();
        }

        void MessageAct(LineView v)
        {
            if (!v.Features.TextsOpen) { Sfx.Play("deny", 0.5f); return; }
            int target = _target;
            Close();
            _ui.State.MsgTarget = target;
            _ui.OpenFolder(MeetingFolder.Tab.Chat);
            _ui.Folder.FocusField();
        }

        /// <summary>Menu keys (1 / 2 / 3, the amounts, Enter, Backspace). True when the menu took the key.</summary>
        public bool Keys(LineClient lc, LineView v)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (!Open || kb == null) return false;
            bool enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
            int digit = -1;
            var top = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key };
            var pad = new[] { kb.numpad1Key, kb.numpad2Key, kb.numpad3Key, kb.numpad4Key, kb.numpad5Key };
            for (int i = 0; i < top.Length; i++) if (top[i].wasPressedThisFrame || pad[i].wasPressedThisFrame) digit = i + 1;
            if (kb.backspaceKey.wasPressedThisFrame) { Back(); return true; }
            switch (_mode)
            {
                case 0:
                    if (digit == 1) { CallAct(v); return true; }
                    if (digit == 2) { PayAct(lc, v); return true; }
                    if (digit == 3) { MessageAct(v); return true; }
                    break;
                case 1:
                    if (digit == 1 || digit == 2 || digit == 3 || digit == 5) { Amount(v, digit); return true; }
                    break;
                case 2:
                    if (enter) { SendPrim(); return true; }
                    break;
            }
            return digit >= 0 || enter;
        }

        /// <summary>Y answers, N declines / hangs up (anywhere at the table, like the office).</summary>
        public void CallKeys(LineClient lc, LineView v)
        {
            var ph = v.Mine.Phone;
            if (Pressed(GameInput.AnswerCall) && ph.Status == CallStatus.Ringing) lc.Send(LineVerb.Answer);
            if (Pressed(GameInput.HangUp))
            {
                if (ph.Status == CallStatus.Ringing) lc.Send(LineVerb.Decline);
                else if (ph.Status == CallStatus.Connected || ph.Status == CallStatus.Dialing) lc.Send(LineVerb.HangUp);
            }
        }

        static bool Pressed(UnityEngine.InputSystem.InputAction a) { return a != null && a.WasPressedThisFrame(); }

        // ------------------------------------------------------------------ per frame

        public void Tick(LineClient lc, LineView v, double now, bool hidden)
        {
            if (Open)
            {
                var p = lc.Player(_target);
                if (p == null || hidden) Close();
                else
                {
                    bool free;
                    _menuStatus.SetText(TableText.Status(v, _target, now, out free));
                    string sig = Signature(lc, v, p);
                    if (sig != _sig) { _sig = sig; BuildMenu(lc, v, p); }
                }
            }
            UpdateCall(lc, v, now, hidden);
            _botCard.SetPlace(BotCallCard.Place.Hud);
            _botCard.Tick(lc, v, !hidden);
        }

        string Signature(LineClient lc, LineView v, LinePlayerView p)
        {
            var ph = v.Mine.Phone;
            bool free;
            TableText.Status(v, _target, 0, out free);
            return Loc.Language + "|" + _target + p.Name + p.Candidate + p.Fired + p.Connected + "|" + _mode + ":" + _amount + "|" + ph.Status + ph.Other + "|" + free
                   + v.Features.CallsOpen + v.Features.TransfersOpen + v.Features.TextsOpen + "|" + v.Mine.Prim + CannotSend(lc);
        }

        void BuildMenu(LineClient lc, LineView v, LinePlayerView p)
        {
            _menuDot.style.backgroundColor = PlayerColor(p.ColorIndex);
            _menuName.SetText(p.Name);
            _menuName.style.color = Color.Lerp(PlayerColor(p.ColorIndex), Color.white, 0.35f);
            _acts.Clear();
            var ph = v.Mine.Phone;
            string why;
            switch (_mode)
            {
                case 0:
                {
                    bool ringingMe = ph.Status == CallStatus.Ringing && ph.Other == _target;
                    bool withThem = ph.Status != CallStatus.Idle && ph.Other == _target;
                    string callText = ringingMe ? T("phone.answer") : withThem ? T("phone.hangup") : T("act.call");
                    string callWhy = null;
                    if (!withThem) CanCall(v, out callWhy);
                    Act(1, callText, callWhy, () => CallAct(v), withThem && !ringingMe ? "pl-danger" : "pl-primary");
                    bool canPay = CanPay(lc, v, out why);
                    Act(2, T("table.people.pay"), canPay ? null : why, () => PayAct(lc, v), null);
                    Act(3, T("table.people.msg"), v.Features.TextsOpen ? null : T("table.people.no_texts"), () => MessageAct(v), null);
                    _menuFoot.SetText(T("table.people.foot"));
                    break;
                }
                case 1:
                {
                    Bold(F("table.people.pay_head", v.Mine.Prim), "tb-people-sub").NoPick().AddTo(_acts);
                    var row = Box("tb-people-amounts").AddTo(_acts);
                    foreach (int n in Amounts)
                    {
                        int amount = n;
                        var b = Btn("", () => Amount(v, amount), "tb-amount").AddTo(row);
                        b.text = "";
                        UiKit.KeyCap(n.ToString(), "tb-act-key").NoPick().AddTo(b);
                        Title(F("table.card.prim", n), "tb-amount-text").NoPick().AddTo(b);
                        b.SetEnabled(n <= v.Mine.Prim && n <= lc.Config.TransferMax);
                    }
                    _menuFoot.SetText(T("table.people.foot_back"));
                    break;
                }
                default:
                {
                    Bold(F("table.people.pay_confirm", _amount, Name(_target)), "tb-people-sub", "tb-people-ask").NoPick().AddTo(_acts);
                    var row = Box("tb-people-amounts").AddTo(_acts);
                    Btn(T("table.people.send") + "  (Enter)", SendPrim, "pl-primary", "pl-big").AddTo(row);
                    Btn(T("files.no") + "  (" + T("table.key.back") + ")", () => { _mode = 1; _sig = null; }, "pl-big").AddTo(row);
                    _menuFoot.SetText(T("table.people.foot_back"));
                    break;
                }
            }
        }

        void Act(int key, string text, string why, Action act, string cls)
        {
            var b = Btn("", () => act(), "tb-act", cls).AddTo(_acts);
            b.text = "";
            UiKit.KeyCap(key.ToString(), "tb-act-key").NoPick().AddTo(b);
            var col = Box("tb-act-col").NoPick().AddTo(b);
            Bold(text, "tb-act-text").NoPick().AddTo(col);
            if (why != null) Text(why, "tb-act-why").NoPick().AddTo(col);
            b.SetEnabled(why == null);
        }

        // ------------------------------------------------------------------ calls

        void UpdateCall(LineClient lc, LineView v, double now, bool hidden)
        {
            var ph = v.Mine.Phone;
            bool ringing = ph.Status == CallStatus.Ringing;
            bool card = ringing && !hidden;
            if (card != _ring.IsShown())
            {
                _ring.Show(card);
                if (card) { UiMotion.PopIn(_ring, 0.25f, 0f, 0.8f); Sfx.Play("toast", 0.6f); }
            }
            if (ringing)
            {
                _ringName.SetText(F("office.ring_title", Name(ph.Other)));
                _ringHint.SetText(F("table.ring_hint", OfficeText.Key(GameInput.AnswerCall), OfficeText.Key(GameInput.HangUp)));
                _ringTime.SetText(UiKit.Clock(Math.Max(0, ph.RingUntil - now)));
                _ring.EnableInClassList("of-ring-pulse", Mathf.Repeat((float)now, 1f) < 0.5f);
            }
            if (ringing) { Sfx.LoopAt("desk_ring", "ringtone", Vector3.zero, 0.6f, false); _ringLoop = true; }
            else if (_ringLoop) { _ringLoop = false; Sfx.StopLoop("desk_ring"); }
            bool dialing = ph.Status == CallStatus.Dialing;
            if (dialing && !_backLoop) { _backLoop = true; Sfx.LoopAt("ringback", "ringback", Vector3.zero, 0.35f, false); }
            else if (!dialing && _backLoop) { _backLoop = false; Sfx.StopLoop("ringback"); }

            bool pill = (ph.Status == CallStatus.Connected || dialing) && !hidden;
            _call.Show(pill);
            bool rec = PlayBlocks.RecordingCurrentCall(v);
            if (pill)
            {
                _callText.SetText(dialing ? F("office.call_dialing", Name(ph.Other)) : F("office.call_talking", Name(ph.Other)));
                _callTime.SetText(dialing ? UiKit.Clock(Math.Max(0, ph.RingUntil - now)) : UiKit.Clock(Math.Max(0, now - ph.Since)));
                _callRec.Show(rec);
                _callHint.SetText(F("table.call.hang_hint", OfficeText.Key(GameInput.HangUp)));
                _call.EnableInClassList("of-call-dialing", dialing);
            }
            if (rec && !_lastRecording) _ui.Toast(F("office.rec_started", Name(ph.Other)), "of-toast-rec", 5f);
            _lastRecording = rec;
            if (ph.Status != _lastStatus || ph.Other != _lastOther || ph.CallId != _lastCall) _sig = null;
            _lastStatus = ph.Status; _lastOther = ph.Other; _lastCall = ph.CallId;
        }

        /// <summary>The call events the office phone used to turn into notes.</summary>
        public void OnEvent(LineEvent e, int me)
        {
            switch (e.Type)
            {
                case LineEventType.MissedCall:
                    _ui.Toast(PlayText.Event(e, me), "of-toast-call", 6f);
                    break;
                case LineEventType.CallBusy:
                    _ui.Toast(F("office.toast_busy", Name(e.Target)), "of-toast-call");
                    Sfx.Play("busy", 0.7f);
                    break;
                case LineEventType.CallConnected:
                    Sfx.Play("call_connect", 0.8f);
                    break;
                case LineEventType.CallEnded:
                {
                    var reason = (CallEndReason)e.A;
                    Sfx.Play("call_end", 0.7f);
                    if (reason == CallEndReason.Missed && _lastStatus == CallStatus.Ringing) _ui.Toast(F("office.toast_missed_in", Name(e.Actor)), "of-toast-call", 6f);
                    else if (reason == CallEndReason.Missed && _lastStatus == CallStatus.Dialing) _ui.Toast(F("office.toast_no_answer", Name(e.Actor)), "of-toast-call");
                    else if (reason == CallEndReason.Declined && _lastStatus == CallStatus.Dialing) _ui.Toast(F("office.toast_declined", Name(e.Actor)), "of-toast-call");
                    else if (reason == CallEndReason.HungUp && _lastStatus == CallStatus.Connected) _ui.Toast(F("office.toast_call_over", Name(e.Actor)), "of-toast-call", 3.5f);
                    break;
                }
            }
        }

        public void StopLoops()
        {
            if (_ringLoop) { _ringLoop = false; Sfx.StopLoop("desk_ring"); }
            if (_backLoop) { _backLoop = false; Sfx.StopLoop("ringback"); }
        }
    }
}
