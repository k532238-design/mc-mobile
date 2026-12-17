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
    } catch (e) {
      ctx = null;
    }
    return ctx;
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
      if (ctx.state === "suspended") {
        var p = ctx.resume();
        if (p && p.catch) p.catch(function () { });
      }
      Object.keys(FILES).forEach(function (k) { loadBuffer(FILES[k]); });
    }
    playBgm();
  }
  document.addEventListener("pointerdown", unlock, { once: true });
  document.addEventListener("touchstart", unlock, { once: true });

  // 앱을 내리면(백그라운드) BGM·효과음을 멈추고, 돌아오면 BGM만 다시 재생한다.
  function setAppActive(active) {
    appActive = !!active;
    if (!appActive) {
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
      pinAmbient();
      if (ctx && ctx.state === "suspended") {
        var q = ctx.resume();
        if (q && q.catch) q.catch(function () { });
      }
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
    if (ctx.state === "suspended" && unlocked) {
      var p = ctx.resume();
      if (p && p.catch) p.catch(function () { });
    }
    loadBuffer(src).then(function (buf) {
      if (!buf) { fallbackPlay(src); return; }
      // 디코드가 늦어 한참 지난 소리는 뒤늦게 울리지 않는다.
      if (Date.now() - now > 800 || !appActive || volume <= 0) return;
      try {
        var node = ctx.createBufferSource();
        node.buffer = buf;
        node.connect(master);
        node.start();
      } catch (e) { }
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
    } else if (unlocked && appActive && !bgmSource) {
      playBgm();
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
