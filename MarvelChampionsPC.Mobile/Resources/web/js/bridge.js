/* ───────────────────────────────────────────────────────────────────────────
   화면(JS) ↔ C# 엔진 통로
   · 아이폰 앱(WKWebView) 안에서는 window.webkit.messageHandlers.mc 로 명령을 보내고,
     C# 이 window.MC.recv("...") 로 상태/사건 메시지를 밀어 준다.
   · 브라우저(file://)에서 열면 핸들러가 없으므로 app.js 가 '예시 상태'로 대신 동작한다.
   ─────────────────────────────────────────────────────────────────────────── */
(function () {
  "use strict";

  var handler = null;
  try {
    handler = (window.webkit && window.webkit.messageHandlers && window.webkit.messageHandlers.mc) || null;
  } catch (e) { handler = null; }

  window.MCBridge = {
    live: !!handler,
    onMessage: null,
    send: function (obj) {
      if (!handler) return false;
      try {
        handler.postMessage(JSON.stringify(obj));
        return true;
      } catch (e) {
        if (window.console) console.error("[MC] 명령 전송 실패", e);
        return false;
      }
    }
  };

  window.MC = {
    /* C# 側이 부르는 진입점 */
    recv: function (json) {
      var m = null;
      try { m = (typeof json === "string") ? JSON.parse(json) : json; }
      catch (e) { if (window.console) console.error("[MC] JSON 해석 실패", e); return; }
      if (m && window.MCBridge.onMessage) window.MCBridge.onMessage(m);
    },
    /* 사파리 개발자 도구에서 상태를 볼 때 */
    state: function () { return window.MCState ? window.MCState() : null; },
    send: function (obj) { return window.MCBridge.send(obj); }
  };
})();
