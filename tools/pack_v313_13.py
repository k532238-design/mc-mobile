#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""v3.13.13 핫픽스 패치 압축 — cards.json 1개 파일(데이터만).

zip 안 파일 시각을 '지금'으로 맞춘다 — csproj 의 PreserveNewest 가
사용자 PC의 bin 폴더에 있는 옛 cards.json 을 그대로 두지 않도록.
경로 구조는 v3.13.x 패치와 같다(zip 루트 = 프로젝트 폴더 기준).
"""
import os
import time
import zipfile

SRC = '/workspace/work/MarvelChampionsPC'
PATCH = '/workspace/work/MarvelChampionsPC_patch_v313_13.zip'
STAMP = time.localtime()[:6]

PATCH_FILES = [
    'MarvelChampionsPC.Engine/Data/cards.json',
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
print('%s — %d개 파일, 이미지 %d장, %d bytes' % (PATCH, len(names), len(png), os.path.getsize(PATCH)))
for n in names:
    print('  ' + n)
