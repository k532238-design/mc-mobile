#!/usr/bin/env python3
"""v3.0 (Wave 4 2/3) 패치 zip — 매드 타이탄의 그림자 박스·캠페인 변경 파일만.

사용: python3 tools/pack_v30.py
결과: /workspace/work/MarvelChampionsPC_patch_wave4_mts.zip
"""
import os
import time
import zipfile

WORK = '/workspace/work'
ROOT = os.path.join(WORK, 'MarvelChampionsPC')
NOW = time.localtime()[:6]

PATCH = [
    'README.md',
    'TODO.md',
    'CARD_RULES.md',
    'CARD_SYSTEM.md',
    'v3.0_변경파일.txt',
    # 엔진
    'MarvelChampionsPC.Engine/Core.cs',
    'MarvelChampionsPC.Engine/Players.cs',
    'MarvelChampionsPC.Engine/Game.cs',
    'MarvelChampionsPC.Engine/VillainPhase.cs',
    'MarvelChampionsPC.Engine/PlayerActions.cs',
    'MarvelChampionsPC.Engine/Encounter.cs',
    'MarvelChampionsPC.Engine/Reactions.cs',
    'MarvelChampionsPC.Engine/Wave1B.cs',
    'MarvelChampionsPC.Engine/Wave2.cs',
    'MarvelChampionsPC.Engine/Duo.cs',
    'MarvelChampionsPC.Engine/Progress.cs',
    'MarvelChampionsPC.Engine/Mts.cs',
    'MarvelChampionsPC.Engine/MtsScenarios.cs',
    'MarvelChampionsPC.Engine/MtsCampaign.cs',
    'MarvelChampionsPC.Engine/Cards/CardLookupTables.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave4MtsPlayerHandlers.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave4MtsEncounterHandlers.cs',
    'MarvelChampionsPC.Engine/Cards/Handlers/Wave4MtsNemesisHandlers.cs',
    'MarvelChampionsPC.Engine/Data/cards.json',
    'MarvelChampionsPC.Engine/Data/card_effects.json',
    # 테스트
    'MarvelChampionsPC.Engine.Tests/Program.cs',
    'MarvelChampionsPC.Engine.Tests/V30MtsTests.cs',
    # UI
    'MarvelChampionsPC/Ui/CardView.cs',
    'MarvelChampionsPC/Ui/MainWindow.cs',
]


def write(zf, arcname, path):
    info = zipfile.ZipInfo(arcname, date_time=NOW)
    info.compress_type = zipfile.ZIP_DEFLATED
    with open(path, 'rb') as f:
        zf.writestr(info, f.read())


def main():
    out = os.path.join(WORK, 'MarvelChampionsPC_patch_wave4_mts.zip')
    missing = [r for r in PATCH if not os.path.exists(os.path.join(ROOT, r))]
    if missing:
        raise SystemExit('없는 파일: ' + ', '.join(missing))
    with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as zf:
        for rel in PATCH:
            write(zf, 'MarvelChampionsPC/' + rel, os.path.join(ROOT, rel.replace('/', os.sep)))
    print(out, os.path.getsize(out), 'bytes', len(PATCH), 'files')


if __name__ == '__main__':
    main()
