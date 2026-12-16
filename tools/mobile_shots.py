#!/usr/bin/env python3
"""모바일 화면을 실제 Chromium(iPhone 가로 852×393)으로 렌더해 스크린샷을 남기고
콘솔 오류·레이아웃 넘침을 확인한다.

v5 — 엔진이 실제로 만든 스냅샷(build/mobile/_dump)을 화면에 꽂아 **실제 게임 화면**을 찍는다.
      · cards/ portraits/ ui/ 는 tools/mobile_web_prep.py 가 build/mobile_web 에 링크한다.
      · 덤프는 mobile_check.sh 로 먼저 만든다(이 스크립트는 dotnet 을 부르지 않는다):
          sh work/MarvelChampionsPC/mobile_check.sh --turns 4 --unlock-all \
            --dump build/mobile/_dump/board.json \
            --menu-json build/mobile/_dump/menu_full.json \
            --deck-json build/mobile/_dump/deck_full.json

  python3 work/MarvelChampionsPC/tools/mobile_shots.py [--out downloads] [--fresh]
"""
import json
import os
import pathlib
import sys

from playwright.sync_api import sync_playwright

def _root():
    for a in pathlib.Path(__file__).resolve().parents:
        if (a / ".dotnet").exists() or (a / "work" / "MarvelChampionsPC").exists():
            return a
    return pathlib.Path(__file__).resolve().parents[3]
ROOT = _root()
TOOLS = ROOT / "work/MarvelChampionsPC/tools"
WEBROOT = ROOT / "build/mobile_web"
DUMP = ROOT / "build/mobile/_dump"
OUT = ROOT / "downloads"
W, H = 852, 393

sys.path.insert(0, str(TOOLS))
import pw_env  # noqa: E402

INIT = """
window.__sent = [];
window.__cmds = function () { return window.__sent.splice(0); };
window.webkit = { messageHandlers: { mc: { postMessage: function (s) {
  window.__sent.push(JSON.parse(s));
} } } };
"""


def ensure_prep():
    import mobile_web_prep
    mobile_web_prep.main()


def ensure_dumps(fresh=False):
    DUMP.mkdir(parents=True, exist_ok=True)
    menu = DUMP / "menu_full.json"
    deck = DUMP / "deck_full.json"
    board = DUMP / "board.json"
    if not (menu.exists() and deck.exists() and board.exists()):
        print("!! 엔진 덤프가 없습니다. 먼저 아래를 실행하세요:\n"
              "   sh work/MarvelChampionsPC/mobile_check.sh --turns 4 --unlock-all \\\n"
              "     --dump build/mobile/_dump/board.json \\\n"
              "     --menu-json build/mobile/_dump/menu_full.json \\\n"
              "     --deck-json build/mobile/_dump/deck_full.json")
        raise SystemExit(2)
    return (json.load(open(menu, encoding="utf-8")),
            json.load(open(deck, encoding="utf-8")),
            json.load(open(board, encoding="utf-8")))


def main():
    out = OUT
    fresh = "--fresh" in sys.argv
    if "--out" in sys.argv:
        out = pathlib.Path(sys.argv[sys.argv.index("--out") + 1]).resolve()
    out.mkdir(parents=True, exist_ok=True)
    ensure_prep()
    menu, deck, board = ensure_dumps(fresh)
    deck_summary = {
        "path": "preview/spider.json", "name": deck["deck"]["name"], "hero": deck["deck"]["hero"],
        "heroKo": deck["deck"]["heroKo"], "total": deck["deck"]["total"], "aspect": deck["deck"]["aspect"],
        "aspectKey": deck["deck"].get("aspectKey", ""), "valid": deck["deck"]["valid"], "summary": deck["deck"]["summary"],
    }
    menu = dict(menu, decks=[deck_summary])

    errors, page_errors = [], []
    with sync_playwright() as p:
        b = pw_env.launch(p)
        page = b.new_page(viewport={"width": W, "height": H}, device_scale_factor=2,
                          is_mobile=True, has_touch=True)
        page.on("console", lambda m: errors.append(m.text) if m.type == "error" else None)
        page.on("pageerror", lambda e: page_errors.append(str(e)))
        page.add_init_script(INIT)
        page.goto((WEBROOT / "index.html").as_uri())
        page.wait_for_timeout(600)

        def sent():
            return page.evaluate("()=>window.__cmds()")

        def recv(obj):
            page.evaluate("o=>MC.recv(JSON.stringify(o))", obj)

        def respond():
            """화면이 보낸 명령에 엔진 대신 실제 덤프로 답한다."""
            for c in sent():
                cmd = c.get("cmd")
                if cmd == "menu":
                    recv(menu)
                elif cmd == "scenarios":
                    recv({"t": "scenarios", "hero": c.get("hero") or menu.get("hero"), "scenarios": menu["scenarios"]})
                elif cmd == "deckList":
                    recv({"t": "decks", "items": [deck_summary]})
                elif cmd in ("deckOpen", "deckNew", "deck", "deckAdd", "deckRemove", "deckSetHero", "deckSetAspect", "deckName"):
                    recv(deck)
                elif cmd == "campaign":
                    recv({"t": "campaign", "ok": True, "scenario": "더 후드", "campaign": "hood", "order": 1,
                          "stages": [{"key": "the_hood", "ko": "더 후드", "order": 1, "open": True, "cleared": False}],
                          "campaignExpert": "normal", "villainExpert": "normal"})
            page.wait_for_timeout(120)

        def shot(name, sel="#phone"):
            page.evaluate("()=>{document.querySelectorAll('.toast.on,.mtoast.on').forEach(t=>t.classList.remove('on'));}")
            page.wait_for_timeout(150)
            el = page.query_selector(sel)
            box = el.bounding_box()
            page.screenshot(path=str(out / name), clip=box)
            print("saved", name)

        def overflow(label, scope=".menu-root *"):
            res = page.evaluate("""(sel) => {
              const out=[];
              document.querySelectorAll(sel).forEach(e=>{
                if(!e.offsetParent && e.tagName!=='OPTION') return;
                const r=e.getBoundingClientRect();
                const p=e.closest('.phone').getBoundingClientRect();
                if(r.width>0 && r.height>0 && (r.left < p.left-1 || r.right > p.right+1)) {
                  out.push((e.className||e.tagName)+' L'+Math.round(r.left-p.left)+' R'+Math.round(r.right-p.right));
                }
              });
              return out.slice(0,6);
            }""", scope)
            print(f"[{label} 넘침]", res if res else "없음")

        # ── 1) 메뉴 → 새 게임(더 후드 · 다중 모듈러)
        respond()
        page.wait_for_selector(".title", timeout=8000)
        page.click("[data-act='start-menu']")
        page.wait_for_timeout(200)
        page.click("[data-act='mode'][data-mode='1']")
        page.wait_for_selector(".screen.setup", timeout=8000)
        respond()
        page.wait_for_timeout(200)
        # 더 후드 시나리오를 고르고 모듈러 7종을 고른 상태로 만든다
        hood = page.query_selector("[data-act='scenario'][data-key='the_hood']")
        if hood:
            hood.click()
            page.wait_for_timeout(250)
        mods = page.query_selector_all(".modsel .mod")
        for m in mods[:7]:
            if "on" not in (m.get_attribute("class") or ""):
                m.click()
                page.wait_for_timeout(40)
        page.wait_for_timeout(250)
        page.evaluate("()=>document.querySelectorAll('*').forEach(e=>{if(e.scrollTop)e.scrollTop=0;})")
        page.wait_for_timeout(150)
        shot("마블챔피언스_모바일_v9_시나리오선택.png")
        overflow("새게임")

        # ── 2) 덱 빌더(카드 그림 + 마나커브 + 자원 분포 + MarvelCDB)
        page.click("[data-act='back-title']")
        page.wait_for_timeout(200)
        page.click("[data-act='deckbuilder']")
        page.wait_for_timeout(200)
        respond()
        page.click("[data-act='deckopen']")
        respond()
        page.wait_for_selector(".builder-screen", timeout=8000)
        page.wait_for_timeout(700)
        shot("마블챔피언스_모바일_v9_덱빌더.png")
        overflow("덱빌더")

        # ── 3) 인게임 기본 보드 (v11: 빌런 장착 + 환경 카드 + 닥스 특수덱 + 토큰 우상단 + 음모 바 밑단 맞춤)
        page.evaluate("""() => {
          const b = JSON.parse(JSON.stringify(window.MC_PREVIEW_BOARD));
          if (b.villain) {
            b.villain.attachments = [
              {uid:"att-1", code:"01129", name:"장갑", kind:"Attachment"},
              {uid:"att-2", code:"01130", name:"무기", kind:"Attachment"}
            ];
          }
          b.environments = [{uid:"env-1", code:"01105", name:"환경 카드", kind:"Environment"}];
          b.specialCards = [{uid:"sp-1", code:"09034", name:"인보케이션", kind:"Event"}];
          if (b.upgrades && b.upgrades[0]) b.upgrades[0].counters = 2;
          MC.recv(JSON.stringify(b));
        }""")
        page.wait_for_timeout(700)
        shot("마블챔피언스_모바일_v9_인게임.png")
        overflow("인게임", ".board *")
        metrics = page.evaluate("""() => {
          const r = (sel) => { const e = document.querySelector(sel);
            if (!e) return null; const b = e.getBoundingClientRect();
            const cs = getComputedStyle(e);
            return {w: Math.round(b.width), h: Math.round(b.height),
                    font: cs.fontSize, bottom: Math.round(
                      document.querySelector('.phone').getBoundingClientRect().bottom - b.bottom)}; };
          const pile = (sel) => { const e = document.querySelector(sel);
            const cards = [...e.querySelectorAll('.stackcard')].map(c => c.getBoundingClientRect());
            return {n: cards.length, step: getComputedStyle(e).getPropertyValue('--step').trim(),
                    totalW: Math.round(Math.max(...cards.map(c => c.right)) - Math.min(...cards.map(c => c.left))),
                    cardW: Math.round(cards[0].width)}; };
          return {hpbar: r('.fcard .hpbar'), hpnum: r('.fcard .fb .hp'),
                  threatbar: r('.schemecard .threatbar'), threatnum: r('.schemecard .threat'),
                  villainHp: document.querySelector('#villainHp').textContent,
                  heroHp: document.querySelector('#heroHp').textContent,
                  endturn: r('#endTurnBtn'),
                  upgradePile: pile('#upgradePile'), supportPile: pile('#supportPile')};
        }""")
        print("[v9 인게임 수치]", metrics)

        # ── 3b) 필드에 카드가 많을 때 (업글5·서포트5·하수인4·동료4·부가음모3, 동적 겹침)
        page.evaluate("()=>MC.recv(JSON.stringify(window.MC_PREVIEW_CROWDED))")
        page.wait_for_timeout(700)
        shot("마블챔피언스_모바일_v9_필드가득.png")
        overflow("필드가득", ".board *")
        crowded = page.evaluate("""() => {
          const pile = (sel) => { const e = document.querySelector(sel);
            const cards = [...e.querySelectorAll('.stackcard')].map(c => c.getBoundingClientRect());
            return {n: cards.length, step: getComputedStyle(e).getPropertyValue('--step').trim(),
                    totalW: Math.round(Math.max(...cards.map(c => c.right)) - Math.min(...cards.map(c => c.left))),
                    cardW: Math.round(cards[0].width),
                    left: Math.round(Math.min(...cards.map(c => c.left)) -
                      document.querySelector('.phone').getBoundingClientRect().left),
                    right: Math.round(document.querySelector('.phone').getBoundingClientRect().right -
                      Math.max(...cards.map(c => c.right)))}; };
          return {upgradePile: pile('#upgradePile'), supportPile: pile('#supportPile'),
                  minions: document.querySelectorAll('#minionRow .fcard').length,
                  allies: document.querySelectorAll('#allyRow .fcard').length,
                  sideSchemes: document.querySelectorAll('#sidePile .mini').length};
        }""")
        print("[v9 필드가득 수치]", crowded)

        # ── 4) 다중 빌런 보드 (렉킹 크루 4명 가로 한 줄 + 각 음모·체력바)
        page.evaluate("()=>MC.recv(JSON.stringify(window.MC_PREVIEW_MULTI))")
        page.wait_for_timeout(700)
        shot("마블챔피언스_모바일_v9_다중빌런.png")
        overflow("다중빌런", ".board *")

        # ── 5) 난입 가능 손패 (프롬프트 선택지 uid 와 일치하는 손패 카드 하이라이트)
        page.evaluate("()=>MC.recv(JSON.stringify(window.MC_PREVIEW_BOARD))")
        page.wait_for_timeout(500)
        page.evaluate("""() => {
          var hand = window.MC_PREVIEW_BOARD.hand || [];
          var target = hand.filter(function(c){ return /난입/.test(c.text||""); })[0] || hand[1] || hand[0];
          MC.recv(JSON.stringify({t:"prompt", id: 999001, mode:"Defense",
            title:"난입", message:"난입 카드를 사용할 수 있습니다.",
            options:[{label: target ? target.name : "난입", uid: target ? target.uid : "", enabled:true},
                     {label:"사용하지 않음", enabled:true}]}));
        }""")
        page.wait_for_timeout(600)
        # 프롬프트 시트가 손패를 덮으면 시트를 접어 하이라이트만 보이게 한다
        page.evaluate("()=>{var sh=document.querySelector('#promptSheet'); if(sh) sh.classList.remove('on'); var sc=document.querySelector('#scrim'); if(sc) sc.classList.remove('on');}")
        dock = page.query_selector_all("#peekFan .dockcard")
        if dock:
            dock[len(dock) // 2].click()
            page.wait_for_timeout(500)
        shot("마블챔피언스_모바일_v9_난입손패.png")
        res = page.evaluate("""() => ({
          interrupt: document.querySelectorAll('.hcard.interrupt,.dockcard.interrupt').length,
          badge: document.querySelectorAll('.intrbadge').length})""")
        print("[난입 하이라이트]", res)

        print("\n=== console errors ===")
        for e in errors:
            print(" -", e)
        print("=== page errors ===")
        for e in page_errors:
            print(" -", e)
        b.close()
    return 0 if not errors and not page_errors else 1


if __name__ == "__main__":
    sys.exit(main())
