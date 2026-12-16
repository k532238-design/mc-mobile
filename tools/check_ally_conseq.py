#!/usr/bin/env python3
"""동료 결과 피해 별 개수 전수 대조.

실물 카드 이미지(300x419)의 THW·ATK 배지 아래 별(☆) 개수를 세어
cards.json의 atkConseq/thwConseq(없으면 기본값 1)와 비교한다.
별은 검은 사다리꼴 안의 흰 윤곽이라, 밝은 픽셀 연결 요소 중
별 크기(가로·세로 6~16px)인 것만 센다. 2026-12-14 전수 대조에서
370장 중 47장 불일치를 찾았고, 불일치 전부를 확대 이미지로 눈 확인했다.

사용법: python3 tools/check_ally_conseq.py [이미지 폴더]
기본 이미지 폴더: ~/workspace/madak-images/MarvelChampionsPC/Assets/Cards
"""
import json
import os
import sys

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CARDS = os.path.join(ROOT, "MarvelChampionsPC.Engine", "Data", "cards.json")
DEFAULT_IMAGES = os.path.expanduser(
    "~/workspace/madak-images/MarvelChampionsPC/Assets/Cards")


def star_count(im, y0, y1):
    px = im.load()
    pts = {(x, y) for x in range(2, 56) for y in range(y0, y1)
           if min(px[x, y]) > 165}
    stars = 0
    while pts:
        seed = pts.pop()
        stack, comp = [seed], [seed]
        while stack:
            x, y = stack.pop()
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    q = (x + dx, y + dy)
                    if q in pts:
                        pts.remove(q)
                        stack.append(q)
                        comp.append(q)
        xs = [a for a, _ in comp]
        ys = [b for _, b in comp]
        if 8 <= len(comp) <= 80 and 6 <= max(xs) - min(xs) <= 16 \
                and 6 <= max(ys) - min(ys) <= 16:
            stars += 1
    return stars


def main():
    images = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_IMAGES
    cards = json.load(open(CARDS, encoding="utf-8"))["cards"]
    bad = []
    total = 0
    for code, v in cards.items():
        if v.get("type") != "Ally":
            continue
        total += 1
        path = os.path.join(images, code + ".png")
        if not os.path.exists(path):
            bad.append((code, v["ko"], "이미지 없음", ""))
            continue
        im = Image.open(path).convert("RGB")
        atk = star_count(im, 217, 238)
        thw = star_count(im, 131, 152)
        exp = (v.get("atkConseq", 1), v.get("thwConseq", 1))
        if (atk, thw) != exp:
            bad.append((code, v["ko"], exp, (atk, thw)))
    print(f"동료 {total}장 대조, 불일치 {len(bad)}장")
    for row in bad:
        print(row)
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
