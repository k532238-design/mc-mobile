#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""v3.6 — 패치 배포 묶음 (코드+데이터+문서 / 새 이미지 따로).

  python3 tools/pack_v36.py

이번 패치는 **이미지 9장이 추가**된다. 그래서 배포는 두 가지다.
  · `work/MarvelChampionsPC_patch_v36.zip`        — v3.4 + v3.5 위에 덮어쓰는 코드+데이터+문서 패치(**이미지 없음**)
  · `work/MarvelChampionsPC_v36_added_images.zip` — 이번에 추가된 매드 타이탄 뒷면 9장만

기준선은 v3.5 전체본(`work/MarvelChampionsPC.zip`)이다. 그 zip 과 지금 소스를 파일 해시로
비교해 바뀐 것만 담는다(깃이 없는 환경이라 zip 을 기준선으로 쓴다).
zip 안의 경로는 v3.5 와 같다 — `MarvelChampionsPC/...`.
"""
import hashlib
import os
import sys
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))   # work/MarvelChampionsPC
WORK = os.path.dirname(ROOT)
TOP = "MarvelChampionsPC"
BASE_ZIP = os.path.join(WORK, "MarvelChampionsPC.zip")   # v3.5 전체본

# v3.6 에서 실제로 추가된 이미지 9장 (매드 타이탄 뒷면 실물 스캔)
ADDED_IMAGES = [
    "MarvelChampionsPC/Assets/Cards/21136b.png",   # 헬라 (A2) 부상 면
    "MarvelChampionsPC/Assets/Cards/21137b.png",   # 헬라 (B2) 부상 면
    "MarvelChampionsPC/Assets/Cards/21139b.png",   # 오딘 (왕)
    "MarvelChampionsPC/Assets/Cards/21180b.png",   # 코스모
    "MarvelChampionsPC/Assets/Cards/21182b.png",   # 블랙 스완
    "MarvelChampionsPC/Assets/Cards/21184b.png",   # 방어 프로토콜
    "MarvelChampionsPC/Assets/Cards/21186b.png",   # 오딘의 갑옷 탈환
    "MarvelChampionsPC/Assets/Cards/21187b.png",   # 노른 스톤 (뒷면 형태)
    "MarvelChampionsPC/Assets/Cards/21189b.png",   # 요르문간드
]

SKIP_DIRS = {"build", "bin", "obj", "__pycache__", ".git", "preview_assets", "title_assets"}
SKIP_EXT = {".zip", ".rar", ".7z"}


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


def zip_name(rel):
    # zip 안 경로는 v3.5 전체본과 같은 모양이다 — 'MarvelChampionsPC/' + 프로젝트 기준 상대 경로.
    # (카드 이미지는 'MarvelChampionsPC/MarvelChampionsPC/Assets/Cards/…' 로 들어간다.
    #  앱 프로젝트 폴더 이름이 MarvelChampionsPC 라서 겹쳐 보이는 것이 정상이다.)
    return TOP + "/" + rel.replace(os.sep, "/")


def write_zip(path, files):
    with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as z:
        for rel in files:
            z.write(os.path.join(ROOT, rel), zip_name(rel))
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

    # 패치에는 코드+데이터+문서만(이미지 없음).
    patch = [r for r in changed + added if not is_image(r)]
    patch.sort()

    patch_path = os.path.join(WORK, "MarvelChampionsPC_patch_v36.zip")
    size = write_zip(patch_path, patch)
    print("패치: %s — %d files, %.1f KB" % (patch_path, len(patch), size / 1024.0))
    for r in patch:
        print("  " + ("A " if r in added else "M ") + r)

    missing = [p for p in ADDED_IMAGES if not os.path.exists(os.path.join(ROOT, p))]
    if missing:
        print("!! 추가 이미지가 없습니다: " + ", ".join(missing))
        return 1
    img_path = os.path.join(WORK, "MarvelChampionsPC_v36_added_images.zip")
    img_size = write_zip(img_path, list(ADDED_IMAGES))
    print("추가 이미지: %s — %d files, %.1f KB" % (img_path, len(ADDED_IMAGES), img_size / 1024.0))
    for p in ADDED_IMAGES:
        print("  + " + p)

    if size > 100 * 1024 * 1024:
        print("!! 패치가 100MB 를 넘습니다.")
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
