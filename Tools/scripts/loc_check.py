"""Localisation check for the v5 play UI (UI/Play: PlayUi, PlayText, PlayBlocks, TapeDeck; UI/Office: the office layer;
UI/Meeting: the meeting room layer).

    python -I Tools/scripts/loc_check.py            # check, exit code 1 on problems

Checks (Game/Assets/StreamingAssets/Localization):
  * tr.v5.json / en.v5.json are JSON objects of strings with identical key sets and no empty values;
  * every {0}.. placeholder of a key appears in both languages;
  * every key literal used by UI/Play, UI/Office and UI/Meeting (PlayText.T/F prefix "v5.", Loc.T/F literals) resolves in both languages
    (merged like Loc.Load: <lang>.json + every <lang>.<area>.json);
  * enum-derived families exist for every enum value: phase./hint. (LinePhase), fail. (LineFailure), verb. (LineVerb),
    decision./fire.decision. (FiringDecision), blame. (BlameReason), phone.log_missed. (CallEndReason),
    task.<id>.name/choice.0/choice.1, vote.todo.<vote phase>;
  * v5 bot talk: every line key of LineBotLines (Core/Line/Engine/LineBotTalk.cs) exists in both languages with exactly
    the placeholders its argument signature gives ({0}.. one per argument);
  * v5.2 story: award.<id>.name / .text for every LineAwards id and the headline keys of every LineHeadlines id
    (Core/Line/Engine/LineStory.cs), and the lobby's talk-time option (lobby.talk.<id>, lobby.talk.note.<id>);
  * v5.3: the week's agenda (stakes.<task id>.<small|normal|big>, one {0} each), the file states (files.state.<LineFileState>)
    and the projector's stamp of every dossier line the files rules can produce (projector.kind.<DossierKind>);
  * Turkish: no case suffix glued to a placeholder ("{0}'e", "{0}'in"): names and colours stand alone.
"""
import glob
import json
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
LOC = os.path.join(ROOT, "Game", "Assets", "StreamingAssets", "Localization")
PLAY = [os.path.join(ROOT, "Game", "Assets", "Game", "Scripts", "UI", d) for d in ("Play", "Office", "Meeting")]
ENUMS = os.path.join(ROOT, "Game", "Assets", "Game", "Core", "Line", "Contracts", "LineEnums.cs")
BOT_LINES = os.path.join(ROOT, "Game", "Assets", "Game", "Core", "Line", "Engine", "LineBotTalk.cs")
STORY = os.path.join(ROOT, "Game", "Assets", "Game", "Core", "Line", "Engine", "LineStory.cs")
# v5.2 story keys that hang off an award / headline id (StoryText.cs)
AWARD_EXTRA = ["v5.award.sellout.how.%d" % i for i in range(4)] + ["v5.award.robber.text_many", "v5.award.robber.text_none", "v5.award.loyal.text_shred"]
HEADLINE_KEYS = {"deal": ["deal.0", "deal.1", "deal.2", "deal.3"], "bonus": ["bonus", "bonus_two"],
                 "firing": ["firing", "firing_none", "firing_true", "firing_true_later", "firing_lie"], "crisis": ["crisis", "crisis_tie"], "transfer": ["transfer"],
                 "shred": ["shred"], "snip": ["snip", "snip_two"]}
TALK_IDS = ["short", "normal", "long"]
EMPTY_OK = {"v5.hint.None"}
TASK_IDS = ["client_bonus", "petty_cash", "weekend_shift"]
# office keys built from an enum / id: office.use.<DeskTarget>, office.app.<app id>, office.task_where.<task id>,
# office.goto.<task id> (the Görev app's shortcut to the task's desk object)
OFFICE_FAMILIES = {"office.use.": ["Monitor", "Phone", "Board", "Chair", "Mug", "Drawer", "Nameplate", "CashBox", "Roster"],
                   "office.app.": ["task", "transfer", "messages", "calls", "rules"],
                   "office.task_where.": ["petty_cash", "weekend_shift", "whistle"],
                   "office.goto.": ["petty_cash", "weekend_shift", "whistle"],
                   "office.look.": ["petty_cash", "weekend_shift"]}
FAMILIES = {"phase.": "LinePhase", "hint.": "LinePhase", "fail.": "LineFailure", "verb.": "LineVerb",
            "decision.": "FiringDecision", "fire.decision.": "FiringDecision", "blame.": "BlameReason",
            "phone.log_missed.": "CallEndReason"}
# Loc keys of the shared tables (not "v5.") that the play UI uses on purpose
SHARED = {"common.nobody", "line.system.name"}


def load(path):
    with open(path, encoding="utf-8") as f:
        data = json.load(f)
    if not isinstance(data, dict) or not all(isinstance(v, str) for v in data.values()):
        raise ValueError(path + ": not an object of strings")
    return data


def merged(lang):
    table = load(os.path.join(LOC, lang + ".json"))
    for p in sorted(glob.glob(os.path.join(LOC, lang + ".*.json"))):
        table.update(load(p))
    return table


def enum_values(name):
    src = open(ENUMS, encoding="utf-8").read()
    m = re.search(r"enum %s\s*:\s*\w+\s*\{(.*?)\}" % name, src, re.S)
    body = re.sub(r"///.*", "", m.group(1))
    return re.findall(r"^\s*(\w+)\s*=", body, re.M)


def main():
    problems = []
    tr, en = load(os.path.join(LOC, "tr.v5.json")), load(os.path.join(LOC, "en.v5.json"))
    for a, b, la, lb in ((tr, en, "tr", "en"), (en, tr, "en", "tr")):
        for k in sorted(set(a) - set(b)):
            problems.append("only in %s.v5.json: %s" % (la, k))
    for k in sorted(set(tr) & set(en)):
        if (not tr[k] or not en[k]) and k not in EMPTY_OK:
            problems.append("empty value: " + k)
        if set(re.findall(r"\{\d+\}", tr[k])) != set(re.findall(r"\{\d+\}", en[k])):
            problems.append("placeholders differ: " + k)
    mt, me = merged("tr"), merged("en")
    used = set()
    for f in [g for d in PLAY for g in glob.glob(os.path.join(d, "*.cs"))]:
        s = open(f, encoding="utf-8").read()
        for m in re.finditer(r'(Loc\.)?\b(?:T|F|TOr|Has)\(\s*"([a-z][a-z0-9_.]*)"', s):
            key = m.group(2)
            if key.endswith("."):
                continue
            used.add(key if m.group(1) else "v5." + key)
        # keys chosen by a ternary inside PlayText.T/F calls: T(cond ? "a.b" : "a.c")
        for m in re.finditer(r'\b(?:T|F)\([^;]*?\?\s*"([a-z][a-z0-9_.]*)"\s*:\s*"([a-z][a-z0-9_.]*)"', s):
            used.update("v5." + g for g in m.groups())
    for k in sorted(used):
        if k in SHARED or k.startswith("v5.") or k.startswith("rec."):
            for lang, table in (("tr", mt), ("en", me)):
                if k not in table:
                    problems.append("missing key (%s): %s" % (lang, k))
    for prefix, enum in FAMILIES.items():
        for v in enum_values(enum):
            k = "v5." + prefix + v
            if k not in tr or k not in en:
                problems.append("missing enum key: " + k)
    for ph in ("MeetingVote", "CrisisVote", "FinalVote"):
        k = "v5.vote.todo." + ph
        if k not in tr or k not in en:
            problems.append("missing vote key: " + k)
    for prefix, ids in OFFICE_FAMILIES.items():
        for i in ids:
            k = "v5." + prefix + i
            if k not in tr or k not in en:
                problems.append("missing office key: " + k)
    for t in TASK_IDS:
        for suffix in ("name", "choice.0", "choice.1"):
            k = "v5.task.%s.%s" % (t, suffix)
            if k not in tr or k not in en:
                problems.append("missing task key: " + k)
    # v5 bot talk: the line catalogue (key -> argument signature)
    bot = re.findall(r'\{\s*"(bot\.[a-z0-9_.]+)",\s*"([pn]*)"\s*\}', open(BOT_LINES, encoding="utf-8").read())
    if len(bot) < 50:
        problems.append("bot line catalogue not found (%d keys)" % len(bot))
    for key, sig in bot:
        k = "v5." + key
        want = set("{%d}" % i for i in range(len(sig)))
        for lang, table in (("tr", tr), ("en", en)):
            if k not in table:
                problems.append("missing bot line (%s): %s" % (lang, k))
            elif set(re.findall(r"\{\d+\}", table[k])) != want:
                problems.append("bot line placeholders (%s): %s needs %s" % (lang, k, sorted(want)))
    # v5.2: the results' story (awards, headlines) and the lobby's talk-time option
    story = open(STORY, encoding="utf-8").read()
    ids = re.findall(r'static readonly string\[\] Ids = \{([^}]*)\}', story)
    awards = [x for x in re.findall(r'"([a-z_]*)"', ids[0]) if x] if len(ids) >= 2 else []
    heads = [x for x in re.findall(r'"([a-z_]*)"', ids[1]) if x] if len(ids) >= 2 else []
    if len(awards) < 10 or sorted(heads) != sorted(HEADLINE_KEYS):
        problems.append("story ids not found (%d awards, headlines %s)" % (len(awards), heads))
    wanted = ["v5.award.%s.%s" % (a, s) for a in awards for s in ("name", "text")] + AWARD_EXTRA
    wanted += ["v5.bot.award." + a for a in awards]
    wanted += ["v5.headline." + k for h in heads for k in HEADLINE_KEYS.get(h, [])]
    for k in wanted:
        if k not in tr or k not in en:
            problems.append("missing story key: " + k)
    for i in TALK_IDS:
        for k in ("lobby.talk." + i, "lobby.talk.note." + i):
            if k not in mt or k not in me:
                problems.append("missing talk-time key: " + k)
    # v5.3: the week's agenda, the file states, the projector's stamps
    for t in TASK_IDS:
        for level in ("small", "normal", "big"):
            k = "v5.stakes.%s.%s" % (t, level)
            for lang, table in (("tr", tr), ("en", en)):
                if k not in table:
                    problems.append("missing stakes key (%s): %s" % (lang, k))
                elif set(re.findall(r"\{\d+\}", table[k])) != {"{0}"}:
                    problems.append("stakes key needs exactly {0} (%s): %s" % (lang, k))
    for v in enum_values("LineFileState"):
        k = "v5.files.state." + v
        if k not in tr or k not in en:
            problems.append("missing file state key: " + k)
    for v in enum_values("DossierKind"):
        k = "v5.projector.kind." + v
        # (the legacy rules' whistle / investigation show under the opened file's stamp)
        if v not in ("Whistle", "Investigation") and (k not in tr or k not in en):
            problems.append("missing projector stamp key: " + k)
    # Turkish: a case suffix never follows a name / colour placeholder
    for k in sorted(tr):
        if re.search(r"\{\d+\}['\u2019]", tr[k]):
            problems.append("suffix after a placeholder (tr): " + k)
    for p in problems:
        print("FAIL", p)
    print("loc_check: %d keys per language, %d used literals, %d bot lines, %s" % (len(tr), len(used), len(bot), "OK" if not problems else "%d problem(s)" % len(problems)))
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
