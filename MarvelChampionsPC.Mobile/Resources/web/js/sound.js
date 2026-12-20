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
    Click: "sounds/click.wav"
  };
  var BGM_SRC = "sounds/bgm.mp3";
  var BGM_RATIO = 0.18;   // PC판 Audio.BgmVolume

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
  // 백그라운드 복귀 복구 상태 (2026-12-19: 내렸다 올리면 사운드가 사라짐)
  // iOS WKWebView 는 앱을 내리면 컨텍스트를 "suspended" 가 아니라
  // 비표준 상태 "interrupted" 로 만들 수 있다. 옛 코드는 suspended 일 때만
  // resume() 을 불러서 interrupted 에서는 영원히 멈춘 채 남았고, 첫 터치
  // 해제 리스너도 once 라 다시 탭해도 복구되지 않았다.
  var resumeFailed = false;   // resume() 을 불러도 running 이 안 됐음
  var rebuildTried = false;   // 이번 복귀에서 컨텍스트 재생성을 이미 했음
  var resumeCheckPending = false;

  function ensureCtx() {
    if (ctx || !AC) return ctx;
    try {
      ctx = new AC();
      master = ctx.createGain();
      master.gain.value = volume / 100;
      master.connect(ctx.destination);
      bgmGain = ctx.createGain();
      bgmGain.gain.value = BGM_RATIO;
      bgmGain.connect(master);
      ctx.onstatechange = function () {
        if (!ctx) return;
        if (ctx.state === "running") {
          resumeFailed = false;
          if (appActive && unlocked && bgmWanted && !bgmSource) playBgm();
        } else if (appActive && unlocked) {
          // 통화 등 포그라운드 인터럽트로 멈춘 경우도 복구 대상으로 본다.
          scheduleResumeCheck();
        }
      };
    } catch (e) {
      ctx = null;
    }
    return ctx;
  }

  // 상태가 무엇이든(suspended/interrupted) running 이 아니면 resume 을 건다.
  function resumeCtx() {
    if (!ctx || ctx.state === "running" || ctx.state === "closed")
      return Promise.resolve();
    try {
      var p = ctx.resume();
      if (p && p.catch) p.catch(function () { });
      return p || Promise.resolve();
    } catch (e) {
      return Promise.resolve();
    }
  }

  // resume 을 걸어 둔 뒤에도 running 이 아니면 실패로 표시한다.
  // (interrupted 에서는 resume() 프로미스가 영원히 안 끝날 수도 있어
  //  프로미스가 아니라 타이머로 확인한다.)
  function scheduleResumeCheck() {
    if (resumeCheckPending || !ctx) return;
    resumeCheckPending = true;
    var c = ctx;
    setTimeout(function () {
      resumeCheckPending = false;
      if (ctx !== c || !appActive) return;
      if (c.state === "running") {
        resumeFailed = false;
        if (unlocked && bgmWanted && !bgmSource) playBgm();
      } else {
        resumeFailed = true;
      }
    }, 350);
  }

  // resume 으로도 안 살아나는 컨텍스트는 버리고 새로 만든다.
  // 새 컨텍스트는 사용자 제스처 안에서 만들어야 running 으로 시작하므로
  // 탭 핸들러에서만 부른다. 버퍼는 옛 컨텍스트 디코드분이라 버리고
  // 다시 디코드한다(팩 안 로컬 파일이라 빠르다). BGM 은 처음부터 다시.
  function rebuildCtx() {
    rebuildTried = true;
    resumeFailed = false;
    var old = ctx;
    ctx = null;
    master = null;
    bgmGain = null;
    bgmSource = null;
    buffers = {};
    if (old) { try { old.close(); } catch (e) { } }
    if (ensureCtx()) {
      resumeCtx();
      Object.keys(FILES).forEach(function (k) { loadBuffer(FILES[k]); });
    }
    if (volume > 0) playBgm();
  }

  // 백그라운드 복귀·인터럽트 뒤 사운드 복구. fromGesture 면 탭 안에서
  // 부른 것이라, resume 이 이미 실패한 컨텍스트는 그 자리에서 재생성한다.
  function recoverAudio(fromGesture) {
    if (!unlocked || !appActive) return;
    pinAmbient();
    if (!ensureCtx()) {
      if (fbBgm && fbBgm.paused && volume > 0) fallbackBgm();
      return;
    }
    if (ctx.state === "running") {
      resumeFailed = false;
      if (bgmWanted && !bgmSource && volume > 0) playBgm();
      return;
    }
    if (fromGesture && resumeFailed && !rebuildTried) {
      rebuildCtx();
      return;
    }
    resumeCtx();
    scheduleResumeCheck();
  }

  function loadBuffer(src) {
    if (buffers[src]) return buffers[src];
    if (!ensureCtx() || typeof fetch !== "function") {
      buffers[src] = Promise.resolve(null);
      return buffers[src];
    }
    buffers[src] = fetch(src)
      .then(function (r) { return r.arrayBuffer(); })
      .then(function (ab) { return ctx.decodeAudioData(ab); })
      .catch(function () { return null; });
    return buffers[src];
  }

  function startBgm() {
    bgmWanted = true;
    if (!ensureCtx() || bgmSource || volume <= 0 || !appActive) return;
    loadBuffer(BGM_SRC).then(function (buf) {
      if (!buf) { fallbackBgm(); return; }
      if (!bgmWanted || bgmSource || volume <= 0 || !appActive) return;
      try {
        var src = ctx.createBufferSource();
        src.buffer = buf;
        src.loop = true;
        src.connect(bgmGain);
        src.start();
        bgmSource = src;
      } catch (e) { }
    });
  }


  function playBgm() {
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
      resumeCtx();
      Object.keys(FILES).forEach(function (k) { loadBuffer(FILES[k]); });
    }
    playBgm();
  }
  // 첫 터치는 해제, 그 뒤 터치는 복귀 복구용으로 계속 듣는다.
  // (once 로 끊으면 백그라운드 복귀 뒤 탭해도 interrupted 가 안 풀린다.)
  function onGesture() {
    if (!unlocked) unlock();
    else recoverAudio(true);
  }
  document.addEventListener("pointerdown", onGesture);
  document.addEventListener("touchstart", onGesture);

  // 앱을 내리면(백그라운드) BGM·효과음을 멈추고, 돌아오면 BGM만 다시 재생한다.
  function setAppActive(active) {
    appActive = !!active;
    if (!appActive) {
      // 다음 복귀에서 재생성 복구를 다시 쓸 수 있게 초기화한다.
      resumeFailed = false;
      rebuildTried = false;
      // BGM 소스는 살려 두고 컨텍스트만 멈춘다 — 돌아오면 듣던 자리에서 이어진다.
      if (fbBgm && !fbBgm.paused) fbBgm.pause();
      if (ctx && ctx.state === "running") {
        var p = ctx.suspend();
        if (p && p.catch) p.catch(function () { });
      }
      Object.keys(fbCache).forEach(function (k) {
        if (!fbCache[k].paused) fbCache[k].pause();
      });
    } else if (unlocked) {
      // suspended 든 interrupted 든 resume 을 걸고, 포그라운드 전환이
      // 끝나기 전이라 실패할 수 있어 잠시 뒤 한 번 더 건다.
      recoverAudio(false);
      setTimeout(function () {
        if (appActive && unlocked && ctx && ctx.state !== "running") {
          resumeCtx();
          scheduleResumeCheck();
        }
      }, 600);
      if (volume > 0) playBgm();
    }
  }
  document.addEventListener("visibilitychange", function () { setAppActive(!document.hidden); });
  window.addEventListener("pagehide", function () { setAppActive(false); });
  window.addEventListener("pageshow", function () { setAppActive(true); });

  function play(kind) {
    if (volume <= 0 || !appActive) return;
    var k = FILES[kind] ? kind : "Click";
    var now = Date.now();
    // 중복 재생 방지(PC판 Audio.cs 동일): Click 60ms, HitLight/HitHeavy 300ms
    var gap = k === "Click" ? 60 : (k === "HitLight" || k === "HitHeavy") ? 300 : 0;
    if (gap && lastAt[k] && now - lastAt[k] < gap) return;
    lastAt[k] = now;
    var src = FILES[k];
    if (!ensureCtx()) { fallbackPlay(src); return; }
    if (ctx.state !== "running" && unlocked) recoverAudio(false);
    loadBuffer(src).then(function (buf) {
      if (!buf) { fallbackPlay(src); return; }
      var start = function () {
        // 디코드가 늦어 한참 지난 소리는 뒤늦게 울리지 않는다.
        if (Date.now() - now > 800 || !appActive || volume <= 0) return;
        // 멈춘 컨텍스트에 start() 하면 소리가 쌓였다가 복귀 때 한꺼번에
        // 울리므로, running 일 때만 실제로 시작한다.
        if (!ctx || ctx.state !== "running") return;
        try {
          var node = ctx.createBufferSource();
          node.buffer = buf;
          node.connect(master);
          node.start();
        } catch (e) { }
      };
      if (ctx.state === "running") start();
      else resumeCtx().then(start);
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
    } else if (unlocked && appActive) {
      // 복귀 뒤 멈춘 컨텍스트면 볼륨을 만지는 김에 복구도 건다.
      recoverAudio(false);
      if (!bgmSource) playBgm();
    }
    return volume;
  }

  window.MCSound = {
    play: play,
    setVolume: setVolume,
    getVolume: function () { return volume; },
    setAppActive: setAppActive
  };
})();
