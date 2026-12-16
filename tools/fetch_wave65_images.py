# -*- coding: utf-8 -*-
"""v3.14 — 갬빗·로그 영웅 팩(37xxx·38xxx) 카드 이미지를 MarvelCDB 에서 받아 PNG 로 저장한다.

각 카드의 imagesrc 를 우선 사용하고, 없으면 {code}.png 를 시도한다.
가로형(음모)은 419x300, 세로형은 300x419 로 맞춘다.
  · 양면 카드(37001a/b · 38001a/b)는 비는 면을 같은 아이덴티티의 다른 면 그림으로 채운다.
  · 마지막에 테두리 2px 흰 여백 비율을 전수 검사한다(--check).
"""
import json
import os
import shutil
import urllib.request
import io
import sys
from concurrent.futures import ThreadPoolExecutor
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen_wave65 import REPRINT  # 재판 카드는 본판 그림을 쓴다

ROOT = os.path.dirname(os.path.abspath(__file__))
DEST = os.path.join(ROOT, "..", "MarvelChampionsPC", "Assets", "Cards")
CDB = os.path.join(ROOT, "..", "build", "marvelcdb_cards_all.json")

cards = {c["code"]: c for c in json.load(open(CDB, encoding="utf-8"))
         if c.get("pack_code") in ("gambit", "rogue")}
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
    if code in REPRINT:
        urls = ["https://marvelcdb.com/bundles/cards/%s.png" % REPRINT[code]]
    for url in urls:
        try:
            req = urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0"})
            data = urllib.request.urlopen(req, timeout=12).read()
            break
        except Exception as e:
            err = str(e)
    if data is None:
        base = REPRINT.get(code) or (code[:-1] if code and code[-1] in "ab" else "")
        if base and os.path.exists(os.path.join(DEST, base + ".png")):
            shutil.copyfile(os.path.join(DEST, base + ".png"), path)
            return ("copy", code + " <- " + base)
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
    cp = [r for r in results if r[0] == "copy"]
    sk = [r for r in results if r[0] == "skip"]
    bad = [r for r in results if r[0] == "fail"]
    print(f"ok {len(ok)} · copy {len(cp)} · skip {len(sk)} · fail {len(bad)}")
    for r in cp:
        print("  copy", r[1])
    for r in bad:
        print("  FAIL", r[1])
    if "--check" in sys.argv:
        bad_border = []
        for code in todo:
            c, ratio = border_check(code)
            if ratio < 0:
                continue
            if ratio > 0.30:
                bad_border.append((c, ratio))
        print("흰 여백 의심:", len(bad_border))
        for c, r in bad_border:
            print("  ", c, f"{r:.2f}")


if __name__ == "__main__":
    main()
