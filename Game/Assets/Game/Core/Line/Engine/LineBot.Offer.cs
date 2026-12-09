using System;
using System.Collections.Generic;

namespace BirimizKovulacak.Core
{
    /// <summary>
    /// "Müşteri Teklifi" bots (docs/V6_SHARED_ROOMS.md). The bot decides where its body goes (<see cref="OfferGoal"/>) and
    /// sends the engine verbs; the body (Unity's RoomAgent, LineSim's room model) walks, runs the errands (print the
    /// contract and bring it to the desk, bring a coffee) and reports what it sees in <see cref="LineRoomSense"/>.
    /// Analist: logs in, reads the file a moment; a liar (Greedy when a commission is offered; Mixed on the week's level
    /// coin; Honest never) accepts it when nobody looks over its shoulder, then writes T (or the live budget, if lower) on
    /// the note board; an honest one writes the live budget. A coffee first (sometimes), the claim, the contract last.
    /// Satışçı: stays near the client; trusts a claim that cannot be a lie (its implied budget ≥ the range's max − 1), else
    /// on a coin (<see cref="OfferVerifyChance"/>) walks to the terminal to read the file over the Analist's shoulder (the
    /// client's patience pays for it); prices the live budget it read, else the claim adjusted for the patience lost and
    /// the coffee since; rings once the contract lies on the desk and every Analist has written a claim (or late in the
    /// play). No claim late in the play: the range's min.
    /// </summary>
    public sealed partial class LineBot
    {
        /// <summary>Where the body goes in the client room: nowhere in particular, near the client, the terminal (an Analist:
        /// log in and read; a Satışçı: read over the Analist's shoulder), the note board, the contract errand (terminal:
        /// print, printer: take it, the client's desk: put it down), the coffee errand (machine, desk).</summary>
        public const int GoalNone = 0, GoalClient = 1, GoalTerminal = 2, GoalNote = 3, GoalContract = 4, GoalCoffee = 5;

        /// <summary>Müşteri Teklifi holds the body shows (<see cref="RoomAct"/>): logging in (E), accepting the commission
        /// (R, secret), writing the claim (E, <see cref="RoomActTarget"/> = the number), flipping the price board
        /// (<see cref="RoomActTarget"/> = the price), ringing the bell.</summary>
        public const int ActLogin = 5, ActAccept = 6, ActClaim = 7, ActPrice = 8, ActBell = 9;

        /// <summary>Policy defaults (LineSim may override per bot): a Satışçı's chance to check a claim that could be a lie,
        /// an Analist's chance to bring a coffee.</summary>
        public const double VerifyHonest = 0.4, VerifyGreedy = 0.7, VerifyMixed = 0.55;
        public const double CoffeeHonest = 0.5, CoffeeGreedy = 0.25, CoffeeMixed = 0.4;
        public const double ClaimHold = 1.0, PriceHold = 0.6, BellHold = 0.4;
        /// <summary>Seconds an Analist reads the file after logging in; a Satışçı waits at the terminal at most this long for
        /// the file to open; an unwatched moment a liar waits for at most this long after logging in.</summary>
        public const double ReadSeconds = 1.8, VerifyWait = 22.0, AcceptWait = 8.0;

        /// <summary>NaN: the policy default.</summary>
        public double OfferVerifyChance = double.NaN;
        public double OfferCoffeeChance = double.NaN;
        /// <summary>A Mixed Analist's chance to take an offered commission; NaN: the week's level (<see cref="MixedTakeChance"/>).</summary>
        public double OfferLieChance = double.NaN;

        private int offerGoal;
        private double offerReadUntil = -1, offerVerifyUntil = -1, offerCoffeeUntil = -1, offerLoginSeen = -1;
        private bool offerVerifyDecided, offerVerifying, offerCoffeeDone, offerAcceptGaveUp;
        private int offerClaimKey = -1, offerPriceWant = -1;

        public int OfferGoal { get { return offerGoal; } }
        /// <summary>The Satışçı is checking a claim (walks to the terminal) right now.</summary>
        public bool OfferVerifying { get { return offerVerifying; } }

        private void ResetOffer()
        {
            offerGoal = GoalNone;
            offerReadUntil = offerVerifyUntil = offerCoffeeUntil = offerLoginSeen = -1;
            offerVerifyDecided = offerVerifying = offerCoffeeDone = offerAcceptGaveUp = false;
            offerClaimKey = offerPriceWant = -1;
        }

        /// <summary>Whether this Analist takes the commission offered in the view (a seeded coin per week: no random draw).</summary>
        public bool OfferLies(LineView v)
        {
            var ov = v != null && v.Task != null ? v.Task.Offer : null;
            if (ov == null || ov.Role != LineOffer.RoleAnalyst || ov.Offered != 1) return false;
            if (policy == LineBotPolicy.Honest) return false;
            if (policy == LineBotPolicy.Greedy) return true;
            double p = !double.IsNaN(OfferLieChance) ? OfferLieChance : MixedTakeChance(v.Stakes != null ? v.Stakes.Level(TaskKind.ClientOffer) : LineStakes.Normal);
            return Coin(v.WeekId, "offerlie", v.Task.Number, seat) < p;
        }

        /// <summary>Whether this Satışçı checks a claim that could be a lie (a seeded coin per week).</summary>
        public bool OfferChecks(LineView v)
        {
            double p = !double.IsNaN(OfferVerifyChance) ? OfferVerifyChance
                : policy == LineBotPolicy.Honest ? VerifyHonest : policy == LineBotPolicy.Greedy ? VerifyGreedy : VerifyMixed;
            return v != null && Coin(v.WeekId, "offerverify", v.Task != null ? v.Task.Number : 0, seat) < p;
        }

        private bool OfferWantsCoffee(LineView v)
        {
            double p = !double.IsNaN(OfferCoffeeChance) ? OfferCoffeeChance
                : policy == LineBotPolicy.Honest ? CoffeeHonest : policy == LineBotPolicy.Greedy ? CoffeeGreedy : CoffeeMixed;
            return Coin(v.WeekId, "offercoffee", v.Task.Number, seat) < p;
        }

        /// <summary>The latest claim of each Analist; the one whose implied budget (the value, the patience lost since then
        /// added back, the coffee taken off) is the highest. Null when nobody wrote one.</summary>
        public static LineOfferClaimView OfferBestClaim(LineOfferView ov)
        {
            if (ov == null) return null;
            LineOfferClaimView best = null;
            foreach (int a in ov.Analysts)
            {
                LineOfferClaimView last = null;
                foreach (var c in ov.Claims) if (c != null && c.By == a) last = c;
                if (last != null && (best == null || OfferImplied(ov, last) > OfferImplied(ov, best))) best = last;
            }
            return best;
        }

        /// <summary>The client's base budget a claim implies.</summary>
        public static int OfferImplied(LineOfferView ov, LineOfferClaimView c) { return c.Value + c.Lost - c.Coffee * ov.CoffeeBonus; }

        /// <summary>A claim that cannot hide a commission: its implied budget is at the top of the range (T = b − gap is
        /// below the range's max − 1, so a lie never shows that high).</summary>
        public static bool OfferPlausible(LineOfferView ov, LineOfferClaimView c) { return OfferImplied(ov, c) >= ov.RangeMax - 1; }

        /// <summary>The price this Satışçı wants now: the live budget it read on the file (read after the latest claim, or with
        /// no claim), else the claim adjusted for the patience lost and the coffee since; -1 = nothing to go on.</summary>
        public static int OfferPriceFor(LineOfferView ov)
        {
            if (ov == null) return -1;
            var claim = OfferBestClaim(ov);
            LineOfferSeenView read = null;
            foreach (var s in ov.Seen) if (s != null && (read == null || s.Time > read.Time)) read = s;
            int want = -1;
            if (read != null && (claim == null || read.Time >= claim.Time - 1e-6))
                want = read.Budget + (ov.Coffee ? ov.CoffeeBonus : 0) - ov.Lost;
            else if (claim != null)
                want = claim.Value - (ov.Lost - claim.Lost) + ((ov.Coffee ? 1 : 0) - claim.Coffee) * ov.CoffeeBonus;
            if (want < 0 && read == null && claim == null) return -1;
            return Math.Max(1, Math.Min(ov.PriceMax, want));
        }

        private LineAction OfferStep(LineView v, LineConfig config, double now)
        {
            var ov = v.Task.Offer;
            if (ov == null) return null;
            if (RoomStart(v, config, now)) ResetOffer();
            if (ov.Rung) { act = ActNone; offerGoal = GoalClient; offerVerifying = false; return null; }
            return ov.Role == LineOffer.RoleAnalyst ? AnalystStep(v, ov, now) : SellerStep(v, ov, now);
        }

        /// <summary>A hold in progress: finished (the verb) when its time is up and <paramref name="still"/> holds, dropped
        /// when it no longer does.</summary>
        private LineAction Hold(LineView v, double hold, bool still, int a, int b, double now)
        {
            if (!still) { act = ActNone; return null; }
            if (now >= actStart + hold - 1e-9)
            {
                act = ActNone;
                awaitVerb = a; awaitTarget = b; awaitUntil = now + 1.5;
                return Action(v, LineVerb.Offer, a: a, b: b);
            }
            wakeWanted = Math.Min(wakeWanted, actStart + hold);
            return null;
        }

        private LineAction Begin(int what, int target, double hold, double now)
        {
            act = what; actTarget = target; actStart = now;
            wakeWanted = Math.Min(wakeWanted, now + hold);
            return null;
        }

        /// <summary>After a verb, the view is the truth: wait until it shows (or a refusal is clear).</summary>
        private bool OfferAwaiting(LineOfferView ov, double now)
        {
            if (awaitVerb < 0) return false;
            bool shown;
            switch (awaitVerb)
            {
                case LineOffer.Login: shown = ov.LoggedIn; break;
                case LineOffer.Accept: shown = ov.Accepted; break;
                case LineOffer.Claim: shown = ov.Claims.Exists(c => c != null && c.By == seat && c.Value == awaitTarget); break;
                case LineOffer.Price: shown = ov.Price == awaitTarget; break;
                default: shown = ov.Rung; break;
            }
            if (!shown && now < awaitUntil) { wakeWanted = Math.Min(awaitUntil, now + 0.25); return true; }
            awaitVerb = -1;
            return false;
        }

        private LineAction AnalystStep(LineView v, LineOfferView ov, double now)
        {
            if (OfferAwaiting(ov, now)) return null;
            if (!ov.LoggedIn)
            {
                offerGoal = GoalTerminal;
                if (act == ActLogin) return Hold(v, Math.Max(0.1, ov.LoginHold), sense.AtTerminal, LineOffer.Login, 0, now);
                if (sense.AtTerminal) return Begin(ActLogin, -1, Math.Max(0.1, ov.LoginHold), now);
                wakeWanted = Math.Min(wakeWanted, now + 0.25);
                return null;
            }
            if (offerLoginSeen < 0)
            {
                offerLoginSeen = now;
                offerReadUntil = now + ReadSeconds + 0.8 * Coin(v.WeekId, "offerread", 0, seat);
            }
            // the commission: only while nobody reads over its shoulder; watched for too long, it plays honest
            bool lie = OfferLies(v) && !offerAcceptGaveUp;
            if (lie && !ov.Accepted)
            {
                offerGoal = GoalTerminal;
                if (act == ActAccept) return Hold(v, Math.Max(0.1, ov.AcceptHold), sense.AtTerminal && sense.FileOpen, LineOffer.Accept, 0, now);
                if (sense.AtTerminal && sense.FileOpen && !sense.Watched) return Begin(ActAccept, -1, Math.Max(0.1, ov.AcceptHold), now);
                if (now - offerLoginSeen > AcceptWait) offerAcceptGaveUp = true;
                else { wakeWanted = Math.Min(wakeWanted, now + 0.25); return null; }
            }
            if (act == ActAccept || act == ActLogin) act = ActNone;
            if (now < offerReadUntil) { offerGoal = GoalTerminal; wakeWanted = Math.Min(wakeWanted, offerReadUntil); return null; }
            // a coffee first (it goes into the claim), at most one per room
            if (!ov.Coffee && !offerCoffeeDone && OfferWantsCoffee(v))
            {
                if (offerCoffeeUntil < 0) offerCoffeeUntil = now + 25.0;
                if (now < offerCoffeeUntil) { offerGoal = GoalCoffee; wakeWanted = Math.Min(wakeWanted, now + 0.5); return null; }
                offerCoffeeDone = true;
            }
            // the claim: the live budget, or (the commission taken) T when that is lower
            int live = Math.Max(1, ov.LiveBudget);
            int value = ov.Accepted && ov.Threshold >= 0 ? Math.Min(ov.Threshold, live) : live;
            int key = v.WeekId * 8 + v.Task.Number;
            if (offerClaimKey != key)
            {
                offerGoal = GoalNote;
                if (act == ActClaim) return Hold(v, ClaimHold, sense.AtBoard, LineOffer.Claim, actTarget, now) is LineAction a1 ? Claimed(a1, key) : null;
                if (sense.AtBoard) return Begin(ActClaim, value, ClaimHold, now);
                wakeWanted = Math.Min(wakeWanted, now + 0.25);
                return null;
            }
            // the contract to the desk (unless the other Analist brought one)
            offerGoal = ov.Contract ? GoalClient : GoalContract;
            if (!ov.Contract) wakeWanted = Math.Min(wakeWanted, now + 0.5);
            return null;
        }

        /// <summary>Every Analist of the room has written a claim.</summary>
        public static bool OfferAllClaimed(LineOfferView ov)
        {
            foreach (int a in ov.Analysts)
                if (!ov.Claims.Exists(c => c != null && c.By == a)) return false;
            return true;
        }

        private LineAction Claimed(LineAction a, int key)
        {
            offerClaimKey = key;
            return a;
        }

        private LineAction SellerStep(LineView v, LineOfferView ov, double now)
        {
            if (OfferAwaiting(ov, now)) return null;
            var claim = OfferBestClaim(ov);
            LineOfferSeenView read = null;
            foreach (var s in ov.Seen) if (s != null && (read == null || s.Time > read.Time)) read = s;
            bool readSince = read != null && (claim == null || read.Time >= claim.Time - 1e-6);
            // a claim that could hide a commission: check it on a coin (once per task)
            if (claim != null && !offerVerifyDecided)
            {
                offerVerifyDecided = true;
                offerVerifying = !OfferPlausible(ov, claim) && OfferChecks(v);
                offerVerifyUntil = now + VerifyWait;
            }
            if (offerVerifying && (readSince || now >= offerVerifyUntil)) offerVerifying = false;
            offerGoal = offerVerifying ? GoalTerminal : GoalClient;
            if (offerVerifying) { act = ActNone; wakeWanted = Math.Min(wakeWanted, now + 0.25); return null; }
            int want = OfferPriceFor(ov);
            bool late = v.PhaseEndTime - now < 12.0;
            if (want < 0 && late && ov.Contract) want = Math.Max(1, ov.RangeMin);
            offerPriceWant = want;
            if (!sense.AtClient) { act = ActNone; wakeWanted = Math.Min(wakeWanted, now + 0.25); return null; }
            if (want < 0) { wakeWanted = Math.Min(wakeWanted, now + 0.5); return null; }
            if (act == ActPrice) return Hold(v, PriceHold, actTarget == want, LineOffer.Price, want, now);
            if (ov.Price != want) return Begin(ActPrice, want, PriceHold, now);
            if (!ov.Contract) { act = ActNone; wakeWanted = Math.Min(wakeWanted, now + 0.5); return null; }
            // a trio: the bell waits for the other Analist's claim until late (a higher one gives a liar away; r3_p5: the
            // contract came first and the bell rang on the liar's number)
            if (!late && act != ActBell && !OfferAllClaimed(ov)) { wakeWanted = Math.Min(wakeWanted, now + 0.5); return null; }
            if (act == ActBell) return Hold(v, BellHold, true, LineOffer.Bell, 0, now);
            return Begin(ActBell, -1, BellHold, now);
        }
    }
}
