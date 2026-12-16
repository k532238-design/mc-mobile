#!/usr/bin/env python3
"""v3.1 (Wave 4 3/3) 최종 배포 zip 생성.

사용: python3 tools/pack_v31.py [--full]
결과:
  /workspace/work/MarvelChampionsPC_patch_wave4_final.zip   (변경 파일만)
  /workspace/work/MarvelChampionsPC_v31_part1.zip           (코드 + 코어~Wave2 이미지)
  /workspace/work/MarvelChampionsPC_v31_part2_wave4_images.zip (Wave 3·4 이미지)
  /workspace/work/MarvelChampionsPC.zip                     (--full 일 때만, 전체본)
"""
import os
import sys
import time
import zipfile

WORK = '/workspace/work'
ROOT = os.path.join(WORK, 'MarvelChampionsPC')
NOW = time.localtime()[:6]

PATCH = [
    'README.md',
    'TODO.md',
    'CARD_SYSTEM.md',
    'v3.1_변경파일.txt',
    'verify_ui_v31.py',
    # 엔진
    'MarvelChampionsPC.Engine/Hood.cs',
    'MarvelChampionsPC.Engine/Wave4Heroes.cs',
    'MarvelChampionsPC.Engine/Game.cs',
    'MarvelChampionsPC.Engine/Players.cs',
    'MarvelChampionsPC.Engine/PlayerActions.cs',
    'MarvelChampionsPC.Engine/VillainPhase.cs',
    'MarvelChampionsPC.Engine/Wave1B.cs',
    'MarvelChampionsPC.Engine/Duo.cs',
    'MarvelChampionsPC.Engine/V192Kang.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave4HoodHandlers.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave4HeroHandlers.cs',
    # 테스트
    'MarvelChampionsPC.Engine.Tests/Program.cs',
    'MarvelChampionsPC.Engine.Tests/V31Wave4FinalTests.cs',
    # UI
    'MarvelChampionsPC/Ui/MainWindow.cs',
]

EXCLUDE_DIRS = {'preview_assets', 'title_assets', 'tools', 'build', '__pycache__', 'bin', 'obj', '.vs'}
EXCLUDE_FILE_SUFFIX = ('.zip', '.user', '.suo')


def write(zf, arcname, path):
    info = zipfile.ZipInfo(arcname, date_time=NOW)
    info.compress_type = zipfile.ZIP_DEFLATED
    with open(path, 'rb') as f:
        zf.writestr(info, f.read())


def wave_codes(name):
    path = os.path.join(ROOT, 'tools', 'data', name, 'newcodes.txt')
    if not os.path.exists(path):
        return set()
    with open(path, encoding='utf-8') as f:
        return {l.strip() for l in f if l.strip()}


def pack_patch():
    out = os.path.join(WORK, 'MarvelChampionsPC_patch_wave4_final.zip')
    missing = [r for r in PATCH if not os.path.exists(os.path.join(ROOT, r))]
    if missing:
        raise SystemExit('없는 파일: ' + ', '.join(missing))
    with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as zf:
        for rel in PATCH:
            write(zf, 'MarvelChampionsPC/' + rel, os.path.join(ROOT, rel.replace('/', os.sep)))
    return out, len(PATCH)


def walk_files():
    for dirpath, dirnames, filenames in os.walk(ROOT):
        dirnames[:] = sorted(d for d in dirnames if d not in EXCLUDE_DIRS)
        for name in sorted(filenames):
            if name.endswith(EXCLUDE_FILE_SUFFIX):
                continue
            path = os.path.join(dirpath, name)
            rel = os.path.relpath(path, ROOT).replace(os.sep, '/')
            yield rel, path


CARD_DIR = 'MarvelChampionsPC/Assets/Cards/'


def pack_split(wave3, wave4):
    out1 = os.path.join(WORK, 'MarvelChampionsPC_v31_part1.zip')
    out2 = os.path.join(WORK, 'MarvelChampionsPC_v31_part2_wave4_images.zip')
    n1 = n2 = 0
    with zipfile.ZipFile(out1, 'w', zipfile.ZIP_DEFLATED) as z1, \
            zipfile.ZipFile(out2, 'w', zipfile.ZIP_DEFLATED) as z2:
        for rel, path in walk_files():
            is_wave_img = rel.startswith(CARD_DIR) and rel[len(CARD_DIR):-4] in (wave3 | wave4)
            if is_wave_img:
                write(z2, 'MarvelChampionsPC/' + rel, path)
                n2 += 1
            else:
                write(z1, 'MarvelChampionsPC/' + rel, path)
                n1 += 1
    return (out1, n1), (out2, n2)


def pack_full():
    out = os.path.join(WORK, 'MarvelChampionsPC.zip')
    count = 0
    with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as zf:
        for rel, path in walk_files():
            write(zf, 'MarvelChampionsPC/' + rel, path)
            count += 1
    return out, count


if __name__ == '__main__':
    p, pn = pack_patch()
    print('patch :', p, '%.1f MB' % (os.path.getsize(p) / 1e6), pn, 'files')
    (p1, n1), (p2, n2) = pack_split(wave_codes('wave3'), wave_codes('wave4'))
    print('part1 :', p1, '%.1f MB' % (os.path.getsize(p1) / 1e6), n1, 'files')
    print('part2 :', p2, '%.1f MB' % (os.path.getsize(p2) / 1e6), n2, 'files')
    if '--full' in sys.argv:
        f, c = pack_full()
        print('full  :', f, '%.1f MB' % (os.path.getsize(f) / 1e6), c, 'files')
