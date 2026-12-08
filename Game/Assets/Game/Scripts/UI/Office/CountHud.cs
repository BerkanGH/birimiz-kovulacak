using System;
using BirimizKovulacak.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static BirimizKovulacak.Game.PlayKit;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Shared rooms (docs/V6_SHARED_ROOMS.md), Kasa Sayımı on screen, part of the office layer while the player stands in
    /// the group's room: the room's intro card (the manager's line, the partner, the bills, the bonus), the counting panel
    /// (bills left in my tray, my envelope, my pocket), the prompt under the crosshair (E: into the envelope; hold R: into
    /// the pocket; E on the envelope: seal it), the hold ring around the crosshair, the private notice when I saw a
    /// roommate pocket a bill, and at the reveal the card with my room's outcome and my own pocket (never the others').
    /// The input: E on my tray / envelope, R held on my tray (R anywhere else still records a call).
    /// </summary>
    public sealed class CountHud
    {
        const int RingDots = 24;
        readonly VisualElement _panel, _ring, _prompt, _intro, _reveal, _notice;
        readonly Label _tray, _env, _pocket, _promptKey, _promptText, _introTitle, _introBody, _introFacts, _revealTitle, _revealBody, _revealSeen, _noticeText;
        readonly VisualElement[] _dots = new VisualElement[RingDots];
        float _holdStart = -1f, _billUntil, _sentAt = -10f, _introUntil, _noticeUntil;
        bool _holdSent;
        int _introKey = -1, _revealKey = -1;
        string _sig;

        /// <summary>R belongs to the counter right now (on my tray, or a hold running): it does not record a call.</summary>
        public bool WantsR { get; private set; }
        /// <summary>UI mocks: a hold at this fraction (0..1) without input, or -1.</summary>
        public static float MockHold = -1f;
        /// <summary>UI mocks: no intro card (the scenario is not the room's first moment).</summary>
        public static bool MockNoIntro;

        public CountHud(VisualElement root)
        {
            _intro = Box("cnt-intro").NoPick().AddTo(root);
            Bold(T("count.intro.kicker"), "cnt-intro-kicker").NoPick().AddTo(_intro);
            _introTitle = Title("", "cnt-intro-title").NoPick().AddTo(_intro);
            _introBody = Text("", "cnt-intro-body").NoPick().AddTo(_intro);
            _introFacts = Bold("", "cnt-intro-facts").NoPick().AddTo(_intro);
            _intro.Show(false);

            _panel = Box("cnt-panel").NoPick().AddTo(root);
            Bold(T("task.cash_count.name"), "cnt-panel-title").NoPick().AddTo(_panel);
            _tray = Bold("", "cnt-panel-line").NoPick().AddTo(_panel);
            _env = Text("", "cnt-panel-sub").NoPick().AddTo(_panel);
            _pocket = Text("", "cnt-panel-pocket").NoPick().AddTo(_panel);
            _panel.Show(false);

            _prompt = Box("cnt-prompt").NoPick().AddTo(root);
            _promptKey = UiKit.KeyCap("E", "of-prompt-key").NoPick().AddTo(_prompt);
            _promptText = Bold("", "cnt-prompt-text").NoPick().AddTo(_prompt);
            _prompt.Show(false);

            _ring = Box("cnt-ring").NoPick().AddTo(root);
            for (int i = 0; i < RingDots; i++)
            {
                var d = Box("cnt-ring-dot").NoPick().AddTo(_ring);
                float a = i / (float)RingDots * Mathf.PI * 2f;
                d.style.left = 36f + Mathf.Sin(a) * 34f - 5f;
                d.style.top = 36f - Mathf.Cos(a) * 34f - 5f;
                _dots[i] = d;
            }
            _ring.Show(false);

            _notice = Box("cnt-notice").NoPick().AddTo(root);
            Bold(T("count.seen.kicker"), "cnt-notice-kicker").NoPick().AddTo(_notice);
            _noticeText = Title("", "cnt-notice-text").NoPick().AddTo(_notice);
            Text(T("count.seen.secret"), "cnt-notice-sub").NoPick().AddTo(_notice);
            _notice.Show(false);

            _reveal = Box("cnt-reveal").NoPick().AddTo(root);
            Bold(T("count.reveal.kicker"), "cnt-reveal-kicker").NoPick().AddTo(_reveal);
            _revealTitle = Title("", "cnt-reveal-title").NoPick().AddTo(_reveal);
            _revealBody = Text("", "cnt-reveal-body").NoPick().AddTo(_reveal);
            _revealSeen = Text("", "cnt-reveal-seen").NoPick().AddTo(_reveal);
            _reveal.Show(false);
        }

        public void Reset()
        {
            _holdStart = -1f; _holdSent = false; _introKey = _revealKey = -1; _noticeUntil = 0f; _introUntil = 0f;
            _intro.Show(false); _panel.Show(false); _prompt.Show(false); _ring.Show(false); _notice.Show(false); _reveal.Show(false);
            RoomsPresenter.LocalFlags = 0;
            WantsR = false;
        }

        /// <summary>The private notice: I saw a roommate pocket a bill (never sent to anyone else).</summary>
        public void OnEvent(LineEvent e, int me)
        {
            if (e == null || e.Type != LineEventType.CountSeen || e.AudiencePlayer != me) return;
            _noticeText.SetText(F("count.seen.text", Name(e.Actor)));
            _notice.Show(true);
            UiMotion.PopIn(_notice, 0.3f, 0f, 0.86f);
            _noticeUntil = Time.unscaledTime + 6f;
            Sfx.Play("stamp", 0.5f);
        }

        public void Tick(LineClient lc, LineView v, bool inRoom, bool blocked)
        {
            float now = Time.unscaledTime;
            var cv = v != null && v.Task != null ? v.Task.Count : null;
            bool show = inRoom && cv != null;
            if (!show)
            {
                if (_panel.IsShown() || _intro.IsShown() || _reveal.IsShown() || _ring.IsShown() || _prompt.IsShown()) Reset();
                if (_notice.IsShown() && now > _noticeUntil) _notice.Show(false);
                return;
            }
            bool play = v.Phase == LinePhase.TaskPlay;
            int key = v.WeekId * 10 + v.Task.Number;
            if (play && _introKey != key && !MockNoIntro) ShowIntro(lc, v, cv, key, now);
            if (_intro.IsShown() && (now > _introUntil || !play)) _intro.Show(false);
            if (_notice.IsShown() && now > _noticeUntil) _notice.Show(false);

            // the counting panel
            _panel.Show(play);
            if (play)
            {
                string sig = cv.Tray + "|" + cv.Counted + "|" + cv.Pocketed + "|" + cv.Sealed;
                if (sig != _sig)
                {
                    _sig = sig;
                    _tray.SetText(cv.Sealed ? T("count.panel.sealed") : F("count.panel.tray", cv.Tray, cv.StationBills));
                    _env.SetText(F("count.panel.envelope", cv.Counted));
                    _pocket.SetText(cv.Pocketed > 0 ? F("count.panel.pocket", cv.Pocketed * cv.PocketPay, cv.PocketMax - cv.Pocketed) : "");
                    _pocket.Show(cv.Pocketed > 0);
                }
            }

            // the reveal: my room and my pocket
            if (v.Phase == LinePhase.TaskReveal && cv.RoomBonus >= 0 && _revealKey != key) ShowReveal(lc, v, cv, key);
            if (v.Phase != LinePhase.TaskReveal && _reveal.IsShown()) _reveal.Show(false);

            Input(lc, v, cv, play && !blocked, now);
        }

        void ShowIntro(LineClient lc, LineView v, LineCountView cv, int key, float now)
        {
            _introKey = key;
            var names = new System.Text.StringBuilder();
            foreach (int id in v.Task.Group)
            {
                if (id == lc.MySlot) continue;
                if (names.Length > 0) names.Append(", ");
                names.Append(Name(id));
            }
            _introTitle.SetText(T("count.intro.title"));
            _introBody.SetText(F("count.intro.body"));
            _introFacts.SetText(F(v.Task.Group.Count > 2 ? "count.intro.facts_many" : "count.intro.facts", names.ToString(), cv.StationBills, cv.RoomBills, cv.Bonus));
            _intro.Show(true);
            UiMotion.PopIn(_intro, 0.3f, 0f, 0.9f);
            // (7 s, less when the whole play is short: automated runs)
            _introUntil = now + Mathf.Clamp(0.3f * (float)(v.PhaseEndTime - v.PhaseStartTime), 3f, 7f);
            if (OfficeUi.I != null) OfficeUi.I.Toast(F("count.manager", cv.Bonus), "of-toast-phase", 7f);
            Sfx.Play("phase", 0.5f);
        }

        void ShowReveal(LineClient lc, LineView v, LineCountView cv, int key)
        {
            _revealKey = key;
            _intro.Show(false);
            _revealTitle.SetText(cv.RoomBonus > 0 ? F("count.reveal.bonus", cv.RoomBonus, cv.Pocketed * cv.PocketPay) : F("count.reveal.no_bonus", cv.Pocketed * cv.PocketPay));
            _revealBody.SetText(cv.RoomBonus > 0 ? T("count.reveal.bonus_body") : T("count.reveal.no_bonus_body"));
            var seen = new System.Text.StringBuilder();
            foreach (var s in cv.Seen)
            {
                if (seen.Length > 0) seen.Append(", ");
                seen.Append(Name(s.Thief));
            }
            _revealSeen.SetText(seen.Length > 0 ? F("count.reveal.seen", seen.ToString()) : "");
            _revealSeen.Show(seen.Length > 0);
            _reveal.Show(true);
            UiMotion.PopIn(_reveal, 0.3f, 0f, 0.9f);
            Sfx.Play(cv.RoomBonus > 0 ? "complete" : "deny", 0.6f);
        }

        void Input(LineClient lc, LineView v, LineCountView cv, bool allowed, float now)
        {
            var world = RoomsPresenter.Instance;
            int hover = world != null ? world.SharedHover : 0;
            bool onTray = allowed && hover == 1 && !cv.Sealed && cv.Tray > 0;
            bool onEnvelope = allowed && hover == 2 && !cv.Sealed;
            float hold = lc.Config != null ? lc.Config.CountPocketHold : 1.5f;
            float billSeconds = lc.Config != null ? lc.Config.CountBillSeconds : 0.6f;
            bool rHeld = GameInput.Record != null && GameInput.Record.IsPressed();
            bool canPocket = onTray && cv.Pocketed < cv.PocketMax;
            // hold R on the tray: the hand goes to the pocket (others see it), the bill is mine after the hold
            if (MockHold >= 0f) { _holdStart = now - MockHold * hold; _holdSent = false; }
            else if (rHeld && canPocket && _holdStart < 0f && !_holdSent && now >= _billUntil) _holdStart = now;
            else if ((!rHeld || !onTray) && _holdStart >= 0f && !_holdSent) _holdStart = -1f;
            if (!rHeld) _holdSent = false;
            float progress = _holdStart >= 0f ? Mathf.Clamp01((now - _holdStart) / hold) : 0f;
            if (_holdStart >= 0f && progress >= 1f && !_holdSent && MockHold < 0f)
            {
                _holdSent = true;
                _holdStart = -1f;
                _sentAt = now;
                lc.Send(LineVerb.Count, a: LineCount.Pocket);
                Sfx.Play("pickup", 0.45f);
            }
            WantsR = onTray || _holdStart >= 0f;
            // E: a bill into the envelope (one at a time, the reach takes a moment), or the seal
            if (allowed && GameInput.Interact != null && GameInput.Interact.WasPressedThisFrame() && now - _sentAt > billSeconds && _holdStart < 0f)
            {
                if (onTray) { lc.Send(LineVerb.Count, a: LineCount.Bill); _billUntil = now + billSeconds; _sentAt = now; Sfx.Play("bills", 0.5f); }
                else if (onEnvelope && cv.Tray == 0) { lc.Send(LineVerb.Count, a: LineCount.Seal); _sentAt = now; Sfx.Play("stamp", 0.7f); }
                else if (onEnvelope) { if (OfficeUi.I != null) OfficeUi.I.Toast(T("count.prompt.not_empty"), "of-toast-warn", 3f); Sfx.Play("deny", 0.5f); }
            }
            byte flags = 0;
            if (_holdStart >= 0f) flags |= RoomSync.FlagHold;
            if (now < _billUntil) flags |= RoomSync.FlagBill;
            RoomsPresenter.LocalFlags = flags;
            // the ring around the crosshair
            bool ring = _holdStart >= 0f;
            if (ring != _ring.IsShown()) _ring.Show(ring);
            if (ring) for (int i = 0; i < RingDots; i++) _dots[i].EnableInClassList("cnt-ring-on", i < Mathf.CeilToInt(progress * RingDots));
            // the prompt
            string text = null, keyCap = OfficeText.Key(GameInput.Interact);
            if (ring) { text = T("count.prompt.holding"); keyCap = OfficeText.Key(GameInput.Record); }
            else if (onTray) text = canPocket ? F("count.prompt.tray", OfficeText.Key(GameInput.Record)) : T("count.prompt.tray_full_pocket");
            else if (onEnvelope) text = cv.Tray == 0 ? T("count.prompt.seal") : T("count.prompt.envelope_wait");
            bool show = text != null;
            if (show != _prompt.IsShown()) _prompt.Show(show);
            if (show) { _promptText.SetText(text); _promptKey.SetText(keyCap); }
        }
    }
}
