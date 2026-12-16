# -*- coding: utf-8 -*-
"""v3.16.11 통합 패치 패키징 — v3.16.8 위에 덮어쓰면 v3.16.11 이 된다.

v3.16.10 패치 zip(30개 목록) + v3.16.11 수정·추가 파일을 최신 디스크 기준으로 합친다.
"""
import os, zipfile

ROOT = '/workspace/work/MarvelChampionsPC'
OUT = '/workspace/work/MarvelChampionsPC_patch_v316_11_wave8_2_to_4.zip'
PREV = '/workspace/work/MarvelChampionsPC_patch_v316_10_wave8_2_3.zip'

# v3.16.10 목록(그 zip 그대로) + v3.16.11 신규·수정
FILES = [
    # ── v3.16.9 / v3.16.10 에서 이미 패치에 들어 있던 파일
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Wave82.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Wave82Cards.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Core.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Players.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Progress.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Duo.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Game.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/PlayerActions.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/VillainPhase.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Encounter.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Reactions.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Cards/CardLookupTables.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Cards/LimitTracker.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Cards/Handlers/Wave82Handlers.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Cards/Handlers/Wave81Handlers.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Data/cards.json',
    'MarvelChampionsPC/MarvelChampionsPC.Engine.Tests/V3169Wave82Tests.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine.Tests/Program.cs',
    'MarvelChampionsPC/MarvelChampionsPC/Ui/Menu.cs',
    'MarvelChampionsPC/MarvelChampionsPC/Ui/MainWindow.cs',
    'MarvelChampionsPC/tools/wave82_data.py',
    'v3.16.9_변경파일.txt',
    'TODO.md',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Wave83.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Wave83Cards.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Wave83Campaign.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Cards/Handlers/Wave83Handlers.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine.Tests/V31610Wave83Tests.cs',
    'MarvelChampionsPC/tools/wave83_data.py',
    'v3.16.10_변경파일.txt',
    # ── v3.16.11 신규
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Wave84.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Wave84Cards.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Cards/Handlers/Wave84Handlers.cs',
    'MarvelChampionsPC/tools/wave84_data.py',
    'MarvelChampionsPC/tools/pack_v31611.py',
    # ── v3.16.11 수정
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Wave2.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Wave71.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/V193.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/V311.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Wave72Campaign.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/GmwCampaign.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/MtsCampaign.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/SmCampaign.cs',
    'MarvelChampionsPC/MarvelChampionsPC.Engine/Wave6Campaign.cs',
    'v3.16.11_변경파일.txt',
]


def disk_path(entry):
    if entry.startswith('MarvelChampionsPC/'):
        return os.path.join(ROOT, entry[len('MarvelChampionsPC/'):])
    return os.path.join(ROOT, entry)


def main():
    missing = [e for e in FILES if not os.path.isfile(disk_path(e))]
    if missing:
        raise SystemExit('없는 파일: ' + repr(missing))
    seen = set()
    with zipfile.ZipFile(OUT, 'w', zipfile.ZIP_DEFLATED) as z:
        for entry in FILES:
            if entry in seen:
                continue
            seen.add(entry)
            z.write(disk_path(entry), entry)
    with zipfile.ZipFile(OUT) as z:
        bad = z.testzip()
        print('zip:', OUT)
        print('files:', len(z.infolist()), 'size:', os.path.getsize(OUT))
        print('testzip:', bad)
        prev = set(zipfile.ZipFile(PREV).namelist()) if os.path.exists(PREV) else set()
        print('prev covered:', len(prev & seen), '/', len(prev))


if __name__ == '__main__':
    main()
