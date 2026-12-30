/* ───────────────────────────────────────────────────────────────────────────
   시작 고지(저작권 안내) — PC판 Ui/Splash.cs 와 같은 시안·타임라인 (v3.17.20)

   · index.html 의 #mcSplash(순수 검정 #000, Pretendard Bold #FAFAFA 4줄)를
     0.0~0.6초 페이드인 → 0.6~3.1초 유지(2.5초) → 3.1~3.7초 페이드아웃 한다.
   · 완전히 사라진 3.7초 시점에 고지를 DOM 에서 걷고, 그때 비로소 BGM 을 시작한다
     (MCSound.endSplash — 그 전에는 sound.js 가 소리·BGM 을 모두 막고 있다).
   · 앱을 켤 때(page load) 1회만 — 메뉴로 돌아와도 다시 뜨지 않는다. 새로 켜면 다시 뜬다.
   · 스킵 불가 — 탭·클릭·터치·키보드 입력을 캡처 단계(가장 먼저)에서 모두 막는다.
   ─────────────────────────────────────────────────────────────────────────── */
(function () {
  "use strict";

  var FADE_IN_END = 0.6;   // 초
  var HOLD_END = 3.1;      // 0.6 + 2.5초 유지
  var END = 3.7;           // 3.1 + 0.6초 페이드아웃

  var layer = document.getElementById("mcSplash");
  var lines = document.getElementById("mcSplashLines");

  // 이 시점부터 소리·BGM 시작을 막아 둔다(고지가 끝나면 endSplash 로 푼다).
  if (window.MCSound && window.MCSound.beginSplash) window.MCSound.beginSplash();
  if (!layer) {
    if (window.MCSound && window.MCSound.endSplash) window.MCSound.endSplash();
    return;
  }

  var active = true;
  function now() {
    return (window.performance && performance.now) ? performance.now() : Date.now();
  }
  var startedAt = now();

  // ── 입력 전부 차단 — window 캡처 단계라 메뉴·사운드(문서 캡처)·앱 핸들러 어느 것도 받지 못한다 ──
  var BLOCKED = [
    "pointerdown", "pointerup", "pointermove", "pointerover", "pointerout", "pointercancel",
    "mousedown", "mouseup", "mousemove", "mouseover",
    "touchstart", "touchend", "touchmove", "touchcancel",
    "click", "dblclick", "contextmenu", "wheel", "keydown", "keyup", "keypress"
  ];
  function swallow(e) {
    e.preventDefault();
    e.stopPropagation();
    if (e.stopImmediatePropagation) e.stopImmediatePropagation();
  }
  function block() {
    for (var i = 0; i < BLOCKED.length; i++) window.addEventListener(BLOCKED[i], swallow, { capture: true, passive: false });
  }
  function unblock() {
    for (var i = 0; i < BLOCKED.length; i++) window.removeEventListener(BLOCKED[i], swallow, true);
  }
  block();

  function finish() {
    if (!active) return;
    active = false;
    if (lines) lines.style.opacity = "0";
    layer.style.display = "none";
    if (layer.parentNode) layer.parentNode.removeChild(layer);
    unblock();
    // 완전히 사라진 지금부터 메인 화면·BGM — 첫 제스처가 아직 없으면 그때 unlock() 이 BGM 을 시작한다.
    if (window.MCSound && window.MCSound.endSplash) window.MCSound.endSplash();
  }

  function frame() {
    if (!active) return;
    var t = (now() - startedAt) / 1000;
    if (lines) {
      var o;
      if (t < FADE_IN_END) o = Math.max(0, t / FADE_IN_END);
      else if (t < HOLD_END) o = 1;
      else o = Math.max(0, 1 - (t - HOLD_END) / (END - HOLD_END));
      lines.style.opacity = String(o);
    }
    if (t >= END) { finish(); return; }
    if (window.requestAnimationFrame) requestAnimationFrame(frame);
    else setTimeout(frame, 16);
  }

  if (lines) lines.style.opacity = "0";
  frame();
  // 백그라운드 등으로 rAF 가 멈춘 경우에도 제때 끝나도록 타이머 한 겹 더.
  setTimeout(function () {
    if (active && (now() - startedAt) / 1000 >= END) finish();
  }, END * 1000 + 60);
})();
