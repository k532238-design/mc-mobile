#!/usr/bin/env python3
"""이 작업 환경의 Chromium 실행 환경.

Playwright Chromium 은 시스템에 libnspr4 등이 없어 그대로는 뜨지 않는다.
`tmp/pwlibs` 에 받아 둔 라이브러리를 LD_LIBRARY_PATH 로 넘겨 실행한다.
"""
import os
import pathlib

def _root():
    for a in pathlib.Path(__file__).resolve().parents:
        if (a / ".dotnet").exists() or (a / "work" / "MarvelChampionsPC").exists():
            return a
    return pathlib.Path(__file__).resolve().parents[3]
ROOT = _root()
_LIBDIRS = [
    ROOT / "tmp/pwlibs/usr/lib/x86_64-linux-gnu",
    ROOT / "tmp/pwlibs/usr/lib/x86_64-linux-gnu/gbm",
]


def env():
    e = dict(os.environ)
    for d in _LIBDIRS:
        if d.exists():
            e["LD_LIBRARY_PATH"] = str(d) + (":" + e["LD_LIBRARY_PATH"] if e.get("LD_LIBRARY_PATH") else "")
    return e


def launch(p, args=None):
    kw = {"args": args or ["--allow-file-access-from-files"], "env": env()}
    for exe in ("/usr/bin/chromium", "/usr/bin/chromium-browser", "/usr/bin/google-chrome"):
        if os.path.exists(exe):
            kw["executable_path"] = exe
            break
    return p.chromium.launch(**kw)
