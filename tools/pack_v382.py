#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""v3.8.2 — 패치 zip (바뀐 파일만).

  python3 tools/pack_v382.py

v3.8.1 위에 덮어쓰는 패치다. zip 안 경로는 기존 패치와 같은 `MarvelChampionsPC/...`.
이미지·사운드 변경은 없다.
"""
import os
import sys
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))   # work/MarvelChampionsPC
WORK = os.path.dirname(ROOT)
TOP = "MarvelChampionsPC"
OUT = os.path.join(WORK, "MarvelChampionsPC_patch_v382.zip")

FILES = [
    # 엔진
    "MarvelChampionsPC.Engine/Core.cs",                       # OwnerOfPrefix 11~15 · CardDef.Amplify
    "MarvelChampionsPC.Engine/VillainPhase.cs",               # 증폭 → 부스트 아이콘 +N
    "MarvelChampionsPC.Engine/Data/cards.json",               # 아이콘 4종 105건
    # UI
    "MarvelChampionsPC/Ui/CardView.cs",                       # d.Amplify > 0 → 증폭 심볼
    "MarvelChampionsPC/Ui/RichText.cs",                       # 증폭 설명(부스트 아이콘 규칙)
    # 테스트
    "MarvelChampionsPC.Engine.Tests/V382Tests.cs",            # 새 파일
    "MarvelChampionsPC.Engine.Tests/Program.cs",              # V382Patch 등록
    # 도구 · 감사
    "tools/audit_card_rules.py",                              # R013 인쇄 아이콘 대조
    "tools/scheme_icons_reference.json",                      # 새 파일 — 기준표
    "tools/fix_v382_data.py",                                 # 새 파일 — 데이터/기준표 생성
    # 검사 스크립트 · 문서
    "verify_ui_v382.py",                                      # 새 파일
    "CARD_RULES.md",
    "AUDIT.md",
    "TODO.md",
    "v3.8.2_변경파일.txt",
]


def main():
    missing = [f for f in FILES if not os.path.exists(os.path.join(ROOT, f))]
    if missing:
        print("!! 없는 파일: " + ", ".join(missing))
        return 1
    with zipfile.ZipFile(OUT, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for rel in FILES:
            z.write(os.path.join(ROOT, rel), TOP + "/" + rel.replace(os.sep, "/"))
    size = os.path.getsize(OUT)
    print("패치: %s — %d files, %.1f KB" % (OUT, len(FILES), size / 1024.0))
    for rel in FILES:
        print("  " + rel)
    if size > 100 * 1024 * 1024:
        print("!! 패치가 100MB 를 넘습니다.")
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
