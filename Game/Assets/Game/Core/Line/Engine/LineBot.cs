using System;
using System.Collections.Generic;

namespace BirimizKovulacak.Core
{
    public enum LineBotPolicy : byte
    {
        /// <summary>Share, leave, volunteer when needed; open every file it holds at the meeting (returning any silence money).</summary>
        Honest = 0,
        /// <summary>Take, take, skip; a file it holds: unpaid, opened at the meeting; paid, shredded or (a seeded 50% coin)
        /// kept and opened late, in the crisis calls.</summary>
        Greedy = 1,
        /// <summary>Honest or greedy, seeded per decision; its task choices follow the week's stakes (take / skip with
        /// 25 / 50 / 75% at the small / normal / big level).</summary>
        Mixed = 2,
    }

    /// <summary>How a bot decides to punish (v5.3: the files it holds; legacy rules: the whistle in the Petty Cash break
    /// and the investigation in meeting 1).</summary>
    public enum LineBotPunishStyle : byte
    {
        /// <summary>
        /// The silence deals (docs/V5_BOT_TALK.md §4.1). Honest mode punishes and returns any silence money the target
        /// sent it (a transfer back); Greedy mode sells: Mixed acts as Honest or as Greedy per colleague (seeded 50/50).
        /// v5.3, files (<see cref="LineBot.FilePlan"/>): Honest mode opens at the meeting's dossier; Greedy mode opens at
        /// the meeting when it was not paid, and when it was paid it shreds the file (the deal kept) or, on a seeded 50%
        /// coin, keeps the money and opens late, during the crisis calls (the betrayal).
        /// Legacy rules (v5.1 / v5.2, one shot): Greedy mode never punishes unless paid, then on the same 50% coin.
        /// The coins are hashes of the bot's seed, the week, the kind and the target, so <see cref="LineBot.WillPunish"/>
        /// and <see cref="LineBot.FilePlan"/> can preview them (the talk) and they never draw from the bot's random stream.
        /// </summary>
        Deals = 0,
        /// <summary>The v5.0 prototype rule, for LineSim --rules old: every witness whistles at once; Greedy (Mixed on a coin
        /// from the bot's random stream, drawn again in each meeting phase) investigates a group-mate it saw take.</summary>
        Legacy = 1,
    }

    /// <summary>How a bot fills its ballots (meeting suç ballots, the crisis vote, the final firing votes).</summary>
    public enum LineBotVoteStyle : byte
    {
        /// <summary>The v5 prototype rule: a culprit the bot saw take, else the highest suç (seeded tie-break).</summary>
        MostBlame = 0,
        /// <summary>Play to win: the rival the bot estimates to be the richest among the options (<see cref="LineBotLedger"/>,
        /// plus a small fixed per-bot noise so bots disagree a little; seeded tie-break). The fired player's desk goes to
        /// the voters, and the richest player wins.</summary>
        Richest = 1,
    }

    /// <summary>
    /// Shared rooms (docs/V6_SHARED_ROOMS.md): what the Game layer's room tells a bot about its body before
    /// <see cref="LineBot.Next"/> (<see cref="LineBot.SetRoomSense"/>). The engine never sees it.
    /// </summary>
    public sealed class LineRoomSense
    {
        /// <summary>The body stands in its shared room (the vault room or the hall).</summary>
        public bool InRoom;
        /// <summary>Kasa Sayımı: the bundle the body carries (-1 none).</summary>
        public int Carrying = -1;
        /// <summary>Kasa Sayımı: in reach of the counting machine.</summary>
        public bool AtMachine;
        /// <summary>Nöbet Panosu: in reach of the board and facing it.</summary>
        public bool AtBoard;
        /// <summary>A roommate sees the body right now (direct sight).</summary>
        public bool Watched;
        /// <summary>Kasa Sayımı: in the safe camera's frame while the camera is not turned away.</summary>
        public bool OnCamera;
        /// <summary>Kasa Sayımı: the vault is open.</summary>
        public bool VaultOpen;
        /// <summary>Kasa Sayımı: a roommate carries a bundle away from the machine (a pocket could happen now).</summary>
        public bool RoommateCarrying;
        /// <summary>Kasa Sayımı: a roommate stands in the vault alcove (out of direct sight, in the safe camera's frame).</summary>
        public bool RoommateAtVault;
        /// <summary>Müşteri Teklifi: within the client's reach (a Satışçı there keeps the client patient).</summary>
        public bool AtClient;
        /// <summary>Müşteri Teklifi: at the terminal and facing it.</summary>
        public bool AtTerminal;
        /// <summary>Müşteri Teklifi, an Analist: my client file is open on the terminal now.</summary>
        public bool FileOpen;
        /// <summary>The hall's blackout: the body stands at the makas lying on the floor (it may pick it up).</summary>
        public bool AtMakas;
        /// <summary>The hall's blackout: colleagues within the makas's reach of the body now (bit = seat).</summary>
        public int Reach;
        /// <summary>The hall's blackout: the body heard a snip ("ÇAT!") a moment ago.</summary>
        public bool HeardSnip;
    }

    /// <summary>
    /// A view-only synthetic player (spec §13). It never calls, texts or uses the recorder. <see cref="Next"/> returns at
    /// most one action per call; call it until it returns null. With <see cref="ThinkSeconds"/> &gt; 0 the bot waits a
    /// seeded delay after each phase starts (see <see cref="WakeAt"/>).
    /// Punishments (<see cref="PunishStyle"/>, default <see cref="LineBotPunishStyle.Deals"/>): the files it holds (v5.3;
    /// legacy rules: whistles and investigations) follow the silence-deal rules; the only transfers the bot itself sends
    /// are Honest's returns of silence money (<see cref="TransferHoldUntil"/> keeps them apart from the talker's payments).
    /// Talk support (docs/V5_BOT_TALK.md): <see cref="PlannedTaskChoice"/> and <see cref="PlannedVote"/> preview a decision
    /// before the bot makes it by running the same policy on a copy of its random state, so they never change what it does.
    /// Calls, chat lines and payments are <see cref="LineBotTalker"/>'s job.
    /// Votes (<see cref="VoteStyle"/>, default <see cref="LineBotVoteStyle.Richest"/>): every policy names the rival it
    /// estimates to be the richest, from its own <see cref="LineBotLedger"/> (fed every view in <see cref="Next"/>). Once the
    /// talker has announced a crisis / final vote (<see cref="CommitVote"/>), the bot casts exactly that target even if a
    /// transfer or a prank changes its estimate before the ballot (an announced vote never silently changes).
    /// Prim declarations (v5.2, <see cref="PlannedDeclaration"/>): a candidate bot declares once, as soon as it may. Honest
    /// declares its real prim; Greedy understates it (roughly 40% less, at least 2 less, never below 3); Mixed does one or
    /// the other on a seeded coin. The coins are hashes like the silence deals', so the talk can preview them and no
    /// draw is taken from the random stream. Votes never use anybody's declaration.
    /// </summary>
    public sealed partial class LineBot
    {
        private readonly int seat;
        private readonly LineRandom rng;
        private readonly LineBotPolicy policy;
        private uint request;
        private int week = int.MinValue;
        private LinePhase phase;
        private double phaseStart = double.NaN;
        private double readyAt;
        private bool triedWhistle, triedInvestigation;
        /// <summary>Deals: punishments already sent this week (key: kind * 16 + target), when each task kind started (silence
        /// money counts from there), my group's revealed choices per task kind, and a sent return waiting to show in the view.</summary>
        private readonly HashSet<int> punished = new HashSet<int>();
        /// <summary>Files: when this bot last sent an open / shred for a file (key: kind * 16 + target); a client's view
        /// lags, so the same file is not acted on again for a few seconds.</summary>
        private readonly Dictionary<int, double> fileSent = new Dictionary<int, double>();
        private readonly double[] kindStart = { double.NaN, double.NaN, double.NaN, double.NaN, double.NaN };
        private readonly int[][] groupChoices = { null, null, null, null, null };
        private double refundWaitUntil = double.NegativeInfinity;
        private int refundTo = -1;
        /// <summary>Returns of silence money this bot sent (target, amount, time): matched with the view's transfers.</summary>
        private readonly List<double[]> returned = new List<double[]>();
        /// <summary>Earliest time the bot wants to be asked again after a null (a return waiting for the transfer limit).</summary>
        private double wakeWanted = double.PositiveInfinity;
        /// <summary>Talk previews: the task choice / first ballot this bot sent in the phase that started at
        /// <see cref="decidedAt"/> (the view may not show it yet).</summary>
        private double decidedAt = double.NaN;
        private int decidedChoice = -1, decidedVote = -1;
        /// <summary>Players this bot saw take in a task (from its own group reveals) or exposed publicly.</summary>
        private readonly HashSet<int> culprits = new HashSet<int>();
        /// <summary>Richest votes: the bot's estimate of everyone's prim, and its fixed per-target noise salt.</summary>
        private readonly LineBotLedger ledger;
        private readonly uint salt;
        private LineConfig config;
        /// <summary>Announced votes (Richest): crisis = key -1, final round r = key r; for the week <see cref="commitWeek"/>.</summary>
        private readonly Dictionary<int, int> committed = new Dictionary<int, int>();
        private int commitWeek = int.MinValue;
        private const int CrisisKey = -1;
        /// <summary>The prim declaration this bot sent (v5.2): the amount and the prim it really had then; -1 = none yet.</summary>
        private int declaredAmount = -1, declaredPrim = -1;

        /// <summary>Maximum seeded delay before acting in a phase (0 = act immediately).</summary>
        public double ThinkSeconds;
        /// <summary>Earliest host time the bot wants to be asked again (+∞ = nothing to do in this phase).</summary>
        public double WakeAt { get; private set; } = double.PositiveInfinity;
        public LineBotPolicy Policy { get { return policy; } }
        /// <summary>How this bot votes (default: the estimated richest rival).</summary>
        public LineBotVoteStyle VoteStyle { get; set; } = LineBotVoteStyle.Richest;
        /// <summary>How this bot punishes (default: the v5.1 silence deals).</summary>
        public LineBotPunishStyle PunishStyle { get; set; } = LineBotPunishStyle.Deals;
        /// <summary>Host time before which neither the bot nor its talker sends another transfer (the engine allows one per
        /// <see cref="LineConfig.TransferMinInterval"/>; a client's view lags, so both sides note what they sent here).</summary>
        public double TransferHoldUntil { get; private set; } = double.NegativeInfinity;

        /// <summary>The talker sent a transfer at <paramref name="now"/>: the bot waits before sending its own.</summary>
        public void NoteTransfer(double now, LineConfig config)
        {
            TransferHoldUntil = Math.Max(TransferHoldUntil, now + (config ?? LineConfig.CreateDefault()).TransferMinInterval + 0.3);
        }

        public LineBot(int seat, int seed, LineBotPolicy policy = LineBotPolicy.Honest)
        {
            if (seat < 0 || seat >= LineProtocol.MaxPlayers || (byte)policy > (byte)LineBotPolicy.Mixed) throw new ArgumentException("Invalid bot.");
            this.seat = seat;
            this.policy = policy;
            rng = new LineRandom(seed);
            ledger = new LineBotLedger(seat);
            salt = unchecked((uint)seed * 2654435761u);
        }

        private LineAction Action(LineView v, LineVerb verb, int target = -1, int a = -1, int b = -1)
        {
            return new LineAction(v.WeekId, ++request, verb, target, a, b);
        }

        /// <summary>Whether a decision is greedy: Greedy always, Honest never, Mixed with probability
        /// <paramref name="p"/> (one draw).</summary>
        private bool Greedy(LineRandom r, double p = 0.5)
        {
            if (policy == LineBotPolicy.Mixed) return r.Unit() < p;
            return policy == LineBotPolicy.Greedy;
        }

        /// <summary>"Haftanın gündemi": Mixed's chance to take / skip in a task of this level: 25% small, 50% normal,
        /// 75% big (fixed stakes: every task is normal).</summary>
        public static double MixedTakeChance(int level)
        {
            return level == LineStakes.Small ? 0.25 : level == LineStakes.Big ? 0.75 : 0.5;
        }

        public LineAction Next(LineView v, LineConfig config, double now)
        {
            WakeAt = double.PositiveInfinity;
            if (v == null || v.Me != seat) return null;
            if (config != null) this.config = config;
            // learning what the view shows is not a decision (no random draw): every view feeds the estimate
            ledger.Ingest(v);
            if (v.Phase == LinePhase.Results || v.Phase == LinePhase.Abandoned || v.Phase == LinePhase.None) return null;
            var me = v.Players.Find(p => p.Id == seat);
            if (me == null || !me.Connected) return null;
            if (week != v.WeekId)
            {
                week = v.WeekId; culprits.Clear(); phaseStart = double.NaN;
                punished.Clear(); fileSent.Clear(); returned.Clear(); refundTo = -1; refundWaitUntil = TransferHoldUntil = double.NegativeInfinity;
                declaredAmount = declaredPrim = -1;
                for (int i = 0; i < kindStart.Length; i++) { kindStart[i] = double.NaN; groupChoices[i] = null; }
                ResetRoom();
            }
            if (v.Phase == LinePhase.TaskPlay && v.Task != null && (int)v.Task.Kind < kindStart.Length && double.IsNaN(kindStart[(int)v.Task.Kind]))
                kindStart[(int)v.Task.Kind] = v.PhaseStartTime;
            RememberGroup(v);
            if (v.Phase != phase || v.PhaseStartTime != phaseStart)
            {
                phase = v.Phase;
                phaseStart = v.PhaseStartTime;
                triedWhistle = triedInvestigation = false;
                decidedChoice = decidedVote = -1;
                decidedAt = double.NaN;
                ClearRoomAct();
                double length = Math.Max(0, v.PhaseEndTime - v.PhaseStartTime);
                readyAt = v.PhaseStartTime + (ThinkSeconds > 0 ? Math.Min(rng.Unit() * ThinkSeconds, 0.8 * length) : 0);
                Learn(v, culprits);
            }
            if (now < readyAt) { WakeAt = readyAt; return null; }
            wakeWanted = double.PositiveInfinity;
            var action = Decide(v, config ?? LineConfig.CreateDefault(), now);
            WakeAt = action == null ? wakeWanted : now;
            return action;
        }

        private void Learn(LineView v, HashSet<int> into)
        {
            if (v.Task != null && v.Task.Revealed && v.Task.Kind != TaskKind.WeekendShift)
                foreach (var choice in v.Task.Choices)
                    if (choice.Player != seat && choice.Choice == LineChoice.Take) into.Add(choice.Player);
            if (v.Meeting != null)
                foreach (var line in v.Meeting.Dossier)
                {
                    if (line.Kind == DossierKind.CashCaught) into.Add(line.Player);
                    if (line.Kind == DossierKind.Whistle) into.Add(line.Other);
                    if (line.Kind == DossierKind.Investigation && line.N1 == 1) into.Add(line.Other);
                }
            // an opened file is public in every phase
            if (v.Files != null) foreach (var f in v.Files.Opened) if (f != null && f.Target != seat) into.Add(f.Target);
        }

        private LineAction Decide(LineView v, LineConfig config, double now)
        {
            var m = v.Mine;
            bool deals = PunishStyle == LineBotPunishStyle.Deals;
            switch (v.Phase)
            {
                case LinePhase.TaskPlay:
                    if (v.Task != null && v.Task.Kind == TaskKind.CashCount) return CountStep(v, config, now);
                    if (v.Task != null && v.Task.Board != null) return BoardStep(v, config, now);
                    if (v.Task != null && v.Task.Offer != null) return OfferStep(v, config, now);
                    if (v.Task == null || v.Task.Submitted) break;
                    int choice = Choose(v, rng);
                    decidedChoice = choice;
                    decidedAt = phaseStart;
                    return Action(v, LineVerb.SubmitTask, a: choice);
                case LinePhase.Break:
                    if (v.Features.FilesOpen) break; // v5.3: no whistle; the files are decided below
                    if (deals)
                    {
                        var whistle = Punish(v, config, true);
                        if (whistle != null) return whistle;
                    }
                    else if (!triedWhistle && m.WitnessOf.Count > 0)
                    {
                        triedWhistle = true;
                        return Action(v, LineVerb.Whistle, m.WitnessOf[0]);
                    }
                    break;
                case LinePhase.MeetingDossier:
                case LinePhase.MeetingDiscussion:
                    Learn(v, culprits);
                    if (v.Features.FilesOpen) break; // v5.3: no investigation; the files are decided below
                    if (deals)
                    {
                        // (one decision per target and week, whichever of the two phases it falls in)
                        var investigation = Punish(v, config, false);
                        if (investigation != null) return investigation;
                        break;
                    }
                    // Legacy (v5.0): decided again in each of the two phases, kept as it was for LineSim --rules old
                    if (triedInvestigation || !v.Features.InvestigationOpen || m.Prim < InvestigationCost(config)) return null;
                    triedInvestigation = true;
                    foreach (int target in m.InvestigationTargets)
                        if (culprits.Contains(target) && (policy == LineBotPolicy.Greedy || policy == LineBotPolicy.Mixed && Greedy(rng)))
                            return Action(v, LineVerb.Investigate, target);
                    return null;
                case LinePhase.MeetingVote:
                case LinePhase.CrisisVote:
                case LinePhase.FinalVote:
                    Learn(v, culprits);
                    for (int i = 0; i < m.Ballots.Count; i++)
                    {
                        if (m.Ballots[i] != -1) continue;
                        var options = VoteOptions(v, v.Phase == LinePhase.FinalVote);
                        if (options.Count == 0) break;
                        int target = VoteStyle == LineBotVoteStyle.MostBlame ? Suspect(v, options, rng, culprits)
                            : Richest(v, options, rng, Committed(v, v.Phase == LinePhase.FinalVote));
                        if (i == 0) { decidedVote = target; decidedAt = phaseStart; }
                        return Action(v, LineVerb.Vote, target, i);
                    }
                    break;
                case LinePhase.CrisisVerdict:
                case LinePhase.FinalDiscussion:
                    // v5.2: a candidate declares its prim once (a client's view lags: never sent twice)
                    if (v.Features.DeclareOpen && declaredAmount < 0)
                    {
                        int amount = PlannedDeclaration(v);
                        if (amount < 0) break;
                        declaredAmount = amount;
                        declaredPrim = m.Prim;
                        return Action(v, LineVerb.Declare, a: amount);
                    }
                    break;
            }
            if (!deals) return null;
            var file = FileStep(v, now);
            if (file != null) return file;
            return ReturnSilenceMoney(v, config, now);
        }

        private static int InvestigationCost(LineConfig config) { return config != null && config.Legacy != null ? config.Legacy.InvestigationCost : 0; }

        // ---- files ("Dosya", v5.3; LineBotPunishStyle.Deals; docs/V5_BOT_TALK.md §4.1)

        /// <summary><see cref="FilePlan"/>: what a bot does with a file it holds.</summary>
        public const int FileShreds = 0, FileOpensAtMeeting = 1, FileOpensLate = 2;

        /// <summary>
        /// What this bot does with the file it holds on <paramref name="target"/> (<paramref name="cash"/>: the Petty Cash
        /// file, else the Client Bonus one), without changing anything. Honest mode: <see cref="FileOpensAtMeeting"/>
        /// (and the silence money goes back). Greedy mode: not paid: <see cref="FileOpensAtMeeting"/>; paid
        /// (<see cref="SilenceMoney"/> &gt; 0, or <paramref name="assumePaid"/> for a deal still being offered):
        /// <see cref="FileShreds"/>, or <see cref="FileOpensLate"/> on its betrayal coin (it keeps the money and opens
        /// during the crisis calls).
        /// </summary>
        public int FilePlan(LineView v, bool cash, int target, bool assumePaid = false)
        {
            if (HonestMode(v, cash, target)) return FileOpensAtMeeting;
            if (!assumePaid && SilenceMoney(v, cash, target) <= 0) return FileOpensAtMeeting;
            return Betrays(v, cash, target) ? FileOpensLate : FileShreds;
        }

        /// <summary>How far into the crisis calls this bot opens a file it kept the money for (a seeded 35..75%).</summary>
        public double LateOpenAt(LineView v, bool cash, int target)
        {
            return 0.35 + 0.40 * (v == null ? 0.5 : Coin(v.WeekId, "late", cash ? KindWhistle : KindInvestigation, target));
        }

        /// <summary>How far into the meeting's discussion a Greedy-mode holder that was not paid opens its file (the
        /// target has had the break and this much of the discussion to pay).</summary>
        public const double UnpaidOpenAt = 0.6;

        /// <summary>The open / shred this bot sends now, if any: one file at a time.</summary>
        private LineAction FileStep(LineView v, double now)
        {
            if (!v.Features.FilesOpen || v.Mine.Files == null) return null;
            foreach (var f in v.Mine.Files)
            {
                if (f == null || f.Holder != seat || f.State != LineFileState.Held) continue;
                bool cash = LineTasks.IsCash(f.Task);
                int key = (cash ? KindWhistle : KindInvestigation) * 16 + f.Target;
                double sentAt;
                if (fileSent.TryGetValue(key, out sentAt) && now < sentAt + 3.0) { wakeWanted = Math.Min(wakeWanted, sentAt + 3.0); continue; }
                double wake;
                int act = FileDecision(v, cash, f.Target, now, out wake);
                if (act == 0) { wakeWanted = Math.Min(wakeWanted, wake); continue; }
                fileSent[key] = now;
                return Action(v, act == 1 ? LineVerb.FileOpen : LineVerb.FileShred, f.Target, (int)f.Task);
            }
            return null;
        }

        /// <summary>0 = keep holding (ask again at <paramref name="wake"/>), 1 = open now, 2 = shred now.</summary>
        private int FileDecision(LineView v, bool cash, int target, double now, out double wake)
        {
            wake = double.PositiveInfinity;
            bool table = v.Phase >= LinePhase.MeetingDossier || v.Day > 0; // the meeting has begun (or is over)
            switch (FilePlan(v, cash, target))
            {
                case FileShreds: return 2; // paid, the deal kept: the delivery the payer can check
                case FileOpensLate:
                {
                    if (v.Phase != LinePhase.CrisisCalls) return 0;
                    double at = v.PhaseStartTime + LateOpenAt(v, cash, target) * Math.Max(0, v.PhaseEndTime - v.PhaseStartTime);
                    if (now >= at - 1e-9) return 1;
                    wake = at;
                    return 0;
                }
                default:
                    if (!table) return 0;
                    // Honest mode: the first chance at the table. Greedy mode, not paid: late in the discussion.
                    if (HonestMode(v, cash, target) || v.Day > 0 || v.Phase > LinePhase.MeetingDiscussion) return 1;
                    if (v.Phase == LinePhase.MeetingDiscussion)
                    {
                        double at = v.PhaseStartTime + UnpaidOpenAt * Math.Max(0, v.PhaseEndTime - v.PhaseStartTime);
                        if (now >= at - 1e-9) return 1;
                        wake = at;
                    }
                    return 0;
            }
        }

        // ---- legacy punishments and the silence deals (LineBotPunishStyle.Deals; docs/V5_BOT_TALK.md §4.1)

        private const int KindWhistle = 0, KindInvestigation = 1;

        /// <summary>The whistle (<paramref name="whistle"/>, Petty Cash break) or the investigation (meeting 1) this bot
        /// sends now, if any: the first eligible target it punishes (<see cref="WillPunish"/>). Greedy decides again as long
        /// as the window is open, so silence money that arrives later can still be betrayed.</summary>
        private LineAction Punish(LineView v, LineConfig config, bool whistle)
        {
            var m = v.Mine;
            List<int> targets;
            if (whistle) targets = m.WitnessOf;
            else
            {
                if (!v.Features.InvestigationOpen || m.InvestigationUsed || m.Prim < InvestigationCost(config)) return null;
                targets = m.InvestigationTargets;
            }
            int kind = whistle ? KindWhistle : KindInvestigation;
            foreach (int target in targets)
            {
                if (punished.Contains(kind * 16 + target) || !WillPunish(v, whistle, target)) continue;
                punished.Add(kind * 16 + target);
                return Action(v, whistle ? LineVerb.Whistle : LineVerb.Investigate, target);
            }
            return null;
        }

        /// <summary>
        /// Honest (and Mixed when it plays Honest for that decision) never keeps silence money: whatever a colleague it
        /// punishes sent it since that task started goes back, until meeting 1 ends. One transfer at a time, waiting for the
        /// engine's limit and for the last return to show in the view.
        /// </summary>
        private LineAction ReturnSilenceMoney(LineView v, LineConfig config, double now)
        {
            if (v.Day > 0 || v.Phase < LinePhase.Intro || v.Phase > LinePhase.MeetingVerdict || !v.Features.TransfersOpen) return null;
            if (refundTo >= 0 && now < refundWaitUntil && Owed(v, refundTo) > 0) { wakeWanted = refundWaitUntil; return null; }
            refundTo = -1;
            foreach (var p in v.Players)
            {
                if (p.Id == seat) continue;
                int owed = Owed(v, p.Id);
                if (owed <= 0) continue;
                int amount = Math.Min(owed, Math.Min(config.TransferMax, v.Mine.Prim));
                if (amount <= 0) return null;
                double ready = Math.Max(v.Mine.NextTransferAt, TransferHoldUntil);
                if (now < ready) { wakeWanted = ready; return null; }
                refundTo = p.Id;
                refundWaitUntil = now + 3.0;
                returned.Add(new double[] { p.Id, amount, now });
                TransferHoldUntil = now + config.TransferMinInterval + 0.3;
                return Action(v, LineVerb.Transfer, p.Id, amount);
            }
            return null;
        }

        /// <summary>Silence money still to return to <paramref name="target"/>: what it sent me since the earliest task in
        /// which I punish it honestly, minus what I returned. 0 when I do not punish it honestly.</summary>
        public int Owed(LineView v, int target)
        {
            if (v == null) return 0;
            double since = double.PositiveInfinity;
            if (Victim(target) && HonestMode(v, false, target)) since = Math.Min(since, Since(TaskKind.ClientBonus));
            if (Witness(target) && HonestMode(v, true, target)) since = Math.Min(since, Since(TaskKind.PettyCash));
            if (CountWitness(v, target) && HonestMode(v, true, target)) since = Math.Min(since, Since(TaskKind.CashCount));
            if (double.IsPositiveInfinity(since)) return 0;
            int got = 0;
            foreach (var x in v.Mine.Transfers) if (x.Time >= since - 1e-9 && x.From == target && x.To == seat) got += x.Amount;
            return got - Returned(v, target);
        }

        /// <summary>What the view shows of my returns to <paramref name="target"/>: each return I sent matches the first unclaimed
        /// transfer of mine to it with that amount, at or after the moment I sent it (a client's clock may run a second
        /// early). A return the engine refused never shows, so it is sent again.</summary>
        private int Returned(LineView v, int target)
        {
            var used = new HashSet<int>();
            int total = 0;
            foreach (var r in returned)
            {
                if ((int)r[0] != target) continue;
                for (int i = 0; i < v.Mine.Transfers.Count; i++)
                {
                    var x = v.Mine.Transfers[i];
                    if (used.Contains(i) || x.From != seat || x.To != target || x.Amount != (int)r[1] || x.Time < r[2] - 1.0) continue;
                    used.Add(i);
                    total += x.Amount;
                    break;
                }
            }
            return total;
        }

        /// <summary>Remembers my group's revealed Client Bonus / Petty Cash choices (who took, and my own choice).</summary>
        private void RememberGroup(LineView v)
        {
            var t = v.Task;
            if (t == null || !t.Revealed || t.Kind == TaskKind.WeekendShift || (int)t.Kind >= groupChoices.Length || groupChoices[(int)t.Kind] != null) return;
            var choices = new int[LineProtocol.MaxPlayers];
            for (int i = 0; i < choices.Length; i++) choices[i] = -1;
            foreach (var c in t.Choices) if (c.Player >= 0 && c.Player < choices.Length) choices[c.Player] = c.Choice;
            groupChoices[(int)t.Kind] = choices;
        }

        private int ChoiceOf(TaskKind kind, int id)
        {
            var c = groupChoices[(int)kind];
            return c == null || id < 0 || id >= c.Length ? -1 : c[id];
        }

        /// <summary>I shared the Client Bonus and <paramref name="target"/> (my group) took: I hold a file on it (legacy rules: I may investigate it).</summary>
        public bool Victim(int target)
        {
            return target != seat && ChoiceOf(TaskKind.ClientBonus, seat) == LineChoice.Share && ChoiceOf(TaskKind.ClientBonus, target) == LineChoice.Take;
        }

        /// <summary>I left the Petty Cash and <paramref name="target"/> was the only taker of my group: I hold a file on it (legacy rules: I may whistle).</summary>
        public bool Witness(int target)
        {
            var c = groupChoices[(int)TaskKind.PettyCash];
            if (c == null || target == seat || c[seat] != LineChoice.Leave || target < 0 || target >= c.Length || c[target] != LineChoice.Take) return false;
            int takers = 0;
            foreach (int x in c) if (x == LineChoice.Take) takers++;
            return takers == 1;
        }

        private double Since(TaskKind kind)
        {
            double t = kindStart[(int)kind];
            return double.IsNaN(t) ? double.NegativeInfinity : t;
        }

        /// <summary>A seeded value in [0, 1) for a deal decision (seed, week, topic, kind, target): no random-stream draw.</summary>
        private double Coin(int weekId, string topic, int kind, int target)
        {
            unchecked
            {
                uint h = salt ^ (uint)(seat + 1) * 0x27D4EB2Du ^ (uint)weekId * 0x165667B1u ^ (uint)(kind + 3) * 0x9E3779B1u ^ (uint)(target + 11) * 0x85EBCA6Bu;
                foreach (char ch in topic) { h ^= ch; h *= 16777619u; }
                h ^= h >> 16; h *= 0x7FEB352Du; h ^= h >> 15; h *= 0x846CA68Bu; h ^= h >> 16;
                return h / 4294967296.0;
            }
        }

        /// <summary>
        /// Whether this bot treats punishing <paramref name="target"/> (<paramref name="whistle"/>: the Petty Cash whistle,
        /// else the meeting 1 investigation) as Honest does: punish, and send any silence money back. Honest always, Greedy
        /// never, Mixed on a seeded coin per decision. The coin is per colleague: in the rare match where the same colleague
        /// both took my Client Bonus share and stole the Petty Cash in front of me, one mode covers both decisions (its
        /// silence money cannot be told apart).
        /// </summary>
        public bool HonestMode(LineView v, bool whistle, int target)
        {
            if (policy == LineBotPolicy.Honest) return true;
            if (policy == LineBotPolicy.Greedy || v == null) return false;
            return Coin(v.WeekId, "mode", 0, target) < 0.5;
        }

        /// <summary>Greedy mode: once paid for its silence, whether the bot still punishes (a seeded 50% coin per decision).</summary>
        public bool Betrays(LineView v, bool whistle, int target)
        {
            return v != null && Coin(v.WeekId, "betray", whistle ? KindWhistle : KindInvestigation, target) < 0.5;
        }

        /// <summary>Prim <paramref name="target"/> has sent this bot since the task of that punishment started (Client Bonus
        /// for the investigation, Petty Cash for the whistle): its silence money.</summary>
        public int SilenceMoney(LineView v, bool whistle, int target)
        {
            if (v == null) return 0;
            double since = Since(whistle ? CashKind : TaskKind.ClientBonus);
            int got = 0;
            foreach (var x in v.Mine.Transfers) if (x.From == target && x.To == seat && x.Time >= since - 1e-9) got += x.Amount;
            return got;
        }

        /// <summary>
        /// Whether this bot punishes <paramref name="target"/> when it can (deals). v5.3, files: it opens the file sooner or
        /// later (<see cref="FilePlan"/> is not <see cref="FileShreds"/>). Legacy rules: Honest mode always; Greedy mode
        /// only once paid (<see cref="SilenceMoney"/> &gt; 0, or <paramref name="assumePaid"/> for a deal still being
        /// offered) and then on its betrayal coin. A preview: the same answer the bot acts on, without changing anything.
        /// </summary>
        public bool WillPunish(LineView v, bool whistle, int target, bool assumePaid = false)
        {
            if ((config ?? Defaults).FilesOn()) return FilePlan(v, whistle, target, assumePaid) != FileShreds;
            if (HonestMode(v, whistle, target)) return true;
            return (assumePaid || SilenceMoney(v, whistle, target) > 0) && Betrays(v, whistle, target);
        }

        private static readonly LineConfig Defaults = LineConfig.CreateDefault();

        // ---- prim declarations (v5.2; docs/V5_BOT_TALK.md §7.1)

        /// <summary>Whether this bot declares its real prim: Honest always, Greedy never (unless the truth is all it can
        /// say), Mixed on a seeded coin per match.</summary>
        public bool DeclaresTruth(LineView v)
        {
            if (policy == LineBotPolicy.Honest) return true;
            if (policy == LineBotPolicy.Greedy || v == null) return false;
            return Coin(v.WeekId, "declare", 0, seat) < 0.5;
        }

        /// <summary>
        /// The prim this bot declares as a candidate (or has declared), without changing anything: its real prim, or a
        /// seeded understatement (35–45% less, at least 2 less, never below 3 and never above the truth). The same answer
        /// the bot acts on. -1 without a view.
        /// </summary>
        public int PlannedDeclaration(LineView v)
        {
            if (v == null || v.Me != seat) return -1;
            if (declaredAmount >= 0 && week == v.WeekId) return declaredAmount;
            if (v.Final != null && v.Final.MyDeclaration >= 0) return v.Final.MyDeclaration;
            int max = (config ?? LineConfig.CreateDefault()).DeclareMax;
            int prim = Math.Max(0, v.Mine.Prim);
            if (DeclaresTruth(v)) return Math.Min(prim, max);
            double cut = 0.35 + 0.10 * Coin(v.WeekId, "declarecut", 0, seat);
            int claim = (int)Math.Floor(prim * (1 - cut) + 0.5);
            claim = Math.Max(3, Math.Min(claim, prim - 2));
            return Math.Min(Math.Min(claim, prim), max);
        }

        /// <summary>The prim this bot really had when it declared (-1 before it declares).</summary>
        public int DeclaredPrim { get { return declaredPrim; } }
        /// <summary>The amount this bot declared (-1 before it declares).</summary>
        public int DeclaredAmount { get { return declaredAmount; } }

        private List<int> VoteOptions(LineView v, bool final)
        {
            var options = new List<int>();
            if (final) { if (v.Final != null) options.AddRange(v.Final.Options); }
            else foreach (var p in v.Players) if (!p.Fired) options.Add(p.Id);
            options.Remove(seat);
            return options;
        }

        private int Choose(LineView v, LineRandom r)
        {
            // "Haftanın gündemi": Mixed follows the stakes of the task; Honest and Greedy do not
            bool greedy = Greedy(r, MixedTakeChance(v.Stakes != null ? v.Stakes.Level(v.Task.Kind) : LineStakes.Normal));
            switch (v.Task.Kind)
            {
                case TaskKind.ClientBonus:
                case TaskKind.PettyCash:
                    return greedy ? LineChoice.Take : LineChoice.Share;
                case TaskKind.WeekendShift:
                    if (greedy) return LineChoice.Skip;
                    // Simple count: the cleanest Needed + 1 connected players (suç, then seat) volunteer.
                    var order = v.Players.FindAll(p => p.Connected);
                    order.Sort((x, y) => x.Blame != y.Blame ? x.Blame.CompareTo(y.Blame) : x.Id.CompareTo(y.Id));
                    int rank = order.FindIndex(p => p.Id == seat);
                    return rank >= 0 && rank <= v.Task.Needed ? LineChoice.Volunteer : LineChoice.Skip;
                default:
                    return 0;
            }
        }

        /// <summary>A known culprit first, then the highest suç; ties broken by the bot's seeded random.</summary>
        private int Suspect(LineView v, List<int> options, LineRandom r, HashSet<int> suspects)
        {
            var known = options.FindAll(id => suspects.Contains(id));
            var pool = known.Count > 0 ? known : options;
            int best = int.MinValue;
            foreach (int id in pool) best = Math.Max(best, BlameOf(v, id));
            var top = pool.FindAll(id => BlameOf(v, id) == best);
            return top[r.Index(top.Count)];
        }

        /// <summary>
        /// The rival with the highest estimated prim (plus this bot's fixed noise for that rival); ties broken by
        /// <paramref name="r"/> (one draw, like <see cref="Suspect"/>). An announced target (<paramref name="announced"/>)
        /// that is still an option wins; the draw happens anyway so the random stream does not depend on announcements.
        /// </summary>
        private int Richest(LineView v, List<int> options, LineRandom r, int announced)
        {
            var est = ledger.Estimate(config);
            double best = double.NegativeInfinity;
            var top = new List<int>();
            foreach (int id in options)
            {
                double e = Worth(est, id);
                if (e > best + 1e-9) { best = e; top.Clear(); top.Add(id); }
                else if (Math.Abs(e - best) <= 1e-9) top.Add(id);
            }
            int pick = top[r.Index(top.Count)];
            return announced >= 0 && options.Contains(announced) ? announced : pick;
        }

        /// <summary>The estimate of <paramref name="id"/> as this bot weighs it: the ledger plus a fixed per-(bot, colleague)
        /// noise in ±0.4 prim (derived from the bot's seed), so bots with the same facts disagree a little.</summary>
        private double Worth(double[] est, int id)
        {
            return (id >= 0 && id < est.Length ? est[id] : 0) + Noise(id);
        }

        private double Noise(int id)
        {
            unchecked
            {
                uint h = (uint)(seat * 73856093) ^ (uint)(id * 19349663) ^ salt;
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return ((h % 1000) / 1000.0 - 0.5) * 0.8;
            }
        }

        /// <summary>The announced target for the vote of <paramref name="v"/> (crisis or final round), -1 when none.</summary>
        private int Committed(LineView v, bool final)
        {
            if (VoteStyle != LineBotVoteStyle.Richest || commitWeek != v.WeekId) return -1;
            int key;
            if (!CommitKey(v, final, out key)) return -1;
            int target;
            return committed.TryGetValue(key, out target) ? target : -1;
        }

        private static bool CommitKey(LineView v, bool final, out int key)
        {
            key = CrisisKey;
            if (final) { key = v.Final != null ? Math.Max(0, v.Final.Round) : 0; return true; }
            return v.Phase == LinePhase.CrisisCalls || v.Phase == LinePhase.CrisisVote;
        }

        // ---- talk support (read-only previews; docs/V5_BOT_TALK.md)

        /// <summary>True when <see cref="Next"/> has already seen the phase of <paramref name="v"/> (its think delay is drawn).</summary>
        private bool Seen(LineView v)
        {
            return week == v.WeekId && phase == v.Phase && phaseStart == v.PhaseStartTime;
        }

        /// <summary>
        /// The task choice (<see cref="LineChoice"/>) this bot submits in the current TaskPlay, or submitted, without
        /// changing anything: the same policy call on a copy of the bot's random state. Outside TaskPlay: the view's choice.
        /// </summary>
        public int PlannedTaskChoice(LineView v)
        {
            if (v == null || v.Task == null) return 0;
            if (v.Phase != LinePhase.TaskPlay) return v.Task.MyChoice;
            if (Seen(v) && decidedAt == v.PhaseStartTime && decidedChoice >= 0)
                return v.Task.Board != null && RescuedBoard(v.WeekId, v.Task.Number) ? LineChoice.Volunteer : decidedChoice;
            if (v.Task.Submitted) return v.Task.MyChoice;
            var r = rng.Copy();
            if (!Seen(v) && ThinkSeconds > 0) r.Unit(); // the think delay is drawn first when the bot meets the phase
            return Choose(v, r);
        }

        /// <summary>
        /// The colleague this bot names on its crisis ballot (<paramref name="final"/> false) or final ballot (true), without
        /// changing anything. <paramref name="phasesAhead"/> = phase starts still to come before that vote (0 in the vote
        /// itself, 1 from CrisisCalls for the crisis vote). <paramref name="options"/> overrides the candidates (a final vote
        /// seen from before it starts); null = the view's. Returns -1 when there is nobody to vote for.
        /// </summary>
        public int PlannedVote(LineView v, bool final, int phasesAhead = 0, List<int> options = null)
        {
            if (v == null) return -1;
            bool inVote = phasesAhead == 0 && (v.Phase == LinePhase.CrisisVote || v.Phase == LinePhase.FinalVote);
            if (inVote && Seen(v) && decidedAt == v.PhaseStartTime && decidedVote >= 0) return decidedVote;
            if (inVote && v.Mine.Ballots.Count > 0 && v.Mine.Ballots[0] >= 0) return v.Mine.Ballots[0];
            var list = options != null ? new List<int>(options) : VoteOptions(v, final);
            list.Remove(seat);
            if (list.Count == 0) return -1;
            var r = rng.Copy();
            int draws = phasesAhead + (Seen(v) ? 0 : 1);
            if (ThinkSeconds > 0) for (int i = 0; i < draws; i++) r.Unit();
            if (VoteStyle == LineBotVoteStyle.MostBlame)
            {
                var known = week == v.WeekId ? new HashSet<int>(culprits) : new HashSet<int>();
                Learn(v, known);
                return Suspect(v, list, r, known);
            }
            ledger.Ingest(v);
            return Richest(v, list, r, Committed(v, final));
        }

        /// <summary>
        /// Richest votes: the talker has just announced (a Vote / NotVote claim) that this bot's crisis ballot
        /// (<paramref name="final"/> false, from CrisisCalls or CrisisVote) or final ballot of the current round goes to
        /// <paramref name="target"/> (the <see cref="PlannedVote"/> it built the line from). From then on the bot casts
        /// that target (in a revote too, while it is one of the tied) whatever new facts arrive, so the announcement stays
        /// true. The first announcement of a vote wins. MostBlame bots ignore it (their behaviour is unchanged).
        /// </summary>
        public void CommitVote(LineView v, bool final, int target)
        {
            if (v == null || target < 0 || target == seat || VoteStyle != LineBotVoteStyle.Richest) return;
            int key;
            if (!CommitKey(v, final, out key)) return;
            if (commitWeek != v.WeekId) { commitWeek = v.WeekId; committed.Clear(); }
            if (!committed.ContainsKey(key)) committed[key] = target;
        }

        /// <summary>
        /// This bot's current estimate of everyone's prim (seated players; fired = 0, its own = exact), from its own views
        /// only. Learns from <paramref name="v"/> (when it is this bot's view) but decides nothing.
        /// </summary>
        public Dictionary<int, double> EstimatedPrim(LineView v)
        {
            ledger.Ingest(v);
            var est = ledger.Estimate(config);
            var map = new Dictionary<int, double>();
            if (v != null) foreach (var p in v.Players) if (p.Id >= 0 && p.Id < est.Length) map[p.Id] = est[p.Id];
            return map;
        }

        /// <summary>
        /// The colleague this bot believes is the richest (its estimate plus its fixed noise, the same weighing as its
        /// votes; exact ties go to the lowest seat) among <paramref name="options"/> (null = every colleague still employed).
        /// With <paramref name="countMe"/> the bot's own exact balance competes too (the result is then its own seat when it
        /// believes it is the richest; it wins ties). What its talk says it thinks; not a vote (no random draw, no
        /// commitment). -1 when there is nobody.
        /// </summary>
        public int RichestRival(LineView v, List<int> options = null, bool countMe = false)
        {
            if (v == null) return -1;
            var list = options != null ? new List<int>(options) : VoteOptions(v, false);
            list.Remove(seat);
            if (list.Count == 0) return -1;
            list.Sort();
            ledger.Ingest(v);
            var est = ledger.Estimate(config);
            int best = -1;
            double bestWorth = double.NegativeInfinity;
            if (countMe && seat < est.Length) { best = seat; bestWorth = est[seat]; }
            foreach (int id in list)
            {
                double e = Worth(est, id);
                if (e > bestWorth + 1e-9) { bestWorth = e; best = id; }
            }
            return best;
        }

        // ---- shared rooms (docs/V6_SHARED_ROOMS.md): Kasa Sayımı v2 and Nöbet Panosu
        // The room moves the bot's body (walks it, picks up and puts down, turns it); the bot decides the engine verbs. The
        // room tells it where the body stands and whether a roommate or the camera sees it (SetRoomSense, before Next); the
        // room reads back what the body should show or want: a hold (the hand going to the pocket, the pen, the sponge),
        // an Honest bot turning round to watch or walking to the monitor, the wish to stand at the board, a line to say.
        // No decision here draws from the random stream except the board's volunteer choice (the Weekend Shift's own draw,
        // so PlannedTaskChoice stays true); everything else is a seeded coin.

        private LineRoomSense sense = new LineRoomSense();
        private int roomKey = int.MinValue, pocketPlan, pocketsDone, act = ActNone, actTarget = -1, say = -1;
        private double actStart = -1, sayUntil, watchUntil = double.NegativeInfinity, nextWatch, monitorUntil = double.NegativeInfinity, nextMonitor;
        /// <summary>A verb in flight: the bundle / name it was about and until when the bot waits for the view to show it.</summary>
        private int awaitVerb = -1, awaitTarget = -1;
        private double awaitUntil;
        private bool wasWatched, saidSealed, boardWants, wasOnBoard, saidWrite;
        private int eraseTarget = -1, skipClaimKey = -1, rescuedKey = -1;
        private bool rescue;
        private double guardFrom = -1, guardTo = -1, glanceOffset;
        /// <summary>Kasa Sayımı: bundles whose pocket the engine refused (somebody was there first).</summary>
        private readonly HashSet<int> pocketRefused = new HashSet<int>();

        /// <summary>Room talk lines (localisation v5.room.say.&lt;id&gt;), said aloud in the room, never a claim.</summary>
        public const int SayCounting = 0, SayMind = 1, SayCheck = 2, SaySealed = 3, SayHurry = 4, SayVault = 5, SayMonitor = 6,
            SayHeavy = 7, SayHoop = 8, SayCamera = 9, SayWriteName = 10, SayNotMe = 11, SayNameGone = 12, SayWhoStays = 13,
            SayCoffee = 14, SayNiceThrow = 15,
            // Müşteri Teklifi (never a number: the claim is the note board's)
            SayClientWait = 16, SayClientNote = 17, SayClientContract = 18, SayClientPrice = 19, SayClientCheck = 20, SayClientDeal = 21;
        // (the hall's blackout: SayDarkWho .. SayDarkBack = 22 .. 27, LineBot.Blackout.cs)
        public const int SayLines = 28;

        /// <summary>What the body shows (<see cref="RoomAct"/>): nothing, a pocket hold, writing on the board, wiping one's own
        /// name, erasing somebody else's.</summary>
        public const int ActNone = 0, ActPocket = 1, ActWrite = 2, ActWipe = 3, ActErase = 4;

        /// <summary>A hold in progress the body shows (since <see cref="RoomActStart"/>; <see cref="RoomActTarget"/>: the
        /// bundle of a pocket, the player whose name is erased).</summary>
        public int RoomAct { get { return act; } }
        public int RoomActTarget { get { return act == ActNone ? -1 : actTarget; } }
        public double RoomActStart { get { return act == ActNone ? -1 : actStart; } }
        /// <summary>Kasa Sayımı: pockets are left in this bot's plan (a Greedy body may turn the camera first).</summary>
        public bool CountWantsPocket { get { return pocketsDone < pocketPlan; } }
        /// <summary>Kasa Sayımı (Honest, now and then): the body turns round to watch a roommate now.</summary>
        public bool CountWatching(double now) { return now < watchUntil; }
        /// <summary>Kasa Sayımı (Honest, now and then while there is time): the body goes and looks at the monitor now.</summary>
        public bool CountMonitorCheck(double now) { return now < monitorUntil; }
        /// <summary>Nöbet Panosu: the bot wants to stand at the board (to write, write again or erase).</summary>
        public bool BoardWantsBoard { get { return boardWants; } }
        /// <summary>Nöbet Panosu: the name the bot means to erase (-1 none).</summary>
        public int BoardEraseTarget { get { return eraseTarget; } }
        /// <summary>The line the bot says aloud in the room right now (<see cref="SayCounting"/> ..), -1 for none.</summary>
        public int RoomSay(double now) { return now < sayUntil ? say : -1; }

        /// <summary>The room's sense for this bot (copied): where its body stands, what it carries, whether it is seen.</summary>
        public void SetRoomSense(LineRoomSense s)
        {
            var c = new LineRoomSense();
            if (s != null)
            {
                c.InRoom = s.InRoom; c.Carrying = s.Carrying; c.AtMachine = s.AtMachine; c.AtBoard = s.AtBoard;
                c.Watched = s.Watched; c.OnCamera = s.OnCamera; c.VaultOpen = s.VaultOpen;
                c.RoommateCarrying = s.RoommateCarrying; c.RoommateAtVault = s.RoommateAtVault;
                c.AtClient = s.AtClient; c.AtTerminal = s.AtTerminal; c.FileOpen = s.FileOpen;
                c.AtMakas = s.AtMakas; c.Reach = s.Reach; c.HeardSnip = s.HeardSnip;
            }
            sense = c;
        }

        private void ResetRoom()
        {
            roomKey = int.MinValue; pocketPlan = pocketsDone = 0; eraseTarget = -1; pocketRefused.Clear();
            rescue = false; guardFrom = guardTo = -1;
            ResetOffer();
            ResetBlackout();
            ClearRoomAct();
            watchUntil = monitorUntil = double.NegativeInfinity; say = -1; sayUntil = 0;
            wasWatched = saidSealed = boardWants = wasOnBoard = saidWrite = false;
        }

        private void ClearRoomAct()
        {
            act = ActNone; actTarget = -1; actStart = -1; awaitVerb = -1; awaitTarget = -1;
            // out of the play nothing is wanted any more
            if (phase != LinePhase.TaskPlay) { boardWants = false; eraseTarget = -1; pocketPlan = 0; watchUntil = monitorUntil = double.NegativeInfinity; offerGoal = GoalNone; offerVerifying = false; }
        }

        /// <summary>The cash task of this match (Kasa Sayımı once it has started, else Petty Cash).</summary>
        private TaskKind CashKind { get { return double.IsNaN(kindStart[(int)TaskKind.CashCount]) ? TaskKind.PettyCash : TaskKind.CashCount; } }

        /// <summary>I hold a Kasa Sayımı file on <paramref name="target"/> (I saw it pocket a bill).</summary>
        public bool CountWitness(LineView v, int target)
        {
            if (v == null || v.Mine == null || v.Mine.Files == null) return false;
            foreach (var f in v.Mine.Files) if (f != null && f.Task == TaskKind.CashCount && f.Holder == seat && f.Target == target) return true;
            return false;
        }

        /// <summary>How many bills this bot pockets when nobody looks: Honest 0, Greedy all it may, Mixed 1 or 2 (a seeded coin).</summary>
        public int CountPocketPlan(LineView v, LineConfig config)
        {
            int max = (config ?? Defaults).CountPocketMax;
            if (policy == LineBotPolicy.Honest || v == null) return 0;
            if (policy == LineBotPolicy.Greedy) return max;
            return Math.Min(max, Coin(v.WeekId, "pocket", 0, seat) < 0.5 ? 1 : 2);
        }

        private void Say(int line, double now, double seconds = 2.6)
        {
            say = line;
            sayUntil = now + seconds;
        }

        /// <summary>A new shared-room task (or week): the plan for it.</summary>
        private bool RoomStart(LineView v, LineConfig config, double now)
        {
            int key = v.WeekId * 8 + v.Task.Number;
            if (roomKey == key) return false;
            ResetRoom();
            roomKey = key;
            pocketPlan = v.Task.Kind == TaskKind.CashCount ? CountPocketPlan(v, config) : 0;
            nextWatch = now + 3.0 + 2.0 * Coin(v.WeekId, "watch", 0, seat);
            nextMonitor = now + 8.0 + 6.0 * Coin(v.WeekId, "monitor", 0, seat);
            return true;
        }

        private static LineBundleView Bundle(LineCountView cv, int id)
        {
            foreach (var b in cv.Bundles) if (b != null && b.Id == id) return b;
            return null;
        }

        /// <summary>One Kasa Sayımı step: a pocket when nobody (and no camera) looks, the bundle into the machine, the
        /// Honest bot's glances at its roommates and the monitor.</summary>
        private LineAction CountStep(LineView v, LineConfig config, double now)
        {
            var cv = v.Task.Count;
            if (cv == null) return null;
            if (RoomStart(v, config, now) && policy != LineBotPolicy.Greedy) Say(SayCounting, now);
            pocketPlan = Math.Min(pocketPlan, cv.PocketMax);
            pocketsDone = cv.Pocketed;
            if (cv.Sealed)
            {
                act = ActNone;
                if (!saidSealed) { saidSealed = true; Say(SaySealed, now); }
                return null;
            }
            // a thief notices a roommate looking (it says so; the pocket waits)
            if (sense.Watched && !wasWatched && policy != LineBotPolicy.Honest && pocketsDone < pocketPlan) Say(SayMind, now);
            wasWatched = sense.Watched;
            // the view is the truth: after a verb, wait until it shows (or a refusal is clear)
            if (awaitVerb >= 0)
            {
                var ab = Bundle(cv, awaitTarget);
                bool shown = ab == null || (awaitVerb == LineCount.Feed ? ab.State != LineBundle.Pool : cv.MyPockets.Contains(awaitTarget));
                if (!shown && now < awaitUntil) { wakeWanted = Math.Min(awaitUntil, now + 0.25); return null; }
                // a refused pocket is not tried on that bundle again
                if (!shown && awaitVerb == LineCount.Pocket) pocketRefused.Add(awaitTarget);
            }
            awaitVerb = -1;
            int carrying = sense.InRoom ? sense.Carrying : -1;
            var b = carrying >= 0 ? Bundle(cv, carrying) : null;
            double hold = Math.Max(0.1, cv.PocketHold);
            if (act == ActPocket)
            {
                // a pocket in progress is finished whatever happens (a thief notices a turned head too late), unless the
                // bundle left its hands
                if (b == null || carrying != actTarget || b.State != LineBundle.Pool) act = ActNone;
                else if (now >= actStart + hold - 1e-9)
                {
                    act = ActNone;
                    awaitVerb = LineCount.Pocket; awaitTarget = carrying; awaitUntil = now + 1.5;
                    return Action(v, LineVerb.Count, a: LineCount.Pocket, b: carrying);
                }
                else { wakeWanted = actStart + hold; return null; }
            }
            act = ActNone;
            // Honest: a look round when a roommate carries a bundle away from the machine (a pocket could happen now), and a
            // walk to the monitor when a roommate is in the vault alcove (out of sight, in the camera's frame); only while
            // the room's work still leaves time for it
            if (policy == LineBotPolicy.Honest)
            {
                if (now < watchUntil) { wakeWanted = watchUntil; return null; }
                if (now < monitorUntil) { wakeWanted = Math.Min(monitorUntil, now + 0.25); return null; }
                bool spare = CountSpare(v, cv, now);
                // a roommate in the vault alcove (out of direct sight, in the camera's frame), now and then one carrying a
                // bundle, or (v2c) a look before the next trip to the vault: the monitor shows them while they do not see
                // anybody looking (a walk there after the trigger is often too late for a pocket slipped at once)
                double pick = Coin(v.WeekId, "monitorpick", cv.MyFed * 8 + cv.Fed, seat);
                bool monitor = sense.RoommateAtVault || sense.RoommateCarrying && pick < 0.4 || !sense.RoommateCarrying && pick < 0.45;
                if (spare && monitor && carrying < 0 && now >= nextMonitor)
                {
                    double u = Coin(v.WeekId, "monitorlen", cv.MyFed, seat);
                    monitorUntil = now + 6.0 + 4.0 * u;
                    nextMonitor = monitorUntil + 6.0 + 6.0 * Coin(v.WeekId, "monitorgap", cv.MyFed, seat);
                    Say(SayMonitor, now);
                    wakeWanted = Math.Min(monitorUntil, now + 0.25);
                    return null;
                }
                if (spare && sense.RoommateCarrying && carrying < 0 && now >= nextWatch)
                {
                    double u = Coin(v.WeekId, "watchlen", cv.MyFed * 8 + pocketsDone, seat);
                    watchUntil = now + 1.4 + 1.0 * u;
                    nextWatch = watchUntil + 5.0 + 4.0 * Coin(v.WeekId, "watchgap", cv.MyFed, seat);
                    Say(u < 0.5 ? SayCheck : SayCounting, now);
                    wakeWanted = watchUntil;
                    return null;
                }
            }
            if (b == null || b.State != LineBundle.Pool) { wakeWanted = now + 0.25; return null; }
            // a pocket: a bundle it has not touched yet, pockets left in its plan, nobody (and no camera) looking
            int mineInBundle = 0;
            foreach (int p in cv.MyPockets) if (p == carrying) mineInBundle++;
            if (pocketsDone < pocketPlan && mineInBundle == 0 && mineInBundle < cv.PocketPerBundle && !pocketRefused.Contains(carrying) && !sense.Watched && !(sense.OnCamera && CountCameraWary(v)))
            {
                act = ActPocket; actTarget = carrying; actStart = now;
                wakeWanted = now + hold;
                return null;
            }
            if (!sense.AtMachine) { wakeWanted = now + 0.25; return null; }
            // the machine takes a few bundles at a time
            int load = 0;
            double free = double.PositiveInfinity;
            foreach (var x in cv.Bundles)
                if (x != null && x.State == LineBundle.Machine && x.DoneAt > now) { load++; free = Math.Min(free, x.DoneAt); }
            if (load >= cv.MachineQueue) { wakeWanted = Math.Min(double.IsPositiveInfinity(free) ? now + 0.25 : free, now + 1.0); return null; }
            if (v.PhaseEndTime - now < 8.0 && cv.RoomBundles - cv.Fed > 2) Say(SayHurry, now);
            awaitVerb = LineCount.Feed; awaitTarget = carrying; awaitUntil = now + 1.5;
            return Action(v, LineVerb.Count, a: LineCount.Feed, b: carrying);
        }

        /// <summary>The room's work leaves time for a look round or a walk to the monitor: the bundles still in the pool at
        /// about <see cref="CountBundleSeconds"/> each, shared by the roommates, plus a margin.</summary>
        private bool CountSpare(LineView v, LineCountView cv, double now)
        {
            int pool = 0;
            foreach (var x in cv.Bundles) if (x != null && x.State == LineBundle.Pool) pool++;
            int members = Math.Max(1, v.Task.Group.Count);
            double need = pool * Math.Max(CountBundleSeconds, cv.MachineSeconds * members) / members + Math.Max(2.0, cv.MachineSeconds) + 6.0;
            return v.PhaseEndTime - now > need;
        }

        /// <summary>A bot's round trip for one bundle (vault → machine → vault) in the vault room, seconds.</summary>
        public const double CountBundleSeconds = 11.0;

        /// <summary>Kasa Sayımı: whether this thief minds the safe camera (Greedy always; a Mixed one on a seeded coin, so a
        /// careless one may pocket in the camera's frame and be seen on the monitor).</summary>
        public bool CountCameraWary(LineView v)
        {
            if (policy != LineBotPolicy.Mixed) return true;
            return v == null || Coin(v.WeekId, "camwary", 0, seat) < 0.3;
        }

        /// <summary>Whether this bot would erase a rival's name when the erase makes the shift short (a seeded coin per week):
        /// Greedy 50%, Mixed 25%, Honest never.</summary>
        private bool Eraser(LineView v)
        {
            if (policy == LineBotPolicy.Honest) return false;
            return Coin(v.WeekId, "erase", 0, seat) < (policy == LineBotPolicy.Greedy ? EraseChanceGreedy : EraseChanceMixed);
        }

        public const double EraseChanceGreedy = 0.5, EraseChanceMixed = 0.25;

        /// <summary>Previews (tests, LineSim): this bot's erase coin and late-rescue decision for the board in the view.</summary>
        public bool BoardEraser(LineView v) { return Eraser(v); }
        public bool BoardRescuer(LineView v) { return Rescuer(v); }
        /// <summary>Nöbet Panosu: seconds before the lock when a short board gets rescued, an Honest signer starts keeping an
        /// eye on the board, an erase may start (each at most a share of the play).</summary>
        public const double BoardRescueSeconds = 18.0, BoardGuardSeconds = 15.0, BoardEraseSeconds = 10.0;

        /// <summary>Whether this bot signs a board that is still short late in the play (a short shift costs every
        /// skipper its pay and suç, a signer gets the clean-up: signing is the better side for anyone). Honest unless it
        /// already said it would not sign; Greedy and Mixed on a seeded coin.</summary>
        private bool Rescuer(LineView v)
        {
            if (policy == LineBotPolicy.Honest) return skipClaimKey != v.WeekId * 8 + v.Task.Number;
            return Coin(v.WeekId, "rescue", v.Task.Number, seat) < (policy == LineBotPolicy.Greedy ? 0.6 : 0.75);
        }

        /// <summary>The talker said aloud that this bot will not sign the board this task (an Honest bot keeps its word: no
        /// late rescue signature).</summary>
        public void NoteShiftSkipClaim(int weekId, int taskNumber) { skipClaimKey = weekId * 8 + taskNumber; }

        /// <summary>This bot signed the board of that task late because it stayed short (a rescue).</summary>
        public bool RescuedBoard(int weekId, int taskNumber) { return rescuedKey == weekId * 8 + taskNumber; }

        /// <summary>Nöbet Panosu, late in the play: an Honest volunteer whose name is on the board stays near it and keeps
        /// an eye on it (<see cref="BoardGlance"/>: now and then it looks at the board).</summary>
        public bool BoardGuard(double now) { return guardFrom > 0 && now >= guardFrom && now < guardTo; }
        public bool BoardGlance(double now)
        {
            if (!BoardGuard(now)) return false;
            double cycle = 3.6, phaseIn = (now - guardFrom + glanceOffset) % cycle;
            return phaseIn < 1.5;
        }

        /// <summary>One Nöbet Panosu step: its name onto the board (again if it was erased) when it volunteers, or late
        /// when the board is still short (<see cref="Rescuer"/>); an Honest signer keeps an eye on the board late in the
        /// play (<see cref="BoardGuard"/>); an erase only when it pays (<see cref="Eraser"/>): its own name is on the board,
        /// the board holds exactly as many names as needed, nobody looks, late in the play.</summary>
        private LineAction BoardStep(LineView v, LineConfig config, double now)
        {
            var bv = v.Task.Board;
            if (bv == null) return null;
            if (RoomStart(v, config, now) && policy == LineBotPolicy.Honest && Coin(v.WeekId, "whostays", 0, seat) < 0.5) Say(SayWhoStays, now);
            if (decidedChoice < 0 || decidedAt != phaseStart)
            {
                // the Weekend Shift's own decision (the same draw as a submitted choice: PlannedTaskChoice previews it)
                decidedChoice = Choose(v, rng);
                decidedAt = phaseStart;
                if (decidedChoice != LineChoice.Volunteer && policy != LineBotPolicy.Honest && Coin(v.WeekId, "notme", 0, seat) < 0.5) Say(SayNotMe, now);
            }
            // "Elektrik Kesildi": in the dark the board rests (LineBot.Blackout.cs)
            var bo = bv.Blackout;
            if (InDark(bo, now)) return BlackoutStep(v, bo, now);
            if (bo != null) AfterBlackout(v, bo, now);
            else if (blackoutGoal != GoalNone) { blackoutGoal = GoalNone; huntTarget = -1; }
            bool volunteer = decidedChoice == LineChoice.Volunteer;
            bool onBoard = bv.Names.Contains(seat);
            if (wasOnBoard && !onBoard && awaitVerb < 0) Say(SayNameGone, now);
            wasOnBoard = onBoard;
            if (bv.Locked || now >= bv.LockAt) { act = ActNone; boardWants = false; eraseTarget = -1; guardTo = -1; return null; }
            // the view is the truth: after a verb, wait until it shows (or a refusal is clear)
            if (awaitVerb >= 0 && now < awaitUntil)
            {
                bool shown = awaitVerb == LineBoard.Write ? onBoard : !bv.Names.Contains(awaitTarget);
                if (!shown) { wakeWanted = Math.Min(awaitUntil, now + 0.25); return null; }
            }
            awaitVerb = -1;
            double play = Math.Max(1.0, v.PhaseEndTime - v.PhaseStartTime);
            // late in the play a short board gets a signature from whoever decides to rescue it (while it is still short)
            double late = bv.LockAt - Math.Min(BoardRescueSeconds, 0.4 * play);
            bool shortBoard = bv.Names.Count < bv.Needed;
            if (!rescue && !volunteer && !onBoard && shortBoard)
            {
                if (now >= late - 1e-9) rescue = Rescuer(v);
                else wakeWanted = Math.Min(wakeWanted, late);
            }
            // (an Honest bot that has said meanwhile it will not sign keeps its word)
            if (rescue && policy == LineBotPolicy.Honest && !Rescuer(v)) rescue = false;
            bool write = !onBoard && (volunteer || rescue && shortBoard);
            // an Honest signer keeps an eye on its name late in the play
            if (policy == LineBotPolicy.Honest && (volunteer || rescue) && guardFrom < 0)
            {
                guardFrom = bv.LockAt - Math.Min(BoardGuardSeconds, 0.35 * play);
                guardTo = bv.LockAt;
                glanceOffset = 3.6 * Coin(v.WeekId, "glance", 0, seat);
            }
            // the erase that pays: my name is on the board and it holds exactly as many as needed, so one name off makes the
            // shift short (every skipper loses its pay and gets suç; the victim's signature is gone) while mine stays
            int target = -1;
            double from = bv.LockAt - Math.Min(BoardEraseSeconds, 0.25 * play), to = bv.LockAt - 1.0;
            if (!write && onBoard && bv.ErasesLeft > 0 && bv.Names.Count == bv.Needed && Eraser(v))
            {
                if (now >= from - 1e-9 && now <= to)
                {
                    var rivals = bv.Names.FindAll(id => id != seat);
                    if (rivals.Count > 0)
                    {
                        // a name it already chose stays its target while it is on the board
                        target = rivals.Contains(eraseTarget) ? eraseTarget : rivals[Math.Min(rivals.Count - 1, (int)(Coin(v.WeekId, "erasepick", rivals.Count, seat) * rivals.Count))];
                    }
                }
                else if (now < from) wakeWanted = Math.Min(wakeWanted, from);
            }
            eraseTarget = target;
            boardWants = write || target >= 0;
            if (act == ActWrite)
            {
                if (!write || !sense.AtBoard) act = ActNone;
                else if (now >= actStart + Math.Max(0.1, bv.WriteHold) - 1e-9)
                {
                    act = ActNone;
                    awaitVerb = LineBoard.Write; awaitTarget = seat; awaitUntil = now + 1.5;
                    if (!volunteer) rescuedKey = v.WeekId * 8 + v.Task.Number;
                    return Action(v, LineVerb.Board, a: LineBoard.Write);
                }
                else { wakeWanted = actStart + Math.Max(0.1, bv.WriteHold); return null; }
            }
            if (act == ActErase)
            {
                // an erase begun unseen is finished (a witness who turns round late still sees it), unless the name is gone
                if (!sense.AtBoard || !bv.Names.Contains(actTarget) || bv.ErasesLeft <= 0) act = ActNone;
                else if (now >= actStart + Math.Max(0.1, bv.EraseHold) - 1e-9)
                {
                    act = ActNone;
                    awaitVerb = LineBoard.Erase; awaitTarget = actTarget; awaitUntil = now + 1.5;
                    return Action(v, LineVerb.Board, actTarget, LineBoard.Erase);
                }
                else { wakeWanted = actStart + Math.Max(0.1, bv.EraseHold); return null; }
            }
            act = ActNone;
            if (!boardWants || !sense.AtBoard) { if (boardWants) wakeWanted = Math.Min(wakeWanted, now + 0.25); return null; }
            if (write)
            {
                if (!saidWrite) { saidWrite = true; Say(SayWriteName, now); }
                act = ActWrite; actTarget = seat; actStart = now;
                wakeWanted = now + Math.Max(0.1, bv.WriteHold);
                return null;
            }
            // never begins an erase while somebody looks
            if (sense.Watched) { wakeWanted = Math.Min(wakeWanted, now + 0.25); return null; }
            act = ActErase; actTarget = target; actStart = now;
            wakeWanted = now + Math.Max(0.1, bv.EraseHold);
            return null;
        }

        private static int BlameOf(LineView v, int id)
        {
            var p = v.Players.Find(x => x.Id == id);
            return p == null ? 0 : p.Blame;
        }
    }
}
