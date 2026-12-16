# -*- coding: utf-8 -*-
"""v3.10 — 뮤턴트 제네시스(Wave 6-2) 데이터 병합.

  · 세이버투스 · 프로젝트 와이드어웨이크 · 마스터 몰드 · 맨션 어택 · 매그니토 시나리오 5종 (32060~32158)
  · 모듈러 5종(형제단·미스티크·무관용 작전·센티넬즈·아콜라이츠) + 캠페인 전용 '미래의 과거' 덱(32166~32170)
  · 캠페인 카드 5세트(32171a/b~32175a/b) + 역할 업그레이드 4종×5장(32176~32195)

실행:
    python3 tools/gen_wave62.py            # cards.json 반영
    python3 tools/gen_wave62.py --check    # 반영 없이 요약만
"""
import json
import os
import sys

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "..", "MarvelChampionsPC.Engine", "Data", "cards.json")
CDB = os.path.join(ROOT, "..", "build", "marvelcdb_cards_all.json")
sys.path.insert(0, ROOT)
from ko_wave62 import CARDS  # noqa: E402

TYPE_MAP = {
    "hero": "Hero", "alter_ego": "AlterEgo", "ally": "Ally", "event": "Event",
    "upgrade": "Upgrade", "support": "Support", "resource": "Resource",
    "obligation": "Obligation", "villain": "Villain", "main_scheme": "MainScheme",
    "side_scheme": "SideScheme", "minion": "Minion", "treachery": "Treachery",
    "attachment": "Attachment", "environment": "Environment",
}

RES_KEYS = (("resource_energy", "energy"), ("resource_mental", "mental"),
            ("resource_physical", "physical"), ("resource_wild", "wild"))

# ── 캠페인 전용 플레이어 카드(역할 업그레이드) — 덱 빌딩 풀에 넣지 않는다.
ROLE_SETS = {
    32176: "brawler", 32177: "brawler", 32178: "brawler", 32179: "brawler", 32180: "brawler",
    32181: "commander", 32182: "commander", 32183: "commander", 32184: "commander", 32185: "commander",
    32186: "defender", 32187: "defender", 32188: "defender", 32189: "defender", 32190: "defender",
    32191: "peacekeeper", 32192: "peacekeeper", 32193: "peacekeeper", 32194: "peacekeeper", 32195: "peacekeeper",
}
CAMPAIGN_CARDS = {**{f"{c}": s for c, s in ROLE_SETS.items()},
                  "32171a": "mut_gen_campaign", "32171b": "mut_gen_campaign",
                  "32172a": "mut_gen_campaign", "32172b": "mut_gen_campaign",
                  "32173a": "mut_gen_campaign", "32173b": "mut_gen_campaign",
                  "32174a": "mut_gen_campaign", "32174b": "mut_gen_campaign",
                  "32175a": "mut_gen_campaign", "32175b": "mut_gen_campaign"}

MODULES = {
    "brotherhood": dict(ko="형제단", en="Brotherhood", set="brotherhood"),
    "mystique": dict(ko="미스티크", en="Mystique", set="mystique"),
    "zero_tolerance": dict(ko="무관용 작전", en="Zero Tolerance", set="zero_tolerance"),
    "sentinels": dict(ko="센티넬즈", en="Sentinels", set="sentinels"),
    "acolytes": dict(ko="아콜라이츠", en="Acolytes", set="acolytes"),
}

SCENARIOS = [
    dict(key="sabretooth", ko="세이버투스", en="Sabretooth", set="sabretooth", recommend="brotherhood",
         unlockAfter="venom_goblin", fixedModules=["brotherhood", "mystique"],
         villain=dict(normal=["32060", "32061"], expert=["32061", "32062"]),
         main=[dict(code="32063b", threat=0, esc=1, lose=True, noThreshold=True),
               dict(code="32064b", threat=9, esc=1, lose=True)],
         campaign="mut_gen", order=1),
    dict(key="project_wideawake", ko="프로젝트 와이드어웨이크", en="Project Wideawake", set="project_wideawake",
         recommend="sentinels", unlockAfter="sabretooth", fixedModules=["sentinels", "zero_tolerance"],
         villain=dict(normal=["32084", "32085"], expert=["32085", "32086"]),
         main=[dict(code="32087b", threat=0, esc=1, lose=False, noThreshold=True)],
         campaign="mut_gen", order=2),
    dict(key="master_mold", ko="마스터 몰드", en="Master Mold", set="master_mold", recommend="zero_tolerance",
         unlockAfter="project_wideawake", fixedModules=["zero_tolerance", "sentinels"],
         villain=dict(normal=["32109", "32110"], expert=["32110", "32111"]),
         main=[dict(code="32112b", threat=6, esc=1, lose=False),
               dict(code="32113b", threat=8, esc=1, lose=True)],
         campaign="mut_gen", order=3),
    dict(key="mansion_attack", ko="맨션 어택", en="Mansion Attack", set="mansion_attack", recommend="mystique",
         unlockAfter="master_mold", fixedModules=["mystique", "brotherhood"],
         villain=dict(normal=["32121a", "32122a", "32123a", "32124a"],
                      expert=["32121b", "32122b", "32123b", "32124b"]),
         main=[dict(code="32125b", threat=0, esc=1, lose=False, noThreshold=True),
               dict(code="32126b", threat=7, esc=1, lose=False)],
         campaign="mut_gen", order=4),
    dict(key="magneto", ko="매그니토", en="Magneto", set="magneto_villain", recommend="acolytes",
         unlockAfter="mansion_attack", fixedModules=["acolytes"],
         villain=dict(normal=["32138", "32139"], expert=["32139", "32140"]),
         main=[dict(code="32141b", threat=5, esc=1, lose=False),
               dict(code="32142b", threat=6, esc=1, lose=False),
               dict(code="32143b", threat=7, esc=1, lose=True)],
         campaign="mut_gen", order=5),
]

# 조우 덱에 넣지 않는 카드(따로 놓는 동료·뒷면·A면·빌런·메인 음모)
EXCLUDE_FROM_DECK = {
    # 세이버투스
    "32060", "32061", "32062", "32063", "32063a", "32063b", "32064", "32064a", "32064b",
    "32065b", "32066",
    # 프로젝트 와이드어웨이크
    "32084", "32085", "32086", "32087", "32087a", "32087b", "32088b", "32089", "32090", "32091", "32092",
    # 마스터 몰드
    "32109", "32110", "32111", "32112", "32112a", "32112b", "32113", "32113a", "32113b",
    # 맨션 어택
    "32121a", "32121b", "32122a", "32122b", "32123a", "32123b", "32124a", "32124b",
    "32125", "32125a", "32125b", "32126", "32126a", "32127", "32127a", "32128", "32128a",
    "32129", "32129a",
    # 매그니토
    "32138", "32139", "32140", "32141", "32141a", "32141b", "32142", "32142a", "32142b",
    "32143", "32143a", "32143b", "32144a", "32144b", "32145a", "32145b",
    # 캠페인·역할
    "32171a", "32171b", "32172a", "32172b", "32173a", "32173b", "32174a", "32174b",
    "32175a", "32175b",
}
for _c in range(32176, 32196):
    EXCLUDE_FROM_DECK.add(str(_c))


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
    setcode = CAMPAIGN_CARDS.get(code, c.get("card_set_code") or "")
    faction = c.get("faction_code") or "basic"
    if code in ROLE_SETS:
        faction = "campaign"
    entry = {
        "code": code,
        "ko": ko.get("ko") or c.get("name", ""),
        "en": c.get("name", ""),
        "stage": "",
        "type": typ,
        "set": setcode,
        "faction": faction,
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
    elif typ in ("Minion", "SideScheme", "Attachment", "Treachery", "Obligation", "Environment"):
        entry["deckLimit"] = 1
    if c.get("scheme_crisis"):
        entry["crisis"] = 1
    if c.get("scheme_amplify"):
        entry["amplify"] = c.get("scheme_amplify")
    if c.get("permanent"):
        entry["permanent"] = True
    if c.get("is_unique"):
        entry["unique"] = True
    if c.get("guard"):
        entry["guard"] = True
    if c.get("quickstrike"):
        entry["quickstrike"] = True
    if c.get("surge"):
        entry["surge"] = True
    if c.get("retaliate"):
        entry["retaliate"] = c.get("retaliate")
    if ko.get("boostText"):
        entry["boostText"] = ko["boostText"]
    if code == "32066":
        entry["deckLimit"] = 1
    if code.isdigit() and int(code) in ROLE_SETS:
        entry["campaignOnly"] = True
    if code in ("32171b", "32172b") and entry["cost"] < 0:
        entry["cost"] = 0
    return entry


def module_entries(cards, setcode):
    out = []
    for code in sorted(cards):
        c = cards[code]
        if c.get("card_set_code") != setcode:
            continue
        if code in EXCLUDE_FROM_DECK:
            continue
        if c["type_code"] in ("villain", "main_scheme", "hero", "alter_ego"):
            continue
        out.append({"code": code, "n": c.get("quantity") or 1})
    return out


def scenario_entries(cards, setcode):
    out = []
    for code in sorted(cards):
        c = cards[code]
        if c.get("card_set_code") != setcode:
            continue
        if code in EXCLUDE_FROM_DECK:
            continue
        if c["type_code"] in ("villain", "main_scheme", "hero", "alter_ego"):
            continue
        out.append({"code": code, "n": c.get("quantity") or 1})
    return out


def main():
    check = "--check" in sys.argv
    db = json.load(open(DATA, encoding="utf-8"))
    all_cdb = json.load(open(CDB, encoding="utf-8"))
    cdb = {c["code"]: c for c in all_cdb if c.get("pack_code") == "mut_gen" and "32060" <= c["code"] <= "32195"}
    made = []
    missing = []
    for code in sorted(cdb):
        if code not in CARDS:
            missing.append(code)
            continue
        made.append(build_card(cdb[code]))
    print(f"카드 {len(made)}장 준비 (한국어 누락 {len(missing)}: {missing})")

    total_print = sum(e["qty"] for e in made)
    print(f"인쇄 매수 합계: {total_print}")

    if check:
        for e in made:
            print(f"  {e['code']:7} {e['type']:10} {e['ko']:22} set={e['set']:16} qty={e['qty']} "
                  f"th={e['threat']} bt={e['baseThreat']} hz={e['hazard']} ac={e['accel']}")
        return 0

    cards = db["cards"]
    for e in made:
        cards[e["code"]] = e
    db["cards"] = {k: cards[k] for k in sorted(cards)}

    # 모듈러 5종
    mods = {m["key"]: m for m in db["modules"]}
    for key, info in MODULES.items():
        entries = module_entries(cdb, info["set"])
        mods[key] = {"key": key, "ko": info["ko"], "en": info["en"], "entries": entries}
        print(f"  모듈러 {key}: {sum(x['n'] for x in entries)}장")
    db["modules"] = [mods[k] for k in mods if k in MODULES] + [m for m in db["modules"] if m["key"] not in MODULES]
    db["modules"] = sorted(db["modules"], key=lambda m: m["key"])

    # 캠페인 전용 '미래의 과거' 덱 — 일반 모듈러가 아니다.
    fp = [{"code": c, "n": 1} for c in ["32166", "32167", "32168", "32169", "32170"]]
    db["campaignDecks"] = {"future_past": {"ko": "미래의 과거", "en": "Future Past", "entries": fp}}

    # 시나리오 5종
    scen = {s["key"]: s for s in db["scenarios"]}
    new_keys = {info["key"] for info in SCENARIOS}
    for info in SCENARIOS:
        entries = scenario_entries(cdb, info["set"])
        # 동봉 모듈러 세트 카드도 이 시나리오 조우 덱의 일부로 적어 둔다(고정 모듈러와 겹쳐도 합산하지 않는다 —
        #  BuildEncounter 는 시나리오 entries + 모듈러 + standard 로 조우 덱을 만든다).
        mod_cards = []
        for mk in info["fixedModules"]:
            for e in mods[mk]["entries"]:
                mod_cards.append(e)
        scen[info["key"]] = {
            "key": info["key"], "ko": info["ko"], "en": info["en"], "set": info["set"], "pack": "mut_gen",
            "recommend": info["recommend"], "visibleBeforeUnlock": False, "unlockAfter": info["unlockAfter"],
            "fixedModules": info["fixedModules"],
            "villain": info["villain"],
            "main": info["main"],
            "modules": info["fixedModules"],
            "entries": entries,
            "campaign": info["campaign"], "campaignOrder": info["order"],
        }
        print(f"  시나리오 {info['key']}: 조우 {sum(x['n'] for x in entries)}장 + 모듈러 {sum(x['n'] for x in mod_cards)}장")
    db["scenarios"] = [s for s in db["scenarios"] if s["key"] not in new_keys] + [scen[k] for k in
                     ["sabretooth", "project_wideawake", "master_mold", "mansion_attack", "magneto"]]

    json.dump(db, open(DATA, "w", encoding="utf-8"), ensure_ascii=False, indent=2)
    print("cards.json 갱신 완료")
    return 0


if __name__ == "__main__":
    sys.exit(main())
