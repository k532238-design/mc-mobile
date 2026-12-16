#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""v3.4 배포 묶음 — 분할 zip(각 95MB 이하) · 패치 zip · 전체본.

  python3 tools/pack_v34.py

레이아웃은 v3.3 과 같다: zip 안에서 `MarvelChampionsPC/` 폴더 하나를 만들고
그 아래에 프로젝트 트리를 넣는다(한 폴더에 모두 풀면 바로 빌드·실행).
"""
import os
import sys
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))   # work/MarvelChampionsPC
WORK = os.path.dirname(ROOT)
TOP = "MarvelChampionsPC"
OUT = WORK

SKIP_DIRS = {"build", "bin", "obj", "__pycache__", ".git", "preview_assets", "title_assets"}
SKIP_EXT = {".zip", ".rar", ".7z"}

WAVE34 = ("16", "17", "18", "19", "20", "21", "22", "23", "24")
WAVE5 = ("27", "28", "29", "30", "31")


def is_card_image(rel):
    return rel.replace(os.sep, "/").startswith("MarvelChampionsPC/Assets/Cards/")


def img_code(rel):
    name = os.path.basename(rel)
    code = name.split(".")[0]
    return code


def collect():
    files = []
    for base, dirs, names in os.walk(ROOT):
        dirs[:] = [d for d in dirs if d not in SKIP_DIRS]
        for n in names:
            p = os.path.join(base, n)
            rel = os.path.relpath(p, ROOT)
            if os.path.splitext(n)[1].lower() in SKIP_EXT:
                continue
            files.append(rel)
    return sorted(files)


def group(rel):
    norm = rel.replace(os.sep, "/")
    if is_card_image(rel):
        code = img_code(rel)
        if code[:2] in WAVE5:
            return "w5"
        if code[:2] in WAVE34:
            return "w34"
        return "core"
    return "code"


def write_zip(path, files, compress=zipfile.ZIP_DEFLATED):
    with zipfile.ZipFile(path, "w", compress) as z:
        for rel in files:
            z.write(os.path.join(ROOT, rel), TOP + "/" + rel.replace(os.sep, "/"))
    return os.path.getsize(path)


def mb(n):
    return n / (1024.0 * 1024.0)


def main():
    files = collect()
    groups = {"code": [], "core": [], "w34": [], "w5": []}
    for rel in files:
        groups[group(rel)].append(rel)

    part1 = groups["code"] + groups["core"]
    part2 = groups["w34"]
    part3 = groups["w5"]

    targets = [
        ("MarvelChampionsPC_v34_part1.zip", part1),
        ("MarvelChampionsPC_v34_part2_wave3to4_images.zip", part2),
        ("MarvelChampionsPC_v34_part3_wave5_images.zip", part3),
        ("MarvelChampionsPC_patch_wave5_final.zip", groups["code"]),
        ("MarvelChampionsPC.zip", files),
    ]
    for name, lst in targets:
        path = os.path.join(OUT, name)
        size = write_zip(path, lst)
        print(f"{name}: {len(lst)} files, {mb(size):.1f} MB")
        if name.startswith("MarvelChampionsPC_v34_part") and size > 95 * 1024 * 1024:
            print(f"  !! {name} 이 95MB 를 넘습니다 — 분할을 다시 나누세요.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
