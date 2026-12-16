#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""v3.12.1 패치 압축 만들기 — 바뀐 파일만(code + data + tests + docs). 이미지 0장.

zip 안의 모든 파일 시각을 '지금'으로 맞춘다 — csproj 의 PreserveNewest 가
사용자 PC의 bin 폴더에 있는 옛 파일을 그대로 두지 않도록.
"""
import os
import time
import zipfile

SRC = '/workspace/work/MarvelChampionsPC'
PATCH = '/workspace/work/MarvelChampionsPC_patch_v312_1.zip'
STAMP = time.localtime()[:6]

PATCH_FILES = [
    'README.md',
    'v3.12.1_변경파일.txt',
    'MarvelChampionsPC/MarvelChampionsPC.csproj',
    'MarvelChampionsPC/Ui/CardView.cs',
    'MarvelChampionsPC.Engine/VillainPhase.cs',
    'MarvelChampionsPC.Engine/PlayerActions.cs',
    'MarvelChampionsPC.Engine/Game.cs',
    'MarvelChampionsPC.Engine/Encounter.cs',
    'MarvelChampionsPC.Engine/DuoCards.cs',
    'MarvelChampionsPC.Engine/Wave1.cs',
    'MarvelChampionsPC.Engine/Wave1B.cs',
    'MarvelChampionsPC.Engine/Wave2Cards.cs',
    'MarvelChampionsPC.Engine/Cards/CardEffectInterpreter.cs',
    'MarvelChampionsPC.Engine/Cards/CardRegistrationValidator.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/CoreEncounterHandlers.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/CoreHeroHandlers.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave1Handlers.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave1BHandlers.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/SpecialCardHandlers.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave4HeroHandlers.cs',
    'MarvelChampionsPC.Engine/Data/card_effects.json',
    'MarvelChampionsPC.Engine.Tests/V3121FaqTests.cs',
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
