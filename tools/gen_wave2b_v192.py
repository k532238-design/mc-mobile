# -*- coding: utf-8 -*-
"""v1.9.2 — 앤트맨·와스프·퀵실버·스칼렛 위치 + 과거와 미래의 캉(toafk) 데이터 병합.

MarvelCDB 공개 API(tools/data/wave2b/*.json)의 수치를 그대로 쓰고,
이름·효과문은 ko_ant / ko_wsp / ko_qsv / ko_scw / ko_kang 의 한국어 문구를 쓴다.
"""
import json, os, sys, collections

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "..", "MarvelChampionsPC.Engine", "Data", "cards.json")
sys.path.insert(0, ROOT)
import ko_ant, ko_wsp, ko_qsv, ko_scw, ko_kang

TYPE_MAP = {
    "hero": "Hero", "alter_ego": "AlterEgo", "ally": "Ally", "event": "Event",
    "upgrade": "Upgrade", "support": "Support", "resource": "Resource",
    "obligation": "Obligation", "villain": "Villain", "main_scheme": "MainScheme",
    "side_scheme": "SideScheme", "minion": "Minion", "treachery": "Treachery",
    "attachment": "Attachment", "environment": "Environment",
}

TRANS = {}
TRANS.update(ko_ant.CARDS)
TRANS.update(ko_wsp.CARDS)
TRANS.update(ko_qsv.CARDS)
TRANS.update(ko_scw.CARDS)
TRANS.update(ko_kang.CARDS)

HEROES = [
    dict(key="ant-man", ko="앤트맨", sub="스콧 랭", faction="지휘", hero="12001a", giant="12001c",
         alter="12001b", deck="ant-man-leadership", obligation="12025",
         nemesis={"minion": "12027", "scheme": "12026"}, pack="ant"),
    dict(key="wasp", ko="와스프", sub="나디아 반 다인", faction="공격", hero="13001a", giant="13001c",
         alter="13001b", deck="wasp-aggression", obligation="13026",
         nemesis={"minion": "13028", "scheme": "13027"}, pack="wsp"),
    dict(key="quicksilver", ko="퀵실버", sub="피에트로 막시모프", faction="보호", hero="14001a",
         alter="14001b", deck="quicksilver-protection", obligation="14024",
         nemesis={"minion": "14026", "scheme": "14025"}, pack="qsv"),
    dict(key="scarlet-witch", ko="스칼렛 위치", sub="완다 막시모프", faction="정의", hero="15001a",
         alter="15001b", deck="scarlet-witch-justice", obligation="15023",
         nemesis={"minion": "15025", "scheme": "15024"}, pack="scw"),
]

# 추천 기본 덱 — 각 팩의 고유 15장 + 그 영웅의 성향 + 기본 카드 (합계 40장)
DECKS = [
    ("ant-man-leadership", "앤트맨 — 지휘", "12001a",
     ["12002", "12003", "12004", "12005", "12006", "12007", "12008", "12009", "12010",
      "12011", "12012", "12013", "12014", "12015", "12016", "12017", "12018",
      "12019", "12020", "12021", "12022", "12023", "12024"]),
    ("wasp-aggression", "와스프 — 공격", "13001a",
     ["13002", "13003", "13004", "13005", "13006", "13007", "13008", "13009", "13010",
      "13011", "13012", "13013", "13014", "13015", "13016", "13017",
      "13018", "13019", "13020", "13021", "13022", "13023", "13024", "13025"]),
    ("quicksilver-protection", "퀵실버 — 보호", "14001a",
     ["14002", "14003", "14004", "14005", "14006", "14007", "14008", "14009", "14010", "14011",
      "14012", "14013", "14014", "14015", "14016", "14017",
      "14018", "14019", "14020", "14021", "14022", "14023"]),
    ("scarlet-witch-justice", "스칼렛 위치 — 정의", "15001a",
     ["15002", "15003", "15004", "15005", "15006", "15007", "15008", "15009",
      "15010", "15011", "15012", "15013", "15014", "15015", "15016", "15017",
      "15018", "15019", "15020", "15021", "15022"]),
]

MODULES = [
    ("temporal", "시간적", "Temporal", ["11030", "11031", "11032", "11033"]),
    ("anachronauts", "아나크로너츠", "Anachronauts", ["11040", "11041", "11042", "11043", "11044", "11045", "11046"]),
    ("mot", "시간의 지배자", "Master of Time", ["11047", "11048", "11049", "11050", "11051"]),
]

KANG_REGIONS = [
    # (일반 II, 전문가 II, 3단계 메인 음모, 3A)
    ("11002", "11035", "11009", "11009a"),   # 인모투스 — 크로노폴리스
    ("11003", "11036", "11010", "11010a"),   # 아이언 래드 — 가차없는 운명
    ("11004", "11037", "11011", "11011a"),   # 라마-투트 — 라마-투트의 영역
    ("11005", "11038", "11012", "11012a"),   # 스칼렛 센추리온 — 현재의 미래 전쟁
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
    s = s.replace('<span class="icon-star" title="Star"></span>', "[star]")
    s = s.replace('<span class="icon-mental" title="Mental"></span>', "[mental]")
    s = s.replace('<span class="icon-physical" title="Physical"></span>', "[physical]")
    s = s.replace('<span class="icon-energy" title="Energy"></span>', "[energy]")
    s = s.replace('<span class="icon-wild" title="Wild"></span>', "[wild]")
    return s.strip()


def build_entry(c, tr):
    e = collections.OrderedDict()
    e["code"] = c["code"]
    e["ko"] = tr.get("ko") or c["name"]
    e["en"] = c["name"]
    stage = c.get("stage") or ""
    # 2026-12-26 결정 사안 15 — 캉 메인 음모 B면 stage 숫자 표기를 1B 형식으로 통일.
    stage = {"11008": "2B", "11010": "3B", "11011": "3B", "11012": "3B"}.get(c["code"], stage)
    e["stage"] = "" if stage == "" else stage
    e["type"] = TYPE_MAP[c["type_code"]]
    e["set"] = c.get("card_set_code") or ""
    faction = c.get("faction_code") or "encounter"
    e["faction"] = faction
    e["cost"] = tr["cost"] if "cost" in tr else (-1 if c.get("cost") is None else int(c["cost"]))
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
    e["textEn"] = clean_text(c.get("text"))
    e["traits"] = tr.get("traits") or c.get("traits") or ""
    e["res"] = res_list(c)
    e["flavor"] = tr.get("flavor", "")
    e["deckLimit"] = tr.get("deckLimit", 1 if c.get("is_unique") else 3)
    if c.get("is_unique"):
        e["unique"] = True
    if tr.get("guard") or "Guard." in (c.get("text") or ""):
        e["guard"] = True
    if tr.get("surge") or "Surge." in (c.get("text") or ""):
        e["surge"] = True
    if tr.get("maxOne"):
        e["maxOne"] = True
    if tr.get("quickstrike") or "Quickstrike." in (c.get("text") or ""):
        e["quickstrike"] = True
    if tr.get("piercing"):
        e["piercing"] = True
    if tr.get("ranged"):
        e["ranged"] = True
    inc = tr.get("incite") or 0
    if not inc and "Incite " in (c.get("text") or ""):
        try:
            inc = int((c.get("text") or "").split("Incite ")[1].split()[0].split(".")[0].split("<")[0])
        except Exception:
            inc = 1
    if inc:
        e["incite"] = inc
    if tr.get("restricted") or "Restricted." in (c.get("text") or ""):
        e["restricted"] = True
    ret = tr.get("retaliate") or 0
    if ret:
        e["retaliate"] = ret
    counters = tr.get("counters")
    if counters:
        n, name = counters
        if n:
            e["defaultCounters"] = n
        e["counterName"] = name
    boost = tr.get("boostText")
    if boost:
        e["boostText"] = boost
    elif "<hr />" in (c.get("text") or ""):
        tail = clean_text((c.get("text") or "").split("<hr />")[-1])
        if "[star]" in tail:
            e["boostText"] = tail
    return e


def deck_entries(cards, codes):
    ent = []
    total = 0
    for code in codes:
        q = max(1, int(cards[code].get("qty", 1)))
        ent.append(collections.OrderedDict([("code", code), ("n", q)]))
        total += q
    return ent, total


def main():
    db = json.load(open(DATA, encoding="utf-8"), object_pairs_hook=collections.OrderedDict)
    cards = db["cards"]
    api = []
    for pack in ("toafk", "ant", "wsp", "qsv", "scw"):
        api.extend(json.load(open(os.path.join(ROOT, "data", "wave2b", pack + ".json"), encoding="utf-8")))

    added = []

    def add(c):
        code = c["code"]
        if code in cards:
            return
        # 11007b 처럼 같은 B면을 가리키는 연결 코드는 숫자 코드(11007)가 대표한다.
        if code not in TRANS and code.endswith("b") and code[:-1] in cards:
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
    for key, ko, hero, codes in DECKS:
        if key in db["decks"]:
            continue
        ent, total = deck_entries(cards, codes)
        if total != 40:
            raise SystemExit("덱 장수 오류: %s = %d장" % (key, total))
        db["decks"][key] = collections.OrderedDict([("ko", ko), ("entries", ent)])
        print("deck %s: %d장" % (key, total))

    # ── 모듈러
    have_mod = {m["key"] for m in db["modules"]}
    for key, ko, en, codes in MODULES:
        if key in have_mod:
            continue
        ent = []
        for code in codes:
            q = max(1, int(cards[code].get("qty", 1))) if code in cards else 1
            ent.append(collections.OrderedDict([("code", code), ("n", q)]))
        db["modules"].append(collections.OrderedDict([("key", key), ("ko", ko), ("en", en), ("entries", ent)]))

    # ── 시나리오 (과거와 미래의 캉)
    scar = {s["key"] for s in db["scenarios"]}
    if "kang" not in scar:
        entries = []
        for code, c in sorted(cards.items()):
            if c.get("set") != "kang":
                continue
            if c.get("type") in ("Villain", "MainScheme"):
                continue
            entries.append(collections.OrderedDict([("code", code), ("n", max(1, int(c.get("qty", 1))))]))
        ent = collections.OrderedDict()
        ent["key"] = "kang"
        ent["ko"] = "과거와 미래의 캉"
        ent["en"] = "The Once and Future Kang"
        ent["set"] = "kang"
        ent["pack"] = "toafk"
        ent["setup"] = "kang"
        ent["recommend"] = "temporal"
        ent["visibleBeforeUnlock"] = False
        ent["unlockAfter"] = "red_skull"
        ent["villain"] = collections.OrderedDict([
            ("normal", ["11001", "11002", "11006"]),
            ("expert", ["11034", "11035", "11039"]),
        ])
        ent["main"] = [
            collections.OrderedDict([("code", "11007"), ("threat", 7), ("esc", 1), ("lose", True)]),
            collections.OrderedDict([("code", "11009"), ("threat", 9), ("esc", 1), ("lose", False)]),
            collections.OrderedDict([("code", "11013"), ("threat", 10), ("esc", 1), ("lose", True)]),
        ]
        ent["modules"] = ["temporal"]
        ent["entries"] = entries
        db["scenarios"].append(ent)

    json.dump(db, open(DATA, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    with open(os.path.join(ROOT, "data", "wave2b", "newcodes.txt"), "w") as f:
        f.write("\n".join(added))
    print("cards added:", len(added), "/ total", len(cards))
    print("scenarios:", len(db["scenarios"]), "modules:", len(db["modules"]), "heroes:", len(db["herodecks"]))


if __name__ == "__main__":
    main()
