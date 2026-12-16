#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""v3.8.4 — 패치 zip (바뀐 파일만).

  python3 tools/pack_v384.py

v3.8.3 위에 덮어쓰는 패치다. zip 안 경로는 기존 패치와 같은 `MarvelChampionsPC/...`.
이미지·사운드·데이터 변경은 없다.
"""
import os
import sys
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))   # work/MarvelChampionsPC
WORK = os.path.dirname(ROOT)
TOP = "MarvelChampionsPC"
OUT = os.path.join(WORK, "MarvelChampionsPC_patch_v384.zip")

FILES = [
    # 엔진 — 수렁 2인 순환 배분
    "MarvelChampionsPC.Engine/VillainPhase.cs",               # HazardTotal · DealEncounterCards · EncounterCardsForPlayer
    "MarvelChampionsPC.Engine/Players.cs",                    # LivingPlayersFromFirst · AsEncounterEffect
    # 엔진 — 위기 출처 구분
    "MarvelChampionsPC.Engine/V194.cs",                       # ThreatRemovalSource.Encounter
    "MarvelChampionsPC.Engine/Game.cs",                       # RemoveThreat 위기 차단 · 음모 선택
    "MarvelChampionsPC.Engine/Encounter.cs",                  # ResolveEncounter 조우 효과 범위
    "MarvelChampionsPC.Engine/Cards/CardSystem.cs",           # Dispatch 조우 효과 범위
    "MarvelChampionsPC.Engine/Cards/CardRuntime.cs",          # RemoveThreat via 오버로드
    "MarvelChampionsPC.Engine/V192.cs",                       # V192RemoveDivided 음모 선택
    "MarvelChampionsPC.Engine/SmScenarios.cs",                # SmRemoveMainThreat 위기 확인
    "MarvelChampionsPC.Engine/MtsScenarios.cs",               # TdRemoveThreat 위기 확인
    "MarvelChampionsPC.Engine/GmwScenarios.cs",               # 컬렉터 = 조우 출처
    "MarvelChampionsPC.Engine/Sm.cs",                         # 빌런 격파 반응 = 조우 출처
    "MarvelChampionsPC.Engine/Mts.cs",                        # 경의(21052) = 조우 출처
    # UI
    "MarvelChampionsPC/Ui/RichText.cs",                       # 수렁·위기 툴팁
    "MarvelChampionsPC/Ui/MainWindow.cs",                     # 규칙 창 키워드 줄
    # 테스트
    "MarvelChampionsPC.Engine.Tests/V384Tests.cs",            # 새 파일
    "MarvelChampionsPC.Engine.Tests/DuoBaseRuleTests.cs",     # T34 원작 규칙 교체
    "MarvelChampionsPC.Engine.Tests/Program.cs",              # V384Patch 등록
    # 검사 스크립트 · 문서
    "verify_ui_v383.py",
    "verify_ui_v384.py",                                      # 새 파일
    "CARD_RULES.md",
    "AUDIT.md",
    "DUO_SPEC.md",
    "TODO.md",
    "v3.8.4_변경파일.txt",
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
