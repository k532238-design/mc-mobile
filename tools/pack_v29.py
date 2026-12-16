#!/usr/bin/env python3
"""v2.9 배포 zip 생성 — 패치본(변경 파일만) + Wave 4 이미지 + 전체본.

사용: python3 tools/pack_v29.py [--full]
결과: /workspace/work/MarvelChampionsPC_patch_wave4_data.zip
      /workspace/work/MarvelChampionsPC_images_wave4.zip
      /workspace/work/MarvelChampionsPC.zip   (--full 일 때만)
"""
import os
import time
import zipfile

WORK = '/workspace/work'
ROOT = os.path.join(WORK, 'MarvelChampionsPC')
NOW = time.localtime()[:6]

PATCH = [
    'README.md',
    'TODO.md',
    'CARD_RULES.md',
    'v2.9_변경파일.txt',
    'MarvelChampionsPC.Engine/Encounter.cs',
    'MarvelChampionsPC.Engine/Players.cs',
    'MarvelChampionsPC.Engine/VillainPhase.cs',
    'MarvelChampionsPC.Engine/WreckingCrew.cs',
    'MarvelChampionsPC.Engine/Progress.cs',
    'MarvelChampionsPC.Engine/Core.cs',
    'MarvelChampionsPC.Engine/Game.cs',
    'MarvelChampionsPC.Engine/PlayerActions.cs',
    'MarvelChampionsPC.Engine/Cards/CardLookupTables.cs',
    'MarvelChampionsPC.Engine/Data/cards.json',
    'MarvelChampionsPC/Ui/Menu.cs',
    'MarvelChampionsPC.Engine.Tests/V29Wave4Tests.cs',
    'MarvelChampionsPC.Engine.Tests/Program.cs',
    'MarvelChampionsPC.Engine.Tests/CardRulesValidationTests.cs',
    'MarvelChampionsPC.Engine.Tests/V185Tests.cs',
    'MarvelChampionsPC.Engine.Tests/V1911Tests.cs',
    'MarvelChampionsPC.Engine.Tests/V192Tests.cs',
    'MarvelChampionsPC.Engine.Tests/V193Tests.cs',
    'MarvelChampionsPC.Engine.Tests/V194Tests.cs',
    'MarvelChampionsPC.Engine.Tests/DuoCardTests.cs',
    'MarvelChampionsPC.Engine.Tests/DuoSmoke.cs',
    'MarvelChampionsPC.Engine.Tests/EncounterGolden.cs',
]


def write(zf, arcname, path):
    info = zipfile.ZipInfo(arcname, date_time=NOW)
    info.compress_type = zipfile.ZIP_DEFLATED
    with open(path, 'rb') as f:
        zf.writestr(info, f.read())


def pack_patch():
    out = os.path.join(WORK, 'MarvelChampionsPC_patch_wave4_data.zip')
    with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as zf:
        for rel in PATCH:
            write(zf, 'MarvelChampionsPC/' + rel, os.path.join(ROOT, rel.replace('/', os.sep)))
    return out


def pack_images():
    codes = [l.strip() for l in open(os.path.join(ROOT, 'tools', 'data', 'wave4', 'newcodes.txt'),
                                     encoding='utf-8') if l.strip()]
    src = os.path.join(ROOT, 'MarvelChampionsPC', 'Assets', 'Cards')
    out = os.path.join(WORK, 'MarvelChampionsPC_images_wave4.zip')
    n = 0
    with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as zf:
        for code in codes:
            path = os.path.join(src, code + '.png')
            if not os.path.exists(path):
                continue
            write(zf, 'MarvelChampionsPC/Assets/Cards/%s.png' % code, path)
            n += 1
    return out, n


EXCLUDE_DIRS = {'preview_assets', 'title_assets', 'tools', 'build', '__pycache__', 'bin', 'obj', '.vs'}
EXCLUDE_FILE_SUFFIX = ('.zip', '.user', '.suo')


def pack_full():
    out = os.path.join(WORK, 'MarvelChampionsPC.zip')
    count = 0
    with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as zf:
        for dirpath, dirnames, filenames in os.walk(ROOT):
            dirnames[:] = sorted(d for d in dirnames if d not in EXCLUDE_DIRS)
            for name in sorted(filenames):
                if name.endswith(EXCLUDE_FILE_SUFFIX):
                    continue
                path = os.path.join(dirpath, name)
                rel = os.path.relpath(path, ROOT).replace(os.sep, '/')
                write(zf, 'MarvelChampionsPC/' + rel, path)
                count += 1
    return out, count


if __name__ == '__main__':
    import sys
    p = pack_patch()
    print('patch:', p, os.path.getsize(p))
    i, n = pack_images()
    print('images:', i, os.path.getsize(i), 'files', n)
    if '--full' in sys.argv:
        f, c = pack_full()
        print('full :', f, os.path.getsize(f), 'files', c)
