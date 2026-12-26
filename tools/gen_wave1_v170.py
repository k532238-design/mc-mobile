# -*- coding: utf-8 -*-
"""v1.7.0 Wave 1 — 캡틴 아메리카(cap) · 미즈 마블(msm) · 그린 고블린(gob) 데이터 병합.

MarvelCDB 공개 API(tools/data/wave1/*.json)의 수치/원문을 그대로 쓰고,
이름·효과문·플레이버는 wave1_cap / wave1_msm / wave1_gob 의 한국어 문구를 쓴다.
"""
import json, os, sys, collections

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "..", "MarvelChampionsPC.Engine", "Data", "cards.json")
sys.path.insert(0, ROOT)
import wave1_cap, wave1_msm, wave1_gob

TYPE_MAP = {
    "hero": "Hero", "alter_ego": "AlterEgo", "ally": "Ally", "event": "Event",
    "upgrade": "Upgrade", "support": "Support", "resource": "Resource",
    "obligation": "Obligation", "villain": "Villain", "main_scheme": "MainScheme",
    "side_scheme": "SideScheme", "minion": "Minion", "treachery": "Treachery",
    "attachment": "Attachment", "environment": "Environment",
}

PACKS = [("cap", wave1_cap.CARDS), ("msm", wave1_msm.CARDS), ("gob", wave1_gob.CARDS)]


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
    code = c["code"]
    setcode = c.get("card_set_code") or ""
    faction = c.get("faction_code") or "encounter"
    faction = {"hero": "hero"}.get(faction, faction)
    e = collections.OrderedDict()
    e["code"] = code
    e["ko"] = tr.get("ko") or c["name"]
    e["en"] = c["name"]
    # 2026-12-26 결정 사안 15 — 메인 음모 B면 stage 숫자 표기를 1B 형식으로 통일.
    e["stage"] = {"02004": "1B", "02005": "2B", "02017": "1B", "02018": "2B"}.get(code, c.get("stage") or "")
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
    if tr.get("atkConseq"):
        e["atkConseq"] = tr["atkConseq"]
    if tr.get("thwConseq"):
        e["thwConseq"] = tr["thwConseq"]
    return e


def main():
    db = json.load(open(DATA, encoding="utf-8"), object_pairs_hook=collections.OrderedDict)
    cards = db["cards"]
    added = []
    for pack, trans in PACKS:
        api = json.load(open(os.path.join(ROOT, "data", "wave1", pack + ".json"), encoding="utf-8"))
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
    if "captain-america" not in heroes:
        db["herodecks"].append(collections.OrderedDict([
            ("key", "captain-america"), ("ko", "캡틴 아메리카"), ("sub", "스티브 로저스"),
            ("faction", "지휘"), ("hero", "03001a"), ("alter", "03001b"),
            ("deck", "captain-america-leadership"), ("obligation", "03026"),
            ("nemesis", collections.OrderedDict([("minion", "03028"), ("scheme", "03027")])),
            ("pack", "wave1"),
        ]))
    if "ms-marvel" not in heroes:
        db["herodecks"].append(collections.OrderedDict([
            ("key", "ms-marvel"), ("ko", "미즈 마블"), ("sub", "카말라 칸"),
            ("faction", "보호"), ("hero", "05001a"), ("alter", "05001b"),
            ("deck", "ms-marvel-protection"), ("obligation", "05025"),
            ("nemesis", collections.OrderedDict([("minion", "05027"), ("scheme", "05026")])),
            ("pack", "wave1"),
        ]))

    # ── 추천 기본 덱 40장 (고유 15 + 지휘/보호·공용 25)
    db["decks"]["captain-america-leadership"] = collections.OrderedDict([
        ("ko", "캡틴 아메리카 — 지휘"),
        ("entries", [
            {"code": "03002", "n": 1}, {"code": "03003", "n": 2}, {"code": "03004", "n": 3},
            {"code": "03005", "n": 2}, {"code": "03006", "n": 2}, {"code": "03007", "n": 1},
            {"code": "03008", "n": 1}, {"code": "03009", "n": 1}, {"code": "03010", "n": 2},
            {"code": "03011", "n": 1}, {"code": "03012", "n": 1}, {"code": "03013", "n": 1},
            {"code": "03014", "n": 1}, {"code": "03015", "n": 3}, {"code": "03016", "n": 2},
            {"code": "03017", "n": 3}, {"code": "03018", "n": 2}, {"code": "03019", "n": 3},
            {"code": "03020", "n": 1}, {"code": "03021", "n": 1}, {"code": "03022", "n": 1},
            {"code": "03023", "n": 1}, {"code": "03024", "n": 1}, {"code": "03025", "n": 3},
        ]),
    ])
    db["decks"]["ms-marvel-protection"] = collections.OrderedDict([
        ("ko", "미즈 마블 — 보호"),
        ("entries", [
            {"code": "05002", "n": 1}, {"code": "05003", "n": 3}, {"code": "05004", "n": 3},
            {"code": "05005", "n": 2}, {"code": "05006", "n": 1}, {"code": "05007", "n": 1},
            {"code": "05008", "n": 1}, {"code": "05009", "n": 1}, {"code": "05010", "n": 1},
            {"code": "05011", "n": 1}, {"code": "05012", "n": 1}, {"code": "05013", "n": 2},
            {"code": "05014", "n": 3}, {"code": "05015", "n": 3}, {"code": "05016", "n": 2},
            {"code": "05017", "n": 3}, {"code": "05018", "n": 1}, {"code": "05019", "n": 1},
            {"code": "05020", "n": 1}, {"code": "05021", "n": 1}, {"code": "05022", "n": 1},
            {"code": "05023", "n": 3}, {"code": "05024", "n": 3},
        ]),
    ])

    # ── 모듈러
    mods = {m["key"]: m for m in db["modules"]}
    if "goblin_gimmicks" not in mods:
        db["modules"].append(collections.OrderedDict([
            ("key", "goblin_gimmicks"), ("ko", "고블린 대소동"), ("en", "Goblin Gimmicks"),
            ("entries", [{"code": "02033", "n": 2}, {"code": "02034", "n": 2},
                         {"code": "02035", "n": 2}, {"code": "02036", "n": 2}]),
        ]))
    if "a_mess_of_things" not in mods:
        db["modules"].append(collections.OrderedDict([
            ("key", "a_mess_of_things"), ("ko", "엉망진창"), ("en", "A Mess of Things"),
            ("entries", [{"code": "02037", "n": 1}, {"code": "02038", "n": 1},
                         {"code": "02039", "n": 1}, {"code": "02040", "n": 2}]),
        ]))
    if "power_drain" not in mods:
        db["modules"].append(collections.OrderedDict([
            ("key", "power_drain"), ("ko", "전력 흡수"), ("en", "Power Drain"),
            ("entries", [{"code": "02041", "n": 1}, {"code": "02042", "n": 1},
                         {"code": "02043", "n": 1}, {"code": "02044", "n": 1},
                         {"code": "02045", "n": 1}]),
        ]))
    if "running_interference" not in mods:
        db["modules"].append(collections.OrderedDict([
            ("key", "running_interference"), ("ko", "길을 막다"), ("en", "Running Interference"),
            ("entries", [{"code": "02046", "n": 1}, {"code": "02047", "n": 1},
                         {"code": "02048", "n": 1}, {"code": "02049", "n": 2}]),
        ]))

    # ── 시나리오 2종
    keys = [s["key"] for s in db["scenarios"]]
    if "risky_business" not in keys:
        db["scenarios"].append(collections.OrderedDict([
            ("key", "risky_business"), ("ko", "위험한 사업"), ("en", "Risky Business"),
            ("set", "risky_business"), ("pack", "gob"), ("recommend", "goblin_gimmicks"),
            ("setup", "risky_business"), ("visibleBeforeUnlock", False),
            ("unlockAfter", "ultron"),
            ("villain", {"normal": ["02001a", "02002a"], "expert": ["02002a", "02003a"]}),
            ("main", [{"code": "02004b", "threat": 7, "esc": 1, "lose": False},
                      {"code": "02005b", "threat": 10, "esc": 2, "lose": True}]),
            ("entries", [{"code": "02007", "n": 3}, {"code": "02008", "n": 4},
                         {"code": "02009", "n": 1}, {"code": "02010", "n": 2},
                         {"code": "02011", "n": 2}, {"code": "02012", "n": 4},
                         {"code": "02013", "n": 2}]),
            ("modules", ["goblin_gimmicks", "running_interference", "a_mess_of_things", "power_drain"]),
        ]))
    if "mutagen_formula" not in keys:
        db["scenarios"].append(collections.OrderedDict([
            ("key", "mutagen_formula"), ("ko", "돌연변이 화학식"), ("en", "Mutagen Formula"),
            ("set", "mutagen_formula"), ("pack", "gob"), ("recommend", "goblin_gimmicks"),
            ("setup", "mutagen_formula"), ("visibleBeforeUnlock", True),
            ("unlockAfter", "risky_business"),
            ("villain", {"normal": ["02014", "02015"], "expert": ["02015", "02016"]}),
            ("main", [{"code": "02017b", "threat": 7, "esc": 1, "lose": False},
                      {"code": "02018b", "threat": 11, "esc": 0, "lose": True}]),
            ("entries", [{"code": "02019", "n": 1}, {"code": "02020", "n": 1},
                         {"code": "02021", "n": 1}, {"code": "02022", "n": 1},
                         {"code": "02023", "n": 4}, {"code": "02024", "n": 6},
                         {"code": "02025", "n": 1}, {"code": "02026", "n": 2},
                         {"code": "02027", "n": 1}, {"code": "02028", "n": 2},
                         {"code": "02029", "n": 2}, {"code": "02030", "n": 1},
                         {"code": "02031", "n": 1}, {"code": "02032", "n": 2}]),
            ("modules", ["goblin_gimmicks", "running_interference", "a_mess_of_things", "power_drain"]),
        ]))

    with open(DATA, "w", encoding="utf-8") as f:
        json.dump(db, f, ensure_ascii=False, indent=2)
    print("cards:", len(cards), "added:", len(added))
    print("scenarios:", [s["key"] for s in db["scenarios"]])
    print("modules:", [m["key"] for m in db["modules"]])
    print("herodecks:", [h["key"] for h in db["herodecks"]])
    print("decks:", [k for k in db["decks"]])


if __name__ == "__main__":
    main()
