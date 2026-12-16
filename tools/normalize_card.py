# -*- coding: utf-8 -*-
"""카드 이미지 테두리 정리 — 카드 실루엣에 딱 맞게(기울기 보정) 잘라 저장한다.

카드 바깥 흰 바탕(스캔 여백)과 살짝 기울어진 스캔을 한 번에 바로잡는다.
  실루엣(순백이 아닌 픽셀의 최대 덩어리) → 최소 회전 사각형 → 원근 변환으로
  300×419(세로) 또는 419×300(가로) PNG 로 다시 그린다.

사용:
  python3 tools/normalize_card.py in.png out.png [--size 300x419] [--dry]
"""
import os, sys
import numpy as np
import cv2
from PIL import Image

WHITE = 232          # 카드 바깥 바탕으로 볼 밝기 기준 (min 채널)


def load_rgb(path):
    im = Image.open(path)
    if im.mode == "RGBA":
        bg = Image.new("RGB", im.size, (255, 255, 255))
        bg.paste(im, mask=im.split()[3])
        im = bg
    else:
        im = im.convert("RGB")
    return np.array(im)


def silhouette_rect(rgb):
    h, w = rgb.shape[:2]
    mask = (rgb.min(axis=2) < WHITE).astype(np.uint8) * 255
    mask = cv2.morphologyEx(mask, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    mask = cv2.morphologyEx(mask, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    cnts, _ = cv2.findContours(mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    if not cnts:
        return None
    c = max(cnts, key=cv2.contourArea)
    if cv2.contourArea(c) < 0.15 * w * h:
        return None
    return cv2.minAreaRect(c), c


def order_pts(pts):
    s = pts.sum(axis=1)
    d = np.diff(pts, axis=1).ravel()
    return np.array([pts[np.argmin(s)], pts[np.argmin(d)],
                     pts[np.argmax(s)], pts[np.argmax(d)]], dtype=np.float32)


def normalize_array(rgb, target=None, pad_px=0.8, edge_mode=cv2.BORDER_REPLICATE, trim=True):
    """카드만 남기고 바로 세워 (out_w,out_h) 크기로 돌려준다.

    target=None 이면 실루엣 비율을 보고 300x419 / 419x300 을 고른다.
    자를 카드가 없으면 None.
    """
    r = silhouette_rect(rgb)
    if r is None:
        return None, None
    (cx, cy), (rw, rh), ang = r[0]
    if target is None:
        # 원본이 가로로 긴 그림이면 가로 카드로 본다
        target = (419, 300) if rgb.shape[1] > rgb.shape[0] else (300, 419)
    box = cv2.boxPoints(((cx, cy), (rw, rh), ang)).astype(np.float32)
    # 카드 경계선이 흰색으로 잘려 들어가지 않도록 살짝 바깥으로 넓힌다
    k = 1.0 + 2.0 * pad_px / max(rw, rh)
    box = (box - [cx, cy]) * k + [cx, cy]
    src = order_pts(box)
    out_w, out_h = target
    dst = np.array([[0, 0], [out_w - 1, 0], [out_w - 1, out_h - 1], [0, out_h - 1]], np.float32)
    M = cv2.getPerspectiveTransform(src, dst)
    out = cv2.warpPerspective(rgb, M, (out_w, out_h), flags=cv2.INTER_CUBIC,
                              borderMode=edge_mode)
    trimmed = (0, 0, 0, 0)
    if trim:
        # 사각형이 흰 여백을 조금 물었을 때 한 번 더 다듬는다
        out, trimmed = trim_solid_white(out)
        if trimmed != (0, 0, 0, 0):
            out = cv2.resize(out, (out_w, out_h), interpolation=cv2.INTER_LANCZOS4)
    return out, dict(rect=(float(cx), float(cy), float(rw), float(rh), float(ang)),
                     trimmed=trimmed)


def trim_solid_white(out, thr=240, max_frac=0.05):
    """테두리에 남은 순백 띠를 잘라낸다(사각형이 살짝 크게 잡혔을 때).
    잘라낸 뒤 크기는 그대로 두고 호출한 쪽에서 다시 맞춘다."""
    h, w = out.shape[:2]
    fw = (out.min(axis=2) >= thr)
    lim_y, lim_x = int(h * max_frac), int(w * max_frac)

    def run(fracs, lim):
        n = 0
        for v in fracs:
            if v > 0.97 and n < lim:
                n += 1
            else:
                break
        return n
    top = run([fw[y, :].mean() for y in range(h)], lim_y)
    bot = run([fw[h - 1 - y, :].mean() for y in range(h)], lim_y)
    left = run([fw[:, x].mean() for x in range(w)], lim_x)
    right = run([fw[:, w - 1 - x].mean() for x in range(w)], lim_x)
    if top + bot + left + right == 0:
        return out, (0, 0, 0, 0)
    out = out[top:h - bot, left:w - right]
    return out, (top, bot, left, right)


def metrics(out):
    """결과 이미지의 남은 기울기(도)와 여백 비율."""
    r = silhouette_rect(out)
    if r is None:
        return 0.0, 1.0
    (cx, cy), (rw, rh), ang = r[0]
    tilt = ang
    if rw > rh:
        tilt = ang - 90.0
        rw, rh = rh, rw
    while tilt > 45:
        tilt -= 90
    while tilt < -45:
        tilt += 90
    h, w = out.shape[:2]
    return float(tilt), 1.0 - (rw * rh) / (w * h)


def trim_light(out, thr=228, frac=0.88, max_frac=0.06):
    """테두리에 남은 밝은(흰색에 가까운) 띠를 잘라낸다 — 스캔 여백이 JPEG 로
    살짝 회색이 된 경우까지 포함한다."""
    h, w = out.shape[:2]
    m = (out.min(axis=2) >= thr)
    lim_y, lim_x = int(h * max_frac), int(w * max_frac)

    def run(fracs, lim):
        n = 0
        for v in fracs:
            if v > frac and n < lim:
                n += 1
            else:
                break
        return n
    top = run([m[y, :].mean() for y in range(h)], lim_y)
    bot = run([m[h - 1 - y, :].mean() for y in range(h)], lim_y)
    left = run([m[:, x].mean() for x in range(w)], lim_x)
    right = run([m[:, w - 1 - x].mean() for x in range(w)], lim_x)
    if top + bot + left + right == 0:
        return out, (0, 0, 0, 0)
    return out[top:h - bot, left:w - right], (top, bot, left, right)


def fix_image(rgb, target=None, iters=4, tol_tilt=0.15, tol_margin=0.008):
    """카드만 남기고 바로 세우기를 남은 오차가 사라질 때까지 반복한다."""
    out, info = normalize_array(rgb, target)
    if out is None:
        return None, None, 0
    n = 0
    for i in range(iters):
        tilt, margin = metrics(out)
        if abs(tilt) <= tol_tilt and margin <= tol_margin and max(white_border(out)) <= 1:
            break
        nxt, _ = normalize_array(out, target)
        if nxt is None:
            break
        out = nxt
        n += 1
    # 마지막으로 테두리에 남은 밝은 띠를 다듬는다
    trimmed, cuts = trim_light(out)
    if cuts != (0, 0, 0, 0) and target is not None:
        out = cv2.resize(trimmed, target, interpolation=cv2.INTER_LANCZOS4)
        n += 0.5
    return out, info, n


def white_border(out, thr=240):
    """결과 이미지의 4면 흰 띠 두께(px) — 0 이면 바탕이 남지 않았다."""
    fw = (out.min(axis=2) >= thr)
    h, w = fw.shape

    def band(fracs):
        n = 0
        for v in fracs:
            if v > 0.97:
                n += 1
            else:
                break
        return n
    return (band([fw[y, :].mean() for y in range(min(6, h))]),
            band([fw[h - 1 - y, :].mean() for y in range(min(6, h))]),
            band([fw[:, x].mean() for x in range(min(6, w))]),
            band([fw[:, w - 1 - x].mean() for x in range(min(6, w))]))


def save_png(arr, path, quantize=True):
    im = Image.fromarray(arr, "RGB")
    if quantize:
        im = im.quantize(colors=256, method=Image.MEDIANCUT)
    im.save(path, optimize=True)


if __name__ == "__main__":
    src = sys.argv[1]
    dst = sys.argv[2]
    target = None
    if "--size" in sys.argv:
        w, h = sys.argv[sys.argv.index("--size") + 1].split("x")
        target = (int(w), int(h))
    rgb = load_rgb(src)
    out, info = normalize_array(rgb, target)
    if out is None:
        print("no card silhouette in", src)
        sys.exit(1)
    print("rect", info["rect"], "->", out.shape[1], "x", out.shape[0], "white border", white_border(out))
    if "--dry" not in sys.argv:
        save_png(out, dst)
        print("saved", dst)
