# -*- coding: utf-8 -*-
"""v3.14 — 갬빗 · 로그(Wave 6-5) 데이터 병합.

`build/marvelcdb_cards_all.json` 의 수치를 그대로 쓰고, 이름·효과문은 `ko_wave65.py` 의 한국어를 쓴다.
  · 갬빗 영웅 팩(gambit, 37xxx) 36장 · 로그 영웅 팩(rogue, 38xxx) 36장 = 72장
  · 재판 15장은 자기 팩 코드로 등록하되 `Canonical` 이 본판으로 묶는다(번역은 기존 것을 그대로).
  · 모듈러 2종 추가 — 엑소더스(exodus) · 레이버(reavers)
  · 추천 기본 덱 2종 — 갬빗 — 정의(15+25=40) · 로그 — 보호(15+25=40)

실행:
    python3 tools/gen_wave65.py            # cards.json 반영
    python3 tools/gen_wave65.py --check    # 반영 없이 요약만
"""
import json
import os
import sys

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "..", "MarvelChampionsPC.Engine", "Data", "cards.json")
CDB = os.path.join(ROOT, "..", "build", "marvelcdb_cards_all.json")
sys.path.insert(0, ROOT)
from ko_wave65 import CARDS  # noqa: E402

TYPE_MAP = {
    "hero": "Hero", "alter_ego": "AlterEgo", "ally": "Ally", "event": "Event",
    "upgrade": "Upgrade", "support": "Support", "resource": "Resource",
    "obligation": "Obligation", "villain": "Villain", "main_scheme": "MainScheme",
    "side_scheme": "SideScheme", "minion": "Minion", "treachery": "Treachery",
    "attachment": "Attachment", "environment": "Environment",
}

# 고유 세트만 set 을 남긴다 — 팩의 일반 성향·공용 카드는 set: ""(CARD_RULES).
OWN_SETS = {"gambit", "gambit_nemesis", "rogue", "rogue_nemesis", "exodus", "reavers"}

# 재판 — 기존 본판의 한국어(이름·문구)를 그대로 가져온다.
REPRINT = {
    "37014": "08013",   # 기습 (Stealth Strike)
    "37016": "34020",   # 정의에 대한 열정 (Passion for Justice)
    "37017": "32019",   # 프로페서 X
    "37018": "36025",   # 엑스맨션
    "37020": "18020",   # 치고 빠지기 (Hit and Run)
    "37022": "01088",   # 에너지
    "37023": "01089",   # 천재
    "37024": "01090",   # 힘
    "38013": "09020",   # 침착함 (Unflappable)
    "38015": "05014",   # 선제 공격 (Preemptive Strike)
    "38017": "32018",   # 방어 에너지 (Defensive Energy)
    "38020": "37019",   # 미녀와 도둑 (갬빗 팩과 같은 카드)
    "38021": "01088",
    "38022": "01089",
    "38023": "01090",
}

RES_KEYS = (("resource_energy", "energy"), ("resource_mental", "mental"),
            ("resource_physical", "physical"), ("resource_wild", "wild"))

HEROES = [
    dict(key="gambit", ko="갬빗", sub="레미 르보", faction="정의",
         hero="37001a", alter="37001b", deck="gambit-justice", obligation="37025",
         nemesis={"minion": "37026", "scheme": "37027"}, pack="gambit"),
    dict(key="rogue", ko="로그", sub="안나 마리", faction="보호",
         hero="38001a", alter="38001b", deck="rogue-protection", obligation="38024",
         nemesis={"minion": "38025", "scheme": "38026"}, pack="rogue"),
]

# 조우 모듈러 2종 — 영웅 팩에 함께 든 모듈러 세트.
MODULES = [
    dict(key="exodus", ko="엑소더스", en="Exodus",
         entries=[("37032", 1), ("37033", 1), ("37034", 2), ("37035", 2)]),
    dict(key="reavers", ko="레이버", en="Reavers",
         entries=[("38029", 1), ("38030", 1), ("38031", 1), ("38032", 1), ("38033", 1),
                  ("38034", 1), ("38035", 2)]),
]

# 인쇄 카운터(데이터).
COUNTERS = {
    "37001a": (0, "전하"),     # 카드 능력으로만 쌓인다 — 이름만 지정.
    "37001b": (0, "전하"),
    "37003": None,
    "37013": (3, "요원"),
    "38003": (3, "전하"),
    "38010": (3, "빙결"),
    "38014": (3, "유도"),
}

# 보복 — 인쇄값.
RETALIATE = {"37032": 1}
# 플레이어당 최대 1장.
MAX_ONE = {"37013", "37030", "38013", "38014", "38019", "38028"}
# 기본 덱 전수조사 구간8(2026-12-26) — 38013 침착함 본문 Max 1 per player인데 필드 누락.

# 셋업에서 미리 놓는 카드(덱에 섞지 않는다) — 로그의 접촉.
SIDEBOARD = {"38002"}

# 프리콘 25칸(성향·공용)을 넘는 기본 카드 — 덱에는 넣지 않는다(카드 풀에는 남는다).
#  갬빗 팩은 저스티스 13 + 기본 15 로 28장이라 3장을 덜어야 40장이 된다.
DECK_EXCLUDE = {"37031"}   # 엑스맨의 가르침(x3)


def res_list(c):
    out = []
    for key, name in RES_KEYS:
        v = c.get(key)
        if not v:
            continue
        n = v if isinstance(v, int) else 1
        out.extend([name] * n)
    return out


def build_card(c, canon):
    code = c["code"]
    ko = CARDS.get(code, {})
    typ = TYPE_MAP[c["type_code"]]
    reprint_src = None
    if code in REPRINT:
        src = canon.get(REPRINT[code], {})
        if not src and REPRINT[code] in CARDS:
            src = CARDS[REPRINT[code]]
        reprint_src = src
        ko = dict(kind="reprint", ko=src.get("ko") or ko.get("ko") or c["name"],
                  text=src.get("text", ""))
    set_code = c.get("card_set_code") or ""
    entry = {
        "code": code,
        "ko": ko.get("ko") or c.get("name", ""),
        "en": c.get("name", ""),
        "stage": "",
        "type": typ,
        "set": set_code if set_code in OWN_SETS else "",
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
    # 재판 카드는 MarvelCDB 가 인쇄 수치를 비워 두는 경우가 있다 — 본판 수치로 채운다.
    if reprint_src:
        for field in ("atk", "thw", "def", "hp", "boost"):
            if not entry.get(field) and reprint_src.get(field):
                entry[field] = reprint_src[field]
        if not entry["res"] and reprint_src.get("res"):
            entry["res"] = list(reprint_src["res"])
    cnt = COUNTERS.get(code)
    if cnt:
        entry["defaultCounters"], entry["counterName"] = cnt
    elif code in ("37001a", "37001b"):
        entry["counterName"] = "전하"
    if code in RETALIATE:
        entry["retaliate"] = RETALIATE[code]
    if code in MAX_ONE:
        entry["maxOne"] = True
    return entry


def build_deck(entries, aspect):
    """추천 기본 덱 — 고유 15 + 그 영웅의 성향 + 공용 = 40 (셋업 카드 제외).

    영웅 팩에는 다른 성향 카드도 3장씩 들어 있다(갬빗 팩의 작전실=공격,
    로그 팩의 의무실=지휘). 그것들은 프리콘 덱에 넣지 않는다.
    """
    out = []
    for e in entries:
        if e["type"] in ("Hero", "AlterEgo", "Obligation"):
            continue
        if e["code"] in SIDEBOARD or e["code"] in DECK_EXCLUDE:
            continue
        if e["faction"] not in ("hero", aspect, "basic"):
            continue
        out.append((e["code"], e["qty"]))
    return sorted(out)


def main():
    check = "--check" in sys.argv
    db = json.load(open(DATA, encoding="utf-8"))
    canon = db["cards"]
    cdb = {c["code"]: c for c in json.load(open(CDB, encoding="utf-8"))
           if c.get("pack_code") in ("gambit", "rogue")}
    made = []
    for code in sorted(cdb):
        if code not in CARDS and code not in REPRINT:
            print("  ! 한국어 문구 없음:", code)
            continue
        made.append(build_card(cdb[code], canon))
    print(f"카드 {len(made)}장 준비 (MarvelCDB {len(cdb)}장)")

    for e in made:
        if not e["text"] and e["type"] not in ("Hero", "AlterEgo"):
            print("  ! 문구 비어 있음:", e["code"])

    for hero, prefix, asp in (("gambit", "37", "justice"), ("rogue", "38", "protection")):
        part = [e for e in made if e["code"].startswith(prefix)]
        deck = build_deck(part, asp)
        print(f"  {hero}: 카드 {len(part)}장 · 덱 {sum(n for _, n in deck)}장 / {len(deck)}종")

    if check:
        for e in made:
            print(f"  {e['code']:7} {e['type']:10} {e['ko']:16} set={e['set']:15} "
                  f"qty={e['qty']} dl={e.get('deckLimit')} text={e['text'][:24]!r}")
        return 0

    cards = db["cards"]
    for e in made:
        cards[e["code"]] = e
    db["cards"] = {k: cards[k] for k in sorted(cards)}

    for hero, prefix, ko, asp in (("gambit", "37", "갬빗 — 정의", "justice"),
                                  ("rogue", "38", "로그 — 보호", "protection")):
        key = hero + ("-justice" if hero == "gambit" else "-protection")
        deck = build_deck([e for e in made if e["code"].startswith(prefix)], asp)
        db["decks"][key] = {"ko": ko, "entries": [{"code": c, "n": n} for c, n in deck]}
        print(f"  덱 {key}: {sum(n for _, n in deck)}장")

    existing = {h["key"] for h in db["herodecks"]}
    for h in HEROES:
        if h["key"] in existing:
            db["herodecks"] = [x if x["key"] != h["key"] else h for x in db["herodecks"]]
        else:
            db["herodecks"].append(h)
        print(f"  영웅 {h['key']} 등록")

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
