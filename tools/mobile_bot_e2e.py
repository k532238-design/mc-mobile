#!/usr/bin/env python3
"""모바일 UI·브릿지 통합 봇 테스트 (실연동 E2E).

실제 EngineBridge(--pipe) 프로세스와 Chromium(852x393, 모바일 터치)을 양방향으로 연결해
타이틀 → 영웅/시나리오 선택 → 게임 시작 → 멀리건/선택 창/결제 창 → 플레이어 턴 →
턴 종료까지 자동으로 플레이하면서 모바일 전용 계층의 오류를 잡는다.

  · JS  window.webkit.messageHandlers.mc.postMessage(s)  →  Program.cs --pipe 의 stdin
  · Program.cs --pipe 의 stdout 한 줄 JSON              →  page.evaluate("o => MC.recv(o)")

감시하는 것:
  · 지불 중 빈 공간 탭 취소 뒤 먹통 여부(판당 첫 결제), 결제 바 수동 지불,
    헬리캐리어 소진 할인(effectiveCost) 반영, 버리기 대상 더미 탭,
    부스트 탭 진행, 방어 바 직접 터치, 조우 알람 탭 진행, 반응 창 선택
  · pageerror / console.error (스택 + 직전 명령/스냅샷 저장)
  · 깨진 <img> (naturalWidth === 0). 단, ui/ 토큰·심볼·자원 에셋이 없는 환경에서는
    그 경로만 제외하고 따로 보고한다(에셋이 있는 환경 기준으로는 전부 실패 처리).
  · 교착 — 같은 상태/프롬프트에서 15초 이상 진행 없음, 동일 프롬프트 20회 이상 반복
  · 브릿지 error 메시지, startFail

사용:
  python3 tools/mobile_bot_e2e.py                 # 기본 8판, 판당 최대 10라운드
  python3 tools/mobile_bot_e2e.py --rounds 3      # 짧게
  python3 tools/mobile_bot_e2e.py --only solo,duo # 일부만
  python3 tools/mobile_bot_e2e.py --no-build      # 브릿지 재빌드 생략

종료 코드: 전 판 통과 0, 실패 1.
"""
import argparse
import json
import os
import pathlib
import queue
import random
import shutil
import subprocess
import sys
import tempfile
import threading
import time

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import pw_env

PROJ = pathlib.Path(__file__).resolve().parents[1]
BUILD = PROJ / "build" / "mobile_bot"
WEB_OUT = BUILD / "web"
BIN_OUT = BUILD / "bin"
LOG_DIR = BUILD / "logs"

# (이름, 설명, 모드, 영웅, 영웅2, 시나리오)
SCENARIOS = [
    ("solo",        "SOLO 기본 (스파이더맨 vs 라이노)",            1, "spider-man",    None,            "rhino"),
    ("duo",         "DUO 2인 (스파이더맨+캡틴 마블 vs 라이노)",     2, "spider-man",    "captain-marvel", "rhino"),
    ("multi",       "다중 빌런 (스파이더맨 vs 렉킹 크루)",          1, "spider-man",    None,            "wrecking_crew"),
    ("invocation",  "특수 덱 영웅 (닥터 스트레인지 vs 울트론)",      1, "drs",           None,            "ultron"),
    ("environment", "환경 카드 시나리오 (캡틴 마블 vs 캉)",          1, "captain-marvel", None,           "kang"),
    ("hood",        "부가 음모·하수인 다수 (스파이더맨 vs 더 후드)", 1, "spider-man",    None,            "the_hood"),
    ("sinister",    "다중 빌런 2 (아이언맨 vs 시니스터 식스)",       1, "iron-man",      None,            "sinister_six"),
    ("mysterio",    "환영·부착물 (고스트 스파이더 vs 미스테리오)",   1, "ghost-spider",  None,            "mysterio"),
]


# ─────────────────────────────────────────────────────────────────────────────
# 빌드 / 웹 폴더 준비
# ─────────────────────────────────────────────────────────────────────────────
def find_dotnet():
    cands = []
    if os.environ.get("DOTNET_ROOT"):
        cands.append(pathlib.Path(os.environ["DOTNET_ROOT"]))
    cands += [pathlib.Path.home() / "workspace" / ".dotnet", PROJ / ".dotnet"]
    for c in cands:
        if (c / "dotnet").exists():
            return c
    w = shutil.which("dotnet")
    if w:
        return pathlib.Path(w).resolve().parent
    raise SystemExit("dotnet 을 찾지 못했습니다 (DOTNET_ROOT 또는 ~/workspace/.dotnet 필요)")


def build_bridge():
    """엔진 + 브릿지 + 하네스를 csc 로 직접 컴파일한다(mobile_check.sh 와 같은 방식)."""
    dotnet_root = find_dotnet()
    dn = str(dotnet_root / "dotnet")
    cscs = sorted(dotnet_root.glob("sdk/*/Roslyn/bincore/csc.dll"))
    refs = sorted(dotnet_root.glob("packs/Microsoft.NETCore.App.Ref/*/ref/net8.0"))
    if not cscs or not refs:
        raise SystemExit(f"csc/ref 팩을 찾지 못했습니다: {dotnet_root}")
    csc, refcore = str(cscs[-1]), refs[-1]
    BIN_OUT.mkdir(parents=True, exist_ok=True)
    (BIN_OUT / "Data").mkdir(exist_ok=True)
    rsp = BIN_OUT / "core.rsp"
    rsp.write_text("".join(f"-r:{p}\n" for p in sorted(refcore.glob("*.dll"))), encoding="utf-8")
    env = dict(os.environ, DOTNET_ROOT=str(dotnet_root),
               DOTNET_SYSTEM_GLOBALIZATION_INVARIANT="1", DOTNET_CLI_TELEMETRY_OPTOUT="1")
    eng = PROJ / "MarvelChampionsPC.Engine"
    engine_src = (sorted(eng.glob("*.cs")) + sorted((eng / "Cards").glob("*.cs"))
                  + sorted((eng / "Cards" / "Handlers").glob("*.cs")))
    bridge_src = sorted((PROJ / "MarvelChampionsPC.Mobile" / "Bridge").glob("*.cs"))
    bridge_src.append(PROJ / "tools" / "mobile_bridge" / "Program.cs")

    def csc_run(out, target, srcs, extra=()):
        cmd = [dn, "exec", csc, "-nologo", "-noconfig", "-nostdlib", f"-target:{target}",
               "-langversion:12", "-nullable:disable", f"-out:{out}", f"@{rsp}", *extra,
               *[str(s) for s in srcs]]
        r = subprocess.run(cmd, capture_output=True, text=True, env=env)
        warns = [l for l in (r.stdout + r.stderr).splitlines() if "error" in l.lower()]
        if r.returncode != 0:
            print("\n".join(warns) or (r.stdout + r.stderr)[-4000:])
            raise SystemExit(f"컴파일 실패: {out}")
        return warns

    print("=== 브릿지 빌드 ===")
    csc_run(BIN_OUT / "MarvelChampionsPC.Engine.dll", "library", engine_src)
    print("  engine OK")
    csc_run(BIN_OUT / "MarvelChampionsPC.Mobile.Smoke.dll", "exe", bridge_src,
            extra=[f"-r:{BIN_OUT / 'MarvelChampionsPC.Engine.dll'}"])
    print("  bridge OK")
    for name in ("cards.json", "card_effects.json"):
        shutil.copy2(eng / "Data" / name, BIN_OUT / "Data" / name)
    (BIN_OUT / "MarvelChampionsPC.Mobile.Smoke.runtimeconfig.json").write_text(json.dumps({
        "runtimeOptions": {"tfm": "net8.0",
                           "framework": {"name": "Microsoft.NETCore.App", "version": "8.0.0"},
                           "configProperties": {"System.Globalization.Invariant": True}}}),
        encoding="utf-8")
    return dn


def prep_web():
    """Resources/web 복사본 + 에셋 링크(cards/portraits/ui)를 만든다."""
    src = PROJ / "MarvelChampionsPC.Mobile" / "Resources" / "web"
    # 패치 작업 폴더에는 Assets 가 없을 수 있다 — MC_ASSETS_DIR 로 다른 폴더를 가리킬 수 있다.
    assets = pathlib.Path(os.environ.get(
        "MC_ASSETS_DIR", PROJ / "MarvelChampionsPC" / "Assets"))
    links = {"cards": assets / "Cards_Mobile", "portraits": assets / "Portraits",
             "ui": assets / "Ui_Mobile", "sounds": assets / "Sounds"}
    if WEB_OUT.exists():
        shutil.rmtree(WEB_OUT)
    WEB_OUT.mkdir(parents=True)
    for item in src.iterdir():
        if item.name in links:
            continue
        dst = WEB_OUT / item.name
        if item.is_dir():
            shutil.copytree(item, dst)
        else:
            shutil.copy2(item, dst)
    have = {}
    for name, target in links.items():
        # 심볼릭 링크가 가리키는 실제 폴더에 파일이 있는지까지 본다.
        real = target.resolve() if target.exists() else target
        count = sum(1 for p in real.rglob("*") if p.is_file()) if real.is_dir() else 0
        have[name] = count
        if target.exists():
            (WEB_OUT / name).symlink_to(target.resolve(), target_is_directory=True)
        else:
            print(f"  !! 에셋 없음: {target}")
    print(f"  웹 준비: {WEB_OUT / 'index.html'} (cards {have['cards']} · portraits {have['portraits']} · ui {have['ui']})")
    return have


# ─────────────────────────────────────────────────────────────────────────────
# 브릿지 프로세스
# ─────────────────────────────────────────────────────────────────────────────
class BridgeProc:
    def __init__(self, dn, data_dir, stderr_path):
        env = dict(os.environ, MC_DATA_DIR=str(data_dir),
                   DOTNET_SYSTEM_GLOBALIZATION_INVARIANT="1",
                   DOTNET_CLI_TELEMETRY_OPTOUT="1")
        root = find_dotnet()
        env["DOTNET_ROOT"] = str(root)
        self.err_file = open(stderr_path, "w", encoding="utf-8")
        self.proc = subprocess.Popen(
            [dn, "exec", str(BIN_OUT / "MarvelChampionsPC.Mobile.Smoke.dll"),
             "--pipe", "--unlock-all"],
            stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=self.err_file,
            text=True, encoding="utf-8", bufsize=1, env=env)
        self.q = queue.Queue()
        self.dead = False
        self.t = threading.Thread(target=self._reader, daemon=True)
        self.t.start()

    def _reader(self):
        try:
            for line in self.proc.stdout:
                line = line.strip()
                if line:
                    self.q.put(line)
        except Exception:
            pass
        self.dead = True
        self.q.put(None)

    def send(self, s):
        try:
            self.proc.stdin.write(s.rstrip("\n") + "\n")
            self.proc.stdin.flush()
        except (BrokenPipeError, ValueError):
            self.dead = True

    def close(self):
        try:
            self.proc.stdin.close()
        except Exception:
            pass
        try:
            self.proc.wait(timeout=5)
        except subprocess.TimeoutExpired:
            self.proc.kill()
            try:
                self.proc.wait(timeout=5)
            except Exception:
                pass
        try:
            self.err_file.close()
        except Exception:
            pass


# ─────────────────────────────────────────────────────────────────────────────
# 한 판
# ─────────────────────────────────────────────────────────────────────────────
class Game:
    def __init__(self, browser, dn, spec, max_rounds, seed, asset_counts):
        self.name, self.desc, self.mode, self.hero, self.hero2, self.scenario = spec
        self.max_rounds = max_rounds
        self.rng = random.Random(seed)
        self.asset_counts = asset_counts
        self.errors = []          # 실패 사유
        self.js_errors = []
        self.broken_imgs = set()
        self.broken_ui_imgs = set()
        self.last_cmd = ""
        self.msg_types = []
        self.last_snap = None
        self.last_prompt = None
        self.last_pay = None
        self.last_prompt_sig = None
        self.prompt_repeat = 0
        self.prompts = 0
        self.pays = 0
        self.snapshots = 0
        self.max_round_seen = 0
        self.game_over = None     # (win, reason)
        self.start_fail = None
        self.last_progress = time.time()
        self.last_state_sig = None
        self.attempted = set()    # 이번 턴에 시도한 행동 키
        self.turn_key = None
        self.actions_this_turn = 0
        self.fallback_clicks = 0
        # 오늘 발견된 버그 경로를 실제로 밟았는지 세는 카운터(보고용)
        self.pay_cancels = 0            # 지불 중 빈 공간 탭 취소
        self.pay_manual = 0             # 결제 바에서 자원 골라 지불
        self.defense_taps = 0           # 방어 바에서 영웅/동료 직접 터치
        self.reveal_taps = 0            # 부스트/공개 카드 탭 진행
        self.encounter_taps = 0         # 조우 알람 탭 진행
        self.target_taps = 0            # 대상 지정(.targetable) 탭
        self.discard_pile_taps = 0      # 버리기 대상이 더미 카드일 때 더미 탭 시도
        self.helicarrier_activations = 0
        self.helicarrier_discount_checks = 0
        self._pay_cancel_done = False   # 판당 첫 결제에서 한 번 취소해 본다
        self._pay_cancel_pending = None  # 취소 탭 뒤 먹통 감지용 {pay_id, snapshots}
        self._helicarrier_pending_uid = None
        self._helicarrier_check_uid = None   # 소진 뒤 할인 반영을 확인할 헬리캐리어 uid
        self._discard_pile_tried = set()  # prompt id
        self._snapshot_field_checked = False
        self._mulligan_sent = False
        self._img_checked_at = -1
        self.last_covered = None
        self.data_dir = pathlib.Path(tempfile.mkdtemp(prefix="mc_bot_data_"))
        LOG_DIR.mkdir(parents=True, exist_ok=True)
        self.bridge = BridgeProc(dn, self.data_dir, LOG_DIR / f"{self.name}.stderr.log")
        self.page = browser.new_page(viewport={"width": 852, "height": 393},
                                     device_scale_factor=2, is_mobile=True, has_touch=True)
        self.page.on("pageerror", lambda e: self._js_error("pageerror: " + str(e)))
        self.page.on("console", self._console)
        self.page.expose_function("__mcSend", self._from_js)
        self.page.add_init_script(
            "window.webkit = { messageHandlers: { mc: { postMessage: function (s) {"
            "  window.__mcSend(s); } } } };")

    # ── 입출력 ──────────────────────────────────────────────────────────────
    def _from_js(self, s):
        self.last_cmd = s
        self.bridge.send(s)

    def _console(self, m):
        if m.type != "error":
            return
        # ui/ 토큰·심볼·자원 에셋이 없는 환경에서는 그 그림 로드 실패가 콘솔 오류로 뜬다.
        # 에셋이 있는 환경 기준으로는 실패지만, 여기서는 깨진 ui 이미지로 따로 센다.
        loc = ""
        try:
            loc = (m.location or {}).get("url", "") or ""
        except Exception:
            pass
        if "/ui/" in loc and self.asset_counts.get("ui", 0) == 0:
            self.broken_ui_imgs.add(loc.rsplit("/", 3)[-3] + "/" + loc.rsplit("/", 1)[-1]
                                     if loc.count("/") >= 3 else loc)
            return
        # 에셋 폴더 자체가 없는 환경에서는 그림/사운드 로드 실패를 JS 에러로 세지 않는다
        # (깨진 이미지는 check_broken_imgs 가 따로 보고한다).
        for seg, key in (("/cards/", "cards"), ("/portraits/", "portraits"),
                         ("/sounds/", "sounds")):
            if seg in loc and self.asset_counts.get(key, 0) == 0:
                return
        self._js_error("console: " + m.text + (f" ({loc})" if loc else ""))

    def _js_error(self, msg):
        self.js_errors.append(msg)
        self._save_failure("js-error", msg)

    def _save_failure(self, kind, detail):
        try:
            (LOG_DIR / f"{self.name}-{kind}.json").write_text(json.dumps({
                "detail": detail, "lastCmd": self.last_cmd,
                "lastSnapshot": self.last_snap,
            }, ensure_ascii=False, indent=1), encoding="utf-8")
        except Exception:
            pass

    def pump(self, wait_ms=60):
        """브릿지 stdout 큐를 비워 화면(MC.recv)으로 전달한다. 전달한 메시지 수 반환."""
        deadline = time.time() + wait_ms / 1000.0
        n = 0
        while True:
            timeout = max(0.0, deadline - time.time())
            try:
                line = self.bridge.q.get(timeout=timeout)
            except queue.Empty:
                break
            if line is None:
                break
            n += 1
            try:
                obj = json.loads(line)
            except Exception:
                self.errors.append(f"브릿지가 JSON 아닌 줄 출력: {line[:200]}")
                continue
            t = obj.get("t")
            self.msg_types.append(t)
            if t == "snapshot":
                self.snapshots += 1
                self.last_snap = obj
                self._check_snapshot_fields(obj)
                self._check_helicarrier_discount(obj)
                self.max_round_seen = max(self.max_round_seen, obj.get("round") or 0)
                if obj.get("gameOver"):
                    self.game_over = (bool(obj.get("win")), obj.get("endReason") or "")
            elif t == "prompt":
                self.prompts += 1
                self.last_prompt = obj
                sig = (obj.get("title"), tuple(o.get("label") for o in obj.get("options") or []))
                if sig == self.last_prompt_sig:
                    self.prompt_repeat += 1
                else:
                    self.last_prompt_sig = sig
                    self.prompt_repeat = 1
            elif t == "pay":
                self.pays += 1
                self.last_pay = obj
            elif t == "gameover":
                self.game_over = (bool(obj.get("win")), obj.get("reason") or "")
            elif t == "startFail":
                self.start_fail = obj.get("message") or "startFail"
            elif t == "error":
                self.errors.append("브릿지 error: " + str(obj.get("message"))[:300])
                self._save_failure("bridge-error", str(obj.get("message")))
            try:
                self.page.evaluate("o => MC.recv(o)", line)
            except Exception as e:
                self._js_error("MC.recv 평가 실패: " + str(e)[:300])
            if time.time() >= deadline and self.bridge.q.empty():
                break
        if n:
            self.last_progress = time.time()
        return n

    def _check_snapshot_fields(self, snap):
        """할인 반영 비용/영능/카운터 필드가 스냅샷에 실려 오는지 한 번 확인한다."""
        if self._snapshot_field_checked or not snap.get("loaded"):
            return
        hand = snap.get("hand") or []
        if not hand:
            return
        self._snapshot_field_checked = True
        missing = []
        for c in hand:
            for f in ("effectiveCost", "canAfford", "availableResources"):
                if f not in c:
                    missing.append(f"hand[].{f}")
        if "heroPowerAvailable" not in snap:
            missing.append("heroPowerAvailable")
        for zone in ("upgrades", "supports", "allies"):
            for c in snap.get(zone) or []:
                if "counters" not in c:
                    missing.append(f"{zone}[].counters")
        hero = snap.get("hero") or {}
        for c in hero.get("attachments") or []:
            if "counters" not in c:
                missing.append("hero.attachments[].counters")
        if missing:
            self.errors.append("스냅샷 필드 누락: " + ", ".join(sorted(set(missing))))

    def _check_helicarrier_discount(self, snap):
        """헬리캐리어를 소진한 뒤 스냅샷 손패 effectiveCost 에 할인이 보이는지 확인."""
        uid = self._helicarrier_check_uid
        if not uid or not snap.get("loaded"):
            return
        heli = [c for c in snap.get("supports") or [] if c.get("uid") == uid]
        if not heli or not heli[0].get("exhausted"):
            return   # 아직 활성화 전(펼침 창/대상 선택 중)
        if snap.get("pendingId"):
            return   # 할인 대상 플레이어 선택 프롬프트 대기 중 — 보너스 적용 전
        self._helicarrier_check_uid = None
        hand = snap.get("hand") or []
        discounted = [c for c in hand if (c.get("cost") or 0) >= 1
                      and c.get("effectiveCost") is not None
                      and c["effectiveCost"] < c["cost"]]
        self.helicarrier_discount_checks += 1
        if hand and not discounted:
            self.errors.append(
                "헬리캐리어 소진 뒤에도 손패 effectiveCost 에 할인 미반영: "
                + json.dumps([(c.get("name"), c.get("cost"), c.get("effectiveCost"))
                              for c in hand], ensure_ascii=False))

    def wait_settle(self, max_s=4.0):
        """명령 뒤 브릿지 메시지가 잦아들 때까지 기다린다(옛 스냅샷으로 다음 행동을 하지 않게)."""
        deadline = time.time() + max_s
        quiet = 0
        got_any = False
        while time.time() < deadline:
            n = self.pump(25)
            if n:
                got_any = True
                quiet = 0
            else:
                quiet += 1
                if got_any and quiet >= 1:
                    return
                if not got_any and quiet >= 3:
                    return

    def wait_until(self, cond, timeout=20.0, what="조건"):
        deadline = time.time() + timeout
        while time.time() < deadline:
            self.pump(80)
            try:
                if cond():
                    return True
            except Exception:
                pass
            if self.bridge.dead:
                break
        self.errors.append(f"{what} 대기 시간 초과({timeout:.0f}s)")
        return False

    # ── 클릭 도우미 ─────────────────────────────────────────────────────────
    def click(self, selector, timeout=800):
        """중심점이 다른 요소에 가려졌는지 확인한 뒤 실제 마우스 클릭한다.

        Playwright 의 click() 은 애니메이션 안정화를 기다려 판당 수십 초가 걸리므로,
        가림 검사(elementFromPoint)로 클릭 가능 여부를 대신 확인하고 바로 누른다.
        가려져 있으면 False — 그 자체가 UI 버그 신호라 폴백으로 숨기지 않는다.
        단, 메뉴 타일처럼 스크롤 영역 밖에 있는 요소는 스크롤 후 다시 본다.
        """
        for attempt in range(2):
            info = self.page.evaluate(
                """s => { const e = document.querySelector(s); if (!e) return null;
                   const r = e.getBoundingClientRect();
                   if (r.width === 0 || r.height === 0) return {hidden:true};
                   const x = r.x + r.width / 2, y = r.y + r.height / 2;
                   const top = document.elementFromPoint(x, y);
                   const ok = !!top && (top === e || e.contains(top));
                   return {x:x, y:y, ok:ok, vw:innerWidth, vh:innerHeight,
                           top: top ? (top.id || top.className || top.tagName) : null}; }""",
                selector)
            if not info or info.get("hidden"):
                return False
            if info["ok"] and 0 <= info["x"] < info["vw"] and 0 <= info["y"] < info["vh"]:
                try:
                    self.page.mouse.click(info["x"], info["y"])
                    return True
                except Exception:
                    return False
            if attempt == 0:
                # 스크롤 영역 밖일 수 있다 — 보이게 스크롤하고 한 번 더 본다.
                try:
                    self.page.evaluate(
                        "s => { const e = document.querySelector(s);"
                        " if (e) e.scrollIntoView({block:'center', inline:'center'}); }", selector)
                    self.page.wait_for_timeout(60)
                    continue
                except Exception:
                    return False
            self.last_covered = (selector, info.get("top"))
            return False
        return False

    def click_first_visible(self, selector):
        """선택자에 맞는 요소 중 중심점이 가려지지 않은 첫 요소를 누른다."""
        pts = self.page.evaluate(
            """s => [...document.querySelectorAll(s)].map(e => {
                 const r = e.getBoundingClientRect();
                 if (!r.width || !r.height) return null;
                 const x = r.x + r.width / 2, y = r.y + r.height / 2;
                 const top = document.elementFromPoint(x, y);
                 return (top && (top === e || e.contains(top))) ? {x:x, y:y} : null;
               }).filter(Boolean)""", selector)
        if not pts:
            return False
        try:
            self.page.mouse.click(pts[0]["x"], pts[0]["y"])
            return True
        except Exception:
            return False

    def visible(self, selector):
        return bool(self.page.evaluate(
            "s => { const e = document.querySelector(s); if (!e) return false;"
            " const r = e.getBoundingClientRect(); const cs = getComputedStyle(e);"
            " return r.width > 0 && r.height > 0 && cs.display !== 'none' && cs.visibility !== 'hidden'; }",
            selector))

    def sheet_on(self, selector):
        return bool(self.page.evaluate(
            "s => { const e = document.querySelector(s); return !!e && e.classList.contains('on'); }",
            selector))

    def check_broken_imgs(self):
        try:
            srcs = self.page.evaluate(
                "() => [...document.images].filter(i => i.complete && i.naturalWidth === 0 && i.src)"
                " .map(i => i.getAttribute('src') || i.src)")
        except Exception:
            return
        for s in srcs or []:
            if "/ui/" in s or s.startswith("ui/"):
                self.broken_ui_imgs.add(s)
            else:
                self.broken_imgs.add(s)

    # ── 메뉴 흐름 ───────────────────────────────────────────────────────────
    def click_retry(self, selector, tries=6):
        for _ in range(tries):
            if self.click(selector):
                return True
            self.pump(250)
        return False

    def start(self):
        self.page.goto((WEB_OUT / "index.html").as_uri())
        if not self.wait_until(lambda: self.visible("[data-act='start-menu']"), 20, "타이틀"):
            return False
        mode_sel = f"[data-act='mode'][data-mode='{self.mode}']"
        # 타이틀 → 모드 선택 전환이 실제로 됐는지(버튼이 가려지지 않았는지)까지 확인한다
        for _ in range(8):
            self.click_retry("[data-act='start-menu']", tries=2)
            self.pump(300)
            uncovered = self.page.evaluate(
                """s => { const e = document.querySelector(s); if (!e) return false;
                     const r = e.getBoundingClientRect(); if (!r.width) return false;
                     const top = document.elementFromPoint(r.x + r.width / 2, r.y + r.height / 2);
                     return !!top && (top === e || e.contains(top)); }""", mode_sel)
            if uncovered:
                break
        if not self.click_retry(mode_sel):
            self.errors.append("모드 버튼을 누르지 못함 / 가림: " + str(self.last_covered))
            try:
                self.page.screenshot(path=str(LOG_DIR / f"{self.name}-startfail.png"))
            except Exception:
                pass
            return False
        if not self.wait_until(lambda: self.visible(".screen.setup"), 10, "셋업 화면"):
            return False
        # 영웅 선택 (DUO 는 누를 때마다 1P → 2P)
        if not self.click_retry(f"[data-act='hero'][data-key='{self.hero}']"):
            self.errors.append(f"영웅 타일 없음: {self.hero}")
            return False
        self.pump(150)
        if self.mode == 2:
            if not self.click_retry(f"[data-act='hero'][data-key='{self.hero2}']"):
                self.errors.append(f"2P 영웅 타일 없음: {self.hero2}")
                return False
            self.pump(150)
        if not self.click_retry(f"[data-act='scenario'][data-key='{self.scenario}']"):
            self.errors.append(f"시나리오 타일 없음: {self.scenario}")
            return False
        self.pump(250)
        for _ in range(6):
            sel = self.page.evaluate(
                "() => { const e = document.querySelector('[data-act=\"scenario\"].on');"
                " return e ? e.dataset.key : ''; }")
            if sel == self.scenario:
                break
            self.click_retry(f"[data-act='scenario'][data-key='{self.scenario}']")
            self.pump(250)
        if not self.click_retry("[data-act='next']"):
            self.errors.append("다음 버튼을 누르지 못함")
            return False
        self.pump(250)
        if not self.click_retry("[data-act='gostart']"):
            self.errors.append("게임 시작 버튼을 누르지 못함")
            return False
        # 셋업 중 선택 창이 뜰 수 있어 응답하면서 스냅샷을 기다린다
        deadline = time.time() + 60
        ok = False
        while time.time() < deadline:
            self.pump(80)
            # 셋업 중 스냅샷(멀리건 전)에 행동하면 멀리건보다 명령이 먼저 큐에 쌓인다.
            # 멀리건 스냅샷/창이 뜰 때까지 기다린다.
            if self.start_fail or self.sheet_on("#mullSheet") or (
                    self.last_snap is not None and self.last_snap.get("mulligan")):
                ok = True
                break
            if self.sheet_on("#promptSheet") or self.sheet_on("#paySheet") \
                    or self.bar_on("#payBar") or self.bar_on("#defendBar") \
                    or self.sheet_on("#reveal"):
                try:
                    self.act_once()
                except Exception:
                    pass
        if not ok:
            self.errors.append("게임 시작 스냅샷 대기 시간 초과(60s)")
        if self.start_fail:
            self.errors.append("시작 거절: " + self.start_fail)
            return False
        if not ok:
            try:
                self.page.screenshot(path=str(LOG_DIR / f"{self.name}-startfail.png"))
            except Exception:
                pass
            self.errors.append("마지막 명령: " + self.last_cmd[:160] + " / 받은 메시지: " + ",".join(self.msg_types[-12:]))
        return ok

    # ── 현재 UI(결제 바·방어 바·탭 진행) 도우미 ─────────────────────────────
    def bar_on(self, selector):
        return bool(self.page.evaluate(
            "s => { const e = document.querySelector(s);"
            " return !!e && e.classList.contains('on'); }", selector))

    def empty_point(self):
        """지불 취소용 빈 공간 좌표 — 버튼/카드/결제 바/더미가 아닌 지점을 찾는다."""
        return self.page.evaluate(
            """() => {
              for (let y = 20; y < innerHeight - 10; y += 18) {
                for (let x = 20; x < innerWidth - 10; x += 24) {
                  const el = document.elementFromPoint(x, y);
                  if (!el || !el.closest) continue;
                  if (el.closest('button') || el.closest('[data-uid]') ||
                      el.closest('#payBar') || el.closest('#defendBar') ||
                      el.closest('#upgradePile') || el.closest('#supportPile') ||
                      el.closest('.sheet') || el.closest('#modal') ||
                      el.closest('#promptSheet') || el.closest('#fanOverlay')) continue;
                  return {x: x, y: y};
                }
              }
              return null;
            }""")

    def handle_pay(self):
        """결제 바(#payBar) 처리.

        판당 첫 결제는 빈 공간을 탭해 취소해 본다(지불 취소 먹통 회귀 검사).
        취소 뒤에는 결제 바가 닫히고 새 스냅샷이 와야 하며, 그 뒤 다른 행동이
        가능해야 한다(같은 카드는 attempted 라 다시 내지 않는다).
        나머지는 자원 카드를 직접 골라 [지불]을 누른다.
        """
        pay = self.last_pay or {}
        if not self._pay_cancel_done and (pay.get("cost") or 0) > 0:
            pt = self.empty_point()
            if pt:
                self._pay_cancel_done = True
                self._pay_cancel_pending = {"pay_id": pay.get("id"),
                                            "snapshots": self.snapshots,
                                            "at": time.time()}
                self.page.mouse.click(pt["x"], pt["y"])
                self.pump(250)
                self.pay_cancels += 1
                if self.bar_on("#payBar"):
                    self.errors.append(
                        "지불 취소 먹통: 빈 공간 탭 뒤에도 결제 바가 닫히지 않음 "
                        f"(pay id={pay.get('id')} title={pay.get('title')})")
                    self._save_failure("pay-cancel-stuck", json.dumps(pay, ensure_ascii=False))
                return True
        # 자원 선택: 요구 종류(requireMix/에너지/육체)를 먼저 채우고 총액을 맞춘다.
        need = pay.get("minAmount") if pay.get("openAmount") else pay.get("cost")
        need = max(1, need or 0) if pay.get("openAmount") else max(0, need or 0)
        opts = [o for o in (pay.get("options") or []) if (o.get("value") or 0) > 0]
        # 같은 uid 는 한 번만 토글된다(첫 옵션 기준) — uid 단위로 추린다.
        by_uid = {}
        extras = []
        for o in opts:
            if o.get("uid"):
                by_uid.setdefault(o["uid"], o)
            else:
                extras.append(o)
        pool = list(by_uid.values()) + extras
        want_types = []
        for ch in (pay.get("requireMix") or ""):
            want_types.append({"e": "energy", "m": "mental", "p": "physical"}.get(ch, "wild"))
        if pay.get("requireEnergy"):
            want_types.append("energy")
        if pay.get("requirePhysical"):
            want_types += ["physical"] * max(1, pay.get("physicalNeeded") or 1)
        chosen, total = [], 0
        for wt in want_types:
            cand = [o for o in pool if o not in chosen and o.get("type") in (wt, "wild")]
            cand.sort(key=lambda o: (o.get("type") != wt, o.get("value") or 0))
            if cand:
                chosen.append(cand[0])
                total += cand[0].get("value") or 0
        for o in sorted([o for o in pool if o not in chosen],
                        key=lambda o: o.get("value") or 0):
            if total >= need:
                break
            chosen.append(o)
            total += o.get("value") or 0
        hero_uid = (self.last_snap or {}).get("hero", {}).get("uid")
        for o in chosen:
            uid = o.get("uid")
            clicked = False
            if uid and uid == hero_uid:
                clicked = self.click("#heroBtn")
            elif uid:
                clicked = (self.click(f"#fanRow .hcard[data-uid='{uid}']")
                           or self.click(f".stackcard.payable[data-uid='{uid}']")
                           or self.click_first_visible(f"[data-uid='{uid}'].payable")
                           or self.click(f"#pbExtras .pb-extra[data-i='{o.get('i')}']"))
            else:
                clicked = self.click(f"#pbExtras .pb-extra[data-i='{o.get('i')}']")
            if clicked:
                self.pump(80)
        # 모자라면 아직 안 고른 payable 카드를 더 누른다.
        for _ in range(8):
            if not self.page.evaluate(
                    "() => { const b = document.querySelector('#pbOk');"
                    " return !!b && b.disabled; }"):
                break
            if not self.click_first_visible(
                    "#fanRow .hcard.payable:not(.pay-selected):not(.pay-playing)"):
                if not self.click_first_visible(".pb-extra:not(.on)"):
                    break
            self.pump(80)
        pb_disabled = self.page.evaluate(
            "() => { const b = document.querySelector('#pbOk');"
            " return !b || b.disabled; }")
        if not pb_disabled and self.click("#pbOk"):
            self.pay_manual += 1
            return True
        # 고른 자원이 화면에 없는 경우(다른 플레이어 대납 등)는 빈 공간 취소로 빠져나온다.
        dom_uids = self.page.evaluate(
            "() => [...document.querySelectorAll('[data-uid]')]"
            ".map(e => e.dataset.uid)")
        if chosen and all(o.get("uid") and o["uid"] not in dom_uids for o in chosen):
            pt = self.empty_point()
            if pt:
                self.page.mouse.click(pt["x"], pt["y"])
                self.pump(200)
                self.pay_cancels += 1
                return True
        # 여기까지 왔으면 결제 UI 로는 못 낸다 — 기록하고 빈 공간 취소로 빠져나온다.
        self.errors.append(
            "결제 바에서 지불 버튼을 누르지 못함 "
            f"(title={pay.get('title')} cost={pay.get('cost')} need={need} "
            f"options={len(opts)} chosen={len(chosen)} total={total})")
        self._save_failure("pay-stuck", json.dumps(pay, ensure_ascii=False))
        pt = self.empty_point()
        if pt:
            self.page.mouse.click(pt["x"], pt["y"])
            self.pump(200)
            return True
        return False

    def handle_defense(self):
        """방어 바 — 영웅/동료 카드를 직접 터치해 방어한다(없으면 [맞는다])."""
        for sel in ("#heroBtn.defendable", "#allyRow .defendable"):
            if self.click_first_visible(sel):
                self.defense_taps += 1
                self.pump(150)
                return True
        if self.click("#defendBar .db-take"):
            self.pump(150)
            return True
        if self.click_first_visible(".defendable"):
            self.defense_taps += 1
            self.pump(150)
            return True
        return False

    # ── 한 번의 행동 결정 ───────────────────────────────────────────────────
    def act_once(self):
        """화면 상태에서 다음 행동 하나를 수행한다. 행동했으면 True."""
        snap = self.last_snap or {}

        # 게임 종료
        if self.sheet_on("#overSheet") or self.game_over:
            return False

        # 부스트/카드 공개 — 탭해야 다음 단계(방어 선택 등)로 넘어간다
        if self.sheet_on("#reveal"):
            pt = self.empty_point()
            try:
                self.page.mouse.click(pt["x"], pt["y"]) if pt else self.page.mouse.click(426, 150)
            except Exception:
                return False
            self.reveal_taps += 1
            self.pump(200)
            return True

        # 방어 선택 — 하단 방어 바 + 보드 카드 직접 터치
        if self.bar_on("#defendBar"):
            return self.handle_defense()

        # 결제 — 하단 결제 바(#payBar). 옛 #paySheet 는 더 이상 열리지 않는다.
        if self.bar_on("#payBar"):
            return self.handle_pay()
        if self.sheet_on("#paySheet"):
            if self.click("#payAuto"):
                return True
            return self.click("#payOk")

        # 선택 창
        if self.sheet_on("#promptSheet"):
            # 조우 알람/확인만 있는 알람 — 확인 버튼 없이 화면 탭으로 넘어간다
            if self.page.evaluate(
                    "() => document.querySelector('#promptSheet')"
                    ".classList.contains('tap-advance')"):
                try:
                    self.page.mouse.click(426, 120)
                except Exception:
                    return False
                self.encounter_taps += 1
                self.pump(200)
                return True
            pr_title = (self.page.text_content("#prTitle") or "").strip()
            if pr_title == "손패 버림":
                return self.click("#prOk")   # 아무것도 고르지 않은 [넘기기] — 선택 버림은 봇이 하지 않는다
            if pr_title == "손패 초과 버림":
                # 초과분만큼 골라야 [버린다]가 눌린다
                for o in self.page.query_selector_all("#prOpts .mcopt:not([disabled])"):
                    if self.page.evaluate("() => !document.querySelector('#prOk').disabled"):
                        break
                    try:
                        o.click(timeout=1000)
                    except Exception:
                        pass
                    self.pump(60)
                return self.click("#prOk")
            # 반응 창의 취소 버튼(.reaction-cancel)은 data-i 가 없어 제외한다
            opts = [o for o in self.page.query_selector_all(
                        "#prOpts .mcopt:not([disabled])")
                    if o.get_attribute("data-i") is not None]
            multi = self.visible("#prOk")
            if opts:
                labels = [(o.inner_text() or "").strip() for o in opts]
                # 취소성 선택지는 다른 게 있으면 피한다.
                # 정리1D — 39065 규칙 찾아보기 선언은 봇이 하지 않는다(봇은 규칙을 찾아보지 않음).
                cand = [i for i, l in enumerate(labels)
                        if not any(k in l for k in ("취소", "하지 않", "안 함", "건너뛰",
                                                    "규칙을 찾아봤다"))]
                if not cand and any("규칙을 찾아봤다" in l for l in labels):
                    # 선언만 눌릴 수 있으면 선언하지 않고 그만둔다(취소 버튼).
                    if self.click_first_visible("#prOpts .reaction-cancel"):
                        self.pump(150)
                        return True
                    if self.visible("#prCancel"):
                        return self.click("#prCancel")
                # 플레이어 선택(헬리캐리어 할인 대상 등)은 현재 플레이어를 고른다.
                pr_opts = (self.last_prompt or {}).get("options") or []
                by_i = {o.get("i"): o for o in pr_opts}
                mine = [i for i in cand
                        if by_i.get(int(opts[i].get_attribute("data-i")), {})
                        .get("playerIndex") == snap.get("activePlayer")]
                if mine:
                    cand = mine
                pick = self.rng.choice(cand) if cand else 0
                try:
                    opts[pick].click(timeout=2000)
                except Exception:
                    self.click("#prOpts .mcopt[data-i='"
                               f"{opts[pick].get_attribute('data-i')}']")
                self.pump(120)
                if multi:
                    self.click("#prOk")
                return True
            if multi:
                return self.click("#prOk")
            # 선택지가 전부 비활성이면 취소로 빠져나온다
            # (반응 창 레이아웃에서는 취소가 .reaction-cancel 버튼으로 따로 뜬다)
            if self.click_first_visible("#prOpts .reaction-cancel"):
                self.pump(150)
                return True
            if self.visible("#prCancel"):
                return self.click("#prCancel")
            if not any("선택 창에 누를 선택지가 없음" in e for e in self.errors):
                self.errors.append("선택 창에 누를 선택지가 없음: " +
                                   (self.page.text_content("#prTitle") or "") +
                                   " / prompt=" + json.dumps(self.last_prompt, ensure_ascii=False)[:600])
                self._save_failure("prompt-no-options", json.dumps(self.last_prompt, ensure_ascii=False))
            return False

        # 카드 확대 창 — 사용/공격 등 primary, 없으면 닫기
        if self.sheet_on("#modal"):
            if self.click("#modalActs .primary:not([disabled])"):
                return True
            pt = self.page.evaluate(
                """() => { const g = [...document.querySelectorAll('#modalActs .ghost:not([disabled])')]
                     .find(e => e.textContent.trim() === '닫기');
                   if (!g) return null; const r = g.getBoundingClientRect();
                   const x = r.x + r.width / 2, y = r.y + r.height / 2;
                   const top = document.elementFromPoint(x, y);
                   return (top && (top === g || g.contains(top))) ? {x:x, y:y} : null; }""")
            if pt:
                self.page.mouse.click(pt["x"], pt["y"])
                return True
            try:
                self.page.mouse.click(24, 24)
                return True
            except Exception:
                return False

        # 대상 지정 — 금색 테두리(.targetable) 카드를 직접 탭한다.
        # (엔진 대상 프롬프트와 영웅/동료 조준 모두 이 표시를 쓴다. 옛 #hint 는 안 뜬다.)
        if self.page.evaluate("() => !!document.querySelector('.targetable')"):
            # 버리기 대상이 업그레이드/서포트 더미 카드면 더미를 탭해 펼치는 경로를 먼저 밟는다.
            pr = self.last_prompt or {}
            pile_uids = {c.get("uid"): "#upgradePile" for c in snap.get("upgrades") or []}
            pile_uids.update({c.get("uid"): "#supportPile"
                              for c in snap.get("supports") or []})
            discard_opts = [o for o in pr.get("options") or []
                            if o.get("enabled") and o.get("uid") in pile_uids]
            is_discard = any(k in (pr.get("title") or "") + (pr.get("message") or "")
                             for k in ("버릴", "버린다", "버려"))
            if discard_opts and is_discard and pr.get("id") not in self._discard_pile_tried:
                self._discard_pile_tried.add(pr.get("id"))
                self.discard_pile_taps += 1
                pile = pile_uids[discard_opts[0]["uid"]]
                if self.click(pile):
                    self.pump(250)
                    # 펼침 창이 열렸으면 다음 행동에서 그 카드를 탭한다.
                    # 안 열렸으면 아래 targetable 탭으로 이어진다.
                    if self.sheet_on("#fanOverlay"):
                        return True
            if self.sheet_on("#fanOverlay"):
                # 펼침 창 안 카드 중 프롬프트 선택지와 uid 가 맞는 카드를 탭한다
                # (펼침 카드는 새로 그려져 .targetable 표시가 없을 수 있다).
                opt_uids = {o.get("uid") for o in pr.get("options") or []
                            if o.get("enabled") and o.get("uid")}
                for uid in opt_uids:
                    if self.click(f"#fanCards .fan-card[data-uid='{uid}']"):
                        self.target_taps += 1
                        self.pump(150)
                        return True
                if self.click_first_visible("#fanCards .fan-card.targetable"):
                    self.target_taps += 1
                    return True
                try:
                    self.page.mouse.click(24, 24)
                    return True
                except Exception:
                    return False
            if self.click_first_visible(".targetable"):
                self.target_taps += 1
                self.pump(150)
                return True
            # 대상이 내려간 손패에 있으면 손패를 올려서 고른다
            in_hand = self.page.evaluate(
                "() => !!document.querySelector('#handDock .targetable')")
            if in_hand and not self.sheet_on("#handUp"):
                try:
                    self.page.mouse.click(426, 384)
                    self.pump(200)
                    return True
                except Exception:
                    return False
            if self.sheet_on("#handUp"):
                if self.click_first_visible("#fanRow .targetable"):
                    self.target_taps += 1
                    return True
                try:
                    self.page.mouse.click(24, 60)
                    return True
                except Exception:
                    return False
            # 더미에 겹쳐 중심을 못 누르는 대상 — UI 문제로 기록하고,
            # 판을 계속하기 위해 요소 클릭으로만 복구한다(폴백 횟수 보고).
            if discard_opts and is_discard:
                self.errors.append(
                    "버리기 대상 더미 카드 탭 실패: "
                    f"title={pr.get('title')} options="
                    f"{[o.get('label') for o in discard_opts]}")
                self._save_failure("discard-pile-tap", json.dumps(pr, ensure_ascii=False))
                try:
                    self.page.screenshot(
                        path=str(LOG_DIR / f"{self.name}-discard-pile-tap.png"))
                except Exception:
                    pass
                uid = discard_opts[0]["uid"]
                self.page.evaluate(
                    "u => { const e = document.querySelector("
                    "'.targetable[data-uid=\"' + u + '\"]'); if (e) e.click(); }", uid)
                self.fallback_clicks += 1
                self.pump(200)
                return True
            pt = self.empty_point()
            if pt:
                self.page.mouse.click(pt["x"], pt["y"])   # 취소 가능한 대상 지정이면 취소
                self.pump(150)
                return True
            return False

        # 펼친 더미 — 카드 탭해 바로 사용(활성화 가능 카드만 펼쳐진다)
        if self.sheet_on("#fanOverlay"):
            if self._helicarrier_pending_uid:
                uid = self._helicarrier_pending_uid
                self._helicarrier_pending_uid = None
                if self.click(f"#fanCards .fan-card[data-uid='{uid}']"):
                    self.pump(200)
                    return True
            cards = self.page.query_selector_all("#fanCards .fan-card")
            for c in cards:
                uid = c.get_attribute("data-uid")
                key = f"fan:{uid}"
                if key in self.attempted:
                    continue
                self.attempted.add(key)
                if self.click(f"#fanCards .fan-card[data-uid='{uid}']"):
                    return True
                continue
            try:
                self.page.mouse.click(24, 24)
                return True
            except Exception:
                return False

        # 목록 시트 — 닫기
        if self.sheet_on("#listSheet"):
            return self.click("#listClose")

        # 멀리건 — 엔진이 답을 기다리는 창(선택/결제/방어)보다 뒤에 둔다.
        # (멀리건 창이 떠 있는 채로 선택 창이 겹치면 선택 창부터 답해야 한다.)
        if self.sheet_on("#mullSheet"):
            if self._mulligan_sent:
                return False   # 이미 보냈다 — 엔진 스냅샷을 기다린다
            tabs = self.page.query_selector_all("#mullTabs button")
            if len(tabs) > 1 and "mull-tab2" not in self.attempted:
                self.attempted.add("mull-tab2")
                try:
                    tabs[1].click(timeout=2000)
                except Exception:
                    pass
                self.pump(120)
            if self.click("#mullOk"):
                self._mulligan_sent = True
                return True
            return False
        if snap.get("mulligan"):
            return False   # 멀리건 스냅샷인데 창이 아직 안 떴다 — 행동하지 않는다

        if snap.get("phase") != "Player":
            return False

        # 턴이 바뀌면 시도 기록 초기화 (DUO 는 activePlayer 도 본다)
        turn_key = (snap.get("round"), snap.get("activePlayer"))
        if turn_key != self.turn_key:
            self.turn_key = turn_key
            self.attempted = {a for a in self.attempted if a.startswith("mull")}
            self.actions_this_turn = 0

        if self.actions_this_turn >= 14:
            return self.end_turn()

        # 1) 일상 형태면 전환
        if not snap.get("heroForm") and "flip" not in self.attempted:
            self.lower_hand()
            self.attempted.add("flip")
            self.actions_this_turn += 1
            if self.click("#flipBtn"):
                return True
            # 버튼이 비활성/숨김이면 다음 행동으로 넘어간다(먹통으로 세지 않음)

        # 1.5) 헬리캐리어 소진 할인 — 낼 카드가 있을 때 먼저 소진하고,
        #      스냅샷 effectiveCost 에 할인이 반영됐는지 확인한다.
        hand = snap.get("hand") or []
        heli = [c for c in snap.get("supports") or []
                if c.get("code") in ("01092", "10024", "29026", "59033")
                and c.get("activatable") and not c.get("exhausted")]
        payable_hand = [c for c in hand if c.get("playable")
                        and (c.get("effectiveCost") or 0) >= 1
                        and f"play:{c.get('uid')}" not in self.attempted]
        if heli and payable_hand and "helicarrier" not in self.attempted:
            self.attempted.add("helicarrier")
            self.actions_this_turn += 1
            self.lower_hand()
            uid = heli[0].get("uid")
            self._helicarrier_pending_uid = uid
            clicked = (self.click(f"#supportPile .stackcard[data-uid='{uid}']")
                       or self.click("#supportPile"))
            if clicked:
                self.helicarrier_activations += 1
                # 할인 반영 확인은 스냅샷이 올 때 한다(대상 선택 프롬프트/펼침 창 경유 포함).
                self._helicarrier_check_uid = uid
                self.pump(300)
                return True
            self._helicarrier_pending_uid = None

        # 2) 낼 수 있는 손패 (지불 가능 여부 canAfford 가 있으면 그것까지 본다 —
        #    자원 부족 알람만 뜨는 카드를 반복 탭하지 않기 위해서)
        for c in hand:
            if (c.get("playable") and c.get("canAfford", True)
                    and f"play:{c.get('uid')}" not in self.attempted):
                self.attempted.add(f"play:{c.get('uid')}")
                self.actions_this_turn += 1
                if not self.sheet_on("#handUp"):
                    dock = self.page.query_selector("#peekFan .dockcard")
                    if dock:
                        try:
                            dock.click(timeout=2000)
                        except Exception:
                            pass
                        self.pump(200)
                if self.click(f"#fanRow .hcard[data-uid='{c.get('uid')}']"):
                    self.pump(200)
                    return True
                return False

        # 3) 동료 공격/저지
        self.lower_hand()
        for c in snap.get("allies") or []:
            if not c.get("exhausted") and f"ally:{c.get('uid')}" not in self.attempted:
                self.attempted.add(f"ally:{c.get('uid')}")
                self.actions_this_turn += 1
                if self.click(f"#allyRow [data-uid='{c.get('uid')}']"):
                    self.pump(200)
                    return True
                return False

        # 4) 업그레이드/서포트 더미 펼치기 (활성화 가능한 게 있을 때만)
        self.lower_hand()
        for pile, cards in (("#upgradePile", snap.get("upgrades") or []),
                            ("#supportPile", snap.get("supports") or [])):
            if any(c.get("activatable") for c in cards) and f"pile:{pile}" not in self.attempted:
                self.attempted.add(f"pile:{pile}")
                self.actions_this_turn += 1
                if self.click(pile):
                    self.pump(200)
                    return True
                return False

        # 5) 영웅 기본 행동 — 영웅 탭 → 빌런(또는 경호 하수인) 탭
        self.lower_hand()
        if snap.get("heroForm") and not snap.get("heroExhausted") and "aim" not in self.attempted:
            self.attempted.add("aim")
            self.actions_this_turn += 1
            if self.click("#heroBtn"):
                self.pump(200)
                guard = [m for m in (snap.get("minions") or []) if m.get("guard")]
                if guard:
                    self.click(f"#minionRow [data-uid='{guard[0].get('uid')}']")
                elif not self.click("#villainBtn"):
                    # 다중 빌런 등 — 빛나는 대상 아무거나
                    t = self.page.query_selector(".targetable")
                    if t:
                        try:
                            t.click(timeout=2000)
                        except Exception:
                            pass
                self.pump(200)
                return True
            return False

        # 6) 영웅 능력 한 번 (현재 폼에 영능이 없으면 버튼이 숨겨지므로 건너뛴다)
        self.lower_hand()
        if "power" not in self.attempted and snap.get("heroPowerAvailable", True):
            self.attempted.add("power")
            self.actions_this_turn += 1
            if self.click("#powerBtn"):
                self.pump(200)
                return True

        # 7) 더 할 게 없으면 턴 종료
        return self.end_turn()

    def lower_hand(self):
        if self.sheet_on("#handUp"):
            try:
                self.page.mouse.click(60, 40)
            except Exception:
                pass
            self.pump(150)

    def end_turn(self):
        self.actions_this_turn = 0
        # 손패가 올라와 있으면 바깥 탭으로 내린 뒤 종료
        if self.sheet_on("#handUp"):
            try:
                self.page.mouse.click(60, 40)
            except Exception:
                pass
            self.pump(150)
        return self.click("#endTurnBtn")

    # ── 실행 ────────────────────────────────────────────────────────────────
    def run(self, time_cap=240):
        t0 = time.time()
        result = "실패"
        try:
            if not self.start():
                return self._report(t0, result)
            deadline = t0 + time_cap
            stall_since = time.time()
            last_sig = None
            while time.time() < deadline:
                got = self.pump(20)
                if self.game_over or self.sheet_on("#overSheet"):
                    win, reason = self.game_over or (False, "")
                    result = f"종료({'승리' if win else '패배'}: {reason})"
                    break
                if self.max_round_seen > self.max_rounds:
                    result = f"라운드 제한 도달({self.max_rounds})"
                    break
                if self.prompt_repeat >= 20:
                    self.errors.append(f"동일 프롬프트 {self.prompt_repeat}회 반복: {self.last_prompt_sig}")
                    self._save_failure("prompt-loop", str(self.last_prompt_sig))
                    break
                if self.js_errors:
                    self.errors.append("JS 에러: " + self.js_errors[0][:300])
                    break
                if self.bridge.dead:
                    self.errors.append("브릿지 프로세스가 종료됨 (stderr 로그 확인)")
                    break

                # 지불 취소 뒤 새 스냅샷이 오면 먹통이 아닌 것으로 확인 완료
                if self._pay_cancel_pending:
                    if self.snapshots > self._pay_cancel_pending["snapshots"]:
                        self._pay_cancel_pending = None
                    elif time.time() - self._pay_cancel_pending["at"] > 10:
                        self.errors.append(
                            "지불 취소 먹통: 취소 탭 뒤 10초간 새 스냅샷 없음 "
                            f"(pay id={self._pay_cancel_pending['pay_id']})")
                        self._pay_cancel_pending = None
                        break

                snap = self.last_snap or {}
                try:
                    dom_sig = self.page.evaluate(
                        "() => [...document.querySelectorAll('.on')]"
                        ".map(e => e.id).filter(Boolean).sort().join(',')")
                except Exception:
                    dom_sig = ""
                sig = (snap.get("round"), snap.get("activePlayer"), snap.get("phase"),
                       snap.get("pendingId"), self.prompts, self.pays, self.snapshots,
                       dom_sig)
                if sig != last_sig:
                    last_sig = sig
                    stall_since = time.time()

                acted = False
                if os.environ.get("BOT_DEBUG"):
                    print(f"  [dbg] r{snap.get('round')} {snap.get('phase')} pend={snap.get('pendingId')} "
                          f"snaps={self.snapshots} prompts={self.prompts} pays={self.pays} cmd={self.last_cmd[:80]}", flush=True)
                try:
                    acted = self.act_once()
                except Exception as e:
                    self.errors.append("봇 행동 예외: " + str(e)[:300])
                    break
                if acted:
                    self.wait_settle()
                else:
                    self.page.wait_for_timeout(80)
                if True:
                    if time.time() - stall_since > 15:
                        self.errors.append(
                            "교착: 15초 이상 진행 없음 "
                            f"(round={snap.get('round')} phase={snap.get('phase')} "
                            f"pendingId={snap.get('pendingId')} stage={snap.get('stage')})")
                        try:
                            dom = self.page.evaluate(
                                "() => [...document.querySelectorAll('.on')].map(e => e.id || e.className).join(',')")
                        except Exception:
                            dom = "?"
                        self.errors[-1] += f" / 열린 시트: {dom} / 마지막 명령: {self.last_cmd[:120]}"
                        self._save_failure("stall", str(sig) + " dom=" + str(dom))
                        try:
                            self.page.screenshot(path=str(LOG_DIR / f"{self.name}-stall.png"))
                        except Exception:
                            pass
                        break
                if self.snapshots >= self._img_checked_at + 20:
                    self._img_checked_at = self.snapshots
                    self.check_broken_imgs()
            else:
                self.errors.append(f"판 시간 제한({time_cap}s) 초과")
            self.check_broken_imgs()
            if self.broken_imgs:
                self.errors.append(f"깨진 이미지 {len(self.broken_imgs)}종: "
                                   + ", ".join(sorted(self.broken_imgs)[:8]))
            if not self.errors and result == "실패":
                result = f"라운드 제한 도달({self.max_rounds})"
            return self._report(t0, result)
        finally:
            try:
                self.page.close()
            except Exception:
                pass
            self.bridge.close()
            shutil.rmtree(self.data_dir, ignore_errors=True)

    def _report(self, t0, result):
        ok = not self.errors and not self.js_errors
        return {
            "name": self.name, "desc": self.desc, "ok": ok, "result": result,
            "rounds": self.max_round_seen, "seconds": round(time.time() - t0, 1),
            "prompts": self.prompts, "pays": self.pays, "snapshots": self.snapshots,
            "errors": self.errors, "jsErrors": self.js_errors,
            "brokenUiImgs": sorted(self.broken_ui_imgs),
            "fallbackClicks": self.fallback_clicks,
            "payCancels": self.pay_cancels,
            "payManual": self.pay_manual,
            "defenseTaps": self.defense_taps,
            "revealTaps": self.reveal_taps,
            "encounterTaps": self.encounter_taps,
            "targetTaps": self.target_taps,
            "discardPileTaps": self.discard_pile_taps,
            "helicarrierActivations": self.helicarrier_activations,
            "helicarrierDiscountChecks": self.helicarrier_discount_checks,
        }


def main():
    ap = argparse.ArgumentParser(description="모바일 UI·브릿지 통합 봇 테스트")
    ap.add_argument("--rounds", type=int, default=10, help="판당 최대 라운드 (기본 10)")
    ap.add_argument("--only", default="", help="쉼표로 구분한 시나리오 이름만 실행")
    ap.add_argument("--seed", type=int, default=20261216)
    ap.add_argument("--time-cap", type=int, default=240, help="판당 시간 제한(초)")
    ap.add_argument("--no-build", action="store_true", help="브릿지 재빌드 생략")
    args = ap.parse_args()

    specs = SCENARIOS
    if args.only:
        want = {s.strip() for s in args.only.split(",") if s.strip()}
        specs = [s for s in SCENARIOS if s[0] in want]
        if not specs:
            print("해당 시나리오가 없습니다:", args.only,
                  "/ 가능:", ", ".join(s[0] for s in SCENARIOS))
            return 2

    dn = str(find_dotnet() / "dotnet")
    dll = BIN_OUT / "MarvelChampionsPC.Mobile.Smoke.dll"
    srcs = list((PROJ / "MarvelChampionsPC.Mobile" / "Bridge").glob("*.cs")) + \
        [PROJ / "tools" / "mobile_bridge" / "Program.cs"]
    stale = (not dll.exists()) or any(f.stat().st_mtime > dll.stat().st_mtime for f in srcs)
    if not args.no_build and stale:
        dn = build_bridge()
    elif not dll.exists():
        dn = build_bridge()
    asset_counts = prep_web()
    ui_assets_missing = asset_counts.get("ui", 0) == 0

    try:
        from playwright.sync_api import sync_playwright
    except ModuleNotFoundError:
        # 이 작업 환경은 ~/workspace/.pwvenv 에 Playwright 가 있다 — 있으면 그걸로 재실행.
        venv_py = pathlib.Path.home() / "workspace" / ".pwvenv" / "bin" / "python"
        if venv_py.exists() and os.path.abspath(sys.executable) != str(venv_py):
            os.execv(str(venv_py), [str(venv_py), str(pathlib.Path(__file__).resolve()), *sys.argv[1:]])
        raise
    reports = []
    with sync_playwright() as p:
        browser = pw_env.launch(p)
        for i, spec in enumerate(specs):
            print(f"\n=== [{i + 1}/{len(specs)}] {spec[1]} ===")
            g = Game(browser, dn, spec, args.rounds, args.seed + i, asset_counts)
            r = g.run(time_cap=args.time_cap)
            reports.append(r)
            print(f"  {'✔ 통과' if r['ok'] else '✘ 실패'} — {r['result']} · "
                  f"라운드 {r['rounds']} · {r['seconds']}s · 선택창 {r['prompts']} · "
                  f"결제창 {r['pays']} · 스냅샷 {r['snapshots']}")
            print(f"    지불취소 {r['payCancels']} · 수동지불 {r['payManual']} · "
                  f"방어탭 {r['defenseTaps']} · 부스트탭 {r['revealTaps']} · "
                  f"조우탭 {r['encounterTaps']} · 대상탭 {r['targetTaps']} · "
                  f"버리기더미탭 {r['discardPileTaps']} · "
                  f"헬리캐리어 {r['helicarrierActivations']}"
                  f"(할인확인 {r['helicarrierDiscountChecks']}) · "
                  f"폴백클릭 {r['fallbackClicks']}")
            for e in r["errors"]:
                print("   -", e)
            for e in r["jsErrors"][:3]:
                print("   - JS:", e[:200])
        browser.close()

    print("\n=== 요약 ===")
    for r in reports:
        print(f"{'✔' if r['ok'] else '✘'} {r['desc']}: {r['result']} / 라운드 {r['rounds']} / {r['seconds']}s")
    js_total = sum(len(r["jsErrors"]) for r in reports)
    print(f"JS 에러 {js_total}건 · 프롬프트 먹통 "
          f"{sum(1 for r in reports if any('교착' in e or '반복' in e for e in r['errors']))}건")
    if ui_assets_missing:
        broken = sorted({s for r in reports for s in r["brokenUiImgs"]})
        print(f"참고: ui/ 토큰·심볼·자원 에셋이 이 환경에 없어 깨진 ui 이미지 {len(broken)}종은 "
              "실패로 세지 않았습니다" + (f" ({', '.join(broken[:6])})" if broken else ""))
    LOG_DIR.mkdir(parents=True, exist_ok=True)
    (LOG_DIR / "report.json").write_text(
        json.dumps(reports, ensure_ascii=False, indent=1), encoding="utf-8")
    print("보고서:", LOG_DIR / "report.json")
    return 0 if all(r["ok"] for r in reports) else 1


if __name__ == "__main__":
    sys.exit(main())
