using System;
using System.Globalization;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Command-line options. Normal players never need any of them; they exist for automated multi-process
    /// verification (bots, autostart, logs, screenshots) and for quick local testing.
    /// </summary>
    public sealed class LaunchArgs
    {
        public bool AutoHost;
        public string AutoJoinAddress;
        public ushort Port = 7777;
        public string Name;
        public bool Bot;
        public int FillBots;
        public bool AutoStart;
        public float DurationScale = 1f;
        public int Seed;
        public int Rematches;
        public int QuitAfterMatches;
        public string LogDir;
        public bool Screenshots;
        public bool Mute;
        public float QuitAfterSeconds;
        public float SimulateDropAt;
        public bool DropRejoin = true;
        public float DropDowntime = 5f;
        public int ExpectPlayers = 4;
        /// <summary>Policy of host-side bot seats and of this process's -bot driver (honest, greedy, mixed; default mixed).</summary>
        public BirimizKovulacak.Core.LineBotPolicy BotPolicy = BirimizKovulacak.Core.LineBotPolicy.Mixed;
        /// <summary>-botpolicy rotate: Honest, Greedy, Mixed by seat (seat % 3); also the default of the lobby's bots.</summary>
        public bool BotPolicyRotate;
        /// <summary>-botpolicy was given (honest / greedy / mixed / rotate).</summary>
        public bool BotPolicyGiven;
        public string VoiceTest;
        /// <summary>-calltest: -bot players call each other, record one call and leak it (LineBotDriver.CallTest).</summary>
        public bool CallTest;
        /// <summary>Playtest facilitator's friend-group code (analytics grouping), e.g. G07.</summary>
        public string PlaytestGroup;
        /// <summary>-talktime short|normal|long: the host's lobby option "Konuşma süresi" (LineTalkTime) at start.</summary>
        public int TalkTime = BirimizKovulacak.Core.LineTalkTime.Normal;
        /// <summary>-office: the v5 office presentation (walkable office, computer, phone, cash box, roster) instead of the
        /// card table (docs/V6_CARD_TABLE.md). Presentation only: the rules engine is the same.</summary>
        public bool Office;

        /// <summary>Card table mode (the default on experiment/card-table): everyone sits at the meeting table for the
        /// whole match and decides with cards; <c>-office</c> brings the office back for comparison.</summary>
        public static bool Table => !Current.Office;

        public static LaunchArgs Current { get; private set; } = new LaunchArgs();

        public static LaunchArgs Parse(string[] args)
        {
            var a = new LaunchArgs();
            for (int i = 0; i < args.Length; i++)
            {
                string k = args[i].ToLowerInvariant();
                string next = i + 1 < args.Length ? args[i + 1] : null;
                switch (k)
                {
                    case "-autohost": a.AutoHost = true; break;
                    case "-autojoin": a.AutoJoinAddress = next ?? "127.0.0.1"; i++; break;
                    case "-port": a.Port = ushort.Parse(next, CultureInfo.InvariantCulture); i++; break;
                    case "-name": a.Name = next; i++; break;
                    case "-bot": a.Bot = true; break;
                    case "-fillbots": a.FillBots = int.Parse(next, CultureInfo.InvariantCulture); i++; break;
                    case "-autostart": a.AutoStart = true; break;
                    case "-durationscale": a.DurationScale = float.Parse(next, CultureInfo.InvariantCulture); i++; break;
                    case "-seed": a.Seed = int.Parse(next, CultureInfo.InvariantCulture); i++; break;
                    case "-rematches": a.Rematches = int.Parse(next, CultureInfo.InvariantCulture); i++; break;
                    case "-quitaftermatches": a.QuitAfterMatches = int.Parse(next, CultureInfo.InvariantCulture); i++; break;
                    case "-quitafterseconds": a.QuitAfterSeconds = float.Parse(next, CultureInfo.InvariantCulture); i++; break;
                    case "-logdir": a.LogDir = next; i++; break;
                    case "-screenshots": a.Screenshots = true; break;
                    case "-mute": a.Mute = true; break;
                    case "-simulatedrop": a.SimulateDropAt = float.Parse(next, CultureInfo.InvariantCulture); i++; break;
                    case "-droprejoin": a.DropRejoin = next != "0"; i++; break;
                    case "-dropdowntime": a.DropDowntime = float.Parse(next, CultureInfo.InvariantCulture); i++; break;
                    case "-expectplayers": a.ExpectPlayers = int.Parse(next, CultureInfo.InvariantCulture); i++; break;
                    case "-botpolicy":
                        a.BotPolicyGiven = true;
                        a.BotPolicyRotate = (next ?? "").ToLowerInvariant() == "rotate";
                        a.BotPolicy = ParsePolicy(next);
                        i++;
                        break;
                    case "-playtestgroup": a.PlaytestGroup = next; i++; break;
                    case "-calltest": a.CallTest = true; break;
                    case "-office": a.Office = true; break;
                    case "-talktime":
                        a.TalkTime = (next ?? "").ToLowerInvariant() == "short" ? BirimizKovulacak.Core.LineTalkTime.Short
                            : (next ?? "").ToLowerInvariant() == "long" ? BirimizKovulacak.Core.LineTalkTime.Long : BirimizKovulacak.Core.LineTalkTime.Normal;
                        i++;
                        break;
                    case "-voicetest":
                        if (next != null && !next.StartsWith("-")) { a.VoiceTest = next; i++; }
                        else a.VoiceTest = "sine";
                        break;
                }
            }
            return a;
        }

        static BirimizKovulacak.Core.LineBotPolicy ParsePolicy(string s)
        {
            switch ((s ?? "").ToLowerInvariant())
            {
                case "honest": return BirimizKovulacak.Core.LineBotPolicy.Honest;
                case "greedy": return BirimizKovulacak.Core.LineBotPolicy.Greedy;
                default: return BirimizKovulacak.Core.LineBotPolicy.Mixed;
            }
        }

        /// <summary>
        /// The policy of a bot seat. v5 bot talk: the lobby's bots (host side) rotate Honest / Greedy / Mixed by seat unless
        /// -botpolicy says otherwise, so a solo test meets all three; an automated -bot process keeps -botpolicy (default mixed).
        /// </summary>
        public BirimizKovulacak.Core.LineBotPolicy PolicyFor(int slot, bool lobbyBot)
        {
            if (BotPolicyRotate || (lobbyBot && !BotPolicyGiven)) return (BirimizKovulacak.Core.LineBotPolicy)(((slot % 3) + 3) % 3);
            return BotPolicy;
        }

        public static void Initialize()
        {
            try { Current = Parse(Environment.GetCommandLineArgs()); }
            catch (Exception e) { UnityEngine.Debug.LogWarning("Bad launch args: " + e.Message); Current = new LaunchArgs(); }
        }
    }
}
