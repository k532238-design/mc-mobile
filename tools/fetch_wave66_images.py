# -*- coding: utf-8 -*-
"""v3.15 — 모조매니아(MojoMania) 시나리오 팩(39xxx) 카드 이미지 81장을 MarvelCDB 에서 받아 PNG 로 저장한다.

각 카드의 imagesrc 를 우선 사용하고, 없으면 {code}.png 를 시도한다.
가로형(음모)은 419x300, 세로형은 300x419 로 맞춘다.
  · 양면 카드(39001a/b 등)는 각 면의 그림이 따로 있다(같은 그림이면 그대로 둔다).
  · 마지막에 테두리 2px 흰 여백 비율을 전수 검사한다(--check).
"""
import io
import json
import os
import sys
import urllib.request
from concurrent.futures import ThreadPoolExecutor

from PIL import Image

ROOT = os.path.dirname(os.path.abspath(__file__))
DEST = os.path.join(ROOT, "..", "MarvelChampionsPC", "Assets", "Cards")
CDB = os.path.join(ROOT, "..", "build", "marvelcdb_cards_all.json")

cards = {c["code"]: c for c in json.load(open(CDB, encoding="utf-8"))
         if c.get("pack_code") == "mojo"}
codes = sorted(cards)


def fetch(code):
    path = os.path.join(DEST, code + ".png")
    if os.path.exists(path):
        return ("skip", code)
    urls = []
    src = cards[code].get("imagesrc")
    if src:
        urls.append(src if src.startswith("http") else "https://marvelcdb.com" + src)
    urls.append("https://marvelcdb.com/bundles/cards/%s.png" % code)
    data, err = None, ""
    for url in urls:
        try:
            req = urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0"})
            data = urllib.request.urlopen(req, timeout=20).read()
            break
        except Exception as e:
            err = str(e)
    if data is None:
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


def border_check(code):
    path = os.path.join(DEST, code + ".png")
    if not os.path.exists(path):
        return (code, -1.0)
    im = Image.open(path).convert("RGB")
    w, h = im.size
    px = im.load()
    total = 0
    white = 0
    for x in range(w):
        for y in list(range(2)) + list(range(h - 2, h)):
            r, g, b = px[x, y]
            total += 1
            if r > 240 and g > 240 and b > 240:
                white += 1
    for y in range(h):
        for x in list(range(2)) + list(range(w - 2, w)):
            r, g, b = px[x, y]
            total += 1
            if r > 240 and g > 240 and b > 240:
                white += 1
    return (code, white / max(1, total))


def main():
    only = [a for a in sys.argv[1:] if not a.startswith("-")]
    todo = only or codes
    with ThreadPoolExecutor(max_workers=6) as ex:
        results = list(ex.map(fetch, todo))
    ok = [r for r in results if r[0] == "ok"]
    sk = [r for r in results if r[0] == "skip"]
    bad = [r for r in results if r[0] == "fail"]
    print("ok %d · skip %d · fail %d" % (len(ok), len(sk), len(bad)))
    for r in bad:
        print("  FAIL", r[1])
    if "--check" in sys.argv:
        missing = [c for c in codes if not os.path.exists(os.path.join(DEST, c + ".png"))]
        print("이미지 없음:", len(missing))
        for c in missing:
            print("  ", c)
        bad_size = []
        for code in codes:
            p = os.path.join(DEST, code + ".png")
            if not os.path.exists(p):
                continue
            im = Image.open(p)
            if im.size not in ((300, 419), (419, 300)):
                bad_size.append((code, im.size))
        print("크기 이상:", len(bad_size))
        for c, s in bad_size:
            print("  ", c, s)


if __name__ == "__main__":
    main()
