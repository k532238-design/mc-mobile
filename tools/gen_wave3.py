# -*- coding: utf-8 -*-
"""v2.6 — 갤럭시의 수배자들(gmw) + 스타로드·가모라·드랙스·베놈 데이터 병합.

MarvelCDB 공개 API(tools/data/wave3/*.json)의 수치를 그대로 쓰고,
이름·효과문은 ko_wave3_* 의 한국어 문구를 쓴다.
"""
import json, os, sys, collections, re

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "..", "MarvelChampionsPC.Engine", "Data", "cards.json")
sys.path.insert(0, ROOT)
import ko_wave3_gmw_player as GP
import ko_wave3_gmw_enc as GE
import ko_wave3_stld as ST
import ko_wave3_gam as GA
import ko_wave3_drax as DR
import ko_wave3_vnm as VN

TYPE_MAP = {
    "hero": "Hero", "alter_ego": "AlterEgo", "ally": "Ally", "event": "Event",
    "upgrade": "Upgrade", "support": "Support", "resource": "Resource",
    "obligation": "Obligation", "villain": "Villain", "main_scheme": "MainScheme",
    "side_scheme": "SideScheme", "minion": "Minion", "treachery": "Treachery",
    "attachment": "Attachment", "environment": "Environment",
}

TRANS = {}
for mod in (GP, GE, ST, GA, DR, VN):
    TRANS.update(mod.CARDS)

PACKS = ["gmw", "stld", "gam", "drax", "vnm"]
# 셋업으로 바로 놓이는 카드(조우 덱에 섞지 않는다)
SETUP_CODES = {"16063", "16085a", "16085b", "16093", "16108", "16142", "16149"}
CAMPAIGN_SETS = {"the_market"}          # 캠페인(시장)에서만 덱에 넣는 카드

HEROES = [
    dict(key="groot", ko="그루트", sub="그루트", faction="보호",
         hero="16001a", alter="16001b", deck="groot-protection", obligation="16025",
         nemesis={"minion": "16027", "scheme": "16026"}, pack="gmw"),
    dict(key="rocket", ko="로켓 라쿤", sub="로켓", faction="공격",
         hero="16029a", alter="16029b", deck="rocket-aggression", obligation="16053",
         nemesis={"minion": "16055", "scheme": "16054"}, pack="gmw"),
    dict(key="star-lord", ko="스타로드", sub="피터 퀼", faction="지휘",
         hero="17001a", alter="17001b", deck="star-lord-leadership", obligation="17024",
         nemesis={"minion": "17026", "scheme": "17025"}, pack="stld"),
    dict(key="gamora", ko="가모라", sub="가모라", faction="공격",
         hero="18001a", alter="18001b", deck="gamora-aggression", obligation="18024",
         nemesis={"minion": "18026", "scheme": "18025"}, pack="gam"),
    dict(key="drax", ko="드랙스", sub="아서 더글라스", faction="보호",
         hero="19001a", alter="19001b", deck="drax-protection", obligation="19025",
         nemesis={"minion": "19027", "scheme": "19026"}, pack="drax"),
    dict(key="venom", ko="베놈", sub="플래시 톰슨", faction="정의",
         hero="20001a", alter="20001b", deck="venom-justice", obligation="20023",
         nemesis={"minion": "20025", "scheme": "20024"}, pack="vnm"),
]

DECKS = [
    ("groot-protection", "그루트 — 보호", "16001a", [
        ("16002", 2), ("16003", 2), ("16004", 2), ("16005", 3), ("16006", 1),
        ("16007", 1), ("16008", 1), ("16009", 1), ("16010", 1), ("16011", 1),
        ("16012", 1), ("16013", 3), ("16014", 3), ("16015", 2), ("16016", 3),
        ("16017", 3), ("16018", 2),
        ("16024", 2), ("16047", 1), ("16048", 1), ("16049", 1), ("16050", 1), ("16051", 1), ("16052", 1),
    ]),
    ("rocket-aggression", "로켓 라쿤 — 공격", "16029a", [
        ("16030", 2), ("16031", 2), ("16032", 1), ("16033", 2), ("16034", 2),
        ("16035", 1), ("16036", 1), ("16037", 1), ("16038", 2), ("16039", 1),
        ("16040", 1), ("16041", 2), ("16042", 3), ("16043", 3), ("16044", 2),
        ("16045", 3), ("16046", 3),
        ("16019", 1), ("16020", 1), ("16021", 1), ("16022", 1), ("16023", 1), ("16024", 2), ("16052", 1),
    ]),
    ("star-lord-leadership", "스타로드 — 지휘", "17001a", [
        ("17002", 1), ("17003", 3), ("17004", 2), ("17005", 3), ("17006", 1),
        ("17007", 2), ("17008", 1), ("17009", 1), ("17010", 1),
        ("17011", 1), ("17012", 1), ("17013", 1), ("17014", 3), ("17015", 3),
        ("17016", 2), ("17017", 3), ("17018", 2), ("17019", 3),
        ("17020", 1), ("17021", 1), ("17022", 1), ("17023", 3),
    ]),
    ("gamora-aggression", "가모라 — 공격", "18001a", [
        ("18002", 1), ("18003", 2), ("18004", 2), ("18005", 2), ("18006", 2),
        ("18007", 2), ("18008", 1), ("18009", 2), ("18010", 1),
        ("18011", 1), ("18012", 3), ("18013", 3), ("18014", 2), ("18017", 2), ("18018", 1),
        ("18019", 1), ("18020", 3), ("18021", 1), ("18022", 1), ("18023", 1), ("18032", 3),
        ("01052", 3),   # 코어 공격 카드로 40장을 채운다(성향 유지)
    ]),
    ("drax-protection", "드랙스 — 보호", "19001a", [
        ("19002", 1), ("19003", 2), ("19004", 2), ("19005", 2), ("19006", 2),
        ("19007", 2), ("19008", 1), ("19009", 1), ("19010", 1), ("19011", 1),
        ("19012", 1), ("19013", 1), ("19014", 2), ("19015", 3), ("19016", 3),
        ("19017", 3), ("19018", 3), ("19019", 2),
        ("19020", 1), ("19021", 3), ("19022", 1), ("19023", 1), ("19024", 1),
    ]),
    ("venom-justice", "베놈 — 정의", "20001a", [
        ("20002", 2), ("20003", 2), ("20004", 1), ("20005", 3), ("20006", 2),
        ("20007", 1), ("20008", 1), ("20009", 1), ("20010", 2),
        ("20011", 1), ("20012", 3), ("20013", 3), ("20014", 2), ("20015", 3),
        ("20016", 1), ("20017", 1), ("20018", 1), ("20019", 1), ("20020", 3),
        ("20021", 3), ("20022", 3),
    ]),
]

MODULES = [
    ("band_of_badoon", "바둔 부대", "Band of Badoon", ["16117", "16118", "16119", "16120", "16121"]),
    ("galactic_artifacts", "은하계 유물", "Galactic Artifacts",
     ["16122", "16123", "16124", "16125", "16126", "16127", "16128", "16129", "16130"]),
    ("kree_militant", "크리 군인", "Kree Militants", ["16131", "16132", "16133", "16134"]),
    ("menagerie_medley", "동물원 메들리", "Menagerie Medley", ["16135", "16136", "16137"]),
    ("space_pirates", "우주 해적", "Space Pirates", ["16138", "16139", "16140", "16141"]),
    ("ship_command", "함선 지휘", "Ship Command",
     ["16142", "16143", "16144", "16145", "16146", "16147", "16148"]),
]

SCENARIOS = [
    dict(key="drang", ko="바둔 형제단", en="Brotherhood of Badoon", set="brotherhood_of_badoon",
         villain={"normal": ["16058", "16059"], "expert": ["16059", "16060"]},
         main=[{"code": "16061b", "threat": 8, "esc": 1, "lose": False},
               {"code": "16062b", "threat": 8, "esc": 1, "lose": True}],
         fixedModules=["ship_command", "band_of_badoon"], after="kang"),
    dict(key="collector1", ko="박물관 잠입", en="Infiltrate the Museum", set="infiltrate_the_museum",
         villain={"normal": ["16070", "16071"], "expert": ["16071", "16072"]},
         main=[{"code": "16073b", "threat": 10, "esc": 1, "lose": True}],
         fixedModules=["galactic_artifacts", "menagerie_medley"], after="drang"),
    dict(key="collector2", ko="박물관 탈출", en="Escape the Museum", set="escape_the_museum",
         villain={"normal": ["16080a", "16081a"], "expert": ["16081a"]},
         main=[{"code": "16082b", "threat": 11, "esc": 1, "lose": False},
               {"code": "16083b", "threat": 15, "esc": 1, "lose": False},
               {"code": "16084b", "threat": 12, "esc": 1, "lose": True}],
         fixedModules=["galactic_artifacts", "ship_command", "menagerie_medley"], after="collector1"),
    dict(key="nebula", ko="네뷸라", en="Nebula", set="nebula",
         villain={"normal": ["16088", "16089"], "expert": ["16089", "16090"]},
         main=[{"code": "16091b", "threat": 6, "esc": 1, "lose": False},
               {"code": "16092b", "threat": 9, "esc": 1, "lose": True}],
         fixedModules=["ship_command", "space_pirates"], after="collector2"),
    dict(key="ronan", ko="고발자 로난", en="Ronan the Accuser", set="ronan",
         villain={"normal": ["16103", "16104"], "expert": ["16104", "16105"]},
         main=[{"code": "16106b", "threat": 7, "esc": 1, "lose": False},
               {"code": "16107b", "threat": 10, "esc": 1, "lose": True}],
         fixedModules=["ship_command", "kree_militant"], after="nebula"),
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
    return s.strip()


def split_boost(c, tr):
    """영문 원문의 <hr /> 뒤 ★ 부스트 문단을 boostText 로 뺀다."""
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
    stage = c.get("stage") or ""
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
    en_text, en_boost = split_boost(c, tr)
    text_ko = tr.get("text", "")
    # [star] 아이콘 뒤 효과 머리말은 반드시 줄을 바꾼다(CARD_RULES 2-3).
    text_ko = text_ko.replace("[star] <b>", "[star]\n<b>")
    # 네메시스 하수인 괄호는 쓰지 않는다(CARD_RULES 2-2).
    text_ko = re.sub(r"\n?\([^()]*네메시스 하수인\.?\)", "", text_ko)
    # 부스트 아이콘은 괄호 없이 [boost] 로만 쓴다.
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
    if tr.get("piercing"):
        e["piercing"] = True
    if tr.get("ranged"):
        e["ranged"] = True
    if tr.get("restricted") or "Restricted." in raw:
        e["restricted"] = True
    inc = tr.get("incite") or 0
    if not inc:
        m = re.search(r"Incite (\d+)", raw)
        if m:
            inc = int(m.group(1))
        elif "Incite " in raw:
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
        boost = re.sub(r"^\[star\]\s*", "", boost).strip()
        e["boostText"] = boost
    if (c.get("card_set_code") or "") in CAMPAIGN_SETS:
        e["campaignOnly"] = True
    return e


def main():
    db = json.load(open(DATA, encoding="utf-8"), object_pairs_hook=collections.OrderedDict)
    cards = db["cards"]
    api = []
    for pack in PACKS:
        api.extend(json.load(open(os.path.join(ROOT, "data", "wave3", pack + ".json"), encoding="utf-8")))

    added = []

    def add(c):
        code = c["code"]
        if code in cards:
            return
        if code not in TRANS:
            raise SystemExit("번역 누락: " + code + " " + c["name"])
        cards[code] = build_entry(c, TRANS[code])
        added.append(code)

    for c in api:
        add(c)
        lc = c.get("linked_card")
        if lc:
            add(lc)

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
    for key, ko, en, codes in MODULES:
        if key in have_mod:
            continue
        ent = []
        for code in codes:
            if code in SETUP_CODES: continue
            q = max(1, int(cards[code].get("qty", 1))) if code in cards else 1
            ent.append(collections.OrderedDict([("code", code), ("n", q)]))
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
        ent["pack"] = "gmw"
        ent["recommend"] = s["fixedModules"][-1]
        ent["visibleBeforeUnlock"] = False
        ent["unlockAfter"] = s["after"]
        ent["fixedModules"] = s["fixedModules"]
        ent["villain"] = collections.OrderedDict([
            ("normal", s["villain"]["normal"]),
            ("expert", s["villain"]["expert"]),
        ])
        ent["main"] = s["main"]
        ent["modules"] = s["fixedModules"][1:]
        ent["entries"] = entries
        db["scenarios"].append(ent)

    json.dump(db, open(DATA, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    with open(os.path.join(ROOT, "data", "wave3", "newcodes.txt"), "w") as f:
        f.write("\n".join(added))
    print("cards added:", len(added), "/ total", len(cards))
    print("scenarios:", len(db["scenarios"]), "modules:", len(db["modules"]), "heroes:", len(db["herodecks"]))


if __name__ == "__main__":
    main()
