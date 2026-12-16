# -*- coding: utf-8 -*-
"""카드 이미지 일괄 교체 — 흰 바탕/기울기 제거 + Wave 5 MarvelCDB 원본 재수집.

규칙
  A. 결함(카드 밖 흰 여백 > 1% 또는 기울기 > 0.3도, 또는 파일이 깨짐) → 반드시 교체
     · MarvelCDB 원본이 있으면 그 원본에서, 없으면 기존 파일에서 카드만 잘라 다시 저장
  B. Wave 5(27~31xxx) 이면서 MarvelCDB 원본이 있는 카드 → 원본에서 다시 뽑아 교체
     (기존 파일보다 해상도가 높아 선명하다)
  C. 나머지는 건드리지 않는다.

원본은 build/backup_images/ 에 백업하고, 결과는 build/image_fix_report.csv 에 남긴다.

사용: python3 tools/apply_image_fixes.py [--dry] [--only 27001a,27002]
"""
import csv, json, os, shutil, sys
import numpy as np
import cv2

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from normalize_card import (load_rgb, normalize_array, fix_image, save_png,
                            white_border, metrics)

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
CARDS = os.path.join(ROOT, "MarvelChampionsPC", "Assets", "Cards")
CDB = os.path.join(ROOT, "build", "cdb_orig")
BACKUP = os.path.join(ROOT, "build", "backup_images")
REPORT = os.path.join(ROOT, "build", "image_fix_report.csv")
SCAN = os.path.join(ROOT, "build", "border_scan.csv")

WAVE5 = ("27", "28", "29", "30", "31")

args = sys.argv[1:]
DRY = "--dry" in args
ONLY = None
if "--only" in args:
    ONLY = set(args[args.index("--only") + 1].split(","))


def similarity(a, b):
    """같은 카드인지 확인용 (40x56 그레이 상관계수)."""
    ga = cv2.resize(cv2.cvtColor(a, cv2.COLOR_RGB2GRAY), (40, 56)).astype(np.float32)
    gb = cv2.resize(cv2.cvtColor(b, cv2.COLOR_RGB2GRAY), (40, 56)).astype(np.float32)
    ga -= ga.mean(); gb -= gb.mean()
    d = np.sqrt((ga ** 2).sum() * (gb ** 2).sum())
    return float((ga * gb).sum() / d) if d else 0.0


def main():
    scan = {r["code"]: r for r in csv.DictReader(open(SCAN, encoding="utf-8"))}
    os.makedirs(BACKUP, exist_ok=True)
    rows = []

    for code, r in sorted(scan.items()):
        if ONLY and code not in ONLY:
            continue
        margin = float(r["margin"]) if r["margin"] else -1
        tilt = abs(float(r["tilt"])) if r["tilt"] else 0
        broken = margin < 0
        defective = broken or margin > 0.01 or tilt > 0.3
        wave5 = code[:2] in WAVE5 and os.path.exists(os.path.join(CDB, code + ".png"))
        if not (defective or wave5):
            continue
        if not broken and not wave5 and margin <= 0.01 and tilt <= 0.3:
            continue

        local_path = os.path.join(CARDS, code + ".png")
        backup_path = os.path.join(BACKUP, code + ".png")
        cdb_path = os.path.join(CDB, code + ".png")
        # 다시 돌릴 때는 백업(원본)에서 시작해 재표본화가 겹치지 않게 한다
        if not DRY and not os.path.exists(backup_path) and os.path.exists(local_path):
            shutil.copy2(local_path, backup_path)
        base_path = backup_path if os.path.exists(backup_path) else local_path
        src_path = cdb_path if os.path.exists(cdb_path) else base_path
        origin = "cdb" if src_path == cdb_path else "local"

        local = None
        if os.path.exists(base_path):
            try:
                local = load_rgb(base_path)
            except Exception:
                local = None
        target = None
        if local is not None:
            target = (300, 419) if local.shape[0] >= local.shape[1] else (419, 300)
        elif os.path.exists(cdb_path):
            c = load_rgb(cdb_path)
            target = (300, 419) if c.shape[0] >= c.shape[1] else (419, 300)

        try:
            out, info, passes = fix_image(load_rgb(src_path), target)
        except Exception as e:
            rows.append(dict(code=code, origin=origin, status="fail", note=str(e)[:60]))
            continue
        if out is None:
            rows.append(dict(code=code, origin=origin, status="fail", note="no silhouette"))
            continue

        wb = white_border(out)
        tilt_after, margin_after = metrics(out)
        sim = similarity(out, local) if local is not None and local.shape == out.shape else None
        status = "ok"
        if max(wb) > 1 or abs(tilt_after) > 0.3 or margin_after > 0.01:
            status = "check(white)"
        if sim is not None and sim < 0.5:
            status = "check(diff)"
        if not DRY:
            save_png(out, local_path)
        rows.append(dict(code=code, origin=origin, status=status,
                         margin_before=r["margin"], tilt_before=r["tilt"],
                         white_after="%d/%d/%d/%d" % wb,
                         margin_after=round(margin_after, 4),
                         tilt_after=round(tilt_after, 2), passes=passes,
                         sim=("" if sim is None else round(sim, 3)),
                         size="%dx%d" % (out.shape[1], out.shape[0]),
                         note="broken" if broken else ("wave5" if wave5 else "defect")))

    keys = ["code", "origin", "status", "note", "margin_before", "tilt_before",
            "white_after", "margin_after", "tilt_after", "passes", "sim", "size"]
    with open(REPORT, "w", newline="", encoding="utf-8") as fh:
        wr = csv.DictWriter(fh, fieldnames=keys, extrasaction="ignore")
        wr.writeheader()
        for r in rows:
            wr.writerow(r)
    from collections import Counter
    print("processed", len(rows), Counter(r["status"] for r in rows))
    print(Counter(r.get("note") for r in rows))
    bad = [r for r in rows if r["status"] != "ok"]
    for r in bad[:30]:
        print("  ", r)


if __name__ == "__main__":
    main()
