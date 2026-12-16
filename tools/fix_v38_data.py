#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
v3.8 카드 규칙 감사 적발 데이터 수정 — cards.json 만 고친다(Assets/Cards 이미지 제외).

  · 19008/19009 드랙스의 단검 — '제한(Restricted)' 플래그 누락 → 추가
  · 27045 감시팀 — '사용(잠복 카운터 3)' → defaultCounters=3 · counterName=잠복
  · 01096 라이노 (III) — 한글이 라이노 (II) 문구를 복사하고 있었다 → 원작('공개될 때: 각 히어로를 기절')으로 정정
  · 27074/27075 베놈 (II)/(III) — 한글에 '침착'(Steady)·'보복 1' 표기 누락 → 보완
  · 04062b/04063b — 한글 본문 빈칸 → 2B/3B 면과 같은 문구로 채움
  · 16111 전력 차단 — 카드 면 본문은 없고 ★부스트만 있다 → textEn 비움(부스트 문구는 boostText 가 가진다)
  · 01156 왕좌 찬탈 — {{hazard}} 아이콘만 있는 카드 → 영문도 같은 표기로
  · 08026 태스크마스터 — ★부스트 한글 boostText 누락 → 보완
  · 21114 인피니티 스톤 (1B) — 영문이 박스 구성(Contents)이었다 → 실제 능력문으로 정정

실행: python3 tools/fix_v38_data.py
"""
import json
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PATH = os.path.join(ROOT, "MarvelChampionsPC.Engine", "Data", "cards.json")


def load():
    with open(PATH, encoding="utf-8") as f:
        return json.load(f)


def save(data):
    with open(PATH, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)
        f.write("\n")


def main():
    data = load()
    cards = data["cards"]
    changed = []

    def setc(code, **kw):
        card = cards[code]
        for k, v in kw.items():
            card[k] = v
        changed.append(code)

    # 1) 드랙스의 단검 — 제한
    setc("19008", restricted=True)
    setc("19009", restricted=True)

    # 2) 감시팀 — 잠복 카운터 3
    setc("27045", defaultCounters=3, counterName="잠복")

    # 3) 라이노 (III) — 원작 문구로 정정
    setc("01096",
         text="강인함. <i>(이 캐릭터는 강인함 상태 카드를 가진 채로 플레이 영역에 들어옵니다.)</i>\n"
              "<b>공개될 때</b>: 각 히어로를 기절 상태로 만듭니다.")

    # 4) 베놈 (II)/(III) — 침착 표기 보완
    v2 = cards["27074"]
    if not v2["text"].startswith("강인함. 침착."):
        setc("27074", text=v2["text"].replace("강인함. ", "강인함. 침착. ", 1))
    v3 = cards["27075"]
    if not v3["text"].startswith("보복 1. 침착."):
        setc("27075", text="보복 1. 침착. " + v3["text"])

    # 5) 2A/3A 한글 빈칸 — 같은 면의 2B/3B 문구로 채운다
    for empty, src in (("04062b", "04062"), ("04063b", "04063")):
        if not (cards[empty].get("text") or "").strip():
            setc(empty, text=cards[src]["text"])

    # 6) 전력 차단 — 카드 면 본문 없음(★부스트만)
    setc("16111", textEn="")

    # 7) 왕좌 찬탈 — 아이콘 표기만 있는 카드
    setc("01156", textEn="{{hazard}}")

    # 8) 태스크마스터 — ★부스트 한글
    if not (cards["08026"].get("boostText") or "").strip():
        setc("08026", boostText="이번 활성화 동안 빌런은 당신이 조종하는 업그레이드 1장당 암약력 +1과 공격력 +1을 얻습니다.")

    # 9) 인피니티 스톤 (1B) — 영문이 박스 구성이었다
    setc("21114",
         textEn="<b>When Revealed</b>: Put the top card of the Infinity Stone deck into play. "
                "Search the encounter deck for the Biofield side scheme and reveal it. <i>(Shuffle.)</i>")

    # 10) 아테나 산 공격 (1B/1A) — 원문(MarvelCDB)이 비어 있어 한글을 되살려 채운다
    setc("04061", textEn="<b>When Revealed</b>: Reveal the top card of the Experimental Weapons deck.")
    setc("04061b",
         textEn="<b>Contents</b>: Crossbones I and II. Crossbones, Experimental Weapons, and Standard encounter sets. "
                "Three modular encounter sets <i>(Hydra Assault, Weapon Master, Legions of Hydra)</i>.\n"
                "<b>Setup</b>: Create the Experimental Weapons deck and place it next to the main scheme deck.")

    save(data)
    print(f"[v3.8] cards.json 수정 {len(changed)}장: {', '.join(changed)}")


if __name__ == "__main__":
    main()
