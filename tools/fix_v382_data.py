#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
v3.8.2 — 음모(조우) 카드 인쇄 아이콘 4종을 cards.json 에 전수 반영한다.

  scheme_hazard       → hazard   (수렁)
  scheme_crisis       → crisis   (위기)
  scheme_acceleration → accel    (가속)
  scheme_amplify      → amplify  (증폭)

기준은 build/marvelcdb_cards_all.json (MarvelCDB 카드 전체 덤프) 이다.
같이 tools/scheme_icons_reference.json 을 만들어, 감사기(audit_card_rules.py R013)가
인터넷/덤프 없이도 같은 대조를 할 수 있게 한다.

실행:
    python3 tools/fix_v382_data.py            # cards.json 반영 + 기준 파일 생성
    python3 tools/fix_v382_data.py --check    # 반영 없이 차이만 출력
    python3 tools/fix_v382_data.py --reference  # 기준 파일만 다시 만든다

주의(원작 인쇄 아이콘 기준):
  · 대부분의 조우 카드(메인/부가 음모 · 하수인 · 장착 · 환경 · 배반 · 의무 · 빌런)에 인쇄된다.
  · 플레이어 카드에는 거의 없지만, 예외가 있다 — 사악한 동기의 27190 베놈 동료 ·
    27191 심비오트 슈트는 플레이어 카드인데도 수렁 아이콘이 인쇄되어 있다(실물 카드 확인).
    그래서 카드 종류로 거르지 않고, 기준표(인쇄 아이콘)만 따른다.
"""

import json
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CARDS_PATH = os.path.join(ROOT, "MarvelChampionsPC.Engine", "Data", "cards.json")
CDB_PATH = os.path.join(ROOT, "build", "marvelcdb_cards_all.json")
REF_PATH = os.path.join(ROOT, "tools", "scheme_icons_reference.json")

# 인쇄 아이콘이 붙을 수 있는 조우 카드 종류(참고용 — 실제 판정은 기준표를 따른다)
ENCOUNTER_TYPES = {"Villain", "MainScheme", "SideScheme", "Minion", "Attachment", "Environment", "Treachery", "Obligation"}

ICONS = [
    ("hazard", "scheme_hazard"),
    ("crisis", "scheme_crisis"),
    ("accel", "scheme_acceleration"),
    ("amplify", "scheme_amplify"),
]

# (v3.8.2) 카드 종류로 아이콘을 거르면 안 된다 — 27190·27191 은 플레이어 카드지만
# 수렁 아이콘이 인쇄되어 있고, 실물 카드에서 확인했다.
# (2026-12-17) 01136 울트론 (III): MarvelCDB scheme_hazard 1 은 데이터 오류다.
# 실물 카드 이미지(©2019)에 수렁 아이콘이 없고 공식 룰북 v1.8 Appendix V 에라타에도
# 울트론 항목이 없다(v3.15.5 확정, 2026-12-17 재확인). 덤프로 기준표를 재생성해도
# 수렁이 되살아나지 않게 여기서 0 으로 고정한다. 근거는 Data/DATA_FIXES.md 참조.
CDB_ICON_EXCEPTIONS = {"01136": {"hazard": 0}}


def icon_value(raw):
    if raw is None or raw is False:
        return 0
    if raw is True:
        return 1
    try:
        return int(raw)
    except (TypeError, ValueError):
        return 0


def build_reference(cdb, card_codes):
    """cards.json 에 있는 카드 중 덤프에 있는 것만 기준표로 만든다(없는 아이콘은 빈 dict)."""
    ref = {}
    for code in sorted(card_codes):
        c = cdb.get(code)
        if c is None:
            continue
        entry = {}
        for key, field in ICONS:
            v = icon_value(c.get(field))
            # 실물 확인으로 MarvelCDB 값이 틀린 카드는 예외값이 우선한다(01136 등).
            v = CDB_ICON_EXCEPTIONS.get(code, {}).get(key, v)
            if v > 0:
                entry[key] = v
        ref[code] = entry
    return ref


def main():
    check_only = "--check" in sys.argv
    ref_only = "--reference" in sys.argv

    with open(CARDS_PATH, encoding="utf-8") as f:
        data = json.load(f)
    cards = data["cards"]

    cdb = {}
    if os.path.exists(CDB_PATH):
        with open(CDB_PATH, encoding="utf-8") as f:
            for c in json.load(f):
                cdb[c["code"]] = c

    ref = build_reference(cdb, set(cards)) if cdb else {}

    if cdb:
        os.makedirs(os.path.dirname(REF_PATH), exist_ok=True)
        with open(REF_PATH, "w", encoding="utf-8") as f:
            json.dump({
                "_doc": "MarvelCDB 인쇄 아이콘 기준표 — tools/fix_v382_data.py 가 build/marvelcdb_cards_all.json 에서 생성. "
                        "audit_card_rules.py R013 이 cards.json 과 대조한다. 아이콘이 없으면 빈 객체.",
                "icons": {key: field for key, field in ICONS},
                "exceptions": CDB_ICON_EXCEPTIONS,
                "cards": ref,
            }, f, ensure_ascii=False, indent=1)
            f.write("\n")
        print(f"[v3.8.2] 기준표 {len(ref)}장 → {os.path.relpath(REF_PATH, ROOT)}")

    if ref_only:
        return 0

    changes = []
    for code, card in sorted(cards.items()):
        want = ref.get(code)
        if want is None:
            continue          # 덤프에 없는 카드(예: 26002b)는 건드리지 않는다.
        for key, _ in ICONS:
            cur = icon_value(card.get(key))
            w = want.get(key, 0)
            if key == "crisis":
                cur = 1 if card.get("crisis") else 0
                new = 1 if w > 0 else 0
            else:
                new = w if w > 0 else 0
            if cur == new:
                continue
            changes.append((code, card.get("ko", ""), key, cur, new))
            if check_only:
                continue
            if key == "crisis":
                if new:
                    card["crisis"] = 1
                else:
                    card.pop("crisis", None)
            elif new:
                card[key] = new
            else:
                card.pop(key, None)

    for code, ko, key, cur, new in changes:
        print(f"  {code:>7} {ko[:24]:<26} {key:>7}: {cur} → {new}")
    print(f"[v3.8.2] 변경 {len(changes)}건" + (" (--check: 파일은 그대로)" if check_only else ""))

    if check_only or not changes:
        return 0

    # 파일 서식 유지 — 원본과 같은 indent=1 · ensure_ascii=False · 끝에 줄바꿈.
    text = json.dumps(data, ensure_ascii=False, indent=1) + "\n"
    with open(CARDS_PATH, "w", encoding="utf-8") as f:
        f.write(text)
    print(f"[v3.8.2] 저장 → {os.path.relpath(CARDS_PATH, ROOT)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
