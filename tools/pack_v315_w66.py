#!/usr/bin/env python3
"""v3.15 — 모조매니아(Wave 6-6) 배포 zip 2종.

  · MarvelChampionsPC_patch_v315_w6_6.zip   코드 + 데이터 (PNG 0장)
  · MarvelChampionsPC_v315_w6_6_images.zip  새 카드 PNG 81장만

사용: python3 tools/pack_v315_w66.py
"""
import json
import os
import time
import zipfile

WORK = '/workspace/work'
ROOT = os.path.join(WORK, 'MarvelChampionsPC')
NOW = time.localtime()[:6]

PATCH = [
    'v3.15_변경파일.txt',
    'README.md',
    'TODO.md',
    'MarvelChampionsPC/Ui/Menu.cs',
    'MarvelChampionsPC.Engine/Wave66.cs',
    'MarvelChampionsPC.Engine/Wave66Cards.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave66Handlers.cs',
    'MarvelChampionsPC.Engine/Core.cs',
    'MarvelChampionsPC.Engine/Progress.cs',
    'MarvelChampionsPC.Engine/Game.cs',
    'MarvelChampionsPC.Engine/Encounter.cs',
    'MarvelChampionsPC.Engine/VillainPhase.cs',
    'MarvelChampionsPC.Engine/PlayerActions.cs',
    'MarvelChampionsPC.Engine/Players.cs',
    'MarvelChampionsPC.Engine/Duo.cs',
    'MarvelChampionsPC.Engine/Wave2.cs',
    'MarvelChampionsPC.Engine/Wave5Final.cs',
    'MarvelChampionsPC.Engine/Data/cards.json',
    'MarvelChampionsPC.Engine.Tests/V315MojoTests.cs',
    'MarvelChampionsPC.Engine.Tests/Program.cs',
    'tools/gen_wave66.py',
    'tools/ko_wave66.py',
    'tools/fetch_wave66_images.py',
    'tools/pack_v315_w66.py',
]


def write(zf, arcname, path):
    info = zipfile.ZipInfo(arcname, date_time=NOW)
    info.compress_type = zipfile.ZIP_DEFLATED
    with open(path, 'rb') as f:
        zf.writestr(info, f.read())


def pack_patch():
    out = os.path.join(WORK, 'MarvelChampionsPC_patch_v315_w6_6.zip')
    with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as zf:
        for rel in PATCH:
            src = os.path.join(ROOT, rel.replace('/', os.sep))
            if not os.path.exists(src):
                raise SystemExit('없는 파일: ' + rel)
            write(zf, rel, src)
    return out


def pack_images():
    db = json.load(open(os.path.join(ROOT, 'MarvelChampionsPC.Engine/Data/cards.json'), encoding='utf-8'))
    codes = sorted(c for c in db['cards'] if c.startswith('39'))
    out = os.path.join(WORK, 'MarvelChampionsPC_v315_w6_6_images.zip')
    with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as zf:
        for code in codes:
            rel = 'MarvelChampionsPC/Assets/Cards/%s.png' % code
            src = os.path.join(ROOT, 'MarvelChampionsPC', 'Assets', 'Cards', code + '.png')
            if not os.path.exists(src):
                raise SystemExit('없는 이미지: ' + code)
            write(zf, rel, src)
    return out, len(codes)


if __name__ == '__main__':
    p = pack_patch()
    print('patch →', p, os.path.getsize(p), 'bytes')
    i, n = pack_images()
    print('images →', i, os.path.getsize(i), 'bytes (', n, '장 )')
