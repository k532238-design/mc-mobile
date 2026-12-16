# -*- coding: utf-8 -*-
"""v3.2 — 사악한 동기(Wave 5) 카드 이미지를 MarvelCDB 에서 받아 PNG 로 저장한다.

각 카드의 imagesrc 를 우선 사용하고, 없으면 {code}.png 를 시도한다.
그래도 없으면 cards.json 에서 같은 영문명·같은 본문의 기존 카드 이미지를,
그다음 같은 카드의 다른 면(숫자 코드) 이미지를 복사한다.
가로형(음모)은 419x300, 세로형은 300x419 로 맞춘다.
"""
import json, os, re, shutil, urllib.request, io, sys
from concurrent.futures import ThreadPoolExecutor
from PIL import Image

ROOT = os.path.dirname(os.path.abspath(__file__))
DEST = os.path.join(ROOT, "..", "MarvelChampionsPC", "Assets", "Cards")
DATA = os.path.join(ROOT, "..", "MarvelChampionsPC.Engine", "Data", "cards.json")
PACKS = ("sm", "nova", "ironheart", "spiderham", "spdr")

codes = [l.strip() for l in open(os.path.join(ROOT, "data", "wave5", "newcodes.txt"), encoding="utf-8") if l.strip()]
src, api = {}, {}
for pack in PACKS:
    for c in json.load(open(os.path.join(ROOT, "data", "wave5", pack + ".json"), encoding="utf-8")):
        api[c["code"]] = c
        if c.get("imagesrc"):
            src[c["code"]] = c["imagesrc"]
        lc = c.get("linked_card") or {}
        if lc.get("code"):
            api.setdefault(lc["code"], lc)
            if lc.get("imagesrc"):
                src.setdefault(lc["code"], lc["imagesrc"])
src["31002a"] = "/bundles/cards/31002a.png"
src["31002b"] = "/bundles/cards/31002b.png"


def norm(t):
    t = re.sub(r"<[^>]+>", "", t or "")
    return re.sub(r"\s+", " ", t).strip().lower()


db = json.load(open(DATA, encoding="utf-8"))["cards"]
existing = {}
for code, c in db.items():
    if code in codes:
        continue
    existing.setdefault((c.get("en", ""), norm(c.get("textEn", ""))), code)
reprint = {}
for code in codes:
    c = api.get(code)
    if not c or c.get("imagesrc"):
        continue
    key = (c.get("name", ""), norm(c.get("text")))
    if key in existing:
        reprint[code] = existing[key]


def fetch(code):
    path = os.path.join(DEST, code + ".png")
    if os.path.exists(path):
        return ("skip", code)
    urls = []
    if code in src:
        s = src[code]
        urls.append(s if s.startswith("http") else "https://marvelcdb.com" + s)
    urls.append("https://marvelcdb.com/bundles/cards/%s.png" % code)
    data, err = None, ""
    for url in urls:
        try:
            req = urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0"})
            data = urllib.request.urlopen(req, timeout=15).read()
            break
        except Exception as e:
            err = str(e)
    if data is None:
        base = code[:-1] if code and code[-1] in "ab" else ""
        for other in (reprint.get(code), base):
            if not other:
                continue
            op = os.path.join(DEST, other + ".png")
            if os.path.exists(op):
                shutil.copyfile(op, path)
                return ("copy", code + " <- " + other)
        return ("fail", code + " " + err)
    try:
        im = Image.open(io.BytesIO(data)).convert("RGB")
    except Exception as e:
        return ("fail", code + " not image " + str(e))
    target = (419, 300) if im.size[0] > im.size[1] else (300, 419)
    if im.size != target:
        im = im.resize(target, Image.LANCZOS)
    im.quantize(colors=256, method=Image.MEDIANCUT).save(path, optimize=True)
    return ("ok", code)


os.makedirs(DEST, exist_ok=True)
stats = {"ok": 0, "copy": 0, "skip": 0, "fail": 0}
fails = []
with ThreadPoolExecutor(max_workers=1) as ex:
    for kind, info in ex.map(fetch, codes):
        stats[kind] += 1
        if kind == "fail":
            fails.append(info)
        elif kind == "copy":
            print("  copy", info)
print("images:", stats)
for f in fails:
    print("  FAIL", f)
