#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""v3.9 (Wave 6-1) — 코드+데이터 패치 zip · 신규 이미지 zip.

  python3 tools/pack_v39_w6_1.py

두 zip 을 나눠 만든다(오상 님 2번 원칙).
  1) MarvelChampionsPC_patch_v39_w6_1.zip  — 바뀐 코드·데이터만 (`MarvelChampionsPC/...`)
  2) MarvelChampionsPC_v39_w6_1_images.zip — 이번에 새로 받은 카드 이미지 62장만
                                            (`MarvelChampionsPC/MarvelChampionsPC/Assets/Cards/...`)
v3.8.4 위에 그대로 덮어쓰면 된다.
"""
import os
import sys
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))   # work/MarvelChampionsPC
WORK = os.path.dirname(ROOT)
TOP = "MarvelChampionsPC"
PATCH = os.path.join(WORK, "MarvelChampionsPC_patch_v39_w6_1.zip")
IMAGES = os.path.join(WORK, "MarvelChampionsPC_v39_w6_1_images.zip")

FILES = [
    # ── 엔진: 웨이브 6 본체
    "MarvelChampionsPC.Engine/Wave6.cs",                              # 새 파일 — 질량 형태·강인함 2장·폼 반응
    "MarvelChampionsPC.Engine/Wave6Cards.cs",                         # 새 파일 — 난입 목록·의무·부착·결제 훅
    "MarvelChampionsPC.Engine/Cards/Handlers/Wave6ColossusHandlers.cs",
    "MarvelChampionsPC.Engine/Cards/Handlers/Wave6ShadowcatHandlers.cs",
    "MarvelChampionsPC.Engine/Cards/Handlers/Wave6ProtectionHandlers.cs",
    "MarvelChampionsPC.Engine/Cards/Handlers/Wave6AggressionHandlers.cs",
    "MarvelChampionsPC.Engine/Cards/Handlers/Wave6BasicHandlers.cs",
    # ── 엔진: 기존 파일 연결
    "MarvelChampionsPC.Engine/Core.cs",                               # OwnerOfPrefix 32→mut_gen · HeroDeckOfCard
    "MarvelChampionsPC.Engine/Players.cs",                             # W6PhaseControlUsed
    "MarvelChampionsPC.Engine/Game.cs",                                # 강인함 최대 장수 · 동료 체력 · 경호 무시 · 특성 한글명
    "MarvelChampionsPC.Engine/Wave2.cs",                               # 관통은 강인함 전부 · StripAllTough
    "MarvelChampionsPC.Engine/V35.cs",                                 # 강인함 버림 훅
    "MarvelChampionsPC.Engine/Wave5Final.cs",                          # 게이트키퍼 체력 보정
    "MarvelChampionsPC.Engine/PlayerActions.cs",                       # 공격·저지 난입 훅 · 히어로 행동 목록 · 비용 감소
    "MarvelChampionsPC.Engine/Reactions.cs",                           # 공격 난입 목록에 웨이브 6
    "MarvelChampionsPC.Engine/VillainPhase.cs",                        # 유체화 방어 · 아머 업 · ★부스트 관통
    "MarvelChampionsPC.Engine/Wave1B.cs",                              # 형태 전환 반응 연결
    "MarvelChampionsPC.Engine/Encounter.cs",                           # 의무 연결
    "MarvelChampionsPC.Engine/Progress.cs",                            # 동봉 영웅 해금
    "MarvelChampionsPC.Engine/Sm.cs",                                  # 게이트키퍼 순찰
    "MarvelChampionsPC.Engine/Cards/CardLookupTables.cs",              # 특성 제한(엑스맨)
    "MarvelChampionsPC.Engine/Data/cards.json",                        # 카드 62장 · 기본 덱 2개
    # ── UI
    "MarvelChampionsPC/Ui/MainWindow.cs",                              # 질량 형태 1면 표시 · 양면 마우스오버 · 위상 제어 버튼 · 배지
    # ── 테스트
    "MarvelChampionsPC.Engine.Tests/V39Wave6Tests.cs",                 # 새 파일
    "MarvelChampionsPC.Engine.Tests/Program.cs",
    "MarvelChampionsPC.Engine.Tests/V382Tests.cs",
    "MarvelChampionsPC.Engine.Tests/V192Tests.cs",
    "MarvelChampionsPC.Engine.Tests/V193Tests.cs",
    "MarvelChampionsPC.Engine.Tests/V194Tests.cs",
    "MarvelChampionsPC.Engine.Tests/V197Tests.cs",
    "MarvelChampionsPC.Engine.Tests/V29Wave4Tests.cs",
    "MarvelChampionsPC.Engine.Tests/V32Wave5Tests.cs",
    "MarvelChampionsPC.Engine.Tests/DuoCardTests.cs",
    "MarvelChampionsPC.Engine.Tests/DuoSmoke.cs",              # 콜로서스·섀도우캣 2인 스모크 4런 추가
    # ── 검사 스크립트 · 도구
    "verify_ui_v39.py",
    "tools/gen_wave6.py",
    "tools/ko_wave6.py",
    "tools/fetch_wave6_images.py",
    "tools/scheme_icons_reference.json",
    # ── 기록
    "TODO.md",
    "v3.9_변경파일.txt",
]


def image_codes():
    dest = os.path.join(ROOT, "MarvelChampionsPC", "Assets", "Cards")
    codes = sorted(f[:-4] for f in os.listdir(dest) if f.startswith("32") and f.endswith(".png"))
    return codes


def main():
    missing = [f for f in FILES if not os.path.exists(os.path.join(ROOT, f))]
    if missing:
        print("!! 없는 파일: " + ", ".join(missing))
        return 1
    with zipfile.ZipFile(PATCH, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for rel in FILES:
            z.write(os.path.join(ROOT, rel), TOP + "/" + rel.replace(os.sep, "/"))
    psize = os.path.getsize(PATCH)
    print("패치: %s — %d files, %.1f KB" % (PATCH, len(FILES), psize / 1024.0))
    print("  (카드 데이터 cards.json 포함 — 이미지 없음)")

    codes = image_codes()
    if len(codes) != 62:
        print("!! 새 이미지가 62장이 아닙니다: %d" % len(codes))
        return 1
    with zipfile.ZipFile(IMAGES, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for code in codes:
            rel = "MarvelChampionsPC/Assets/Cards/" + code + ".png"
            z.write(os.path.join(ROOT, "MarvelChampionsPC", "Assets", "Cards", code + ".png"),
                    TOP + "/MarvelChampionsPC/Assets/Cards/" + code + ".png")
    isize = os.path.getsize(IMAGES)
    print("이미지: %s — %d files, %.1f KB" % (IMAGES, len(codes), isize / 1024.0))
    print("  " + ", ".join(codes))
    for size in (psize, isize):
        if size > 100 * 1024 * 1024:
            print("!! 100MB 초과")
            return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
