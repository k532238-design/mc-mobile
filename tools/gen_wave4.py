# -*- coding: utf-8 -*-
"""v2.9 — 매드 타이탄의 그림자(Wave 4) 데이터 병합.

MarvelCDB 공개 API(tools/data/wave4/*.json)의 수치를 그대로 쓰고,
이름·효과문은 ko_wave4_* 의 한국어 문구를 쓴다.

pack: mts(캠페인 박스) · hood(더 후드) · nebu(네뷸라) · warm(워 머신) · valk(발키리) · vision(비전)
"""
import json, os, sys, collections, re

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "..", "MarvelChampionsPC.Engine", "Data", "cards.json")
sys.path.insert(0, ROOT)
import ko_wave4_mts_player as MP
import ko_wave4_mts_enc as ME
import ko_wave4_mts_campaign as MC
import ko_wave4_hood as HD
import ko_wave4_nebu as NB
import ko_wave4_warm as WM
import ko_wave4_valk as VK
import ko_wave4_vision as VS
import ko_wave4_boost as BT

TYPE_MAP = {
    "hero": "Hero", "alter_ego": "AlterEgo", "ally": "Ally", "event": "Event",
    "upgrade": "Upgrade", "support": "Support", "resource": "Resource",
    "obligation": "Obligation", "villain": "Villain", "main_scheme": "MainScheme",
    "side_scheme": "SideScheme", "minion": "Minion", "treachery": "Treachery",
    "attachment": "Attachment", "environment": "Environment",
}

TRANS = {}
for mod in (MP, ME, MC, HD, NB, WM, VK, VS):
    TRANS.update(mod.CARDS)
# ★ 부스트 문단(한국어) — 카드 본문과 따로 둔다(CARD_RULES 2-6).
for code, text in BT.BOOST.items():
    TRANS.setdefault(code, {})["boostText"] = text

PACKS = ["mts", "hood", "nebu", "warm", "valk", "vision"]

# 메인 음모 B면이 숫자 코드로 내려오고 a 접미사가 A면(구성/셋업)이다.
# b 접미사 사본은 숫자 코드와 같은 카드의 다른 표기이므로 등록하지 않는다.
SKIP = {
    "21074b", "21075b", "21098b", "21099b", "21100b", "21114b", "21115b", "21138b", "21165b",
    "24004b", "24005b", "24006b",
}

# 셋업으로 바로 놓이는 카드(조우 덱에 섞지 않는다)
SETUP_CODES = {"21129", "21139a", "21100", "21187a"}

HEROES = [
    dict(key="spectrum", ko="스펙트럼", sub="모니카 램보", faction="지휘",
         hero="21001a", alter="21001b", deck="spectrum-leadership", obligation="21026",
         nemesis={"minion": "21027", "scheme": "21028"}, pack="mts"),
    dict(key="adam-warlock", ko="아담 워록", sub="아담 워록", faction="지휘",
         hero="21031a", alter="21031b", deck="adam-warlock-leadership", obligation="21066",
         nemesis={"minion": "21067", "scheme": "21068"}, pack="mts"),
    dict(key="nebula", ko="네뷸라", sub="네뷸라", faction="정의",
         hero="22001a", alter="22001b", deck="nebula-justice", obligation="22027",
         nemesis={"minion": "22028", "scheme": "22029"}, pack="nebu"),
    dict(key="war-machine", ko="워 머신", sub="제임스 로즈", faction="지휘",
         hero="23001a", alter="23001b", deck="war-machine-leadership", obligation="23028",
         nemesis={"minion": "23029", "scheme": "23030"}, pack="warm"),
    dict(key="valkyrie", ko="발키리", sub="브룬힐데", faction="공격",
         hero="25001a", alter="25001b", deck="valkyrie-aggression", obligation="25028",
         nemesis={"minion": "25029", "scheme": "25030"}, pack="valk"),
    dict(key="vision", ko="비전", sub="비전", faction="보호",
         hero="26001a", alter="26001b", deck="vision-protection", obligation="26028",
         nemesis={"minion": "26029", "scheme": "26030"}, pack="vision"),
]

DECKS = [
    ("spectrum-leadership", "스펙트럼 — 지휘", "21001a", [
        ("21002", 1), ("21003", 1), ("21004", 1), ("21005", 1), ("21006", 2),
        ("21007", 3), ("21008", 3), ("21009", 3), ("21010", 3),
        ("21011", 1), ("21012", 1), ("21013", 1), ("21014", 1), ("21015", 3),
        ("21016", 3), ("21017", 3), ("21018", 3),
        ("21019", 1), ("21020", 1), ("21021", 1), ("21022", 3),
    ]),
    ("adam-warlock-leadership", "아담 워록 — 4성향", "21031a", [
        ("21032", 1), ("21033", 1), ("21034", 1), ("21035", 1), ("21036", 2),
        ("21037", 2), ("21038", 3), ("21039", 2), ("21040", 2),
        ("21041", 1), ("21042", 1), ("21043", 1), ("21044", 1), ("21045", 1), ("21046", 1),
        ("21047", 1), ("21048", 1), ("21049", 1), ("21050", 1), ("21051", 1), ("21052", 1),
        ("21053", 1), ("21054", 1), ("21055", 1), ("21056", 1), ("21057", 1), ("21058", 1),
        ("21059", 1), ("21060", 1), ("21061", 1), ("21062", 1), ("21063", 1), ("21064", 1),
        ("21065", 1),
    ]),
    ("nebula-justice", "네뷸라 — 정의", "22001a", [
        ("22002", 1), ("22003", 1), ("22004", 2), ("22005", 1), ("22006", 1),
        ("22007", 2), ("22008", 2), ("22009", 2), ("22010", 3),
        ("22011", 1), ("22012", 1), ("22013", 1), ("22014", 3), ("22015", 3),
        ("22016", 1), ("22017", 1), ("22018", 3), ("22019", 2),
        ("22020", 1), ("22021", 1), ("22022", 2), ("22023", 2), ("22024", 1), ("22025", 1), ("22026", 1),
    ]),
    ("war-machine-leadership", "워 머신 — 지휘", "23001a", [
        ("23002", 1), ("23003", 1), ("23004", 1), ("23005", 2), ("23006", 1),
        ("23007", 1), ("23008", 2), ("23009", 2), ("23010", 2), ("23011", 2),
        ("23012", 1), ("23013", 1), ("23014", 1), ("23015", 1), ("23016", 3),
        ("23017", 3), ("23018", 3), ("23019", 3), ("23020", 2), ("23021", 1),
        ("23022", 1), ("23023", 1), ("23024", 1), ("23025", 1), ("23026", 1), ("23027", 1),
    ]),
    ("valkyrie-aggression", "발키리 — 공격", "25001a", [
        ("25002", 1), ("25003", 1), ("25004", 1), ("25005", 1), ("25006", 1),
        ("25007", 1), ("25008", 2), ("25009", 1), ("25010", 2), ("25011", 2), ("25012", 3),
        ("25013", 1), ("25014", 1), ("25015", 1), ("25016", 1), ("25017", 2),
        ("25018", 3), ("25019", 3), ("25020", 3), ("25021", 1), ("25022", 2),
        ("25023", 1), ("25024", 2), ("25025", 1), ("25026", 1), ("25027", 1),
    ]),
    ("vision-protection", "비전 — 보호", "26001a", [
        ("26002", 1), ("26003", 1), ("26004", 1), ("26005", 1), ("26006", 1),
        ("26007", 2), ("26008", 3), ("26009", 2), ("26010", 2), ("26011", 1), ("26012", 1),
        ("26013", 1), ("26014", 1), ("26015", 1), ("26016", 3), ("26017", 2),
        ("26018", 3), ("26019", 3), ("26020", 2), ("26021", 1),
        ("26022", 1), ("26023", 1), ("26024", 2), ("26025", 1), ("26026", 1), ("26027", 1),
    ]),
]

MODULES = [
    ("black_order", "블랙 오더", "Black Order", "black_order"),
    ("armies_of_titan", "타이탄의 군대", "Armies of Titan", "armies_of_titan"),
    ("children_of_thanos", "타노스의 자식들", "Children of Thanos", "children_of_thanos"),
    ("infinity_gauntlet", "인피니티 건틀렛", "Infinity Gauntlet", "infinity_gauntlet"),
    ("legions_of_hel", "헬의 군단", "Legions of Hel", "legions_of_hel"),
    ("frost_giants", "서리 거인", "Frost Giants", "frost_giants"),
    ("enchantress", "인챈트리스", "Enchantress", "enchantress"),
    ("beasty_boys", "야수 소년들", "Beasty Boys", "beasty_boys"),
    ("brothers_grimm", "그림 형제", "Brothers Grimm", "brothers_grimm"),
    ("crossfire_crew", "크로스파이어 크루", "Crossfire's Crew", "crossfire_crew"),
    ("mister_hyde", "미스터 하이드", "Mister Hyde", "mister_hyde"),
    ("ransacked_armory", "약탈당한 무기고", "Ransacked Armory", "ransacked_armory"),
    ("sinister_syndicate", "사악한 신디케이트", "Sinister Syndicate", "sinister_syndicate"),
    ("state_of_emergency", "긴급 상황", "State of Emergency", "state_of_emergency"),
    ("streets_of_mayhem", "약탈의 거리", "Streets of Mayhem", "streets_of_mayhem"),
    ("wrecking_crew_modular", "렉킹 크루 (모듈러)", "Wrecking Crew", "wrecking_crew_modular"),
    ("standard_ii", "표준 II", "Standard II", "standard_ii"),
    ("expert_ii", "전문가 II", "Expert II", "expert_ii"),
]

SCENARIOS = [
    dict(key="ebony_maw", ko="에보니 모", en="Ebony Maw", set="ebony_maw", pack="mts",
         villain={"normal": ["21071", "21072"], "expert": ["21072", "21073"]},
         main=[{"code": "21074", "threat": 6, "esc": 1, "lose": False},
               {"code": "21075", "threat": 9, "esc": 1, "lose": True}],
         fixedModules=["black_order", "armies_of_titan"], after="ronan"),
    dict(key="tower_defense", ko="타워 디펜스", en="Tower Defense", set="tower_defense", pack="mts",
         villain={"normal": ["21092", "21093"], "expert": ["21093", "21094"]},
         main=[{"code": "21098", "threat": 6, "esc": 1, "lose": False},
               {"code": "21099", "threat": 6, "esc": 1, "lose": False}],
         fixedModules=["armies_of_titan"], after="ebony_maw"),
    dict(key="thanos", ko="타노스", en="Thanos", set="thanos", pack="mts",
         villain={"normal": ["21111", "21112"], "expert": ["21112", "21113"]},
         main=[{"code": "21114", "threat": 12, "esc": 1, "lose": False},
               {"code": "21115", "threat": 12, "esc": 1, "lose": True}],
         fixedModules=["black_order", "children_of_thanos"], after="tower_defense"),
    dict(key="hela", ko="헬라", en="Hela", set="hela", pack="mts",
         villain={"normal": ["21136a", "21137a"], "expert": ["21137a"]},
         main=[{"code": "21138", "threat": 18, "esc": 1, "lose": True}],
         fixedModules=["legions_of_hel", "frost_giants"], after="thanos"),
    dict(key="loki", ko="로키", en="Loki", set="loki", pack="mts",
         villain={"normal": ["21160"], "expert": ["21162"]},
         main=[{"code": "21165", "threat": 12, "esc": 1, "lose": True}],
         fixedModules=["enchantress", "frost_giants"], after="hela"),
    dict(key="the_hood", ko="더 후드", en="The Hood", set="the_hood", pack="hood",
         villain={"normal": ["24001", "24002"], "expert": ["24002", "24003"]},
         main=[{"code": "24004", "threat": 5, "esc": 1, "lose": False},
               {"code": "24005", "threat": 8, "esc": 1, "lose": False},
               {"code": "24006", "threat": 10, "esc": 1, "lose": True}],
         fixedModules=[], after="loki"),
]


def res_list(c):
    out = []
    for key, name in (("resource_energy", "energy"), ("resource_mental", "mental"),
                      ("resource_physical", "physical"), ("resource_wild", "wild")):
        n = c.get(key) or 0
        out.extend([name] * int(n))
    return out


def num(c, name, default=0):
    v = c.get(name)
    return default if v is None else int(v)


def clean_text(s):
    if not s:
        return ""
    s = s.replace("<p>", "").replace("</p>", "")
    s = re.sub(r'<span class="icon-([a-z_]+)" title="[^"]*"></span>', r"[\1]", s)
    s = re.sub(r'<b class="card-traits"><i>([^<]+)</i></b>', r"[[\1]]", s)
    s = re.sub(r'<b class="card-traits">\s*<i>([^<]+)</i>\s*</b>', r"[[\1]]", s)
    return s.strip()


def split_boost(c):
    text = c.get("text") or ""
    if "<hr />" not in text:
        return clean_text(text), ""
    head, tail = text.split("<hr />", 1)
    tail = clean_text(tail)
    if "[star]" not in tail:
        return clean_text(text), ""
    return clean_text(head), tail


def build_entry(c, tr):
    e = collections.OrderedDict()
    code = c["code"]
    e["code"] = code
    e["ko"] = tr.get("ko") or c["name"]
    e["en"] = c["name"]
    stage = tr.get("stage", c.get("stage") or "")
    e["stage"] = "" if stage == "" else stage
    e["type"] = TYPE_MAP[c["type_code"]]
    e["set"] = c.get("card_set_code") or ""
    faction = c.get("faction_code") or "encounter"
    e["faction"] = faction
    cost = tr["cost"] if "cost" in tr else (-1 if c.get("cost") is None else int(c["cost"]))
    e["cost"] = cost
    e["atk"] = num(c, "attack")
    e["thw"] = num(c, "thwart")
    e["def"] = num(c, "defense")
    e["hp"] = num(c, "health")
    e["rec"] = num(c, "recover")
    e["sch"] = num(c, "scheme")
    e["threat"] = num(c, "threat")
    e["baseThreat"] = num(c, "base_threat")
    e["esc"] = num(c, "escalation_threat")
    e["boost"] = num(c, "boost")
    e["hand"] = num(c, "hand_size")
    e["hazard"] = num(c, "hazard")
    e["accel"] = 0
    e["qty"] = max(1, num(c, "quantity", 1))
    en_text, en_boost = split_boost(c)
    text_ko = tr.get("text", "")
    if not text_ko and en_text:
        text_ko = en_text
    # [star] 아이콘 뒤 효과 머리말은 반드시 줄을 바꾼다(CARD_RULES 2-3).
    text_ko = text_ko.replace("[star] <b>", "[star]\n<b>")
    text_ko = re.sub(r"\n?\([^()]*네메시스 하수인\.?\)", "", text_ko)
    text_ko = text_ko.replace("([boost])", "[boost]")
    e["text"] = text_ko
    e["textEn"] = en_text
    e["traits"] = tr.get("traits") or c.get("traits") or ""
    e["res"] = res_list(c)
    e["flavor"] = tr.get("flavor", "")
    e["deckLimit"] = tr.get("deckLimit", 1 if c.get("is_unique") else 3)
    if c.get("is_unique"):
        e["unique"] = True
    raw = c.get("text") or ""
    if tr.get("guard") or re.search(r"(^|\n|\. )Guard\.", raw):
        e["guard"] = True
    if tr.get("surge") or re.search(r"(^|\n|\. )Surge\.", raw):
        e["surge"] = True
    if tr.get("maxOne") or "Max 1 per player" in raw:
        e["maxOne"] = True
    if tr.get("permanent") or "Permanent." in raw:
        e["permanent"] = True
    if tr.get("quickstrike") or "Quickstrike." in raw:
        e["quickstrike"] = True
    if tr.get("piercing") or re.search(r"(^|\n|\. )Piercing\.", raw):
        e["piercing"] = True
    if tr.get("ranged") or re.search(r"(^|\n|\. )Ranged\.", raw):
        e["ranged"] = True
    if tr.get("restricted") or "Restricted." in raw:
        e["restricted"] = True
    inc = tr.get("incite") or 0
    if not inc:
        m = re.search(r"Incite (\d+)", raw)
        if m:
            inc = int(m.group(1))
        elif "Incite" in raw:
            inc = 1
    if inc:
        e["incite"] = inc
    ret = tr.get("retaliate") or 0
    if not ret:
        m = re.search(r"Retaliate (\d+)", raw)
        if m:
            ret = int(m.group(1))
    if ret:
        e["retaliate"] = ret
    counters = tr.get("counters")
    if counters:
        n, name = counters
        if n:
            e["defaultCounters"] = n
        e["counterName"] = name
    boost = tr.get("boostText") or en_boost
    if boost:
        boost = re.sub(r"^\[star\]\s*<b>부스트</b>\s*:\s*", "", boost).strip()
        boost = re.sub(r"^<b>Boost</b>\s*:\s*", "", boost).strip()
        boost = re.sub(r"^<b>부스트</b>\s*:\s*", "", boost).strip()
        boost = re.sub(r"^\[star\]\s*", "", boost).strip()
        boost = boost.replace("([boost])", "[boost]")
        e["boostText"] = boost
    if (c.get("card_set_code") or "") == "mts_campaign":
        e["campaignOnly"] = True
    return e


# ── 발키리/비전처럼 API에 없는 면(수동 등록) ──────────────────────────
EXTRA = [
    # 비전의 밀도 형태 '밀집' 면 — API 는 '투과'(26002)만 내려 주고 밀집 면은 코드만 없다.
    dict(code="26002b", name="Dense", type_code="upgrade", card_set_code="vision",
         faction_code="hero", cost=0, quantity=1, traits="",
         text="Mass form. Permanent.\nWhile in hero form, Vision gets +2 ATK and +2 DEF.\n<b>Response</b>: After you change to this mass form, draw 1 card.",
         imagesrc="/bundles/cards/26002b.png"),
]


def main():
    db = json.load(open(DATA, encoding="utf-8"), object_pairs_hook=collections.OrderedDict)
    cards = db["cards"]
    api = collections.OrderedDict()
    for pack in PACKS:
        for c in json.load(open(os.path.join(ROOT, "data", "wave4", pack + ".json"), encoding="utf-8")):
            api[c["code"]] = c
            lc = c.get("linked_card") or {}
            if lc.get("code") and lc["code"] not in api:
                api[lc["code"]] = lc
    for c in EXTRA:
        api[c["code"]] = c

    added, missing = [], []
    for code, c in api.items():
        if code in SKIP or code in cards:
            continue
        tr = TRANS.get(code)
        if tr is None:
            missing.append(code + " " + c.get("name", ""))
            continue
        cards[code] = build_entry(c, tr)
        added.append(code)

    # ── 영웅 덱
    heroes = {h["key"] for h in db["herodecks"]}
    for h in HEROES:
        if h["key"] in heroes:
            continue
        e = collections.OrderedDict()
        for k in ("key", "ko", "sub", "faction", "hero", "alter", "deck", "obligation"):
            e[k] = h[k]
        e["nemesis"] = collections.OrderedDict([("minion", h["nemesis"]["minion"]), ("scheme", h["nemesis"]["scheme"])])
        e["pack"] = h["pack"]
        db["herodecks"].append(e)

    # ── 추천 기본 덱
    for key, ko, hero, entries in DECKS:
        if key in db["decks"]:
            continue
        total = sum(n for _, n in entries)
        if total != 40:
            raise SystemExit("덱 장수 오류: %s = %d장" % (key, total))
        for code, _ in entries:
            if code not in cards:
                raise SystemExit("덱 카드 누락: %s %s" % (key, code))
        db["decks"][key] = collections.OrderedDict([
            ("ko", ko),
            ("entries", [collections.OrderedDict([("code", c), ("n", n)]) for c, n in entries]),
        ])
        print("deck %s: %d장" % (key, total))

    # ── 모듈러
    have_mod = {m["key"] for m in db["modules"]}
    for key, ko, en, setcode in MODULES:
        if key in have_mod:
            continue
        ent = []
        for code, c in sorted(cards.items()):
            if c.get("set") != setcode:
                continue
            if c.get("type") in ("Villain", "MainScheme"):
                continue
            if code in SETUP_CODES:
                continue
            ent.append(collections.OrderedDict([("code", code), ("n", max(1, int(c.get("qty", 1))))]))
        db["modules"].append(collections.OrderedDict([("key", key), ("ko", ko), ("en", en), ("entries", ent)]))

    # ── 시나리오
    scar = {s["key"] for s in db["scenarios"]}
    for s in SCENARIOS:
        if s["key"] in scar:
            continue
        entries = []
        for code, c in sorted(cards.items()):
            if c.get("set") != s["set"]:
                continue
            if c.get("type") in ("Villain", "MainScheme"):
                continue
            if code in SETUP_CODES:
                continue
            entries.append(collections.OrderedDict([("code", code), ("n", max(1, int(c.get("qty", 1))))]))
        ent = collections.OrderedDict()
        ent["key"] = s["key"]
        ent["ko"] = s["ko"]
        ent["en"] = s["en"]
        ent["set"] = s["set"]
        ent["pack"] = s["pack"]
        ent["recommend"] = s["fixedModules"][0] if s["fixedModules"] else ""
        ent["visibleBeforeUnlock"] = False
        ent["unlockAfter"] = s["after"]
        ent["fixedModules"] = s["fixedModules"]
        ent["villain"] = collections.OrderedDict([
            ("normal", s["villain"]["normal"]),
            ("expert", s["villain"]["expert"]),
        ])
        ent["main"] = s["main"]
        ent["modules"] = s["fixedModules"]
        ent["entries"] = entries
        db["scenarios"].append(ent)

    json.dump(db, open(DATA, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    with open(os.path.join(ROOT, "data", "wave4", "newcodes.txt"), "w") as f:
        f.write("\n".join(added))
    print("cards added:", len(added), "/ total", len(cards))
    if missing:
        print("번역 누락:", len(missing))
        for m in missing[:20]:
            print("   ", m)
    print("scenarios:", len(db["scenarios"]), "modules:", len(db["modules"]), "heroes:", len(db["herodecks"]))


if __name__ == "__main__":
    main()
