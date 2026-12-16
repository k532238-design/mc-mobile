# -*- coding: utf-8 -*-
"""신규 카드 이미지를 MarvelCDB 에서 받아 300x419 PNG 로 저장한다."""
import json, os, sys, urllib.request, io
from PIL import Image

ROOT = os.path.dirname(os.path.abspath(__file__))
DEST = os.path.join(ROOT, "..", "MarvelChampionsPC", "Assets", "Cards")
codes = [l.strip() for l in open("/workspace/build/w1v18/newcodes.txt") if l.strip()]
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
        data = urllib.request.urlopen(req, timeout=40).read()
        im = Image.open(io.BytesIO(data)).convert("RGB")
        if im.size != (300, 419):
            im = im.resize((300, 419), Image.LANCZOS)
        im.quantize(colors=256, method=Image.MEDIANCUT).save(path, optimize=True)
        ok += 1
    except Exception as e:
        fail.append((code, str(e)))
print("images ok:", ok, "fail:", len(fail))
for f in fail:
    print("  FAIL", f)
