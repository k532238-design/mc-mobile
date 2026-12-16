#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
v3.15.7 — 라이즈 오브 레드 스컬(04) 전수조사 데이터 수정 (cards.json 만 고친다).

  · D1 04050/04051/04052 — deckLimit 3 → 1 (인쇄 "Max 1 per deck.")
  · D2 메인 음모 A면 9장 — stage "1B/2B/3B" → "1A/2A/3A" (다른 팩과 같은 표기)
  · D3 A면 영문/한글 정리
       - 04079b·04096b·04112b·04113b·04128b·04129b: 영문이 B면 본문이었다 → 인쇄 A면 문구로
       - 04062b·04063b: 인쇄는 빈 면(실물 스캔 확인) → 본문 비움
  · D4 04026·04053 — 인쇄에 없는 ★부스트 문구(04027 복사본) 삭제
  · D5 04128 — 영문명 "The Rise of the Red Skull" → "The Rise of Red Skull"
       (04062/04062b 영문명 끝 마침표도 인쇄대로 정리)
  · C5 04118 — retaliate 1 (장착된 하수인이 보복 1을 얻는다 — 04133과 같은 데이터 방식)
  · C11 04073 — retaliate 1 (장착된 빌런은 보복 1)
  · C5 04119 — atk 2 · sch 2 → 0 (인쇄는 "체력 +2"만. 엔진이 장착물 atk/sch 를 더하므로
       그대로 두면 하수인이 공격 +2·암약 +2를 받는다)

실행: python3 tools/fix_v3157_data.py
"""
import json
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PATH = os.path.join(ROOT, "MarvelChampionsPC.Engine", "Data", "cards.json")

A_TEXT = {
    "04079b": "<b>Contents</b>: Absorbing Man (I) and Absorbing Man (II). Absorbing Man and Standard encounter sets. One modular encounter set <i>(Hydra Patrol)</i>.\n<b>Setup</b>: Discard cards from the encounter deck until an environment is discarded. Put that card into play and shuffle the encounter discard pile into the encounter deck.",
    "04096b": "<b>Contents</b>: Taskmaster (I) and Taskmaster (II). Taskmaster, Hydra Patrol, and Standard encounter sets. One modular encounter set <i>(Weapon Master)</i>.\n<b>Setup</b>: Set each <b class=\"card-traits\"><i>Captive</i></b> ally aside, out of play. Search the encounter deck for Hydra Patrol and put it into play. Shuffle the encounter deck.",
    "04112b": "<b>Contents</b>: Zola (I) and Zola (II). Zola and Standard encounter sets. One modular encounter set <i>(Under Attack)</i>.\n<b>Setup</b>: Search the encounter deck for Hydra Prison and reveal it. Each player searches the encounter deck for a copy of Ultimate Bio-Servant and puts it into play engaged with them. Shuffle the encounter deck.",
    "04113b": "<b>When Revealed</b>: Each player searches the encounter deck and discard pile for a minion and reveals it. Shuffle the encounter deck.",
    "04128b": "<b>Contents</b>: Red Skull (I) and Red Skull (II). Red Skull and Standard encounter sets. Two modular encounter sets <i>(Hydra Assault and Hydra Patrol)</i>.\n<b>Setup</b>: Put the Red House into play. Shuffle every other side scheme into the side-scheme deck and set it next to the encounter deck (see insert). Set The Sleeper aside, out of play.",
    "04129b": "<b>When Revealed</b>: Reveal the top card of the side-scheme deck and put it into play.",
}

BLANK_FACES = ["04062b", "04063b"]

STAGE = {
    "04061b": "1A", "04062b": "2A", "04063b": "3A",
    "04079b": "1A", "04096b": "1A",
    "04112b": "1A", "04113b": "2A",
    "04128b": "1A", "04129b": "2A",
}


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

    def note(code, what):
        changed.append(f"{code}: {what}")

    # D1 — deckLimit
    for code in ("04050", "04051", "04052"):
        if cards[code].get("deckLimit") != 1:
            cards[code]["deckLimit"] = 1
            note(code, "deckLimit → 1")

    # D2 — 단계 표기
    for code, stage in STAGE.items():
        if cards[code].get("stage") != stage:
            cards[code]["stage"] = stage
            note(code, f"stage → {stage}")

    # D3 — A면 본문
    for code, text in A_TEXT.items():
        if cards[code].get("textEn") != text:
            cards[code]["textEn"] = text
            note(code, "textEn → 인쇄 A면 문구")

    for code in BLANK_FACES:
        if cards[code].get("text") or cards[code].get("textEn"):
            cards[code]["text"] = ""
            cards[code]["textEn"] = ""
            note(code, "본문 비움(인쇄 빈 면)")

    # D4 — boostText 오기
    for code in ("04026", "04053"):
        if "boostText" in cards[code]:
            del cards[code]["boostText"]
            note(code, "boostText 삭제")

    # D5 — 영문명
    if cards["04128"].get("en") != "The Rise of Red Skull":
        cards["04128"]["en"] = "The Rise of Red Skull"
        note("04128", "en → The Rise of Red Skull")
    for code in ("04062", "04062b"):
        if cards[code].get("en") == "The Infinity Stone.":
            cards[code]["en"] = "The Infinity Stone"
            note(code, "en 마침표 제거")

    # C11 · C5 — 장착물 보복
    for code in ("04073", "04118"):
        if cards[code].get("retaliate") != 1:
            cards[code]["retaliate"] = 1
            note(code, "retaliate → 1")

    # C5 — 04119 인쇄에 없는 공격/암약 보정 제거
    if cards["04119"].get("atk") != 0 or cards["04119"].get("sch") != 0:
        cards["04119"]["atk"] = 0
        cards["04119"]["sch"] = 0
        note("04119", "atk/sch → 0 (인쇄는 체력 +2만)")

    save(data)
    print(f"수정 {len(changed)}건")
    for line in changed:
        print("  ·", line)


if __name__ == "__main__":
    main()
