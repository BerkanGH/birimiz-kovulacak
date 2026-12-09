using System;
using System.Collections.Generic;

namespace BirimizKovulacak.Core
{
    /// <summary>
    /// "Müşteri Teklifi" (shared rooms, docs/V6_SHARED_ROOMS.md): task slot 1 when <see cref="LineSetup.SharedRooms"/> is on,
    /// instead of Client Bonus. Every group meets a client in a room of its own. Roles are drawn per room: the
    /// <b>Analist</b> (a trio has two) logs in to the client's file at the terminal (<see cref="LineOffer.Login"/>) and so
    /// learns the client's per-person budget b (and, when b − <see cref="LineConfig.OfferGap"/> is still in the week's range,
    /// a private commission: +<see cref="LineConfig.OfferCommission"/> prim if the deal closes at T = b − gap or lower,
    /// <see cref="LineOffer.Accept"/>); the <b>Satışçı</b> sets the per-person price on the price board
    /// (<see cref="LineOffer.Price"/>) and rings the deal bell (<see cref="LineOffer.Bell"/>, once; it needs the printed
    /// contract on the client's desk). An Analist may write a number on the note board (<see cref="LineOffer.Claim"/>,
    /// "Bütçe: N"; any number: it is a claim). While no Satışçı stands near the client, the client loses patience: one budget
    /// point per <see cref="LineConfig.OfferPatienceSeconds"/> away (after a short grace at the start; never below 1); a
    /// coffee on the desk adds <see cref="LineConfig.OfferCoffee"/> once. At the bell: price ≤ the budget then = a deal (every
    /// member gets the price), else the client walks out (0 for everyone); no bell = no deal. A commission is paid when it
    /// was accepted, the deal closed and the price is ≤ T; every Satışçı of that room then holds a file on that Analist
    /// (the client's records; +<see cref="LineConfig.OfferFileBlame"/> suç when opened). What happens in the room that the
    /// engine cannot see (who stands near the client, the coffee and the contract on the desk, who read an open file over
    /// the Analist's shoulder) the host reports (<see cref="ReportRoom"/>; an accept someone saw: <see cref="ReportSeen(int, int, int, double)"/>).
    /// The meeting hears nothing of it: no line, no vote (the commission is private; the file is the only way out).
    /// </summary>
    internal sealed partial class LineEngine
    {
        private sealed class OfferClaim
        {
            internal int By, Value, Lost, Coffee, Truth;
            internal double Time;
        }

        private sealed class OfferRoom
        {
            internal readonly List<int> Members = new List<int>(), Analysts = new List<int>(), Sellers = new List<int>();
            internal int Min, Max, Budget, Threshold = -1;
            internal int Price, PriceBy = -1;
            internal bool Contract, Coffee;
            internal int CoffeeBy = -1;
            /// <summary>Seconds the client was left alone before <see cref="AwayFrom"/> (after the grace); AwayFrom &lt; 0: a
            /// Satışçı stands near the client now.</summary>
            internal double AwayAcc, AwayFrom, GraceEnd;
            internal readonly List<int> Near = new List<int>();
            /// <summary>Budget points lost to patience that Tick has passed (the views and events went out).</summary>
            internal int LostNoted;
            internal bool Rung, Deal;
            internal int RungBy = -1, BellBudget = -1, BellLost = -1;
            internal double RungAt = -1;
            internal readonly List<OfferClaim> Claims = new List<OfferClaim>();
        }

        private sealed class OfferState
        {
            internal readonly List<OfferRoom> Rooms = new List<OfferRoom>();
            internal readonly bool[] LoggedIn = new bool[LineProtocol.MaxPlayers];
            internal readonly bool[] Accepted = new bool[LineProtocol.MaxPlayers];
            internal readonly bool[] Paid = new bool[LineProtocol.MaxPlayers];
            internal readonly double[] LoginAt = new double[LineProtocol.MaxPlayers];
            internal readonly double[] AcceptAt = new double[LineProtocol.MaxPlayers];
            /// <summary>What an observer read on an Analist's open file (observer * 8 + Analist, latest), in first-seen order.</summary>
            internal readonly List<int> SawPairs = new List<int>();
            internal readonly Dictionary<int, LineOfferSeenView> Saw = new Dictionary<int, LineOfferSeenView>();
            /// <summary>Accepts an observer saw (observer * 8 + Analist), in order.</summary>
            internal readonly List<int> AcceptPairs = new List<int>();
            internal readonly Dictionary<int, double> AcceptSeenAt = new Dictionary<int, double>();
            internal bool Revealed;
            /// <summary>Every room rang its bell: the early finish was applied.</summary>
            internal bool AllRung;
        }

        private OfferState offer;

        private double OfferPlayLength { get { return Math.Max(c.Durations.RoomOffer, c.RoomOfferMinPlay); } }

        private bool OfferPlay { get { return Phase == LinePhase.TaskPlay && Current != null && Current.Kind == TaskKind.ClientOffer && offer != null; } }

        /// <summary>Roles and budgets: a generator of its own (seeded by the match), so the rest of the match draws as before.</summary>
        private void StartOffer(TaskState t, double time)
        {
            offer = new OfferState();
            int level = stakes.LevelBonus;
            int min = c.OfferBudgetMin(level), max = Math.Max(min, c.OfferBudgetMax(level));
            var r = new LineRandom(unchecked(setup.Seed * 1566083941 + 0x51F15E));
            foreach (var g in t.Groups)
            {
                var room = new OfferRoom { Min = min, Max = max, GraceEnd = time + Math.Max(0f, c.OfferPatienceGrace), AwayFrom = time };
                room.Members.AddRange(g);
                var order = new List<int>(g);
                r.Shuffle(order);
                int analysts = g.Count >= 3 ? 2 : 1;
                for (int i = 0; i < order.Count; i++) (i < analysts ? room.Analysts : room.Sellers).Add(order[i]);
                room.Analysts.Sort();
                room.Sellers.Sort();
                room.Budget = min + r.Index(max - min + 1);
                if (room.Budget - c.OfferGap >= min) room.Threshold = room.Budget - c.OfferGap;
                offer.Rooms.Add(room);
            }
        }

        private OfferRoom OfferRoomOf(int id)
        {
            var t = Current;
            if (offer == null || t == null || t.Kind != TaskKind.ClientOffer || !HasSeat(id) || t.GroupOf[id] < 0 || t.GroupOf[id] >= offer.Rooms.Count) return null;
            return offer.Rooms[t.GroupOf[id]];
        }

        // ---- the client's patience

        /// <summary>Seconds the client has been left alone (no Satışçı near) up to <paramref name="time"/>, after the grace.</summary>
        private static double AwayAt(OfferRoom room, double time)
        {
            double away = room.AwayAcc;
            if (room.AwayFrom >= 0 && !room.Rung) away += Math.Max(0, time - Math.Max(room.AwayFrom, room.GraceEnd));
            return away;
        }

        private int LostAt(OfferRoom room, double time)
        {
            if (room.Rung) return room.BellLost;
            double p = c.OfferPatienceSeconds;
            if (p <= 0) return 0;
            return (int)Math.Floor(AwayAt(room, time) / p + 1e-7);
        }

        /// <summary>The client's budget now: b, the coffee, the patience lost; never below 1.</summary>
        private int LiveBudget(OfferRoom room, double time)
        {
            if (room.Rung) return room.BellBudget;
            return Math.Max(1, room.Budget + (room.Coffee ? c.OfferCoffee : 0) - LostAt(room, time));
        }

        /// <summary>A patience step Tick reaches: the views change and the room hears the client sigh.</summary>
        private void NoteLost(OfferRoom room, double time)
        {
            int lost = LostAt(room, time);
            if (lost <= room.LostNoted) return;
            room.LostNoted = lost;
            foreach (int id in room.Members) Emit(LineEventType.OfferPatience, time, a: lost, recipient: id);
            Changed();
        }

        /// <summary>The next patience step of any room (+∞ when every client is attended or done).</summary>
        private double OfferDue()
        {
            double due = double.PositiveInfinity;
            double p = c.OfferPatienceSeconds;
            if (!OfferPlay || p <= 0) return due;
            foreach (var room in offer.Rooms)
            {
                if (room.Rung || room.AwayFrom < 0) continue;
                double from = Math.Max(room.AwayFrom, room.GraceEnd);
                due = Math.Min(due, from + Math.Max(0, (room.LostNoted + 1) * p - room.AwayAcc));
            }
            return due;
        }

        private void OfferStep(double time)
        {
            if (!OfferPlay) return;
            foreach (var room in offer.Rooms) if (!room.Rung) NoteLost(room, time);
        }

        // ---- the verbs

        private LineFailure OfferAction(int id, LineAction a, double time)
        {
            if (Current == null || Current.Kind != TaskKind.ClientOffer || offer == null) return LineFailure.NotAvailable;
            if (Phase != LinePhase.TaskPlay) return LineFailure.WrongPhase;
            var room = OfferRoomOf(id);
            if (room == null) return LineFailure.NotEligible;
            if (room.Rung) return LineFailure.AlreadyResolved;
            bool analyst = room.Analysts.Contains(id);
            switch (a.A)
            {
                case LineOffer.Login:
                    if (!analyst) return LineFailure.NotEligible;
                    if (offer.LoggedIn[id]) return LineFailure.AlreadyUsed;
                    offer.LoggedIn[id] = true;
                    offer.LoginAt[id] = time;
                    break;
                case LineOffer.Accept:
                    if (!analyst || !offer.LoggedIn[id] || room.Threshold < 0) return LineFailure.NotEligible;
                    if (offer.Accepted[id]) return LineFailure.AlreadyUsed;
                    offer.Accepted[id] = true;
                    offer.AcceptAt[id] = time;
                    break;
                case LineOffer.Price:
                    if (analyst) return LineFailure.NotEligible;
                    if (a.B < 1 || a.B > c.OfferPriceMax) return LineFailure.BadParam;
                    room.Price = a.B;
                    room.PriceBy = id;
                    break;
                case LineOffer.Bell:
                    if (analyst || room.Price < 1 || !room.Contract) return LineFailure.NotEligible;
                    Ring(room, id, time);
                    break;
                case LineOffer.Claim:
                    if (!analyst) return LineFailure.NotEligible;
                    if (a.B < 0 || a.B > c.OfferPriceMax) return LineFailure.BadParam;
                    room.Claims.Add(new OfferClaim
                    {
                        By = id, Value = a.B, Lost = LostAt(room, time), Coffee = room.Coffee ? 1 : 0, Truth = LiveBudget(room, time), Time = time,
                    });
                    break;
                default:
                    return LineFailure.BadParam;
            }
            Changed();
            return LineFailure.None;
        }

        /// <summary>The bell: the client signs (price ≤ its budget now) or walks out; the patience clock stops.</summary>
        private void Ring(OfferRoom room, int by, double time)
        {
            NoteLost(room, time);
            room.BellLost = LostAt(room, time);
            room.BellBudget = LiveBudget(room, time);
            room.AwayAcc = AwayAt(room, time);
            room.Rung = true;
            room.RungBy = by;
            room.RungAt = time;
            room.Deal = room.Price <= room.BellBudget;
            foreach (int id in room.Members) Emit(LineEventType.OfferDeal, time, by, -1, room.Price, room.Deal ? 1 : 0, recipient: id);
            OfferFinishCheck();
        }

        /// <summary>Every room rang: the play ends <see cref="LineConfig.EarlyFinishSeconds"/> after the last bell.</summary>
        private void OfferFinishCheck()
        {
            if (offer.AllRung || offer.Rooms.Count == 0) return;
            double last = double.NegativeInfinity;
            foreach (var room in offer.Rooms)
            {
                if (!room.Rung) return;
                last = Math.Max(last, room.RungAt);
            }
            offer.AllRung = true;
            double end = last + c.EarlyFinishSeconds;
            if (end < PhaseEndTime) { PhaseEndTime = end; shortened = true; }
            Changed();
        }

        // ---- what the host reports

        public bool ReportRoom(int player, int fact, int value, double time)
        {
            Tick(time);
            if (!HasSeat(player)) return false;
            // the hall's blackout (Nöbet Panosu): a colleague found near a snip the player heard
            if (fact == LineRoomFact.SnipNear) return BlackoutNoted(player, value, time);
            if (!OfferPlay) return false;
            var room = OfferRoomOf(player);
            if (room == null || room.Rung) return false;
            switch (fact)
            {
                case LineRoomFact.Near:
                {
                    if (!room.Sellers.Contains(player)) return false;
                    bool near = value != 0;
                    if (near == room.Near.Contains(player)) return false;
                    bool was = room.Near.Count > 0;
                    if (near) room.Near.Add(player); else room.Near.Remove(player);
                    bool attended = room.Near.Count > 0;
                    if (was && !attended) room.AwayFrom = time;
                    else if (!was && attended) { NoteLost(room, time); room.AwayAcc = AwayAt(room, time); room.AwayFrom = -1; }
                    break;
                }
                case LineRoomFact.Coffee:
                    if (room.Coffee) return false;
                    NoteLost(room, time);
                    room.Coffee = true;
                    room.CoffeeBy = player;
                    break;
                case LineRoomFact.Contract:
                {
                    bool on = value != 0;
                    if (on == room.Contract) return false;
                    room.Contract = on;
                    break;
                }
                case LineRoomFact.SawFile:
                {
                    int analyst = value;
                    if (analyst == player || !room.Analysts.Contains(analyst) || !offer.LoggedIn[analyst]) return false;
                    int key = player * 8 + analyst;
                    var seen = new LineOfferSeenView
                    {
                        Analyst = analyst, Budget = room.Budget, Threshold = room.Threshold, Accepted = offer.Accepted[analyst],
                        Lost = LostAt(room, time), Coffee = room.Coffee ? 1 : 0, Time = time,
                    };
                    LineOfferSeenView old;
                    if (offer.Saw.TryGetValue(key, out old) && old.Accepted == seen.Accepted && old.Lost == seen.Lost && old.Coffee == seen.Coffee) return false;
                    if (old == null) offer.SawPairs.Add(key);
                    offer.Saw[key] = seen;
                    break;
                }
                default:
                    return false;
            }
            Changed();
            return true;
        }

        /// <summary>Somebody saw an Analist accept the commission (once per observer and Analist): only the witness is told.
        /// No file comes of it (the client's records give the Satışçı one when the commission is paid).</summary>
        private bool OfferSeen(int observer, int analyst, int source, double time)
        {
            var room = OfferRoomOf(analyst);
            if (room == null || OfferRoomOf(observer) != room || !room.Analysts.Contains(analyst) || !offer.Accepted[analyst]) return false;
            int key = observer * 8 + analyst;
            if (offer.AcceptSeenAt.ContainsKey(key)) return false;
            offer.AcceptPairs.Add(key);
            offer.AcceptSeenAt[key] = time;
            Emit(LineEventType.OfferSeen, time, analyst, observer, source, recipient: observer);
            Changed();
            return true;
        }

        // ---- the reveal and after

        /// <summary>The reveal: the deal price for every member of a room that closed, the commissions that were earned.</summary>
        private void ResolveClientOffer(TaskState t)
        {
            foreach (var room in offer.Rooms)
            {
                bool deal = room.Rung && room.Deal;
                foreach (int id in room.Members)
                {
                    bool paid = deal && offer.Accepted[id] && room.Threshold >= 0 && room.Price <= room.Threshold;
                    offer.Paid[id] = paid;
                    t.Payout[id] = (deal ? room.Price : 0) + (paid ? c.OfferCommission : 0);
                    t.Choice[id] = offer.Accepted[id] ? LineChoice.Take : LineChoice.Share;
                }
            }
            offer.Revealed = true;
            t.Failed = false;
        }

        /// <summary>The client's records: every Satışçı of the room holds a file on each Analist whose commission was paid.</summary>
        private void CreateOfferFiles(double time)
        {
            foreach (var room in offer.Rooms)
                foreach (int analyst in room.Analysts)
                {
                    if (!offer.Paid[analyst]) continue;
                    foreach (int seller in room.Sellers) AddFile(TaskKind.ClientOffer, seller, analyst, time);
                }
        }

        /// <summary>The room as a member sees it: the roles, the boards, the desk and the client's patience are public in the
        /// room; the client file is the Analist's (and whoever read it over their shoulder); the commission is the Analist's
        /// alone; the real budget is told to the room at the reveal.</summary>
        private LineOfferView OfferView(int player)
        {
            var room = OfferRoomOf(player);
            var v = new LineOfferView
            {
                Commission = c.OfferCommission, Gap = c.OfferGap, CoffeeBonus = c.OfferCoffee, PriceMax = c.OfferPriceMax,
                PatienceSeconds = c.OfferPatienceSeconds, LoginHold = c.OfferLoginHold, AcceptHold = c.OfferAcceptHold,
            };
            if (room == null) return v;
            bool analyst = room.Analysts.Contains(player);
            v.Role = analyst ? LineOffer.RoleAnalyst : LineOffer.RoleSeller;
            v.Analysts.AddRange(room.Analysts);
            v.RangeMin = room.Min;
            v.RangeMax = room.Max;
            v.GraceEnd = room.GraceEnd;
            v.Price = room.Price;
            v.PriceBy = room.PriceBy;
            v.Contract = room.Contract;
            v.Coffee = room.Coffee;
            v.CoffeeBy = room.CoffeeBy;
            v.Lost = LostAt(room, now);
            v.Away = AwayAt(room, now);
            v.Attended = room.Near.Count > 0;
            v.Rung = room.Rung;
            v.RungBy = room.RungBy;
            v.RungAt = room.RungAt;
            v.Deal = room.Rung && room.Deal;
            foreach (var x in room.Claims) v.Claims.Add(new LineOfferClaimView { By = x.By, Value = x.Value, Lost = x.Lost, Coffee = x.Coffee, Time = x.Time });
            if (analyst)
            {
                v.LoggedIn = offer.LoggedIn[player];
                v.Accepted = offer.Accepted[player];
                if (v.LoggedIn)
                {
                    v.Budget = room.Budget;
                    v.Offered = room.Threshold >= 0 ? 1 : 0;
                    v.Threshold = room.Threshold;
                }
            }
            foreach (int key in offer.SawPairs)
            {
                if (key / 8 != player) continue;
                var s = offer.Saw[key];
                v.Seen.Add(new LineOfferSeenView { Analyst = s.Analyst, Budget = s.Budget, Threshold = s.Threshold, Accepted = s.Accepted, Lost = s.Lost, Coffee = s.Coffee, Time = s.Time });
                if (!analyst)
                {
                    v.Budget = s.Budget;
                    v.Offered = s.Threshold >= 0 ? 1 : 0;
                    v.Threshold = s.Threshold;
                }
            }
            foreach (int key in offer.AcceptPairs) if (key / 8 == player) v.SawAccept.Add(key % 8);
            if (v.Budget >= 0) v.LiveBudget = room.Rung ? room.BellBudget : Math.Max(1, v.Budget + (room.Coffee ? c.OfferCoffee : 0) - v.Lost);
            if (offer.Revealed)
            {
                v.RevealBudget = room.Budget;
                v.RevealBellBudget = room.Rung ? room.BellBudget : LiveBudget(room, now);
                v.CommissionPaid = offer.Paid[player] ? c.OfferCommission : 0;
            }
            return v;
        }

        /// <summary>Results: one line per room (roles, budget, commission, claims, price, bell and deal; who read a file).</summary>
        private void OfferResults(LineWeekResult r)
        {
            if (offer == null) return;
            for (int g = 0; g < offer.Rooms.Count; g++)
            {
                var room = offer.Rooms[g];
                var x = new LineOfferResult
                {
                    Room = g, RangeMin = room.Min, RangeMax = room.Max, Budget = room.Budget, Threshold = room.Threshold, Lost = room.Rung ? room.BellLost : LostAt(room, now),
                    Coffee = room.Coffee ? 1 : 0, CoffeeBy = room.CoffeeBy, Contract = room.Contract, Price = room.Price, Rung = room.Rung,
                    RungBy = room.RungBy, RungAt = room.RungAt, Deal = room.Rung && room.Deal, BellBudget = room.Rung ? room.BellBudget : -1,
                };
                x.Analysts.AddRange(room.Analysts);
                x.Sellers.AddRange(room.Sellers);
                foreach (int id in room.Analysts)
                {
                    if (offer.Accepted[id]) x.Accepted.Add(id);
                    if (offer.Paid[id]) x.Paid.Add(id);
                }
                foreach (var cl in room.Claims) x.Claims.Add(new LineOfferClaimView { By = cl.By, Value = cl.Value, Lost = cl.Lost, Coffee = cl.Coffee, Time = cl.Time, Truth = cl.Truth });
                foreach (int key in offer.SawPairs) if (room.Members.Contains(key / 8)) x.Readers.Add(key / 8);
                foreach (int key in offer.AcceptPairs) if (room.Members.Contains(key / 8)) x.AcceptWitnesses.Add(key / 8);
                r.Offers.Add(x);
            }
        }
    }
}
