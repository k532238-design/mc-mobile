# -*- coding: utf-8 -*-
"""v3.12 — 뮤턴트 제네시스(Wave 6-3) 데이터 병합.

`build/marvelcdb_cards_all.json` 의 수치를 그대로 쓰고, 이름·효과문은 `ko_wave63.py` 의 한국어를 쓴다.
  · 사이클롭스 영웅 팩(33001~33035, 36장) · 피닉스 영웅 팩(34001~34035, 37장) = 73장
  · 기본 자원 재판 6장(33024~33026 · 34025~34027)

실행:
    python3 tools/gen_wave63.py            # cards.json 반영
    python3 tools/gen_wave63.py --check    # 반영 없이 요약만
"""
import json
import os
import sys

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "..", "MarvelChampionsPC.Engine", "Data", "cards.json")
CDB = os.path.join(ROOT, "..", "build", "marvelcdb_cards_all.json")
sys.path.insert(0, ROOT)
from ko_wave63 import CARDS  # noqa: E402

TYPE_MAP = {
    "hero": "Hero", "alter_ego": "AlterEgo", "ally": "Ally", "event": "Event",
    "upgrade": "Upgrade", "support": "Support", "resource": "Resource",
    "obligation": "Obligation", "villain": "Villain", "main_scheme": "MainScheme",
    "side_scheme": "SideScheme", "minion": "Minion", "treachery": "Treachery",
    "attachment": "Attachment", "environment": "Environment",
}

# 세트 표기 — MarvelCDB 는 성향·공용 카드에 세트가 없다.
# 어느 영웅 팩에서 왔는지로 채워, 그 영웅을 해금하면 쓸 수 있게 한다(기존 영웅 팩과 같은 규칙).
SET_OVERRIDE = {}
for _c in range(33011, 33027):
    SET_OVERRIDE[str(_c)] = "cyclops"
for _c in range(33032, 33036):
    SET_OVERRIDE[str(_c)] = "cyclops"
for _c in range(34014, 34028):
    SET_OVERRIDE[str(_c)] = "phoenix"
for _c in range(34032, 34036):
    SET_OVERRIDE[str(_c)] = "phoenix"

RES_KEYS = (("resource_energy", "energy"), ("resource_mental", "mental"),
            ("resource_physical", "physical"), ("resource_wild", "wild"))

# 프리콘 기본 덱 — 인쇄 장수 그대로(각 40장). MarvelCDB 공개 덱리스트(23546·23548) 기준.
# 사이클롭스 덱의 34023·34025·34027 은 같은 카드의 피닉스 팩 재판이라 자기 팩 코드로 적는다.
DECKS = {
    "cyclops-leadership": dict(ko="사이클롭스 — 지휘", entries=[
        ("33002", 1), ("33003", 1), ("33004", 1), ("33005", 2), ("33006", 2), ("33007", 2),
        ("33008", 1), ("33009", 2), ("33010", 3),
        ("33011", 1), ("33012", 1), ("33013", 1), ("33014", 1), ("33015", 3), ("33016", 3),
        ("33017", 3), ("33018", 2),
        ("33019", 1), ("33020", 1), ("33021", 1), ("33022", 3),
        ("33023", 1), ("33024", 1), ("33025", 1), ("33026", 1),
    ]),
    "phoenix-justice": dict(ko="피닉스 — 정의", entries=[
        ("34003", 1), ("34004", 1), ("34005", 1), ("34006", 1), ("34007", 1), ("34008", 1),
        ("34009", 1), ("34010", 2), ("34011", 2), ("34012", 2), ("34013", 2),
        ("34014", 1), ("34015", 1), ("34016", 3), ("34017", 3), ("34018", 3), ("34019", 3),
        ("34020", 2),
        ("34021", 1), ("34022", 1), ("34023", 1), ("34024", 3), ("34025", 1), ("34026", 1),
        ("34027", 1),
    ]),
}

HEROES = [
    dict(key="cyclops", ko="사이클롭스", sub="스콧 서머스", faction="지휘",
         hero="33001a", alter="33001b", deck="cyclops-leadership", obligation="33027",
         nemesis={"minion": "33028", "scheme": "33029"}, pack="cyclops"),
    dict(key="phoenix", ko="피닉스", sub="진 그레이", faction="정의",
         hero="34001a", alter="34001b", deck="phoenix-justice", obligation="34028",
         nemesis={"minion": "34029", "scheme": "34030"}, pack="phoenix"),
]

# 인쇄 키워드(데이터 플래그) — 본문 첫 줄과 별개로 엔진이 직접 읽는 값.
TEMPORARY = {"33005", "33006", "33007"}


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
    if c.get("permanent"):
        entry["permanent"] = True
    if c.get("is_unique"):
        entry["unique"] = True
    if ko.get("boostText"):
        entry["boostText"] = ko["boostText"]
    if code in TEMPORARY:
        entry["temporary"] = True
    if code in ("34024",):  # 기본덱 전수조사 구간6~7: 휴식 시간만 Max 1 per player, 에너지/천재/힘 재판은 아님
        entry["maxOne"] = True
    # 피닉스 포스는 덱에 넣지 않고 셋업으로 놓인다 — 인쇄 비용이 없어 0 으로 둔다(섀도우캣 질량 형태와 같다).
    if code in ("34002a", "34002b"):
        entry["cost"] = 0
    return entry


def main():
    check = "--check" in sys.argv
    db = json.load(open(DATA, encoding="utf-8"))
    cdb = {c["code"]: c for c in json.load(open(CDB, encoding="utf-8"))
           if c.get("pack_code") in ("cyclops", "phoenix")}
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
            print(f"  {e['code']:7} {e['type']:10} {e['ko']:16} set={e['set']:15} qty={e['qty']} "
                  f"dl={e.get('deckLimit')} text={e['text'][:28]!r}")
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

    json.dump(db, open(DATA, "w", encoding="utf-8"), ensure_ascii=False, indent=2)
    print("cards.json 갱신 완료")
    return 0


if __name__ == "__main__":
    sys.exit(main())
