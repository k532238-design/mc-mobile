#!/usr/bin/env python3
"""v3.13 — 울버린 · 스톰(Wave 6-4) 배포 zip 2종.

  · MarvelChampionsPC_patch_v313_w6_4.zip   코드 + 데이터 (PNG 0장)
  · MarvelChampionsPC_v313_w6_4_images.zip  새 카드 PNG 78장만

사용: python3 tools/pack_v313_w64.py
"""
import json
import os
import time
import zipfile

WORK = '/workspace/work'
ROOT = os.path.join(WORK, 'MarvelChampionsPC')
NOW = time.localtime()[:6]

PATCH = [
    'v3.13_변경파일.txt',
    'README.md',
    'TODO.md',
    'verify_ui_v313.py',
    'MarvelChampionsPC/MarvelChampionsPC.csproj',
    'MarvelChampionsPC/Ui/MainWindow.cs',
    'MarvelChampionsPC/Ui/WeatherUi.cs',
    'MarvelChampionsPC.Engine/Wave64.cs',
    'MarvelChampionsPC.Engine/Game.cs',
    'MarvelChampionsPC.Engine/Players.cs',
    'MarvelChampionsPC.Engine/PlayerActions.cs',
    'MarvelChampionsPC.Engine/VillainPhase.cs',
    'MarvelChampionsPC.Engine/Encounter.cs',
    'MarvelChampionsPC.Engine/V193.cs',
    'MarvelChampionsPC.Engine/Deck.cs',
    'MarvelChampionsPC.Engine/Core.cs',
    'MarvelChampionsPC.Engine/Progress.cs',
    'MarvelChampionsPC.Engine/Duo.cs',
    'MarvelChampionsPC.Engine/Wave63.cs',
    'MarvelChampionsPC.Engine/Wave1B.cs',
    'MarvelChampionsPC.Engine/Wave2.cs',
    'MarvelChampionsPC.Engine/Wave6Cards.cs',
    'MarvelChampionsPC.Engine/Cards/CardLookupTables.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave6BasicHandlers.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/CoreEncounterEnterHandlers.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave3GmwHandlers.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave5NovaHandlers.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave5SpiderHamHandlers.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave64Handlers.cs',
    'MarvelChampionsPC.Engine/Data/cards.json',
    'MarvelChampionsPC.Engine.Tests/V313Wave64Tests.cs',
    'MarvelChampionsPC.Engine.Tests/Program.cs',
    'MarvelChampionsPC.Engine.Tests/DuoSmoke.cs',
    'MarvelChampionsPC.Engine.Tests/V312Wave63Tests.cs',
    'MarvelChampionsPC.Engine.Tests/V192Tests.cs',
    'MarvelChampionsPC.Engine.Tests/V193Tests.cs',
    'MarvelChampionsPC.Engine.Tests/V194Tests.cs',
    'MarvelChampionsPC.Engine.Tests/V29Wave4Tests.cs',
    'MarvelChampionsPC.Engine.Tests/V310Wave6Tests.cs',
    'MarvelChampionsPC.Engine.Tests/V32Wave5Tests.cs',
    'MarvelChampionsPC.Engine.Tests/V382Tests.cs',
    'MarvelChampionsPC.Engine.Tests/DuoCardTests.cs',
    'tools/gen_wave64.py',
    'tools/ko_wave64.py',
    'tools/fetch_wave64_images.py',
]


def write(zf, arcname, path):
    info = zipfile.ZipInfo(arcname, date_time=NOW)
    info.compress_type = zipfile.ZIP_DEFLATED
    with open(path, 'rb') as f:
        zf.writestr(info, f.read())


def pack_patch():
    out = os.path.join(WORK, 'MarvelChampionsPC_patch_v313_w6_4.zip')
    with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as zf:
        for rel in PATCH:
            src = os.path.join(ROOT, rel.replace('/', os.sep))
            if not os.path.exists(src):
                raise SystemExit('없는 파일: ' + rel)
            write(zf, rel, src)
    return out


def pack_images():
    db = json.load(open(os.path.join(ROOT, 'MarvelChampionsPC.Engine/Data/cards.json'), encoding='utf-8'))
    codes = sorted(c for c in db['cards'] if c.startswith('35') or c.startswith('36'))
    out = os.path.join(WORK, 'MarvelChampionsPC_v313_w6_4_images.zip')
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
