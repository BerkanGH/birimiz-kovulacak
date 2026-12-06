using System.Collections.Generic;
using BirimizKovulacak.Core;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Card table sentences ("v5.table.*", docs/V6_CARD_TABLE.md): the "Şimdi: …" line of the phases that used to be played
    /// in the office (intro, tasks, breaks, crisis calls), the rule line and the number of each card in the hand, and the
    /// table variants of the meeting lines that pointed at the folder for actions that now live in the hand or the people
    /// menu. Names stay in "Label: Name" positions (no Turkish suffixes after a name).
    /// </summary>
    public static class TableText
    {
        static string T(string key) { return PlayText.T(key); }
        static string F(string key, params object[] a) { return PlayText.F(key, a); }
        static string Key(UnityEngine.InputSystem.InputAction a) { return OfficeText.Key(a); }

        /// <summary>The table variant of a v5 key when the table is on and the variant exists ("meeting.now.final" ->
        /// "table.meeting.now.final"), else the key itself.</summary>
        public static string Pick(string key)
        {
            return LaunchArgs.Table && Loc.Has("v5.table." + key) ? "table." + key : key;
        }

        /// <summary>What to do now in a calls phase at the table; <paramref name="todo"/> = something is still expected of me.</summary>
        public static string Now(LineClient lc, LineView v, out bool todo)
        {
            todo = false;
            int me = lc.MySlot;
            string e = Key(GameInput.Interact);
            int files = v.Features.FilesOpen ? PlayBlocks.HeldFiles(v, me) : 0;
            var t = v.Task;
            switch (v.Phase)
            {
                case LinePhase.Intro:
                    return F("table.now.intro", e);
                case LinePhase.TaskPlay:
                    if (t == null) return PlayText.Hint(v.Phase);
                    if (!t.Submitted) { todo = true; return T("table.now.play"); }
                    return F("table.now.played", PlayText.Choice(t.Kind, t.MyChoice));
                case LinePhase.TaskReveal:
                case LinePhase.Break:
                    if (files > 0) { todo = true; return F("table.now.files", files); }
                    if (v.Phase == LinePhase.TaskReveal) return T("table.now.reveal");
                    return T(t != null && t.Number == 0 ? "break.next_task" : "break.meeting");
                case LinePhase.CrisisCalls:
                    if (files > 0) { todo = true; return F("table.now.crisis_files", lc.Config.CrisisBlame, files); }
                    return F("table.now.crisis", lc.Config.CrisisBlame, e);
                default:
                    return PlayText.Hint(v.Phase);
            }
        }

        /// <summary>"Bad" face of a choice (red on the table): taking in the pair tasks, skipping the shift.</summary>
        public static bool Bad(TaskKind kind, int choice)
        {
            return kind == TaskKind.WeekendShift ? choice == LineChoice.Skip : choice == LineChoice.Take;
        }

        /// <summary>A choice card's rule line with the match's numbers.</summary>
        public static string ChoiceRule(LineTaskView t, LineConfig c, int choice)
        {
            bool trio = t.Group.Count >= 3;
            switch (t.Kind)
            {
                case TaskKind.ClientBonus:
                    return choice == LineChoice.Share ? F(trio ? "table.card.client_bonus.0.trio" : "table.card.client_bonus.0.rule", trio ? c.BonusTrioNone : c.BonusPairShare)
                        : F("table.card.client_bonus.1.rule", trio ? c.BonusTrioTaker : c.BonusPairTaker, c.InvestigationGuiltyBlame);
                case TaskKind.PettyCash:
                    return choice == LineChoice.Leave ? T("table.card.petty_cash.0.rule") : F("table.card.petty_cash.1.rule", c.CashTake, c.CashCaughtBlame);
                case TaskKind.WeekendShift:
                    return choice == LineChoice.Volunteer ? F("table.card.weekend_shift.1.rule", c.ShiftVolunteerClean)
                        : F("table.card.weekend_shift.0.rule", c.ShiftSkipPay, c.ShiftFailSkipBlame);
                default:
                    return "";
            }
        }

        /// <summary>A choice card's big number: what it pays at best ("+5", "+3") or what it cleans ("−1 suç").</summary>
        public static string ChoiceNumber(LineTaskView t, LineConfig c, int choice)
        {
            bool trio = t.Group.Count >= 3;
            switch (t.Kind)
            {
                case TaskKind.ClientBonus:
                    return F("table.card.prim", choice == LineChoice.Share ? (trio ? c.BonusTrioNone : c.BonusPairShare) : (trio ? c.BonusTrioTaker : c.BonusPairTaker));
                case TaskKind.PettyCash:
                    return choice == LineChoice.Leave ? "0" : F("table.card.prim", c.CashTake);
                case TaskKind.WeekendShift:
                    return choice == LineChoice.Volunteer ? F("table.card.clean", c.ShiftVolunteerClean) : F("table.card.prim", c.ShiftSkipPay);
                default:
                    return "";
            }
        }

        /// <summary>Card art per choice (existing office imagery).</summary>
        public static string ChoiceArt(TaskKind kind, int choice)
        {
            switch (kind)
            {
                case TaskKind.ClientBonus: return choice == LineChoice.Share ? "icons_v3/share" : "icons_v3/take_all";
                case TaskKind.PettyCash: return choice == LineChoice.Leave ? "icons_v3/sticky_check" : "icons/quota";
                case TaskKind.WeekendShift: return choice == LineChoice.Volunteer ? "icons/week_calendar" : "icons_v3/morning";
                default: return "icons/cards";
            }
        }

        /// <summary>The task card's art.</summary>
        public static string TaskArt(TaskKind kind)
        {
            switch (kind)
            {
                case TaskKind.ClientBonus: return "tasks/task_bonus_pool";
                case TaskKind.PettyCash: return "tasks/task_invoice_reconcile";
                case TaskKind.WeekendShift: return "tasks/task_shift_cover";
                default: return "icons/cards";
            }
        }

        /// <summary>The task card's stake: "havuz 6", "bu hafta 5 prim", "tutmayan +1".</summary>
        public static string Stake(LineTaskView t, LineConfig c)
        {
            switch (t.Kind)
            {
                case TaskKind.ClientBonus: return F("table.task.stake.client_bonus", (t.Group.Count >= 3 ? c.BonusTrioNone : c.BonusPairShare) * 2);
                case TaskKind.PettyCash: return F("table.task.stake.petty_cash", c.CashTake);
                case TaskKind.WeekendShift: return F("table.task.stake.weekend_shift", c.ShiftSkipPay);
                default: return "";
            }
        }

        /// <summary>The level label of a task this week ("KÜÇÜK", "ORTA", "BÜYÜK"); null with fixed stakes.</summary>
        public static string Level(LineStakesView s, TaskKind kind)
        {
            if (s == null || s.Scheme != LineStakes.Permutation) return null;
            return T("table.level." + LineStakes.Id(s.Level(kind)));
        }

        /// <summary>My task partners (group minus me), or empty for the everyone task.</summary>
        public static List<int> Partners(LineClient lc, LineView v)
        {
            var list = new List<int>();
            var t = v.Task;
            if (t == null || t.Kind == TaskKind.WeekendShift) return list;
            foreach (int id in t.Group) if (id != lc.MySlot) list.Add(id);
            return list;
        }

        /// <summary>Live status of a colleague from the public line board (offline / on the phone with whom / ringing / free).</summary>
        public static string Status(LineView v, int id, double now, out bool free)
        {
            free = false;
            LinePlayerView pl = null;
            foreach (var x in v.Players) if (x.Id == id) pl = x;
            if (pl == null || !pl.Connected) return T("office.phone.st_offline");
            LineBoardCall call = null;
            foreach (var c in v.LineBoard) if (c.Caller == id || c.Callee == id) call = c;
            if (call != null && call.Status == CallStatus.Connected)
            {
                int other = call.Caller == id ? call.Callee : call.Caller;
                return F("office.phone.st_talking", PlayText.Name(other), UiKit.Clock(System.Math.Max(0, now - call.Start)));
            }
            if (call != null) return T(call.Caller == id ? (call.Callee == v.Me ? "office.phone.st_calling_you" : "office.phone.st_calling") : "office.phone.st_ringing");
            free = true;
            return T(pl.IsBot ? "office.phone.st_bot" : "office.phone.st_free");
        }
    }
}
