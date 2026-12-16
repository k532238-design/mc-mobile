# -*- coding: utf-8 -*-
"""Wave 11 — Hall of Heroes 스포일러 갤러리(e1~e21 / 1~18) 이미지를 카드 코드에 배정.

  · build/wave11_ee_map.json (카드 코드 → build/wave11_ee/<파일>) 을 읽어
    아직 이미지가 없는 코드에만 규격화(가로 419x300 / 세로 300x419, 256색 MEDIANCUT) 저장.
  · 파일명이 카드 코드가 아니라(E1·E2·…, 1·2·…) 이미지 안의 카드 제목을 직접 확인해 매핑했다.
    근거: build/wave11_ee_map.md 참고.
"""
import json
import os

from PIL import Image

ROOT = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.normpath(os.path.join(ROOT, ".."))
DEST = os.path.join(BASE, "MarvelChampionsPC", "Assets", "Cards")
EE = os.path.join(BASE, "build", "wave11_ee")
MAP = json.load(open(os.path.join(BASE, "build", "wave11_ee_map.json"), encoding="utf-8"))


def find(stem):
    for ext in (".png", ".jpg"):
        p = os.path.join(EE, stem + ext)
        if os.path.exists(p):
            return p
    return None


def main():
    done, skip = [], []
    for code, stem in sorted(MAP.items()):
        out = os.path.join(DEST, code + ".png")
        if os.path.exists(out):
            skip.append(code)
            continue
        src = find(stem)
        if not src:
            print("소스 없음", code, stem)
            continue
        im = Image.open(src).convert("RGB")
        target = (419, 300) if im.size[0] > im.size[1] else (300, 419)
        if im.size != target:
            im = im.resize(target, Image.LANCZOS)
        im.info = {}
        im.quantize(colors=256, method=Image.MEDIANCUT).save(out, optimize=True)
        done.append((code, stem, im.size))
    print("저장 %d · 이미 있음 %d" % (len(done), len(skip)))
    for d in done:
        print("  ", d)


if __name__ == "__main__":
    main()
