#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""v3.13.3 패치 압축 — 바뀐 코드·데이터·테스트·문서만(이미지 0장).

zip 안의 모든 파일 시각을 '지금'으로 맞춘다 — csproj 의 PreserveNewest 가
사용자 PC의 bin 폴더에 있는 옛 파일을 그대로 두지 않도록.
"""
import os
import time
import zipfile

SRC = '/workspace/work/MarvelChampionsPC'
PATCH = '/workspace/work/MarvelChampionsPC_patch_v313_3.zip'
STAMP = time.localtime()[:6]

PATCH_FILES = [
    'README.md',
    'v3.13.3_변경파일.txt',
    'verify_ui_v313_3.py',
    'MarvelChampionsPC/MarvelChampionsPC.csproj',
    'MarvelChampionsPC/Ui/MainWindow.cs',
    'MarvelChampionsPC.Engine/Core.cs',
    'MarvelChampionsPC.Engine/Game.cs',
    'MarvelChampionsPC.Engine/Players.cs',
    'MarvelChampionsPC.Engine/PlayerActions.cs',
    'MarvelChampionsPC.Engine/Reactions.cs',
    'MarvelChampionsPC.Engine/VillainPhase.cs',
    'MarvelChampionsPC.Engine/Encounter.cs',
    'MarvelChampionsPC.Engine/Wave1.cs',
    'MarvelChampionsPC.Engine/Wave1B.cs',
    'MarvelChampionsPC.Engine/Wave2.cs',
    'MarvelChampionsPC.Engine/Wave2Cards.cs',
    'MarvelChampionsPC.Engine/DuoCards.cs',
    'MarvelChampionsPC.Engine/Cards/CardLookupTables.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/CoreHeroHandlers.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave1BHandlers.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave2Handlers.cs',
    'MarvelChampionsPC.Engine/Data/cards.json',
    'MarvelChampionsPC.Engine.Tests/V3133Tests.cs',
    'MarvelChampionsPC.Engine.Tests/Program.cs',
    'MarvelChampionsPC.Engine.Tests/V189Tests.cs',
]

missing = [f for f in PATCH_FILES if not os.path.isfile(os.path.join(SRC, f))]
if missing:
    raise SystemExit('없는 파일: ' + ', '.join(missing))

with zipfile.ZipFile(PATCH, 'w', zipfile.ZIP_DEFLATED) as z:
    for rel in PATCH_FILES:
        data = open(os.path.join(SRC, rel), 'rb').read()
        info = zipfile.ZipInfo(rel, STAMP)
        info.compress_type = zipfile.ZIP_DEFLATED
        info.external_attr = 0o644 << 16
        z.writestr(info, data)

names = zipfile.ZipFile(PATCH).namelist()
png = [n for n in names if n.lower().endswith(('.png', '.jpg', '.gif'))]
print(f'{PATCH} — {len(names)}개 파일, 이미지 {len(png)}장, {os.path.getsize(PATCH)} bytes')
for n in names:
    print('  ' + n)
