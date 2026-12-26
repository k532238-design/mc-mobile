# -*- coding: utf-8 -*-
"""v3.15 (Wave 6-6) — 모조매니아(MojoMania) 시나리오 팩 데이터 병합.

`build/marvelcdb_cards_all.json` 의 39xxx 카드 81장(71종)을 수치·영문 원문 그대로 옮기고,
이름·한국어 효과문은 `ko_wave66.py` 에서 가져온다.

  · 카드 81장 — 마고그 11 · 스파이럴 10 · 모조 13 · 장르 모듈러 6종 36 · 롱샷 1 (전부 신규, 재판 0장)
  · 시나리오 3종(마고그 · 스파이럴 · 모조) + 모듈러 7종(범죄·판타지·호러·SF·시트콤·서부극·롱샷)

실행:
    python3 tools/gen_wave66.py            # cards.json 반영
    python3 tools/gen_wave66.py --check    # 반영 없이 요약만
"""
import json
import os
import sys

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "..", "MarvelChampionsPC.Engine", "Data", "cards.json")
CDB = os.path.join(ROOT, "..", "build", "marvelcdb_cards_all.json")
sys.path.insert(0, ROOT)
from ko_wave66 import CARDS, META  # noqa: E402

TYPE_MAP = {
    "hero": "Hero", "alter_ego": "AlterEgo", "ally": "Ally", "event": "Event",
    "upgrade": "Upgrade", "support": "Support", "resource": "Resource",
    "obligation": "Obligation", "villain": "Villain", "main_scheme": "MainScheme",
    "side_scheme": "SideScheme", "minion": "Minion", "treachery": "Treachery",
    "attachment": "Attachment", "environment": "Environment",
}

PACK = "mojo"

# 장르 모듈러 6종 — 각 세트의 [[쇼]] 환경 카드가 따로 쓰인다(스파이럴 쇼 덱 · 모조 따로 놓기).
MODULES = [
    dict(key="crime", ko="범죄", en="Crime",
         entries=["39035", "39036", "39037", "39038", "39039", "39040"], env="39035"),
    dict(key="fantasy", ko="판타지", en="Fantasy",
         entries=["39041", "39042", "39043", "39044", "39045", "39046"], env="39041"),
    dict(key="horror", ko="호러", en="Horror",
         entries=["39047", "39048", "39049", "39050", "39051", "39052"], env="39047"),
    dict(key="sci_fi", ko="SF", en="Sci-Fi",
         entries=["39053", "39054", "39055", "39056", "39057", "39058", "39059"], env="39053"),
    dict(key="sitcom", ko="시트콤", en="Sitcom",
         entries=["39060", "39061", "39062", "39063", "39064", "39065"], env="39060"),
    dict(key="western", ko="서부극", en="Western",
         entries=["39066", "39067", "39068", "39069", "39070"], env="39066"),
    dict(key="longshot", ko="롱샷", en="Longshot", entries=["39071"], env=""),
]

# 시나리오의 조우 덱에 들어가는 카드(환경·1A·빌런·메인 음모는 뺀다).
ENCOUNTER_ENTRIES = {
    "magog": ["39005", "39006", "39007", "39008", "39009", "39010", "39010", "39011"],
    # 39016(추적)·39017(궁지에 몰리다!)은 셋업이 직접 놓거나 쇼 덱에 섞으므로 조우 덱에 넣지 않는다.
    "spiral": ["39018", "39018", "39019", "39019", "39020", "39021"],
    "mojo": ["39027", "39028", "39029", "39029", "39030", "39031", "39032", "39032",
             "39033", "39033", "39034"],
}

SCENARIOS = [
    dict(key="magog", ko="마고그", en="Magog", set="magog", pack=PACK,
         recommend="crime", unlockAfter="magneto",
         villain=dict(normal=["39001a"], expert=["39001b"]),
         main=[dict(code="39002b", threat=6, esc=2, lose=False)],
         setup="magog",
         modules=["crime", "fantasy", "horror", "sci_fi", "sitcom", "western", "longshot"],
         modulesPick=1),
    dict(key="spiral", ko="스파이럴", en="Spiral", set="spiral", pack=PACK,
         recommend="horror", unlockAfter="magog",
         # 구간7 동기화 — 일반은 (I)(II), 전문가만 (II)(III) (2026-12-12 웨이브7 확인 필요 2).
         villain=dict(normal=["39012a", "39013a"],
                      expert=["39013a", "39014a"]),
         main=[dict(code="39015b", threat=15, esc=1, lose=True)],
         setup="spiral",
         modules=["crime", "fantasy", "horror", "sci_fi", "sitcom", "western"],
         modulesPick=3),
    dict(key="mojo", ko="모조", en="Mojo", set="mojo", pack=PACK,
         recommend="sitcom", unlockAfter="spiral",
         villain=dict(normal=["39022", "39023"], expert=["39023", "39024"]),
         main=[dict(code="39025b", threat=25, esc=1, lose=True)],
         setup="mojo",
         modules=["crime", "fantasy", "horror", "sci_fi", "sitcom", "western", "longshot"],
         modulesPick=2),
]

RES_KEYS = (("resource_energy", "energy"), ("resource_mental", "mental"),
            ("resource_physical", "physical"), ("resource_wild", "wild"))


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
    ko = CARDS[code]
    meta = META.get(code, {})
    typ = TYPE_MAP[c["type_code"]]
    entry = {
        "code": code,
        "ko": ko["ko"],
        "en": c["name"],
        "stage": "",
        "type": typ,
        "set": (c.get("card_set_code", "") or "").replace("sci-fi", "sci_fi"),
        "faction": "encounter",
        "cost": -1,
        "atk": int(c.get("attack") or 0) + int(meta.get("atk") or 0),
        "thw": int(c.get("thwart") or 0),
        "def": 0,
        "hp": int(c.get("health") or 0),
        "rec": 0,
        "sch": int(c.get("scheme") or 0) + int(meta.get("sch") or 0),
        "threat": 0,
        "baseThreat": int(c.get("base_threat") or 0),
        "esc": int(c.get("escalation_threat") or 0),
        "boost": int(c.get("boost") or 0),
        "hand": 0,
        "hazard": 0,
        "accel": int(c.get("acceleration") or 0),
        "qty": int(c.get("quantity") or 1),
        "text": ko["text"],
        "textEn": (c.get("text") or "").replace("\r\n", "\n"),
        "traits": c.get("real_traits") or c.get("traits") or "",
        "res": res_list(c),
        "flavor": ko.get("flavor", ""),
    }
    if ko.get("boostText"):
        entry["boostText"] = ko["boostText"]
    if c.get("is_unique") or meta.get("unique"):
        entry["unique"] = True
    if meta.get("retaliate"):
        entry["retaliate"] = meta["retaliate"]
    if meta.get("counters"):
        entry["defaultCounters"] = meta["counters"]
        entry["counterName"] = meta.get("counterName", "")
    if meta.get("villainous") or "Villainous." in (c.get("text") or ""):
        entry["villainous"] = True
    if meta.get("tough") or (c.get("text") or "").startswith("Toughness."):
        entry["tough"] = True
    if meta.get("perHeroHp") or c.get("health_per_hero"):
        entry["hpPerHero"] = True
    if c.get("permanent"):
        entry["permanent"] = True
    if meta.get("surge"):
        entry["surge"] = True
    if meta.get("quickstrike") or "Quickstrike." in (c.get("text") or ""):
        entry["quickstrike"] = True
    incite = meta.get("incite") or 0
    if incite:
        entry["incite"] = incite
    if typ == "SideScheme":
        entry["deckLimit"] = 1
    return entry


def main():
    check = "--check" in sys.argv
    db = json.load(open(DATA, encoding="utf-8"))
    dump = json.load(open(CDB, encoding="utf-8"))
    mojo = {c["code"]: c for c in dump if c["code"].startswith("39")}
    missing = sorted(set(CARDS) - set(mojo))
    if missing:
        raise SystemExit("CDB 덤프에 없는 코드: " + ", ".join(missing))

    cards = {}
    for code in sorted(CARDS):
        cards[code] = build_card(mojo[code])

    # 새 카드만 넣는다(기존 재판·중복 0장 확인).
    dup = [c for c in cards if c in db["cards"]]
    if dup:
        raise SystemExit("이미 있는 카드 코드: " + ", ".join(dup))

    modules = []
    for m in MODULES:
        modules.append({
            "key": m["key"], "ko": m["ko"], "en": m["en"],
            "entries": [{"code": c, "n": 1} for c in m["entries"]],
            "showEnvironment": m["env"],
        })

    scenarios = []
    for s in SCENARIOS:
        entry = {
            "key": s["key"], "ko": s["ko"], "en": s["en"], "set": s["set"], "pack": s["pack"],
            "recommend": s["recommend"], "setup": s["setup"],
            "visibleBeforeUnlock": False, "unlockAfter": s["unlockAfter"],
            "villain": s["villain"], "main": s["main"],
            "modules": s["modules"], "modulesPick": s["modulesPick"],
            # 구간8 — 같은 코드 중복 분할(x1씩 두 번)을 x2 한 항목으로 합산한다.
            "entries": [{"code": c, "n": ENCOUNTER_ENTRIES[s["key"]].count(c)}
                        for c in dict.fromkeys(ENCOUNTER_ENTRIES[s["key"]])],
        }
        scenarios.append(entry)

    print("카드 %d장 (마고그 %d · 스파이럴 %d · 모조 %d · 모듈러 %d · 롱샷 %d)" % (
        len(cards),
        sum(1 for c in cards if cards[c]["set"] == "magog"),
        sum(1 for c in cards if cards[c]["set"] == "spiral"),
        sum(1 for c in cards if cards[c]["set"] == "mojo"),
        sum(1 for c in cards if cards[c]["set"] in ("crime", "fantasy", "horror", "sci_fi", "sitcom", "western")),
        # (아래 합계가 81이 되도록 sci_fi 표기로 통일한다)
        sum(1 for c in cards if cards[c]["set"] == "longshot"),
    ))
    print("모듈러 %d종 · 시나리오 %d종" % (len(modules), len(scenarios)))
    if check:
        return

    db["cards"].update(cards)
    db["modules"].extend(modules)
    db["scenarios"].extend(scenarios)
    json.dump(db, open(DATA, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("cards.json 반영 완료 — 총 카드 %d장" % len(db["cards"]))


if __name__ == "__main__":
    main()
