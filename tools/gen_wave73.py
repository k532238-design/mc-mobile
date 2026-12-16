# -*- coding: utf-8 -*-
"""v3.16.2 (Wave 7-3) — 사일록 · 엔젤 영웅 팩 병합.

`build/wave7_api/psylocke.json` · `build/wave7_api/angel.json`(MarvelCDB 공개 API 덤프)에서
69면을 옮기고 이름·한국어 본문은 `ko_wave73.py` 에서 가져온다.

  · 사일록 35면(psylocke 14 · psylocke_nemesis 4 · 성향/기본 17)
  · 엔젤 34면(angel 13 · angel_nemesis 4 · 성향/기본 17)
  · 영웅 덱 2종(사일록/정의 · 엔젤/보호 — 팩의 프리콘 40장)

실행:
    python3 tools/gen_wave73.py            # cards.json 반영
    python3 tools/gen_wave73.py --check    # 반영 없이 요약만
"""
import json
import os
import sys

ROOT = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(ROOT, "..", "MarvelChampionsPC.Engine", "Data", "cards.json")
APIS = [os.path.join(ROOT, "..", "build", "wave7_api", "psylocke.json"),
        os.path.join(ROOT, "..", "build", "wave7_api", "angel.json")]
sys.path.insert(0, ROOT)
from ko_wave73 import CARDS, DECKS, HEROES, MAX_ONE, REPRINT, RESTRICTED  # noqa: E402

TYPE_MAP = {
    "hero": "Hero", "alter_ego": "AlterEgo", "ally": "Ally", "event": "Event",
    "upgrade": "Upgrade", "support": "Support", "resource": "Resource",
    "obligation": "Obligation", "villain": "Villain", "main_scheme": "MainScheme",
    "side_scheme": "SideScheme", "minion": "Minion", "treachery": "Treachery",
    "attachment": "Attachment", "environment": "Environment",
    "player_side_scheme": "PlayerSideScheme",
}

# 41001b · 41002b · 42001b 는 앞면 카드의 linked_card 로만 들어 있다.
LINKED = {"41001b": "41001a", "41002b": "41002a", "42001b": "42001a"}

OWN_SETS = {"psylocke", "psylocke_nemesis", "angel", "angel_nemesis"}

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


def api_record(by, code):
    if code in by:
        return by[code]
    hero = by.get(LINKED.get(code, ""))
    if hero and hero.get("linked_card"):
        lc = hero["linked_card"]
        if lc.get("code") == code:
            # 뒷면 레코드는 수량·영속 등이 앞면과 같다.
            merged = dict(lc)
            merged["quantity"] = hero.get("quantity", 1)
            return merged
    return None


def build_card(c, src_text):
    code = c["code"]
    ko = CARDS[code]
    typ = TYPE_MAP[c["type_code"]]
    set_code = c.get("card_set_code") or ""
    entry = {
        "code": code,
        "ko": ko["ko"],
        "en": c.get("name", ""),
        "stage": "",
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
        "threat": 0,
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
    if typ == "PlayerSideScheme":
        entry["deckLimit"] = 1
        if c.get("permanent"):
            entry["permanent"] = True
    dl = c.get("deck_limit")
    if dl:
        entry["deckLimit"] = int(dl)
    elif typ in ("Minion", "SideScheme", "Attachment", "Treachery", "Obligation", "Environment"):
        entry["deckLimit"] = 1
    if c.get("scheme_crisis"):
        entry["crisis"] = 1 if c.get("scheme_crisis") is True else int(c.get("scheme_crisis"))
    if c.get("scheme_amplify"):
        entry["amplify"] = c.get("scheme_amplify")
    if c.get("base_threat_fixed"):
        entry["baseThreatFixed"] = True
    if c.get("is_unique"):
        entry["unique"] = True
    if c.get("permanent"):
        entry["permanent"] = True
    if code in RESTRICTED:
        entry["restricted"] = True
    if code in MAX_ONE:
        entry["maxOne"] = True
    if ko.get("boostText"):
        entry["boostText"] = ko["boostText"]
    # 재판·중복 인쇄 — 기존 카드의 한국어 본문을 그대로 쓴다(같은 카드).
    if code in REPRINT:
        src = src_text.get(REPRINT[code])
        if src:
            entry["text"] = src.get("text", entry["text"]) or entry["text"]
    return entry


def main():
    check = "--check" in sys.argv
    db = json.load(open(DATA, encoding="utf-8"))
    by = {}
    for path in APIS:
        for c in json.load(open(path, encoding="utf-8")):
            by[c["code"]] = c

    cards = {}
    missing = []
    for code in sorted(CARDS):
        c = api_record(by, code)
        if c is None or c.get("code") != code:
            missing.append(code)
            continue
        cards[code] = build_card(c, db["cards"])
    if missing:
        raise SystemExit("API 덤프에 없는 코드: " + ", ".join(missing))

    dup = [c for c in cards if c in db["cards"]]
    if dup:
        raise SystemExit("이미 있는 카드 코드: " + ", ".join(dup))

    print("카드 %d면 — 사일록 %d · 사일록 네메시스 %d · 엔젤 %d · 엔젤 네메시스 %d · 성향/기본 %d" % (
        len(cards),
        sum(1 for c in cards if cards[c]["set"] == "psylocke"),
        sum(1 for c in cards if cards[c]["set"] == "psylocke_nemesis"),
        sum(1 for c in cards if cards[c]["set"] == "angel"),
        sum(1 for c in cards if cards[c]["set"] == "angel_nemesis"),
        sum(1 for c in cards if cards[c]["set"] == ""),
    ))
    print("플레이어 부가 음모 %d면 · 재판/중복 %d면 · 영웅 덱 %d종" % (
        sum(1 for c in cards if cards[c]["type"] == "PlayerSideScheme"),
        sum(1 for c in cards if c in REPRINT), len(DECKS)))
    for key, d in DECKS.items():
        n = sum(q for _, q in d["entries"])
        print(f"  덱 {key}: {n}장")
        if n != 40:
            print(f"  ! {key} 덱이 40장이 아닙니다: {n}")
    if check:
        return

    db["cards"].update(cards)
    for key, d in DECKS.items():
        db["decks"][key] = {"ko": d["ko"], "entries": [{"code": c, "n": n} for c, n in d["entries"]]}
    existing = {h["key"] for h in db["herodecks"]}
    for h in HEROES:
        if h["key"] in existing:
            db["herodecks"] = [x if x["key"] != h["key"] else h for x in db["herodecks"]]
        else:
            db["herodecks"].append(h)
        print(f"  영웅 {h['key']} 등록")
    json.dump(db, open(DATA, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("cards.json 반영 완료 — 총 카드 %d장" % len(db["cards"]))


if __name__ == "__main__":
    main()
