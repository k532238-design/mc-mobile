#!/usr/bin/env python3
"""v3.16.2 — 사일록 · 엔젤(Wave 7-3) 배포 zip.

  · /workspace/work/MarvelChampionsPC_patch_v316_2_wave7_3.zip
    (코드 + 데이터 + 문서 + 도구, 카드 PNG 0장 — 이미지 69장은 이전 웨이브 zip 에서 이미 배포됨)

사용: python3 tools/pack_v3162_w73.py
확인: python3 tools/pack_v3162_w73.py --check
"""
import os
import time
import zipfile

WORK = '/workspace/work'
ROOT = os.path.join(WORK, 'MarvelChampionsPC')
OUT = os.path.join(WORK, 'MarvelChampionsPC_patch_v316_2_wave7_3.zip')
NOW = time.localtime()[:6]

PATCH = [
    'v3.16.2_변경파일.txt',
    'TODO.md',
    'CARD_SYSTEM.md',
    'MarvelChampionsPC/Ui/MainWindow.cs',
    'MarvelChampionsPC/Ui/Menu.cs',
    'MarvelChampionsPC.Engine/Wave73.cs',
    'MarvelChampionsPC.Engine/Wave73Cards.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave73Handlers.cs',
    'MarvelChampionsPC.Engine/Cards/CardLookupTables.cs',
    'MarvelChampionsPC.Engine/Core.cs',
    'MarvelChampionsPC.Engine/Game.cs',
    'MarvelChampionsPC.Engine/Players.cs',
    'MarvelChampionsPC.Engine/PlayerActions.cs',
    'MarvelChampionsPC.Engine/VillainPhase.cs',
    'MarvelChampionsPC.Engine/Reactions.cs',
    'MarvelChampionsPC.Engine/Encounter.cs',
    'MarvelChampionsPC.Engine/Wave71.cs',
    'MarvelChampionsPC.Engine/Wave5Final.cs',
    'MarvelChampionsPC.Engine/Data/cards.json',
    'MarvelChampionsPC.Engine.Tests/V3162Wave73Tests.cs',
    'MarvelChampionsPC.Engine.Tests/Program.cs',
    'tools/gen_wave73.py',
    'tools/ko_wave73.py',
    'tools/pack_v3162_w73.py',
]


def write(zf, arcname, path):
    info = zipfile.ZipInfo(arcname, date_time=NOW)
    info.compress_type = zipfile.ZIP_DEFLATED
    with open(path, 'rb') as f:
        zf.writestr(info, f.read())


def main():
    check = '--check' in os.environ.get('PACK_ARGS', '') or '--check' in (os.sys.argv or [])
    with zipfile.ZipFile(OUT, 'w', zipfile.ZIP_DEFLATED) as zf:
        for rel in PATCH:
            src = os.path.join(ROOT, rel.replace('/', os.sep))
            if not os.path.exists(src):
                raise SystemExit('없는 파일: ' + rel)
            top = rel in ('v3.16.2_변경파일.txt', 'TODO.md', 'CARD_SYSTEM.md')
            write(zf, rel if top else 'MarvelChampionsPC/' + rel, src)
            if check:
                print(rel, os.path.getsize(src))
    # 무결성 — 목록 + CRC 만 확인(테스트 스크립트 실행 없음)
    with zipfile.ZipFile(OUT) as zf:
        bad = zf.testzip()
        if bad:
            raise SystemExit('CRC 오류: ' + bad)
        print('파일 %d개 · CRC 정상 · %d bytes' % (len(zf.namelist()), os.path.getsize(OUT)))


if __name__ == '__main__':
    main()
