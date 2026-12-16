#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""v3.5 — 원작 룰 보완 패치 배포 묶음.

  python3 tools/pack_v35.py

이번 패치는 **이미지 추가가 없다.** 그래서 배포는 두 가지다.
  · `work/MarvelChampionsPC_patch_v35.zip` — v3.4 위에 덮어쓰는 코드+데이터+문서 패치(변경분만)
  · `work/MarvelChampionsPC.zip`            — v3.5 전체본(이미지 포함, 참고용)

변경분은 v3.4 코드 패치 zip(`work/MarvelChampionsPC_patch_wave5_final.zip`)의 파일 해시와
지금 소스를 비교해 정한다(깃이 없는 환경이라 zip 을 기준선으로 쓴다).
zip 안의 경로는 v3.4 와 같다 — `MarvelChampionsPC/...`.
"""
import hashlib
import os
import sys
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))   # work/MarvelChampionsPC
WORK = os.path.dirname(ROOT)
TOP = "MarvelChampionsPC"
BASE_ZIP = os.path.join(WORK, "MarvelChampionsPC_patch_wave5_final.zip")

SKIP_DIRS = {"build", "bin", "obj", "__pycache__", ".git", "preview_assets", "title_assets"}
SKIP_EXT = {".zip", ".rar", ".7z"}
DOC_EXT = {".md", ".txt", ".py", ".sh", ".json", ".csproj", ".sln"}


def is_image(rel):
    return rel.replace(os.sep, "/").startswith("MarvelChampionsPC/Assets/")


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


def md5_bytes(b):
    return hashlib.md5(b).hexdigest()


def md5_file(p):
    with open(p, "rb") as f:
        return md5_bytes(f.read())


def write_zip(path, files, compress=zipfile.ZIP_DEFLATED):
    with zipfile.ZipFile(path, "w", compress) as z:
        for rel in files:
            z.write(os.path.join(ROOT, rel), TOP + "/" + rel.replace(os.sep, "/"))
    return os.path.getsize(path)


def main():
    if not os.path.exists(BASE_ZIP):
        print("기준선 zip 이 없습니다: " + BASE_ZIP)
        return 1
    z = zipfile.ZipFile(BASE_ZIP)
    base = {}
    for n in z.namelist():
        if n.endswith("/"):
            continue
        base[n] = md5_bytes(z.read(n))

    files = collect()
    changed, added = [], []
    for rel in files:
        key = TOP + "/" + rel.replace(os.sep, "/")
        h = md5_file(os.path.join(ROOT, rel))
        if key not in base:
            added.append(rel)
        elif base[key] != h:
            changed.append(rel)

    # 패치에는 코드+데이터+문서만(이미지 없음). 이미지는 v3.4 분할 zip 그대로 쓴다.
    patch = [r for r in changed + added if not is_image(r)]
    patch.sort()

    patch_path = os.path.join(WORK, "MarvelChampionsPC_patch_v35.zip")
    size = write_zip(patch_path, patch)
    print("패치: %s — %d files, %.1f KB" % (patch_path, len(patch), size / 1024.0))
    for r in patch:
        print("  " + ("A " if r in added else "M ") + r)

    full_path = os.path.join(WORK, "MarvelChampionsPC.zip")
    full_size = write_zip(full_path, files)
    print("전체본: %s — %d files, %.1f MB" % (full_path, len(files), full_size / (1024.0 * 1024.0)))
    if size > 100 * 1024 * 1024:
        print("!! 패치가 100MB 를 넘습니다.")
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
