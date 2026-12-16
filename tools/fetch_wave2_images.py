# -*- coding: utf-8 -*-
"""v1.9.0 — 레드 스컬의 부상 카드 이미지를 MarvelCDB 에서 받아 300x419 PNG 로 저장한다.

음모(메인·부가)는 가로형 원본 비율을 유지한다(원본 픽셀 그대로 저장, 크기만 표준화).
"""
import json, os, sys, urllib.request, io
from PIL import Image

ROOT = os.path.dirname(os.path.abspath(__file__))
DEST = os.path.join(ROOT, "..", "MarvelChampionsPC", "Assets", "Cards")
codes = [l.strip() for l in open(os.path.join(ROOT, "data", "wave2", "newcodes.txt"), encoding="utf-8") if l.strip()]
ok = 0
fail = []
for code in codes:
    path = os.path.join(DEST, code + ".png")
    if os.path.exists(path):
        ok += 1
        continue
    url = "https://marvelcdb.com/bundles/cards/%s.png" % code
    try:
        req = urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0"})
        data = urllib.request.urlopen(req, timeout=60).read()
        im = Image.open(io.BytesIO(data)).convert("RGB")
        # 가로형(음모)은 419x300, 세로형은 300x419 로 맞춘다.
        if im.size[0] > im.size[1]:
            target = (419, 300)
        else:
            target = (300, 419)
        if im.size != target:
            im = im.resize(target, Image.LANCZOS)
        im.quantize(colors=256, method=Image.MEDIANCUT).save(path, optimize=True)
        ok += 1
    except Exception as e:
        fail.append((code, str(e)))
print("images ok:", ok, "fail:", len(fail))
for f in fail:
    print("  FAIL", f)
