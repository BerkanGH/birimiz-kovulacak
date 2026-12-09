using System;
using System.Collections.Generic;

namespace BirimizKovulacak.Core
{
    /// <summary>
    /// "Elektrik Kesildi" bots (docs/V6_SHARED_ROOMS.md §15): the hall's blackout during Nöbet Panosu. In the dark the board
    /// rests (no hold on it starts or finishes). When the lights go out the bot decides on a seeded coin whether it goes for
    /// the makas (<see cref="MakasChance"/>: Greedy almost always and fast, Mixed sometimes, Honest rarely); the body walks
    /// to its glint (<see cref="BlackoutGoal"/> = <see cref="GoalMakas"/>) and the bot picks it up when the body stands at
    /// it (<see cref="LineRoomSense.AtMakas"/>) and nobody was quicker. A Greedy holder snips up to
    /// <see cref="LineBlackoutView.SnipMax"/> rivals, a Mixed one once, an Honest one never (it just keeps it): the target is
    /// the richest rival by its own estimate (<see cref="LineBotLedger"/>), or a nearly as rich one already in reach
    /// (<see cref="LineRoomSense.Reach"/>); the body hunts it (<see cref="GoalHunt"/>, <see cref="BlackoutHuntTarget"/>) and
    /// the bot holds R (<see cref="ActSnip"/>) for the snip hold while the target stays in reach. The holder says nothing in
    /// the dark (a voice gives it away). The others wander and now and then talk ("Kim var orada?", after a snip "Bir şey
    /// kırıldı mı?", a victim "Biri primimi kesti!"); the body steps away from a ÇAT it hears. When the lights are back a bot
    /// may say the makas was not in its hands: true for everybody but the holder, and an Honest holder never says it.
    /// Seeded coins only: nothing here draws from the random stream.
    /// </summary>
    public sealed partial class LineBot
    {
        /// <summary>Where the body goes in the dark: the makas's glint, or the colleague the holder hunts
        /// (<see cref="BlackoutHuntTarget"/>); <see cref="GoalNone"/>: wander.</summary>
        public const int GoalMakas = 6, GoalHunt = 7;
        /// <summary>The snip hold the body shows (R; <see cref="RoomActTarget"/> = the victim).</summary>
        public const int ActSnip = 10;
        /// <summary>Room talk lines of the blackout (localisation v5.room.say.&lt;id&gt;; see <see cref="SayLines"/>).
        /// <see cref="SayNoMakas"/> is a claim ("Makas bende değildi."): an Honest holder never says it.</summary>
        public const int SayDarkWho = 22, SayDarkBroke = 23, SayDarkLights = 24, SayNoMakas = 25, SayDarkCut = 26, SayDarkBack = 27;

        /// <summary>A bot's chance (a seeded coin per week) to go for the makas when the lights go out.</summary>
        public const double MakasChanceGreedy = 0.9, MakasChanceMixed = 0.45, MakasChanceHonest = 0.12;
        /// <summary>A rival already in reach is snipped when its estimate is at most this much below the richest one's.</summary>
        public const double SnipNearEnough = 1.5;

        private int blackoutKey = int.MinValue, blackoutGoal, huntTarget = -1, cutSeen, mineSeen, snipAwait = -1;
        private bool wantsMakas, grabSent, saidLights, saidBack, saidCut;
        private double grabUntil, snipAwaitUntil, nextDarkTalk;
        private readonly HashSet<int> snipGiveUp = new HashSet<int>();

        /// <summary>The blackout: where the body goes (<see cref="GoalNone"/>, <see cref="GoalMakas"/>, <see cref="GoalHunt"/>).</summary>
        public int BlackoutGoal { get { return blackoutGoal; } }
        /// <summary>The colleague the holder walks up to (-1 none).</summary>
        public int BlackoutHuntTarget { get { return blackoutGoal == GoalHunt ? huntTarget : -1; } }

        private void ResetBlackout()
        {
            blackoutKey = int.MinValue; blackoutGoal = GoalNone; huntTarget = -1; cutSeen = mineSeen = 0; snipAwait = -1;
            wantsMakas = grabSent = saidLights = saidBack = saidCut = false;
            grabUntil = snipAwaitUntil = nextDarkTalk = 0;
            snipGiveUp.Clear();
        }

        /// <summary>Whether this bot goes for the makas when the lights go out (a seeded coin per week).</summary>
        public bool MakasChance(LineView v)
        {
            if (v == null) return false;
            double p = policy == LineBotPolicy.Greedy ? MakasChanceGreedy : policy == LineBotPolicy.Mixed ? MakasChanceMixed : MakasChanceHonest;
            return Coin(v.WeekId, "makas", 0, seat) < p;
        }

        /// <summary>How many snips this holder makes: Greedy all it may, Mixed one, Honest none.</summary>
        public int SnipPlan(LineBlackoutView bo)
        {
            if (bo == null || policy == LineBotPolicy.Honest) return 0;
            return policy == LineBotPolicy.Greedy ? Math.Max(0, bo.SnipMax) : Math.Min(1, Math.Max(0, bo.SnipMax));
        }

        private static bool InDark(LineBlackoutView bo, double now) { return bo != null && !bo.Over && now >= bo.Start && now < bo.End; }

        /// <summary>One step of the board's play while the lights are out (<see cref="BoardStep"/> hands over).</summary>
        private LineAction BlackoutStep(LineView v, LineBlackoutView bo, double now)
        {
            act = act == ActSnip ? act : ActNone;
            boardWants = false;
            eraseTarget = -1;
            int key = v.WeekId * 8 + v.Task.Number;
            if (blackoutKey != key)
            {
                blackoutKey = key;
                wantsMakas = MakasChance(v);
                // a few seconds of "who turned the lights off": the first line comes from somebody not going for the makas
                nextDarkTalk = now + 1.5 + 4.0 * Coin(v.WeekId, "darktalk", 0, seat);
                if (!wantsMakas && !saidLights && Coin(v.WeekId, "darklights", 0, seat) < 0.35) { saidLights = true; Say(SayDarkLights, now); }
            }
            // a snip on me: the private notice (it says so out loud, once: the voice is true)
            if (bo.Cut.Count > cutSeen)
            {
                cutSeen = bo.Cut.Count;
                if (!saidCut && !bo.Holding) { saidCut = true; Say(SayDarkCut, now); }
            }
            wakeWanted = Math.Min(wakeWanted, bo.End);
            if (bo.Holding) return HolderStep(v, bo, now);
            act = ActNone;
            // the makas: walk to its glint and pick it up (once; a refusal means somebody was quicker)
            if (wantsMakas && !bo.Taken)
            {
                blackoutGoal = GoalMakas;
                if (grabSent && now < grabUntil) { wakeWanted = Math.Min(wakeWanted, Math.Min(grabUntil, now + 0.25)); return null; }
                if (!sense.AtMakas) { wakeWanted = Math.Min(wakeWanted, now + 0.25); return null; }
                grabSent = true;
                grabUntil = now + 1.5;
                return Action(v, LineVerb.Blackout, a: LineBlackout.Grab);
            }
            blackoutGoal = GoalNone;
            // the others: now and then a word into the dark (never a claim)
            if (now >= nextDarkTalk)
            {
                nextDarkTalk = now + 5.0 + 6.0 * Coin(v.WeekId, "darkgap", (int)now, seat);
                if (sense.HeardSnip && Coin(v.WeekId, "darkbroke", (int)now, seat) < 0.6) Say(SayDarkBroke, now);
                else if (Coin(v.WeekId, "darkwho", (int)now, seat) < 0.4) Say(SayDarkWho, now);
            }
            wakeWanted = Math.Min(wakeWanted, Math.Max(now + 0.25, nextDarkTalk));
            return null;
        }

        /// <summary>The holder: hunts its target and snips it (never a word in the dark).</summary>
        private LineAction HolderStep(LineView v, LineBlackoutView bo, double now)
        {
            say = -1;
            sayUntil = 0;
            // the view is the truth: after a snip, wait until it shows
            if (snipAwait >= 0)
            {
                bool shown = bo.Mine.Exists(s => s.Victim == snipAwait);
                if (!shown && now < snipAwaitUntil) { wakeWanted = Math.Min(wakeWanted, Math.Min(snipAwaitUntil, now + 0.25)); return null; }
                if (!shown) snipGiveUp.Add(snipAwait);
                snipAwait = -1;
            }
            int plan = SnipPlan(bo);
            var done = new HashSet<int>();
            foreach (var s in bo.Mine) done.Add(s.Victim);
            double hold = Math.Max(0.1, bo.SnipHold);
            if (bo.Mine.Count >= plan || bo.End - now < hold + 0.3)
            {
                act = ActNone; blackoutGoal = GoalNone; huntTarget = -1;
                return null;
            }
            // the target: the richest rival not snipped yet; a nearly as rich one already in reach is taken at once
            var est = ledger.Estimate(config);
            int best = -1, nearBest = -1;
            double bestWorth = double.NegativeInfinity, nearWorth = double.NegativeInfinity;
            foreach (var p in v.Players)
            {
                int id = p.Id;
                if (id == seat || done.Contains(id) || snipGiveUp.Contains(id) || !p.Connected) continue;
                double w = Worth(est, id);
                if (w > bestWorth + 1e-9) { bestWorth = w; best = id; }
                if (InReach(id) && w > nearWorth + 1e-9) { nearWorth = w; nearBest = id; }
            }
            int target = nearBest >= 0 && nearWorth >= bestWorth - SnipNearEnough ? nearBest : best;
            // a hold already running on somebody still in reach goes on
            if (act == ActSnip && InReach(actTarget) && !done.Contains(actTarget)) target = actTarget;
            if (target < 0) { act = ActNone; blackoutGoal = GoalNone; huntTarget = -1; return null; }
            huntTarget = target;
            blackoutGoal = GoalHunt;
            if (!InReach(target)) { act = ActNone; wakeWanted = Math.Min(wakeWanted, now + 0.25); return null; }
            if (act != ActSnip || actTarget != target) { act = ActSnip; actTarget = target; actStart = now; }
            if (now >= actStart + hold - 1e-9)
            {
                act = ActNone;
                snipAwait = target;
                snipAwaitUntil = now + 1.5;
                return Action(v, LineVerb.Blackout, target, LineBlackout.Snip);
            }
            wakeWanted = Math.Min(wakeWanted, actStart + hold);
            return null;
        }

        private bool InReach(int id) { return id >= 0 && id < 31 && (sense.Reach & (1 << id)) != 0; }

        /// <summary>After the lights: a word now and then (the holder's "not me" is a lie, which an Honest bot never tells).</summary>
        private void AfterBlackout(LineView v, LineBlackoutView bo, double now)
        {
            blackoutGoal = GoalNone; huntTarget = -1;
            if (act == ActSnip) act = ActNone;
            if (saidBack) return;
            saidBack = true;
            double u = Coin(v.WeekId, "darkback", 0, seat);
            bool holder = bo.Holding;
            if (holder && policy == LineBotPolicy.Honest) return; // (it may stay silent; it never lies)
            if (u < (holder ? 0.4 : 0.3)) Say(SayNoMakas, now);
            else if (!holder && u < 0.5) Say(SayDarkBack, now);
        }
    }
}
