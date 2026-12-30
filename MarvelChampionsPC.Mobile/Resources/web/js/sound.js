/* ───────────────────────────────────────────────────────────────────────────
   모바일 사운드 — PC판 Ui/Audio.cs 와 같은 매핑·볼륨 비율
   · 효과음은 EngineBridge 가 보내는 { t:"sfx", kind:"..." } 를 app.js 가
     MCSound.play(kind) 로 넘기고, 메뉴 조작음은 menu.js 가 Click 을 울린다.
   · 파일은 번들의 sounds/ (csproj 가 PC판 Assets/Sounds 를 링크) 에서 읽는다.
   · 볼륨(0~100)은 localStorage "mc.menu.volume" 에 저장한다.
     옛 "mc.menu.sfx" 가 "0"(꺼짐)이었던 경우 초기값 0 으로 마이그레이션한다.

   iOS 오디오 세션 (2026-12-17):
   · HTML <audio> 엘리먼트로 재생하면 WKWebView 가 세션을 .playback 으로
     올려서 무음(진동) 스위치를 무시하고 잠금 화면 "재생 중"에 게임이
     미디어 재생으로 뜬다. 그래서 전부 WebAudio(AudioContext + 버퍼)로
     재생한다. WebAudio 는 기본이 ambient 라 무음 스위치를 따르고,
     다른 앱 음악과 섞이며, "재생 중"에도 뜨지 않는다.
   · navigator.audioSession.type='ambient' 도 같이 고정한다(iOS 16.4+,
     없는 환경에서는 무시). 네이티브 쪽 AppDelegate 도 .ambient 로 둔다.
   · WebAudio 를 못 쓰는 환경(file:// 디버그 폴백 등)에서만 옛 <audio>
     경로로 떨어진다.

   백그라운드 복귀 무음 수정 (2026-12-29):
   · iOS WKWebView 는 앱을 내렸다 올리면 ① AudioContext 가 state 는
     "running" 인데 currentTime(시계)이 멈춘 채 돌아오거나(WebKit 263627·
     276016·291892), ② "interrupted" 로 남아 제스처 밖 resume() 이 무시되고
     (281955·281566), ③ 우리 suspend() 가 늦게 끝나 running 으로 보이다
     다시 잠기기도 한다. 옛 코드는 state === "running" 이면 곧바로 건강한
     것으로 보고 return 해서 이 상태를 영영 고치지 못했다 — 그래서 한 번
     내렸다 오면 그때부터 소리가 안 났다.
   · 그래서 ① 250ms 마다 ctx.currentTime 이 실제로 움직이는지 감시하고
     (멈췄으면 suspend→resume 한 번, 그래도 안 되면 제스처에서 컨텍스트
     재생성), ② iOS 가 사용자 활성화로 세는 이벤트(touchend·pointerup·
     click·keydown)에서만 재생성하고, ③ interrupted 도 직접 suspend 해
     두어 평범한 resume 으로 돌아오게 하고, ④ 복귀 1회당 재생성은 3번까지
     허용한다. 시계가 멈춘 동안에는 소리를 예약하지 않는다(복귀 때 몰아
     울림 방지).
   ─────────────────────────────────────────────────────────────────────────── */
(function () {
  "use strict";

  var FILES = {
    PlayCard: "sounds/card_play.wav",
    Slam: "sounds/card_slam.wav",
    HitLight: "sounds/hit_light.wav",
    HitHeavy: "sounds/hit_heavy.wav",
    Thwart: "sounds/thwart.wav",
    Heal: "sounds/heal.wav",
    Draw: "sounds/draw.wav",
    Bad: "sounds/bad.wav",
    Win: "sounds/win.wav",
    Lose: "sounds/lose.wav",
    Phase: "sounds/phase.wav",
    Transform: "sounds/transform.wav",
    Reveal: "sounds/reveal.wav",
    Deny: "sounds/deny.wav",
    Impact: "sounds/phase_slam.wav",
    DeckAdd: "sounds/deck_add.wav",
    DeckRemove: "sounds/deck_remove.wav",
    Click: "sounds/click.wav",
    CardSnap: "sounds/card_snap.wav"
  };
  var BGM_SRC = "sounds/bgm.mp3";
  var BGM_RATIO = 0.18;   // PC판 Audio.BgmVolume

  // ── 복귀 감시·복구 상수 (2026-12-29) ─────────────────────────────────────
  var BEAT_MS = 250;         // 컨텍스트 시계 감시 간격
  var FROZEN_MS = 2000;      // 이만큼 앱을 내려둔 사이 페이지가 멈춰 우리 suspend 가 못 돌았다면 running 이어도 의심
  var STILL_TICKS = 3;       // running 인데 시계가 안 움직인 채 이만큼(0.75초) → suspend→resume 한 번
  var RESUME_TICKS = 8;      // running 이 아닌 채 이만큼(2초) → 다음 단계(제스처에서 재생성 대기)
  var PAUSE_TICKS = 2;       // cycle 의 suspend 뒤 resume 까지(0.5초)
  var MAX_REBUILDS = 3;      // 복귀 1회당 컨텍스트 재생성 상한

  // 페이지 오디오 세션을 ambient 로 고정 — 무음 스위치를 따르고
  // 다른 앱 음악을 끊지 않으며 "재생 중" 위젯에 뜨지 않는다.
  function pinAmbient() {
    try {
      if (navigator.audioSession) navigator.audioSession.type = "ambient";
    } catch (e) { }
  }
  pinAmbient();

  function clampVolume(v) {
    v = Number(v);
    if (!isFinite(v)) return 100;
    return Math.max(0, Math.min(100, Math.round(v)));
  }

  var volume = 100;
  try {
    var saved = localStorage.getItem("mc.menu.volume");
    if (saved !== null) volume = clampVolume(saved);
    else if (localStorage.getItem("mc.menu.sfx") === "0") volume = 0;
  } catch (e) { }

  var lastAt = {};      // 종류 → 마지막 재생 시각(중복 방지)
  var unlocked = false; // 첫 터치/클릭으로 iOS 오디오 제한이 풀렸는가
  var appActive = true;

  // ── WebAudio 경로 ──────────────────────────────────────────────────────
  var AC = window.AudioContext || window.webkitAudioContext;
  var ctx = null;
  var master = null;    // 효과음 볼륨
  var bgmGain = null;   // BGM 볼륨(master × BGM_RATIO 를 게인으로 나눠 둔다)
  var buffers = {};     // 파일 경로 → Promise<AudioBuffer|null>
  var bgmSource = null; // 재생 중인 BGM 버퍼 소스
  var bgmWanted = false;

  // 시작 고지(스플래시) 게이트 (v3.17.20) — 고지가 끝나기 전에는 어떤 소리도 내지 않고 BGM 도 시작하지 않는다.
  //   splash.js 가 로드되자마자 MCSound.beginSplash(), 3.7초 뒤 완전히 사라진 시점에 MCSound.endSplash() 를 부른다.
  var splashGated = false;

  // 복구 상태 (2026-12-29)
  var beatTimer = null;     // 컨텍스트 시계 감시 타이머
  var suspending = false;   // 우리가 건 suspend() 가 아직 안 끝났다 — state 가 running 으로 보여도 resume 이 필요
  var hiddenAt = 0;         // 앱을 내린 시각
  var suspect = false;      // 시스템이 소리를 가져갔다(interrupted) — running 이 되어도 한 번 cycle 해 본다
  var step = "watch";       // watch → pause → cycled → ask → (제스처에서) 새 컨텍스트
  var still = 0;            // 이 단계에서 시계가 안 움직인 tick 수
  var clock = -1;           // 직전 ctx.currentTime
  var frozen = false;       // 시계가 멈췄다 — 지금 소리를 예약하면 복귀 때 한꺼번에 울린다
  var tapped = false;       // 시계가 마지막으로 움직인 뒤 제스처가 resume 을 요청했는가
  var tappedAt = 0;         // 그 제스처 시각 — 같은 탭의 뒤따라오는 이벤트(pointerup→touchend→click)로 바로 재생성하지 않게
  var rebuilds = 0;         // 이번 복귀에서 컨텍스트를 새로 만든 횟수

  function enterStep(s) { step = s; still = 0; }

  function ensureCtx() {
    if (ctx || !AC) return ctx;
    try {
      var c = new AC();
      ctx = c;
      master = c.createGain();
      master.gain.value = volume / 100;
      master.connect(c.destination);
      bgmGain = c.createGain();
      bgmGain.gain.value = BGM_RATIO;
      bgmGain.connect(master);
      c.onstatechange = function () { if (ctx === c) onStateChange(); };
      suspending = false;
      clock = -1;
      frozen = false;
    } catch (e) {
      ctx = null;
      master = null;
      bgmGain = null;
    }
    return ctx;
  }

  function ensureBeat() {
    if (beatTimer || !AC) return;
    beatTimer = setInterval(beat, BEAT_MS);
  }

  // 1샘플 무음 버퍼 — 제스처 안에서 iOS 컨텍스트를 깨우는 데 도움이 된다.
  function startSilence() {
    if (!ctx || ctx.state === "closed") return;
    try {
      var b = ctx.createBuffer(1, 1, 22050);
      var s = ctx.createBufferSource();
      s.buffer = b;
      s.connect(ctx.destination);
      if (s.start) s.start(0); else if (s.noteOn) s.noteOn(0);
    } catch (e) { }
  }

  // 상태가 무엇이든(suspended/interrupted) running 이 아니면 — 또는 우리 suspend 가
  // 아직 끝나지 않았으면 — resume 을 건다.
  function resumeCtx() {
    if (!ctx || ctx.state === "closed") return Promise.resolve();
    if (ctx.state === "running" && !suspending) return Promise.resolve();
    try {
      var p = ctx.resume();
      if (p && p.catch) p.catch(function () { });
      return p || Promise.resolve();
    } catch (e) {
      return Promise.resolve();
    }
  }

  // suspend — suspended 뿐 아니라 interrupted 도 재워 둔다(그래야 다시 올 때 평범한 resume 으로 살아난다).
  function suspendCtx() {
    if (!ctx || ctx.state === "closed" || ctx.state === "suspended") return;
    var c = ctx;
    suspending = true;
    var done = function (slept) {
      if (ctx !== c) return;
      suspending = false;
      if (slept) suspect = false;
      // 늦게 끝난 suspend — 마지막으로 원한 상태(앱 활성)가 이긴다.
      if (appActive && unlocked && volume > 0 && step !== "pause" && c.state !== "running") wakeCtx();
    };
    try {
      var p = c.suspend();
      if (p && p.then) p.then(function () { done(true); }, function () { done(false); });
      else done(true);
    } catch (e) {
      suspending = false;
    }
  }

  function wakeCtx() {
    if (!ctx || ctx.state === "closed") return;
    if (ctx.state !== "running" || suspending) resumeCtx();
  }

  // 시계가 멈췄거나 소리가 안 나올 때: 한 번 재웠다가 다시 깨운다(제스처 없이).
  function cycleCtx() {
    if (!ctx) return;
    suspect = false;
    enterStep("pause");
    suspendCtx();
  }

  // 250ms 마다: 시계가 실제로 움직이는지 보고, 아니면 단계적으로 복구한다.
  function beat() {
    if (!ctx || !unlocked || !appActive || volume <= 0) return;
    if (step === "pause") {
      if (++still < PAUSE_TICKS) return;
      enterStep("cycled");
      resumeCtx();
      return;
    }
    var running = ctx.state === "running";
    var nowClock = ctx.currentTime;
    var moves = running && nowClock !== clock;
    clock = nowClock;
    if (moves) {
      enterStep("watch");
      frozen = false;
      tapped = false;
      if (suspect) { suspect = false; cycleCtx(); return; }
      if (bgmWanted && !bgmSource) playBgm();
      return;
    }
    if (++still > 1) frozen = true;
    if (step === "ask" || still < (running ? STILL_TICKS : RESUME_TICKS)) return;
    if (step === "watch") cycleCtx();
    else enterStep("ask");
  }

  function onStateChange() {
    if (!ctx) return;
    var st = ctx.state;
    if (st === "interrupted") suspect = true;
    if (!appActive || !unlocked) {
      // 앱을 내린 뒤 도착한 resume — 다시 재운다(복구 중 pause 는 예외).
      if (st === "running" && !suspending && step !== "pause") suspendCtx();
      return;
    }
    if (st === "running") {
      frozen = false;   // 다시 running 이 됐다 — 시계가 정말 움직이는지는 beat 가 이어서 확인한다
      if (suspect) { suspect = false; cycleCtx(); return; }
      if (bgmWanted && !bgmSource && volume > 0) playBgm();
    } else if (st !== "closed" && step !== "pause") {
      // 통화·포그라운드 인터럽트로 멈춘 경우 등 — 스스로 깨우고, 안 되면 beat 가 단계를 올린다.
      wakeCtx();
    }
  }

  function loadBuffer(src) {
    if (buffers[src]) return buffers[src];
    if (!ctx || typeof fetch !== "function") {
      buffers[src] = Promise.resolve(null);
      return buffers[src];
    }
    var c = ctx;
    buffers[src] = fetch(src)
      .then(function (r) { return r.arrayBuffer(); })
      .then(function (ab) { return c.decodeAudioData(ab); })
      .catch(function () { return null; });
    return buffers[src];
  }

  function startBgm() {
    if (splashGated) return;   // 시작 고지 중에는 BGM 시작 금지
    bgmWanted = true;
    if (!ensureCtx() || bgmSource || volume <= 0 || !appActive) return;
    var c = ctx;
    loadBuffer(BGM_SRC).then(function (buf) {
      if (!buf) { fallbackBgm(); return; }
      if (ctx !== c || !bgmWanted || bgmSource || volume <= 0 || !appActive) return;
      // running 일 때만 실제로 시작 — 멈춘 컨텍스트에 걸어 두면 복귀 때 뒤늦게 끼어든다.
      if (c.state !== "running" || frozen) return;
      try {
        var src = c.createBufferSource();
        src.buffer = buf;
        src.loop = true;
        src.connect(bgmGain);
        src.start();
        bgmSource = src;
      } catch (e) { }
    });
  }

  function playBgm() {
    if (splashGated) return;   // 시작 고지가 끝난 뒤에만 BGM 을 시작한다
    if (volume <= 0) return;
    if (ensureCtx()) startBgm();
    else fallbackBgm();
  }

  // ── 옛 <audio> 폴백 (WebAudio 불가 환경 전용) ─────────────────────────
  var fbCache = {};
  var fbBgm = null;
  function fallbackBgm() {
    if (volume <= 0 || !appActive) return;
    if (!fbBgm) {
      fbBgm = new Audio(BGM_SRC);
      fbBgm.loop = true;
      fbBgm.preload = "auto";
    }
    fbBgm.volume = BGM_RATIO * (volume / 100);
    var p = fbBgm.play();
    if (p && p.catch) p.catch(function () { });
  }
  function fallbackPlay(src) {
    var el = fbCache[src];
    if (!el) {
      el = new Audio(src);
      el.preload = "auto";
      fbCache[src] = el;
    }
    try {
      el.volume = volume / 100;
      el.currentTime = 0;
      var p = el.play();
      if (p && p.catch) p.catch(function () { });
    } catch (e) { }
  }

  // iOS WKWebView 자동재생 제한 해제 — 첫 사용자 제스처에서 컨텍스트를
  // 만들고(resume) 효과음을 미리 디코드해 둔 뒤 BGM 시작
  function unlock() {
    unlocked = true;
    pinAmbient();
    if (ensureCtx()) {
      ensureBeat();
      startSilence();
      resumeCtx();
      Object.keys(FILES).forEach(function (k) { loadBuffer(FILES[k]); });
      loadBuffer(BGM_SRC);
    }
    playBgm();
  }

  // 복구용 컨텍스트 재생성 — iOS 가 사용자 활성화로 세는 제스처 안에서만 부른다.
  // 버퍼는 옛 컨텍스트 디코드분이라 버리고 다시 디코드한다(팩 안 로컬 파일이라 빠르다). BGM 은 처음부터 다시.
  function rebuildCtx() {
    rebuilds++;
    var old = ctx;
    ctx = null;
    master = null;
    bgmGain = null;
    bgmSource = null;
    buffers = {};
    suspending = false;
    clock = -1;
    frozen = false;
    suspect = false;
    enterStep("watch");
    if (old) { try { old.close(); } catch (e) { } }
    pinAmbient();
    if (ensureCtx()) {
      ensureBeat();
      startSilence();
      resumeCtx();
      Object.keys(FILES).forEach(function (k) { loadBuffer(FILES[k]); });
    }
    if (volume > 0) playBgm();
  }

  // 제스처 복구. activating 은 iOS 가 사용자 활성화로 인정하는 이벤트(touchend·pointerup·
  // click·keydown)인가 — pointerdown·touchstart 는 활성화로 세지 않으므로 재생성 판단에 쓰지 않는다.
  function gestureRecover(activating) {
    if (!appActive) return;
    pinAmbient();
    if (volume <= 0) return;   // 음소거 중엔 깨우지 않는다
    if (!ensureCtx()) {
      if (fbBgm && fbBgm.paused && volume > 0) fallbackBgm();
      return;
    }
    ensureBeat();
    if (step === "pause") return;
    if (ctx.state === "closed") {
      if (rebuilds < MAX_REBUILDS) rebuildCtx();
      return;
    }
    var done = ctx.state === "running";
    // 이미 여러 번 시도했는데도 안 살아난 컨텍스트는 활성화 제스처 안에서 새로 만든다.
    if (step === "ask" && (done || tapped) && rebuilds < MAX_REBUILDS) { rebuildCtx(); return; }
    // 앞선 탭에서 resume 을 걸었는데도 아직 안 살아났다 — 이번 탭(0.4초 이상 뒤)에서 바로 새로 만든다.
    if (activating && !done && tapped && Date.now() - tappedAt > 400 && rebuilds < MAX_REBUILDS) { rebuildCtx(); return; }
    if (done) {
      frozen = false;
      if (suspect) { suspect = false; cycleCtx(); return; }
      if (bgmWanted && !bgmSource && volume > 0) playBgm();
      return;
    }
    startSilence();
    if (activating) { tapped = true; tappedAt = Date.now(); }
    if (step === "ask") enterStep("cycled");
    wakeCtx();
    if (bgmWanted && !bgmSource && volume > 0) playBgm();
  }

  // 첫 터치는 해제, 그 뒤 터치는 계속 복귀 복구용으로 듣는다(capture — 화면 쪽 핸들러가
  // stopPropagation 해도 막히지 않게).
  function onGesture(e) {
    if (splashGated) return;   // 시작 고지 중 — 입력은 splash.js 가 막고, 여기서도 오디오를 깨우지 않는다
    var type = e && e.type;
    var activating = !(type === "pointerdown" || type === "touchstart");
    if (!unlocked) { unlock(); return; }
    gestureRecover(activating);
  }
  ["pointerdown", "touchstart", "pointerup", "touchend", "click", "keydown"].forEach(function (t) {
    document.addEventListener(t, onGesture, { capture: true, passive: true });
  });

  // 앱을 내리면(백그라운드) 소리를 재우고, 돌아오면 복구한다.
  function setAppActive(active) {
    active = !!active;
    if (!active) {
      if (appActive) hiddenAt = Date.now();
      appActive = false;
      enterStep("watch");
      frozen = false;
      tapped = false;
      if (fbBgm && !fbBgm.paused) fbBgm.pause();
      Object.keys(fbCache).forEach(function (k) {
        if (!fbCache[k].paused) fbCache[k].pause();
      });
      // BGM 소스는 살려 두고 컨텍스트만 멈춘다 — 돌아오면 듣던 자리에서 이어진다.
      // suspended 뿐 아니라 interrupted 여도 suspend 해 둔다(평범한 resume 으로 돌아오게).
      if (ctx && !suspending) suspendCtx();
      return;
    }

    var wasAway = !appActive;
    appActive = true;
    if (wasAway) {
      var away = hiddenAt ? Date.now() - hiddenAt : 0;
      hiddenAt = 0;
      rebuilds = 0;
      tapped = false;
      if (step === "ask") enterStep("watch");
      // 오래 내려둔 사이 페이지가 멈춰 우리 suspend 가 못 돌았다면 state 가 running 이어도
      // 소리가 안 나는 컨텍스트일 수 있다(시계 감시가 한 번 더 확인한다).
      if (away > FROZEN_MS && ctx && ctx.state === "running") suspect = true;
    }
    if (!unlocked) return;
    pinAmbient();
    if (volume <= 0) return;
    if (!ctx) {
      if (fbBgm && fbBgm.paused && volume > 0) fallbackBgm();
      return;
    }
    ensureBeat();
    if (step === "pause") return;
    if (suspect && ctx.state === "running") { suspect = false; cycleCtx(); return; }
    if (ctx.state === "running" && !suspending) {
      if (bgmWanted && !bgmSource && volume > 0) playBgm();
      return;
    }
    // suspended 든 interrupted 든 resume 을 걸고, 포그라운드 전환이 아직 끝나기 전이라
    // 거절될 수 있어 잠시 뒤 한 번 더 건다. 그래도 안 되면 beat 타이머가 단계를 올린다.
    wakeCtx();
    if (bgmWanted && !bgmSource && volume > 0) playBgm();
    setTimeout(function () {
      if (!appActive || !unlocked || !ctx) return;
      if (step === "pause") return;
      if (ctx.state !== "running" || suspending) wakeCtx();
    }, 600);
  }
  document.addEventListener("visibilitychange", function () { setAppActive(!document.hidden); });
  window.addEventListener("pagehide", function () { setAppActive(false); });
  window.addEventListener("pageshow", function () { setAppActive(true); });
  // 홈 화면 앱은 visibilitychange 없이 돌아올 때가 있어 focus 도 복귀 신호로 받는다.
  window.addEventListener("focus", function () { setAppActive(true); });

  function play(kind) {
    if (splashGated) return;   // 시작 고지 중에는 효과음도 내지 않는다
    if (volume <= 0 || !appActive) return;
    var k = FILES[kind] ? kind : "Click";
    var now = Date.now();
    // 중복 재생 방지(PC판 Audio.cs 동일): Click 60ms, HitLight/HitHeavy 300ms
    var gap = k === "Click" ? 60 : (k === "HitLight" || k === "HitHeavy") ? 300 : 0;
    if (gap && lastAt[k] && now - lastAt[k] < gap) return;
    lastAt[k] = now;
    var src = FILES[k];
    if (!AC) { fallbackPlay(src); return; }
    if (!unlocked) return;   // 첫 제스처 전에는 컨텍스트를 만들지도 울리지도 않는다
    if (!ensureCtx()) { fallbackPlay(src); return; }
    ensureBeat();
    if (ctx.state !== "running" && step !== "pause") wakeCtx();
    var c = ctx;
    loadBuffer(src).then(function (buf) {
      if (!buf) { fallbackPlay(src); return; }
      var started = false;
      var start = function () {
        if (started) return;
        // 디코드가 늦어 한참 지난 소리는 뒤늦게 울리지 않는다.
        if (Date.now() - now > 800 || !appActive || volume <= 0) return;
        // 멈춘 컨텍스트에 start() 하면 소리가 쌓였다가 복귀 때 한꺼번에 울리므로,
        // running 이고 시계가 움직일 때만 실제로 시작한다.
        if (!ctx || ctx !== c || c.state !== "running" || frozen) return;
        started = true;
        try {
          var node = c.createBufferSource();
          node.buffer = buf;
          node.connect(master);
          node.start();
        } catch (e) { }
      };
      if (c.state === "running") start();
      else {
        // resume 프로미스가 영영 안 끝나는 경우(WebKit 281566)가 있어 타이머로도 확인한다.
        resumeCtx().then(start);
        setTimeout(start, 120);
      }
    });
  }

  function setVolume(v) {
    volume = clampVolume(v);
    try { localStorage.setItem("mc.menu.volume", String(volume)); } catch (e) { }
    if (master) master.gain.value = volume / 100;
    if (fbBgm) fbBgm.volume = BGM_RATIO * (volume / 100);
    if (volume <= 0) {
      // WebAudio 쪽은 master 게인 0으로 충분하다(BGM 위치 유지).
      if (fbBgm && !fbBgm.paused) fbBgm.pause();
      enterStep("watch");
      frozen = false;
    } else if (unlocked && appActive && !splashGated) {
      // 복귀 뒤 멈춘 컨텍스트면 볼륨을 만지는 김에 복구도 건다.
      if (ctx) {
        ensureBeat();
        if (ctx.state === "running" && !suspending) {
          if (!bgmSource) playBgm();
        } else if (step !== "pause") {
          wakeCtx();
          if (!bgmSource) playBgm();
        }
      } else {
        playBgm();
      }
    }
    return volume;
  }

  window.MCSound = {
    play: play,
    setVolume: setVolume,
    // 시작 고지(스플래시) 연동 — splash.js 만 부른다. 고지 전에는 소리·BGM 을 모두 막는다.
    beginSplash: function () {
      splashGated = true;
      bgmWanted = false;
    },
    endSplash: function () {
      if (!splashGated) return;
      splashGated = false;
      // 고지가 완전히 사라진 뒤에야 BGM 시작 — 아직 첫 제스처 전이면 그 제스처의 unlock() 이 시작한다.
      if (unlocked && appActive && volume > 0) playBgm();
    },
    getVolume: function () { return volume; },
    setAppActive: setAppActive,
    onForeground: function () { setAppActive(true); },
    onBackground: function () { setAppActive(false); }
  };
})();
