/* ───────────────────────────────────────────────────────────────────────────
   모바일 사운드 — PC판 Ui/Audio.cs 와 같은 매핑·볼륨 비율
   · 효과음은 EngineBridge 가 보내는 { t:"sfx", kind:"..." } 를 app.js 가
     MCSound.play(kind) 로 넘기고, 메뉴 조작음은 menu.js 가 Click 을 울린다.
   · 파일은 번들의 sounds/ (csproj 가 PC판 Assets/Sounds 를 링크) 에서 읽는다.
   · 볼륨(0~100)은 localStorage "mc.menu.volume" 에 저장한다.
     옛 "mc.menu.sfx" 가 "0"(꺼짐)이었던 경우 초기값 0 으로 마이그레이션한다.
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

  var cache = {};       // 파일 경로 → Audio (같은 소리는 처음부터 다시 재생)
  var lastAt = {};      // 종류 → 마지막 재생 시각(중복 방지)
  var unlocked = false; // 첫 터치/클릭으로 iOS 오디오 제한이 풀렸는가

  var bgm = null;
  function bgmEl() {
    if (!bgm) {
      bgm = new Audio(BGM_SRC);
      bgm.loop = true;
      bgm.preload = "auto";
    }
    bgm.volume = BGM_RATIO * (volume / 100);
    return bgm;
  }
  function playBgm() {
    if (volume <= 0) return;
    var p = bgmEl().play();
    if (p && p.catch) p.catch(function () { });
  }

  // iOS WKWebView 자동재생 제한 해제 — 첫 사용자 제스처에서 BGM 시작
  function unlock() {
    unlocked = true;
    playBgm();
  }
  document.addEventListener("pointerdown", unlock, { once: true });
  document.addEventListener("touchstart", unlock, { once: true });

  // 앱을 내리면(백그라운드) BGM·효과음을 멈추고, 돌아오면 BGM만 다시 재생한다.
  var appActive = true;
  function setAppActive(active) {
    appActive = !!active;
    if (!appActive) {
      if (bgm && !bgm.paused) bgm.pause();
      Object.keys(cache).forEach(function (k) { if (!cache[k].paused) cache[k].pause(); });
    } else if (unlocked && volume > 0) {
      playBgm();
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
    var el = cache[src];
    if (!el) {
      el = new Audio(src);
      el.preload = "auto";
      cache[src] = el;
    }
    try {
      el.volume = volume / 100;
      el.currentTime = 0;
      var p = el.play();
      if (p && p.catch) p.catch(function () { });
    } catch (e) { }
  }

  function setVolume(v) {
    volume = clampVolume(v);
    try { localStorage.setItem("mc.menu.volume", String(volume)); } catch (e) { }
    if (bgm) bgm.volume = BGM_RATIO * (volume / 100);
    if (volume <= 0) {
      if (bgm && !bgm.paused) bgm.pause();
    } else if (unlocked && bgm && bgm.paused) {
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
