# -*- coding: utf-8 -*-
"""v3.16.1 (Wave 7-2) — 넥스트 에볼루션 시나리오 5종 · 모듈러 11종 · 캠페인 20면 병합.

`build/wave7_api/next_evol.json`(MarvelCDB 공개 API 덤프)에서 이번 단계 잔여 175면을 옮기고
이름·한국어 본문은 `ko_wave72.py` 에서 가져온다.

  · 약탈자들 14면(빌런 7명 A/B) · 모록 공성전 18 · 군용 등급 4 · 뮤턴트 사냥꾼 9
  · 도주 중 14 · 내스티 보이즈 6 · 저거너트 15 · 호프 서머스 2 · 블랙 톰 캐시디 4
  · 미스터 시니스터 25 · 비행 4 · 괴력 4 · 텔레파시 4 · 스트라이프 22
  · 극단적 조치 5 · 뮤턴트 반란 5 · 넥스트 에볼루션 캠페인 20

실행:
    python3 tools/gen_wave72.py            # cards.json 반영
    python3 tools/gen_wave72.py --check    # 반영 없이 요약만
"""
import json
import os
import sys

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "..", "MarvelChampionsPC.Engine", "Data", "cards.json")
API = os.path.join(ROOT, "..", "build", "wave7_api", "next_evol.json")
sys.path.insert(0, ROOT)
from ko_wave72 import CARDS  # noqa: E402

TYPE_MAP = {
    "hero": "Hero", "alter_ego": "AlterEgo", "ally": "Ally", "event": "Event",
    "upgrade": "Upgrade", "support": "Support", "resource": "Resource",
    "obligation": "Obligation", "villain": "Villain", "main_scheme": "MainScheme",
    "side_scheme": "SideScheme", "minion": "Minion", "treachery": "Treachery",
    "attachment": "Attachment", "environment": "Environment",
    "player_side_scheme": "PlayerSideScheme",
}

OWN_SETS = {
    "marauders", "morlock_siege", "military_grade", "mutant_slayers", "on_the_run",
    "nasty_boys", "juggernaut", "hope_summers", "black_tom_cassidy", "mister_sinister",
    "flight", "super_strength", "telepathy", "stryfe", "extreme_measures",
    "mutant_insurrection", "next_evol_campaign",
}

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


def build_card(c, ko):
    code = c["code"]
    typ = TYPE_MAP[c["type_code"]]
    set_code = c.get("card_set_code") or ""
    entry = {
        "code": code,
        "ko": ko["ko"],
        "en": c.get("name", ""),
        # 2026-12-26 결정 사안 15 — 메인 음모 B면 stage 숫자 표기를 1B 형식으로 통일.
        "stage": {"40077": "1B", "40078": "2B", "40103": "1B", "40104": "2B", "40121": "1B",
                  "40139": "1B", "40140": "2B", "40141": "2B", "40142": "2B", "40143": "3B",
                  "40166": "1B", "40167": "2B"}.get(code, c.get("stage") or ""),
        "type": typ,
        "set": set_code if set_code in OWN_SETS else "",
        "faction": c.get("faction_code") or "basic",
        "cost": c.get("cost") if c.get("cost") is not None else -1,
        "atk": int(c.get("attack") or 0),
        "thw": int(c.get("thwart") or 0),
        "def": int(c.get("defense") or 0),
        "hp": int(c.get("health") or 0),
        "rec": int(c.get("recover") or 0),
        "sch": int(c.get("scheme") or 0),
        "threat": int(c.get("threat") or 0),
        "baseThreat": int(c.get("base_threat") or 0),
        "esc": int(c.get("escalation_threat") or 0),
        "boost": int(c.get("boost") or 0),
        "hand": int(c.get("hand_size") or 0),
        "hazard": int(c.get("scheme_hazard") or 0),
        "accel": int(c.get("scheme_acceleration") or 0),
        "qty": int(c.get("quantity") or 1),
        "text": ko["text"],
        "textEn": (c.get("text") or "").strip(),
        "traits": c.get("real_traits") or c.get("traits") or "",
        "res": res_list(c),
        "flavor": ko.get("flavor", ""),
    }
    if ko.get("boostText"):
        entry["boostText"] = ko["boostText"]
    if typ == "PlayerSideScheme":
        entry["deckLimit"] = 1
    dl = c.get("deck_limit")
    if dl:
        entry["deckLimit"] = int(dl)
    elif typ in ("Minion", "SideScheme", "Attachment", "Treachery", "Obligation", "Environment"):
        entry["deckLimit"] = 1
    if c.get("is_unique"):
        entry["unique"] = True
    if c.get("permanent"):
        entry["permanent"] = True
    if set_code == "next_evol_campaign":
        entry["campaignOnly"] = True
    return entry


def set_records(api, set_code):
    """그 세트의 (코드별) API 레코드 — 연결면(linked_card) 포함."""
    by = {}
    for c in api:
        if c.get("card_set_code") != set_code:
            continue
        by[c["code"]] = c
        lc = c.get("linked_card")
        if lc and lc.get("code"):
            by[lc["code"]] = lc
    return by


def entries_of(api, set_code, exclude=()):
    """조우 덱에 넣을 카드 목록(빌런·메인 음모·제외 코드 빼고 수량대로)."""
    out = {}
    for code, c in set_records(api, set_code).items():
        if code in exclude:
            continue
        t = c.get("type_code")
        if t in ("villain", "main_scheme", "hero", "alter_ego"):
            continue
        n = int(c.get("quantity") or 1)
        out[code] = n
    return [{"code": k, "n": v} for k, v in sorted(out.items())]


MODULES = [
    ("military_grade", "군용 등급", "Military Grade", ()),
    ("mutant_slayers", "뮤턴트 사냥꾼", "Mutant Slayers", ()),
    ("nasty_boys", "내스티 보이즈", "Nasty Boys", ()),
    ("hope_summers", "호프 서머스", "Hope Summers", ()),
    ("black_tom_cassidy", "블랙 톰 캐시디", "Black Tom Cassidy", ()),
    ("extreme_measures", "극단적 조치", "Extreme Measures", ()),
    ("mutant_insurrection", "뮤턴트 반란", "Mutant Insurrection", ()),
    ("flight", "비행", "Flight", ()),
    ("super_strength", "괴력", "Super Strength", ()),
    ("telepathy", "텔레파시", "Telepathy", ()),
]

SCENARIOS = [
    dict(key="morlock_siege", ko="모록 공성전", en="Morlock Siege", set="morlock_siege",
         recommend="military_grade", setup="morlock_siege",
         villain=dict(normal=["40070a"], expert=["40070b"]),
         main=[dict(code="40077b", threat=6, esc=1),
               dict(code="40078b", threat=8, esc=1, lose=True)],
         fixedModules=["military_grade", "mutant_slayers"],
         campaign="next_evol", campaignOrder=1, unlockAfter="magneto"),
    dict(key="on_the_run", ko="도주 중", en="On the Run", set="on_the_run",
         recommend="military_grade", setup="on_the_run",
         villain=dict(normal=["40070a"], expert=["40070b"]),
         main=[dict(code="40103b", threat=8, esc=1, lose=True),
               dict(code="40104b", threat=9, esc=2, lose=True)],
         fixedModules=["military_grade", "mutant_slayers", "nasty_boys"],
         campaign="next_evol", campaignOrder=2, unlockAfter="morlock_siege"),
    dict(key="juggernaut", ko="저거너트", en="Juggernaut", set="juggernaut",
         recommend="black_tom_cassidy", setup="juggernaut",
         villain=dict(normal=["40118", "40119"], expert=["40119", "40120"]),
         main=[dict(code="40121b", threat=7, esc=1)],
         fixedModules=["hope_summers", "black_tom_cassidy"],
         campaign="next_evol", campaignOrder=3, unlockAfter="on_the_run"),
    dict(key="mister_sinister", ko="미스터 시니스터", en="Mister Sinister", set="mister_sinister",
         recommend="nasty_boys", setup="mister_sinister",
         villain=dict(normal=["40136", "40137"], expert=["40137", "40138"]),
         main=[dict(code="40139b", threat=0, esc=0, noThreshold=True),
               dict(code="40140b", threat=5, esc=2),
               dict(code="40143b", threat=7, esc=1, lose=True)],
         fixedModules=["hope_summers", "nasty_boys"],
         campaign="next_evol", campaignOrder=4, unlockAfter="juggernaut"),
    dict(key="stryfe", ko="스트라이프", en="Stryfe", set="stryfe",
         recommend="extreme_measures", setup="stryfe",
         villain=dict(normal=["40163", "40164"], expert=["40164", "40165"]),
         main=[dict(code="40166b", threat=9, esc=0, lose=True),
               dict(code="40167b", threat=8, esc=1, lose=True)],
         fixedModules=["hope_summers", "extreme_measures", "mutant_insurrection"],
         campaign="next_evol", campaignOrder=5, unlockAfter="mister_sinister"),
]

# 시나리오마다 조우 덱에서 빼는 카드(셋업으로 플레이에 놓거나 따로 빼 두는 카드).
EXCLUDE = {
    "morlock_siege": ("40077a", "40078a", "40079", "40080", "40081a", "40081b"),
    "on_the_run": ("40103a", "40104a", "40105a", "40105b"),
    "juggernaut": ("40121a", "40122a", "40122b"),
    "mister_sinister": ("40139a", "40140a", "40141a", "40142a", "40143a"),
    "stryfe": ("40166a", "40167a", "40168a", "40168b"),
}


def main():
    check = "--check" in sys.argv
    db = json.load(open(DATA, encoding="utf-8"))
    api = json.load(open(API, encoding="utf-8"))
    by = {}
    for c in api:
        by[c["code"]] = c
        lc = c.get("linked_card")
        if lc and lc.get("code"):
            by.setdefault(lc["code"], lc)

    missing_api = [code for code in CARDS if code not in by]
    if missing_api:
        raise SystemExit("API 덤프에 없는 코드: " + ", ".join(sorted(missing_api)))
    cards = {}
    for code in sorted(CARDS):
        cards[code] = build_card(by[code], CARDS[code])

    # 메인 음모 ~b 면의 위협은 숫자 코드 레코드에서 가져온다(같은 면).
    for code, card in cards.items():
        if card["type"] == "MainScheme" and code.endswith("b"):
            num = code[:-1]
            src = by.get(num)
            if src and src.get("threat"):
                card["threat"] = int(src["threat"])
                card["baseThreat"] = int(src.get("base_threat") or 0)
                card["esc"] = int(src.get("escalation_threat") or 0)

    print("카드 %d면" % len(cards))
    import collections
    cnt = collections.Counter(c["set"] or "-" for c in cards.values())
    for k in sorted(cnt):
        print("  %-24s %d" % (k, cnt[k]))
    print("플레이어 부가 음모 %d면 · 캠페인 전용 %d면" % (
        sum(1 for c in cards.values() if c["type"] == "PlayerSideScheme"),
        sum(1 for c in cards.values() if c.get("campaignOnly"))))

    modules = []
    for key, ko, en, ex in MODULES:
        ent = entries_of(api, key, ex)
        modules.append({"key": key, "ko": ko, "en": en, "entries": ent})
        print("  모듈러 %-22s %d종 %d장" % (key, len(ent), sum(e["n"] for e in ent)))

    scenarios = []
    for s in SCENARIOS:
        key = s["key"]
        ex = EXCLUDE.get(key, ())
        # 40105a(호프를 붙잡은 자)·40122a(투구)·40151/40155/40159(초능력 장착)는
        #  셋업에서 따로 놓으므로 조우 덱에서 뺀다.
        extra_ex = ()
        if key == "mister_sinister":
            # 비행·괴력·텔레파시의 '셋업' 장착 3장은 따로 빼 두고, 2B 공개 때 붙인다.
            extra_ex = ("40151", "40155", "40159")
        ent = entries_of(api, s["set"], tuple(ex) + tuple(extra_ex))
        item = {
            "key": s["key"], "ko": s["ko"], "en": s["en"], "set": s["set"],
            "pack": "next_evol", "setup": s["setup"], "recommend": s["recommend"],
            "visibleBeforeUnlock": False, "unlockAfter": s["unlockAfter"],
            "villain": s["villain"], "main": s["main"],
            "modules": list(s["fixedModules"]), "fixedModules": list(s["fixedModules"]),
            "entries": ent, "campaign": s["campaign"], "campaignOrder": s["campaignOrder"],
        }
        scenarios.append(item)
        print("  시나리오 %-16s 조우 %d종 %d장 · 빌런 %d단계 · 메인 %d" % (
            s["key"], len(ent), sum(e["n"] for e in ent),
            len(s["villain"]["normal"]), len(s["main"])))

    if check:
        return

    db["cards"].update(cards)
    have_mod = {m["key"] for m in db["modules"]}
    for m in modules:
        if m["key"] in have_mod:
            db["modules"] = [x if x["key"] != m["key"] else m for x in db["modules"]]
        else:
            db["modules"].append(m)
    have_sc = {s["key"] for s in db["scenarios"]}
    for s in scenarios:
        if s["key"] in have_sc:
            db["scenarios"] = [x if x["key"] != s["key"] else s for x in db["scenarios"]]
        else:
            db["scenarios"].append(s)
    json.dump(db, open(DATA, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("cards.json 반영 완료 — 총 카드 %d장" % len(db["cards"]))


if __name__ == "__main__":
    main()
