#!/usr/bin/env python3
"""v1.8.2 카드 데이터 전수 정리.

1) '인쇄된 [자원]' / '인쇄 자원' → '자원' 표기 통일
2) 키워드 뒤 괄호 설명(경계·강인함·신속·쇄도·보복·관통) 제거 — 아래 키워드 설명과 중복
3) 하자드/가속/위기 아이콘 괄호 → 키워드 토큰({{hazard}}/{{accel}}/{{crisis}})
4) <hr /> 뒤의 ★ 부스트 문단을 boostText 로 분리
5) 격투 훈련(Combat Training) 번역 다듬기
"""
import json
import re
import sys

PATH = "MarvelChampionsPC.Engine/Data/cards.json"


def fix_resources(t: str) -> str:
    t = re.sub(r"인쇄된\s*\[([a-z_]+)\]\s*자원이\s*인쇄된\s*카드", r"[\1] 자원이 있는 카드", t)
    t = re.sub(r"인쇄된\s*\[([a-z_]+)\]\s*자원", r"[\1] 자원", t)
    t = re.sub(r"\[([a-z_]+)\]\s*자원이\s*인쇄된\s*카드", r"[\1] 자원이 있는 카드", t)
    t = t.replace("인쇄된 자원이", "자 원이")  # placeholder, fixed below
    t = t.replace("자 원이", "자원이")
    t = t.replace("인쇄 자원이", "자원이")
    t = t.replace("인쇄 자원", "자원")
    return t


KEYWORD_PARENS = [
    r"<i>\(이 하수인[^)]*\)</i>",                       # 경계
    r"<i>\(이 캐릭터는 강인함[^)]*\)</i>",                # 강인함
    r"<i>\(이 하수인이 당신의 히어로와 교전한 후[^)]*\)</i>",  # 신속
    r"<i>\(이 카드의 효과를 해결한 뒤[^)]*\)</i>",        # 쇄도
    r"<i>\(이 카드가 공개된 뒤[^)]*\)</i>",              # 쇄도
    r"<i>\(이 캐릭터가 공격받은 뒤[^)]*\)</i>",           # 보복
    r"<i>\(이 공격의 초과 피해[^)]*\)</i>",              # 관통
    r"<i>\(이 공격으로 동료가 받은 초과 피해[^)]*\)</i>",   # 관통
    r"<i>\(이 캐릭터는 강인함 상태 카드를[^)]*\)</i>",
]


def fix_keywords(t: str) -> str:
    t = re.sub(r"\s*<i>\(하자드 아이콘:[^)]*\)</i>", " {{hazard}}", t)
    t = re.sub(r"\s*<i>\(해저드 아이콘:[^)]*\)</i>", " {{hazard}}", t)
    t = re.sub(r"\s*<i>\(가속 아이콘:[^)]*\)</i>", " {{accel}}", t)
    t = re.sub(r"\s*<i>\(위기 아이콘:[^)]*\)</i>", " {{crisis}}", t)
    for pat in KEYWORD_PARENS:
        t = re.sub(pat, "", t)
    # 괄호를 걷어낸 자리의 겹친 공백/줄 끝 정리
    t = re.sub(r"[ \t]+([.,])", r"\1", t)
    t = re.sub(r"[ \t]{2,}", " ", t)
    t = re.sub(r"[ \t]+\n", "\n", t)
    return t.strip()


BOOST_PREFIX = re.compile(r"^(?:\[star\]|★)\s*(?:<b>)?\s*부스트\s*(?:</b>)?\s*[:：]?\s*")


def split_boost(text: str):
    """<hr /> 뒤의 ★ 부스트 문단을 떼어 낸다 → (본문, 부스트 효과)"""
    idx = text.find("<hr />")
    if idx < 0:
        return text, None
    body = text[:idx].rstrip()
    tail = text[idx + len("<hr />"):].strip()
    tail = tail.lstrip("\n").strip()
    tail = re.sub(r"^<b>부스트</b>\s*[:：]?\s*", "", tail)
    m = BOOST_PREFIX.match(tail)
    if m:
        tail = tail[m.end():].strip()
    return body, (tail or None)


def main():
    data = json.load(open(PATH, encoding="utf-8"))
    cards = data["cards"]
    changed = {"res": 0, "kw": 0, "boost": 0}
    for code, c in cards.items():
        t = c.get("text", "") or ""
        orig = t
        t = fix_resources(t)
        t = fix_keywords(t)
        body, boost = split_boost(t)
        c["text"] = body
        if boost:
            c["boostText"] = boost
            changed["boost"] += 1
        if t != orig:
            changed["kw"] += 1
    # 격투 훈련 — 다른 영웅에게도 사용 가능한 카드의 표기
    ct = cards.get("01057")
    if ct:
        ct["text"] = "다른 영웅에게도 사용이 가능합니다. 플레이어마다 최대 1장.\n당신의 히어로는 공격 +1을 받습니다."
    json.dump(data, open(PATH, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("changed:", changed, "cards:", len(cards))


if __name__ == "__main__":
    main()
