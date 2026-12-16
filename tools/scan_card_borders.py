# -*- coding: utf-8 -*-
"""카드 PNG 전수 스캔 — 흰 바탕 여백 / 기울기 측정 (v2).

카드 실루엣(어두운 영역 = 순백이 아닌 픽셀의 최대 덩어리)의 최소 회전 사각형을
구해, 그 사각형 밖으로 잘려나갈 여백 비율과 기울기를 잰다. flood fill 을 쓰지 않아
카드 안쪽 흰 글상자로 새지 않는다.

사용: python3 tools/scan_card_borders.py [Assets/Cards] [out.csv]
"""
import os, sys, csv
import numpy as np
import cv2
from PIL import Image

SRC = sys.argv[1] if len(sys.argv) > 1 else os.path.join(
    os.path.dirname(os.path.abspath(__file__)), "..", "MarvelChampionsPC", "Assets", "Cards")
OUT = sys.argv[2] if len(sys.argv) > 2 else os.path.join(
    os.path.dirname(os.path.abspath(__file__)), "..", "build", "border_scan.csv")

WHITE = 232


def load_rgb(path):
    im = Image.open(path)
    if im.mode == "RGBA":
        bg = Image.new("RGB", im.size, (255, 255, 255))
        bg.paste(im, mask=im.split()[3])
        im = bg
    else:
        im = im.convert("RGB")
    return np.array(im)


def card_rect(rgb):
    """카드 실루엣의 최소 회전 사각형 (center, (w,h), angle_deg) 또는 None."""
    h, w = rgb.shape[:2]
    mask = (rgb.min(axis=2) < WHITE).astype(np.uint8) * 255
    mask = cv2.morphologyEx(mask, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    mask = cv2.morphologyEx(mask, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    cnts, _ = cv2.findContours(mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    if not cnts:
        return None
    c = max(cnts, key=cv2.contourArea)
    if cv2.contourArea(c) < 0.2 * w * h:
        return None
    return cv2.minAreaRect(c), float(cv2.contourArea(c)) / (w * h)


def analyse(path):
    rgb = load_rgb(path)
    h, w = rgb.shape[:2]
    res = dict(code=os.path.basename(path)[:-4], w=w, h=h, margin=0.0, tilt=0.0,
               rect_w=w, rect_h=h, fill=1.0, band_top=0, band_bottom=0,
               band_left=0, band_right=0)
    r = card_rect(rgb)
    if r is None:
        res["fill"] = 0.0
    else:
        rect, fill = r
        (cx, cy), (rw, rh), ang = rect
        tilt = ang
        if rw > rh:                      # 가로로 누운 사각형 → 세로 기준으로 정규화
            tilt = ang - 90.0
            rw, rh = rh, rw
        while tilt > 45:
            tilt -= 90
        while tilt < -45:
            tilt += 90
        res.update(margin=round(1.0 - (rw * rh) / (w * h), 5),
                   tilt=round(float(tilt), 2), rect_w=round(float(rw), 1),
                   rect_h=round(float(rh), 1), fill=round(fill, 4))

    fw = (rgb.min(axis=2) >= WHITE)

    def band(fracs):
        n = 0
        for v in fracs:
            if v > 0.97:
                n += 1
            else:
                break
        return n
    res["band_top"] = band([fw[y, :].mean() for y in range(min(10, h))])
    res["band_bottom"] = band([fw[h - 1 - y, :].mean() for y in range(min(10, h))])
    res["band_left"] = band([fw[:, x].mean() for x in range(min(10, w))])
    res["band_right"] = band([fw[:, w - 1 - x].mean() for x in range(min(10, w))])
    return res


def main():
    rows = []
    files = sorted(f for f in os.listdir(SRC) if f.lower().endswith(".png"))
    for i, f in enumerate(files):
        try:
            r = analyse(os.path.join(SRC, f))
        except Exception as e:
            r = dict(code=f[:-4], w=0, h=0, margin=-1, tilt=0, rect_w=0, rect_h=0,
                     fill=0, band_top=0, band_bottom=0, band_left=0, band_right=0,
                     err=str(e)[:60])
        rows.append(r)
        if (i + 1) % 400 == 0:
            print("scanned", i + 1, flush=True)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    keys = ["code", "w", "h", "margin", "tilt", "rect_w", "rect_h", "fill",
            "band_top", "band_bottom", "band_left", "band_right"]
    with open(OUT, "w", newline="", encoding="utf-8") as fh:
        wr = csv.DictWriter(fh, fieldnames=keys, extrasaction="ignore")
        wr.writeheader()
        for r in rows:
            wr.writerow(r)
    print("wrote", OUT, len(rows))


if __name__ == "__main__":
    main()
