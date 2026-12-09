using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BirimizKovulacak.Core;

/// <summary>
/// LineSim <c>--rooms</c> (docs/V6_SHARED_ROOMS.md §14): whole matches with <see cref="LineSetup.SharedRooms"/> on. The room
/// tasks (Müşteri Teklifi, Kasa Sayımı, Nöbet Panosu) are played by the game's <see cref="LineBot"/>s through the same
/// engine verbs and host calls as in the game; their bodies are abstract models (<see cref="IRoomModel"/>): walking is a
/// travel time between named spots, seeing is a probability. A new model (an event such as a blackout) is one more class
/// in <see cref="RoomSim.Models"/>: it is stepped every engine step of every phase and may change the senses, report facts
/// or witnesses and count its own statistics (<see cref="RoomStats.Extra"/>).
/// </summary>
internal static class RoomSim
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static string F(double n) { return n.ToString("0.00", Inv); }
    private static double Pct(double n, double d) { return d == 0 ? 0 : 100.0 * n / d; }
    private static readonly LineBotPolicy[] Policies = { LineBotPolicy.Honest, LineBotPolicy.Greedy, LineBotPolicy.Mixed };

    /// <summary>The models' knobs (the sweep and the command line).</summary>
    internal sealed class Params
    {
        /// <summary>Kasa Sayımı: a pocket is seen by each roommate with this probability; Nöbet Panosu: an erase by each colleague.</summary>
        internal double PSee = 0.35;
        /// <summary>Nöbet Panosu: an erased player notices (and goes back to write) with this probability.</summary>
        internal double PNotice = 0.7;
        /// <summary>Müşteri Teklifi overrides (NaN: the bots' policy defaults).</summary>
        internal double Verify = double.NaN, Coffee = double.NaN, Lie = double.NaN;
        /// <summary>Config overrides "Field=value" (tuning).</summary>
        internal readonly List<KeyValuePair<string, string>> Config = new List<KeyValuePair<string, string>>();
        internal string Label()
        {
            var parts = new List<string> { "pSee " + F(PSee), "pNotice " + F(PNotice) };
            if (!double.IsNaN(Verify)) parts.Add("verify " + F(Verify));
            if (!double.IsNaN(Coffee)) parts.Add("coffee " + F(Coffee));
            if (!double.IsNaN(Lie)) parts.Add("mixed lie " + F(Lie));
            foreach (var kv in Config) parts.Add(kv.Key + "=" + kv.Value);
            return string.Join(", ", parts);
        }
    }

    /// <summary>One match's numbers (merged in match order, so a parallel run reports exactly what a serial one would).</summary>
    internal sealed class RoomStats
    {
        internal int Matches;
        internal readonly Dictionary<LineBotPolicy, double> Prim = new Dictionary<LineBotPolicy, double>(), Blame = new Dictionary<LineBotPolicy, double>(),
            Wins = new Dictionary<LineBotPolicy, double>(), Fired = new Dictionary<LineBotPolicy, double>(), Seats = new Dictionary<LineBotPolicy, double>(),
            TaskPrim = new Dictionary<LineBotPolicy, double>(), OfferPrimBy = new Dictionary<LineBotPolicy, double>(), CountPrimBy = new Dictionary<LineBotPolicy, double>(),
            BoardPrimBy = new Dictionary<LineBotPolicy, double>();
        internal int MatchesWithGreedy, MatchesGreedyFired, Firings, GreedyFirings;
        internal double Seconds, Steps;
        internal ulong Hash = 14695981039346656037UL;
        // Müşteri Teklifi
        internal int Rooms, Offered, Lies, LiesPaid, Claims, ClaimsChecked, Reads, Deals, Walkouts, NoBell, Coffees, AcceptSeen;
        internal double OfferPrice, OfferLost, VictimLoss, VictimCases, AnalystPrim, SellerPrim, AnalystSeats, SellerSeats;
        /// <summary>Rooms where a Satışçı read the file after a suspicious claim (checked) / trusted one: the patience lost and
        /// the room's take (the deal's price, 0 for a walkout) in each.</summary>
        internal double CheckedRooms, CheckedLost, CheckedTake, TrustedRooms, TrustedLost, TrustedTake;
        internal readonly Dictionary<LineBotPolicy, double> LiesBy = new Dictionary<LineBotPolicy, double>(), OfferedBy = new Dictionary<LineBotPolicy, double>(),
            ChecksBy = new Dictionary<LineBotPolicy, double>(), SuspectBy = new Dictionary<LineBotPolicy, double>();
        internal int FilesOffer, FilesOfferOpened;
        // Kasa Sayımı
        internal int CountRooms, CountSealed, Pockets, PocketsSeen, CountFiles, CountFilesOpened;
        // Nöbet Panosu
        internal int Erases, ErasesSeen, ShortShifts, BoardNames, Rescues;
        // Elektrik Kesildi (the hall's blackout)
        internal int Blackouts, Grabbed, Snips, Cut, HolderWins, HolderFired, Victims, VictimsFired, Suspicions, HolderSuspected, SuspicionMatches;
        internal double HolderPrim, OthersPrim, OthersSeats, HolderWinShare;
        internal readonly Dictionary<LineBotPolicy, double> GrabBy = new Dictionary<LineBotPolicy, double>(), HolderWinBy = new Dictionary<LineBotPolicy, double>();
        /// <summary>Event models' own counters (name → sum).</summary>
        internal readonly SortedDictionary<string, double> Extra = new SortedDictionary<string, double>(StringComparer.Ordinal);

        internal static void Add(Dictionary<LineBotPolicy, double> d, LineBotPolicy p, double x) { d.TryGetValue(p, out double v); d[p] = v + x; }
        internal void AddExtra(string key, double x) { Extra.TryGetValue(key, out double v); Extra[key] = v + x; }

        internal void Merge(RoomStats o)
        {
            Matches += o.Matches;
            foreach (var (a, b) in new[] { (Prim, o.Prim), (Blame, o.Blame), (Wins, o.Wins), (Fired, o.Fired), (Seats, o.Seats), (TaskPrim, o.TaskPrim),
                                            (LiesBy, o.LiesBy), (OfferedBy, o.OfferedBy), (ChecksBy, o.ChecksBy), (SuspectBy, o.SuspectBy),
                                            (OfferPrimBy, o.OfferPrimBy), (CountPrimBy, o.CountPrimBy), (BoardPrimBy, o.BoardPrimBy),
                                            (GrabBy, o.GrabBy), (HolderWinBy, o.HolderWinBy) })
                foreach (var kv in b) Add(a, kv.Key, kv.Value);
            MatchesWithGreedy += o.MatchesWithGreedy; MatchesGreedyFired += o.MatchesGreedyFired; Firings += o.Firings; GreedyFirings += o.GreedyFirings;
            Seconds += o.Seconds; Steps += o.Steps;
            Hash = unchecked((Hash ^ o.Hash) * 1099511628211UL);
            Rooms += o.Rooms; Offered += o.Offered; Lies += o.Lies; LiesPaid += o.LiesPaid; Claims += o.Claims; ClaimsChecked += o.ClaimsChecked; Reads += o.Reads;
            Deals += o.Deals; Walkouts += o.Walkouts; NoBell += o.NoBell; Coffees += o.Coffees; AcceptSeen += o.AcceptSeen;
            CheckedRooms += o.CheckedRooms; CheckedLost += o.CheckedLost; CheckedTake += o.CheckedTake;
            TrustedRooms += o.TrustedRooms; TrustedLost += o.TrustedLost; TrustedTake += o.TrustedTake;
            OfferPrice += o.OfferPrice; OfferLost += o.OfferLost; VictimLoss += o.VictimLoss; VictimCases += o.VictimCases;
            AnalystPrim += o.AnalystPrim; SellerPrim += o.SellerPrim; AnalystSeats += o.AnalystSeats; SellerSeats += o.SellerSeats;
            FilesOffer += o.FilesOffer; FilesOfferOpened += o.FilesOfferOpened;
            CountRooms += o.CountRooms; CountSealed += o.CountSealed; Pockets += o.Pockets; PocketsSeen += o.PocketsSeen; CountFiles += o.CountFiles; CountFilesOpened += o.CountFilesOpened;
            Erases += o.Erases; ErasesSeen += o.ErasesSeen; ShortShifts += o.ShortShifts; BoardNames += o.BoardNames; Rescues += o.Rescues;
            Blackouts += o.Blackouts; Grabbed += o.Grabbed; Snips += o.Snips; Cut += o.Cut; HolderWins += o.HolderWins; HolderFired += o.HolderFired;
            Victims += o.Victims; VictimsFired += o.VictimsFired; Suspicions += o.Suspicions; HolderSuspected += o.HolderSuspected; SuspicionMatches += o.SuspicionMatches;
            HolderPrim += o.HolderPrim; OthersPrim += o.OthersPrim; OthersSeats += o.OthersSeats; HolderWinShare += o.HolderWinShare;
            foreach (var kv in o.Extra) AddExtra(kv.Key, kv.Value);
        }
    }

    /// <summary>What a model sees and touches: the engine (host calls), the bots (their senses), the policies, the match's
    /// own random stream (seeded: a match replays exactly), the knobs and the match's statistics.</summary>
    internal sealed class Ctx
    {
        internal ILineEngine Engine;
        internal LineBot[] Bots;
        internal LineBotPolicy[] Policy;
        internal Random Rng;
        internal Params P;
        internal RoomStats Stats;
        internal int N;
        internal LineConfig Config;
        internal readonly LineRoomSense[] Sense;
        internal Ctx(int n) { N = n; Sense = new LineRoomSense[n]; for (int i = 0; i < n; i++) Sense[i] = new LineRoomSense(); }
        internal void Push() { for (int i = 0; i < N; i++) Bots[i].SetRoomSense(Sense[i]); }
    }

    /// <summary>A body model (a room task) or an event model. Called every engine step: <see cref="Step"/> before the bots
    /// act, <see cref="Acted"/> after each accepted bot verb, <see cref="Due"/> for the next time it wants a step.</summary>
    internal interface IRoomModel
    {
        void Step(Ctx x, LineView v0, double now);
        void Acted(Ctx x, int player, LineAction a, LineView before, double now);
        double Due(double now);
    }

    internal static List<IRoomModel> Models(Params p) { return new List<IRoomModel> { new OfferModel(), new CountModel(), new BoardModel(), new BlackoutModel() }; }

    // ---------------------------------------------------------------- the run

    internal static int RunAll(string[] args, int matches, int seed, int players, string mix, double think, string output, string extra)
    {
        var mixes = new[] { "half", "one-greedy", "mixed", "lobby" };
        var sweeps = new List<Params>();
        foreach (string s in (extra ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) sweeps.Add(ParseParams(s));
        if (sweeps.Count == 0) foreach (double pSee in new[] { 0.2, 0.35, 0.5 }) sweeps.Add(new Params { PSee = pSee });
        var report = new StringBuilder();
        var watch = Stopwatch.StartNew();
        report.AppendLine("Shared rooms (--rooms) on " + LineProtocol.RulesetVersion + " — SYNTHETIC BOT DATA (LineSim)");
        report.AppendLine("Every match with LineSetup.SharedRooms on: task 1 Müşteri Teklifi, task 2 Kasa Sayımı, task 3 Nöbet Panosu, played by the game's LineBots");
        report.AppendLine("through the engine's verbs and host calls; the bodies are abstract (walking = travel times between named spots, seeing = probabilities):");
        report.AppendLine("Müşteri Teklifi: the Satışçı stands at the client unless it checks a claim at the terminal (reading over the Analist's shoulder while the file");
        report.AppendLine("is open: at the login and at the reopen to print the contract); the client loses patience while it is away; the Analist's coffee and contract");
        report.AppendLine("errands take their walks. Kasa Sayımı: vault ~7-9 s, bundle walks ~4 s each way, wary thieves detour to a corner; each roommate sees a pocket");
        report.AppendLine("with pSee. Nöbet Panosu: walks to the board ~2-4 s; every colleague sees an erase with pSee; an erased player notices with pNotice.");
        report.AppendLine("Elektrik Kesildi (the hall's blackout during Nöbet Panosu, BlackoutChance): a bot that goes for the makas reaches its glint after a reaction");
        report.AppendLine("(Greedy 0.3-0.8 s, others 0.8-2 s) and a walk of 2-10 m at 1.6 m/s; the holder reaches its target 1.5-5 s after choosing it; a snip is");
        report.AppendLine("heard by the victim and by anybody else with 0.6; the victim suspects who stood next to it (the holder always, anybody else 0.2), every");
        report.AppendLine("other listener who stands near the victim when the lights come back (the holder 0.35, anybody else 0.15) (LineRoomFact.SnipNear: the");
        report.AppendLine("bots' weak signal in the vote estimate).");
        report.AppendLine("Policies as the game's bots (LineBot): Honest / Greedy / Mixed (Mixed = the timed / mixed policy). Votes: richest. Bots never call or text.");
        report.AppendLine("Mixes: half = each seat Honest or Greedy 50/50; one-greedy = one Greedy seat, the rest Honest; mixed = every seat Mixed; lobby = seat % 3 shuffled.");
        report.AppendLine("Fair win share per seat = 100 / players %. Lie = an Analist took the commission and wrote a claim below the live budget; paid = the deal");
        report.AppendLine("closed at T or less. Checked = a Satışçı read the file after a suspicious claim. Victim loss = budget at the bell − price, per Satışçı of a paid room.");
        report.AppendLine(matches + " matches per cell; seeds " + seed + ".." + (seed + matches - 1) + ".");
        report.AppendLine("Command: dotnet run -c Release --project Tools/LineSim/LineSim.csproj -- " + string.Join(" ", args));
        int total = 0;
        foreach (var p in sweeps)
        {
            report.AppendLine();
            report.AppendLine("==== " + p.Label());
            for (int n = 4; n <= 6; n++)
            {
                if (players != 0 && players != n) continue;
                foreach (string m in mixes)
                {
                    if (mix != "all" && mix != m) continue;
                    var parts = new RoomStats[matches];
                    Parallel.For(0, matches, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, i =>
                    {
                        var st = new RoomStats();
                        Run(n, m, seed + i, think, p, st);
                        parts[i] = st;
                    });
                    var stats = new RoomStats();
                    foreach (var st in parts) stats.Merge(st);
                    total += matches;
                    Write(report, n, m, stats);
                    Console.WriteLine(p.Label() + " | " + n + "p " + m + ": " + string.Join(", ", Policies.Where(x => stats.Seats.ContainsKey(x)).Select(x =>
                        x + " win " + F(Pct(Get(stats.Wins, x), Get(stats.Seats, x))) + "% fired " + F(Pct(Get(stats.Fired, x), Get(stats.Seats, x))) + "%")) +
                        "; lies paid " + F(Pct(stats.LiesPaid, stats.Lies)) + "%");
                }
            }
        }
        report.AppendLine();
        report.AppendLine("Completed " + total + " matches without a stall. Wall seconds: " + F(watch.Elapsed.TotalSeconds));
        string directory = Path.GetDirectoryName(output);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        File.WriteAllText(output, report.ToString(), new UTF8Encoding(false));
        Console.WriteLine("Wrote " + output + "; " + total + " matches.");
        return 0;
    }

    /// <summary>"pSee=0.35,pNotice=0.7,verify=0.5,coffee=0.4,lie=0.5,OfferCommission=4" (config fields by name).</summary>
    private static Params ParseParams(string s)
    {
        var p = new Params();
        foreach (string part in s.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=');
            if (kv.Length != 2) throw new ArgumentException("Bad --sweep item " + part);
            string k = kv[0].Trim(), val = kv[1].Trim();
            switch (k)
            {
                case "pSee": p.PSee = double.Parse(val, Inv); break;
                case "pNotice": p.PNotice = double.Parse(val, Inv); break;
                case "verify": p.Verify = double.Parse(val, Inv); break;
                case "coffee": p.Coffee = double.Parse(val, Inv); break;
                case "lie": p.Lie = double.Parse(val, Inv); break;
                default:
                    if (typeof(LineConfig).GetField(k) == null) throw new ArgumentException("Unknown config field " + k);
                    p.Config.Add(new KeyValuePair<string, string>(k, val));
                    break;
            }
        }
        return p;
    }

    private static void ApplyConfig(LineConfig c, Params p)
    {
        foreach (var kv in p.Config)
        {
            var f = typeof(LineConfig).GetField(kv.Key);
            object v = f.FieldType == typeof(int) ? int.Parse(kv.Value, Inv) : f.FieldType == typeof(float) ? (object)float.Parse(kv.Value, Inv)
                : f.FieldType == typeof(bool) ? (object)bool.Parse(kv.Value) : throw new ArgumentException("Unsupported field " + kv.Key);
            f.SetValue(c, v);
        }
    }

    private static double Get(Dictionary<LineBotPolicy, double> d, LineBotPolicy p) { return d.TryGetValue(p, out double v) ? v : 0; }

    private static LineBotPolicy[] Assign(int n, string mix, int seed)
    {
        var r = new Random(seed * 7919 + n);
        var p = new LineBotPolicy[n];
        if (mix == "mixed") { for (int i = 0; i < n; i++) p[i] = LineBotPolicy.Mixed; return p; }
        if (mix == "one-greedy") { int g = r.Next(n); for (int i = 0; i < n; i++) p[i] = i == g ? LineBotPolicy.Greedy : LineBotPolicy.Honest; return p; }
        if (mix == "lobby")
        {
            for (int i = 0; i < n; i++) p[i] = (LineBotPolicy)(i % 3);
            for (int i = n - 1; i > 0; i--) { int j = r.Next(i + 1); var t = p[i]; p[i] = p[j]; p[j] = t; }
            return p;
        }
        for (int i = 0; i < n; i++) p[i] = r.Next(2) == 0 ? LineBotPolicy.Honest : LineBotPolicy.Greedy;
        return p;
    }

    private static void Run(int n, string mix, int seed, double think, Params prm, RoomStats stats)
    {
        var setup = new LineSetup { WeekId = 1, MatchId = "rooms-" + n + "-" + mix + "-" + seed, Seed = seed, SharedRooms = true };
        for (int i = 0; i < n; i++) setup.Players.Add(new LinePlayerInfo { Id = i, Name = "Bot " + i, IsBot = true });
        var config = LineConfig.CreateDefault();
        ApplyConfig(config, prm);
        var engine = LineEngineFactory.Create(setup, config);
        var policy = Assign(n, mix, seed);
        var x = new Ctx(n) { Engine = engine, Policy = policy, Rng = new Random(seed * 104729 + n), P = prm, Stats = stats, Config = config };
        x.Bots = new LineBot[n];
        for (int i = 0; i < n; i++)
            x.Bots[i] = new LineBot(i, seed * 31 + i * 97, policy[i])
            {
                ThinkSeconds = think, VoteStyle = LineBotVoteStyle.Richest, PunishStyle = LineBotPunishStyle.Deals,
                OfferVerifyChance = prm.Verify, OfferCoffeeChance = prm.Coffee, OfferLieChance = prm.Lie,
            };
        var models = Models(prm);
        double now = 0;
        int steps = 0;
        var lastSeen = new long[n];
        for (int i = 0; i < n; i++) lastSeen[i] = -1;
        while (!engine.IsFinished)
        {
            if (++steps > 200000) throw new InvalidOperationException("Stall: rooms " + n + "p " + mix + " seed " + seed + " at " + engine.Phase);
            engine.Tick(now);
            var v0 = engine.BuildView(0, now);
            foreach (var m in models) m.Step(x, v0, now);
            x.Push();
            for (int round = 0; round < 8; round++)
            {
                bool acted = false;
                for (int i = 0; i < n; i++)
                {
                    // a bot that waits for a later moment and has nothing new to see sleeps on
                    if (x.Bots[i].WakeAt > now + 1e-9 && lastSeen[i] == engine.StateVersion && round > 0) continue;
                    var view = engine.BuildView(i, now);
                    lastSeen[i] = engine.StateVersion;
                    var action = x.Bots[i].Next(view, config, now);
                    if (action == null) continue;
                    var result = engine.Apply(i, action, now);
                    if (!result.Accepted && result.Failure != LineFailure.AlreadyResolved && result.Failure != LineFailure.AlreadyUsed
                        && result.Failure != LineFailure.NotEligible && result.Failure != LineFailure.LimitReached)
                        throw new InvalidOperationException("Bot " + i + " " + view.Phase + " " + action + " " + result);
                    if (result.Accepted) foreach (var m in models) m.Acted(x, i, action, view, now);
                    acted = true;
                }
                if (!acted) break;
                x.Push();
            }
            engine.DrainEvents();
            if (engine.Phase == LinePhase.Results) { engine.HostContinue(now); break; }
            double next = engine.PhaseEndTime;
            foreach (var b in x.Bots) if (b.WakeAt > now) next = Math.Min(next, b.WakeAt);
            foreach (var m in models) next = Math.Min(next, m.Due(now));
            now = Math.Max(now, next);
        }
        var r = engine.Result ?? throw new InvalidOperationException("No result");
        Collect(r, policy, config, stats);
        stats.Steps += steps;
    }

    private static void Collect(LineWeekResult r, LineBotPolicy[] policy, LineConfig c, RoomStats s)
    {
        s.Matches++;
        s.Seconds += r.EndTime - r.StartTime;
        foreach (var p in r.Players)
        {
            var pol = policy[p.Player];
            RoomStats.Add(s.Prim, pol, p.Prim);
            RoomStats.Add(s.Blame, pol, p.Blame);
            RoomStats.Add(s.Seats, pol, 1);
            if (p.Fired) RoomStats.Add(s.Fired, pol, 1);
            if (p.Winner) RoomStats.Add(s.Wins, pol, 1.0 / Math.Max(1, r.Winners.Count));
        }
        foreach (var ch in r.Choices)
        {
            RoomStats.Add(s.TaskPrim, policy[ch.Player], ch.Payout);
            RoomStats.Add(ch.Task == TaskKind.ClientOffer ? s.OfferPrimBy : ch.Task == TaskKind.CashCount ? s.CountPrimBy : s.BoardPrimBy, policy[ch.Player], ch.Payout);
        }
        if (policy.Contains(LineBotPolicy.Greedy)) s.MatchesWithGreedy++;
        if (r.Fired.Any(id => policy[id] == LineBotPolicy.Greedy)) s.MatchesGreedyFired++;
        s.Firings += r.Firings.Count;
        s.GreedyFirings += r.Firings.Count(f => policy[f.Player] == LineBotPolicy.Greedy);
        s.Hash = unchecked((s.Hash ^ r.ResultHash) * 1099511628211UL);
        // Müşteri Teklifi
        foreach (var o in r.Offers)
        {
            s.Rooms++;
            if (o.Threshold >= 0) { s.Offered++; foreach (int a in o.Analysts) RoomStats.Add(s.OfferedBy, policy[a], 1); }
            foreach (int a in o.Accepted)
            {
                var last = o.Claims.LastOrDefault(cl => cl.By == a);
                if (last == null || last.Value >= last.Truth) continue;
                s.Lies++;
                RoomStats.Add(s.LiesBy, policy[a], 1);
                if (o.Paid.Contains(a)) s.LiesPaid++;
            }
            s.Claims += o.Claims.Count;
            var best = o.Claims.Count == 0 ? null : o.Claims.OrderByDescending(cl => cl.Value + cl.Lost - cl.Coffee * c.OfferCoffee).First();
            bool suspicious = best != null && best.Value + best.Lost - best.Coffee * c.OfferCoffee < (o.RangeMax > 0 ? o.RangeMax : 99) - 1;
            bool roomChecked = false;
            foreach (int sl in o.Sellers)
            {
                if (suspicious) RoomStats.Add(s.SuspectBy, policy[sl], 1);
                if (o.Readers.Contains(sl))
                {
                    s.Reads++;
                    if (suspicious) { s.ClaimsChecked++; roomChecked = true; RoomStats.Add(s.ChecksBy, policy[sl], 1); }
                }
            }
            if (suspicious)
            {
                int take = o.Rung && o.Deal ? o.Price : 0;
                if (roomChecked) { s.CheckedRooms++; s.CheckedLost += o.Lost; s.CheckedTake += take; }
                else { s.TrustedRooms++; s.TrustedLost += o.Lost; s.TrustedTake += take; }
            }
            if (o.Rung && o.Deal) { s.Deals++; s.OfferPrice += o.Price; }
            else if (o.Rung) s.Walkouts++;
            else s.NoBell++;
            s.OfferLost += o.Lost;
            if (o.Coffee > 0) s.Coffees++;
            s.AcceptSeen += o.AcceptWitnesses.Count;
            if (o.Paid.Count > 0 && o.Rung && o.Deal) { s.VictimLoss += (o.BellBudget - o.Price) * o.Sellers.Count; s.VictimCases += o.Sellers.Count; }
            var pay = r.Choices.Where(ch => ch.Task == TaskKind.ClientOffer).ToDictionary(ch => ch.Player, ch => ch.Payout);
            foreach (int a in o.Analysts) { s.AnalystSeats++; s.AnalystPrim += pay.TryGetValue(a, out int v) ? v : 0; }
            foreach (int sl in o.Sellers) { s.SellerSeats++; s.SellerPrim += pay.TryGetValue(sl, out int v) ? v : 0; }
        }
        // files
        foreach (var f in r.Files)
        {
            if (f.Task == TaskKind.ClientOffer) { s.FilesOffer++; if (f.State == LineFileState.Opened) s.FilesOfferOpened++; }
            if (f.Task == TaskKind.CashCount) { s.CountFiles++; if (f.State == LineFileState.Opened) s.CountFilesOpened++; }
        }
        // Kasa Sayımı
        var rooms = r.Counts.Where(x => x.Room >= 0).GroupBy(x => x.Room).ToList();
        s.CountRooms += rooms.Count;
        s.CountSealed += rooms.Count(g => g.First().Sealed);
        s.Pockets += r.Counts.Sum(x => Math.Max(0, x.Pocketed));
        // Nöbet Panosu
        s.Erases += r.Erases.Count;
        int volunteers = r.Choices.Count(ch => ch.Task == TaskKind.WeekendShift && ch.Choice == LineChoice.Volunteer);
        s.BoardNames += volunteers;
        if (volunteers < LineConfig.ShiftNeeded(r.PlayerCount)) s.ShortShifts++;
        // Elektrik Kesildi
        var bo = r.Blackout;
        if (bo != null)
        {
            s.Blackouts++;
            double all = r.Players.Sum(p => p.Prim);
            if (bo.Holder >= 0)
            {
                s.Grabbed++;
                RoomStats.Add(s.GrabBy, policy[bo.Holder], 1);
                var h = r.Players.First(p => p.Player == bo.Holder);
                s.HolderPrim += h.Prim;
                s.OthersPrim += all - h.Prim;
                s.OthersSeats += r.Players.Count - 1;
                if (h.Winner) { s.HolderWins++; s.HolderWinShare += 1.0 / Math.Max(1, r.Winners.Count); RoomStats.Add(s.HolderWinBy, policy[bo.Holder], 1.0 / Math.Max(1, r.Winners.Count)); }
                if (h.Fired) s.HolderFired++;
            }
            s.Snips += bo.Snips.Count;
            s.Cut += bo.Snips.Sum(x => x.Amount);
            foreach (var x in bo.Snips) { s.Victims++; if (r.Fired.Contains(x.Victim)) s.VictimsFired++; }
            s.Suspicions += bo.Noted.Count;
            if (bo.Noted.Count > 0) s.SuspicionMatches++;
            s.HolderSuspected += bo.Noted.Count(k => k % 8 == bo.Holder);
        }
    }

    private static double Avg(Dictionary<LineBotPolicy, double> sum, Dictionary<LineBotPolicy, double> count, LineBotPolicy p)
    {
        double n = Get(count, p);
        return n == 0 ? double.NaN : Get(sum, p) / n;
    }

    private static void Write(StringBuilder b, int n, string mix, RoomStats s)
    {
        b.AppendLine();
        b.AppendLine(n + " players | " + mix + " | " + s.Matches + " matches | fair win share " + F(100.0 / n) + "% per seat; match length mean " + F(s.Seconds / s.Matches) +
                     " s; engine steps mean " + F(s.Steps / s.Matches));
        foreach (var p in Policies)
        {
            double seats = Get(s.Seats, p);
            if (seats == 0) continue;
            b.AppendLine("  " + p + ": seats " + seats + "; win share " + F(Pct(Get(s.Wins, p), seats)) + "%; fired " + F(Pct(Get(s.Fired, p), seats)) + "%; final prim mean " +
                         F(Avg(s.Prim, s.Seats, p)) + " (from the three tasks " + F(Avg(s.TaskPrim, s.Seats, p)) + "); suç mean " + F(Avg(s.Blame, s.Seats, p)));
        }
        b.AppendLine("  Task prim per seat (Teklif / Kasa / Pano): " + string.Join("; ", Policies.Where(p => Get(s.Seats, p) > 0).Select(p =>
                     p + " " + F(Avg(s.OfferPrimBy, s.Seats, p)) + " / " + F(Avg(s.CountPrimBy, s.Seats, p)) + " / " + F(Avg(s.BoardPrimBy, s.Seats, p)))));
        b.AppendLine("  Greedy fired in " + F(Pct(s.MatchesGreedyFired, s.MatchesWithGreedy)) + "% of matches with a Greedy seat; firings " + s.Firings + ", Greedy share " +
                     F(Pct(s.GreedyFirings, s.Firings)) + "%; result aggregate hash " + s.Hash.ToString("X16", Inv));
        b.AppendLine("  Müşteri Teklifi: rooms " + s.Rooms + ", commission offered " + F(Pct(s.Offered, s.Rooms)) + "%; lies " + s.Lies + " (" +
                     string.Join(", ", Policies.Where(p => Get(s.OfferedBy, p) > 0).Select(p => p + " " + F(Pct(Get(s.LiesBy, p), Get(s.OfferedBy, p))) + "% of offers")) +
                     "), paid " + F(Pct(s.LiesPaid, s.Lies)) + "%; suspicious claims checked " + F(Pct(s.ClaimsChecked, s.SuspectBy.Values.Sum())) + "% (" +
                     string.Join(", ", Policies.Where(p => Get(s.SuspectBy, p) > 0).Select(p => p + " " + F(Pct(Get(s.ChecksBy, p), Get(s.SuspectBy, p))) + "%")) +
                     "); deals " + F(Pct(s.Deals, s.Rooms)) + "%, walkouts " + F(Pct(s.Walkouts, s.Rooms)) + "%, no bell " + F(Pct(s.NoBell, s.Rooms)) +
                     "%; price mean " + F(s.OfferPrice / Math.Max(1, s.Deals)) + "; patience lost per room " + F(s.OfferLost / Math.Max(1, s.Rooms)) +
                     "; coffee " + F(Pct(s.Coffees, s.Rooms)) + "%; Analist " + F(s.AnalystPrim / Math.Max(1, s.AnalystSeats)) + " / Satışçı " +
                     F(s.SellerPrim / Math.Max(1, s.SellerSeats)) + " prim per seat; victim loss per betrayed Satışçı " + F(s.VictimLoss / Math.Max(1, s.VictimCases)) +
                     "; suspicious rooms checked / trusted: patience lost " + F(s.CheckedLost / Math.Max(1, s.CheckedRooms)) + " / " + F(s.TrustedLost / Math.Max(1, s.TrustedRooms)) +
                     ", price " + F(s.CheckedTake / Math.Max(1, s.CheckedRooms)) + " / " + F(s.TrustedTake / Math.Max(1, s.TrustedRooms)) +
                     "; commission files " + s.FilesOffer + " (opened " + F(Pct(s.FilesOfferOpened, s.FilesOffer)) + "%), accepts seen " + s.AcceptSeen);
        b.AppendLine("  Kasa Sayımı: rooms sealed " + F(Pct(s.CountSealed, s.CountRooms)) + "%; pockets per match " + F((double)s.Pockets / s.Matches) + ", files (pockets seen) per match " +
                     F((double)s.CountFiles / s.Matches) + " (opened " + F(Pct(s.CountFilesOpened, s.CountFiles)) + "%)");
        b.AppendLine("  Nöbet Panosu: erases per match " + F((double)s.Erases / s.Matches) + "; names at the lock per match " + F((double)s.BoardNames / s.Matches) +
                     " (needed " + LineConfig.ShiftNeeded(n) + "); short shifts " + F(Pct(s.ShortShifts, s.Matches)) + "%");
        if (s.Blackouts > 0)
            b.AppendLine("  Elektrik Kesildi: blackouts " + F(Pct(s.Blackouts, s.Matches)) + "% of matches; makas picked up " + F(Pct(s.Grabbed, s.Blackouts)) + "% (holder " +
                         string.Join(", ", Policies.Where(p => Get(s.GrabBy, p) > 0).Select(p => p + " " + F(Pct(Get(s.GrabBy, p), s.Grabbed)) + "%")) + "); snips per blackout " +
                         F((double)s.Snips / s.Blackouts) + ", prim cut per blackout " + F((double)s.Cut / s.Blackouts) + "; holder: final prim " + F(s.HolderPrim / Math.Max(1, s.Grabbed)) +
                         " (others " + F(s.OthersPrim / Math.Max(1, s.OthersSeats)) + "), win share " + F(Pct(s.HolderWinShare, s.Grabbed)) + "% (" +
                         string.Join(", ", Policies.Where(p => Get(s.GrabBy, p) > 0).Select(p => p + " " + F(Pct(Get(s.HolderWinBy, p), Get(s.GrabBy, p))) + "%")) + "), fired " +
                         F(Pct(s.HolderFired, s.Grabbed)) + "%; victims fired " + F(Pct(s.VictimsFired, s.Victims)) + "%; suspicions per blackout " +
                         F((double)s.Suspicions / s.Blackouts) + " (naming the holder " + F(Pct(s.HolderSuspected, s.Suspicions)) + "%)");
        if (s.Extra.Count > 0) b.AppendLine("  Events: " + string.Join(", ", s.Extra.Select(kv => kv.Key + " " + F(kv.Value / s.Matches) + " per match")));
    }

    // ---------------------------------------------------------------- bodies

    /// <summary>A body walking between named spots (one per player for the task at hand).</summary>
    private sealed class Body
    {
        internal int Spot, Target = -1;
        internal double Arrive;
        internal bool At(int spot, double now) { return Spot == spot && Target < 0; }
    }

    private static void Go(Body b, int spot, double seconds, double now)
    {
        if (b.Target == spot || b.Target < 0 && b.Spot == spot) return;
        b.Target = spot;
        b.Arrive = now + seconds;
    }

    private static void Move(Body b, double now)
    {
        if (b.Target >= 0 && now >= b.Arrive - 1e-9) { b.Spot = b.Target; b.Target = -1; }
    }

    private static double DueOf(IEnumerable<Body> bodies, double now)
    {
        double due = double.PositiveInfinity;
        foreach (var b in bodies) if (b != null && b.Target >= 0 && b.Arrive > now) due = Math.Min(due, b.Arrive);
        return due;
    }

    /// <summary>Müşteri Teklifi's room: spots and the walks between them (seconds, bots ~1.75 m/s in a 14 × 10 m room).</summary>
    private sealed class OfferModel : IRoomModel
    {
        const int Door = 0, Client = 1, Terminal = 2, Note = 3, Printer = 4, Coffee = 5;
        static readonly double[,] Walk =
        {
            // Door Client Terminal Note Printer Coffee
            { 0, 3.0, 4.5, 3.5, 4.5, 4.0 },
            { 3.0, 0, 4.5, 1.0, 4.5, 4.5 },
            { 4.5, 4.5, 0, 4.5, 2.0, 3.0 },
            { 3.5, 1.0, 4.5, 0, 4.5, 4.5 },
            { 4.5, 4.5, 2.0, 4.5, 0, 2.5 },
            { 4.0, 4.5, 3.0, 4.5, 2.5, 0 },
        };
        const double Brew = 3.0, Reopen = 2.0, PrintWait = 1.5, PrintSeconds = 3.0;

        Body[] bodies;
        double key = double.NaN;
        // errands: 0 none; coffee: 1 to the machine, 2 brewing, 3 carrying; contract: 11 to the terminal, 12 reopening, 13 to the printer, 14 carrying
        int[] errand;
        double[] errandUntil;
        bool[] near, fileOpen;
        bool[] reportedNear;

        public void Step(Ctx x, LineView v0, double now)
        {
            if (v0.Phase != LinePhase.TaskPlay || v0.Task == null || v0.Task.Kind != TaskKind.ClientOffer) { key = double.NaN; return; }
            if (key != v0.PhaseStartTime)
            {
                key = v0.PhaseStartTime;
                bodies = new Body[x.N];
                errand = new int[x.N]; errandUntil = new double[x.N];
                near = new bool[x.N]; fileOpen = new bool[x.N]; reportedNear = new bool[x.N];
                for (int i = 0; i < x.N; i++) { bodies[i] = new Body { Spot = Door }; x.Sense[i] = new LineRoomSense { InRoom = true }; }
            }
            var views = new LineView[x.N];
            for (int i = 0; i < x.N; i++) views[i] = x.Engine.BuildView(i, now);
            for (int i = 0; i < x.N; i++)
            {
                var ov = views[i].Task != null ? views[i].Task.Offer : null;
                if (ov == null) continue;
                var b = bodies[i];
                Move(b, now);
                int goal = x.Bots[i].OfferGoal;
                bool analyst = ov.Role == LineOffer.RoleAnalyst;
                if (analyst) Errands(x, i, b, goal, ov, now);
                else if (goal == LineBot.GoalTerminal) Go(b, Terminal, Walk[Where(b), Terminal], now);
                else if (goal == LineBot.GoalClient) Go(b, Client, Walk[Where(b), Client], now);
                Move(b, now);
            }
            // the file is open while a logged-in Analist stands at the terminal (or reopens it to print)
            for (int i = 0; i < x.N; i++)
            {
                var ov = views[i].Task != null ? views[i].Task.Offer : null;
                fileOpen[i] = ov != null && ov.Role == LineOffer.RoleAnalyst && bodies[i].At(Terminal, now) && (ov.LoggedIn || x.Bots[i].RoomAct == LineBot.ActLogin) &&
                              (errand[i] == 0 || errand[i] == 12);
            }
            for (int i = 0; i < x.N; i++)
            {
                var ov = views[i].Task != null ? views[i].Task.Offer : null;
                var s = x.Sense[i];
                s.InRoom = true;
                if (ov == null) continue;
                var b = bodies[i];
                s.AtClient = b.At(Client, now);
                s.AtTerminal = b.At(Terminal, now);
                s.AtBoard = b.At(Note, now);
                s.FileOpen = fileOpen[i];
                s.Watched = false;
                if (ov.Role == LineOffer.RoleAnalyst)
                {
                    // a Satışçı at the terminal reads over my shoulder
                    foreach (int o in views[i].Task.Group) if (o != i && !ov.Analysts.Contains(o) && bodies[o].At(Terminal, now)) s.Watched = true;
                }
                else
                {
                    bool isNear = s.AtClient;
                    if (isNear != reportedNear[i]) { reportedNear[i] = isNear; x.Engine.ReportRoom(i, LineRoomFact.Near, isNear ? 1 : 0, now); }
                    if (s.AtTerminal)
                        foreach (int a in ov.Analysts) if (fileOpen[a]) x.Engine.ReportRoom(i, LineRoomFact.SawFile, a, now);
                }
            }
        }

        static int Where(Body b) { return b.Target >= 0 ? b.Target : b.Spot; }

        void Errands(Ctx x, int i, Body b, int goal, LineOfferView ov, double now)
        {
            // an errand under way finishes (or is dropped when the goal moved on)
            if (goal == LineBot.GoalCoffee && !ov.Coffee)
            {
                if (errand[i] == 0) { errand[i] = 1; Go(b, Coffee, Walk[Where(b), Coffee], now); }
                if (errand[i] == 1 && b.At(Coffee, now)) { errand[i] = 2; errandUntil[i] = now + Brew; }
                if (errand[i] == 2 && now >= errandUntil[i] - 1e-9) { errand[i] = 3; Go(b, Client, Walk[Coffee, Client], now); }
                if (errand[i] == 3 && b.At(Client, now)) { errand[i] = 0; x.Engine.ReportRoom(i, LineRoomFact.Coffee, 1, now); }
                return;
            }
            if (goal == LineBot.GoalContract && !ov.Contract)
            {
                if (errand[i] == 0 || errand[i] < 10) { errand[i] = 11; Go(b, Terminal, Walk[Where(b), Terminal], now); }
                if (errand[i] == 11 && b.At(Terminal, now)) { errand[i] = 12; errandUntil[i] = now + Reopen + PrintWait; }
                if (errand[i] == 12 && now >= errandUntil[i] - 1e-9) { errand[i] = 13; errandUntil[i] = now + PrintSeconds - PrintWait; Go(b, Printer, Walk[Terminal, Printer], now); }
                if (errand[i] == 13 && b.At(Printer, now) && now >= errandUntil[i] - 1e-9) { errand[i] = 14; Go(b, Client, Walk[Printer, Client], now); }
                if (errand[i] == 14 && b.At(Client, now)) { errand[i] = 0; x.Engine.ReportRoom(i, LineRoomFact.Contract, 1, now); }
                return;
            }
            errand[i] = 0;
            int spot = goal == LineBot.GoalTerminal ? Terminal : goal == LineBot.GoalNote ? Note : goal == LineBot.GoalClient ? Client : -1;
            if (spot >= 0) Go(b, spot, Walk[Where(b), spot], now);
        }

        public void Acted(Ctx x, int player, LineAction a, LineView before, double now)
        {
            if (a.Verb != LineVerb.Offer || a.A != LineOffer.Accept || bodies == null) return;
            // whoever reads over the Analist's shoulder sees the accept
            for (int o = 0; o < x.N; o++)
                if (o != player && bodies[o] != null && bodies[o].At(Terminal, now) && before.Task.Group.Contains(o)) x.Engine.ReportSeen(o, player, LineWitness.Direct, now);
        }

        public double Due(double now)
        {
            if (bodies == null || double.IsNaN(key)) return double.PositiveInfinity;
            double due = DueOf(bodies, now);
            for (int i = 0; i < errandUntil.Length; i++) if ((errand[i] == 2 || errand[i] == 12 || errand[i] == 13) && errandUntil[i] > now) due = Math.Min(due, errandUntil[i]);
            return due;
        }
    }

    /// <summary>Kasa Sayımı's vault room: the vault opens ~7-9 s in; each free body takes a bundle from the pool (vault),
    /// carries it to the machine (a wary thief detours via a quiet corner); an Honest bot's look-rounds and monitor walks
    /// cost it time; each roommate sees a pocket with pSee (a fifth of them on the monitor).</summary>
    private sealed class CountModel : IRoomModel
    {
        const int Lock = 0, Vault = 1, Machine = 2, Corner = 3, Monitor = 4;
        const double ToVault = 1.5, VaultToMachine = 4.0, MachineToVault = 4.0, ToCorner = 2.5, CornerToMachine = 3.0, ToMonitor = 2.5, MonitorBack = 2.5, Pick = 0.6;
        Body[] bodies;
        int[] carry;
        double key = double.NaN, openAt;
        readonly HashSet<int> taken = new HashSet<int>();
        int[] room;

        public void Step(Ctx x, LineView v0, double now)
        {
            if (v0.Phase != LinePhase.TaskPlay || v0.Task == null || v0.Task.Kind != TaskKind.CashCount) { key = double.NaN; return; }
            var views = new LineView[x.N];
            for (int i = 0; i < x.N; i++) views[i] = x.Engine.BuildView(i, now);
            if (key != v0.PhaseStartTime)
            {
                key = v0.PhaseStartTime;
                bodies = new Body[x.N]; carry = new int[x.N]; room = new int[x.N];
                taken.Clear();
                openAt = now + 7.0 + 2.0 * x.Rng.NextDouble();
                for (int i = 0; i < x.N; i++)
                {
                    bodies[i] = new Body { Spot = Lock };
                    carry[i] = -1;
                    room[i] = views[i].Task.Group.Min();
                    x.Sense[i] = new LineRoomSense { InRoom = true };
                }
            }
            bool open = now >= openAt - 1e-9;
            for (int i = 0; i < x.N; i++)
            {
                var cv = views[i].Task.Count;
                var b = bodies[i];
                Move(b, now);
                var bot = x.Bots[i];
                if (!open || cv == null || cv.Sealed) continue;
                // the carried bundle left the hands (fed to the machine)
                if (carry[i] >= 0)
                {
                    var bv = cv.Bundles.Find(z => z.Id == carry[i]);
                    if (bv == null || bv.State != LineBundle.Pool) { taken.Remove(room[i] * 64 + carry[i]); carry[i] = -1; }
                }
                // an Honest look-round or monitor walk: the body stands (or walks to the monitor)
                if (bot.CountMonitorCheck(now)) { if (carry[i] < 0) Go(b, Monitor, ToMonitor, now); continue; }
                if (bot.CountWatching(now)) continue;
                if (bot.RoomAct == LineBot.ActPocket) continue;
                if (carry[i] < 0)
                {
                    if (b.Target >= 0) continue;
                    if (b.Spot != Vault) { Go(b, Vault, b.Spot == Machine ? MachineToVault : b.Spot == Monitor ? MonitorBack + 1.5 : ToVault, now); continue; }
                    var free = cv.Bundles.FirstOrDefault(z => z.State == LineBundle.Pool && !taken.Contains(room[i] * 64 + z.Id));
                    if (free == null) continue;
                    taken.Add(room[i] * 64 + free.Id);
                    carry[i] = free.Id;
                    b.Arrive = now + Pick; b.Target = Vault; // (picking it up)
                    continue;
                }
                if (b.Target >= 0) continue;
                // a wary thief with pockets left goes to a quiet corner first (out of the camera's frame)
                bool wantsPocket = bot.CountWantsPocket && !cv.MyPockets.Contains(carry[i]);
                bool wary = bot.CountCameraWary(views[i]);
                if (wantsPocket && wary && b.Spot != Corner && b.Spot != Machine) { Go(b, Corner, ToCorner, now); continue; }
                if (b.Spot != Machine && !(wantsPocket && b.Spot == Corner)) Go(b, Machine, b.Spot == Corner ? CornerToMachine : VaultToMachine, now);
                else if (b.Spot == Corner && !wantsPocket) Go(b, Machine, CornerToMachine, now);
            }
            for (int i = 0; i < x.N; i++)
            {
                var s = x.Sense[i];
                var b = bodies[i];
                s.InRoom = true;
                s.VaultOpen = open;
                s.Carrying = b.Target < 0 || b.Spot != Vault ? carry[i] : -1;
                if (b.Target == Vault && carry[i] >= 0) s.Carrying = -1;
                s.AtMachine = b.At(Machine, now);
                s.Watched = false;
                s.OnCamera = !b.At(Corner, now);
                s.RoommateCarrying = s.RoommateAtVault = false;
                foreach (int o in views[i].Task.Group)
                {
                    if (o == i) continue;
                    if (carry[o] >= 0 && !bodies[o].At(Machine, now)) s.RoommateCarrying = true;
                    if (bodies[o].Spot == Vault || bodies[o].Target == Vault) s.RoommateAtVault = true;
                }
            }
        }

        public void Acted(Ctx x, int player, LineAction a, LineView before, double now)
        {
            if (a.Verb != LineVerb.Count || a.A != LineCount.Pocket) return;
            foreach (int o in before.Task.Group)
            {
                if (o == player || x.Rng.NextDouble() >= x.P.PSee) continue;
                bool monitor = x.Rng.NextDouble() < 0.2;
                if (x.Engine.ReportSeen(o, player, monitor ? LineWitness.Monitor : LineWitness.Direct, now)) x.Stats.PocketsSeen++;
            }
        }

        public double Due(double now) { return bodies == null || double.IsNaN(key) ? double.PositiveInfinity : Math.Min(DueOf(bodies, now), openAt > now ? openAt : double.PositiveInfinity); }
    }

    /// <summary>Nöbet Panosu's hall: a body that wants the board walks there (2-4 s) and stays while it wants it; an Honest
    /// guard stands near; every colleague sees an erase with pSee; an erased player notices with pNotice (else it stays away).</summary>
    private sealed class BoardModel : IRoomModel
    {
        const int Hall = 0, Board = 1;
        Body[] bodies;
        bool[] blind;
        double key = double.NaN;

        public void Step(Ctx x, LineView v0, double now)
        {
            if (v0.Phase != LinePhase.TaskPlay || v0.Task == null || v0.Task.Board == null) { key = double.NaN; return; }
            if (key != v0.PhaseStartTime)
            {
                key = v0.PhaseStartTime;
                bodies = new Body[x.N];
                blind = new bool[x.N];
                for (int i = 0; i < x.N; i++) { bodies[i] = new Body { Spot = Hall }; x.Sense[i] = new LineRoomSense { InRoom = true }; }
            }
            for (int i = 0; i < x.N; i++)
            {
                var b = bodies[i];
                Move(b, now);
                bool wants = x.Bots[i].BoardWantsBoard && !blind[i];
                if (wants) Go(b, Board, 2.0 + 2.0 * x.Rng.NextDouble(), now);
                else if (b.Target < 0 && b.Spot == Board && x.Bots[i].RoomAct == LineBot.ActNone) Go(b, Hall, 1.0, now);
                Move(b, now);
                var s = x.Sense[i];
                s.InRoom = true;
                s.AtBoard = b.At(Board, now);
                s.Watched = false;
            }
        }

        public void Acted(Ctx x, int player, LineAction a, LineView before, double now)
        {
            if (a.Verb != LineVerb.Board || a.A != LineBoard.Erase) return;
            for (int o = 0; o < x.N; o++)
            {
                if (o == player || x.Rng.NextDouble() >= x.P.PSee) continue;
                x.Engine.ReportSeen(o, player, LineWitness.Direct, now);
            }
            if (a.Target >= 0 && a.Target < x.N && x.Rng.NextDouble() >= x.P.PNotice) blind[a.Target] = true;
        }

        public double Due(double now) { return bodies == null || double.IsNaN(key) ? double.PositiveInfinity : DueOf(bodies, now); }
    }

    /// <summary>"Elektrik Kesildi" (docs/V6_SHARED_ROOMS.md §15): the hall's blackout during Nöbet Panosu. A bot that goes for
    /// the makas (<see cref="LineBot.GoalMakas"/>) reaches its glint after a reaction (Greedy quick) and a walk; the holder
    /// reaches the colleague it hunts (<see cref="LineBot.BlackoutHuntTarget"/>) 1.5-5 s after choosing it (voices give people
    /// away in the dark). A snip is heard by the victim and by everybody else with <see cref="PHear"/>; the victim felt who stood
    /// next to it (the holder always, anybody else with <see cref="PNearSnip"/>); when the lights are back the victim's
    /// neighbours are the holder with <see cref="PHolderNear"/> (it may have walked off) and anybody else with
    /// <see cref="POtherNear"/>. The host's rule (HostRooms.Blackout.cs): the victim suspects who stood near it at the snip, every
    /// other listener who stands near the victim when the lights come back (<see cref="LineRoomFact.SnipNear"/>).</summary>
    private sealed class BlackoutModel : IRoomModel
    {
        internal const double Speed = 1.6, PNearSnip = 0.2, PHolderNear = 0.35, POtherNear = 0.15, PHear = 0.6, Poll = 0.25;
        double key = double.NaN, end, watchFrom = double.NaN, watchUntil = double.NaN, boardKey = double.NaN;
        double[] dist, reaction, arrive, reachAt;
        int[] reachTarget;
        bool reported;
        readonly List<(int Holder, int Victim, bool[] NearSnip, bool[] NearLights, bool[] Heard)> snips = new List<(int, int, bool[], bool[], bool[])>();

        public void Step(Ctx x, LineView v0, double now)
        {
            bool board = v0.Phase == LinePhase.TaskPlay && v0.Task != null && v0.Task.Board != null;
            var bo = board ? v0.Task.Board.Blackout : null;
            // like the host's frames: the sim looks every Poll seconds from the window's earliest start until the lights go out
            if (!board) { boardKey = watchFrom = watchUntil = double.NaN; }
            else if (boardKey != v0.PhaseStartTime && x.Config.BlackoutChance > 0)
            {
                boardKey = v0.PhaseStartTime;
                double play = Math.Max(0, v0.PhaseEndTime - v0.PhaseStartTime);
                watchFrom = v0.PhaseStartTime + Math.Max(0f, x.Config.BlackoutStartMin) * play;
                watchUntil = v0.Task.Board.LockAt;
            }
            if (bo == null) { key = double.NaN; return; }
            watchUntil = double.NaN;
            if (key != bo.Start)
            {
                key = bo.Start;
                end = bo.End;
                reported = false;
                snips.Clear();
                dist = new double[x.N]; reaction = new double[x.N]; arrive = new double[x.N]; reachAt = new double[x.N]; reachTarget = new int[x.N];
                for (int i = 0; i < x.N; i++)
                {
                    dist[i] = 2.0 + 8.0 * x.Rng.NextDouble();
                    reaction[i] = x.Policy[i] == LineBotPolicy.Greedy ? 0.3 + 0.5 * x.Rng.NextDouble() : 0.8 + 1.2 * x.Rng.NextDouble();
                    arrive[i] = double.NaN;
                    reachTarget[i] = -1;
                }
            }
            bool dark = now >= bo.Start && now < bo.End && !bo.Over;
            for (int i = 0; i < x.N; i++)
            {
                var s = x.Sense[i];
                s.AtMakas = false;
                s.Reach = 0;
                s.HeardSnip = false;
                if (!dark) continue;
                var bot = x.Bots[i];
                if (bot.BlackoutGoal == LineBot.GoalMakas)
                {
                    if (double.IsNaN(arrive[i])) arrive[i] = now + reaction[i] + dist[i] / Speed;
                    s.AtMakas = !bo.Taken && now >= arrive[i] - 1e-9;
                }
                if (bot.BlackoutGoal == LineBot.GoalHunt)
                {
                    int t = bot.BlackoutHuntTarget;
                    if (reachTarget[i] != t) { reachTarget[i] = t; reachAt[i] = now + 1.5 + 3.5 * x.Rng.NextDouble(); }
                    if (t >= 0 && now >= reachAt[i] - 1e-9) s.Reach |= 1 << t;
                }
                foreach (var sn in snips) if (sn.Heard[i]) s.HeardSnip = true;
            }
            // the lights are back: the victim suspects who stood next to it, every other listener who stands near the victim now
            if (bo.Over && !reported)
            {
                reported = true;
                foreach (var sn in snips)
                    for (int o = 0; o < x.N; o++)
                    {
                        if (o == sn.Holder || !sn.Heard[o]) continue;
                        var near = o == sn.Victim ? sn.NearSnip : sn.NearLights;
                        for (int q = 0; q < x.N; q++) if (q != o && near[q]) x.Engine.ReportRoom(o, LineRoomFact.SnipNear, q, now);
                    }
            }
        }

        public void Acted(Ctx x, int player, LineAction a, LineView before, double now)
        {
            if (a.Verb != LineVerb.Blackout || a.A != LineBlackout.Snip || dist == null) return;
            var nearSnip = new bool[x.N];
            var nearLights = new bool[x.N];
            var heard = new bool[x.N];
            for (int i = 0; i < x.N; i++)
            {
                if (i == a.Target) { heard[i] = true; continue; }
                nearSnip[i] = i == player || x.Rng.NextDouble() < PNearSnip;
                nearLights[i] = x.Rng.NextDouble() < (i == player ? PHolderNear : POtherNear);
                heard[i] = i != player && x.Rng.NextDouble() < PHear;
            }
            snips.Add((player, a.Target, nearSnip, nearLights, heard));
        }

        public double Due(double now)
        {
            if (!double.IsNaN(watchUntil) && now < watchUntil) return Math.Min(watchUntil, Math.Max(watchFrom, now + Poll));
            if (double.IsNaN(key) || dist == null) return double.PositiveInfinity;
            double due = end > now ? end : double.PositiveInfinity;
            for (int i = 0; i < arrive.Length; i++)
            {
                if (!double.IsNaN(arrive[i]) && arrive[i] > now) due = Math.Min(due, arrive[i]);
                if (reachTarget[i] >= 0 && reachAt[i] > now) due = Math.Min(due, reachAt[i]);
            }
            return due;
        }
    }
}
