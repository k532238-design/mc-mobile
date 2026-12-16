#!/usr/bin/env python3
"""브라우저 미리보기 데이터(js/menu_preview.js)를 만든다.

  · 엔진 덤프는 tools/mobile_bridge 하네스가 만든다:
      sh mobile_check.sh --unlock-all \\
          --menu-json <dump/menu.json> --deck-json <dump/deck.json>
  · 이 스크립트는 그 둘을 window.MC_PREVIEW_MENU / MC_PREVIEW_DECK 로 감싼다.
    (index.html 은 엔진 없이 열렸을 때만 이 파일을 쓴다 — 앱에서는 쓰지 않는다)

  사용: python3 tools/make_menu_preview.py [dump_dir]
"""
import json, os, sys, pathlib

ROOT = pathlib.Path(__file__).resolve().parents[3]
DUMP = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "build/mobile/_dump"
OUT = ROOT / "work/MarvelChampionsPC/MarvelChampionsPC.Mobile/Resources/web/js/menu_preview.js"
BOUT = ROOT / "work/MarvelChampionsPC/MarvelChampionsPC.Mobile/Resources/web/js/board_preview.js"

def main():
    menu = json.load(open(DUMP / "menu_full.json", encoding="utf-8"))
    deck = json.load(open(DUMP / "deck_full.json", encoding="utf-8"))
    menu["decks"] = [{
        "path": "preview/spider.json",
        "name": deck["deck"]["name"],
        "hero": deck["deck"]["hero"],
        "heroKo": deck["deck"]["heroKo"],
        "total": deck["deck"]["total"],
        "aspect": deck["deck"]["aspect"],
        "aspectKey": deck["deck"]["aspectKey"],
        "valid": deck["deck"]["valid"],
        "summary": deck["deck"]["summary"],
    }]
    out = ("/* 브라우저 미리보기용 실제 덤프 — tools/mobile_bridge + tools/make_menu_preview.py 로 생성.\n"
           "   앱(WKWebView)에서는 쓰지 않고, 엔진 없이 index.html 을 열었을 때만 쓴다. */\n")
    out += "window.MC_PREVIEW_MENU=" + json.dumps(menu, ensure_ascii=False, separators=(",", ":")) + ";\n"
    out += "window.MC_PREVIEW_DECK=" + json.dumps(deck, ensure_ascii=False, separators=(",", ":")) + ";\n"
    out += "window.MC_PREVIEW_SIGNATURE=" + json.dumps(deck["deck"]["signature"], ensure_ascii=False, separators=(",", ":")) + ";\n"
    OUT.write_text(out, encoding="utf-8")

    # 보드 예시 — 실제 엔진 스냅샷(board.json)이 있으면 그것을 쓴다(브라우저에서도 진짜 그림·배치).
    board_path = DUMP / "board.json"
    if board_path.exists():
        board = json.load(open(board_path, encoding="utf-8"))
        board["mulligan"] = False
        board["gameOver"] = False
        bout = ("/* 브라우저 미리보기용 실제 엔진 스냅샷 — tools/mobile_bridge --dump-best 결과.\n"
                "   앱에서는 쓰지 않고, 엔진 없이 index.html 을 열었을 때만 쓴다. */\n")
        bout += "window.MC_PREVIEW_BOARD=" + json.dumps(board, ensure_ascii=False, separators=(",", ":")) + ";\n"
        BOUT.write_text(bout, encoding="utf-8")
        print("wrote", BOUT, os.path.getsize(BOUT) // 1024, "KB")
    print("wrote", OUT, os.path.getsize(OUT) // 1024, "KB")

if __name__ == "__main__":
    main()
