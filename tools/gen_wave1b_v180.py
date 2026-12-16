# -*- coding: utf-8 -*-
"""v1.8.0 — 토르 · 블랙 위도우 · 닥터 스트레인지 · 헐크 · 렉킹 크루 데이터 병합.

MarvelCDB 공개 API(tools/data/wave1b/*.json)의 수치/원문을 그대로 쓰고,
이름·효과문·플레이버는 wave1b_ko 의 한국어 문구를 쓴다.
"""
import json, os, sys, collections

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "..", "MarvelChampionsPC.Engine", "Data", "cards.json")
sys.path.insert(0, ROOT)
import wave1b_ko as KO

TYPE_MAP = {
    "hero": "Hero", "alter_ego": "AlterEgo", "ally": "Ally", "event": "Event",
    "upgrade": "Upgrade", "support": "Support", "resource": "Resource",
    "obligation": "Obligation", "villain": "Villain", "main_scheme": "MainScheme",
    "side_scheme": "SideScheme", "minion": "Minion", "treachery": "Treachery",
    "attachment": "Attachment", "environment": "Environment",
}

PACKS = [
    ("thor", KO.THOR),
    ("bkw", KO.BWID),
    ("drs", KO.DRS),
    ("hlk", KO.HLK),
    ("twc", KO.WRC),
]

HEROES = [
    dict(key="thor", ko="토르", sub="오딘손", faction="공격", hero="06001a", alter="06001b",
         deck="thor-aggression", obligation="06026",
         nemesis={"minion": "06028", "scheme": "06027"}, pack="wave1b"),
    dict(key="bwid", ko="블랙 위도우", sub="나타샤 로마노프", faction="정의", hero="08001a", alter="08001b",
         deck="black-widow-justice", obligation="08025",
         nemesis={"minion": "08026", "scheme": "08027"}, pack="wave1b"),
    dict(key="drs", ko="닥터 스트레인지", sub="스티븐 스트레인지", faction="보호", hero="09001a", alter="09001b",
         deck="doctor-strange-protection", obligation="09027",
         nemesis={"minion": "09028", "scheme": "09029"}, pack="wave1b"),
    dict(key="hlk", ko="헐크", sub="브루스 배너", faction="공격", hero="10001a", alter="10001b",
         deck="hulk-aggression", obligation="10025",
         nemesis={"minion": "10026", "scheme": "10027"}, pack="wave1b"),
]

SIGNATURE = {
    "thor-aggression": [("06002", 1), ("06003", 3), ("06004", 1), ("06005", 3), ("06006", 2),
                        ("06007", 1), ("06008", 2), ("06009", 1), ("06010", 1)],
    "black-widow-justice": [("08002", 1), ("08003", 2), ("08004", 2), ("08005", 1), ("08006", 2),
                            ("08007", 2), ("08008", 2), ("08009", 1), ("08010", 2)],
    "doctor-strange-protection": [("09002", 1), ("09003", 2), ("09004", 2), ("09005", 2), ("09006", 1),
                                  ("09007", 2), ("09008", 1), ("09009", 1), ("09010", 2), ("09011", 1)],
    "hulk-aggression": [("10002", 2), ("10003", 2), ("10004", 2), ("10005", 2), ("10006", 2),
                        ("10007", 2), ("10008", 1), ("10009", 1), ("10010", 1)],
}

DECKS = {
    "thor-aggression": ("토르 — 공격", "06001a", [
        ("06011", 1), ("06012", 1), ("06013", 2), ("06014", 2), ("06015", 2),
        ("06016", 2), ("06017", 1), ("06018", 2), ("06019", 1), ("06020", 1),
        ("06021", 2), ("06025", 1), ("06034", 2),
        ("01054", 2), ("01057", 1), ("01056", 1), ("01053", 1),
    ]),
    "black-widow-justice": ("블랙 위도우 — 정의", "08001a", [
        ("08011", 1), ("08012", 1), ("08013", 2), ("08014", 2), ("08015", 2),
        ("08016", 2), ("08017", 2), ("08018", 2), ("08019", 1), ("08024", 2),
        ("08033", 2), ("01060", 2), ("01063", 2), ("01064", 2),
    ]),
    "doctor-strange-protection": ("닥터 스트레인지 — 보호", "09001a", [
        ("09012", 1), ("09013", 1), ("09014", 1), ("09015", 2), ("09016", 2),
        ("09017", 2), ("09018", 2), ("09019", 2), ("09020", 2), ("09021", 2),
        ("09026", 1), ("09025", 1), ("01086", 1), ("01093", 1), ("01081", 1),
        ("01082", 1), ("01077", 2),
    ]),
    "hulk-aggression": ("헐크 — 공격", "10001a", [
        ("10011", 1), ("10012", 1), ("10013", 1), ("10014", 2), ("10015", 2),
        ("10016", 2), ("10017", 2), ("10018", 2), ("10019", 2), ("10024", 1),
        ("10023", 1), ("10032", 2), ("01054", 2), ("01057", 1), ("01056", 1),
        ("01053", 2),
    ]),
}

WRC_KEY = "wrecking_crew"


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


def build_entry(c, tr, pack):
    t = c["type_code"]
    setcode = c.get("card_set_code") or ""
    faction = c.get("faction_code") or "encounter"
    e = collections.OrderedDict()
    e["code"] = c["code"]
    e["ko"] = tr.get("ko") or c["name"]
    e["en"] = c["name"]
    e["stage"] = c.get("stage") or ""
    e["type"] = TYPE_MAP[t]
    e["set"] = setcode
    e["faction"] = faction
    e["cost"] = -1 if c.get("cost") is None else int(c["cost"])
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
    e["text"] = tr.get("text", "")
    e["textEn"] = (c.get("text") or "").replace("<p>", "").replace("</p>", "").replace("\n", " ")
    e["traits"] = c.get("traits") or ""
    e["res"] = res_list(c)
    e["flavor"] = tr.get("flavor", "")
    e["deckLimit"] = tr.get("deckLimit", 3)
    if c.get("is_unique"):
        e["unique"] = True
    if tr.get("guard") or "Guard." in (c.get("text") or ""):
        e["guard"] = True
    if tr.get("surge"):
        e["surge"] = True
    if tr.get("maxOne"):
        e["maxOne"] = True
    if tr.get("restricted") or "Restricted." in (c.get("text") or ""):
        e["restricted"] = True
    if e.get("retaliate") is None:
        pass
    ret = num(c, "retaliate")
    if ret:
        e["retaliate"] = ret
    if c.get("is_unique"):
        e["deckLimit"] = 1
    return e


def build_wrc_scenario(api):
    by_code = {c["code"]: c for c in api}
    entries = []
    for code in sorted(by_code):
        c = by_code[code]
        if c["type_code"] in ("villain", "main_scheme", "side_scheme"):
            continue
        entries.append(collections.OrderedDict([("code", code), ("n", max(1, num(c, "quantity", 1)))]))
    return collections.OrderedDict([
        ("key", WRC_KEY),
        ("ko", "렉킹 크루"),
        ("en", "The Wrecking Crew"),
        ("set", "wrecking_crew"),
        ("pack", "twc"),
        ("setup", "wrecking_crew"),
        ("noModules", True),
        ("visibleBeforeUnlock", True),
        ("unlockAfter", "mutagen_formula"),
        ("crew", ["07002", "07017", "07032", "07046"]),
        ("crewExpert", ["07003", "07018", "07033", "07047"]),
        ("crewSchemes", ["07004", "07019", "07034", "07048"]),
        ("villain", collections.OrderedDict([
            ("normal", ["07002", "07017", "07032", "07046"]),
            ("expert", ["07003", "07018", "07033", "07047"]),
        ])),
        ("main", [collections.OrderedDict([
            ("code", "07001"), ("threat", 6), ("esc", 1), ("lose", True),
        ])]),
        ("entries", entries),
    ])


def main():
    db = json.load(open(DATA, encoding="utf-8"), object_pairs_hook=collections.OrderedDict)
    cards = db["cards"]
    added = []
    api_cache = {}
    for pack, trans in PACKS:
        api = json.load(open(os.path.join(ROOT, "data", "wave1b", pack + ".json"), encoding="utf-8"))
        api_cache[pack] = api
        for c in api:
            code = c["code"]
            if code not in trans:
                raise SystemExit("번역 누락: " + code + " " + c["name"])
            if code not in cards:
                cards[code] = build_entry(c, trans[code], pack)
                added.append(code)
            lc = c.get("linked_card")
            if lc and lc["code"] not in cards:
                lcode = lc["code"]
                if lcode not in trans:
                    raise SystemExit("연결 카드 번역 누락: " + lcode + " " + lc["name"])
                cards[lcode] = build_entry(lc, trans[lcode], pack)
                added.append(lcode)

    # ── 영웅 덱(herodecks)
    heroes = {h["key"]: h for h in db["herodecks"]}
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
    for key, (ko, hero, entries) in DECKS.items():
        if key in db["decks"]:
            continue
        sig = SIGNATURE[key]
        total = sum(n for _, n in entries)
        full = collections.OrderedDict()
        for c, n in sig + entries:
            full[c] = full.get(c, 0) + n
        db["decks"][key] = collections.OrderedDict([
            ("ko", ko),
            ("entries", [collections.OrderedDict([("code", c), ("n", n)]) for c, n in full.items()]),
        ])
        print(f"deck {key}: {total} aspect/basic + {sum(n for _, n in sig)} signature = {total + sum(n for _, n in sig)}")

    # ── 렉킹 크루 시나리오
    if not any(s["key"] == WRC_KEY for s in db["scenarios"]):
        db["scenarios"].append(build_wrc_scenario(api_cache["twc"]))

    json.dump(db, open(DATA, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    open(os.path.join("/workspace", "build", "w1v18", "newcodes.txt"), "w").write("\n".join(added))
    print("cards added:", len(added), "/ total", len(cards))


if __name__ == "__main__":
    main()
