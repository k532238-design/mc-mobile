#!/usr/bin/env python3
"""v3.16.3 — X-23 · 데드풀(Wave 7-4) 배포 zip.

  · work/MarvelChampionsPC_patch_v316_3_wave7_4.zip
    (이번 단계 변경 파일만 — v3.16.2 위에 덮어쓰기)
  · work/MarvelChampionsPC_patch_v316_3_wave7_all.zip
    (v3.16.2 의 누적본 `v316_2_wave7_1_to_3.zip` + 이번 변경 파일을 **최신 디스크 기준**으로 합친 통합본)

사용: python3 tools/pack_v3163_w74.py
확인: python3 tools/pack_v3163_w74.py --check
"""
import os
import sys
import time
import zipfile

WORK = '/workspace/work'
ROOT = os.path.join(WORK, 'MarvelChampionsPC')
OUT = os.path.join(WORK, 'MarvelChampionsPC_patch_v316_3_wave7_4.zip')
OUT_ALL = os.path.join(WORK, 'MarvelChampionsPC_patch_v316_3_wave7_all.zip')
BASE_ALL = os.path.join(WORK, 'MarvelChampionsPC_patch_v316_2_wave7_1_to_3.zip')
NOW = time.localtime()[:6]

TOP = {'TODO.md', 'CARD_SYSTEM.md', 'CARD_SYSTEM.md'}

PATCH = [
    'v3.16.3_변경파일.txt',
    'TODO.md',
    'CARD_SYSTEM.md',
    'MarvelChampionsPC/Ui/Theme.cs',
    'MarvelChampionsPC/Ui/DeckBuilder.cs',
    'MarvelChampionsPC/Ui/CardView.cs',
    'MarvelChampionsPC/Ui/Menu.cs',
    'MarvelChampionsPC.Engine/Wave74.cs',
    'MarvelChampionsPC.Engine/Wave74Cards.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave74Handlers.cs',
    'MarvelChampionsPC.Engine/Cards/CardLookupTables.cs',
    'MarvelChampionsPC.Engine/Core.cs',
    'MarvelChampionsPC.Engine/Game.cs',
    'MarvelChampionsPC.Engine/Players.cs',
    'MarvelChampionsPC.Engine/PlayerActions.cs',
    'MarvelChampionsPC.Engine/VillainPhase.cs',
    'MarvelChampionsPC.Engine/Reactions.cs',
    'MarvelChampionsPC.Engine/Encounter.cs',
    'MarvelChampionsPC.Engine/Wave71.cs',
    'MarvelChampionsPC.Engine/Progress.cs',
    'MarvelChampionsPC.Engine/Deck.cs',
    'MarvelChampionsPC.Engine/Data/cards.json',
    'MarvelChampionsPC.Engine.Tests/V3163Wave74Tests.cs',
    'MarvelChampionsPC.Engine.Tests/Program.cs',
    'tools/gen_wave74.py',
    'tools/ko_wave74.py',
    'tools/pack_v3163_w74.py',
]


def arcname(rel):
    """zip 안 경로 — 최상위 문서는 루트, 나머지는 MarvelChampionsPC/ 아래."""
    if rel in TOP or rel.endswith('_변경파일.txt') and '/' not in rel:
        return rel
    return 'MarvelChampionsPC/' + rel


def write(zf, name, data):
    info = zipfile.ZipInfo(name, date_time=NOW)
    info.compress_type = zipfile.ZIP_DEFLATED
    zf.writestr(info, data)


def main():
    check = '--check' in (sys.argv or [])
    # ① 이번 단계 패치
    with zipfile.ZipFile(OUT, 'w', zipfile.ZIP_DEFLATED) as zf:
        for rel in PATCH:
            src = os.path.join(ROOT, rel.replace('/', os.sep))
            if not os.path.exists(src):
                raise SystemExit('없는 파일: ' + rel)
            with open(src, 'rb') as f:
                write(zf, arcname(rel), f.read())
            if check:
                print(rel, os.path.getsize(src))
    with zipfile.ZipFile(OUT) as zf:
        bad = zf.testzip()
        if bad:
            raise SystemExit('CRC 오류: ' + bad)
        print('[7-4] 파일 %d개 · CRC 정상 · %d bytes' % (len(zf.namelist()), os.path.getsize(OUT)))

    # ② 누적 통합본 — 기존 누적본 + 최신 디스크 내용
    if not os.path.exists(BASE_ALL):
        raise SystemExit('누적 기준 zip 이 없습니다: ' + BASE_ALL)
    entries = {}
    with zipfile.ZipFile(BASE_ALL) as base:
        for name in base.namelist():
            entries[name] = base.read(name)
    for rel in PATCH:
        entries[arcname(rel)] = None   # 아래에서 디스크 기준으로 다시 채운다

    with zipfile.ZipFile(OUT_ALL, 'w', zipfile.ZIP_DEFLATED) as zf:
        for name in sorted(entries):
            # zip 경로 → 디스크 경로
            rel = name[len('MarvelChampionsPC/'):] if name.startswith('MarvelChampionsPC/') else name
            src = os.path.join(ROOT, rel.replace('/', os.sep))
            if os.path.exists(src):
                with open(src, 'rb') as f:
                    write(zf, name, f.read())
            else:
                write(zf, name, entries[name])
    with zipfile.ZipFile(OUT_ALL) as zf:
        bad = zf.testzip()
        if bad:
            raise SystemExit('CRC 오류(통합): ' + bad)
        print('[통합] 파일 %d개 · CRC 정상 · %d bytes' % (len(zf.namelist()), os.path.getsize(OUT_ALL)))


if __name__ == '__main__':
    main()
