# -*- coding: utf-8 -*-
"""v3.7 — 이번에 다시 만든 카드 이미지만 묶는다.

  python3 tools/pack_v37_images.py

`build/image_fix_report.csv` 에서 status 가 fail 이 아닌(=실제로 다시 저장한) 이미지를
모아 `work/MarvelChampionsPC_v37_images.zip` 을 만든다.
zip 안 경로는 v3.6 추가 이미지 zip 과 같은 `MarvelChampionsPC/MarvelChampionsPC/Assets/Cards/…`.
"""
import csv, os, zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))       # work/MarvelChampionsPC
WORK = os.path.dirname(ROOT)                                             # work
REPORT = os.path.join(ROOT, "build", "image_fix_report.csv")
CARDS = os.path.join(ROOT, "MarvelChampionsPC", "Assets", "Cards")
OUT = os.path.join(WORK, "MarvelChampionsPC_v37_images.zip")
ARC = "MarvelChampionsPC/MarvelChampionsPC/Assets/Cards/"

rows = [r for r in csv.DictReader(open(REPORT, encoding="utf-8")) if r["status"] != "fail"]
codes = sorted({r["code"] for r in rows})

with zipfile.ZipFile(OUT, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for code in codes:
        p = os.path.join(CARDS, code + ".png")
        if not os.path.exists(p):
            print("missing", code)
            continue
        z.write(p, ARC + code + ".png")

size = os.path.getsize(OUT)
with zipfile.ZipFile(OUT) as z:
    names = z.namelist()
print("images", len(names), "zip", round(size / 1e6, 1), "MB ->", OUT)
