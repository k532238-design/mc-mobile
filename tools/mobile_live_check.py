#!/usr/bin/env python3
"""앱(WKWebView) 경로 검증 — 브릿지가 살아 있는 상태로 메뉴·인게임 조작을 실제로 눌러 본다.

  · window.webkit.messageHandlers.mc 를 가짜로 꽂아 MCBridge.live = true 로 만든다.
  · 화면이 보낸 명령(JSON)을 그대로 받아 적고, 엔진 대신 실제 덤프(build/mobile/_dump)로 답한다.
  · 확인하는 것:
      타이틀 → SOLO → 영웅/시나리오/다중 모듈러 → 덱 선택 → 시작
      DUO — 영웅을 누를 때마다 1P → 2P 로 번갈아 들어가고, 같은 영웅은 막힌다
      덱 빌더 — 웨이브 필터 · 카드 썸네일 미리보기 · MarvelCDB 불러오기 · 담기/저장
      캠페인 상세(마켓·역할) · 인게임 — 버린 더미 목록 · 내려간 손패 올리기/내리기 · 메뉴
      듀오 멀리건(1P/2P 각각)

  사용: (덤프를 만든 뒤) python3 tools/mobile_live_check.py
"""
import json
import pathlib
import sys

from playwright.sync_api import sync_playwright

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import pw_env

def _root():
    for a in pathlib.Path(__file__).resolve().parents:
        if (a / ".dotnet").exists() or (a / "work" / "MarvelChampionsPC").exists():
            return a
    return pathlib.Path(__file__).resolve().parents[3]
ROOT = _root()
WEB = ROOT / "build/mobile_web/index.html"
DUMP = ROOT / "build/mobile/_dump"

menu = json.load(open(DUMP / "menu_full.json", encoding="utf-8"))
deck = json.load(open(DUMP / "deck_full.json", encoding="utf-8"))
board = json.load(open(DUMP / "board.json", encoding="utf-8"))
deck_summary = {
    "path": "preview/spider.json", "name": deck["deck"]["name"], "hero": deck["deck"]["hero"],
    "heroKo": deck["deck"]["heroKo"], "total": deck["deck"]["total"], "aspect": deck["deck"]["aspect"],
    "aspectKey": deck["deck"].get("aspectKey", ""), "valid": deck["deck"]["valid"], "summary": deck["deck"]["summary"],
}
menu_decks = dict(menu, decks=[deck_summary])

CAMPAIGN = {
    "t": "campaign", "ok": True, "scenario": "갤럭시의 수배자들 — 브로더후드", "campaign": "gmw", "order": 1,
    "stages": [{"key": "brotherhood_of_badoon", "ko": "바둔의 형제단", "order": 1, "open": True, "cleared": False}],
    "campaignExpert": "normal", "villainExpert": "normal", "units": 6,
    "seats": [{"i": 0, "label": "1P", "hero": "스파이더맨", "units": 6, "owned": []}],
    "market": [{"code": "01001a", "name": "코스모", "cost": 3}], "log": [],
}

INIT = """
window.__sent = [];
window.__cmds = function () { return window.__sent.splice(0); };
window.webkit = { messageHandlers: { mc: { postMessage: function (s) {
  window.__sent.push(JSON.parse(s));
} } } };
"""

fails = []


def check(label, ok, detail=""):
    print(("  ✔ " if ok else "  ✘ ") + label + ((" — " + detail) if detail and not ok else ""))
    if not ok:
        fails.append(label)


def main():
    with sync_playwright() as p:
        b = pw_env.launch(p)
        page = b.new_page(viewport={"width": 852, "height": 393}, device_scale_factor=2,
                          is_mobile=True, has_touch=True)
        errs = []
        page.on("pageerror", lambda e: errs.append("pageerror: " + str(e)))
        page.on("console", lambda m: errs.append("console: " + m.text) if m.type == "error" else None)
        page.add_init_script(INIT)
        page.goto(WEB.as_uri())
        page.wait_for_timeout(500)

        def sent():
            return page.evaluate("()=>window.__cmds()")

        def recv(obj):
            page.evaluate("o=>MC.recv(JSON.stringify(o))", obj)

        print("=== 앱 모드(WKWebView 다리) 메뉴 흐름 ===")
        cmds = sent()
        check("시작하면 hello 를 보낸다", any(c.get("cmd") == "hello" for c in cmds), str(cmds))
        check("메뉴를 열고 menu 를 요청한다", any(c.get("cmd") == "menu" for c in cmds), str(cmds))

        recv(menu_decks)
        page.wait_for_timeout(300)
        check("타이틀 화면이 뜬다", page.query_selector(".title") is not None)
        check("START GAME 이 있다", page.query_selector("[data-act='start-menu']") is not None)
        check("타이틀에 영웅/시나리오/카드 요약이 없다", page.query_selector(".title .meta") is None)

        # ── SOLO : 영웅 → 시나리오 → (더 후드) 다중 모듈러
        page.click("[data-act='start-menu']")
        page.wait_for_timeout(150)
        page.click("[data-act='mode'][data-mode='1']")
        page.wait_for_selector(".screen.setup", timeout=4000)
        print("SETUP 화면")
        check("영웅 칸이 그려진다", len(page.query_selector_all(".hero-tile")) > 0)
        check("영웅 초상화가 실제 그림(portraits/)이다",
              page.evaluate("()=>!!document.querySelector('.hero-tile img.pt')"))
        check("난이도 STANDARD/EXPERT 가 있다", page.query_selector("[data-act='diff'][data-d='expert']") is not None)
        check("상단에 1P/2P 표시가 없다", page.query_selector(".screen.setup .who") is None)
        check("하단 요약 문구가 없다", page.query_selector("#setupNote") is None)

        hood = page.query_selector("[data-act='scenario'][data-key='the_hood']")
        check("더 후드 시나리오가 열려 있다", hood is not None)
        if hood:
            hood.click()
            page.wait_for_timeout(250)
        tints = page.query_selector_all(".modsel")
        check("다중 모듈러 칸이 뜬다(9종)", len(tints) >= 9, str(len(tints)))
        on = page.query_selector_all(".modsel.on")
        check("처음에 7종이 골라져 있다", len(on) == 7, str(len(on)))
        free = page.query_selector(".modsel:not(.on)")
        if free:
            free.click()
            page.wait_for_timeout(120)
        after = len(page.query_selector_all(".modsel.on"))
        check("모듈러를 눌러 8종/6종으로 바뀐다", after in (6, 8), str(after))
        page.click("[data-act='randommods']")
        page.wait_for_timeout(150)
        check("무작위를 누르면 다시 7종", len(page.query_selector_all(".modsel.on")) == 7)

        # 캠페인 상세(마켓) — 캠페인 시나리오를 골라야 '캠페인' 버튼이 뜬다
        page.click("[data-act='scenario'][data-key='crossbones']")
        page.wait_for_timeout(200)
        page.click("[data-act='campaign']")
        page.wait_for_timeout(200)
        cmds = sent()
        check("캠페인 버튼이 campaign 을 보낸다", any(c.get("cmd") == "campaign" for c in cmds), str(cmds))
        recv(CAMPAIGN)
        page.wait_for_timeout(250)
        check("캠페인 창에 마켓이 보인다", page.query_selector(".market .mkt") is not None)
        page.click("[data-act='closemodal']")
        page.wait_for_timeout(150)

        # 평판(사악한 동기) · 역할(뮤턴트 제네시스) 창도 그려지는지
        page.click("[data-act='campaign']")
        page.wait_for_timeout(150)
        sent()
        recv({"t": "campaign", "ok": True, "scenario": "사악한 동기 — 샌드맨", "campaign": "sm", "order": 2,
              "stages": [], "campaignExpert": "normal", "villainExpert": "normal", "reputation": 7,
              "tech": [{"i": 0, "label": "1P 스파이더맨", "tech": "웹 슈터", "aspectFavor": "정의 우대"}],
              "osborn": ["펌프킨 폭탄"], "track": "평판 트랙 …"})
        page.wait_for_timeout(250)
        check("캠페인 창에 평판·S.H.I.E.L.D. 기술이 보인다", page.query_selector(".campsec h4") is not None)
        page.click("[data-act='closemodal']")
        page.wait_for_timeout(120)
        page.click("[data-act='campaign']")
        page.wait_for_timeout(150)
        sent()
        recv({"t": "campaign", "ok": True, "scenario": "뮤턴트 제네시스 — 세이버투스", "campaign": "mut_gen", "order": 1,
              "stages": [], "campaignExpert": "normal", "villainExpert": "normal",
              "roles": [{"i": 0, "label": "1P 스파이더맨", "role": "", "roleName": "정하지 않음",
                         "options": [{"key": "brawler", "name": "브롤러"}, {"key": "commander", "name": "커맨더"}]}]})
        page.wait_for_timeout(250)
        rolebtn = page.query_selector(".ropts .role")
        check("캠페인 창에 역할 선택이 보인다", rolebtn is not None)
        if rolebtn:
            rolebtn.click()
            page.wait_for_timeout(200)
            cmds = sent()
            check("역할을 누르면 campaignRole 을 보낸다", any(c.get("cmd") == "campaignRole" for c in cmds), str(cmds))
        page.click("[data-act='closemodal']")
        page.wait_for_timeout(120)

        # ── DUO : 누를 때마다 1P → 2P
        page.click("[data-act='back-title']")
        page.wait_for_timeout(150)
        page.click("[data-act='start-menu']")
        page.wait_for_timeout(120)
        page.click("[data-act='mode'][data-mode='2']")
        page.wait_for_selector(".screen.setup", timeout=4000)
        page.wait_for_timeout(200)
        check("DUO 에 1P/2P 탭이 없다", page.query_selector(".hero-tabs") is None)
        def hero_keys():
            return page.evaluate("()=>[...document.querySelectorAll('.hero-tile')].map(e=>e.dataset.key)")

        def click_hero(key):
            page.click("[data-act='hero'][data-key='" + key + "']")
            page.wait_for_timeout(140)

        keys = hero_keys()
        if len(keys) >= 2:
            click_hero(keys[0])
            check("첫 클릭 = 1P (금색 + 1P 표기)",
                  page.query_selector(".hero-tile.p1 .ptag.p1") is not None)
            click_hero(keys[1])
            check("다음 클릭 = 2P (파랑 + 2P 표기)",
                  page.query_selector(".hero-tile.p2 .ptag.p2") is not None)
            # 2P 차례에 1P 가 고른 영웅을 다시 누르면 막힌다(토스트만 뜨고 2P 는 그대로)
            click_hero(keys[0])
            check("같은 영웅 중복 선택이 막힌다",
                  page.evaluate("""(k)=>{const el=[...document.querySelectorAll('.hero-tile')].find(e=>e.dataset.key===k);
                 return el.classList.contains('p1') && !el.classList.contains('p2');}""", keys[0]))
        page.click("[data-act='back-title']")
        page.wait_for_timeout(150)

        # ── 덱 빌더
        print("덱 빌더")
        page.click("[data-act='deckbuilder']")
        page.wait_for_timeout(200)
        cmds = sent()
        check("deckList 를 요청한다", any(c.get("cmd") == "deckList" for c in cmds), str(cmds))
        recv({"t": "decks", "items": [deck_summary]})
        page.wait_for_timeout(200)
        page.click("[data-act='deckopen']")
        page.wait_for_timeout(200)
        cmds = sent()
        op = [c for c in cmds if c.get("cmd") == "deckOpen"]
        check("deckOpen 을 보낸다", len(op) == 1 and op[0].get("path") == "preview/spider.json", str(cmds))
        recv(deck)
        page.wait_for_selector(".builder-screen", timeout=4000)
        check("성향 탭·필터·카드 풀이 있다",
              page.query_selector("[data-act='aspect']") is not None and len(page.query_selector_all(".pcard")) > 0)
        check("웨이브 필터가 있다", page.query_selector("[data-act='filter'][data-kind='wave'][data-val='Wave1']") is not None)
        check("카드 풀에 커팅된 카드 그림만 있다(이름 텍스트 없음)",
              page.evaluate("()=>!!document.querySelector('.pcard img') && !document.querySelector('.pcard .pname')"))
        check("마나커브·자원 분포가 그려진다",
              page.query_selector(".curve .cb") is not None and page.query_selector(".resrow .rp") is not None)
        check("'Pool 성향 탭이 있다", page.query_selector("[data-act='aspect'][data-key='pool']") is not None)

        # 카드 꾹 누르기 → 상세 / 탭 → 담기
        box = page.query_selector(".pcard").bounding_box()
        page.mouse.move(box["x"] + box["width"] / 2, box["y"] + box["height"] / 2)
        page.mouse.down()
        page.wait_for_timeout(600)
        check("꾹 누르면 카드 상세가 뜬다", page.evaluate("()=>!!document.querySelector('.lpdetail.on, .peekwrap .bigart')"))
        page.mouse.up()
        page.wait_for_timeout(200)
        check("떼면 카드 상세가 사라진다", page.evaluate("()=>!document.querySelector('.lpdetail.on')"))
        page.query_selector(".pcard").click()
        page.wait_for_timeout(200)
        cmds = sent()
        check("카드 풀 카드를 누르면 deckAdd 를 보낸다", any(c.get("cmd") == "deckAdd" for c in cmds), str(cmds))
        recv(deck)
        page.wait_for_timeout(150)

        # MarvelCDB
        page.click("[data-act='mcdb']")
        page.wait_for_timeout(200)
        check("MarvelCDB 창(입력칸)이 뜬다", page.query_selector("#mcdbInput") is not None)
        page.fill("#mcdbInput", "https://marvelcdb.com/decklist/view/12345")
        page.click("[data-act='importok']")
        page.wait_for_timeout(200)
        cmds = sent()
        imp = [c for c in cmds if c.get("cmd") == "deckImport"]
        check("불러오기가 deckImport 를 보낸다", len(imp) == 1, str(cmds))
        recv({"t": "deckImport", "ok": False, "message": "테스트: 불러오지 못했습니다."})
        page.wait_for_timeout(200)
        check("실패 안내가 창에 남는다", "테스트" in (page.text_content("#mcdbStatus") or ""))
        page.click("[data-act='closemodal']")
        page.wait_for_timeout(150)

        page.click("[data-act='decksave']")
        page.wait_for_timeout(200)
        cmds = sent()
        check("SAVE 가 deckSave 를 보낸다", any(c.get("cmd") == "deckSave" for c in cmds), str(cmds))
        recv({"t": "deckSaved", "path": "preview/spider.json", "items": [deck_summary]})
        page.wait_for_timeout(250)
        check("저장하면 덱 목록으로 돌아간다", page.query_selector(".screen.decklist") is not None)

        # ── 인게임 — 버린 더미 · 손패 올리기 · 메뉴
        print("인게임")
        snap = dict(board, mulligan=False, gameOver=False)
        recv(snap)
        page.wait_for_timeout(500)
        check("보드가 그려진다(영웅·빌런 초상화)",
              page.evaluate("()=>!!document.querySelector('#heroImg') && !!document.querySelector('#villainImg')"))
        check("라운드 표시가 없다", page.query_selector("#roundLabel") is None)
        check("HUD 바 없이 빌런 칸 왼쪽 조우덱·오른쪽 로그/메뉴",
              page.evaluate("()=>!document.querySelector('.hud') && !!document.querySelector('#encounterChip') && !!document.querySelector('#logBtn') && !!document.querySelector('#menuBtn')"))
        page.click("#discardChip")
        page.wait_for_timeout(250)
        check("버린 더미를 누르면 카드 목록이 뜬다",
              page.query_selector("#listSheet.on") is not None and len(page.query_selector_all("#listBody .litem")) > 0)
        page.click("#listClose")
        page.wait_for_timeout(150)
        page.query_selector_all("#peekFan .dockcard")[0].click()
        page.wait_for_timeout(300)
        check("내려간 손패를 누르면 손패가 올라온다",
              page.evaluate("()=>document.getElementById('handUp').classList.contains('on')"))
        page.mouse.click(60, 40)   # 바깥(보드 위쪽) 터치
        page.wait_for_timeout(300)
        check("바깥을 누르면 손패가 내려간다",
              not page.evaluate("()=>document.getElementById('handUp').classList.contains('on')"))

        # 그림 에셋 13종 + 초상화·카드 1장이 실제로 열린다(ui/ 경로 확인)
        assets = page.evaluate("""async () => {
          const list = [
            'ui/tokens/tok_tough.png','ui/tokens/tok_guard.png','ui/tokens/tok_stun.png',
            'ui/tokens/tok_confuse.png','ui/tokens/tok_counter.png',
            'ui/symbols/sym_crisis.png','ui/symbols/sym_acceleration.png',
            'ui/symbols/sym_amplify.png','ui/symbols/sym_quagmire.png',
            'ui/res/res_energy.png','ui/res/res_mental.png','ui/res/res_physical.png','ui/res/res_wild.png',
'portraits/01001a.webp', 'cards/01001a.webp'
          ];
          const out = [];
          for (const src of list) {
            const ok = await new Promise(r => { const i = new Image(); i.onload = () => r(i.naturalWidth > 0); i.onerror = () => r(false); i.src = src; });
            if (!ok) out.push(src);
          }
          return out;
        }""")
        check("토큰·심볼·자원·초상화·카드 그림이 모두 열린다", len(assets) == 0, str(assets))

        # 일상 형태는 회복만 보인다
        recv(dict(snap, heroForm=False))
        page.wait_for_timeout(300)
        htxt = page.text_content("#heroStats") or ""
        check("일상 형태는 숫자만 표시(라벨 없음)", htxt.strip().isdigit(), htxt)
        recv(snap)
        page.wait_for_timeout(250)

        page.click("#menuBtn")
        page.wait_for_timeout(250)
        page.click("#listBody .litem:nth-child(2)")
        page.wait_for_timeout(250)
        cmds = sent()
        check("인게임 메뉴의 '메인 메뉴'가 quit 을 보낸다", any(c.get("cmd") == "quit" for c in cmds), str(cmds))
        check("메뉴가 다시 열린다", page.evaluate("()=>document.getElementById('menuRoot').classList.contains('on')"))

        # ── 듀오 멀리건
        duo = dict(board, mulligan=True, gameOver=False)
        duo["mulliganHands"] = [
            {"i": 0, "label": "플레이어 1", "heroKo": "스파이더맨", "hand": board["hand"][:3]},
            {"i": 1, "label": "플레이어 2", "heroKo": "캡틴 마블", "hand": board["hand"][3:6]},
        ]
        recv(duo)
        page.wait_for_timeout(400)
        check("듀오 멀리건에 1P/2P 탭이 있다", len(page.query_selector_all("#mullTabs button")) == 2)
        page.click("#mullTabs button:nth-child(2)")
        page.wait_for_timeout(150)
        page.query_selector_all("#mullOpts .mcard")[0].click()
        page.wait_for_timeout(150)
        page.click("#mullOk")
        page.wait_for_timeout(250)
        cmds = sent()
        ml = [c for c in cmds if c.get("cmd") == "mulligan"]
        picks = ml[0].get("picks") if ml else None
        check("멀리건이 플레이어별 picks 를 보낸다",
              bool(picks) and any(p.get("player") == 1 and p.get("uids") for p in picks), str(ml))

        print()
        print("=== 자바스크립트 오류 ===")
        for e in errs:
            print(" -", e)
        print("결과:", "통과" if not fails and not errs else "실패 " + str(fails))
        b.close()
    return 0 if not fails and not errs else 1


if __name__ == "__main__":
    sys.exit(main())
