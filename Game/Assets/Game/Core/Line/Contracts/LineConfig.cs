using System;
using System.Collections.Generic;

namespace BirimizKovulacak.Core
{
    /// <summary>Phase lengths in seconds (docs/V5_ENGINE_SPEC.md §3). <see cref="Scale"/> multiplies all of them (tests, bots).</summary>
    [Serializable]
    public sealed class LineDurations
    {
        public float Intro = 20f;
        public float TaskPlay = 60f;
        public float TaskReveal = 8f;
        public float Break = 30f;
        public float MeetingDossier = 15f;
        public float MeetingDiscussion = 50f;
        public float MeetingVote = 20f;
        public float MeetingVerdict = 6f;
        public float CrisisCalls = 75f;
        public float CrisisVote = 20f;
        public float CrisisVerdict = 8f;
        public float FinalDiscussion = 40f;
        /// <summary>Per candidate.</summary>
        public float FinalDefense = 15f;
        public float FinalVote = 25f;
        /// <summary>The single revote after a tie.</summary>
        public float FinalRevote = 15f;
        public float FinalVerdict = 10f;
        public float Results = 45f;
        /// <summary>Calls ring this long before they count as missed.</summary>
        public float Ring = 12f;
        /// <summary>Shared rooms (docs/V6_SHARED_ROOMS.md): the play of Kasa Sayımı (the vault room) and of Nöbet Panosu (the
        /// hall) instead of <see cref="TaskPlay"/>; never shorter than <see cref="LineConfig.RoomCountMinPlay"/> /
        /// <see cref="LineConfig.RoomBoardMinPlay"/> whatever the scale (people need the time to walk and carry).</summary>
        public float RoomCount = 90f;
        public float RoomBoard = 75f;
        /// <summary>Shared rooms: the play of Müşteri Teklifi (the client room); never shorter than
        /// <see cref="LineConfig.RoomOfferMinPlay"/>.</summary>
        public float RoomOffer = 90f;

        public void Scale(float s)
        {
            if (s <= 0f || Math.Abs(s - 1f) < 0.0001f) return;
            Intro *= s; TaskPlay *= s; TaskReveal *= s; Break *= s;
            MeetingDossier *= s; MeetingDiscussion *= s; MeetingVote *= s; MeetingVerdict *= s;
            CrisisCalls *= s; CrisisVote *= s; CrisisVerdict *= s;
            FinalDiscussion *= s; FinalDefense *= s; FinalVote *= s; FinalRevote *= s; FinalVerdict *= s;
            Results *= s; Ring *= s; RoomCount *= s; RoomBoard *= s; RoomOffer *= s;
        }

        /// <summary>The lobby's talk-time option (<see cref="LineTalkTime"/>): only the phases people talk in.</summary>
        public void ScaleTalk(float s)
        {
            if (s <= 0f || Math.Abs(s - 1f) < 0.0001f) return;
            MeetingDiscussion *= s; CrisisCalls *= s; FinalDiscussion *= s; FinalDefense *= s;
        }
    }

    /// <summary>
    /// The one-shot punishments "Dosya" replaced (v5.0 .. v5.2), with their numbers: one investigation per player in
    /// meeting 1, a whistle in the break after Petty Cash, and v5.0's meeting 2 vote. A config that carries this object
    /// (<see cref="LineConfig.Legacy"/>) plays those rules instead of the files; the defaults are the v5.2 values and the
    /// comments name the v5.0 ones. For LineSim --rules old and the tests of the old rules: the game's screens only know
    /// the files.
    /// </summary>
    [Serializable]
    public sealed class LineLegacyRules
    {
        /// <summary>Only a Client Bonus sharer may investigate, and only a group-mate who took: no false investigations
        /// (v5.0: false: any group-mate; investigating a sharer blamed the investigator).</summary>
        public bool InvestigationSharerOnly = true;
        /// <summary>Prim the investigator pays (v5.0: 4).</summary>
        public int InvestigationCost = 0;
        /// <summary>Prim a guilty target pays the investigator (v5.0: 3).</summary>
        public int InvestigationRefund = 0;
        /// <summary>Suç of an investigator whose target shared (only without <see cref="InvestigationSharerOnly"/>).</summary>
        public int InvestigationFalseBlame = 3;
        /// <summary>Prim the (first) whistler earns (v5.0: 2).</summary>
        public int CashWhistleReward = 0;
        /// <summary>A whistled thief keeps the stolen prim (v5.0: false: it was taken back and left the game).</summary>
        public bool CashWhistledKeeps = true;
        /// <summary>Meeting 2 holds a suç vote for the unstaffed shift (v5.0: true; needs
        /// <see cref="LineConfig.ShiftMeeting"/>). Without it meeting 2 is the dossier and the discussion only.</summary>
        public bool ShiftFailVote = false;
    }

    /// <summary>
    /// Every v5 tunable (docs/V5_ENGINE_SPEC.md, numbers from docs/V5_DESIGN.md §12).
    /// prim = money = score; suç = public blame. The defaults are the v5.3 rules (2026-11-24: "Dosya" and "Haftanın
    /// gündemi") on top of v5.2 (prim declarations, no meeting 2) and v5.1 (2026-11-15); the comments name the v5.0 value
    /// of every number that changed, so a config can still play the old rules (LineSim --rules old; the one-shot
    /// punishments live in <see cref="Legacy"/>).
    /// </summary>
    [Serializable]
    public sealed class LineConfig
    {
        /// <summary>Schema version of this class (6: Yaramazlıklar added the prank numbers; 7: the v5.1 rules: free
        /// sharer-only investigation, the whistled thief keeps the cash, shift cleaning and the failed shift's automatic suç,
        /// candidates need suç; 8: v5.2: ShiftMeeting, the prim declarations, the talk-time factors; 9: v5.3: the stakes
        /// levels, the file switches, <see cref="Legacy"/> instead of the investigation / whistle numbers; 10: the shared
        /// rooms' Kasa Sayımı numbers and the room sight; 11: shared rooms v2: the vault room's bundles and counting
        /// machine, the monitor, Nöbet Panosu's erase and lock, the room task lengths and their floors; 12: shared rooms v3:
        /// Müşteri Teklifi's budgets, commission, file, patience, coffee, price board, holds, ranges and play; 13: "Elektrik
        /// Kesildi": the hall's blackout, the makas and its snips). Config files of another version are ignored.</summary>
        public const int CurrentVersion = 13;
        public int ConfigVersion = CurrentVersion;
        public LineDurations Durations = new LineDurations();
        /// <summary>When every connected player has submitted, TaskPlay ends this many seconds later.</summary>
        public float EarlyFinishSeconds = 3f;
        /// <summary>Seeded shuffles tried to avoid repeating a task-1 pair in task 2.</summary>
        public int PairingTries = 200;
        /// <summary>Fewer than two connected players for this long ⇒ Abandoned.</summary>
        public float AbandonSeconds = 60f;

        // ---- prim
        public int StartPrim = 6;
        // The task amounts below are the normal level. With StakesScheme = Permutation (the default) the engine writes
        // the match's level into them when it starts (ILineEngine.Config returns the match's actual numbers): the both
        // share / nobody takes amounts, the sole taker's amounts, CashTake and ShiftSkipPay.
        // Client Bonus, pair
        /// <summary>Both share (v5.0: 2).</summary>
        public int BonusPairShare = 3;
        public int BonusPairTaker = 5;
        public int BonusPairSharer = 0;
        public int BonusPairBothTake = 1;
        // Client Bonus, trio
        /// <summary>Nobody takes (v5.0: 2).</summary>
        public int BonusTrioNone = 3;
        public int BonusTrioTaker = 5;
        public int BonusTrioOthers = 0;
        public int BonusTrioMany = 1;
        // Petty Cash
        public int CashTake = 3;
        public int CashCaughtBlame = 2;
        /// <summary>Suç of a sole thief when a witness opens the file on them (legacy rules: the whistle).</summary>
        public int CashWhistleBlame = 3;
        // Weekend Shift
        /// <summary>Prim of each skipper when the shift is staffed (volunteers ≥ needed).</summary>
        public int ShiftSkipPay = 2;
        /// <summary>Prim of each skipper when the shift is not staffed (v5.0: 2, like <see cref="ShiftSkipPay"/>).</summary>
        public int ShiftFailSkipPay = 0;
        /// <summary>Suç every skipper of an unstaffed shift gets (v5.0: 0): at the shift's reveal (v5.2), or when meeting 2
        /// opens with <see cref="ShiftMeeting"/>.</summary>
        public int ShiftFailSkipBlame = 2;
        /// <summary>An unstaffed shift is followed by meeting 2 (v5.0 and v5.1: true). v5.2: false, the match goes from the
        /// shift's reveal straight to the crisis calls and every consequence of the shift lands at the reveal.</summary>
        public bool ShiftMeeting = false;
        /// <summary>Suç removed from every volunteer (never below 0) when the shift resolves, staffed or not (v5.0: 0).</summary>
        public int ShiftVolunteerClean = 1;

        // ---- "Dosya" (v5.3): each Client Bonus sharer holds a file on each group-mate who took, each Petty Cash witness
        // one on the sole thief; a file is opened (the target's suç, at once and publicly; the other files on the same
        // offence become void) or shredded from the task's reveal until the crisis calls end, then it expires
        /// <summary>Suç of a Client Bonus taker when a sharer opens the file on them (legacy rules: a guilty
        /// investigation; v5.0: 3). The Petty Cash file's price is <see cref="CashWhistleBlame"/>.</summary>
        public int InvestigationGuiltyBlame = 4;
        /// <summary>Everyone sees how many files are still held ("Açılmamış dosya: N") and gets an anonymous notice when
        /// one is shredded or expires. False: only the opened files are public.</summary>
        public bool FilePublicCount = true;
        /// <summary>Guard, off by default: an offence somebody still holds a file on is not voted on in the meeting
        /// (only offences nobody can open any more: two takers, a shredded file). False: every offence that is not
        /// resolved when the vote starts makes its task vote-able.</summary>
        public bool FileHeldBlocksVote = false;
        /// <summary>The one-shot investigation / whistle rules instead of the files (null = v5.3, the files).</summary>
        public LineLegacyRules Legacy;

        // ---- "Haftanın gündemi" (v5.3): the stakes of the three tasks change per match; the suç prices never do
        /// <summary><see cref="LineStakes.Permutation"/> (default): a seeded draw gives one task the small level, one
        /// the normal and one the big. <see cref="LineStakes.Fixed"/>: every task plays at the amounts above (the old
        /// statistics).</summary>
        public int StakesScheme = LineStakes.Permutation;
        /// <summary>The Client Bonus pot per level: both share (trio: nobody takes) = pot / 2 each; a sole taker gets
        /// pot − <see cref="StakeTakerCut"/> and the others 0; two or more takers keep the both-take amounts above.</summary>
        public int StakeBonusSmall = 4;
        public int StakeBonusNormal = 6;
        public int StakeBonusBig = 8;
        public int StakeTakerCut = 1;
        /// <summary>The Petty Cash box per level.</summary>
        public int StakeCashSmall = 2;
        public int StakeCashNormal = 3;
        public int StakeCashBig = 5;
        /// <summary>A skipper's pay per level when the Weekend Shift is staffed.</summary>
        public int StakeSkipSmall = 1;
        public int StakeSkipNormal = 2;
        public int StakeSkipBig = 3;

        // ---- shared rooms (docs/V6_SHARED_ROOMS.md; LineSetup.SharedRooms): "Kasa Sayımı" replaces Petty Cash in slot 2,
        // "Nöbet Panosu" plays Weekend Shift on the hall's board
        /// <summary>Bundles ("deste") in a pair room's vault per level of the cash slot; a trio room has half as many again.
        /// One pocketed bill = <see cref="CountPocketPay"/> prim.</summary>
        public int CountBillsSmall = 5;
        public int CountBillsNormal = 7;
        public int CountBillsBig = 9;
        /// <summary>Prim of every member of a room whose every bundle went through the counting machine before the timer.</summary>
        public int CountBonus = 2;
        /// <summary>Prim of one pocketed bill (private, paid at the reveal).</summary>
        public int CountPocketPay = 1;
        /// <summary>Bills one player may pocket in the match.</summary>
        public int CountPocketMax = 3;
        /// <summary>Bills that may be slipped out of one bundle (by anyone).</summary>
        public int CountPocketPerBundle = 1;
        /// <summary>Seconds R is held on a carried bundle to pocket a bill (the hand-to-hip animation others can see).</summary>
        public float CountPocketHold = 1.5f;
        /// <summary>Seconds the counting machine needs for one bundle (one at a time, in the order they were fed).</summary>
        public float CountMachineSeconds = 2f;
        /// <summary>Bundles the machine holds at once (the one being counted and the ones waiting in its feed tray).</summary>
        public int CountMachineQueue = 3;
        /// <summary>Who saw what: the target is within the observer's view cone of this half-angle (degrees) ...</summary>
        public float RoomSightHalfAngle = 35f;
        /// <summary>... closer than this (m), with no wall in between.</summary>
        public float RoomSightRange = 12f;
        /// <summary>The safe camera's monitor: an observer this close to the screen (m), the screen in their view cone and
        /// unobstructed, sees what the camera sees (the host's test).</summary>
        public float RoomMonitorRange = 4f;
        /// <summary>The room tasks' shortest play (s) whatever <see cref="LineDurations.Scale"/> did (automated runs).</summary>
        public float RoomCountMinPlay = 60f;
        public float RoomBoardMinPlay = 50f;
        /// <summary>Nöbet Panosu: names one player may erase in the match (held R on a colleague's name).</summary>
        public int ShiftEraseMax = 1;
        /// <summary>Nöbet Panosu: suç of an erase file when its witness opens it.</summary>
        public int ShiftEraseBlame = 3;
        /// <summary>Nöbet Panosu: the last seconds of the play in which the board is collected (no writing or erasing).</summary>
        public float BoardLockSeconds = 5f;
        /// <summary>Nöbet Panosu: seconds E is held to write / wipe my name, R to erase a colleague's.</summary>
        public float BoardWriteHold = 1f;
        public float BoardEraseHold = 2f;
        /// <summary>Müşteri Teklifi (task 1 with the shared rooms): the client's per-person budget, drawn uniformly per room
        /// from the range of the bonus slot's level ("Haftanın gündemi").</summary>
        public int OfferBudgetSmallMin = 2;
        public int OfferBudgetSmallMax = 4;
        public int OfferBudgetNormalMin = 2;
        public int OfferBudgetNormalMax = 5;
        public int OfferBudgetBigMin = 3;
        public int OfferBudgetBigMax = 6;
        /// <summary>The commission asks for a price at least this far below the budget (T = b − gap); it is offered only when
        /// T is still in the week's range.</summary>
        public int OfferGap = 2;
        /// <summary>Prim of a paid commission (private).</summary>
        public int OfferCommission = 4;
        /// <summary>Suç of the client's-records file a Satışçı holds on a paid Analist, when opened.</summary>
        public int OfferFileBlame = 4;
        /// <summary>The client loses one budget point per this many seconds with no Satışçı near (after
        /// <see cref="OfferPatienceGrace"/> seconds at the start; the budget never drops below 1).</summary>
        public float OfferPatienceSeconds = 6f;
        public float OfferPatienceGrace = 5f;
        /// <summary>Budget points of the coffee on the client's desk (once per room).</summary>
        public int OfferCoffee = 1;
        /// <summary>The price board's highest price (and the highest claim).</summary>
        public int OfferPriceMax = 9;
        /// <summary>Seconds E is held at the terminal to log in, R to accept the commission.</summary>
        public float OfferLoginHold = 2f;
        public float OfferAcceptHold = 1.5f;
        /// <summary>The host's tests: a Satışçı this close to the client (m) keeps it patient; a reader this close to the
        /// terminal's screen (m), in their view cone and unobstructed, reads the open file.</summary>
        public float OfferNearRange = 3f;
        public float OfferScreenRange = 4f;
        /// <summary>Müşteri Teklifi's shortest play (s) whatever <see cref="LineDurations.Scale"/> did (automated runs).</summary>
        public float RoomOfferMinPlay = 60f;
        /// <summary>"Elektrik Kesildi" (shared rooms, Nöbet Panosu in the hall): the chance that the hall's lights go out once
        /// during the board's play (1 on this branch for testing; the plan is a pool of hall events, one drawn per match).</summary>
        public float BlackoutChance = 1f;
        /// <summary>Seconds of darkness (not scaled by <see cref="LineDurations.Scale"/>: the board's play has its own floor,
        /// <see cref="RoomBoardMinPlay"/>); a window that does not fit is shortened, down to <see cref="BlackoutMinSeconds"/>
        /// (else no blackout).</summary>
        public float BlackoutSeconds = 20f;
        public float BlackoutMinSeconds = 8f;
        /// <summary>The lights go out at a seeded moment between these shares of the board's play ...</summary>
        public float BlackoutStartMin = 0.3f;
        public float BlackoutStartMax = 0.6f;
        /// <summary>... and come back at least this many seconds before the board locks.</summary>
        public float BlackoutLockMargin = 10f;
        /// <summary>The makas: prim one snip cuts from its victim (never below 0; the holder gains what was cut), snips per
        /// blackout (each on a different colleague).</summary>
        public int SnipAmount = 2;
        public int SnipMax = 2;
        /// <summary>Seconds R is held on a colleague to snip; the host's reach (m) from the holder to the victim.</summary>
        public float SnipHold = 0.8f;
        public float SnipRange = 1.5f;
        /// <summary>The host's sight tests in the dark (m; the view cone stays <see cref="RoomSightHalfAngle"/>).</summary>
        public float BlackoutSightRange = 2.5f;

        // ---- meetings, crisis, final
        public int BlamePerVote = 1;
        public int CrisisBlame = 4;
        /// <summary>Suç a player needs to be a final candidate (v5.0: 0). Fewer qualify than the candidate count: those;
        /// the firings never exceed the candidates; nobody qualifies: nobody is fired.</summary>
        public int CandidateMinBlame = 1;
        /// <summary>Final candidates for 3, 4, 5, 6 players (ties with the last candidate are added).</summary>
        public List<int> CandidatesByPlayers = new List<int> { 2, 2, 3, 3 };
        /// <summary>Firings for 3, 4, 5, 6 players.</summary>
        public List<int> FiringsByPlayers = new List<int> { 1, 1, 2, 2 };
        /// <summary>Prim declarations ("prim beyanı", v5.2): every final candidate may state once how much prim they have
        /// (they may lie); sealed until all are revealed together; stamped against the desk when a candidate is fired.
        /// No effect on prim, suç or votes (v5.1: false).</summary>
        public bool DeclarationsEnabled = true;
        /// <summary>Declaring stays open this long into the final discussion (it opens when the crisis verdict starts);
        /// the declarations are revealed then at the latest.</summary>
        public float DeclareSeconds = 12f;
        /// <summary>Highest amount a candidate may declare.</summary>
        public int DeclareMax = 99;

        // ---- lobby option "Konuşma süresi" (LineSetup.TalkTime): factors on the talking phases
        public float TalkTimeShort = 0.7f;
        public float TalkTimeLong = 1.5f;

        // ---- transfers
        public int TransferMax = 10;
        public float TransferMinInterval = 1f;

        // ---- recorder and leaks
        public bool RecordingsEnabled = true;
        public int RecorderUses = 1;
        public float LeakSeconds = 7f;
        /// <summary>A leak plays no earlier than this long after it was requested.</summary>
        public float LeakDelay = 0.5f;

        // ---- messages
        public int TextMaxChars = 200;
        public int MeetingChatMaxChars = 160;
        public float MessageMinInterval = 1.5f;
        /// <summary>Private texts per segment (tasks + meeting; reset when the meeting index changes).</summary>
        public int TextsPerSegment = 60;
        /// <summary>Public chat lines per segment (reset when the meeting index changes).</summary>
        public int MeetingChatPerSegment = 30;
        /// <summary>Messages the engine keeps per recipient (oldest dropped first).</summary>
        public int MessagesKeptPerPlayer = 200;

        // ---- Yaramazlıklar: meeting room pranks and the manager's patience (docs/V5_YARAMAZLIKLAR.md)
        public bool PranksEnabled = true;
        /// <summary>A prank that brings the patience to this or above is a tutanak (+<see cref="TutanakBlame"/> suç) and resets it to 0.</summary>
        public int PatienceCapacity = 6;
        /// <summary>Patience costs are multiplied during the final defence ("Arkadaşınız konuşuyor!"); flattering is not.</summary>
        public int DefencePatienceMultiplier = 2;
        public int TutanakBlame = 1;
        public int CoffeeCost = 2;
        public int CoffeePatience = 3;
        public int CoffeePerSession = 1;
        public int PlaneCost = 1;
        public int PlanePatience = 2;
        public int PlanePerSession = 1;
        public int PlaneNoteMaxChars = 60;
        public int PostItCost = 1;
        public int PostItPatience = 2;
        public int PostItPerSession = 1;
        /// <summary>Phone ring: the patience is charged to the target (who also gets the tutanak).</summary>
        public int PhoneRingCost = 2;
        public int PhoneRingPatience = 3;
        public int PhoneRingPerSession = 1;
        public int SlurpPatience = 1;
        public float SlurpCooldown = 10f;
        public int StandUpPatience = 1;
        public float StandUpCooldown = 10f;
        public int FlatterCost = 1;
        /// <summary>Flattering lowers the patience by this much (never below 0).</summary>
        public int FlatterRelief = 2;
        public int FlatterPerSession = 1;
        public float CakeCooldown = 3f;
        /// <summary>Cakes per player (Results only).</summary>
        public int CakeMax = 5;

        /// <summary>Prim a prank burns (0 = free).</summary>
        public int PrankCost(PrankKind k)
        {
            switch (k)
            {
                case PrankKind.Coffee: return CoffeeCost;
                case PrankKind.Plane: return PlaneCost;
                case PrankKind.PostIt: return PostItCost;
                case PrankKind.PhoneRing: return PhoneRingCost;
                case PrankKind.Flatter: return FlatterCost;
                default: return 0;
            }
        }

        /// <summary>Patience a prank costs outside the defence (Flatter: 0, see <see cref="FlatterRelief"/>; Cake: 0).</summary>
        public int PrankPatience(PrankKind k)
        {
            switch (k)
            {
                case PrankKind.Coffee: return CoffeePatience;
                case PrankKind.Plane: return PlanePatience;
                case PrankKind.PostIt: return PostItPatience;
                case PrankKind.PhoneRing: return PhoneRingPatience;
                case PrankKind.Slurp: return SlurpPatience;
                case PrankKind.StandUp: return StandUpPatience;
                default: return 0;
            }
        }

        /// <summary>Uses per session (0 = no limit; Cake: <see cref="CakeMax"/> per match instead).</summary>
        public int PrankPerSession(PrankKind k)
        {
            switch (k)
            {
                case PrankKind.Coffee: return CoffeePerSession;
                case PrankKind.Plane: return PlanePerSession;
                case PrankKind.PostIt: return PostItPerSession;
                case PrankKind.PhoneRing: return PhoneRingPerSession;
                case PrankKind.Flatter: return FlatterPerSession;
                default: return 0;
            }
        }

        /// <summary>Seconds between two uses of the same prank by one player (0 = none).</summary>
        public float PrankCooldown(PrankKind k)
        {
            switch (k)
            {
                case PrankKind.Slurp: return SlurpCooldown;
                case PrankKind.StandUp: return StandUpCooldown;
                case PrankKind.Cake: return CakeCooldown;
                default: return 0f;
            }
        }

        /// <summary>"Dosya" (v5.3) is on: the config carries no <see cref="Legacy"/> rules.</summary>
        public bool FilesOn() { return Legacy == null; }

        /// <summary>The suç a file costs its target when opened (0 for a task without files).</summary>
        public int FileBlame(TaskKind task)
        {
            return task == TaskKind.ClientBonus ? InvestigationGuiltyBlame : LineTasks.IsCash(task) ? CashWhistleBlame : 0;
        }

        /// <summary>The suç of any file the engine creates: <see cref="FileBlame"/>, and in the shared rooms a Weekend Shift
        /// file (Nöbet Panosu: an erase someone saw) costs <see cref="ShiftEraseBlame"/>, a Müşteri Teklifi file (a paid
        /// commission) <see cref="OfferFileBlame"/>.</summary>
        public int AnyFileBlame(TaskKind task)
        {
            return task == TaskKind.WeekendShift ? ShiftEraseBlame : task == TaskKind.ClientOffer ? OfferFileBlame : FileBlame(task);
        }

        /// <summary>Müşteri Teklifi: the client's budget range at a <see cref="LineStakes"/> level (the bonus slot's).</summary>
        public int OfferBudgetMin(int level) { return level == LineStakes.Small ? OfferBudgetSmallMin : level == LineStakes.Big ? OfferBudgetBigMin : OfferBudgetNormalMin; }
        public int OfferBudgetMax(int level) { return level == LineStakes.Small ? OfferBudgetSmallMax : level == LineStakes.Big ? OfferBudgetBigMax : OfferBudgetNormalMax; }

        /// <summary>Kasa Sayımı: the bundles of a pair room at a <see cref="LineStakes"/> level (the cash slot's).</summary>
        public int StakeCount(int level) { return level == LineStakes.Small ? CountBillsSmall : level == LineStakes.Big ? CountBillsBig : CountBillsNormal; }

        /// <summary>The Client Bonus pot of a <see cref="LineStakes"/> level.</summary>
        public int StakeBonus(int level) { return level == LineStakes.Small ? StakeBonusSmall : level == LineStakes.Big ? StakeBonusBig : StakeBonusNormal; }
        /// <summary>The Petty Cash box of a level.</summary>
        public int StakeCash(int level) { return level == LineStakes.Small ? StakeCashSmall : level == LineStakes.Big ? StakeCashBig : StakeCashNormal; }
        /// <summary>The staffed shift's skip pay of a level.</summary>
        public int StakeSkip(int level) { return level == LineStakes.Small ? StakeSkipSmall : level == LineStakes.Big ? StakeSkipBig : StakeSkipNormal; }

        /// <summary>The factor of a <see cref="LineTalkTime"/> level on MeetingDiscussion, CrisisCalls, FinalDiscussion and
        /// FinalDefense (Normal and anything unknown: 1).</summary>
        public float TalkFactor(int level)
        {
            return level == LineTalkTime.Short ? TalkTimeShort : level == LineTalkTime.Long ? TalkTimeLong : 1f;
        }

        public int CandidatesFor(int players) { return ByPlayers(CandidatesByPlayers, players); }
        public int FiringsFor(int players) { return ByPlayers(FiringsByPlayers, players); }
        /// <summary>Weekend Shift volunteers needed: ceil(N / 2).</summary>
        public static int ShiftNeeded(int players) { return (players + 1) / 2; }

        static int ByPlayers(List<int> values, int players)
        {
            int i = players - LineProtocol.MinPlayers;
            return values != null && i >= 0 && i < values.Count ? values[i] : 0;
        }

        public static LineConfig CreateDefault() { return new LineConfig(); }
    }
}
