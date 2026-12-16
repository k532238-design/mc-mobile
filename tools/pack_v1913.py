#!/usr/bin/env python3
"""v1.9.13 배포 zip 생성 — 패치본(변경 파일만) + 전체본.

사용: python3 tools/pack_v1913.py
결과: /workspace/work/MarvelChampionsPC_patch_v1913.zip
      /workspace/work/MarvelChampionsPC.zip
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
    'v1.9.13_변경파일.txt',
    'verify_ui_v1913.py',
    'MarvelChampionsPC/MarvelChampionsPC.csproj',
    'MarvelChampionsPC/Ui/CardHover.cs',
    'MarvelChampionsPC/Ui/MainWindow.cs',
    'MarvelChampionsPC/Ui/Menu.cs',
    'MarvelChampionsPC/Ui/DeckBuilder.cs',
    'MarvelChampionsPC.Engine/Encounter.cs',
    'MarvelChampionsPC.Engine/Wave2.cs',
    'MarvelChampionsPC.Engine/Progress.cs',
    'MarvelChampionsPC.Engine.Tests/Program.cs',
    'MarvelChampionsPC.Engine.Tests/V1913Tests.cs',
]


def write(zf, arcname, path, basedir=ROOT):
    info = zipfile.ZipInfo(arcname, date_time=NOW)
    info.compress_type = zipfile.ZIP_DEFLATED
    with open(path, 'rb') as f:
        zf.writestr(info, f.read())


def pack_patch():
    out = os.path.join(WORK, 'MarvelChampionsPC_patch_v1913.zip')
    with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as zf:
        for rel in PATCH:
            write(zf, rel, os.path.join(ROOT, rel.replace('/', os.sep)))
    return out


EXCLUDE_DIRS = {'preview_assets', 'title_assets', 'tools', 'build', '__pycache__', 'bin', 'obj', '.vs'}
EXCLUDE_FILE_SUFFIX = ('.zip', '.user', '.suo')


def pack_full():
    out = os.path.join(WORK, 'MarvelChampionsPC.zip')
    count = 0
    with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as zf:
        for dirpath, dirnames, filenames in os.walk(ROOT):
            dirnames[:] = sorted(d for d in dirnames if d not in EXCLUDE_DIRS)
            for name in sorted(filenames):
                if name.endswith(EXCLUDE_FILE_SUFFIX):
                    continue
                path = os.path.join(dirpath, name)
                rel = os.path.relpath(path, ROOT).replace(os.sep, '/')
                write(zf, 'MarvelChampionsPC/' + rel, path)
                count += 1
    return out, count


if __name__ == '__main__':
    p = pack_patch()
    print('patch:', p, os.path.getsize(p))
    f, n = pack_full()
    print('full :', f, os.path.getsize(f), 'files', n)
