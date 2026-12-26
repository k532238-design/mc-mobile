# -*- coding: utf-8 -*-
"""v3.13 — 울버린 · 스톰(Wave 6-4) 데이터 병합.

`build/marvelcdb_cards_all.json` 의 수치를 그대로 쓰고, 이름·효과문은 `ko_wave64.py` 의 한국어를 쓴다.
  · 울버린 영웅 팩(wolv, 38장) · 스톰 영웅 팩(storm, 40장) = 78장
  · 재판 15장(기본 자원 6 · 엑스젯/유토피아/엑스맨션/인내력/콜로서스/공격 에너지/효율적인 리더십/
    전투의 분노/묵직한 일격)은 자기 팩 코드로 등록하되 `Canonical` 이 본판으로 묶는다.
  · 모듈러 2종 추가 — 레이디 데스스트라이크(deathstrike) · 그림자 왕(shadow_king)

실행:
    python3 tools/gen_wave64.py            # cards.json 반영
    python3 tools/gen_wave64.py --check    # 반영 없이 요약만
"""
import json
import os
import sys

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "..", "MarvelChampionsPC.Engine", "Data", "cards.json")
CDB = os.path.join(ROOT, "..", "build", "marvelcdb_cards_all.json")
sys.path.insert(0, ROOT)
from ko_wave64 import CARDS  # noqa: E402

TYPE_MAP = {
    "hero": "Hero", "alter_ego": "AlterEgo", "ally": "Ally", "event": "Event",
    "upgrade": "Upgrade", "support": "Support", "resource": "Resource",
    "obligation": "Obligation", "villain": "Villain", "main_scheme": "MainScheme",
    "side_scheme": "SideScheme", "minion": "Minion", "treachery": "Treachery",
    "attachment": "Attachment", "environment": "Environment",
}

# 성향·공용 카드는 MarvelCDB 에 세트가 없다 — 어느 영웅 팩에서 왔는지로 채운다.
SET_OVERRIDE = {}
for _c in range(35013, 35027):
    SET_OVERRIDE[str(_c)] = "wolverine"
for _c in (35032, 35033):
    SET_OVERRIDE[str(_c)] = "wolverine"
for _c in range(36014, 36030):
    SET_OVERRIDE[str(_c)] = "storm"
for _c in (36035,):
    SET_OVERRIDE[str(_c)] = "storm"
# 날씨 덱 4장은 스톰 팩 소속이다(MarvelCDB 는 별도 세트로 적는다) — 해금·덱 규칙이 스톰을 따른다.
for _c in (36002, 36003, 36004, 36005):
    SET_OVERRIDE[str(_c)] = "storm"

RES_KEYS = (("resource_energy", "energy"), ("resource_mental", "mental"),
            ("resource_physical", "physical"), ("resource_wild", "wild"))

# 프리콘 기본 덱 — 인쇄 장수 그대로(각 40장). 날씨 카드 4장과 발톱은 덱에 넣지 않는다.
DECKS = {
    "wolverine-aggression": dict(ko="울버린 — 공격", entries=[
        ("35003", 1), ("35004", 1), ("35005", 1), ("35006", 1), ("35007", 1),
        ("35008", 2), ("35009", 2), ("35010", 2), ("35011", 2), ("35012", 2),
        ("35013", 1), ("35014", 1), ("35015", 3), ("35016", 3), ("35017", 3),
        ("35018", 3), ("35019", 3), ("35020", 2),
        ("35021", 1), ("35022", 1), ("35023", 1), ("35024", 1), ("35025", 1), ("35026", 1),
    ]),
    "storm-leadership": dict(ko="스톰 — 지휘", entries=[
        ("36006", 1), ("36007", 1), ("36008", 1), ("36009", 3), ("36010", 3),
        ("36011", 2), ("36012", 2), ("36013", 2),
        ("36014", 1), ("36015", 1), ("36016", 1), ("36017", 1), ("36018", 3),
        ("36019", 3), ("36020", 3), ("36021", 2),
        ("36022", 1), ("36023", 1), ("36024", 1), ("36025", 1), ("36026", 3),
        ("36027", 1), ("36028", 1), ("36029", 1),
    ]),
}

HEROES = [
    dict(key="wolverine", ko="울버린", sub="로건", faction="공격",
         hero="35001a", alter="35001b", deck="wolverine-aggression", obligation="35027",
         nemesis={"minion": "35028", "scheme": "35029"}, pack="wolverine"),
    dict(key="storm", ko="스톰", sub="오로로 먼로", faction="지휘",
         hero="36001a", alter="36001b", deck="storm-leadership", obligation="36030",
         nemesis={"minion": "36031", "scheme": "36032"}, pack="storm"),
]

# 조우 모듈러 2종 — 영웅 팩에 함께 든 모듈러 세트.
MODULES = [
    dict(key="deathstrike", ko="레이디 데스스트라이크", en="Deathstrike",
         entries=[("35034", 1), ("35035", 1), ("35036", 2), ("35037", 2)]),
    dict(key="shadow_king", ko="그림자 왕", en="Shadow King",
         entries=[("36036", 1), ("36037", 1), ("36038", 2), ("36039", 1)]),
]

# 인쇄 카운터(데이터) — Uses (N …).
COUNTERS = {
    "35013": (2, "사이오닉"),
    "35016": (3, "전사"),
    "36019": (3, "리더십"),
}

# 보복 — 인쇄값이 데이터에 있어야 엔진이 읽는다.
RETALIATE = {"35028": 1}
# 침착(Steady) — 인쇄 키워드.
STEADY = {"35028"}
# 신속(Quickstrike) — 인쇄 키워드.
QUICKSTRIKE = {"35034", "36031"}

# 플레이어당 최대 1장(Max 1 per player) — 문구와 함께 데이터로도 못박는다.
MAX_ONE = {"35015", "35016", "35032", "36019", "36026", "36035"}  # 36026 인내력: 기본덱 전수조사 구간6~7 추가

# 폐소공포증(36030)은 의무 — 덱에 섞이지 않는다(조우 덱).
BOOST_TEXT_ALREADY = True


def res_list(c):
    out = []
    for key, name in RES_KEYS:
        v = c.get(key)
        if not v:
            continue
        n = v if isinstance(v, int) else 1
        out.extend([name] * n)
    return out


def build_card(c):
    code = c["code"]
    ko = CARDS.get(code, {})
    typ = TYPE_MAP[c["type_code"]]
    entry = {
        "code": code,
        "ko": ko.get("ko") or c.get("name", ""),
        "en": c.get("name", ""),
        "stage": "",
        "type": typ,
        "set": SET_OVERRIDE.get(code, c.get("card_set_code") or ""),
        "faction": c.get("faction_code") or "basic",
        "cost": c.get("cost") if c.get("cost") is not None else -1,
        "atk": c.get("attack") or 0,
        "thw": c.get("thwart") or 0,
        "def": c.get("defense") or 0,
        "hp": c.get("health") or 0,
        "rec": c.get("recover") or 0,
        "sch": c.get("scheme") or 0,
        "threat": 0,
        "baseThreat": c.get("base_threat") or 0,
        "esc": 0,
        "boost": c.get("boost") or 0,
        "hand": c.get("hand_size") or 0,
        "hazard": c.get("scheme_hazard") or 0,
        "accel": c.get("scheme_acceleration") or 0,
        "qty": c.get("quantity") or 1,
        "text": ko.get("text", ""),
        "textEn": (ko.get("textEn") or c.get("text") or "").strip(),
        "traits": c.get("traits") or "",
        "res": res_list(c),
        "flavor": "",
    }
    dl = c.get("deck_limit")
    if dl:
        entry["deckLimit"] = dl
    elif typ in ("Minion", "SideScheme", "Attachment", "Treachery", "Obligation", "Environment"):
        entry["deckLimit"] = 1
    if c.get("scheme_crisis"):
        entry["crisis"] = 1 if c.get("scheme_crisis") is True else int(c.get("scheme_crisis"))
    if c.get("scheme_amplify"):
        entry["amplify"] = c.get("scheme_amplify")
    if c.get("base_threat_fixed"):
        entry["baseThreatFixed"] = True
    if c.get("permanent"):
        entry["permanent"] = True
    if c.get("is_unique"):
        entry["unique"] = True
    if ko.get("boostText"):
        entry["boostText"] = ko["boostText"]
    if code in COUNTERS:
        entry["defaultCounters"], entry["counterName"] = COUNTERS[code]
    if code in RETALIATE:
        entry["retaliate"] = RETALIATE[code]
    if code in STEADY:
        entry["steady"] = True
    if code in QUICKSTRIKE:
        entry["quickstrike"] = True
    if code in MAX_ONE:
        entry["maxOne"] = True
    # 영속 카드(발톱·날씨)는 비용이 없다 — 인쇄 비용 없음.
    if code in ("35002", "36002", "36003", "36004", "36005"):
        entry["cost"] = 0
    return entry


def main():
    check = "--check" in sys.argv
    db = json.load(open(DATA, encoding="utf-8"))
    cdb = {c["code"]: c for c in json.load(open(CDB, encoding="utf-8"))
           if c.get("pack_code") in ("wolv", "storm")}
    made = []
    for code in sorted(cdb):
        if code not in CARDS:
            print("  ! 한국어 문구 없음:", code)
            continue
        made.append(build_card(cdb[code]))
    print(f"카드 {len(made)}장 준비 (MarvelCDB {len(cdb)}장)")

    total_print = sum(e["qty"] for e in made if e["type"] not in ("Hero", "AlterEgo"))
    print(f"인쇄 장수(영웅 면 제외): {total_print}")

    if check:
        for e in made:
            print(f"  {e['code']:7} {e['type']:10} {e['ko']:16} set={e['set']:17} qty={e['qty']} "
                  f"dl={e.get('deckLimit')} text={e['text'][:26]!r}")
        return 0

    cards = db["cards"]
    for e in made:
        cards[e["code"]] = e
    db["cards"] = {k: cards[k] for k in sorted(cards)}

    for key, d in DECKS.items():
        entries = [{"code": c, "n": n} for c, n in d["entries"]]
        db["decks"][key] = {"ko": d["ko"], "entries": entries}
        print(f"  덱 {key}: {sum(n for _, n in d['entries'])}장")

    existing = {h["key"] for h in db["herodecks"]}
    for h in HEROES:
        if h["key"] in existing:
            db["herodecks"] = [x if x["key"] != h["key"] else h for x in db["herodecks"]]
        else:
            db["herodecks"].append(h)
        print(f"  영웅 {h['key']} 등록")

    # 기존 모듈러 순서는 그대로 두고 새 모듈러만 뒤에 붙인다(화면 정렬·골든에 영향 없게).
    mods = [m for m in db["modules"] if m.get("key") not in {x["key"] for x in MODULES}]
    for m in MODULES:
        mods.append({"key": m["key"], "ko": m["ko"], "en": m["en"],
                     "entries": [{"code": c, "n": n} for c, n in m["entries"]]})
        print(f"  모듈러 {m['key']} 등록")
    db["modules"] = mods

    json.dump(db, open(DATA, "w", encoding="utf-8"), ensure_ascii=False, indent=2)
    print("cards.json 갱신 완료")
    return 0


if __name__ == "__main__":
    sys.exit(main())
