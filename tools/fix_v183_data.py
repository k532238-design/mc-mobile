#!/usr/bin/env python3
"""v1.8.3 카드 데이터 전수 정리.

1) 'Play under any player's control.' 계열 번역 통일 → '아무 플레이어에게 사용 가능합니다.'
2) 키워드 토큰({{crisis}}/{{hazard}}/{{accel}}/[star]/★) 뒤에 붙은 타이밍 머리말 앞에 줄바꿈 삽입
3) ['mental'] 등 영문 자원 토큰은 RichText가 한국어로 바꾸므로 데이터는 그대로 둔다.
"""
import json
import re

PATH = "MarvelChampionsPC.Engine/Data/cards.json"

TODO2 = ["01057", "01065", "01081", "05023", "05033", "06018", "09010", "09020", "10018", "10031"]

DROP = [
    "아무 플레이어의 통제 하에 플레이합니다.",
    "아무 플레이어의 조종으로 플레이합니다.",
    "아무 플레이어의 조종 아래 플레이합니다.",
    "아무 플레이어의 조종 하에 플레이합니다.",
    "다른 영웅에게도 사용이 가능합니다.",
    "플레이어마다 최대 1장.",
    "플레이어당 최대 1장.",
]

TIMING = ["강제 난입", "강제 반응", "히어로 난입", "일상 난입", "히어로 행동", "일상 행동",
          "난입", "반응", "행동", "방해", "자원", "공개될 때", "격파될 때", "특수", "셋업"]


def unify_anyplayer(text: str) -> str:
    t = text
    for pat in DROP:
        t = t.replace(pat, "")
    # 남은 군더더기 정리
    t = re.sub(r"^[\s\n]+", "", t)
    head = "아무 플레이어에게 사용 가능합니다."
    if not t:
        return head
    return head + "\n" + t


def break_timing(text: str) -> str:
    pat = re.compile(r"(\{\{[a-z]+\}\}|\[star\]|★)[ \t]*<b>(" + "|".join(TIMING) + r")</b>")
    return pat.sub(lambda m: m.group(1) + "\n<b>" + m.group(2) + "</b>", text)


def main():
    data = json.load(open(PATH, encoding="utf-8"))
    cards = data["cards"]
    changed = {"anyplayer": [], "timing": []}
    for code in TODO2:
        c = cards.get(code)
        if not c:
            print("MISSING", code)
            continue
        c["text"] = unify_anyplayer(c.get("text", ""))
        changed["anyplayer"].append(code)
    for code, c in cards.items():
        for key in ("text", "boostText"):
            v = c.get(key) or ""
            nv = break_timing(v)
            if nv != v:
                c[key] = nv
                changed["timing"].append(code + ":" + key)
    json.dump(data, open(PATH, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("anyplayer:", len(changed["anyplayer"]))
    print("timing:", len(changed["timing"]))
    print("cards:", len(cards))


if __name__ == "__main__":
    main()
