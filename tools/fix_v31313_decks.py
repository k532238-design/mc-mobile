#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""v3.13.13 — 스펙트럼·발키리·비전 추천 기본 덱을 원작 프리콘 40장으로 정정.

`cards.json` 의 `"decks"` 중 3개 덱의 `"entries"` 만 손댄다(다른 덱·카드·필드 순서·포맷 불변).
치환은 해당 덱의 entries 배열 문자열만 골라 다시 쓰는 방식이라 나머지 바이트는 그대로다.

원작 근거
  · 스펙트럼(지휘) — 매드 타이탄의 그림자 규칙서 'STARTER DECKS' 덱리스트:
      기본 카드 Blade · Avengers Tower · Avengers Mansion · Ready to Rumble x3 · Energy · Genius · Strength
      → 지금 목록에 Energy(21023)·Genius(21024)·Strength(21025) 3장이 빠져 있었다.
      셋업 3장(Gamma 21002 · Photon 21003 · Pulsar 21004)은 덱에 섞이지 않는다.
  · 발키리(공격) — 팩 60장 = 아이덴티티 2 + 고유 16 + 의무 1 + 네메시스 5 + 프리콘 25 + 여분 11.
      프리콘 25장은 팩의 25013~25027 그대로이고 Godlike Stamina(25024)는 3장이다(지금 2장).
      사망의 빛(25002)은 셋업에서 따로 놓는 카드라 덱에 넣지 않는다.
  · 비전(보호) — 같은 계산으로 26013~26027 이 프리콘 25장, Reboot(26024)는 3장(지금 2장).
      투과(26002)는 영속 셋업이라 덱에 넣지 않는다.
"""
import json
import shutil
import sys

SRC = '/workspace/work/MarvelChampionsPC'
PATH = SRC + '/MarvelChampionsPC.Engine/Data/cards.json'
BACKUP = SRC + '/build/_v31313_orig/cards.json'

# 덱 키 → (지울 코드, [(추가 코드, 장수)] , [(장수 바꿀 코드, 새 장수)])
PLAN = {
    'spectrum-leadership': (
        ['21002', '21003', '21004'],
        [('21023', 1), ('21024', 1), ('21025', 1)],
        [],
    ),
    'valkyrie-aggression': (
        ['25002'],
        [],
        [('25024', 3)],
    ),
    'vision-protection': (
        ['26002'],
        [],
        [('26024', 3)],
    ),
}


def bounds(text, name):
    """그 덱의 entries 배열 문자열 구간 [시작, 끝)."""
    i = text.index('"%s": {' % name)
    j = text.index('"entries": [', i) + len('"entries": ')
    depth = 0
    k = j
    while True:
        ch = text[k]
        if ch == '[':
            depth += 1
        elif ch == ']':
            depth -= 1
            if depth == 0:
                return i, j, k + 1
        k += 1


def render(entries):
    """cards.json 과 같은 포맷(레벨당 1칸, 배열 첫 줄은 '['만)으로 되쓴다."""
    lines = json.dumps(entries, indent=1, ensure_ascii=False).split('\n')
    return '[' + '\n' + '\n'.join('   ' + ln for ln in lines[1:])


def main():
    src = open(PATH, encoding='utf-8').read()
    text = src
    report = []
    for name, (drop, add, recount) in PLAN.items():
        i, j, k = bounds(text, name)
        entries = json.loads(text[j:k])
        before = sum(e['n'] for e in entries)

        entries = [e for e in entries if e['code'] not in drop]
        for code, n in recount:
            hit = [e for e in entries if e['code'] == code]
            if not hit:
                raise SystemExit('%s: %s 없음' % (name, code))
            hit[0]['n'] = n
        for code, n in add:
            if any(e['code'] == code for e in entries):
                raise SystemExit('%s: %s 이미 있음' % (name, code))
            entries.append({'code': code, 'n': n})
            entries.sort(key=lambda e: e['code'])

        text = text[:j] + render(entries) + text[k:]
        after = sum(e['n'] for e in entries)
        report.append('%s: %d → %d장' % (name, before, after))

    if text == src:
        raise SystemExit('바뀐 것이 없다')
    shutil.copyfile(PATH, BACKUP) if not __import__('os').path.exists(BACKUP) else None
    open(PATH, 'w', encoding='utf-8').write(text)
    print('\n'.join(report))
    return 0


if __name__ == '__main__':
    sys.exit(main())
