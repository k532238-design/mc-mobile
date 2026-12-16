# -*- coding: utf-8 -*-
"""Wave 11 누락 31장 — 커뮤니티 스캔(bluefireF5ran) 적용.

출처: quincarter/marvel-champions-content 릴리스의 card-art-fne 번들
      (assets/manifest.json 의 tag `card-art-fne-6697cf521a7c`)
      = quincarter/marvel-champions-digital-game `assets/card-art/owner-scans.tsv` 의
        elektra(63xxx)·iron_fist(64xxx) 행과 같은 파일.
      HoH·MarvelCDB 에 공개 스캔이 없어(2026-12-12 확인) 이 경로를 쓴다.

원본은 628x900(세로) / 900x628(가로) WebP. 기존 규격대로
  세로 300x419, 가로 419x300 LANCZOS 리사이즈 후 256색 MEDIANCUT PNG 로 저장.

사용: python3 tools/apply_wave11_owner_scans.py [--src build/mcdig/scans]
"""
import io
import json
import os
import sys

from PIL import Image

ROOT = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.normpath(os.path.join(ROOT, ".."))
DEST = os.path.join(BASE, "MarvelChampionsPC", "Assets", "Cards")
RAW = os.path.join(BASE, "build", "wave11_raw")
LOG = os.path.join(BASE, "build", "wave11_fetch_log.json")
SRC = sys.argv[sys.argv.index("--src") + 1] if "--src" in sys.argv else os.path.join(BASE, "build", "mcdig", "scans")

CODES = """63010 63011 63014 63021 63022 63028 63029 63030 63031 63032 63033
63034 63035 63036 63037 63038 63039 64009 64011 64014 64021 64023 64025
64026 64027 64028 64029 64030 64031 64032 64033""".split()

SOURCE = ("owner-scan:bluefireF5ran@quincarter/marvel-champions-content"
          "#card-art-fne-6697cf521a7c/{code}")


def main():
    log = json.load(open(LOG, encoding="utf-8")) if os.path.exists(LOG) else {}
    os.makedirs(RAW, exist_ok=True)
    done = []
    for code in CODES:
        src = os.path.join(SRC, code + ".png")
        if not os.path.exists(src):
            print("MISSING SOURCE", code)
            continue
        data = open(src, "rb").read()
        im = Image.open(io.BytesIO(data)).convert("RGB")
        target = (419, 300) if im.size[0] > im.size[1] else (300, 419)
        if im.size != target:
            im = im.resize(target, Image.LANCZOS)
        im.info = {}
        im.quantize(colors=256, method=Image.MEDIANCUT).save(
            os.path.join(DEST, code + ".png"), optimize=True)
        with open(os.path.join(RAW, code + ".webp"), "wb") as f:
            f.write(data)
        log[code] = SOURCE.format(code=code)
        done.append(code)
    json.dump(log, open(LOG, "w", encoding="utf-8"), ensure_ascii=False, indent=1, sort_keys=True)
    print("applied %d/%d" % (len(done), len(CODES)))
    for code in done:
        p = os.path.join(DEST, code + ".png")
        print("  %s %s %d bytes" % (code, Image.open(p).size, os.path.getsize(p)))


if __name__ == "__main__":
    main()
