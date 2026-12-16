#!/usr/bin/env python3
"""v3.14 — 갬빗 · 로그(Wave 6-5) 배포 zip 2종.

  · MarvelChampionsPC_patch_v314_w6_5.zip   코드 + 데이터 (PNG 0장)
  · MarvelChampionsPC_v314_w6_5_images.zip  새 카드 PNG 72장만

사용: python3 tools/pack_v314_w65.py
"""
import json
import os
import time
import zipfile

WORK = '/workspace/work'
ROOT = os.path.join(WORK, 'MarvelChampionsPC')
NOW = time.localtime()[:6]

PATCH = [
    'v3.14_변경파일.txt',
    'README.md',
    'TODO.md',
    'MarvelChampionsPC/Ui/MainWindow.cs',
    'MarvelChampionsPC.Engine/Wave65.cs',
    'MarvelChampionsPC.Engine/Game.cs',
    'MarvelChampionsPC.Engine/Players.cs',
    'MarvelChampionsPC.Engine/PlayerActions.cs',
    'MarvelChampionsPC.Engine/VillainPhase.cs',
    'MarvelChampionsPC.Engine/Reactions.cs',
    'MarvelChampionsPC.Engine/Wave1B.cs',
    'MarvelChampionsPC.Engine/Core.cs',
    'MarvelChampionsPC.Engine/Deck.cs',
    'MarvelChampionsPC.Engine/Progress.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave65Handlers.cs',
    'MarvelChampionsPC.Engine/Data/cards.json',
    'tools/gen_wave65.py',
    'tools/ko_wave65.py',
    'tools/fetch_wave65_images.py',
]


def write(zf, arcname, path):
    info = zipfile.ZipInfo(arcname, date_time=NOW)
    info.compress_type = zipfile.ZIP_DEFLATED
    with open(path, 'rb') as f:
        zf.writestr(info, f.read())


def pack_patch():
    out = os.path.join(WORK, 'MarvelChampionsPC_patch_v314_w6_5.zip')
    with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as zf:
        for rel in PATCH:
            src = os.path.join(ROOT, rel.replace('/', os.sep))
            if not os.path.exists(src):
                raise SystemExit('없는 파일: ' + rel)
            write(zf, rel, src)
    return out


def pack_images():
    db = json.load(open(os.path.join(ROOT, 'MarvelChampionsPC.Engine/Data/cards.json'), encoding='utf-8'))
    codes = sorted(c for c in db['cards'] if c.startswith('37') or c.startswith('38'))
    out = os.path.join(WORK, 'MarvelChampionsPC_v314_w6_5_images.zip')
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
