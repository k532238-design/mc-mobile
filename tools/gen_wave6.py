# -*- coding: utf-8 -*-
"""v3.9 — 뮤턴트 제네시스(Wave 6-1) 데이터 병합.

`build/marvelcdb_cards_all.json` 의 수치를 그대로 쓰고, 이름·효과문은 `ko_wave6.py` 의 한국어를 쓴다.
  · 콜로서스 영웅 팩(32001~32029) · 섀도우캣 영웅 팩(32030~32059)
  · 기본 자원 재판 6장(32022~32024 · 32052~32054)

실행:
    python3 tools/gen_wave6.py            # cards.json 반영
    python3 tools/gen_wave6.py --check    # 반영 없이 요약만
"""
import json
import os
import sys

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "..", "MarvelChampionsPC.Engine", "Data", "cards.json")
CDB = os.path.join(ROOT, "..", "build", "marvelcdb_cards_all.json")
sys.path.insert(0, ROOT)
from ko_wave6 import CARDS  # noqa: E402

TYPE_MAP = {
    "hero": "Hero", "alter_ego": "AlterEgo", "ally": "Ally", "event": "Event",
    "upgrade": "Upgrade", "support": "Support", "resource": "Resource",
    "obligation": "Obligation", "villain": "Villain", "main_scheme": "MainScheme",
    "side_scheme": "SideScheme", "minion": "Minion", "treachery": "Treachery",
    "attachment": "Attachment", "environment": "Environment",
}

# 세트 표기 — MarvelCDB 는 성향·공용 카드(32011~32024 · 32041~32054)에 세트가 없다.
# 어느 영웅 팩에서 왔는지로 채워, 그 영웅을 해금하면 쓸 수 있게 한다(기존 영웅 팩과 같은 규칙).
SET_OVERRIDE = {}
for _c in range(32011, 32025):
    SET_OVERRIDE[str(_c)] = "colossus"
for _c in range(32041, 32055):
    SET_OVERRIDE[str(_c)] = "shadowcat"

RES_KEYS = (("resource_energy", "energy"), ("resource_mental", "mental"),
            ("resource_physical", "physical"), ("resource_wild", "wild"))

# 프리콘 기본 덱 — 인쇄 장수 그대로(각 40장).
DECKS = {
    "colossus-protection": dict(ko="콜로서스 — 보호", entries=[
        ("32002", 1), ("32003", 1), ("32004", 1), ("32005", 1), ("32006", 2), ("32007", 2),
        ("32008", 3), ("32009", 2), ("32010", 2),
        ("32011", 1), ("32012", 1), ("32013", 3), ("32014", 3), ("32015", 3), ("32016", 3),
        ("32017", 3), ("32018", 2),
        ("32019", 1), ("32020", 1), ("32021", 1), ("32022", 1), ("32023", 1), ("32024", 1),
    ]),
    "shadowcat-aggression": dict(ko="섀도우캣 — 공격", entries=[
        ("32032", 1), ("32033", 1), ("32034", 1), ("32035", 1), ("32036", 2), ("32037", 3),
        ("32038", 2), ("32039", 2), ("32040", 2),
        ("32041", 1), ("32042", 1), ("32043", 3), ("32044", 3), ("32045", 3), ("32046", 3),
        ("32047", 2),
        ("32048", 1), ("32049", 1), ("32050", 1), ("32051", 3), ("32052", 1), ("32053", 1),
        ("32054", 1),
    ]),
}

HEROES = [
    dict(key="colossus", ko="콜로서스", sub="피오트르 라스푸틴", faction="보호",
         hero="32001a", alter="32001b", deck="colossus-protection", obligation="32025",
         nemesis={"minion": "32026", "scheme": "32027"}, pack="colossus"),
    dict(key="shadowcat", ko="섀도우캣", sub="키티 프라이드", faction="공격",
         hero="32030a", alter="32030b", deck="shadowcat-aggression", obligation="32055",
         nemesis={"minion": "32056", "scheme": "32057"}, pack="shadowcat"),
]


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
        "textEn": (c.get("text") or "").strip(),
        "traits": c.get("traits") or "",
        "res": res_list(c),
        "flavor": "",
    }
    dl = c.get("deck_limit")
    if dl:
        entry["deckLimit"] = dl
    elif typ in ("Minion", "SideScheme", "Attachment", "Treachery", "Obligation"):
        entry["deckLimit"] = 1
    if c.get("scheme_crisis"):
        entry["crisis"] = 1 if c.get("scheme_crisis") is True else int(c.get("scheme_crisis"))
    if c.get("scheme_amplify"):
        entry["amplify"] = c.get("scheme_amplify")
    if c.get("permanent"):
        entry["permanent"] = True
    if c.get("is_unique"):
        entry["unique"] = True
    if ko.get("boostText"):
        entry["boostText"] = ko["boostText"]
    if code in ("32006",):
        entry["defaultCounters"] = 2
        entry["counterName"] = "강철"
    if code in ("32051",):  # 기본덱 전수조사 구간6~7: 에너지/천재/힘 재판은 Max 1 per deck뿐이라 maxOne 아님
        entry["maxOne"] = True
    # 질량 형태 업그레이드(32031a/b)는 덱에 넣지 않고 셋업으로 놓인다 — 인쇄 비용이 없어 0 으로 둔다(비전 26002 와 같다).
    if code in ("32031a", "32031b"):
        entry["cost"] = 0
    return entry


def main():
    check = "--check" in sys.argv
    db = json.load(open(DATA, encoding="utf-8"))
    cdb = {c["code"]: c for c in json.load(open(CDB, encoding="utf-8"))
           if c.get("pack_code") == "mut_gen" and c["code"] < "32060"}
    made = []
    for code in sorted(cdb):
        if code not in CARDS:
            print("  ! 한국어 문구 없음:", code)
            continue
        made.append(build_card(cdb[code]))
    print(f"카드 {len(made)}장 준비")

    total_print = sum(e["qty"] for e in made if e["type"] not in ("Hero", "AlterEgo"))
    print(f"인쇄 장수(영웅 면 제외): {total_print}")

    if check:
        for e in made:
            print(f"  {e['code']:7} {e['type']:10} {e['ko']:16} set={e['set']:14} qty={e['qty']} dl={e.get('deckLimit')}")
        return 0

    cards = db["cards"]
    for e in made:
        cards[e["code"]] = e
    # 카드 키 정렬(코드 순) — 파일 비교가 쉽도록.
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

    json.dump(db, open(DATA, "w", encoding="utf-8"), ensure_ascii=False, indent=2)
    print("cards.json 갱신 완료")
    return 0


if __name__ == "__main__":
    sys.exit(main())
