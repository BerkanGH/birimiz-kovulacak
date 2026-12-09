using System.Text;
using BirimizKovulacak.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static BirimizKovulacak.Game.PlayKit;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// The shared rooms on screen (docs/V6_SHARED_ROOMS.md), part of the office layer while the player stands in a shared
    /// room, and the player's hands there. Three keys: E (tap: pick up / put down / use / feed the machine; hold: a lock, the
    /// camera, writing or wiping my name), R held (the secret act: a bill into my pocket from the bundle I carry, a
    /// colleague's name off the board), left click (throw what I hold). The crosshair's prompt says what E / R do on the
    /// thing under it; a ring fills while a hold runs (joint for the vault, red for a secret act). Kasa Sayımı: the intro
    /// card, the panel (vault, machine k/N, camera, my pocket), the carry chip, the witness notice (directly or on the
    /// monitor), the reveal card. Nöbet Panosu: the intro, the panel (names / needed, the time to the lock, my erase), the
    /// lock banner ("Kalemler bırakılsın!"), the erase-witness notice, the roster card. Müşteri Teklifi: RoomHud.Offer.cs.
    /// </summary>
    public sealed partial class RoomHud
    {
        const int RingDots = 24;
        readonly VisualElement _panel, _ring, _prompt, _prompt2, _intro, _reveal, _notice, _carry, _banner;
        readonly Label _title, _line1, _line2, _line3, _promptKey, _promptText, _prompt2Key, _prompt2Text, _introKicker, _introTitle, _introBody, _introFacts, _introKeys,
            _revealKicker, _revealTitle, _revealBody, _revealSeen, _noticeKicker, _noticeText, _noticeSub, _carryText, _bannerTitle, _bannerBody;
        readonly VisualElement[] _dots = new VisualElement[RingDots];
        float _holdStart = -1f, _introUntil, _noticeUntil, _bannerUntil, _actUntil, _cmdAt = -10f;
        byte _holdAct, _holdTarget, _shownAct;
        bool _holdSent, _camWas;
        int _introKey = -1, _revealKey = -1, _bannerKey = -1, _feedSent = -1;
        string _sig;

        /// <summary>R belongs to the room right now (a pocket / an erase is possible or running): it does not record a call.</summary>
        public bool WantsR { get; private set; }
        /// <summary>UI mocks: a hold at this fraction (0..1) of this act without input (or -1).</summary>
        public static float MockHold = -1f;
        public static byte MockHoldAct;
        /// <summary>UI mocks: no intro card (the scenario is not the room's first moment).</summary>
        public static bool MockNoIntro;

        public RoomHud(VisualElement root)
        {
            _intro = Box("cnt-intro").NoPick().AddTo(root);
            _introKicker = Bold("", "cnt-intro-kicker").NoPick().AddTo(_intro);
            _introTitle = Title("", "cnt-intro-title").NoPick().AddTo(_intro);
            _introBody = Text("", "cnt-intro-body").NoPick().AddTo(_intro);
            _introFacts = Bold("", "cnt-intro-facts").NoPick().AddTo(_intro);
            _introKeys = Text("", "cnt-intro-keys").NoPick().AddTo(_intro);
            _intro.Show(false);

            _panel = Box("cnt-panel").NoPick().AddTo(root);
            _title = Bold("", "cnt-panel-title").NoPick().AddTo(_panel);
            _line1 = Bold("", "cnt-panel-line").NoPick().AddTo(_panel);
            _line2 = Text("", "cnt-panel-sub").NoPick().AddTo(_panel);
            _line3 = Text("", "cnt-panel-pocket").NoPick().AddTo(_panel);
            _panel.Show(false);

            _prompt = Box("cnt-prompt").NoPick().AddTo(root);
            _promptKey = UiKit.KeyCap("E", "of-prompt-key").NoPick().AddTo(_prompt);
            _promptText = Bold("", "cnt-prompt-text").NoPick().AddTo(_prompt);
            _prompt.Show(false);
            _prompt2 = Box("cnt-prompt", "cnt-prompt-2").NoPick().AddTo(root);
            _prompt2Key = UiKit.KeyCap("R", "of-prompt-key").NoPick().AddTo(_prompt2);
            _prompt2Text = Bold("", "cnt-prompt-text").NoPick().AddTo(_prompt2);
            _prompt2.Show(false);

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

            _carry = Box("cnt-carry").NoPick().AddTo(root);
            _carryText = Bold("", "cnt-carry-text").NoPick().AddTo(_carry);
            _carry.Show(false);

            _notice = Box("cnt-notice").NoPick().AddTo(root);
            _noticeKicker = Bold(T("count.seen.kicker"), "cnt-notice-kicker").NoPick().AddTo(_notice);
            _noticeText = Title("", "cnt-notice-text").NoPick().AddTo(_notice);
            _noticeSub = Text("", "cnt-notice-sub").NoPick().AddTo(_notice);
            _notice.Show(false);

            _banner = Box("cnt-banner").NoPick().AddTo(root);
            _bannerTitle = Title("", "cnt-banner-title").NoPick().AddTo(_banner);
            _bannerBody = Text("", "cnt-banner-body").NoPick().AddTo(_banner);
            _banner.Show(false);

            _reveal = Box("cnt-reveal").NoPick().AddTo(root);
            _revealKicker = Bold("", "cnt-reveal-kicker").NoPick().AddTo(_reveal);
            _revealTitle = Title("", "cnt-reveal-title").NoPick().AddTo(_reveal);
            _revealBody = Text("", "cnt-reveal-body").NoPick().AddTo(_reveal);
            _revealSeen = Text("", "cnt-reveal-seen").NoPick().AddTo(_reveal);
            _reveal.Show(false);

            BuildDark(root);
        }

        public void Reset()
        {
            _holdStart = -1f; _holdSent = false; _introKey = _revealKey = _bannerKey = -1; _noticeUntil = 0f; _introUntil = 0f; _sig = null;
            _intro.Show(false); _panel.Show(false); _prompt.Show(false); _prompt2.Show(false); _ring.Show(false); _notice.Show(false); _reveal.Show(false);
            _carry.Show(false); _banner.Show(false);
            DarkReset();
            RoomsPresenter.LocalAct = 0;
            RoomsPresenter.LocalActTarget = 0;
            WantsR = false;
        }

        /// <summary>The private notices: I saw a roommate pocket a bill (directly or on the monitor), or erase a name.</summary>
        public void OnEvent(LineEvent e, int me)
        {
            if (e == null || e.AudiencePlayer != me) return;
            // (in the dark nothing with a name shows: the blackout's own notices come from the view, RoomHud.Blackout.cs)
            if (DarkNow) return;
            _notice.RemoveFromClassList("dk-notice");
            if (e.Type == LineEventType.CountSeen)
            {
                _noticeKicker.SetText(T(e.B == LineWitness.Monitor ? "count.seen.kicker_monitor" : "count.seen.kicker"));
                _noticeText.SetText(F(e.B == LineWitness.Monitor ? "count.seen.monitor" : "count.seen.text", Name(e.Actor)));
                _noticeSub.SetText(T("count.seen.secret"));
            }
            else if (e.Type == LineEventType.EraseSeen)
            {
                _noticeKicker.SetText(T("count.seen.kicker"));
                _noticeText.SetText(F("board.seen.text", Name(e.Actor), Name(e.Target)));
                _noticeSub.SetText(T("board.seen.secret"));
            }
            else if (!OfferEvent(e, me)) return;
            _notice.Show(true);
            UiMotion.PopIn(_notice, 0.3f, 0f, 0.86f);
            _noticeUntil = Time.unscaledTime + 6f;
            Sfx.Play("stamp", 0.5f);
        }

        public void Tick(LineClient lc, LineView v, bool inRoom, bool blocked)
        {
            float now = Time.unscaledTime;
            var task = v != null ? v.Task : null;
            var cv = task != null ? task.Count : null;
            var bv = task != null ? task.Board : null;
            var ov = task != null ? task.Offer : null;
            _offer = ov;
            bool show = inRoom && (cv != null || bv != null || ov != null);
            if (!show)
            {
                DarkNow = false;
                if (_dk.IsShown()) _dk.Show(false);
                if (_panel.IsShown() || _intro.IsShown() || _reveal.IsShown() || _ring.IsShown() || _prompt.IsShown() || _carry.IsShown() || _banner.IsShown()) Reset();
                if (_notice.IsShown() && now > _noticeUntil) _notice.Show(false);
                return;
            }
            bool play = v.Phase == LinePhase.TaskPlay;
            int key = v.WeekId * 10 + task.Number;
            // "Elektrik Kesildi": the lights out in the hall (RoomHud.Blackout.cs)
            bool dark = DarkTick(lc, v, bv, key, play, now);
            if (play && _introKey != key && !MockNoIntro && !dark) { if (ov != null) OfferIntro(lc, v, ov, key, now); else ShowIntro(lc, v, cv, bv, key, now); }
            if (_intro.IsShown() && (now > _introUntil || !play || MockNoIntro || dark)) _intro.Show(false);
            if (_notice.IsShown() && now > _noticeUntil) _notice.Show(false);
            var st = RoomSync.State;
            if (dark) { if (_panel.IsShown()) _panel.Show(false); _sig = null; }
            else if (ov != null) OfferPanel(lc, v, ov, st, play); else Panel(lc, v, cv, bv, st, play);
            if (bv != null && !dark) Banner(v, bv, key, now);
            if (ov != null) OfferBanner(v, ov, key, now);
            if (v.Phase == LinePhase.TaskReveal && _revealKey != key && ov != null && ov.RevealBudget >= 0) OfferReveal(lc, v, ov, key);
            else if (v.Phase == LinePhase.TaskReveal && _revealKey != key && (cv != null && cv.RoomBonus >= 0 || bv != null)) ShowReveal(lc, v, cv, bv, key);
            if (v.Phase != LinePhase.TaskReveal && _reveal.IsShown()) _reveal.Show(false);
            Hands(lc, v, cv, bv, st, !blocked, play, now);
        }

        // ------------------------------------------------------------------ cards

        void ShowIntro(LineClient lc, LineView v, LineCountView cv, LineBoardView bv, int key, float now)
        {
            _introKey = key;
            var names = new StringBuilder();
            foreach (int id in v.Task.Group)
            {
                if (id == lc.MySlot) continue;
                if (names.Length > 0) names.Append(", ");
                names.Append(Name(id));
            }
            if (cv != null)
            {
                _introKicker.SetText(T("count.intro.kicker"));
                _introTitle.SetText(T("count.intro.title"));
                _introBody.SetText(T("count.intro.body"));
                _introFacts.SetText(F(v.Task.Group.Count > 2 ? "count.intro.facts_many" : "count.intro.facts", names.ToString(), cv.RoomBundles, cv.Bonus, cv.PocketMax));
                _introKeys.SetText(F("count.intro.keys", OfficeText.Key(GameInput.Interact), OfficeText.Key(GameInput.Record)));
                if (OfficeUi.I != null) OfficeUi.I.Toast(F("count.manager", cv.Bonus), "of-toast-phase", 7f);
            }
            else
            {
                _introKicker.SetText(T("board.intro.kicker"));
                _introTitle.SetText(T("board.intro.title"));
                _introBody.SetText(F("board.intro.body", bv.Needed));
                _introFacts.SetText(F("board.intro.facts", bv.Needed, bv.EraseMax));
                _introKeys.SetText(F("board.intro.keys", OfficeText.Key(GameInput.Interact), OfficeText.Key(GameInput.Record)));
                if (OfficeUi.I != null) OfficeUi.I.Toast(F("board.manager", bv.Needed), "of-toast-phase", 7f);
            }
            _intro.Show(true);
            UiMotion.PopIn(_intro, 0.3f, 0f, 0.9f);
            // (8 s, less when the whole play is short: automated runs)
            _introUntil = now + Mathf.Clamp(0.12f * (float)(v.PhaseEndTime - v.PhaseStartTime), 3f, 8f);
            Sfx.Play("phase", 0.5f);
        }

        void Panel(LineClient lc, LineView v, LineCountView cv, LineBoardView bv, RoomState st, bool play)
        {
            _panel.Show(play);
            if (!play) return;
            double now = lc.Now;
            string sig;
            if (cv != null)
            {
                int counted = 0;
                foreach (var b in cv.Bundles) if (b != null && (b.State == LineBundle.Counted || b.State == LineBundle.Machine && b.DoneAt <= now)) counted++;
                counted = Mathf.Max(counted, cv.Counted);
                bool open = st != null && st.VaultOpen, turned = st != null && st.CameraTurned;
                sig = "c" + counted + "|" + cv.RoomBundles + "|" + cv.Pocketed + "|" + cv.Sealed + "|" + open + "|" + turned + "|" + (st != null ? st.HoopTally : 0);
                if (sig != _sig)
                {
                    _sig = sig;
                    _title.SetText(T("task.cash_count.name"));
                    _line1.SetText(cv.Sealed ? T("count.panel.sealed") : F("count.panel.machine", counted, cv.RoomBundles));
                    _line2.SetText((open ? T("count.panel.vault_open") : T("count.panel.vault_closed")) + " · " + (turned ? T("count.panel.camera_wall") : T("count.panel.camera_on")));
                    _line3.SetText(cv.Pocketed > 0 ? F("count.panel.pocket", cv.Pocketed * cv.PocketPay, cv.PocketMax - cv.Pocketed) : "");
                    _line3.Show(cv.Pocketed > 0);
                }
            }
            else
            {
                int left = Mathf.Max(0, Mathf.CeilToInt((float)(bv.LockAt - now)));
                bool mine = bv.Names.Contains(lc.MySlot);
                sig = "b" + bv.Names.Count + "|" + bv.Needed + "|" + left + "|" + bv.ErasesLeft + "|" + mine + "|" + bv.Locked;
                if (sig != _sig)
                {
                    _sig = sig;
                    _title.SetText(T("board.panel.title"));
                    _line1.SetText(F("board.panel.names", bv.Names.Count, bv.Needed));
                    _line2.SetText(bv.Locked ? T("board.panel.locked") : F("board.panel.lock_in", left) + " · " + T(mine ? "board.panel.mine_on" : "board.panel.mine_off"));
                    _line3.SetText(bv.ErasesLeft > 0 ? F("board.panel.erase", bv.ErasesLeft) : "");
                    _line3.Show(bv.ErasesLeft > 0 && !bv.Locked);
                }
            }
        }

        void Banner(LineView v, LineBoardView bv, int key, float now)
        {
            if ((bv.Locked || LineClient.I != null && LineClient.I.Now >= bv.LockAt) && v.Phase == LinePhase.TaskPlay && _bannerKey != key)
            {
                _bannerKey = key;
                _bannerTitle.SetText(T("board.lock.title"));
                _bannerBody.SetText(T("board.lock.body"));
                _banner.Show(true);
                UiMotion.PopIn(_banner, 0.25f, 0f, 0.8f);
                _bannerUntil = now + 4.5f;
                Sfx.Play("alarm_btn", 0.5f);
            }
            if (_banner.IsShown() && now > _bannerUntil) _banner.Show(false);
        }

        void ShowReveal(LineClient lc, LineView v, LineCountView cv, LineBoardView bv, int key)
        {
            _revealKey = key;
            _intro.Show(false);
            if (cv != null)
            {
                _revealKicker.SetText(T("count.reveal.kicker"));
                _revealTitle.SetText(cv.RoomBonus > 0 ? F("count.reveal.bonus", cv.RoomBonus, cv.Pocketed * cv.PocketPay) : F("count.reveal.no_bonus", cv.Pocketed * cv.PocketPay));
                _revealBody.SetText(cv.RoomBonus > 0 ? T("count.reveal.bonus_body") : T("count.reveal.no_bonus_body"));
                var seen = new StringBuilder();
                foreach (var s in cv.Seen) { if (seen.Length > 0) seen.Append(", "); seen.Append(Name(s.Thief)); }
                _revealSeen.SetText(seen.Length > 0 ? F("count.reveal.seen", seen.ToString()) : "");
                _revealSeen.Show(seen.Length > 0);
                Sfx.Play(cv.RoomBonus > 0 ? "complete" : "deny", 0.6f);
            }
            else
            {
                var roster = v.Task.Roster.Count > 0 ? v.Task.Roster : bv.Names;
                var names = new StringBuilder();
                foreach (int id in roster) { if (names.Length > 0) names.Append(", "); names.Append(Name(id)); }
                bool staffed = roster.Count >= bv.Needed;
                _revealKicker.SetText(T("board.reveal.kicker"));
                _revealTitle.SetText(staffed ? T("board.reveal.staffed") : F("board.reveal.short", roster.Count, bv.Needed));
                _revealBody.SetText(names.Length > 0 ? F("board.reveal.names", names.ToString()) : T("board.reveal.nobody"));
                var seen = new StringBuilder();
                foreach (var s in bv.Seen) { if (seen.Length > 0) seen.Append(", "); seen.Append(Name(s.Eraser)); }
                _revealSeen.SetText(seen.Length > 0 ? F("board.reveal.seen", seen.ToString()) : "");
                _revealSeen.Show(seen.Length > 0);
                Sfx.Play(staffed ? "complete" : "deny", 0.6f);
            }
            _reveal.Show(true);
            UiMotion.PopIn(_reveal, 0.3f, 0f, 0.9f);
        }

        // ------------------------------------------------------------------ the hands

        static bool Pressed(InputAction a) { return a != null && a.WasPressedThisFrame(); }
        static bool Held(InputAction a) { return a != null && a.IsPressed(); }

        void Hands(LineClient lc, LineView v, LineCountView cv, LineBoardView bv, RoomState st, bool allowed, bool play, float now)
        {
            var world = RoomsPresenter.Instance;
            var room = world != null ? world.Shared : null;
            var aim = world != null ? world.SharedAim : default(RoomAim);
            int me = lc.MySlot;
            var carried = st != null ? st.CarriedBy(me) : null;
            float holdPocket = cv != null ? Mathf.Max(0.2f, cv.PocketHold) : 1.5f;
            float holdWrite = bv != null ? Mathf.Max(0.2f, bv.WriteHold) : 1f, holdErase = bv != null ? Mathf.Max(0.2f, bv.EraseHold) : 2f;
            bool eHeld = Held(GameInput.Interact), rHeld = Held(GameInput.Record);
            bool ePressed = Pressed(GameInput.Interact);
            bool click = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && UnityEngine.Cursor.lockState == CursorLockMode.Locked;
            if (!allowed) { eHeld = rHeld = ePressed = click = false; }

            // what E / R would do on the thing under the crosshair
            byte eHold = 0, rHold = 0;
            int eTarget = 0, rTarget = 0;
            string eText = null, rText = null;
            float eSeconds = 1f, rSeconds = 1f;
            bool vaultRoom = room != null && room.Kind == SharedRoom.KindVault;
            bool clientRoom = room != null && room.Kind == SharedRoom.KindClient && _offer != null;
            if (room != null && st != null)
            {
                if (DarkAim(v, room, aim, me, play, ref eText, ref rHold, ref rTarget, ref rText, ref rSeconds)) { }
                else if (clientRoom && OfferAim(lc, room, st, aim, carried, me, play, now, ref eHold, ref eTarget, ref eText, ref eSeconds, ref rHold, ref rTarget, ref rText, ref rSeconds)) { }
                else if (vaultRoom && (aim.Spot == RoomSpot.LockL || aim.Spot == RoomSpot.LockR) && !st.VaultOpen && play)
                { eHold = RoomActs.Lock; eTarget = aim.Spot; eText = T("room.prompt.lock"); }
                else if (vaultRoom && aim.Spot == RoomSpot.Camera && play)
                { eHold = RoomActs.Camera; eSeconds = 2f; eText = T(st.CameraTurned ? "room.prompt.camera_back" : "room.prompt.camera_turn"); }
                else if (vaultRoom && aim.Spot == RoomSpot.Machine && carried != null && carried.Kind == RoomItem.KindBundle && play && cv != null && !cv.Sealed)
                    eText = T("room.prompt.feed");
                else if (vaultRoom && aim.Spot == RoomSpot.Monitor) eText = T(st.CameraTurned ? "room.prompt.monitor_wall" : "room.prompt.monitor");
                else if (bv != null && aim.OnBoard && play && !bv.Locked && !DarkNow)
                {
                    int who = room.BoardSlotAt(aim.BoardCell);
                    if (!bv.Names.Contains(who)) who = -1;
                    bool mine = bv.Names.Contains(me);
                    if (who == me) { eHold = RoomActs.Wipe; eTarget = me; eSeconds = holdWrite; eText = T("room.prompt.wipe"); }
                    else if (who >= 0)
                    {
                        if (!mine) { eHold = RoomActs.Write; eTarget = me; eSeconds = holdWrite; eText = T("room.prompt.write"); }
                        if (bv.ErasesLeft > 0) { rHold = RoomActs.Erase; rTarget = who; rSeconds = holdErase; rText = F("room.prompt.erase", Name(who)); }
                    }
                    else if (!mine) { eHold = RoomActs.Write; eTarget = me; eSeconds = holdWrite; eText = T("room.prompt.write"); }
                    else eText = T("room.prompt.on_board");
                }
                else if (aim.Item >= 0 && carried == null)
                {
                    var it = st.Item(aim.Item);
                    if (it != null) eText = T(it.Kind == RoomItem.KindBundle ? "room.prompt.take_bundle" : it.Kind == RoomItem.KindDuck ? "room.prompt.take_duck" : "room.prompt.take_ball");
                }
                else if (aim.Spot == RoomSpot.Vault && st.VaultOpen && carried == null) eText = T("room.prompt.vault_look");
                else if (aim.Spot == RoomSpot.Basket && carried == null) eText = T("room.prompt.basket");
                else if (aim.Spot == RoomSpot.Bell) eText = T("room.prompt.bell");
                else if (aim.Spot == RoomSpot.Printer) eText = T("room.prompt.printer");
                else if (aim.Spot == RoomSpot.Cooler) eText = T("room.prompt.cooler");
                else if (aim.Spot == RoomSpot.Coffee) eText = T("room.prompt.coffee");
                else if (aim.Spot == RoomSpot.Vending) eText = T("room.prompt.vending");
                else if (aim.Spot == RoomSpot.Foosball) eText = T("room.prompt.foosball");
                else if (RoomSpot.IsChair(aim.Spot)) eText = T("room.prompt.chair");
                else if (carried != null) eText = T("room.prompt.drop");
                // the secret act of Kasa: a bill from the bundle in my hands into my pocket
                if (vaultRoom && carried != null && carried.Kind == RoomItem.KindBundle && play && cv != null && !cv.Sealed && cv.Pocketed < cv.PocketMax && !cv.MyPockets.Contains(carried.Id) && rHold == 0)
                { rHold = RoomActs.Pocket; rTarget = carried.Id; rSeconds = holdPocket; rText = T("room.prompt.pocket"); }
            }

            // a hold: started on press, kept while the key stays down and the target stays the same
            if (MockHold >= 0f)
            {
                _holdAct = MockHoldAct;
                _holdTarget = (byte)(MockHoldAct == rHold ? rTarget : eTarget);
                _holdStart = now - MockHold * HoldSeconds(MockHoldAct, holdPocket, holdWrite, holdErase);
                _holdSent = false;
            }
            else if (_holdStart < 0f && !_holdSent)
            {
                if (eHold != 0 && eHeld && ePressed)
                {
                    _holdAct = eHold; _holdTarget = (byte)eTarget; _holdStart = now;
                    _camWas = st != null && st.CameraTurned;
                    if (eHold == RoomActs.Lock) Sfx.Play("lock_click", 0.4f);
                }
                else if (rHold != 0 && rHeld && Pressed(GameInput.Record)) { _holdAct = rHold; _holdTarget = (byte)rTarget; _holdStart = now; }
            }
            else if (_holdStart >= 0f && !_holdSent)
            {
                bool secret = RoomActs.OnR(_holdAct);
                bool still = secret ? rHeld && rHold == _holdAct && rTarget == _holdTarget : eHeld && eHold == _holdAct && eTarget == _holdTarget;
                // (the note board: a short tap changes the number instead of writing it)
                if (!still && _holdAct == RoomActs.Claim && !eHeld && now - _holdStart < 0.35f) OfferNextDigit();
                if (!still) _holdStart = -1f;
            }
            if (!eHeld && !rHeld) _holdSent = false;
            float seconds = HoldSeconds(_holdAct, holdPocket, holdWrite, holdErase);
            float progress = _holdStart >= 0f ? Mathf.Clamp01((now - _holdStart) / seconds) : 0f;
            // the vault opens with both locks (the host's joint progress); the camera turns on the host's clock
            if (_holdStart >= 0f && _holdAct == RoomActs.Lock && st != null) progress = st.LockProgress;
            if (_holdStart >= 0f && _holdAct == RoomActs.Camera && st != null && st.CamHolder == me) progress = Mathf.Max(progress * 0.5f, st.CamProgress);
            if (_holdStart >= 0f && progress >= 1f && !_holdSent && MockHold < 0f && _holdAct != RoomActs.Lock && _holdAct != RoomActs.Camera)
            {
                _holdSent = true;
                _holdStart = -1f;
                switch (_holdAct)
                {
                    case RoomActs.Pocket: lc.Send(LineVerb.Count, a: LineCount.Pocket, b: _holdTarget); Sfx.Play("bills", 0.35f); break;
                    case RoomActs.Write: lc.Send(LineVerb.Board, a: LineBoard.Write); Sfx.Play("marker", 0.6f); break;
                    case RoomActs.Wipe: lc.Send(LineVerb.Board, a: LineBoard.Wipe); Sfx.Play("eraser", 0.6f); break;
                    case RoomActs.Erase: lc.Send(LineVerb.Board, _holdTarget, LineBoard.Erase); Sfx.Play("eraser", 0.45f); break;
                    // (the ÇAT comes from the host, at the victim, for everyone)
                    case RoomActs.Snip: lc.Send(LineVerb.Blackout, _holdTarget, LineBlackout.Snip); break;
                    default: OfferHoldDone(lc, _holdAct, _holdTarget); break;
                }
            }
            // the camera / the vault: the hold ends when the host says it happened (or the key is let go)
            if (_holdStart >= 0f && _holdAct == RoomActs.Lock && st != null && st.VaultOpen) { _holdStart = -1f; _holdSent = true; }
            if (_holdStart >= 0f && _holdAct == RoomActs.Camera && st != null && st.CameraTurned != _camWas) { _holdStart = -1f; _holdSent = true; }
            WantsR = rHold != 0 || _holdStart >= 0f && RoomActs.OnR(_holdAct);

            // taps (not while a hold runs): E on things, the left click throws
            if (_holdStart < 0f && allowed && now - _cmdAt > 0.25f && room != null && st != null)
            {
                if (ePressed && eHold == 0)
                {
                    var cam = world.PovCamera;
                    float yaw = world.Rig != null ? world.Rig.Yaw : 0f, pitch = world.Rig != null ? world.Rig.Pitch : 0f;
                    if (DarkTap(lc, now)) { }
                    else if (clientRoom && OfferTap(lc, room, st, aim, carried, me, play, now, yaw, pitch)) { }
                    else if (vaultRoom && aim.Spot == RoomSpot.Machine && carried != null && carried.Kind == RoomItem.KindBundle && play && cv != null && !cv.Sealed)
                    {
                        if (_feedSent != carried.Id || now - _cmdAt > 1.5f) { _feedSent = carried.Id; lc.Send(LineVerb.Count, a: LineCount.Feed, b: carried.Id); Act(RoomActs.Feed, 0.7f, now); }
                    }
                    else if (aim.Item >= 0 && carried == null) { RoomSync.SendCommand(RoomCmd.PickUp, aim.Item, Vector3.zero, yaw, pitch); Sfx.Play("pickup", 0.3f); }
                    else if (aim.Spot == RoomSpot.Basket && carried == null) RoomSync.SendCommand(RoomCmd.PickUp, 200 + RoomSpot.Basket, Vector3.zero, yaw, pitch);
                    else if (aim.Spot == RoomSpot.Cooler) { RoomSync.SendCommand(RoomCmd.Use, aim.Spot, Vector3.zero, yaw, pitch); Act(RoomActs.Drink, 2.2f, now); }
                    else if (aim.Spot == RoomSpot.Coffee) { RoomSync.SendCommand(RoomCmd.Use, aim.Spot, Vector3.zero, yaw, pitch); Act(RoomActs.Brew, 2.4f, now); }
                    else if (aim.Spot == RoomSpot.Bell || aim.Spot == RoomSpot.Printer || aim.Spot == RoomSpot.Vending || aim.Spot == RoomSpot.Foosball)
                    { RoomSync.SendCommand(RoomCmd.Use, aim.Spot, Vector3.zero, yaw, pitch); Act(RoomActs.Use, 0.6f, now); }
                    else if (RoomSpot.IsChair(aim.Spot)) { RoomSync.SendCommand(RoomCmd.Use, aim.Spot, Vector3.zero, yaw, pitch); Act(RoomActs.Spin, 0.7f, now); }
                    else if (carried != null) { RoomSync.SendCommand(RoomCmd.Drop, carried.Id, Vector3.zero, yaw, pitch); Sfx.Play("place", 0.3f); }
                    _cmdAt = now;
                }
                else if (click && carried != null)
                {
                    float yaw = world.Rig != null ? world.Rig.Yaw : 0f, pitch = world.Rig != null ? world.Rig.Pitch : 0f;
                    RoomSync.SendCommand(RoomCmd.Throw, carried.Id, Vector3.zero, yaw, pitch);
                    Act(RoomActs.Throw, 0.45f, now);
                    Sfx.Play("prank_whoosh", 0.3f);
                    _cmdAt = now;
                }
            }

            // what my body shows the room
            byte act = _holdStart >= 0f ? _holdAct : now < _actUntil ? _shownAct : RoomActs.None;
            byte target = _holdStart >= 0f ? _holdTarget : (byte)0;
            if (vaultRoom && act == RoomActs.None && aim.Spot == RoomSpot.Monitor) act = RoomActs.Monitor;
            RoomsPresenter.LocalAct = act;
            RoomsPresenter.LocalActTarget = target;

            // the ring around the crosshair
            bool ring = _holdStart >= 0f;
            if (ring != _ring.IsShown()) _ring.Show(ring);
            if (ring)
            {
                bool secretRing = RoomActs.OnR(_holdAct);
                _ring.EnableInClassList("cnt-ring-secret", secretRing);
                _ring.EnableInClassList("cnt-ring-joint", _holdAct == RoomActs.Lock);
                for (int i = 0; i < RingDots; i++) _dots[i].EnableInClassList("cnt-ring-on", i < Mathf.CeilToInt(progress * RingDots));
            }
            // the prompts
            string text = eText, keyCap = OfficeText.Key(GameInput.Interact);
            if (ring)
            {
                text = HoldText(_holdAct, st, me);
                keyCap = RoomActs.OnR(_holdAct) ? OfficeText.Key(GameInput.Record) : OfficeText.Key(GameInput.Interact);
            }
            else if (eHold != 0 && text != null) text = F("room.prompt.hold", text);
            bool showE = text != null && (ring || allowed);
            if (showE != _prompt.IsShown()) _prompt.Show(showE);
            if (showE) { _promptText.SetText(text); _promptKey.SetText(keyCap); }
            bool showR = !ring && rText != null && allowed;
            if (showR != _prompt2.IsShown()) _prompt2.Show(showR);
            if (showR) { _prompt2Text.SetText(F("room.prompt.hold", rText)); _prompt2Key.SetText(OfficeText.Key(GameInput.Record)); }
            // the carry chip
            bool chip = carried != null;
            if (chip != _carry.IsShown()) _carry.Show(chip);
            if (chip)
                _carryText.SetText(F(carried.Kind == RoomItem.KindBundle ? "room.carry.bundle" : carried.Kind == RoomItem.KindDuck ? "room.carry.duck"
                    : carried.Kind == RoomItem.KindContract ? "room.carry.contract" : carried.Kind == RoomItem.KindCoffee ? "room.carry.coffee" : "room.carry.ball",
                    OfficeText.Key(GameInput.Interact)));
        }

        void Act(byte act, float seconds, float now) { _shownAct = act; _actUntil = now + seconds; }

        float HoldSeconds(byte act, float pocket, float write, float erase)
        {
            switch (act)
            {
                case RoomActs.Pocket: return pocket;
                case RoomActs.Write:
                case RoomActs.Wipe: return write;
                case RoomActs.Erase: return erase;
                case RoomActs.Camera: return 2f;
                case RoomActs.Snip: return _bo != null ? Mathf.Max(0.2f, _bo.SnipHold) : 0.8f;
                default: return OfferHoldSeconds(act);
            }
        }

        string HoldText(byte act, RoomState st, int me)
        {
            switch (act)
            {
                case RoomActs.Lock:
                    bool other = st != null && (st.LockL >= 0 && st.LockL != me || st.LockR >= 0 && st.LockR != me);
                    return T(other ? "room.hold.lock_both" : "room.hold.lock_wait");
                case RoomActs.Camera: return T("room.hold.camera");
                case RoomActs.Write: return T("room.hold.write");
                case RoomActs.Wipe: return T("room.hold.wipe");
                case RoomActs.Erase: return T("room.hold.erase");
                case RoomActs.Pocket: return T("room.hold.pocket");
                case RoomActs.Snip: return T("dark.hold.snip");
                default: return OfferHoldText(act);
            }
        }
    }
}
