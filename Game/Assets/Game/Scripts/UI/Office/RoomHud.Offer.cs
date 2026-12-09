using System.Text;
using BirimizKovulacak.Core;
using UnityEngine;
using static BirimizKovulacak.Game.PlayKit;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Müşteri Teklifi on screen (docs/V6_SHARED_ROOMS.md §14): the intro card by role (Analist / Satışçı, the partner, the
    /// budget range, the keys), the panel (price and contract, the client's patience, my file or the note board), the hands
    /// (the terminal: E held logs in, E prints / closes, R held takes the commission; the note board: E taps change the
    /// number, E held writes it; the price buttons: E; the deal bell: E held; the client's desk: E puts the contract / the
    /// coffee down), the witness notice (an accept read on the screen), the deal / walk-out banner and the reveal card.
    /// </summary>
    public sealed partial class RoomHud
    {
        LineOfferView _offer;
        int _offerKey = -1, _claimDigit = -1, _lostSeen;
        bool _claimTouched;

        /// <summary>How far the body may be from the note board / the price buttons / the bell (the host's rule).</summary>
        const float NoteReach = 3.2f, PriceReach = 2.8f, BellReach = 2.5f, DeskReach = 2.3f;

        static RoomPose MyPose()
        {
            var w = RoomsPresenter.Instance;
            var p = w != null ? w.SharedPos : Vector2.zero;
            return new RoomPose { X = p.x, Z = p.y, Yaw = w != null && w.Rig != null ? w.Rig.Yaw : 0f, Pitch = w != null && w.Rig != null ? w.Rig.Pitch : 0f };
        }

        static bool Near(SharedRoom room, int spot, float reach)
        {
            var s = room.Spot(spot);
            if (s == null) return false;
            var p = MyPose();
            return new Vector2(p.X - s.Point.x, p.Z - s.Point.z).magnitude <= reach;
        }

        // ------------------------------------------------------------------ cards

        void OfferIntro(LineClient lc, LineView v, LineOfferView ov, int key, float now)
        {
            _introKey = key;
            var names = new StringBuilder();
            foreach (int id in v.Task.Group)
            {
                if (id == lc.MySlot) continue;
                if (names.Length > 0) names.Append(", ");
                names.Append(Name(id)).Append(" (").Append(T(ov.Analysts.Contains(id) ? "offer.role.analyst" : "offer.role.seller")).Append(')');
            }
            bool analyst = ov.Role == LineOffer.RoleAnalyst;
            _introKicker.SetText(T("offer.intro.kicker"));
            _introTitle.SetText(T(analyst ? "offer.intro.title_analyst" : "offer.intro.title_seller"));
            _introBody.SetText(T(analyst ? "offer.intro.body_analyst" : "offer.intro.body_seller"));
            _introFacts.SetText(F(v.Task.Group.Count > 2 ? "offer.intro.facts_many" : "offer.intro.facts", names.ToString(), ov.RangeMin, ov.RangeMax));
            _introKeys.SetText(F(analyst ? "offer.intro.keys_analyst" : "offer.intro.keys_seller", OfficeText.Key(GameInput.Interact), OfficeText.Key(GameInput.Record)));
            if (OfficeUi.I != null) OfficeUi.I.Toast(T("offer.manager"), "of-toast-phase", 7f);
            _intro.Show(true);
            UiMotion.PopIn(_intro, 0.3f, 0f, 0.9f);
            _introUntil = now + Mathf.Clamp(0.12f * (float)(v.PhaseEndTime - v.PhaseStartTime), 3f, 9f);
            Sfx.Play("phase", 0.5f);
        }

        void OfferPanel(LineClient lc, LineView v, LineOfferView ov, RoomState st, bool play)
        {
            int key = v.WeekId * 10 + v.Task.Number;
            if (_offerKey != key) { _offerKey = key; _claimDigit = -1; _claimTouched = false; _lostSeen = ov.Lost; }
            // the client lost a budget point: say it (the bubble over the client shows it too)
            if (ov.Lost > _lostSeen && play && !ov.Rung && OfficeUi.I != null) OfficeUi.I.Toast(F("offer.patience.toast", ov.Lost), "of-toast-warn", 3.5f);
            _lostSeen = ov.Lost;
            _panel.Show(play);
            if (!play) return;
            bool analyst = ov.Role == LineOffer.RoleAnalyst;
            var last = ov.Claims.Count > 0 ? ov.Claims[ov.Claims.Count - 1] : null;
            string sig = "o" + ov.Price + "|" + ov.Contract + "|" + ov.Lost + "|" + ov.Coffee + "|" + ov.Attended + "|" + ov.Rung + "|" + ov.LoggedIn + "|" + ov.Accepted + "|"
                + ov.LiveBudget + "|" + ov.Claims.Count + "|" + ov.Seen.Count + "|" + (lc.Now < ov.GraceEnd);
            if (sig == _sig) return;
            _sig = sig;
            _title.SetText(T(analyst ? "offer.panel.title_analyst" : "offer.panel.title_seller"));
            string contract = T(ov.Contract ? "offer.panel.contract_desk" : "offer.panel.contract_none");
            _line1.SetText(ov.Rung ? T("offer.panel.rung") : ov.Price > 0 ? F("offer.panel.price", ov.Price, contract) : F("offer.panel.no_price", contract));
            var mood = new StringBuilder(T(ov.Rung ? (ov.Deal ? "offer.panel.signed" : "offer.panel.left") : ov.Attended || lc.Now < ov.GraceEnd ? "offer.panel.calm" : "offer.panel.alone"));
            if (ov.Lost > 0) mood.Append(" · ").Append(F("offer.panel.lost", ov.Lost));
            if (ov.Coffee) mood.Append(" · ").Append(F("offer.panel.coffee", ov.CoffeeBonus));
            _line2.SetText(mood.ToString());
            string line3;
            if (analyst)
            {
                line3 = ov.LoggedIn && ov.LiveBudget >= 0 ? F("offer.panel.budget", ov.LiveBudget) : T("offer.panel.login");
                if (ov.LoggedIn && ov.Offered == 1) line3 += "\n" + F(ov.Accepted ? "offer.panel.commission_taken" : "offer.panel.commission", ov.Threshold, ov.Commission);
            }
            else
            {
                line3 = last != null ? F("offer.panel.claim", last.Value, Name(last.By)) : T("offer.panel.no_claim");
                if (ov.LiveBudget >= 0) line3 += "\n" + F("offer.panel.read", ov.LiveBudget);
            }
            _line3.SetText(line3);
            _line3.Show(true);
        }

        void OfferBanner(LineView v, LineOfferView ov, int key, float now)
        {
            if (ov.Rung && v.Phase == LinePhase.TaskPlay && _bannerKey != key)
            {
                _bannerKey = key;
                _bannerTitle.SetText(T(ov.Deal ? "offer.deal.title" : "offer.walkout.title"));
                _bannerBody.SetText(F(ov.Deal ? "offer.deal.body" : "offer.walkout.body", ov.Price));
                _banner.EnableInClassList("cnt-banner-bad", !ov.Deal);
                _banner.Show(true);
                UiMotion.PopIn(_banner, 0.25f, 0f, 0.8f);
                _bannerUntil = now + 4.5f;
            }
            if (_banner.IsShown() && now > _bannerUntil) _banner.Show(false);
        }

        void OfferReveal(LineClient lc, LineView v, LineOfferView ov, int key)
        {
            _revealKey = key;
            _intro.Show(false);
            _revealKicker.SetText(T("offer.reveal.kicker"));
            _revealTitle.SetText(!ov.Rung ? T("offer.reveal.no_bell") : ov.Deal ? F("offer.reveal.deal", ov.Price) : T("offer.reveal.walkout"));
            _revealBody.SetText(ov.Rung ? F("offer.reveal.budget", ov.RevealBudget, ov.RevealBellBudget, ov.Price) : F("offer.reveal.budget_no_bell", ov.RevealBudget, ov.RevealBellBudget));
            var lines = new StringBuilder();
            if (ov.CommissionPaid > 0) lines.Append(F("offer.reveal.paid", ov.CommissionPaid));
            else if (ov.Accepted) lines.Append(T("offer.reveal.unpaid"));
            if (ov.SawAccept.Count > 0)
            {
                var names = new StringBuilder();
                foreach (int id in ov.SawAccept) { if (names.Length > 0) names.Append(", "); names.Append(Name(id)); }
                if (lines.Length > 0) lines.Append('\n');
                lines.Append(F("offer.reveal.saw", names.ToString()));
            }
            _revealSeen.SetText(lines.ToString());
            _revealSeen.Show(lines.Length > 0);
            Sfx.Play(ov.Deal ? "complete" : "deny", 0.6f);
            _reveal.Show(true);
            UiMotion.PopIn(_reveal, 0.3f, 0f, 0.9f);
        }

        /// <summary>The private notice: I read a colleague's accept on the terminal's screen.</summary>
        bool OfferEvent(LineEvent e, int me)
        {
            if (e.Type != LineEventType.OfferSeen) return false;
            _noticeKicker.SetText(T("offer.seen.kicker"));
            _noticeText.SetText(F("offer.seen.text", Name(e.Actor)));
            _noticeSub.SetText(T("offer.seen.secret"));
            return true;
        }

        // ------------------------------------------------------------------ the hands

        int ClaimDigit(LineOfferView ov)
        {
            if (!_claimTouched || _claimDigit < 0) _claimDigit = ov.LiveBudget >= 0 ? ov.LiveBudget : Mathf.Max(0, ov.RangeMin);
            return Mathf.Clamp(_claimDigit, 0, Mathf.Max(1, ov.PriceMax));
        }

        void OfferNextDigit()
        {
            var ov = _offer;
            if (ov == null) return;
            _claimDigit = (ClaimDigit(ov) + 1) % (Mathf.Max(1, ov.PriceMax) + 1);
            _claimTouched = true;
            Sfx.Play("click", 0.3f);
        }

        /// <summary>What E / R do on the client room's things; false: the room's common things (items, toys, chairs).</summary>
        bool OfferAim(LineClient lc, SharedRoom room, RoomState st, RoomAim aim, RoomItem carried, int me, bool play, float now,
            ref byte eHold, ref int eTarget, ref string eText, ref float eSeconds, ref byte rHold, ref int rTarget, ref string rText, ref float rSeconds)
        {
            var ov = _offer;
            bool analyst = ov.Role == LineOffer.RoleAnalyst;
            bool open = play && !ov.Rung;
            if (aim.Item >= 0 && carried == null)
            {
                var it = st.Item(aim.Item);
                if (it == null || it.Kind != RoomItem.KindContract && it.Kind != RoomItem.KindCoffee) return false;
                eText = T(it.Kind == RoomItem.KindContract ? "room.prompt.take_contract" : "room.prompt.take_coffee");
                return true;
            }
            switch (aim.Spot)
            {
                case RoomSpot.Terminal:
                {
                    if (!analyst || !open)
                    {
                        eText = st.FileOpenBy >= 0 && st.FileOpenBy != me ? F("room.prompt.file_other", Name(st.FileOpenBy)) : T(!open ? "room.prompt.rung" : "room.prompt.terminal_seller");
                        return true;
                    }
                    if (!RoomAgent.AtTerminal(room, MyPose(), 1.5f)) { eText = T("room.prompt.terminal_near"); return true; }
                    if (!ov.LoggedIn) { eHold = RoomActs.Login; eSeconds = Mathf.Max(0.2f, ov.LoginHold); eText = T("room.prompt.login"); return true; }
                    if (st.FileOpenBy == me)
                    {
                        eText = T(CanPrint(st) ? "room.prompt.print" : st.PrinterLeft > 0f ? "room.prompt.printing" : "room.prompt.file_close");
                        if (ov.Offered == 1 && !ov.Accepted) { rHold = RoomActs.Accept; rTarget = 0; rSeconds = Mathf.Max(0.2f, ov.AcceptHold); rText = T("room.prompt.accept"); }
                        return true;
                    }
                    eText = st.FileOpenBy >= 0 ? F("room.prompt.file_other", Name(st.FileOpenBy)) : T("room.prompt.file_open");
                    return true;
                }
                case RoomSpot.NoteBoard:
                {
                    var last = ov.Claims.Count > 0 ? ov.Claims[ov.Claims.Count - 1] : null;
                    if (analyst && open && Near(room, RoomSpot.NoteBoard, NoteReach))
                    {
                        int digit = ClaimDigit(ov);
                        eHold = RoomActs.Claim; eTarget = digit; eSeconds = 1f; eText = F("room.prompt.claim", digit);
                    }
                    else eText = last != null ? F("room.prompt.note", last.Value) : T("room.prompt.note_empty");
                    return true;
                }
                case RoomSpot.PriceUp:
                case RoomSpot.PriceDown:
                    if (!open) eText = T("room.prompt.rung");
                    else if (analyst) eText = T("room.prompt.price_seller");
                    else if (Near(room, RoomSpot.PriceUp, PriceReach)) eText = F("room.prompt.price", ov.Price > 0 ? ov.Price.ToString() : "—", NextPrice(ov, aim.Spot == RoomSpot.PriceUp));
                    else eText = F("room.prompt.price_now", ov.Price > 0 ? ov.Price.ToString() : "—");
                    return true;
                case RoomSpot.DealBell:
                    if (!open) eText = T("room.prompt.rung");
                    else if (analyst) eText = T("room.prompt.ring_seller");
                    else if (ov.Price < 1) eText = T("room.prompt.ring_no_price");
                    else if (!ov.Contract) eText = T("room.prompt.ring_no_contract");
                    else if (Near(room, RoomSpot.DealBell, BellReach)) { eHold = RoomActs.Ring; eSeconds = 0.6f; eText = F("room.prompt.ring", ov.Price); }
                    else eText = F("room.prompt.ring", ov.Price);
                    return true;
                case RoomSpot.ClientDesk:
                case RoomSpot.Client:
                    if (carried != null && carried.Kind == RoomItem.KindContract) eText = T("room.prompt.desk_contract");
                    else if (carried != null && carried.Kind == RoomItem.KindCoffee) eText = T("room.prompt.desk_coffee");
                    else eText = T(ov.Rung ? "room.prompt.rung" : "room.prompt.client");
                    return true;
                case RoomSpot.Coffee:
                {
                    var cup = st.Item(RoomItem.Cup);
                    eText = T(st.BrewLeft > 0f ? "room.prompt.brewing" : cup != null && cup.State == RoomItem.Home && !ov.Coffee && open ? "room.prompt.coffee_client" : "room.prompt.coffee");
                    return true;
                }
            }
            return false;
        }

        static bool CanPrint(RoomState st)
        {
            var c = st.Item(RoomItem.Contract);
            return c != null && c.State == RoomItem.Home && st.PrinterLeft <= 0f;
        }

        static int NextPrice(LineOfferView ov, bool up)
        {
            if (ov.Price < 1) return Mathf.Clamp(ov.RangeMin, 1, ov.PriceMax);
            return Mathf.Clamp(ov.Price + (up ? 1 : -1), 1, Mathf.Max(1, ov.PriceMax));
        }

        /// <summary>An E tap on the client room's things; false: the room's common taps (pick up, coffee, chairs, drop).</summary>
        bool OfferTap(LineClient lc, SharedRoom room, RoomState st, RoomAim aim, RoomItem carried, int me, bool play, float now, float yaw, float pitch)
        {
            var ov = _offer;
            bool analyst = ov.Role == LineOffer.RoleAnalyst;
            bool open = play && !ov.Rung;
            switch (aim.Spot)
            {
                case RoomSpot.Terminal:
                    if (analyst && open && ov.LoggedIn && RoomAgent.AtTerminal(room, MyPose(), 1.5f))
                    {
                        if (st.FileOpenBy == me && CanPrint(st)) { RoomSync.SendCommand(RoomCmd.Print, 0, Vector3.zero, yaw, pitch); Act(RoomActs.Use, 0.6f, now); Sfx.Play("click", 0.4f); }
                        else if (st.FileOpenBy == me && st.PrinterLeft > 0f) { }
                        else if (st.FileOpenBy == me || st.FileOpenBy < 0) { RoomSync.SendCommand(RoomCmd.Use, RoomSpot.Terminal, Vector3.zero, yaw, pitch); Act(RoomActs.Use, 0.5f, now); }
                    }
                    return true;
                case RoomSpot.PriceUp:
                case RoomSpot.PriceDown:
                    if (!analyst && open && Near(room, RoomSpot.PriceUp, PriceReach))
                    {
                        int next = NextPrice(ov, aim.Spot == RoomSpot.PriceUp);
                        if (next != ov.Price) lc.Send(LineVerb.Offer, a: LineOffer.Price, b: next);
                        Act(RoomActs.Knob, 0.5f, now);
                        Sfx.Play("click", 0.4f);
                    }
                    return true;
                case RoomSpot.ClientDesk:
                case RoomSpot.Client:
                    if (carried != null && (carried.Kind == RoomItem.KindContract || carried.Kind == RoomItem.KindCoffee) && Near(room, RoomSpot.ClientDesk, DeskReach))
                    {
                        RoomSync.SendCommand(RoomCmd.Use, RoomSpot.ClientDesk, Vector3.zero, yaw, pitch);
                        Act(RoomActs.Use, 0.6f, now);
                        return true;
                    }
                    return carried == null;
                case RoomSpot.NoteBoard:
                case RoomSpot.DealBell:
                    return carried == null;
            }
            return false;
        }

        void OfferHoldDone(LineClient lc, byte act, byte target)
        {
            switch (act)
            {
                case RoomActs.Login: lc.Send(LineVerb.Offer, a: LineOffer.Login); Sfx.Play("click", 0.5f); break;
                case RoomActs.Accept: lc.Send(LineVerb.Offer, a: LineOffer.Accept); Sfx.Play("stamp", 0.35f); break;
                case RoomActs.Claim: lc.Send(LineVerb.Offer, a: LineOffer.Claim, b: target); Sfx.Play("marker", 0.6f); _claimTouched = false; break;
                case RoomActs.Ring: lc.Send(LineVerb.Offer, a: LineOffer.Bell); break;
            }
        }

        float OfferHoldSeconds(byte act)
        {
            var ov = _offer;
            switch (act)
            {
                case RoomActs.Login: return ov != null ? Mathf.Max(0.2f, ov.LoginHold) : 2f;
                case RoomActs.Accept: return ov != null ? Mathf.Max(0.2f, ov.AcceptHold) : 1.5f;
                case RoomActs.Ring: return 0.6f;
                default: return 1f;
            }
        }

        string OfferHoldText(byte act)
        {
            switch (act)
            {
                case RoomActs.Login: return T("room.hold.login");
                case RoomActs.Accept: return T("room.hold.accept");
                case RoomActs.Claim: return F("room.hold.claim", _holdTarget);
                case RoomActs.Ring: return T("room.hold.ring");
                default: return "";
            }
        }
    }
}
