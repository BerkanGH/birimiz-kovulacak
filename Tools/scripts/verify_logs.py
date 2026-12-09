"""Checks a multi-process run directory (Tools/run_local4.ps1): every process completed the same matches, received
identical result hashes, saw a valid v5 phase sequence, and logged no exceptions. Exit code 0 = pass.

v5 log lines (LineClient): "phase X -> Y day=D task=T week=W" and "results week=W hash=H fired=a,b winners=c players=N".
Phase grammar (docs/V5_ENGINE_SPEC.md section 3):
    Intro
    TaskPlay TaskReveal Break  TaskPlay TaskReveal Break        (tasks 1 and 2)
    MeetingDossier MeetingDiscussion [MeetingVote MeetingVerdict] (meeting 1; vote skipped without vote-able failures)
    TaskPlay TaskReveal                                          (task 3)
    [MeetingDossier MeetingDiscussion [MeetingVote MeetingVerdict]] (meeting 2: v5.0 / v5.1 only, when task 3 failed; v5.1:
                                                                  no vote; v5.2: never, the crisis follows the shift)
    CrisisCalls CrisisVote CrisisVerdict
    [FinalDiscussion FinalDefense (FinalVote [FinalVote] FinalVerdict) x firings] (1..2: at most the candidates, who need suç;
                                                                                  none at all without a candidate)
    Results

v5 bot talk (docs/V5_BOT_TALK.md): each bot logs at Results "bottalk line ... policy=P ... truthful=yes|no",
"bottalk check ... ok=yes|no" (every claim compared with the results) and "bottalk summary ...". The script adds them up
per policy and fails when an Honest bot lied or a claim's truth flag did not match the results. Runs without bots pass.
Votes: each bot also logs every ballot it cast, "bottalk vote seat=S policy=P style=Richest|MostBlame ballot=Meeting|Crisis|Final
round=R revote=.. index=I target=T target_prim=N richest=a,b richest_prim=M hit=yes|no" (the true balances when that vote
started, from the results' prim log). The script reports per policy and ballot how many votes named a truly richest option
(information only: bots estimate hidden balances, a miss is not an error).

v5.1 rules (docs/V5_DESIGN.md §6, §8.2): at Results the host logs "host: rules week=W ruleset=.. whistles=N investigations=N
caught=N shift=staffed|short volunteers=V/K cleaned=C skip_blamed=S skip_blame=B candidates=C firings=F/P transfers=T". The script
reports them and fails when a short shift did not blame its skippers (or a staffed one did), meeting 2 was held for a staffed
shift (or skipped for a short one), or the firings exceed the candidates / the planned number. Silence deals (docs/V5_BOT_TALK.md
§4.1): each bot logs "bottalk hush seat=S policy=P kind=K to=T amount=1 via=phone|text|none punished=yes|no returned=N" per
silence payment it made and "bottalk punish seat=S policy=P kind=whistle|investigation target=T mode=honest|greedy paid=N
returned=N punished=yes|no by_other=yes|no spent=yes|no outcome=none|refused|kept|betrayed" per colleague it could punish. The
script reports offers and outcomes per policy and fails when an Honest bot kept silence money, an Honest-mode bot did not
punish a colleague it could (nobody else did, its one investigation was not spent), or a Greedy-mode bot punished unpaid.

v5.2 (docs/V5_ENGINE_SPEC.md section 22): no meeting 2 (a v5.2 match that holds one fails; a short shift must still have
blamed its skippers). Prim declarations: the host logs "host: declarations week=W enabled=yes|no candidates=C made=M
truthful=T understated=U list=seat:declared/actual,... fired=seat:declared/desk:true|lie|none,..." and each candidate bot
"bottalk declare seat=S policy=P declared=X had=Y actual=Z truthful=yes|no|none" (had = its prim when it declared). The
script reports them per policy and fails when an Honest bot's declaration was not its prim, a bot's line disagrees with
the host's, or more declarations than candidates were made. Results story (LineStory): "host: awards week=W count=N
list=id:seat,..." and "host: headlines week=W count=N list=id:seat,..."; each award owner bot logs "bottalk award seat=S
policy=P key=bot.award.<id>". The script reports the awards and fails on more than 4 awards / 5 headlines, an award
given twice, or a bot saying a line for an award the host did not give it.

v5.3 (docs/V5_ENGINE_SPEC.md section 23). "Haftanın gündemi": when a match starts the host logs "host: stakes week=W
ruleset=.. scheme=permutation|fixed type=T bonus=level:pot:share/taker cash=level:amount shift=level:pay suc=a/b/c/d/e"
(the suç prices: bonus file / cash file / caught / short shift / crisis). The script reports the week types and fails
when a v5.3 match has no stakes line, the levels of a permutation week are not one small, one normal and one big, the
share is not half the pot, or the suç prices differ between two matches of the run. "Dosya": at Results the host logs
"host: files week=W enabled=yes|no total=N opened=O shredded=S void=V expired=E held=H suc=X/Y list=task:holder>target:
state@Phase,..." (X = the suç of the opened files, Y = what the blame log holds for them) and each bot "bottalk file seat=S
policy=P task=cash|bonus target=T mode=honest|greedy paid=N returned=N state=.. phase=.. outcome=none|refused|sold|
betrayed|kept week=W" per file it held. The script reports them and fails when the totals do not add up, a file is
still held at Results, the file suç was added twice (X != Y), an offence was opened twice, a file was opened outside its
window, a bot's line disagrees with the host's, an Honest bot kept silence money, an Honest-mode holder did not open
(unless a colleague was first), a Greedy-mode holder shredded / kept an unpaid file, returned silence money, or opened a
paid file before the crisis calls. A v5.3 match with a whistle / investigation log line fails.

v5 Yaramazlıklar (docs/V5_YARAMAZLIKLAR.md): at Results the host logs "host: pranks week=W enabled=.. total=N tutanak=T
burned=B" and "host: prank i=.. kind=K actor=A target=T ... tutanak=yes|no culprit=C"; each bot logs "bottalk prank seat=S
policy=P kind=K target=T ... cost=C tutanak=yes|no culprit=C sealed=yes|no prim_after=N" (cakes as they land) and
"bottalk pranks seat=S policy=P made=.. tutanak=.. spent=.. final_prim=..". The script reports pranks per kind and per
policy and the tutanak count, and fails on negative prim, a sealed candidate spending prim, an Honest bot targeting a
colleague (the results' cake excepted: everyone may cake the winner), or a bot overflowing the patience itself (only
Greedy's phone ring may, and its tutanak lands on the target).

Shared rooms v2 (docs/V6_SHARED_ROOMS.md): at Results the host logs "host: count week=W rooms=on v=2 bundles=.. fed=.. players=..
sealed=.. bonus_rooms=a/b pockets=.. pocket_max=.. files=.. opened=.. list=seat:rROOM:fed/pocketed:sealed|open:bonus:bundles,...",
"host: board week=W roster=.. erases=N list=eraser>victim,.. files=.. opened=.. erase_max=..", then everything the rooms saw
(vault_open / camera / count feed / count pocket / count seen / count sealed / board write|wipe|erase|seen|lock lines and one
"host: room summary" per room). The script fails when a room's members disagree on the seal or the bonus, a sealed room
was not fully fed, the feed / pocket lines disagree with the host's list, a bundle was fed or pocketed from twice, a room
fed bundles without opening its vault once, the accepted witnesses (directly or on the monitor) are not the files, an
Honest bot pocketed or erased, an eraser went over the limit, or the names on the board at the lock are not the roster.

Shared rooms v3, Müşteri Teklifi: "host: offer week=W rooms=N commission=K gap=G coffee_bonus=C files=.. opened=..
pay=seat:choice:payout,.. list=rROOM:a=..:s=..:range=lo-hi:b=..:t=..:lost=..:coffee=n@by:contract=0|1:price=..:rung=by|-:
deal=0|1:bell=..:acc=..:paid=..:claims=by/value/truth/lost/coffee|..:readers=..:witness=..;.." plus the room's lines (offer
login / claim / price / bell / accept / seen / read / near / coffee / contract / print / brew / patience, "host: offer
room" per room). The script fails on wrong roles, a budget outside the range, a wrong threshold, a bell budget that is not
the budget plus coffee minus patience, a deal that does not follow price <= budget, a payment outside accepted & deal &
price <= threshold, a payout that is not price (+ commission), offer files that are not paid Analist x Satışçı, an Honest
bot taking the commission or writing a number off the truth by more than 1, a low claim (2+ under the truth) by anyone but
an accepted Greedy / Mixed Analist, or room lines that disagree with the results (patience, coffee, bell, accepts, witnesses).

Shared rooms v3, Elektrik Kesildi (§15): "host: blackout week=W start=.. end=.. spot=.. holder=.. grab=.. snips=N max=.. amount=..
list=holder>victim:cut@t,.. noted=observer>suspect,.. prim=seat:+d,.. margin=.." (or "none chance=.."), the hall's lines
(blackout start / grab / snip / noted / lights) and per process "blackout: dark ..." / "blackout: lights week=W slot=S snips=..
holding=0|1 mine=.. cut=.. suspects=.. voice_tx_frames=.. voice_rx_pkts=.. voice=on|off" / "blackout: dossier week=W slot=S
n=N phase=..". See blackout().
"""
import glob
import os
import re
import sys

TOKENS = {
    "Intro": "I", "TaskPlay": "P", "TaskReveal": "R", "Break": "B",
    "MeetingDossier": "D", "MeetingDiscussion": "S", "MeetingVote": "V", "MeetingVerdict": "E",
    "CrisisCalls": "C", "CrisisVote": "K", "CrisisVerdict": "X",
    "FinalDiscussion": "F", "FinalDefense": "G", "FinalVote": "O", "FinalVerdict": "Z", "Results": "Q",
}


def grammar(players):
    firings = 2 if players >= 5 else 1
    # v5.1: meeting 2 has no vote (a v5.0 config may still hold one); v5.2: no meeting 2 at all (checked per ruleset in
    # rules()); firings ≤ candidates (who need suç): 1..firings rounds, or no final at all when nobody qualifies
    return re.compile(r"^I PRB PRB DS(?:VE)? PR (?:DS(?:VE)?)? CKX (?:FG (?:OO?Z){1,%d})? Q$".replace(" ", "") % firings)


def describe(seq):
    counts = {}
    for p in seq:
        counts[p] = counts.get(p, 0) + 1
    meeting2 = "yes" if counts.get("MeetingDossier", 0) >= 2 else "no"
    votes = counts.get("MeetingVote", 0)
    return "meetings=%d meeting2=%s meetingVotes=%d finalVotes=%d firings=%d" % (
        counts.get("MeetingDossier", 0), meeting2, votes, counts.get("FinalVote", 0), counts.get("FinalVerdict", 0))


SUMMARY = re.compile(r"bottalk summary seat=(\d+) policy=(\w+) lines=(\d+) truthful=(\d+) lies=(\d+) calls=(\d+) answered=(\d+) "
                     r"refused=(\d+) answers=(\d+) chat=(\d+) paid=(\d+) broken=(\d+) checks=(\d+) mismatches=(\d+)")
FIELDS = ["lines", "truthful", "lies", "calls", "answered", "refused", "answers", "chat", "paid", "broken", "checks", "mismatches"]


def bot_talk(logs):
    """Bot talk totals per policy; False when an Honest line was a lie or a claim did not match the results."""
    per = {}
    bad = []
    phone = chat = 0
    for path in logs:
        text = open(path, encoding="utf-8", errors="replace").read()
        for m in SUMMARY.finditer(text):
            row = per.setdefault(m.group(2), dict((f, 0) for f in FIELDS + ["bots"]))
            row["bots"] += 1
            for i, f in enumerate(FIELDS):
                row[f] += int(m.group(3 + i))
        for m in re.finditer(r"bottalk line [^\r\n]*", text):
            line = m.group(0)
            if "policy=Honest" in line and "truthful=no" in line:
                bad.append(os.path.basename(path) + ": " + line[:180])
            if "via=phone" in line:
                phone += 1
            elif "via=chat" in line:
                chat += 1
        for m in re.finditer(r"bottalk check [^\r\n]* ok=no", text):
            bad.append(os.path.basename(path) + ": " + m.group(0)[:180])
    if not per:
        print("bot talk: none logged")
        return True
    for policy in sorted(per):
        r = per[policy]
        print("bot talk %-6s bots=%d lines=%d (truthful %d, lies %d) calls=%d answered=%d refused=%d answers=%d chat=%d paid=%d broken=%d checks=%d mismatches=%d"
              % (policy, r["bots"], r["lines"], r["truthful"], r["lies"], r["calls"], r["answered"], r["refused"], r["answers"], r["chat"],
                 r["paid"], r["broken"], r["checks"], r["mismatches"]))
    print("bot talk: %d phone lines, %d chat lines" % (phone, chat))
    for b in bad[:10]:
        print("   BOT TALK PROBLEM:", b)
    return not bad


VOTE = re.compile(r"bottalk vote seat=(\d+) policy=(\w+) style=(\w+) ballot=(\w+) round=(-?\d+) revote=(yes|no) index=(-?\d+) target=(-?\d+) "
                  r"target_prim=(-?\d+) richest=([\d,]*) richest_prim=(-?\d+) hit=(yes|no)")


def votes(logs):
    """Ballots that named a truly richest option (when the vote started), per policy and ballot kind. Information only."""
    per = {}
    styles = set()
    for path in logs:
        text = open(path, encoding="utf-8", errors="replace").read()
        seen = set()
        for m in VOTE.finditer(text):
            key = m.group(0)
            if key in seen:
                continue
            seen.add(key)
            policy, style, ballot, hit = m.group(2), m.group(3), m.group(4), m.group(12) == "yes"
            styles.add(style)
            row = per.setdefault(policy, {})
            cell = row.setdefault(ballot, [0, 0])
            cell[1] += 1
            if hit:
                cell[0] += 1
    if not per:
        print("votes: none logged")
        return
    for policy in sorted(per):
        row = per[policy]
        hits = sum(c[0] for c in row.values())
        total = sum(c[1] for c in row.values())
        print("votes %-6s to the truly richest %d/%d: %s" % (policy, hits, total, ", ".join(
            "%s %d/%d" % (b, row[b][0], row[b][1]) for b in ("Meeting", "Crisis", "Final") if b in row)))
    print("votes: style %s" % ", ".join(sorted(styles)))


PRANK_BOT = re.compile(r"bottalk prank seat=(\d+) policy=(\w+) kind=(\w+) target=(-?\d+) session=(-?\d+) phase=(\w+) cost=(\d+) "
                       r"patience=(-?\d+) tutanak=(yes|no) culprit=(-?\d+) sealed=(yes|no) prim_after=(-?\d+)(?: t=([\d.]+))?")
PRANK_SUMMARY = re.compile(r"bottalk pranks seat=(\d+) policy=(\w+) made=(\d+) tried=(\d+) tutanak=(\d+) spent=(\d+) reactions=(\d+) final_prim=(-?\d+)")
PRANK_HOST = re.compile(r"host: prank i=(\d+) kind=(\w+) actor=(-?\d+) target=(-?\d+) session=(-?\d+) phase=(\w+) cost=(\d+) patience=(-?\d+) "
                        r"after=(-?\d+) tutanak=(yes|no) culprit=(-?\d+)")


RULES = re.compile(r"host: rules week=(\d+) ruleset=(\S+) whistles=(\d+) investigations=(\d+) caught=(\d+) shift=(staffed|short) "
                   r"volunteers=(\d+)/(\d+) cleaned=(\d+) skip_blamed=(\d+) skip_blame=(\d+) candidates=(\d+) firings=(\d+)/(\d+) transfers=(\d+)")


def ruleset_at_least(ruleset, minor):
    """ "v5.2-kayit" >= v5.<minor>."""
    m = re.match(r"v5\.(\d+)", ruleset)
    return bool(m) and int(m.group(1)) >= minor


STAKES = re.compile(r"host: stakes week=(\d+) ruleset=(\S+) scheme=(\w+) type=(-?\d+) bonus=(\w+):(\d+):(\d+)/(\d+) cash=(\w+):(\d+) "
                    r"shift=(\w+):(\d+) suc=(\d+)/(\d+)/(\d+)/(\d+)/(\d+)")
FILES_HOST = re.compile(r"host: files week=(\d+) enabled=(yes|no) total=(\d+) opened=(\d+) shredded=(\d+) void=(\d+) expired=(\d+) held=(\d+) "
                        r"suc=(\d+)/(\d+) list=(\S+)")
FILE_BOT = re.compile(r"bottalk file seat=(\d+) policy=(\w+) task=(\w+) target=(\d+) mode=(\w+) paid=(\d+) returned=(\d+) state=(\w+) phase=(\w+) "
                      r"outcome=(\w+) week=(\d+)")
FILE_WINDOW = {"TaskReveal", "Break", "TaskPlay", "MeetingDossier", "MeetingDiscussion", "MeetingVote", "MeetingVerdict", "CrisisCalls"}


def stakes(logs, weeks):
    """v5.3 "Haftanın gündemi" per match (host line when the match starts). False on a broken rule."""
    bad = []
    seen = {}
    prices = set()
    for path in logs:
        text = open(path, encoding="utf-8", errors="replace").read()
        for m in STAKES.finditer(text):
            week = int(m.group(1))
            if week in seen:
                continue
            seen[week] = m
            levels = [m.group(5), m.group(9), m.group(11)]
            pot, share, taker = int(m.group(6)), int(m.group(7)), int(m.group(8))
            print("stakes match %d (%s): %s week type %s: Client Bonus %s (pot %d: %d each, a sole taker %d), Petty Cash %s (%s), skip pay %s (+%s)"
                  % (week, m.group(2), m.group(3), m.group(4), levels[0], pot, share, taker, levels[1], m.group(10), levels[2], m.group(12)))
            if m.group(3) == "permutation":
                if sorted(levels) != ["big", "normal", "small"] or not 0 <= int(m.group(4)) <= 5:
                    bad.append("match %d: not a permutation week: %s type %s" % (week, levels, m.group(4)))
            elif levels != ["normal"] * 3:
                bad.append("match %d: fixed stakes with levels %s" % (week, levels))
            if share * 2 != pot or taker >= pot:
                bad.append("match %d: Client Bonus pot %d pays %d / %d" % (week, pot, share, taker))
            prices.add(m.group(13, 14, 15, 16, 17))
    for week, ruleset in sorted(weeks.items()):
        if ruleset_at_least(ruleset, 3) and week not in seen:
            bad.append("match %d (%s): no stakes line" % (week, ruleset))
    if len(prices) > 1:
        bad.append("the suç prices changed between matches: %s" % sorted(prices))
    if not seen and not bad:
        print("stakes: none logged")
    for b in bad[:10]:
        print("   STAKES PROBLEM:", b)
    return not bad


def files(logs):
    """v5.3 "Dosya": the host's file list per match and every bot's own files. False on a broken rule."""
    bad = []
    host = {}       # week -> {(task, holder, target): (state, phase)}
    totals = {"opened": 0, "shredded": 0, "void": 0, "expired": 0}
    late = 0
    per = {}        # policy -> counters
    for path in logs:
        text = open(path, encoding="utf-8", errors="replace").read()
        for m in FILES_HOST.finditer(text):
            week = int(m.group(1))
            if week in host:
                continue
            total, opened, shredded, voided, expired, held = (int(m.group(i)) for i in range(3, 9))
            entries = {}
            offences = set()
            for item in ([] if m.group(11) == "-" else m.group(11).split(",")):
                task, pair, rest = item.split(":")
                state, phase = rest.split("@")
                holder, target = (int(x) for x in pair.split(">"))
                entries[(task, holder, target)] = (state, phase)
                if state == "opened":
                    if (task, target) in offences:
                        bad.append("match %d: the %s offence of seat %d was opened twice" % (week, task, target))
                    offences.add((task, target))
                    if phase not in FILE_WINDOW:
                        bad.append("match %d: a file opened in %s" % (week, phase))
                    if phase == "CrisisCalls":
                        late += 1
            host[week] = entries
            for k, n in (("opened", opened), ("shredded", shredded), ("void", voided), ("expired", expired)):
                totals[k] += n
            print("files match %d: %d files: opened %d, shredded %d, void %d, expired %d (file suç %s)"
                  % (week, total, opened, shredded, voided, expired, m.group(9)))
            if m.group(2) != "yes":
                bad.append("match %d: files are off" % week)
            if opened + shredded + voided + expired + held != total or len(entries) != total:
                bad.append("match %d: the file totals do not add up: %s" % (week, m.group(0)[:160]))
            if held:
                bad.append("match %d: %d file(s) still held at Results" % (week, held))
            if m.group(9) != m.group(10):
                bad.append("match %d: file suç %s but the blame log holds %s (added twice?)" % (week, m.group(9), m.group(10)))
    for path in logs:
        name = os.path.basename(path)
        text = open(path, encoding="utf-8", errors="replace").read()
        seen = set()
        for m in FILE_BOT.finditer(text):
            if m.group(0) in seen:
                continue
            seen.add(m.group(0))
            seat, policy, task, target, mode = int(m.group(1)), m.group(2), m.group(3), int(m.group(4)), m.group(5)
            paid, back, state, phase, outcome, week = int(m.group(6)), int(m.group(7)), m.group(8), m.group(9), m.group(10), int(m.group(11))
            row = per.setdefault(policy, {"files": 0, "opened": 0, "late": 0, "shredded": 0, "void": 0, "expired": 0,
                                          "none": 0, "refused": 0, "sold": 0, "betrayed": 0, "kept": 0})
            row["files"] += 1
            row[state] = row.get(state, 0) + 1
            row[outcome] = row.get(outcome, 0) + 1
            if state == "opened" and phase == "CrisisCalls":
                row["late"] += 1
            line = m.group(0)[:200]
            if week in host and host[week].get((task, seat, target)) != (state, phase):
                bad.append("%s: the host's list says %s: %s" % (name, host[week].get((task, seat, target)), line))
            if policy == "Honest" and (mode != "honest" or back < paid):
                bad.append("%s: an Honest bot kept silence money: %s" % (name, line))
            if policy == "Greedy" and mode != "greedy":
                bad.append("%s: a Greedy bot in Honest mode: %s" % (name, line))
            if mode == "honest" and state not in ("opened", "void"):
                bad.append("%s: an Honest-mode holder did not open its file: %s" % (name, line))
            if mode == "greedy" and back > 0:
                bad.append("%s: a Greedy-mode holder returned silence money: %s" % (name, line))
            if mode == "greedy" and paid == 0 and state not in ("opened", "void"):
                bad.append("%s: a Greedy-mode holder did not open an unpaid file: %s" % (name, line))
            if mode == "greedy" and paid > 0 and state == "opened" and phase != "CrisisCalls":
                bad.append("%s: a Greedy-mode holder opened a paid file before the crisis calls: %s" % (name, line))
            if mode == "greedy" and paid > 0 and state == "expired":
                bad.append("%s: a Greedy-mode holder let a paid file expire: %s" % (name, line))
    if not host and not per:
        print("files: none logged")
        return True
    print("files total: opened %d (%d of them in the crisis calls), shredded %d, void %d, expired %d"
          % (totals["opened"], late, totals["shredded"], totals["void"], totals["expired"]))
    for policy in sorted(per):
        r = per[policy]
        print("files %-6s held %d: opened %d (late %d), shredded %d, void %d, expired %d; silence money: none %d, refused %d, sold %d, betrayed %d, kept %d"
              % (policy, r["files"], r["opened"], r["late"], r["shredded"], r["void"], r["expired"], r["none"], r["refused"], r["sold"], r["betrayed"], r["kept"]))
    for b in bad[:10]:
        print("   FILE PROBLEM:", b)
    return not bad


COUNT_HOST = re.compile(r"host: count week=(\d+) rooms=on v=2 bundles=(\d+) fed=(\d+) players=(\d+) sealed=(\d+) bonus_rooms=(\d+)/(\d+) "
                        r"pockets=(\d+) pocket_max=(\d+) files=(\d+) opened=(\d+) list=(\S+)")
COUNT_NONE = re.compile(r"host: count week=(\d+) rooms=(on|off)(?: v=2)? (?:stations|players)=0")
COUNT_FEED = re.compile(r"host: count feed room=(\d+) p=(\d+) bundle=(\d+) t=([\d.]+)")
COUNT_POCKET = re.compile(r"host: count pocket room=(\d+) thief=(\d+) bundle=(\d+) seen_by=(\d+) direct=(\d+) monitor=(\d+) camera=(\w+) t=([\d.]+)")
COUNT_SEEN = re.compile(r"host: count seen thief=(\d+) witness=(\d+) source=(direct|monitor) t=([\d.]+) accepted=(yes|no)")
COUNT_SEALED = re.compile(r"host: count sealed room=(\d+) bundles=(\d+) t=([\d.]+)")
COUNT_CARRY = re.compile(r"host: count (carry|throw|drop) room=(\d+) p=(\d+) bundle=(\d+)")
ROOM_VAULT = re.compile(r"host: room vault_open room=(\d+) by=(-?\d+),(-?\d+) alone=(yes|no) t=([\d.]+)")
ROOM_CAMERA = re.compile(r"host: room camera room=(\d+) turned=(yes|no) by=(-?\d+) t=([\d.]+)")
ROOM_SUMMARY = re.compile(r"host: room summary room=(\d+) kind=(\w+) members=(\S+) vault=(\w+) camera_turns=(\d+) throws=(\d+) swishes=(\d+) "
                          r"bells=(\d+) prints=(\d+) drinks=(\d+) spins=(\d+) coffee=(\d+) vend=(\d+) foos=(\d+)")
BOARD_HOST = re.compile(r"host: board week=(\d+) roster=(\S+) erases=(\d+) list=(\S+) files=(\d+) opened=(\d+) erase_max=(\d+)")
BOARD_ACT = re.compile(r"host: board (write|wipe) p=(\d+) t=([\d.]+)")
BOARD_ERASE = re.compile(r"host: board erase eraser=(\d+) victim=(\d+) seen_by=(\d+) t=([\d.]+)")
BOARD_SEEN = re.compile(r"host: board seen eraser=(\d+) witness=(\d+) victim=(-?\d+) source=(direct|monitor) t=([\d.]+) accepted=(yes|no)")
BOARD_LOCK = re.compile(r"host: board lock needed=(\d+) names=(\S+) t=([\d.]+)")
BOT_POLICY = re.compile(r"bottalk policy seat=(\d+) policy=(\w+) week=(\d+)")
OFFER_HOST = re.compile(r"host: offer week=(\d+) rooms=(\d+) commission=(\d+) gap=(\d+) coffee_bonus=(\d+) files=(\d+) opened=(\d+) pay=(\S+) list=(\S+)")
OFFER_ROOM = re.compile(r"host: room summary room=(\d+) kind=client members=(\S+)")
OFFER_PATIENCE = re.compile(r"host: offer patience room=(\d+) lost=(\d+)")
OFFER_COFFEE = re.compile(r"host: offer coffee room=(\d+) p=(\d+) t=[\d.]+ accepted=(yes|no)")
OFFER_BELL = re.compile(r"host: offer bell room=(\d+) p=(\d+) price=(-?\d+) deal=(yes|no)")
OFFER_ACCEPT = re.compile(r"host: offer accept room=(\d+) analyst=(\d+) seen_by=(\d+)")
OFFER_SEEN = re.compile(r"host: offer seen analyst=(\d+) witness=(\d+) source=(\w+) t=[\d.]+ accepted=(yes|no)")
OFFER_READ = re.compile(r"host: offer read room=(\d+) reader=(\d+) analyst=(\d+)")
OFFER_CLAIM = re.compile(r"host: offer claim room=(\d+) p=(\d+) value=(\d+)")
OFFER_SUMMARY = re.compile(r"host: offer room room=(\d+) file_opens=(\d+) reads=(\d+) sighs=(\d+) prints=(\d+) brews=(\d+) contract=(\w+) cup=(\w+)")


def host_file_pairs(text, tag):
    """(holder, target) of every file of one task in the host's files line, per match."""
    out = {}
    for m in FILES_HOST.finditer(text):
        week = int(m.group(1))
        out[week] = set()
        for item in ([] if m.group(11) == "-" else m.group(11).split(",")):
            task, pair, rest = item.split(":")
            if task == tag:
                out[week].add(tuple(int(x) for x in pair.split(">")))
    return out


def play_lines(lines, i):
    """The play's own lines logged at the results right after the count line (up to the next match's count line)."""
    out = []
    for later in lines[i + 1:]:
        if "host: count week=" in later:
            break
        out.append(later)
    return out


def count(logs):
    """Shared rooms v2 (docs/V6_SHARED_ROOMS.md): Kasa Sayımı per match from the host's count line and the room events logged
    with it (vault opened per room, bundles fed / pocketed, the machine's seal, witnesses directly or on the monitor, camera
    turns, the toys), and Nöbet Panosu (board writes / erases / witnesses, the lock, the roster at the lock = the engine's
    roster). False on a broken rule."""
    bad = []
    policy = {}  # (week, seat) -> policy (the -bot processes say theirs)
    for path in logs:
        for m in BOT_POLICY.finditer(open(path, encoding="utf-8", errors="replace").read()):
            policy[(int(m.group(3)), int(m.group(1)))] = m.group(2)
    seen_any = False
    totals = {"bundles": 0, "fed": 0, "pockets": 0, "direct": 0, "monitor": 0, "files": 0, "opened": 0, "bonus_rooms": 0, "rooms": 0,
              "vaults": 0, "alone": 0, "camera": 0, "throws": 0, "swishes": 0, "toys": 0, "sight_direct": 0, "sight_monitor": 0,
              "boards": 0, "writes": 0, "wipes": 0, "erases": 0, "erase_seen": 0, "erase_files": 0, "locks": 0}
    for path in logs:
        text = open(path, encoding="utf-8", errors="replace").read()
        count_files = host_file_pairs(text, "count")
        board_files = host_file_pairs(text, "board")
        lines = text.splitlines()
        for i, line in enumerate(lines):
            none = COUNT_NONE.search(line)
            m = COUNT_HOST.search(line)
            if not m and not none:
                continue
            if none and none.group(2) == "off":
                continue
            seen_any = True
            play = play_lines(lines, i)
            week = int((m or none).group(1))
            # ---------------------------------------------------------------- Kasa Sayımı
            if m:
                bundles_total, fed_total, pocket_max, files_n = int(m.group(2)), int(m.group(3)), int(m.group(9)), int(m.group(10))
                rooms = {}   # room index -> rows (seat, fed, pocketed, state, bonus, bundles)
                seats = {}
                for item in m.group(12).split(","):
                    seat, room, fp, state, bonus, bundles = item.split(":")
                    seat, room, bonus, bundles = int(seat), int(room[1:]), int(bonus), int(bundles)
                    fed, pocketed = (int(x) for x in fp.split("/"))
                    rooms.setdefault(room, []).append((seat, fed, pocketed, state, bonus, bundles))
                    seats[seat] = (room, fed, pocketed)
                    if pocketed > pocket_max:
                        bad.append("match %d: seat %d pocketed %d (max %d)" % (week, seat, pocketed, pocket_max))
                    if policy.get((week, seat)) == "Honest" and pocketed > 0:
                        bad.append("match %d: an Honest bot (seat %d) pocketed %d" % (week, seat, pocketed))
                key_of = {r: min(x[0] for x in rows) for r, rows in rooms.items()}
                feeds, pockets, sealed_keys, vault_open, cams = {}, {}, set(), {}, 0
                fed_bundles, pocketed_bundles = set(), set()
                seen = {}  # (witness, thief) -> source of the accepted sighting
                sights = {"direct": 0, "monitor": 0}  # every accepted sighting (a pair seen again counts again)
                for later in play:
                    mf = COUNT_FEED.search(later)
                    if mf:
                        k, p, b = int(mf.group(1)), int(mf.group(2)), int(mf.group(3))
                        feeds[p] = feeds.get(p, 0) + 1
                        if (k, b) in fed_bundles:
                            bad.append("match %d: room %d bundle %d fed twice" % (week, k, b))
                        fed_bundles.add((k, b))
                    mp = COUNT_POCKET.search(later)
                    if mp:
                        k, thief, b = int(mp.group(1)), int(mp.group(2)), int(mp.group(3))
                        pockets[thief] = pockets.get(thief, 0) + 1
                        if (k, b) in pocketed_bundles:
                            bad.append("match %d: room %d bundle %d pocketed from twice" % (week, k, b))
                        pocketed_bundles.add((k, b))
                    ms = COUNT_SEEN.search(later)
                    if ms and ms.group(5) == "yes":
                        seen.setdefault((int(ms.group(2)), int(ms.group(1))), ms.group(3))
                        sights[ms.group(3)] += 1
                    mz = COUNT_SEALED.search(later)
                    if mz:
                        sealed_keys.add(int(mz.group(1)))
                    mv = ROOM_VAULT.search(later)
                    if mv:
                        k = int(mv.group(1))
                        vault_open[k] = vault_open.get(k, 0) + 1
                        if mv.group(4) == "yes":
                            totals["alone"] += 1
                    mc = ROOM_CAMERA.search(later)
                    if mc:
                        cams += 1
                for room, rows in rooms.items():
                    k = key_of[room]
                    all_sealed = all(r[3] == "sealed" for r in rows)
                    bonuses = {r[4] for r in rows}
                    bundles = rows[0][5]
                    room_fed = sum(r[1] for r in rows)
                    if len({r[3] for r in rows}) != 1:
                        bad.append("match %d: room %d sealed for some members only: %s" % (week, room, [r[3] for r in rows]))
                    if len(bonuses) != 1 or (list(bonuses)[0] > 0) != all_sealed:
                        bad.append("match %d: room %d bonus %s with %s" % (week, room, sorted(bonuses), [r[3] for r in rows]))
                    if all_sealed and room_fed != bundles:
                        bad.append("match %d: room %d sealed with %d of %d bundles fed" % (week, room, room_fed, bundles))
                    if room_fed > bundles:
                        bad.append("match %d: room %d fed %d of %d bundles" % (week, room, room_fed, bundles))
                    if all_sealed != (k in sealed_keys):
                        bad.append("match %d: room %d (key %d) sealed=%s but the seal was %slogged" % (week, room, k, all_sealed, "" if k in sealed_keys else "not "))
                    if room_fed > 0 and vault_open.get(k, 0) != 1:
                        bad.append("match %d: room %d (key %d) fed %d bundles, vault opened %d times" % (week, room, k, room_fed, vault_open.get(k, 0)))
                for seat, (room, fed, pocketed) in seats.items():
                    if feeds.get(seat, 0) != fed:
                        bad.append("match %d: seat %d fed %d bundles, %d feed lines" % (week, seat, fed, feeds.get(seat, 0)))
                    if pockets.get(seat, 0) != pocketed:
                        bad.append("match %d: seat %d pocketed %d, %d pocket lines" % (week, seat, pocketed, pockets.get(seat, 0)))
                    for (w, t) in seen:
                        if t == seat and (w not in seats or seats[w][0] != room):
                            bad.append("match %d: seat %d saw seat %d pocket from another room" % (week, w, t))
                pairs = set(seen)
                if len(pairs) != files_n:
                    bad.append("match %d: %d witness pairs, %d Kasa Sayımı files" % (week, len(pairs), files_n))
                if week in count_files and count_files[week] != pairs:
                    bad.append("match %d: the files %s are not the witnesses %s" % (week, sorted(count_files[week]), sorted(pairs)))
                direct = sum(1 for v in seen.values() if v == "direct")
                monitor = len(seen) - direct
                pockets_n = int(m.group(8))
                totals["bundles"] += bundles_total
                totals["fed"] += fed_total
                totals["pockets"] += pockets_n
                totals["direct"] += direct
                totals["monitor"] += monitor
                totals["sight_direct"] += sights["direct"]
                totals["sight_monitor"] += sights["monitor"]
                totals["files"] += files_n
                totals["opened"] += int(m.group(11))
                totals["bonus_rooms"] += int(m.group(6))
                totals["rooms"] += int(m.group(7))
                totals["vaults"] += len(vault_open)
                totals["camera"] += cams
                print("count match %d: %d rooms (%d bundles, %d fed), vaults opened %d, sealed %s, bonus in %s rooms, pockets %d, witnesses "
                      "%d direct + %d monitor (sightings %d direct + %d monitor), files %d (opened %d), camera turns %d: %s"
                      % (week, len(rooms), bundles_total, fed_total, len(vault_open), sorted(sealed_keys) or "-", "%s/%s" % (m.group(6), m.group(7)),
                         pockets_n, direct, monitor, sights["direct"], sights["monitor"], files_n, int(m.group(11)), cams, m.group(12)))
            # ---------------------------------------------------------------- the toys (every shared room of the match)
            for later in play:
                mr = ROOM_SUMMARY.search(later)
                if mr:
                    totals["throws"] += int(mr.group(6))
                    totals["swishes"] += int(mr.group(7))
                    totals["toys"] += sum(int(mr.group(g)) for g in range(8, 15))
                    print("   room %s (%s, members %s): vault %s, camera turns %s, throws %s, swishes %s, bells %s, prints %s, drinks %s, spins %s, "
                          "coffee %s, vend %s, foos %s" % mr.groups())
            # ---------------------------------------------------------------- Nöbet Panosu
            board = None
            for later in play:
                mb = BOARD_HOST.search(later)
                if mb:
                    board = mb
                    break
            lock = None
            writes = wipes = 0
            erase_lines, erase_seen = [], {}
            for later in play:
                ma = BOARD_ACT.search(later)
                if ma:
                    if ma.group(1) == "write":
                        writes += 1
                    else:
                        wipes += 1
                me = BOARD_ERASE.search(later)
                if me:
                    erase_lines.append((int(me.group(1)), int(me.group(2))))
                mw = BOARD_SEEN.search(later)
                if mw and mw.group(6) == "yes":
                    erase_seen.setdefault((int(mw.group(2)), int(mw.group(1))), mw.group(4))
                ml = BOARD_LOCK.search(later)
                if ml:
                    lock = ml
            if board is None:
                if writes or erase_lines or lock:
                    bad.append("match %d: board activity without the host's board line" % week)
                continue
            if lock is None and not (writes or erase_lines):
                continue  # (no Nöbet Panosu this match)
            roster = [] if board.group(2) == "-" else [int(x) for x in board.group(2).split(",")]
            erases, erase_max, bfiles = int(board.group(3)), int(board.group(7)), int(board.group(5))
            listed = [] if board.group(4) == "-" else [tuple(int(x) for x in it.split(">")) for it in board.group(4).split(",")]
            if lock is None:
                bad.append("match %d: the board was never locked" % week)
            else:
                names = [] if lock.group(2) == "-" else [int(x) for x in lock.group(2).split(",")]
                if sorted(names) != sorted(roster):
                    bad.append("match %d: names on the board at the lock %s, engine roster %s" % (week, names, roster))
            if erases != len(erase_lines) or sorted(listed) != sorted(erase_lines):
                bad.append("match %d: %d erases (%s) but %d erase lines (%s)" % (week, erases, listed, len(erase_lines), erase_lines))
            per = {}
            for e, v in erase_lines:
                per[e] = per.get(e, 0) + 1
                if e == v:
                    bad.append("match %d: seat %d erased its own name as an erase" % (week, e))
                if policy.get((week, e)) == "Honest":
                    bad.append("match %d: an Honest bot (seat %d) erased seat %d" % (week, e, v))
            for e, n in per.items():
                if n > erase_max:
                    bad.append("match %d: seat %d erased %d names (max %d)" % (week, e, n, erase_max))
            pairs = set(erase_seen)
            if len(pairs) != bfiles:
                bad.append("match %d: %d erase witness pairs, %d board files" % (week, len(pairs), bfiles))
            if week in board_files and board_files[week] != pairs:
                bad.append("match %d: the board files %s are not the witnesses %s" % (week, sorted(board_files[week]), sorted(pairs)))
            totals["boards"] += 1
            totals["writes"] += writes
            totals["wipes"] += wipes
            totals["erases"] += erases
            totals["erase_seen"] += len(pairs)
            totals["erase_files"] += bfiles
            totals["locks"] += 1 if lock else 0
            print("board match %d: needed %s, writes %d, wipes %d, erases %d (%s), witnesses %d, files %d (opened %s), names at the lock %s = roster %s"
                  % (week, lock.group(1) if lock else "?", writes, wipes, erases, board.group(4), len(pairs), bfiles, board.group(6),
                     lock.group(2) if lock else "?", board.group(2)))
    if not seen_any:
        print("count: none logged (shared rooms off)")
        return True
    print("count total: %d bundles, %d fed, vaults opened %d (%d alone), pockets %d, witnesses %d direct + %d monitor (sightings %d direct + "
          "%d monitor), files %d (opened %d), rooms with the bonus %d/%d, camera turns %d, throws %d (swishes %d), other toy uses %d"
          % (totals["bundles"], totals["fed"], totals["vaults"], totals["alone"], totals["pockets"], totals["direct"], totals["monitor"],
             totals["sight_direct"], totals["sight_monitor"], totals["files"],
             totals["opened"], totals["bonus_rooms"], totals["rooms"], totals["camera"], totals["throws"], totals["swishes"], totals["toys"]))
    print("board total: %d boards, writes %d, wipes %d, erases %d, erase witnesses %d, files %d, locks %d"
          % (totals["boards"], totals["writes"], totals["wipes"], totals["erases"], totals["erase_seen"], totals["erase_files"], totals["locks"]))
    for b in bad[:12]:
        print("   ROOMS PROBLEM:", b)
    return not bad


BO_HOST = re.compile(r"host: blackout week=(\d+) start=([\d.]+) end=([\d.]+) spot=(\d+) holder=(-?\d+) grab=(-?[\d.]+) snips=(\d+) max=(\d+) "
                     r"amount=(\d+) list=(\S+) noted=(\S+) prim=(\S+) margin=([\d.]+)")
BO_NONE = re.compile(r"host: blackout week=(\d+) none chance=([\d.]+)")
BO_START = re.compile(r"host: blackout start=([\d.]+) end=([\d.]+) spot=(\d+) at=(-?[\d.]+),(-?[\d.]+) t=([\d.]+) play=([\d.]+)-([\d.]+) lock=([\d.]+)")
BO_GRAB = re.compile(r"host: blackout grab p=(\d+) t=([\d.]+) dist=(-?[\d.]+)")
BO_SNIP = re.compile(r"host: blackout snip holder=(\d+) victim=(\d+) amount=(\d+) dist=(-?[\d.]+) t=([\d.]+) near=(\S+) heard=(\S+)")
BO_NOTED = re.compile(r"host: blackout noted observer=(\d+) suspect=(\d+) victim=(\d+) t=([\d.]+) accepted=(yes|no)")
BO_LIGHTS = re.compile(r"host: blackout lights snips=(\d+) t=([\d.]+)")
BO_DOSSIER = re.compile(r"blackout: dossier week=(\d+) slot=(\d+) n=(-?\d+)")
BO_DARK = re.compile(r"blackout: dark week=(\d+) slot=(\d+) spot=(\d+) start=([\d.]+) end=([\d.]+)")
BO_BACK = re.compile(r"blackout: lights week=(\d+) slot=(\d+) snips=(-?\d+) holding=([01]) mine=(\S+) cut=(\d+) suspects=(\S+) "
                     r"voice_tx_frames=(-?\d+) voice_rx_pkts=(-?\d+) voice=(on|off)")
EVENT = re.compile(r"event (\w+)@([\d.]+) a=(-?\d+) t=(-?\d+) A=(-?\d+)(?: B=(-?\d+))?(?: C=(-?\d+))?(?: \[Audience:(-?\d+)\])?")
# (the start-to-end window of the board's play in which the lights may go out, the tuned numbers: line_config.json)
BO_START_MIN, BO_START_MAX, BO_MIN_SECONDS, BO_SECONDS = 0.3, 0.6, 8.0, 20.0


def blackout(logs):
    """"Elektrik Kesildi" (docs/V6_SHARED_ROOMS.md §15): per match with a board the host's blackout line (window, makas,
    snips, suspicions, the snips' prim) and the room's lines (start, grab, snip, noted, lights); per process its
    "blackout: dark / lights / dossier" lines and the events it received. Fails when a board match has no blackout
    (chance 1), the window is outside 30-60 % of the play or ends later than the lock - margin, more than one player took
    the makas, the snips exceed the limit / repeat a victim / hit the holder / fall outside the dark, the snips' prim does
    not add up (victim -cut, holder +cut, sum 0), an Honest holder snipped, a process's dossier count differs (or a
    process that played on to the meetings never saw it), a process that
    is not the holder learned who held / snipped (MakasTaken / a Snipped event with an actor / holding / mine), a victim's
    cut differs from the host's, or no voice frame flowed during the dark (with voice on)."""
    bad = []
    policy = {}
    for path in logs:
        for m in BOT_POLICY.finditer(open(path, encoding="utf-8", errors="replace").read()):
            policy[(int(m.group(3)), int(m.group(1)))] = m.group(2)
    host = {}     # week -> parsed host line
    rooms = {}    # week -> room lines
    for path in logs:
        text = open(path, encoding="utf-8", errors="replace").read()
        lines = text.splitlines()
        for i, line in enumerate(lines):
            none = BO_NONE.search(line)
            if none:
                week = int(none.group(1))
                host[week] = None
                if float(none.group(2)) >= 1.0:
                    bad.append("match %d: chance %s but the lights never went out" % (week, none.group(2)))
                continue
            m = BO_HOST.search(line)
            if not m:
                continue
            week = int(m.group(1))
            host[week] = m
            # the room's own lines follow the host's results lines (up to the next match)
            mine = {"start": None, "grabs": [], "snips": [], "noted": [], "lights": None}
            for later in lines[i + 1:]:
                if "host: blackout week=" in later or "host: count week=" in later:
                    break
                for key, rx in (("start", BO_START), ("lights", BO_LIGHTS)):
                    x = rx.search(later)
                    if x:
                        mine[key] = x
                for key, rx in (("grabs", BO_GRAB), ("snips", BO_SNIP), ("noted", BO_NOTED)):
                    x = rx.search(later)
                    if x:
                        mine[key].append(x)
            rooms[week] = mine
    clients = {}  # week -> [(log name, dark, back, events)]
    for path in logs:
        name = os.path.basename(path)
        text = open(path, encoding="utf-8", errors="replace").read()
        per = {}
        for m in BO_DARK.finditer(text):
            per.setdefault(int(m.group(1)), {})["dark"] = m
        for m in BO_BACK.finditer(text):
            per.setdefault(int(m.group(1)), {})["back"] = m
        for m in BO_DOSSIER.finditer(text):
            per.setdefault(int(m.group(1)), {})["dossier"] = m
        for week, d in per.items():
            clients.setdefault(week, []).append((name, d.get("dark"), d.get("back"), d.get("dossier"), text))
    if not host and not clients:
        print("blackout: none logged")
        return True
    totals = {"matches": 0, "grabs": 0, "snips": 0, "cut": 0, "noted": 0, "tx": 0, "rx": 0}
    for week in sorted(host):
        m = host[week]
        if m is None:
            continue
        totals["matches"] += 1
        start, end, spot, holder = float(m.group(2)), float(m.group(3)), int(m.group(4)), int(m.group(5))
        snips_n, smax, amount, margin = int(m.group(7)), int(m.group(8)), int(m.group(9)), float(m.group(13))
        listed = [] if m.group(10) == "-" else m.group(10).split(",")
        snips = []
        for it in listed:
            pair, rest = it.split(":")
            h, v = (int(x) for x in pair.split(">"))
            cut, t = rest.split("@")
            snips.append((h, v, int(cut), float(t)))
        room = rooms.get(week, {})
        st = room.get("start")
        # the window
        if end - start < BO_MIN_SECONDS - 0.05 or end - start > BO_SECONDS + 0.05:
            bad.append("match %d: the dark lasted %.1f s (%.0f..%.0f)" % (week, end - start, BO_MIN_SECONDS, BO_SECONDS))
        if st is None:
            bad.append("match %d: no start line from the hall" % week)
        else:
            p0, p1, lock = float(st.group(7)), float(st.group(8)), float(st.group(9))
            play = p1 - p0
            lo, hi = p0 + BO_START_MIN * play - 0.05, p0 + BO_START_MAX * play + 0.05
            if start < lo or (start > hi and end - start >= BO_SECONDS - 0.05):
                bad.append("match %d: the lights went out at %.1f, outside %.1f..%.1f of the play %.1f..%.1f" % (week, start, lo, hi, p0, p1))
            if end > lock - margin + 0.05:
                bad.append("match %d: the lights came back at %.1f, later than the lock %.1f - %.0f" % (week, end, lock, margin))
            if int(st.group(3)) != spot or abs(float(st.group(1)) - start) > 0.05:
                bad.append("match %d: the hall's start line %s disagrees with the results" % (week, st.group(0)))
        # one makas
        grabs = room.get("grabs", [])
        if len(grabs) > 1:
            bad.append("match %d: %d players took the makas: %s" % (week, len(grabs), [g.group(1) for g in grabs]))
        if (holder >= 0) != (len(grabs) == 1) or grabs and int(grabs[0].group(1)) != holder:
            bad.append("match %d: holder %d but grab lines %s" % (week, holder, [g.group(1) for g in grabs]))
        for g in grabs:
            if not (start - 0.05 <= float(g.group(2)) <= end + 0.05):
                bad.append("match %d: the makas was taken at %s outside the dark" % (week, g.group(2)))
        # the snips
        if snips_n != len(snips) or snips_n > smax:
            bad.append("match %d: %d snips (list %d, max %d)" % (week, snips_n, len(snips), smax))
        victims = [s[1] for s in snips]
        if len(set(victims)) != len(victims):
            bad.append("match %d: a victim snipped twice: %s" % (week, victims))
        for h, v, cut, t in snips:
            if h != holder or v == holder:
                bad.append("match %d: snip %d>%d by someone who is not the holder %d (or on the holder)" % (week, h, v, holder))
            if cut < 0 or cut > amount:
                bad.append("match %d: snip %d>%d cut %d (amount %d)" % (week, h, v, cut, amount))
            if not (start - 0.05 <= t <= end + 0.05):
                bad.append("match %d: snip at %.1f outside the dark %.1f..%.1f" % (week, t, start, end))
        lines = room.get("snips", [])
        if sorted((int(x.group(1)), int(x.group(2)), int(x.group(3))) for x in lines) != sorted((h, v, c) for h, v, c, t in snips):
            bad.append("match %d: the hall's snip lines %s are not the results %s" % (week, [x.group(0)[19:60] for x in lines], snips))
        if snips and policy.get((week, holder)) == "Honest":
            bad.append("match %d: an Honest bot (seat %d) snipped" % (week, holder))
        # the prim: every cut leaves its victim and reaches the holder, nothing else
        prim = {}
        for it in ([] if m.group(12) == "-" else m.group(12).split(",")):
            p, d = it.split(":")
            prim[int(p)] = prim.get(int(p), 0) + int(d)
        want = {}
        for h, v, cut, t in snips:
            if cut > 0:
                want[v] = want.get(v, 0) - cut
                want[h] = want.get(h, 0) + cut
        if {k: x for k, x in prim.items() if x} != {k: x for k, x in want.items() if x} or sum(prim.values()) != 0:
            bad.append("match %d: the snips' prim %s, expected %s" % (week, prim, want))
        lights = room.get("lights")
        if lights is None:
            bad.append("match %d: the hall never logged the lights coming back" % week)
        elif int(lights.group(1)) != snips_n:
            bad.append("match %d: the hall counted %s snips, the results %d" % (week, lights.group(1), snips_n))
        noted = [] if m.group(11) == "-" else [tuple(int(x) for x in it.split(">")) for it in m.group(11).split(",")]
        for o, q in noted:
            if o == q:
                bad.append("match %d: seat %d suspects itself" % (week, o))
        if len(set(noted)) != len(noted):
            bad.append("match %d: a suspicion noted twice: %s" % (week, noted))
        accepted = {(int(x.group(1)), int(x.group(2))) for x in room.get("noted", []) if x.group(5) == "yes"}
        if accepted != set(noted):
            bad.append("match %d: the hall's accepted suspicions %s are not the results %s" % (week, sorted(accepted), noted))
        # what each process learned (nobody but the holder knows who held / snipped; the victim its cut, never who)
        cut_of = {}
        for h, v, cut, t in snips:
            cut_of[v] = cut_of.get(v, 0) + cut
        procs = clients.get(week, [])
        darks = 0
        dossiers = []
        for name, dark, back, dossier, text in procs:
            if dossier is not None:
                dossiers.append(int(dossier.group(3)))
                if int(dossier.group(3)) != snips_n:
                    bad.append("match %d: %s read %s snips in the dossier, the results %d" % (week, name, dossier.group(3), snips_n))
            elif "results week=%d " % week in text:
                bad.append("match %d: %s played on to the results but never saw the snips' dossier line" % (week, name))
            if dark is None or back is None:
                bad.append("match %d: %s logged %s" % (week, name, "no dark line" if dark is None else "no lights line"))
                continue
            darks += 1
            slot = int(dark.group(2))
            if int(dark.group(3)) != spot or abs(float(dark.group(4)) - start) > 0.05:
                bad.append("match %d: %s saw another blackout (%s)" % (week, name, dark.group(0)))
            holding = back.group(4) == "1"
            if holding != (slot == holder):
                bad.append("match %d: %s (slot %d) holding=%s, holder %d" % (week, name, slot, back.group(4), holder))
            if back.group(5) != "-" and slot != holder:
                bad.append("match %d: %s (slot %d) knows snips it did not make: %s" % (week, name, slot, back.group(5)))
            if int(back.group(6)) != cut_of.get(slot, 0):
                bad.append("match %d: %s (slot %d) was cut %s, the results %d" % (week, name, slot, back.group(6), cut_of.get(slot, 0)))
            if int(back.group(3)) != snips_n:
                bad.append("match %d: %s heard %s snips, the results %d" % (week, name, back.group(3), snips_n))
            suspects = [] if back.group(7) == "-" else [int(x) for x in back.group(7).split("+")]
            if sorted(suspects) != sorted(q for o, q in noted if o == slot):
                bad.append("match %d: %s (slot %d) suspects %s, the results %s" % (week, name, slot, suspects, [q for o, q in noted if o == slot]))
            if back.group(10) == "on":
                tx, rx = int(back.group(8)), int(back.group(9))
                totals["tx"] += max(0, tx)
                totals["rx"] += max(0, rx)
                if rx <= 0:
                    bad.append("match %d: %s received no voice packet during the dark" % (week, name))
            for ev in EVENT.finditer(text):
                kind, t, actor, target, aud = ev.group(1), float(ev.group(2)), int(ev.group(3)), int(ev.group(4)), ev.group(8)
                if not (start - 0.05 <= t <= end + 0.5):
                    continue
                if kind == "MakasTaken" and slot != holder:
                    bad.append("match %d: %s (slot %d) was told who took the makas" % (week, name, slot))
                if kind == "Snipped" and slot != holder and actor >= 0:
                    bad.append("match %d: %s (slot %d) was told who snipped (actor %d)" % (week, name, slot, actor))
                if kind == "Snipped" and slot != holder and target != slot:
                    bad.append("match %d: %s (slot %d) was told of a snip on %d" % (week, name, slot, target))
        if host and procs and darks == 0:
            bad.append("match %d: no process logged the dark" % week)
        totals["grabs"] += len(grabs)
        totals["snips"] += snips_n
        totals["cut"] += sum(s[2] for s in snips)
        totals["noted"] += len(noted)
        print("blackout match %d: dark %.1f..%.1f (%.1f s, lock %s), makas spot %d, holder %s (%s, grab %s), snips %d/%d %s, noted %s, prim %s, "
              "dossier %s, processes %d/%d saw it"
              % (week, start, end, end - start, st.group(9) if st else "?", spot, holder, policy.get((week, holder), "?") if holder >= 0 else "-",
                 m.group(6), snips_n, smax, m.group(10), m.group(11), m.group(12), "+".join(str(x) for x in dossiers) or "-", darks, len(procs)))
    if totals["matches"] and totals["tx"] + totals["rx"] == 0:
        print("   (voice off in every process: no voice frames to count)")
    print("blackout total: %d blackouts, makas taken %d, snips %d (prim cut %d), suspicions %d, voice in the dark: %d frames sent, %d packets received"
          % (totals["matches"], totals["grabs"], totals["snips"], totals["cut"], totals["noted"], totals["tx"], totals["rx"]))
    for b in bad[:14]:
        print("   BLACKOUT PROBLEM:", b)
    return not bad


def ids(text):
    return [] if text == "-" else [int(x) for x in text.split("+")]


def offer(logs):
    """Müşteri Teklifi (docs/V6_SHARED_ROOMS.md §14): per match the host's offer line (per room the roles, the budget, the
    commission line, patience, coffee, contract, price, bell, deal, accepts, payments, claims with their truth, readers,
    accept witnesses; the payouts; the files) against the rules and the room events logged with it. Honest bots never take
    the commission and never write a number below the truth; a low claim (a lie) only comes from an accepted Greedy / Mixed
    Analist. False on a broken rule."""
    bad = []
    policy = {}
    for path in logs:
        for m in BOT_POLICY.finditer(open(path, encoding="utf-8", errors="replace").read()):
            policy[(int(m.group(3)), int(m.group(1)))] = m.group(2)
    done = set()
    tot = {"rooms": 0, "deals": 0, "walkouts": 0, "no_bell": 0, "claims": 0, "lies": 0, "lies_paid": 0, "accepts": 0, "paid": 0,
           "files": 0, "opened": 0, "lost": 0, "coffee": 0, "reads": 0, "seller_reads": 0, "witnessed": 0, "sighs": 0, "prints": 0}
    per = {}  # policy -> [analyst rooms, accepted, paid, lies, seller rooms, seller reads]
    for path in logs:
        text = open(path, encoding="utf-8", errors="replace").read()
        offer_files = host_file_pairs(text, "offer")
        lines = text.splitlines()
        for i, line in enumerate(lines):
            m = OFFER_HOST.search(line)
            if not m:
                continue
            week = int(m.group(1))
            if week in done:
                continue
            done.add(week)
            play = play_lines(lines, i)
            k, gap, cb, files_n, opened_n = int(m.group(3)), int(m.group(4)), int(m.group(5)), int(m.group(6)), int(m.group(7))
            pay = {}
            for item in ([] if m.group(8) == "-" else m.group(8).split(",")):
                seat, choice, payout = (int(x) for x in item.split(":"))
                pay[seat] = (choice, payout)
            # the play's room keys by members
            keys = {}
            for later in play:
                mr = OFFER_ROOM.search(later)
                if mr:
                    keys[tuple(sorted(int(x) for x in mr.group(2).split(",")))] = int(mr.group(1))
            want_files = set()
            rooms = [] if m.group(9) == "-" else m.group(9).split(";")
            for room in rooms:
                f = dict(part.split("=", 1) for part in room.split(":")[1:])
                an, se = ids(f["a"]), ids(f["s"])
                members = tuple(sorted(an + se))
                lo, hi = (int(x) for x in f["range"].split("-"))
                b, t, lost, price, deal, bell = int(f["b"]), int(f["t"]), int(f["lost"]), int(f["price"]), f["deal"] == "1", int(f["bell"])
                coffee = int(f["coffee"].split("@")[0])
                rung = f["rung"] != "-"
                acc, paid, readers, witness = ids(f["acc"]), ids(f["paid"]), ids(f["readers"]), ids(f["witness"])
                where = "match %d room %s" % (week, room.split(":")[0])
                tot["rooms"] += 1
                if len(an) != (2 if len(members) >= 3 else 1) or set(an) & set(se):
                    bad.append("%s: roles %s / %s" % (where, an, se))
                if not lo <= b <= hi:
                    bad.append("%s: budget %d outside %d-%d" % (where, b, lo, hi))
                if t != (b - gap if b - gap >= lo else -1):
                    bad.append("%s: threshold %d for budget %d (gap %d, min %d)" % (where, t, b, gap, lo))
                if rung and bell != max(1, b + coffee * cb - lost):
                    bad.append("%s: budget at the bell %d, want max(1, %d + %d - %d)" % (where, bell, b, coffee * cb, lost))
                if not rung and bell != -1:
                    bad.append("%s: no bell, but a budget at the bell %d" % (where, bell))
                if deal != (rung and 1 <= price <= bell):
                    bad.append("%s: deal %s with price %d, bell budget %d, rung %s" % (where, deal, price, bell, rung))
                if rung and (price < 1 or f["contract"] != "1"):
                    bad.append("%s: rung with price %d, contract %s" % (where, price, f["contract"]))
                if not set(acc) <= set(an) or acc and t < 0:
                    bad.append("%s: accepted %s (analysts %s, threshold %d)" % (where, acc, an, t))
                want_paid = sorted(acc) if deal and t >= 0 and price <= t else []
                if sorted(paid) != want_paid:
                    bad.append("%s: paid %s, want %s (deal %s, price %d, threshold %d)" % (where, paid, want_paid, deal, price, t))
                for a in paid:
                    for s in se:
                        want_files.add((s, a))
                for seat in members:
                    choice, payout = pay.get(seat, (-1, -1))
                    want = (price if deal else 0) + (k if seat in paid else 0)
                    if payout != want or choice != (1 if seat in acc else 0):
                        bad.append("%s: seat %d choice %d payout %d, want %d / %d" % (where, seat, choice, payout, 1 if seat in acc else 0, want))
                # the claims: the truth is the live budget when the number was written
                for c in ([] if f["claims"] == "-" else f["claims"].split("|")):
                    by, value, truth, c_lost, c_coffee = (int(x) for x in c.split("/"))
                    tot["claims"] += 1
                    pol = policy.get((week, by))
                    if by not in an:
                        bad.append("%s: seat %d (not an Analist) wrote %d" % (where, by, value))
                    if pol == "Honest" and abs(value - truth) > 1:
                        bad.append("%s: an Honest bot (seat %d) wrote %d, the budget was %d" % (where, by, value, truth))
                    if value <= truth - 2:
                        tot["lies"] += 1
                        if by in paid:
                            tot["lies_paid"] += 1
                        if by not in acc or pol == "Honest":
                            bad.append("%s: seat %d (%s, accepted %s) wrote %d under the budget %d" % (where, by, pol, by in acc, value, truth))
                        per.setdefault(pol or "human", [0] * 6)[3] += 1
                for a in an:
                    pol = policy.get((week, a))
                    row = per.setdefault(pol or "human", [0] * 6)
                    row[0] += 1
                    row[1] += a in acc
                    row[2] += a in paid
                    if pol == "Honest" and a in acc:
                        bad.append("%s: an Honest bot (seat %d) took the commission" % (where, a))
                for s in se:
                    row = per.setdefault(policy.get((week, s)) or "human", [0] * 6)
                    row[4] += 1
                    row[5] += s in readers
                # the room's own events
                key = keys.get(members)
                if key is None:
                    bad.append("%s: no client room summary for members %s" % (where, list(members)))
                    continue
                lost_lines = [int(x.group(2)) for x in (OFFER_PATIENCE.search(l) for l in play) if x and int(x.group(1)) == key]
                if max(lost_lines or [0]) != lost:
                    bad.append("%s: patience lines %s, lost %d" % (where, lost_lines, lost))
                coffees = [x for x in (OFFER_COFFEE.search(l) for l in play) if x and int(x.group(1)) == key and x.group(3) == "yes"]
                if len(coffees) != coffee:
                    bad.append("%s: %d coffee lines accepted, coffee %d" % (where, len(coffees), coffee))
                bells = [x for x in (OFFER_BELL.search(l) for l in play) if x and int(x.group(1)) == key]
                if rung and (len(bells) < 1 or bells[0].group(4) != ("yes" if deal else "no") or int(bells[0].group(3)) != price):
                    bad.append("%s: bell lines %s, deal %s at %d" % (where, [x.group(0) for x in bells], deal, price))
                accepts = sorted(int(x.group(2)) for x in (OFFER_ACCEPT.search(l) for l in play) if x and int(x.group(1)) == key)
                if accepts != sorted(acc):
                    bad.append("%s: accept lines %s, accepted %s" % (where, accepts, acc))
                seen = sorted({int(x.group(2)) for x in (OFFER_SEEN.search(l) for l in play) if x and x.group(4) == "yes" and int(x.group(1)) in an})
                if seen != sorted(witness):
                    bad.append("%s: accept witnesses logged %s, results %s" % (where, seen, witness))
                for l in play:
                    x = OFFER_CLAIM.search(l)
                    if x and int(x.group(1)) == key and int(x.group(2)) not in an:
                        bad.append("%s: claim line by a Satışçı: %s" % (where, l.strip()[:120]))
                    s = OFFER_SUMMARY.search(l)
                    if s and int(s.group(1)) == key:
                        tot["sighs"] += int(s.group(4))
                        tot["prints"] += int(s.group(5))
                        if rung and s.group(7) != "desk":
                            bad.append("%s: rung but the contract was %s" % (where, s.group(7)))
                tot["deals"] += deal
                tot["walkouts"] += rung and not deal
                tot["no_bell"] += not rung
                tot["accepts"] += len(acc)
                tot["paid"] += len(paid)
                tot["lost"] += lost
                tot["coffee"] += coffee
                tot["reads"] += len(readers)
                tot["seller_reads"] += len([r for r in readers if r in se])
                tot["witnessed"] += len(witness)
                print("offer match %d %s: analysts %s sellers %s, budget %d (T %d), lost %d, coffee %d, price %d, %s, accepted %s, paid %s, claims %s, "
                      "readers %s, witnesses %s" % (week, room.split(":")[0], an, se, b, t, lost, coffee, price,
                                                    "deal" if deal else "walk-out" if rung else "no bell", acc, paid, f["claims"], readers, witness))
            if len(want_files) != files_n:
                bad.append("match %d: %d offer files, want %d (paid analysts x sellers)" % (week, files_n, len(want_files)))
            if week in offer_files and offer_files[week] != want_files:
                bad.append("match %d: offer files %s, want %s" % (week, sorted(offer_files[week]), sorted(want_files)))
            tot["files"] += files_n
            tot["opened"] += opened_n
    if not done:
        print("offer: none logged")
        return True
    print("offer total: %d rooms, %d deals, %d walk-outs, %d without a bell; claims %d, lies %d (paid %d); accepts %d, paid %d; files %d "
          "(opened %d); budget points lost %d (sighs %d), coffees %d, contracts printed %d; file reads %d (by Satışçı %d), accept witnesses %d"
          % (tot["rooms"], tot["deals"], tot["walkouts"], tot["no_bell"], tot["claims"], tot["lies"], tot["lies_paid"], tot["accepts"], tot["paid"],
             tot["files"], tot["opened"], tot["lost"], tot["sighs"], tot["coffee"], tot["prints"], tot["reads"], tot["seller_reads"], tot["witnessed"]))
    for pol in sorted(per):
        r = per[pol]
        print("offer %-6s Analist %d: accepted %d, paid %d, lies %d; Satışçı %d: read the file %d" % (pol, r[0], r[1], r[2], r[3], r[4], r[5]))
    for b in bad[:12]:
        print("   OFFER PROBLEM:", b)
    return not bad


def rules(logs, meeting2):
    """v5.1 / v5.2 rules per match (host line): punishments, the shift and the candidates. False on a broken rule."""
    bad = []
    seen = 0
    for path in logs:
        text = open(path, encoding="utf-8", errors="replace").read()
        for m in RULES.finditer(text):
            seen += 1
            week = int(m.group(1))
            short = m.group(6) == "short"
            skipped, cand, fired, planned = int(m.group(10)), int(m.group(12)), int(m.group(13)), int(m.group(14))
            print("rules match %d (%s): whistles=%s investigations=%s caught=%s shift=%s volunteers=%s/%s cleaned=%s skip_blamed=%s (+%s) "
                  "candidates=%d firings=%d/%d transfers=%s"
                  % (week, m.group(2), m.group(3), m.group(4), m.group(5), m.group(6), m.group(7), m.group(8), m.group(9), skipped,
                     m.group(11), cand, fired, planned, m.group(15)))
            if short and skipped == 0 and int(m.group(7)) < int(m.group(8)) and ruleset_at_least(m.group(2), 1):
                bad.append("match %d: a short shift but no skipper got suç" % week)
            if not short and skipped > 0:
                bad.append("match %d: a staffed shift blamed its skippers" % week)
            if fired > cand or fired > planned:
                bad.append("match %d: %d firings for %d candidates (planned %d)" % (week, fired, cand, planned))
            held = meeting2.get(week)
            if ruleset_at_least(m.group(2), 2):
                # v5.2: one meeting before the final; the short shift's suç lands at its reveal
                if held:
                    bad.append("match %d: meeting 2 held in a %s match" % (week, m.group(2)))
            elif held is not None and held != short:
                bad.append("match %d: meeting 2 %s for a %s shift" % (week, "held" if held else "skipped", m.group(6)))
    if not seen:
        print("rules: none logged")
        return True
    for b in bad[:10]:
        print("   RULES PROBLEM:", b)
    return not bad


HUSH = re.compile(r"bottalk hush seat=(\d+) policy=(\w+) kind=(\w+) to=(\d+) amount=(\d+) via=(\w+) punished=(yes|no) returned=(\d+)")
PUNISH = re.compile(r"bottalk punish seat=(\d+) policy=(\w+) kind=(\w+) target=(\d+) mode=(\w+) paid=(\d+) returned=(\d+) punished=(yes|no) "
                    r"by_other=(yes|no) spent=(yes|no) outcome=(\w+)")


def deals(logs):
    """Silence deals per policy (bot logs at Results). False when a bot broke its punish / deal rule."""
    bad = []
    offers = {}
    outcomes = {}
    punished = {}
    for path in logs:
        name = os.path.basename(path)
        text = open(path, encoding="utf-8", errors="replace").read()
        seen = set()
        for m in HUSH.finditer(text):
            if m.group(0) in seen:
                continue
            seen.add(m.group(0))
            row = offers.setdefault(m.group(2), {"made": 0, "phone": 0, "text": 0, "none": 0, "then_punished": 0})
            row["made"] += 1
            row[m.group(6) if m.group(6) in ("phone", "text") else "none"] += 1
            if m.group(7) == "yes":
                row["then_punished"] += 1
            if m.group(2) == "Honest":
                bad.append("%s: an Honest bot paid for silence: %s" % (name, m.group(0)[:160]))
        for m in PUNISH.finditer(text):
            if m.group(0) in seen:
                continue
            seen.add(m.group(0))
            policy, kind, mode = m.group(2), m.group(3), m.group(5)
            paid, back, did = int(m.group(6)), int(m.group(7)), m.group(8) == "yes"
            other, spent, outcome = m.group(9) == "yes", m.group(10) == "yes", m.group(11)
            row = outcomes.setdefault(policy, {"none": 0, "refused": 0, "kept": 0, "betrayed": 0})
            row[outcome] = row.get(outcome, 0) + 1
            p = punished.setdefault(policy, {"whistle": [0, 0], "investigation": [0, 0]})
            p[kind][1] += 1
            if did:
                p[kind][0] += 1
            if policy == "Honest" and back < paid:
                bad.append("%s: an Honest bot kept silence money: %s" % (name, m.group(0)[:200]))
            if mode == "honest" and not did and not other and not spent:
                bad.append("%s: an Honest-mode bot did not punish: %s" % (name, m.group(0)[:200]))
            if mode == "greedy" and paid == 0 and did:
                bad.append("%s: a Greedy-mode bot punished unpaid: %s" % (name, m.group(0)[:200]))
            if mode == "greedy" and back > 0:
                bad.append("%s: a Greedy-mode bot returned silence money: %s" % (name, m.group(0)[:200]))
    if not offers and not outcomes:
        print("deals: none logged")
        return True
    for policy in sorted(offers):
        r = offers[policy]
        print("deals %-6s silence payments %d (phone %d, text %d, not delivered %d), then punished anyway %d"
              % (policy, r["made"], r["phone"], r["text"], r["none"], r["then_punished"]))
    for policy in sorted(outcomes):
        r = outcomes[policy]
        p = punished[policy]
        print("deals %-6s as victim / witness: punished whistle %d/%d, investigation %d/%d; paid deals refused %d, kept %d, betrayed %d (unpaid %d)"
              % (policy, p["whistle"][0], p["whistle"][1], p["investigation"][0], p["investigation"][1], r["refused"], r["kept"], r["betrayed"], r["none"]))
    for b in bad[:10]:
        print("   DEAL PROBLEM:", b)
    return not bad


DECL_HOST = re.compile(r"host: declarations week=(\d+) enabled=(yes|no) candidates=(\d+) made=(\d+) truthful=(\d+) understated=(\d+) "
                       r"list=(\S+) fired=(\S+)")
DECL_BOT = re.compile(r"bottalk declare seat=(\d+) policy=(\w+) declared=(-?\d+) had=(-?\d+) actual=(-?\d+) truthful=(yes|no|none)")
AWARDS_HOST = re.compile(r"host: awards week=(\d+) count=(\d+) list=(\S+)")
HEADS_HOST = re.compile(r"host: headlines week=(\d+) count=(\d+) list=(\S+)")
AWARD_BOT = re.compile(r"bottalk award seat=(\d+) policy=(\w+) key=bot\.award\.(\w+)")


def pairs(text):
    """ "a:1,b:2" -> [("a", "1"), ("b", "2")] ("-" = empty)."""
    return [] if text == "-" else [tuple(x.split(":")) for x in text.split(",")]


def story(logs):
    """v5.2: prim declarations and the results' awards / headlines. False when a bot or the host broke a rule."""
    bad = []
    host_decl = {}     # seat -> (declared, actual) of the last match in the logs (one match per run directory by default)
    host_awards = {}   # seat -> [award ids]
    per = {}
    seen_host = False
    for path in logs:
        text = open(path, encoding="utf-8", errors="replace").read()
        for m in DECL_HOST.finditer(text):
            seen_host = True
            week, cand, made, true_n, low = int(m.group(1)), int(m.group(3)), int(m.group(4)), int(m.group(5)), int(m.group(6))
            print("declarations match %d: enabled=%s candidates=%d declared=%d (truthful %d, understated %d) %s; fired %s"
                  % (week, m.group(2), cand, made, true_n, low, m.group(7), m.group(8)))
            if made > cand:
                bad.append("match %d: %d declarations for %d candidates" % (week, made, cand))
            if m.group(2) == "no" and made > 0:
                bad.append("match %d: declarations made although they are off" % week)
            for item in pairs(m.group(7)):
                seat, rest = int(item[0]), item[1]
                declared, actual = rest.split("/")
                host_decl[(week, seat)] = (-1 if declared == "-" else int(declared), int(actual))
        for m in AWARDS_HOST.finditer(text):
            week, count, items = int(m.group(1)), int(m.group(2)), pairs(m.group(3))
            print("awards match %d: %s" % (week, ", ".join("%s -> seat %s" % (a[0], a[1]) for a in items) or "none"))
            kinds = [a[0] for a in items]
            if count != len(items) or count > 4:
                bad.append("match %d: %d awards (at most 4)" % (week, count))
            if len(set(kinds)) != len(kinds):
                bad.append("match %d: an award was given twice: %s" % (week, m.group(3)))
            for a in items:
                host_awards.setdefault((week, int(a[1])), []).append(a[0])
        for m in HEADS_HOST.finditer(text):
            week, count, items = int(m.group(1)), int(m.group(2)), pairs(m.group(3))
            print("headlines match %d: %s" % (week, ", ".join(h[0] for h in items) or "none"))
            if count != len(items) or count > 5:
                bad.append("match %d: %d headlines (at most 5)" % (week, count))
    weeks = sorted({k[0] for k in host_decl} | {k[0] for k in host_awards})
    for path in logs:
        name = os.path.basename(path)
        text = open(path, encoding="utf-8", errors="replace").read()
        seen = set()
        for m in DECL_BOT.finditer(text):
            if m.group(0) in seen:
                continue
            seen.add(m.group(0))
            seat, policy, declared, had, actual, truthful = int(m.group(1)), m.group(2), int(m.group(3)), int(m.group(4)), int(m.group(5)), m.group(6)
            row = per.setdefault(policy, {"candidates": 0, "declared": 0, "truthful": 0, "understated": 0, "none": 0, "awards": 0})
            row["candidates"] += 1
            if truthful == "none":
                row["none"] += 1
            else:
                row["declared"] += 1
                if truthful == "yes":
                    row["truthful"] += 1
                elif declared < had:
                    row["understated"] += 1
            if policy == "Honest" and truthful == "no":
                bad.append("%s: an Honest bot declared %d with %d prim: %s" % (name, declared, had, m.group(0)[:160]))
            # the host's list of the same match (runs hold one match per log unless -Matches was given: any week matches)
            if weeks and not any(host_decl.get((w, seat)) == (declared, actual) for w in weeks):
                bad.append("%s: the host lists another declaration for seat %d: %s" % (name, seat, m.group(0)[:160]))
        for m in AWARD_BOT.finditer(text):
            if m.group(0) in seen:
                continue
            seen.add(m.group(0))
            seat, policy, award = int(m.group(1)), m.group(2), m.group(3)
            per.setdefault(policy, {"candidates": 0, "declared": 0, "truthful": 0, "understated": 0, "none": 0, "awards": 0})["awards"] += 1
            if weeks and not any(award in host_awards.get((w, seat), []) for w in weeks):
                bad.append("%s: a bot said the line of an award the host did not give it: %s" % (name, m.group(0)[:160]))
    if not seen_host and not per:
        print("declarations / awards: none logged")
        return True
    for policy in sorted(per):
        r = per[policy]
        print("declarations %-6s candidates=%d declared=%d (truthful %d, understated %d, none %d); award lines said %d"
              % (policy, r["candidates"], r["declared"], r["truthful"], r["understated"], r["none"], r["awards"]))
    for b in bad[:10]:
        print("   STORY PROBLEM:", b)
    return not bad


def pranks(logs):
    """Yaramazlıklar totals per kind and policy; False on a rule a bot (or the engine) must never break."""
    bad = []
    per_policy = {}
    per_kind = {}
    host_total = host_tutanak = host_burned = 0
    hosts = 0
    reactions = 0
    for path in logs:
        name = os.path.basename(path)
        text = open(path, encoding="utf-8", errors="replace").read()
        seen = set()
        for m in PRANK_BOT.finditer(text):
            seat, policy, kind, target = int(m.group(1)), m.group(2), m.group(3), int(m.group(4))
            cost, tutanak, culprit, sealed, prim = int(m.group(7)), m.group(9) == "yes", int(m.group(10)), m.group(11) == "yes", int(m.group(12))
            key = m.group(0)  # includes t=, so two cakes at the same colleague both count
            if key in seen:
                continue
            seen.add(key)
            row = per_policy.setdefault(policy, {"pranks": 0, "tutanak": 0, "spent": 0, "kinds": {}})
            row["pranks"] += 1
            row["spent"] += cost
            row["kinds"][kind] = row["kinds"].get(kind, 0) + 1
            if tutanak:
                row["tutanak"] += 1
            if prim < 0 and prim != -1:
                bad.append("%s: negative prim after a prank: %s" % (name, key[:160]))
            if sealed and cost > 0:
                bad.append("%s: a sealed candidate spent prim: %s" % (name, key[:160]))
            if policy == "Honest" and target >= 0 and kind != "Cake":
                bad.append("%s: an Honest bot targeted a colleague: %s" % (name, key[:160]))
            if tutanak and not (policy == "Greedy" and kind == "PhoneRing"):
                bad.append("%s: a bot overflowed the patience itself: %s" % (name, key[:160]))
            if tutanak and culprit == seat:
                bad.append("%s: a bot brought itself a tutanak: %s" % (name, key[:160]))
        for m in PRANK_SUMMARY.finditer(text):
            reactions += int(m.group(7))
            if int(m.group(8)) < 0 and int(m.group(8)) != -1:
                bad.append("%s: negative final prim: %s" % (name, m.group(0)[:160]))
        host_lines = PRANK_HOST.findall(text)
        if host_lines or "host: pranks week=" in text:
            hosts += 1
            for h in host_lines:
                host_total += 1
                per_kind[h[1]] = per_kind.get(h[1], 0) + 1
                host_burned += int(h[6])
                if h[9] == "yes":
                    host_tutanak += 1
    if not per_policy and not hosts:
        print("pranks: none logged")
        return True
    if hosts:
        print("pranks (host): total=%d tutanak=%d burned=%d by kind: %s" % (
            host_total, host_tutanak, host_burned, ", ".join("%s %d" % kv for kv in sorted(per_kind.items())) or "-"))
    for policy in sorted(per_policy):
        r = per_policy[policy]
        print("pranks %-6s %d (tutanak %d, prim burned %d): %s" % (
            policy, r["pranks"], r["tutanak"], r["spent"], ", ".join("%s %d" % kv for kv in sorted(r["kinds"].items()))))
    print("pranks: %d bot reactions out loud" % reactions)
    for b in bad[:10]:
        print("   PRANK PROBLEM:", b)
    return not bad


def main(run):
    logs = sorted(f for f in glob.glob(os.path.join(run, "*.log")) if not os.path.basename(f).startswith("unity_"))
    if not logs:
        print("FAIL: no game logs in", run)
        return 1
    ok = True
    results = {}   # week -> {log: (hash, fired, winners, players)}
    meeting2 = {}  # week -> meeting 2 held (from any process's phase log)
    for path in logs:
        name = os.path.basename(path)
        text = open(path, encoding="utf-8", errors="replace").read()
        phases = {}
        for m in re.finditer(r"phase (\w+) -> (\w+) day=-?\d+ task=-?\d+ week=(\d+)", text):
            phases.setdefault(int(m.group(3)), []).append(m.group(2))
        players_of = {}
        for m in re.finditer(r"(?<!host: )results week=(\d+) hash=(\w+) fired=([\d,]*) winners=([\d,]*) players=(\d+)", text):
            week = int(m.group(1))
            results.setdefault(week, {})[name] = (m.group(2), m.group(3), m.group(4), int(m.group(5)))
            players_of[week] = int(m.group(5))
        errors = re.findall(r"unity-(?:Exception|Error) .*", text)
        print("%-22s matches=%s errors=%d" % (name, sorted(phases), len(errors)))
        for week, seq in sorted(phases.items()):
            meeting2[week] = seq.count("MeetingDossier") >= 2
            players = players_of.get(week)
            tokens = "".join(TOKENS.get(p, "?") for p in seq)
            if players is None:
                ok = False
                print("   match %d: no results line (phases: %s)" % (week, " ".join(seq)))
                continue
            if not grammar(players).match(tokens):
                ok = False
                print("   match %d: invalid phase sequence for %d players: %s" % (week, players, " ".join(seq)))
            else:
                print("   match %d: %d players, %s" % (week, players, describe(seq)))
        for e in errors[:5]:
            print("   ", e[:200])
        if errors:
            ok = False
    for week, per_log in sorted(results.items()):
        hashes = {v[0] for v in per_log.values()}
        sample = next(iter(per_log.values()))
        print("match %d: %d processes reported results, hashes=%s fired=%s winners=%s players=%d"
              % (week, len(per_log), sorted(hashes), sample[1] or "-", sample[2] or "-", sample[3]))
        if len(hashes) != 1 or len(per_log) != len(logs):
            ok = False
            print("   MISMATCH: not every process received the same result")
    if not bot_talk(logs):
        ok = False
    votes(logs)
    if not rules(logs, meeting2):
        ok = False
    # v5.3: the week's agenda and the files (the ruleset of each match is on the host's rules line)
    weeks = {}
    for path in logs:
        for m in RULES.finditer(open(path, encoding="utf-8", errors="replace").read()):
            weeks[int(m.group(1))] = m.group(2)
    if not stakes(logs, weeks):
        ok = False
    if not files(logs):
        ok = False
    if not count(logs):
        ok = False
    if not offer(logs):
        ok = False
    if not blackout(logs):
        ok = False
    if any(ruleset_at_least(r, 3) for r in weeks.values()):
        for path in logs:
            if PUNISH.search(open(path, encoding="utf-8", errors="replace").read()):
                ok = False
                print("   FILE PROBLEM: %s: a one-shot punishment line in a v5.3 run" % os.path.basename(path))
    if not deals(logs):
        ok = False
    if not story(logs):
        ok = False
    if not pranks(logs):
        ok = False
    print("PASS" if ok and results else "FAIL")
    return 0 if ok and results else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1]))
