# -*- coding: utf-8 -*-
"""v1.9.2 — 앤트맨·와스프·퀵실버·스칼렛 위치·캉 카드 이미지를 MarvelCDB 에서 받아 PNG 로 저장한다.

각 카드의 imagesrc 를 우선 사용하고, 없으면 {code}.png 로 시도한다.
가로형(음모)은 419x300, 세로형은 300x419 로 맞춘다.
"""
import json, os, sys, urllib.request, io
from PIL import Image

ROOT = os.path.dirname(os.path.abspath(__file__))
DEST = os.path.join(ROOT, "..", "MarvelChampionsPC", "Assets", "Cards")

codes = [l.strip() for l in open(os.path.join(ROOT, "data", "wave2b", "newcodes.txt"), encoding="utf-8") if l.strip()]
src = {}
for pack in ("toafk", "ant", "wsp", "qsv", "scw"):
    for c in json.load(open(os.path.join(ROOT, "data", "wave2b", pack + ".json"), encoding="utf-8")):
        if c.get("imagesrc"):
            src[c["code"]] = c["imagesrc"]
        lc = c.get("linked_card") or {}
        if lc.get("imagesrc") and lc.get("code"):
            src.setdefault(lc["code"], lc["imagesrc"])

ok = 0
fail = []
for code in codes:
    path = os.path.join(DEST, code + ".png")
    if os.path.exists(path):
        ok += 1
        continue
    urls = []
    if code in src:
        urls.append("https://marvelcdb.com" + src[code])
    urls.append("https://marvelcdb.com/bundles/cards/%s.png" % code)
    data = None
    err = ""
    for url in urls:
        try:
            req = urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0"})
            data = urllib.request.urlopen(req, timeout=60).read()
            break
        except Exception as e:
            err = str(e)
    if data is None:
        fail.append((code, err))
        continue
    try:
        im = Image.open(io.BytesIO(data)).convert("RGB")
    except Exception as e:
        fail.append((code, "not image: " + str(e)))
        continue
    target = (419, 300) if im.size[0] > im.size[1] else (300, 419)
    if im.size != target:
        im = im.resize(target, Image.LANCZOS)
    im.quantize(colors=256, method=Image.MEDIANCUT).save(path, optimize=True)
    ok += 1

print("images ok:", ok, "fail:", len(fail))
for f in fail:
    print("  FAIL", f)
