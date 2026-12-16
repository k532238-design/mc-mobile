#!/usr/bin/env python3
"""로컬 Chromium 렌더용 웹 폴더를 만든다 (앱 번들과 같은 상대 경로).

앱(iOS)에서는 MarvelChampionsPC.Mobile.csproj 가 PC판 Assets 를 번들의
Resources/web/{cards,portraits,ui} 로 **링크**한다. 리눅스에서 그 화면을 그대로
렌더하려면 같은 이름의 폴더가 index.html 옆에 있어야 하므로, 여기서

  build/mobile_web/            ← Resources/web 의 복사본(HTML/CSS/JS/폰트/배경)
  build/mobile_web/cards       → MarvelChampionsPC/Assets/Cards_Mobile
  build/mobile_web/portraits   → MarvelChampionsPC/Assets/Portraits
  build/mobile_web/ui          → MarvelChampionsPC/Assets/Ui_Mobile

를 만든다. 에셋은 복사하지 않고 심볼릭 링크라 즉시 만들어진다.

  python3 work/MarvelChampionsPC/tools/mobile_web_prep.py
"""
import pathlib
import shutil

def _root():
    for a in pathlib.Path(__file__).resolve().parents:
        if (a / ".dotnet").exists() or (a / "work" / "MarvelChampionsPC").exists():
            return a
    return pathlib.Path(__file__).resolve().parents[3]
ROOT = _root()
SRC = ROOT / "work/MarvelChampionsPC/MarvelChampionsPC.Mobile/Resources/web"
ASSETS = ROOT / "work/MarvelChampionsPC/MarvelChampionsPC/Assets"
OUT = ROOT / "build/mobile_web"

LINKS = {
    "cards": ASSETS / "Cards_Mobile",
    "portraits": ASSETS / "Portraits",
    "ui": ASSETS / "Ui_Mobile",
    "sounds": ASSETS / "Sounds",
}


def main():
    if OUT.exists():
        shutil.rmtree(OUT)
    OUT.mkdir(parents=True)
    for item in SRC.iterdir():
        if item.name in LINKS:
            continue
        dst = OUT / item.name
        if item.is_dir():
            shutil.copytree(item, dst)
        else:
            shutil.copy2(item, dst)
    for name, target in LINKS.items():
        if not target.exists():
            print("!! 에셋 없음:", target)
            continue
        link = OUT / name
        link.symlink_to(target, target_is_directory=True)
        count = sum(1 for _ in target.iterdir())
        print(f"link {name} -> {target.relative_to(ROOT)} ({count}개)")
    print("준비 완료:", OUT / "index.html")


if __name__ == "__main__":
    main()
