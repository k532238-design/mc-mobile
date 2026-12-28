/* ═══════════════════════════════════════════════════════════════════════════
   멀티모드 4단계 — 로비·셋업 상태 기계 + 모바일 로비/방 화면 + 인게임 오버레이
   · 기준 v3.17.20 · 새 독립 모듈(기존 파일 수정 최소: index.html · menu.js · app.js 각 몇 줄)
   · 릴레이 프로토콜(2단계)의 WS create/join → created/welcome/seats[] → seat 푸시 소비
   · 셋업 권한 M-16 · 해금 M-18 · 영웅 예약 M-19 · 뮤턴트 제네시스 역할 M-17 · 캠페인 2P M-5a
   · 창 8종: 로비 Create/Join · 방 화면 · 확인 대기 · 연결 끊김/재접속 · 상대 영역 ·
     판 종료/재대결 · 버전 불일치 · 대납/쉬는 시간 배지
   · 결정되지 않은 값(M-8 초 수, M-5b 배지 저장, 릴레이 주소/호스팅)은 Cfg/미결로 분리.
   ═══════════════════════════════════════════════════════════════════════════ */
(function () {
  "use strict";

  var board = document.querySelector(".board");
  var layer = document.getElementById("menuLayer");
  if (!board) return;

  // ── 설정(미결 값은 여기 한 곳) ────────────────────────────────────────────
  var Cfg = {
    protocol: 1,
    relayUrl: "",                    // 5단계: 실제 릴레이 WS 주소. "" 면 Mock(오프라인 시뮬)
    defaultRelayUrl: "wss://marvel-champions-relay.onrender.com/ws", // 정식 Render 무료 릴레이 서버
    showRelayButton: false,          // 정식 서버 고정 후 기본 숨김 (?relay= 쿼리·localStorage 로 재정의 가능)
    appVersionFallback: "",          // 미리보기(메뉴 덤프에 appVersion 없음)용. 실앱은 menu.appVersion 사용
    roomCodeAlphabet: "ABCDEFGHJKMNPQRSTUVWXYZ23456789",   // 2단계 RelayConfig 와 같은 31자(혼동 문자 제외)
    codeMin: 4,
    codeMax: 6,                      // 4자리 소진 시 릴레이가 6자리로 확장
    pingIntervalSec: 20,             // timers.pingIntervalSeconds 로 덮어쓴다
    hostGraceFallbackSec: 300,       // M-8 미결 — 스냅샷 net.graceLeftSec 가 진실
    mockRoomId: "K7QM",
    storageKey: "mc.relayUrl",        // 릴레이 주소 localStorage 키
    reconnectBaseMs: 400,            // 재접속 지수 백오프 시작(ms)
    reconnectMaxMs: 15000            // 재접속 백오프 상한(ms)
  };

  // 릴레이 주소 — 우선순위: 쿼리 ?relay=ws://... > localStorage > Cfg.defaultRelayUrl.
  // "mock"/"off"/빈 값 → 오프라인 Mock. 경로가 없으면 릴레이 표준 엔드포인트 /ws 를 붙인다.
  function normalizeRelayUrl(u) {
    var s = String(u == null ? "" : u).trim();
    if (!s || /^(mock|off|none|local)$/i.test(s)) return "";
    s = s.replace(/^http(s?):\/\//i, function (_, sec) { return "ws" + sec + "://"; });
    if (!/^wss?:\/\//i.test(s)) s = "ws://" + s;
    var m = s.match(/^(wss?:\/\/[^\/]+)(\/.*)?$/i);
    if (m && (!m[2] || m[2] === "/")) s = m[1] + "/ws";
    return s;
  }
  function loadRelayConfig() {
    try {
      var sp = null;
      try { sp = new URLSearchParams(location.search || ""); } catch (e0) { sp = null; }
      if (sp && sp.has("relay")) return normalizeRelayUrl(sp.get("relay"));
      var ls = null;
      try { ls = window.localStorage.getItem(Cfg.storageKey); } catch (e1) { ls = null; }
      if (ls != null) return normalizeRelayUrl(ls);
    } catch (e2) { }
    return normalizeRelayUrl(Cfg.defaultRelayUrl);
  }
  function saveRelayConfig(u) {
    try {
      if (u) window.localStorage.setItem(Cfg.storageKey, u);
      else window.localStorage.removeItem(Cfg.storageKey);
    } catch (e) { }
  }
  Cfg.relayUrl = loadRelayConfig();

  var ROLE_KEYS = ["brawler", "commander", "defender", "peacekeeper"];
  var ROLE_KO = { brawler: "브롤러", commander: "커맨더", defender: "디펜더", peacekeeper: "피스키퍼" };
  var TOAST = { TAKEN: "이미 선택됨", LOCKED: "잠김", CAMPAIGN_FIXED: "캠페인 고정" };

  // ── 작은 도우미 ───────────────────────────────────────────────────────────
  function esc(v) {
    return String(v == null ? "" : v).replace(/[&<>"']/g, function (c) {
      return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c];
    });
  }
  function ic(id) { return '<svg class="ic"><use href="#' + id + '"/></svg>'; }
  function byId(id) { return document.getElementById(id); }
  function clone(o) { return o == null ? o : JSON.parse(JSON.stringify(o)); }
  function num(v) { return typeof v === "number" && isFinite(v) ? v : 0; }
  function pad2(n) { n = Math.max(0, Math.floor(n)); return (n < 10 ? "0" : "") + n; }
  function mmss(sec) { sec = Math.max(0, Math.floor(sec || 0)); return pad2(Math.floor(sec / 60)) + ":" + pad2(sec % 60); }
  function menuState() { return (window.MCMenu && window.MCMenu.state) ? window.MCMenu.state() : null; }
  function menuData() { var ms = menuState(); return ms ? ms.data : null; }
  function myVersion() { var d = menuData(); return (d && d.appVersion) || Cfg.appVersionFallback || ""; }
  function verText() { var v = myVersion(); return v ? "v" + v : ""; }

  var toastTimer = 0;
  function toast(msg) {
    if (!msg) return;
    var t = null;
    if (window.MCMenu && window.MCMenu.isOpen && window.MCMenu.isOpen()) t = layer ? layer.querySelector("#mtoast") : null;
    if (!t) t = byId("toast");
    if (!t) return;
    t.textContent = msg;
    t.classList.add("on");
    clearTimeout(toastTimer);
    toastTimer = setTimeout(function () { t.classList.remove("on"); }, 2200);
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  1. 상태 (L1 세션·로비·방 FSM)
  // ══════════════════════════════════════════════════════════════════════════
  function initialState() {
    return {
      phase: "title",   // title | lobby.menu | lobby.create.connecting | lobby.create.waiting | lobby.create.expired
                        // | lobby.join.input | lobby.join.connecting | lobby.join.error
                        // | room | starting | playing | ended
      role: "",         // "host" | "guest" | ""
      roomId: "",
      seat: -1,         // 0 = host, 1 = guest
      seatToken: "",
      version: "",
      protocol: Cfg.protocol,
      seats: null,      // welcome.seats[] 그대로 (진실의 원천)
      graceDeadline: null,
      timers: null,
      joinInput: "",
      joinError: "",    // "" | 방 없음 | 정원 초과 | 버전 불일치 | 연결 실패
      errorCode: "",
      modal: null,      // 로비 모달 { kind:"versionMismatch", mine, theirs } | { kind:"peerGone" } ...
      setup: null,      // 셋업 블록 (호스트가 권위, 게스트는 lobby snapshot 으로 받는다)
      setupVersion: 0,
      viewedSeat: null, // 상대 매트 전환 — null = 내 좌석
      snap: null,       // 마지막 스냅샷 참조
      ov: null,         // 파생 오버레이(deriveOverlay 결과)
      breakBase: 0, breakAt: 0,
      graceBase: 0, graceAt: 0,
      netModalDismissed: false,
      helpSel: {}, helpSeq: -1,
      // 5단계 — 실제 WS 클라이언트
      reconnecting: false,        // 자동 재접속 중
      lastWelcome: null,          // 마지막 welcome 요약 { reconnected, seat, seats } — 재접속 복구 확인용
      actionPending: null,        // 게스트 행동 전송 상태 { actionId, kind, cmd, stateVersion, state: "sending"|"waiting" }
      breakPromptId: null,        // 쉬는 시간 프롬프트 id(닫히면 breakTimer stop 송신)
      breakStartedAt: 0,
      relayEdit: false, relayDraft: "",  // 팝업 안 릴레이 주소 설정(UI)
      modalMuteKind: "",           // 6단계 — '대기' 로 접은 모달 종류(같은 상태가 이어지는 동안만 숨김)
      awaitStart: false,           // 2026-12-28 — [시나리오 선택] 뒤 새 판 스냅샷을 기다리는 중(옛 판 종료 스냅샷은 무시)
      guestDeckJson: null,         // 6단계 — 게스트 자기 덱 JSON({name,hero,aspectKey,cards[]}) 확보분
      helpPromptOptions: null,     // 엔진 pay 프롬프트의 source:"help" 옵션(스냅샷 help.options 가 없을 때의 선택 후보)
      helpPromptId: null
    };
  }
  var S = initialState();

  function makeSeats(connectedSeat) {
    var out = [];
    for (var i = 0; i < 2; i++) {
      out.push({ seat: i, role: i === 0 ? "host" : "guest", connected: i === connectedSeat, occupied: i === connectedSeat, version: null, protocol: null, joinedAt: null, connectedAt: null, lastSeenAt: null });
    }
    return out;
  }

  function sanitizeCode(v) {
    var s = String(v == null ? "" : v).toUpperCase().replace(/[^A-Z0-9]/g, "");
    var out = "";
    for (var i = 0; i < s.length && out.length < Cfg.codeMax; i++) {
      if (Cfg.roomCodeAlphabet.indexOf(s.charAt(i)) >= 0) out += s.charAt(i);
    }
    return out;
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  2. 순수 규칙 — 셋업 (M-16 · M-18 · M-19 · M-17 · M-5a · M-4)
  // ══════════════════════════════════════════════════════════════════════════
  function scenOf(key, d) {
    d = d || menuData();
    if (!d || !key) return null;
    var list = d.scenarios || [];
    for (var i = 0; i < list.length; i++) if (list[i].key === key) return list[i];
    return null;
  }
  function heroOfKey(key, d) {
    d = d || menuData();
    if (!d || !key) return null;
    var list = d.heroes || [];
    for (var i = 0; i < list.length; i++) if (list[i].key === key) return list[i];
    return null;
  }
  function heroKoOf(key, d) { var h = heroOfKey(key, d); return h ? h.ko : ""; }

  function isMutGen(sc) {
    if (!sc) return false;
    return sc.campKey === "mut_gen" || sc.pack === "mut_gen" || String(sc.packName || "").indexOf("뮤턴트 제네시스") === 0;
  }
  // 6단계 — 캠페인 진행 단계 수(같은 캠페인 팩의 캠페인 시나리오 수) · 표시 문구
  function campTotalOf(sc, d) {
    d = d || menuData() || {};
    if (!sc || !sc.campaign) return 0;
    var list = d.scenarios || [];
    var n = 0;
    for (var i = 0; i < list.length; i++) if (list[i] && list[i].campaign && list[i].pack === sc.pack) n++;
    return n;
  }
  function campStageText(setup, sc, d) {
    if (!setup || !setup.campaign || !sc || !sc.campaign) return "";
    var total = campTotalOf(sc, d);
    var order = num(sc.order) > 0 ? num(sc.order) : 1;
    var nm = sc.packName || sc.ko || "";
    return (nm ? nm + " · " : "") + order + (total > 1 ? "/" + total : "");
  }
  // 6단계 — 이 방이 캠페인(진행 저장·영웅 자동 선택) 모드인가
  function isCampaignMode() {
    if (S.setup && S.setup.campaign) return true;
    if (S.snap && S.snap.campaign) return true;
    return false;
  }
  // 6단계 — 대납 help 계약 정규화: phase 4단계(idle|requested|helperTurn|resolved) · result(return|some|all)
  function helpStageOf(ph) {
    if (ph === "requested" || ph === "helperTurn") return ph;
    if (ph === "returned" || ph === "settled" || ph === "cancelled" || ph === "resolved") return "resolved";
    return "idle";
  }
  function normalizeHelpResult(r) {
    return (r === "return" || r === "some" || r === "all") ? r : "";
  }
  function diffOptions(key) {
    if (key === "mansion_attack" || key === "loki") return ["low", "normal", "expert", "heroic"];
    if (key === "wrecking_crew") return ["normal", "expert", "extreme"];
    return ["normal", "expert"];
  }
  function diffLabel(key, d) {
    if (d === "low") return key === "loki" ? "ROOKIE" : "SKIRMISH";
    if (d === "expert") return "EXPERT";
    if (d === "heroic") return "HEROIC";
    if (d === "extreme") return "EXTREME";
    return "STANDARD";
  }
  function diffExpertBase(d) { return d === "expert" || d === "heroic"; }

  function isExtraMod(m) { return m && (m.extra || m.key === "hope_summers" || m.key === "longshot"); }
  function isReplacementMod(m) { return m && (m.replacement || m.key === "standard_ii" || m.key === "expert_ii"); }
  function isMultiMod(sc) { return !!sc && (!!sc.hood || num(sc.pick) > 0); }
  function multiNeed(sc, players) {
    if (!sc) return 0;
    if (sc.hood) return 7;
    if (sc.key === "mojo" || sc.key === "thunderbolts") return 1 + Math.max(1, players || 2);
    return num(sc.pick);
  }
  function hoodEligible(m) {
    if (!m || !m.unlocked || m.campaignOnly || isExtraMod(m)) return false;
    if (typeof m.hoodEligible === "boolean") return m.hoodEligible;
    return m.key !== "standard_ii" && m.key !== "expert_ii" && m.key.indexOf("standard_pvp") !== 0;
  }
  function modulesFor(sc, d) {
    d = d || menuData() || {};
    if (!sc) return [];
    var list = (d.modules || []).filter(function (m) { return m.unlocked && !m.campaignOnly && !isExtraMod(m) && !isReplacementMod(m); });
    var rec = sc.recommend || "";
    var extra = sc.mods || [];
    return list.map(function (m, i) { return { m: m, t: m.key === rec ? 0 : (extra.indexOf(m.key) >= 0 ? 1 : 2), i: i }; })
      .sort(function (a, b) { return a.t !== b.t ? a.t - b.t : a.i - b.i; })
      .map(function (x) { return x.m; });
  }
  function multiPool(sc, d) {
    d = d || menuData() || {};
    if (!sc) return [];
    var mods = d.modules || [];
    if (sc.hood) return mods.filter(hoodEligible);
    var keys = sc.pickMods || [];
    var out = [];
    keys.forEach(function (k) {
      for (var i = 0; i < mods.length; i++) if (mods[i].key === k && mods[i].unlocked !== false) { out.push(mods[i]); break; }
    });
    return out;
  }
  function pickRandomModules(sc, d, need) {
    var keys = multiPool(sc, d).map(function (m) { return m.key; });
    for (var i = keys.length - 1; i > 0; i--) {
      var j = Math.floor(Math.random() * (i + 1));
      var t = keys[i]; keys[i] = keys[j]; keys[j] = t;
    }
    return keys.slice(0, Math.max(0, need));
  }
  function recCode(list) {
    var rec = "";
    for (var i = 0; i < (list || []).length; i++) { if (list[i].rec) rec = list[i].code; }
    return rec || ((list && list[0]) ? list[0].code : "");
  }

  function newSeat() { return { heroKey: "", deckPath: "", deckJson: null, ready: false, role: "" }; }

  // 시나리오를 바꾸면 그 시나리오의 기본값으로 맞춘다(난이도·추천 모듈러·시빌 워 메인 음모·역할·캠페인 자동 영웅).
  function applyScenarioDefaults(st, sc, d) {
    st.difficulty = "normal";
    var opts = diffOptions(sc.key);
    if (sc.camp && sc.camp.villainExpert && diffExpertBase(sc.camp.villainExpert)) st.difficulty = sc.camp.villainExpert;
    if (opts.indexOf(st.difficulty) < 0) st.difficulty = opts[0];
    st.module = sc.recommend || "";
    st.modules = [];
    if (isMultiMod(sc)) {
      st.modules = pickRandomModules(sc, d, multiNeed(sc, 2));
      st.module = st.modules.length ? st.modules[0] : "";
    }
    st.mainScheme1 = ""; st.mainScheme2 = "";
    if (sc.cwMain) {
      st.mainScheme1 = recCode(sc.cwMain.stage1 || []);
      st.mainScheme2 = recCode(sc.cwMain.stage2 || []);
    }
    st.seats[0].role = ""; st.seats[1].role = "";
    st.seats[1].ready = false;
    st.roleTurn = isMutGen(sc) ? 0 : -1;   // M-17: 선 플레이어(좌석 0)부터 차례대로
    // 6단계 — 캠페인 모드: 캠페인 시나리오를 고르면 켜지고, 보통 시나리오면 꺼진다(호스트 토글 setup.campaign)
    st.campaign = !!sc.campaign;
    // M-5a 캠페인 2P — 저장된 영웅 자동 선택(호스트 진행도에서 내려온 campHeroes 가 있을 때만)
    // 정합 4 — 캠페인 영웅 목록은 호스트가 셋업 스냅샷(campHeroes)에 실어 보낸다.
    //   호스트 브리지 훅 hooks.getCampHeroes(scenarioKey) → 없으면 메뉴 데이터 sc.campHeroes.
    st.campHeroes = [];
    st.campHeroAuto = ["", ""];
    if (st.campaign) {
      // 6단계 — 방 안 호스트 영웅(seat0) 기준: 브리지 훅(scenarioKey, hostHeroKey) → sc.campHeroesByHero[hostHero] → sc.campHeroes(메뉴 영웅 기준) 순으로 찾는다
      var ch = null;
      if (typeof hooks.getCampHeroes === "function") { try { ch = hooks.getCampHeroes(sc.key, st.seats[0].heroKey); } catch (e) { ch = null; } }
      if (!ch || !ch.length) {
        var byHero = (sc.campHeroesByHero && st.seats[0].heroKey) ? sc.campHeroesByHero[st.seats[0].heroKey] : null;
        if (byHero && byHero.length === 2) ch = byHero;
      }
      if (!ch || !ch.length) ch = sc.campHeroes || [];
      if (ch.length === 2) {
        st.campHeroes = [ch[0] || "", ch[1] || ""];
        st.campHeroAuto = [ch[0] || "", ch[1] || ""];
        if (st.campHeroAuto[0]) { st.seats[0].heroKey = st.campHeroAuto[0]; st.seats[0].deckPath = ""; }
        if (st.campHeroAuto[1]) { st.seats[1].heroKey = st.campHeroAuto[1]; st.seats[1].deckPath = ""; }
      }
    }
    return st;
  }

  function createHostSetup() {
    var ms = menuState() || {};
    var d = menuData() || {};
    var st = {
      version: 1, scenarioKey: "", difficulty: "normal", module: "", modules: [],
      mainScheme1: "", mainScheme2: "", stage: "scenario",
      seats: [newSeat(), newSeat()],
      roleTurn: -1, campaign: false, campHeroAuto: ["", ""], campHeroes: []
    };
    var heroes = d.heroes || [];
    var hk = "";
    if (ms.hero) {
      for (var i = 0; i < heroes.length; i++) if (heroes[i].key === ms.hero && heroes[i].unlocked) hk = ms.hero;
    }
    if (!hk) { for (var j = 0; j < heroes.length; j++) if (heroes[j].unlocked) { hk = heroes[j].key; break; } }
    st.seats[0].heroKey = hk;
    var scs = d.scenarios || [];
    var pick = null;
    for (var a = 0; a < scs.length; a++) if (scs[a].key === ms.scenario && scs[a].open && !(scs[a].camp && scs[a].camp.done)) { pick = scs[a]; break; }
    if (!pick) for (var b = 0; b < scs.length; b++) if (scs[b].open && !(scs[b].camp && scs[b].camp.done)) { pick = scs[b]; break; }
    if (!pick && scs.length) pick = scs[0];
    if (pick) { st.scenarioKey = pick.key; applyScenarioDefaults(st, pick, d); }
    st.version = 1;
    return st;
  }

  function fail(code) { return { ok: false, error: code, toast: TOAST[code] || "" }; }

  // 셋업 이벤트 적용(순수 함수). ctx = { seat(내 좌석), role, data, skipUnlock(게스트 action을 호스트가 재검증할 때) }
  function applySetup(prev, ev, ctx) {
    ctx = ctx || {};
    var data = ctx.data || menuData() || {};
    var seat = ctx.seat;
    var t = ev && ev.t;
    if (!prev) return fail("INVALID");
    var n = clone(prev);
    var sc = scenOf(n.scenarioKey, data);
    var host = seat === 0;
    n.stage = n.stage || "scenario";
    function done() { n.stage = n.stage || "scenario"; n.version = (prev.version || 0) + 1; return { ok: true, setup: n }; }

    switch (t) {
      // 기존 SCENARIO 화면의 [다음 →](deck) / [BACK](scenario) — 방장이 두 사람의 화면 단계를 함께 옮긴다
      case "setup.stage": {
        if (!host) return fail("NOT_ALLOWED");
        var wantStage = ev.value === "deck" ? "deck" : "scenario";
        if ((n.stage || "scenario") === wantStage) return fail("SAME");
        if (wantStage === "deck" && !canProceedScenario(n, data)) return fail("INVALID");
        n.stage = wantStage;
        n.seats[1].ready = false;   // 화면이 바뀌면 게스트는 새 화면에서 다시 준비
        return done();
      }
      case "setup.scenario": {
        if (!host) return fail("NOT_ALLOWED");
        var s2 = scenOf(ev.key, data);
        if (!s2 || !s2.open || (s2.camp && s2.camp.done)) return fail("INVALID");
        n.scenarioKey = ev.key;
        applyScenarioDefaults(n, s2, data);
        return done();
      }
      // 6단계 — 호스트 캠페인 모드 토글(캠페인 시나리오로 좁혀 저장 영웅 자동 선택을 켠다)
      case "setup.campaign": {
        if (!host) return fail("NOT_ALLOWED");
        var wantCamp = ev.v !== false;
        if (!!n.campaign === wantCamp) return fail("SAME");
        if (wantCamp) {
          var cpick = null;
          if (sc && sc.campaign && sc.open && !(sc.camp && sc.camp.done)) cpick = sc;
          if (!cpick) {
            var cscs = data.scenarios || [];
            for (var ci = 0; ci < cscs.length; ci++) {
              if (cscs[ci].campaign && cscs[ci].open && !(cscs[ci].camp && cscs[ci].camp.done)) { cpick = cscs[ci]; break; }
            }
          }
          if (!cpick) return fail("INVALID");
          n.scenarioKey = cpick.key;
          applyScenarioDefaults(n, cpick, data);   // campaign=true · campHeroes/campHeroAuto 채움
          n.seats[1].ready = false;
          return done();
        }
        n.campaign = false;
        n.campHeroes = []; n.campHeroAuto = ["", ""];
        n.seats[1].ready = false;
        return done();
      }
      case "setup.difficulty": {
        if (!host) return fail("NOT_ALLOWED");
        if (!sc || diffOptions(sc.key).indexOf(ev.d) < 0) return fail("INVALID");
        var lockedD = sc.camp && sc.camp.villainExpert ? sc.camp.villainExpert : "";
        if (lockedD && diffExpertBase(ev.d) !== (lockedD === "expert")) return fail("INVALID");
        n.difficulty = ev.d;
        n.seats[1].ready = false;
        return done();
      }
      case "setup.module": {
        if (!host) return fail("NOT_ALLOWED");
        if (!sc || (sc.fixed && sc.fixed.length) || sc.noMods || isMultiMod(sc)) return fail("INVALID");
        var okMod = modulesFor(sc, data).some(function (m) { return m.key === ev.key; });
        if (!okMod) return fail("INVALID");
        n.module = ev.key;
        n.seats[1].ready = false;
        return done();
      }
      case "setup.modToggle": {
        if (!host) return fail("NOT_ALLOWED");
        if (!sc || !isMultiMod(sc)) return fail("INVALID");
        var pool = multiPool(sc, data).map(function (m) { return m.key; });
        if (pool.indexOf(ev.key) < 0) return fail("INVALID");
        var need = multiNeed(sc, 2);
        var idx = n.modules.indexOf(ev.key);
        if (idx >= 0) {
          if (!sc.hood && n.modules.length <= need) return fail("MIN");
          n.modules.splice(idx, 1);
        } else {
          if (n.modules.length >= need) return fail("MAX");
          n.modules.push(ev.key);
        }
        n.module = n.modules.length ? n.modules[0] : "";
        n.seats[1].ready = false;
        return done();
      }
      case "setup.mainscheme": {
        if (!host) return fail("NOT_ALLOWED");
        if (!sc || !sc.cwMain) return fail("INVALID");
        var stage = ev.stage === 2 ? 2 : 1;
        var list = (stage === 1 ? sc.cwMain.stage1 : sc.cwMain.stage2) || [];
        if (!list.some(function (x) { return x.code === ev.code; })) return fail("INVALID");
        if (stage === 1) n.mainScheme1 = ev.code; else n.mainScheme2 = ev.code;
        n.seats[1].ready = false;
        return done();
      }
      case "setup.hero": {
        if (seat !== 0 && seat !== 1) return fail("NOT_ALLOWED");
        if (ev.seat !== undefined && ev.seat !== seat) return fail("NOT_ALLOWED");   // 각자 자기 영웅만
        var h = heroOfKey(ev.key, data);
        if (!h) return fail("INVALID");
        if (n.campHeroAuto && n.campHeroAuto[seat]) return fail("CAMPAIGN_FIXED");   // M-5a 캠페인 자동 선택 잠금
        if (h.unlocked === false && !ctx.skipUnlock) return fail("LOCKED");         // M-18 각자 해금
        if (n.seats[1 - seat].heroKey === ev.key) return fail("TAKEN");             // M-19 중복 불가 + 예약
        if (n.seats[seat].heroKey === ev.key) return fail("SAME");
        n.seats[seat].heroKey = ev.key;
        n.seats[seat].deckPath = "";     // 영웅을 바꾸면 덱 선택 초기화(추천 기본 덱)
        n.seats[seat].deckJson = null;
        n.seats[seat].ready = false;     // 자기 변경 → 준비 해제
        return done();
      }
      case "setup.deck": {
        if (seat !== 0 && seat !== 1) return fail("NOT_ALLOWED");
        if (ev.seat !== undefined && ev.seat !== seat) return fail("NOT_ALLOWED");
        var myHero = n.seats[seat].heroKey;
        if (!myHero) return fail("NO_HERO");
        var path = ev.path || "";
        // 6단계 — 게스트 자기 덱 JSON: 있으면 호스트 기기에 없는 게스트 덱 경로도 허용(덱 규칙은 엔진이 시작 때 재검증)
        var dj = ev.deckJson || null;
        if (dj && (typeof dj !== "object" || dj.hero !== myHero || !dj.cards || !dj.cards.length)) dj = null;
        if (path !== "") {
          var deck = (data.decks || []).filter(function (x) { return x.path === path && x.hero === myHero; })[0];
          if (!deck && !dj) return fail("INVALID");
        }
        n.seats[seat].deckPath = path;
        n.seats[seat].deckJson = dj ? clone(dj) : null;
        n.seats[seat].ready = false;
        return done();
      }
      case "setup.ready": {
        if (seat !== 1) return fail("NOT_ALLOWED");   // 준비는 게스트만
        var want = ev.value !== false;
        if (want) {
          if (!n.scenarioKey) return fail("NO_SCENARIO");
          if (!n.seats[1].heroKey) return fail("NO_HERO");
        }
        if (n.seats[1].ready === want) return fail("SAME");
        n.seats[1].ready = want;
        return done();
      }
      case "setup.role": {
        if (!isMutGen(sc)) return fail("INVALID");
        if (seat !== 0 && seat !== 1) return fail("NOT_ALLOWED");
        if (ROLE_KEYS.indexOf(ev.key) < 0) return fail("INVALID");
        if (n.seats[seat].role) return fail("ROLE_LOCKED");         // 선택 즉시 잠금(고정)
        if (n.roleTurn !== seat) return fail("ROLE_TURN");          // 차례대로(M-17)
        if (n.seats[1 - seat].role === ev.key) return fail("TAKEN");// 같은 역할 불가
        n.seats[seat].role = ev.key;
        n.seats[1 - seat].ready = false;
        n.roleTurn = n.seats[1 - seat].role ? -1 : (1 - seat);
        return done();
      }
    }
    return fail("INVALID");
  }

  // SCENARIO 화면 단계(시나리오·난이도·모듈러·영웅 2명·역할·메인 음모)가 시작 가능한 구성인가 — [다음 →] 활성 조건
  function canProceedScenario(setup, d) {
    d = d || menuData() || {};
    if (!setup) return false;
    var sc = scenOf(setup.scenarioKey, d);
    if (!sc || !sc.open || (sc.camp && sc.camp.done)) return false;
    if (setup.campaign && !sc.campaign) return false;   // 6단계 — 캠페인 모드면 캠페인 시나리오여야 한다
    if (diffOptions(sc.key).indexOf(setup.difficulty) < 0) return false;
    if (sc.fixed && sc.fixed.length) { /* 원작 고정 구성 */ }
    else if (sc.noMods) { /* 모듈러 사용 X */ }
    else if (isMultiMod(sc)) {
      if ((setup.modules || []).length !== multiNeed(sc, 2)) return false;
    } else {
      var keys = modulesFor(sc, d).map(function (m) { return m.key; });
      if (!setup.module || keys.indexOf(setup.module) < 0) return false;
    }
    var h0 = setup.seats[0].heroKey, h1 = setup.seats[1].heroKey;
    if (!h0 || !h1 || h0 === h1) return false;
    if (isMutGen(sc)) {
      if (!setup.seats[0].role || !setup.seats[1].role || setup.seats[0].role === setup.seats[1].role) return false;
    }
    if (sc.cwMain) {
      var s1 = (sc.cwMain.stage1 || []).map(function (x) { return x.code; });
      var s2 = (sc.cwMain.stage2 || []).map(function (x) { return x.code; });
      if (s1.indexOf(setup.mainScheme1) < 0 || s2.indexOf(setup.mainScheme2) < 0) return false;
    }
    return true;
  }

  // DECK 화면의 [게임 시작] 활성 조건 — SCENARIO 구성 + DECK 단계 + 게스트 준비
  function canStart(setup, d) {
    if (!canProceedScenario(setup, d)) return false;
    if ((setup.stage || "scenario") !== "deck") return false;
    if (!setup.seats[1].ready) return false;
    return true;
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  3. 순수 전이 — 세션/로비 (reduce)
  // ══════════════════════════════════════════════════════════════════════════
  function reduce(prev, ev) {
    var s = clone(prev);
    var t = ev && ev.t ? ev.t : "";
    var P = (ev && ev.payload) || {};
    switch (t) {
      case "ui.openMulti":
        if (s.phase === "title" || s.phase === "lobby.menu") {
          s.phase = "lobby.menu"; s.joinInput = ""; s.joinError = ""; s.modal = null; s.errorCode = ""; s.role = "";
        }
        break;
      case "ui.backTitle":
        if (s.phase === "lobby.menu") { s.phase = "title"; s.joinInput = ""; s.joinError = ""; s.modal = null; s.errorCode = ""; }
        break;
      case "ui.create":
        if (s.phase === "title" || s.phase === "lobby.menu" || s.phase === "lobby.create.expired" || s.phase.indexOf("lobby.join.") === 0) {
          s.phase = "lobby.create.connecting"; s.joinError = ""; s.modal = null; s.errorCode = "";
          s.role = "host"; s.roomId = ""; s.seat = -1; s.seatToken = ""; s.seats = null; s.graceDeadline = null;
          s.relayEdit = false;
        }
        break;
      case "relay.created":
        if (s.phase === "lobby.create.connecting") {
          s.phase = "lobby.create.waiting";
          s.role = "host"; s.seat = 0;
          s.roomId = P.roomId || ""; s.seatToken = P.seatToken || "";
          s.version = P.version || ""; s.protocol = P.protocol == null ? Cfg.protocol : P.protocol;
          s.seats = P.seats || makeSeats(0);
          s.timers = P.timers || null; s.graceDeadline = P.graceDeadline || null;
          s.reconnecting = false;
        }
        break;
      case "relay.welcome":
        if (s.phase === "lobby.join.connecting") {
          s.phase = "room";
          s.role = P.role || "guest";
          s.seat = typeof P.seat === "number" ? P.seat : 1;
          s.roomId = P.roomId || s.joinInput; s.seatToken = P.seatToken || "";
          s.version = P.version || ""; s.protocol = P.protocol == null ? Cfg.protocol : P.protocol;
          s.seats = P.seats || makeSeats(1);
          s.timers = P.timers || null; s.graceDeadline = P.graceDeadline || null;
          s.setup = null;   // 호스트 로비 스냅샷(setup) 대기
          s.joinError = "";
          s.reconnecting = false;
        } else if (s.phase === "room" || s.phase === "starting" || s.phase === "playing" || s.phase === "ended" || s.phase === "lobby.create.waiting") {
          // 5단계 — 재접속 복구: welcome.seats[] 가 좌석 상태의 진실의 원천이다
          s.seats = P.seats || s.seats;
          s.graceDeadline = P.graceDeadline == null ? null : P.graceDeadline;
          s.timers = P.timers || s.timers;
          if (P.seatToken && !s.seatToken) s.seatToken = P.seatToken;
          if (typeof P.seat === "number" && (s.seat < 0 || s.phase === "lobby.create.waiting")) s.seat = P.seat;
          if (P.role) s.role = P.role;
          s.reconnecting = false;
          s.lastWelcome = { reconnected: !!P.reconnected, seat: P.seat, seats: P.seats || null, at: Date.now() };
          if (s.modal && s.modal.kind === "reconnecting") s.modal = null;
          s.modalMuteKind = "";
        }
        break;
      case "relay.seat":
        if (!P.seats) break;
        if (s.phase === "lobby.create.waiting") {
          if (P.changedSeat === 1 && P.connected && P.seats[1] && P.seats[1].occupied) {
            s.seats = P.seats; s.graceDeadline = P.graceDeadline || null;
            s.phase = "room"; s.seat = 0; s.role = "host";
          }
        } else if (s.phase === "room" || s.phase === "starting" || s.phase === "playing" || s.phase === "ended") {
          s.seats = P.seats; s.graceDeadline = P.graceDeadline || null;
          if (P.changedSeat === 1 && !P.connected && s.setup) {
            // 게스트 이탈 — 준비 해제(호스트는 시작 불가)
            s.setup.seats[1].ready = false;
            s.setup.version = (s.setup.version || 1) + 1;
          }
        }
        break;
      case "relay.error": {
        var code = P.code || "";
        if (s.phase === "lobby.create.connecting") {
          s.errorCode = code; s.phase = "lobby.create.expired";
          if (code === "VERSION_MISMATCH") s.modal = { kind: "versionMismatch", mine: P.actual || P.mine || myVersion(), theirs: P.expected || "" };
        } else if (s.phase === "lobby.create.waiting") {
          // 대기 중 받은 치명적 오류(예: Render 재시작으로 방이 사라져 재접속 join 이 ROOM_NOT_FOUND) →
          // 죽은 방 코드를 '대기' 로 계속 보여 주지 않고 만료 팝업([다시]/[취소])으로 바꾼다.
          if (P.fatal !== false) { s.errorCode = code; s.phase = "lobby.create.expired"; }
        } else if (s.phase === "lobby.join.connecting") {
          s.errorCode = code;
          if (code === "ROOM_NOT_FOUND" || code === "ROOM_EXPIRED") s.joinError = "방 없음";
          else if (code === "ROOM_FULL") s.joinError = "정원 초과";
          else if (code === "VERSION_MISMATCH") {
            s.joinError = "버전 불일치";
            s.modal = { kind: "versionMismatch", mine: P.actual || P.mine || myVersion(), theirs: P.expected || "" };
          } else if (code === "PROTOCOL_MISMATCH") s.joinError = "버전 불일치";
          else s.joinError = "연결 실패";
          s.phase = "lobby.join.error";
        } else if (s.phase === "room" || s.phase === "starting" || s.phase === "playing" || s.phase === "ended") {
          s.errorCode = code;
          // ROOM_NOT_FOUND — Render 슬립·재시작으로 릴레이 메모리의 방이 사라진 뒤 재접속 join 이 거절된 경우.
          // fatal 이라 자동 재접속은 멈추므로(replay 와 달리) '재접속 중' 모달에 갇히지 않게 방 종료 모달로 바꾼다.
          if (code === "ROOM_EXPIRED" || code === "ROOM_DELETED" || code === "ROOM_NOT_FOUND") { s.modal = { kind: "peerGone" }; s.ov = null; s.reconnecting = false; }
          else if (code === "REPLACED") { s.modal = { kind: "replaced" }; }
          else if (code === "PEER_OFFLINE") { toast("상대 연결 끊김"); }
        }
        break;
      }
      case "transport.closed":
        if (s.phase === "lobby.create.connecting") { s.phase = "lobby.create.expired"; s.errorCode = "CONNECTION_FAILED"; }
        else if (s.phase === "lobby.join.connecting") { s.phase = "lobby.join.error"; s.joinError = "연결 실패"; s.errorCode = "CONNECTION_FAILED"; }
        else if (s.phase === "room" || s.phase === "starting" || s.phase === "playing" || s.phase === "ended") {
          s.reconnecting = true;
          if (!s.modal) s.modal = { kind: "reconnecting" };
        }
        break;
      case "ui.joinOpen":
        if (s.phase === "title" || s.phase === "lobby.menu" || s.phase === "lobby.join.error" || s.phase === "lobby.join.input" || s.phase.indexOf("lobby.create.") === 0) {
          s.phase = "lobby.join.input"; s.joinInput = ""; s.joinError = ""; s.errorCode = ""; s.modal = null; s.relayEdit = false;
        }
        break;
      case "ui.joinInput":
        if (s.phase === "lobby.join.input" || s.phase === "lobby.join.error") {
          s.joinInput = sanitizeCode(P.value); s.joinError = ""; s.phase = "lobby.join.input"; s.errorCode = "";
        }
        break;
      case "ui.join":
        if ((s.phase === "lobby.join.input" || s.phase === "lobby.join.error") && s.joinInput.length >= Cfg.codeMin) {
          s.phase = "lobby.join.connecting"; s.joinError = ""; s.errorCode = ""; s.role = "guest";
        }
        break;
      case "ui.cancelCreate":
        if (s.phase === "lobby.create.connecting" || s.phase === "lobby.create.waiting" || s.phase === "lobby.create.expired") {
          s.phase = "title"; s.role = ""; s.roomId = ""; s.seat = -1; s.seatToken = "";
          s.seats = null; s.errorCode = ""; s.graceDeadline = null; s.modal = null; s.relayEdit = false;
        }
        break;
      case "ui.backLobby":
        if (s.phase === "lobby.join.input" || s.phase === "lobby.join.connecting" || s.phase === "lobby.join.error") {
          s.phase = "title"; s.joinInput = ""; s.joinError = ""; s.modal = null; s.errorCode = ""; s.role = ""; s.relayEdit = false;
        }
        break;
      case "ui.modalClose":
        s.modal = null;
        if (s.phase === "lobby.join.error" && s.modal === null && s.joinError === "버전 불일치") { s.phase = "lobby.join.input"; s.joinError = ""; }
        break;
      case "relay.lobbySnapshot":
        if ((s.phase === "room" || s.phase === "starting") && P.setup) {
          s.setup = P.setup;
          s.setupVersion = P.setup.version || (s.setupVersion + 1);
        } else if (s.phase === "ended" && P.setup) {
          // 2026-12-28 — 호스트가 종료 화면에서 [시나리오 선택]으로 돌아가면 게스트도 같은 SCENARIO 화면으로 합류한다
          s.phase = "room";
          s.setup = P.setup;
          s.setupVersion = P.setup.version || (s.setupVersion + 1);
          s.snap = null; s.ov = null; s.viewedSeat = null; s.modalMuteKind = ""; s.netModalDismissed = false;
          s.awaitStart = true;
        }
        break;
      case "ui.start":
        if (s.phase === "room" && P.canStart) s.phase = "starting";
        break;
      case "game.snapshot":
        if (s.phase === "room" || s.phase === "starting" || s.phase === "playing") s.phase = "playing";
        break;
      case "game.over":
        if (s.phase === "playing") s.phase = "ended";
        break;
      case "game.restart":
        if (s.phase === "ended") s.phase = "playing";
        break;
      case "ui.leaveRoom": {
        // 2026-12-28 — 상대 나감(peerGone)·만료/삭제/방 없음·lobby.* 등 어떤 비-타이틀 상태에서도
        //  [방 나가기]가 확실히 동작하도록 phase 조건을 없앤다. 깨끗이 비우고 팝업·모달을 닫는다.
        if (s.phase !== "title" || s.modal || s.role || s.roomId || s.snap || s.ov) {
          s.phase = "title"; s.role = ""; s.roomId = ""; s.seat = -1; s.seatToken = "";
          s.seats = null; s.setup = null; s.setupVersion = 0; s.graceDeadline = null; s.modal = null;
          s.errorCode = ""; s.viewedSeat = null; s.snap = null; s.ov = null;
          s.helpSel = {}; s.helpSeq = -1; s.netModalDismissed = false; s.modalMuteKind = "";
          s.guestDeckJson = null; s.helpPromptOptions = null; s.helpPromptId = null; s.awaitStart = false;
          s.joinInput = ""; s.joinError = ""; s.reconnecting = false; s.relayEdit = false; s.relayDraft = "";
          s.actionPending = null; s.breakPromptId = null; s.breakStartedAt = 0;
        }
        break;
      }
    }
    return s;
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  4. 인게임 오버레이 파생 (스냅샷 블록 → 표시 상태) — 순수 함수
  // ══════════════════════════════════════════════════════════════════════════
  function kangZoneOf(kang, idx) {
    var zones = (kang && kang.zones) || [];
    for (var i = 0; i < zones.length; i++) {
      var z = zones[i];
      if (z && (z.zone === idx || z.playerIndex === idx)) return z;
    }
    return zones[idx] || null;
  }

  function deriveOverlay(m, ui) {
    ui = ui || {};
    var o = { multi: false };
    if (!m || !m.net) return o;
    var role = m.net.role;
    if (role !== "host" && role !== "guest") return o;
    o.multi = true;
    o.role = role;
    var viewerIndex = (m.viewer && typeof m.viewer.index === "number") ? m.viewer.index : (role === "host" ? 0 : 1);
    o.viewerIndex = viewerIndex;
    o.opponentSeat = 1 - viewerIndex;
    o.net = m.net;
    o.pending = m.pending || null;
    o.help = m.help || null;
    o.restart = m.restartRequest || null;
    o.breakTimer = m.breakTimer || null;
    o.kang = m.kang || null;
    o.opponent = m.opponent || null;
    o.activePlayer = typeof m.activePlayer === "number" ? m.activePlayer : 0;
    o.viewedSeat = (ui.viewedSeat != null && ui.viewedSeat !== viewerIndex) ? ui.viewedSeat : viewerIndex;
    o.viewingOpp = o.viewedSeat !== viewerIndex;
    o.actionPending = ui.actionPending || null;   // 5단계 — 게스트 행동 전송 중/확인 대기
    o.campaign = !!(ui.campaign || (m && m.campaign));   // 6단계 — 캠페인 진행(복구 문구·재시작 문구)
    o.restartLabel = o.campaign ? "현재 스테이지 재시작" : "재시작";

    // 6단계 — 대납 help 계약 정규화: phase 4단계(idle|requested|helperTurn|resolved) · available · result(return|some|all)
    o.helpPhaseRaw = (o.help && o.help.phase) ? String(o.help.phase) : "idle";
    o.helpStage = helpStageOf(o.helpPhaseRaw);
    o.helpAvailable = !(o.help && o.help.available === false);
    o.helpResultNorm = normalizeHelpResult(o.help && o.help.result);
    o.helpOptionsNorm = (o.help && o.help.options) || [];
    o.helpResolved = o.helpStage === "resolved";

    // 5단계 — 릴레이 좌석 상태(seats[])로 상대 오프라인을 즉시 안다(스냅샷 net.peerOnline 은 호스트가 멈추면 오래된다)
    if (ui.seats) {
      var oppSeatState = ui.seats[1 - viewerIndex];
      if (oppSeatState && oppSeatState.occupied && !oppSeatState.connected) {
        var glLeft = ui.graceDeadline ? Math.max(0, Math.floor((Number(ui.graceDeadline) - Date.now()) / 1000)) : 0;
        o.net = Object.assign({}, o.net, { peerOnline: false, graceLeftSec: glLeft });
      }
    }

    // 모달 우선순위: 재시작 요청 > 재접속 중 > 리플레이 복구 > 복구 실패 > 상대 오프라인(유예/나감)
    var modal = null;
    if (o.restart && o.restart.state === "asked") {
      modal = (o.restart.from === viewerIndex) ? { kind: "restartMine" } : { kind: "restartAsked" };
    } else if (o.net.reconnecting) {
      modal = { kind: "reconnecting" };
    } else if (o.net.replay && o.net.replay.active) {
      modal = { kind: "replay", done: num(o.net.replay.done), total: num(o.net.replay.total) };
    } else if (o.net.replay && o.net.replay.error) {
      modal = { kind: "replayFail" };
    } else if (o.net.peerOnline === false) {
      if (num(o.net.graceLeftSec) > 0) modal = { kind: "peerOfflineGrace" };
      else modal = { kind: "peerGone" };
    }
    o.modalRaw = modal ? modal.kind : "";
    // 6단계 — '대기' 로 접은 모달: 같은 상태(같은 kind)가 이어지는 동안만 숨긴다
    o.modalMuted = "";
    if (modal && ui.modalMute && modal.kind === ui.modalMute) { o.modalMuted = ui.modalMute; modal = null; }
    o.modal = modal;

    // 상단 대기 배지 (비차단)
    var badge = "";
    if (o.help && o.help.phase === "helperTurn" && o.help.requester === viewerIndex) badge = "지원 대기";
    else if (o.pending && o.pending.kind && o.pending.kind !== "none" && o.pending.owner !== viewerIndex) badge = "상대 확인";
    else if (o.net.peerOnline === false) badge = "연결 끊김";
    o.breakActive = !!(o.breakTimer && o.breakTimer.active);
    if (o.breakActive) badge = "";   // breakTimer.active 이면 그 자리엔 쉬는 시간 배지만
    o.netBadge = badge;

    // 대납 (M-7) — 지원자 차례면 기존 #payBar + 손패 카드 직접 탭(솔로 자원 지불과 같은 UX)
    o.helpHelperTurn = !!(o.help && o.help.phase === "helperTurn" && o.help.helper === viewerIndex);
    o.helpLocked = !!(o.help && (o.help.phase === "requested" || o.help.phase === "helperTurn") && o.help.requester === viewerIndex);
    o.helpCanRequest = !!(o.help && (!o.help.phase || o.help.phase === "idle") && o.help.available !== false && !(o.opponent && o.opponent.defeated));

    // 캉 시간대 (M-10) — 요약 띠 없이, 상대 매트로 넘겨 보면 상대 시간대의 빌런·음모를 통째로 그린다
    o.kangSplit = false;
    o.oppZone = null;
    o.crossBlocked = false;
    if (o.kang && o.kang.split) {
      o.kangSplit = true;
      o.oppZone = kangZoneOf(o.kang, o.kang.opponentZone);
      if (o.kang.crossBlocked && o.viewedSeat === o.opponentSeat) o.crossBlocked = true;
    }
    // 교차 차단이면 상대 매트를 보는 동안 기존 상단 배지 자리에 알린다(별도 띠·오버레이 없음)
    if (o.crossBlocked && !o.breakActive) o.netBadge = "교차 차단";
    // 5단계 — 게스트 행동 전송 중/확인 대기 배지 (action_ack · state · error 수신 시 해제)
    if (o.actionPending && !o.breakActive) o.netBadge = (o.actionPending.state === "sending") ? "전송 중" : "확인 대기";
    // 6단계 — '대기' 로 접은 재접속 중엔 상단 배지로 상태를 남긴다
    if (o.modalMuted === "reconnecting" && !o.breakActive && !o.netBadge) o.netBadge = "복구 중";
    // 상대 매트로 전환 가능한가 — opponent 블록이 있고 관전(생존자 매트 하나)이 아닐 때
    o.canViewOpp = canViewOppMat(m);

    // 판 종료 · 재대결 (M-14)
    o.overMulti = !!(m.gameOver);
    o.restartMine = !!(o.restart && o.restart.state === "asked" && o.restart.from === viewerIndex);
    return o;
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  5. 릴레이 전송 — 5단계: 실제 WebSocket 클라이언트(createWsTransport) + 오프라인 Mock
  //      · WS create 가 표준 흐름(POST /room 보조 API 는 쓰지 않는다 · 해제는 deleteRoom)
  //      · ping(timers.pingIntervalSeconds, 기본 20초) · 지수 백오프 재접속
  //      · REPLACED(4004) · fatal error 는 재접속하지 않는다 · 깔끔한 종료
  // ══════════════════════════════════════════════════════════════════════════
  function createWsTransport(url, cb) {
    // cb = { sendFirst(ws), onFrame(frame), onAuthed(frame), onClosed(code) }
    return {
      url: url, ws: null, closed: true, intentional: false, fatal: false, code: 0, openedAt: 0, lastPongAt: 0,
      open: function () {
        var self = this;
        self.intentional = false; self.fatal = false; self.code = 0;
        try { self.ws = new WebSocket(self.url); } catch (e) { self.ws = null; self.closed = true; return false; }
        var ws = self.ws;
        self.closed = false; self.openedAt = Date.now(); self.lastPongAt = Date.now();
        ws.onopen = function () { if (self.ws !== ws) return; try { cb.sendFirst(ws); } catch (e) { } };
        ws.onmessage = function (ev) {
          if (self.ws !== ws) return;
          var frame = null;
          try { frame = JSON.parse(ev.data); } catch (e) { return; }
          if (!frame || !frame.type) return;
          if (frame.type === "pong") { self.lastPongAt = Date.now(); cb.onFrame(frame); return; }
          if (frame.type === "welcome" || frame.type === "created") cb.onAuthed(frame);
          if (frame.type === "error" && frame.payload && frame.payload.fatal !== false) self.fatal = true;
          cb.onFrame(frame);
        };
        ws.onclose = function (ev) {
          if (self.ws !== ws) return;
          self.ws = null; self.closed = true; self.code = (ev && ev.code) || 0;
          cb.onClosed(self.code);
        };
        ws.onerror = function () { };
        return true;
      },
      send: function (obj) {
        if (!this.ws || this.ws.readyState !== 1) return false;
        try { this.ws.send(JSON.stringify(obj)); return true; } catch (e) { return false; }
      },
      close: function (code) {
        this.intentional = true;
        var ws = this.ws; this.ws = null; this.closed = true;
        if (ws) {
          try { ws.onopen = null; ws.onmessage = null; ws.onclose = null; ws.onerror = null; } catch (e) { }
          try { ws.close(code || 1000); } catch (e) { }
        }
      }
    };
  }

  var relay = {
    ws: null, mockTimer: 0, pingTimer: 0, open: false, nonce: 0,
    kind: "", opts: null, authed: false, reconnecting: false, attempt: 0, reconnectTimer: 0, outbox: [], lastPongAt: 0,
    openConn: function (kind, opts) {
      var self = this;
      self.close(true);
      opts = opts || {};
      self.kind = kind; self.opts = clone(opts); self.authed = false; self.attempt = 0; self.outbox = [];
      if (!Cfg.relayUrl) {
        self.open = true;
        self.mockTimer = setTimeout(function () {
          self.mockTimer = 0;
          if (!self.open) return;
          var v = opts.version || myVersion();
          if (kind === "create") {
            onRelayFrame({ type: "created", payload: mockWelcome(0, v, Cfg.mockRoomId) });
          } else if (kind === "join") {
            var code = opts.roomId || "";
            if (code === "NOPE") { onRelayFrame({ type: "error", payload: { code: "ROOM_NOT_FOUND", fatal: true } }); return; }
            if (code === "FULL") { onRelayFrame({ type: "error", payload: { code: "ROOM_FULL", fatal: true } }); return; }
            onRelayFrame({ type: "welcome", payload: mockWelcome(1, v, code || Cfg.mockRoomId) });
          }
        }, 20);
        return;
      }
      self.connect();
    },
    connect: function () {
      var self = this;
      self.ws = createWsTransport(Cfg.relayUrl, {
        sendFirst: function (ws) {
          var o = self.opts || {};
          var p = self.kind === "create"
            ? { version: o.version || myVersion(), protocol: Cfg.protocol }
            : { roomId: o.roomId || "", version: o.version || myVersion(), protocol: Cfg.protocol };
          if (o.seatToken) p.seatToken = o.seatToken;
          try { ws.send(JSON.stringify({ type: self.kind, payload: p })); } catch (e) { }
        },
        onFrame: function (frame) { onRelayFrame(frame); },
        onAuthed: function (frame) { self.onAuthed(frame); },
        onClosed: function (code) { self.onClosed(code); }
      });
      try { self.ws.open(); } catch (e2) { }
    },
    onAuthed: function (frame) {
      var self = this;
      self.open = true; self.authed = true; self.lastPongAt = Date.now();
      self.reconnecting = false; self.attempt = 0;
      if (self.reconnectTimer) { clearTimeout(self.reconnectTimer); self.reconnectTimer = 0; }
      var t = frame && frame.payload && frame.payload.timers;
      self.startPing(t && t.pingIntervalSeconds ? t.pingIntervalSeconds : null);
    },
    onClosed: function (code) {
      var self = this;
      self.open = false; self.stopPing();
      if (self.ws && self.ws.intentional) return;
      if (self.ws && self.ws.fatal) {
        // REPLACED(4004)·ROOM_EXPIRED 등 fatal error — error 프레임이 먼저 처리됐고 재접속하지 않는다
        if (code === 4004 && !(S.modal && S.modal.kind === "replaced")) dispatch({ t: "relay.error", payload: { code: "REPLACED", fatal: true } });
        return;
      }
      if (self.authed && S.phase !== "lobby.create.connecting" && S.phase !== "lobby.join.connecting") {
        // 방 안에서 끊김 → 자동 재접속(지수 백오프). welcome.seats[] 로 좌석 상태를 복구한다
        if (!self.reconnecting) { self.reconnecting = true; dispatch({ t: "transport.closed" }); }
        self.scheduleReconnect();
        return;
      }
      self.authed = false;
      if (code === 4004) { dispatch({ t: "relay.error", payload: { code: "REPLACED", fatal: true } }); return; }
      onTransportClosed();
    },
    scheduleReconnect: function () {
      var self = this;
      if (self.reconnectTimer) return;
      var delay = Math.min(Cfg.reconnectMaxMs, Math.round(Cfg.reconnectBaseMs * Math.pow(2, Math.min(8, self.attempt))));
      self.reconnectTimer = setTimeout(function () {
        self.reconnectTimer = 0;
        if (!self.reconnecting) return;
        self.attempt++;
        // 같은 좌석 토큰으로 join → welcome(reconnected:true, seats[])
        self.kind = "join";
        self.opts = {
          roomId: S.roomId || (self.opts && self.opts.roomId) || "",
          version: S.version || myVersion(),
          protocol: Cfg.protocol,
          seatToken: S.seatToken || (self.opts && self.opts.seatToken) || ""
        };
        self.connect();
      }, delay);
    },
    send: function (type, payload) {
      payload = payload || {};
      if (this.ws) {
        if (!this.ws.closed && this.ws.send({ type: type, payload: payload })) return true;
        // 재접속 중 — 게임 메시지는 outbox 에 쌓아 두었다가 welcome 뒤 보낸다
        if (this.reconnecting && (type === "action" || type === "help" || type === "restart" || type === "breakTimer" || type === "resync")) {
          this.outbox.push({ type: type, payload: payload });
          return "queued";
        }
        return false;
      }
      if (!this.open) return false;   // Mock 도 아니고 연결도 없다
      return true;   // Mock — 전송 성공으로 본다
    },
    flushOutbox: function () {
      var self = this;
      if (!self.outbox.length) return;
      var q = self.outbox.slice(); self.outbox.length = 0;
      q.forEach(function (item) {
        var r = self.send(item.type, item.payload);
        if (r === true && item.type === "action" && S.actionPending && S.actionPending.actionId === item.payload.actionId && S.actionPending.state === "sending") {
          S.actionPending.state = "waiting";
          refreshOverlay();
        }
      });
    },
    ping: function () {
      var tr = this.ws;
      if (!tr || tr.closed) return false;
      this.nonce++;
      return tr.send({ type: "ping", payload: { nonce: "p-" + this.nonce } });
    },
    startPing: function (sec) {
      var self = this;
      self.stopPing();
      var p = Number(sec) > 0 ? Number(sec) : Cfg.pingIntervalSec;
      var every = Math.max(5, p) * 1000;
      self.pingTimer = setInterval(function () {
        var tr = self.ws;
        if (!self.open || !tr || tr.closed) return;
        // pong 가 오래 없으면 죽은 소켓으로 보고 닫는다 → onClosed → 재접속
        if (self.lastPongAt && Date.now() - self.lastPongAt > Math.max(every * 2, 45000)) {
          try { tr.ws && tr.ws.close(); } catch (e) { }
          return;
        }
        self.ping();
      }, every);
    },
    stopPing: function () { if (this.pingTimer) { clearInterval(this.pingTimer); this.pingTimer = 0; } },
    close: function (silent) {
      this.open = false;
      this.reconnecting = false; this.attempt = 0; this.authed = false; this.outbox = [];
      if (this.reconnectTimer) { clearTimeout(this.reconnectTimer); this.reconnectTimer = 0; }
      if (this.mockTimer) { clearTimeout(this.mockTimer); this.mockTimer = 0; }
      this.stopPing();
      if (this.ws) { var tr = this.ws; this.ws = null; try { tr.close(1000); } catch (e) { } }
      void silent;
    }
  };
  function mockWelcome(seat, version, roomId) {
    return {
      roomId: roomId, seat: seat, role: seat === 0 ? "host" : "guest",
      seatToken: "mock-" + (seat === 0 ? "host" : "guest") + "-token",
      version: version, protocol: Cfg.protocol, reconnected: false,
      seats: [ { seat: 0, role: "host", connected: true, occupied: true, version: version, protocol: Cfg.protocol, joinedAt: 0, connectedAt: 0, lastSeenAt: 0 },
               { seat: 1, role: "guest", connected: seat === 1, occupied: seat === 1, version: null, protocol: null, joinedAt: null, connectedAt: null, lastSeenAt: null } ],
      timers: { hostGraceSeconds: 300, idleCloseSeconds: 600, pingIntervalSeconds: 20, authTimeoutSeconds: 10, hostFirstConnectGraceSeconds: 180, roomTtlSeconds: 43200, seatCount: 2 },
      roomExpiresAt: 0, graceDeadline: null
    };
  }
  function onTransportClosed() {
    if (S.phase === "lobby.create.connecting" || S.phase === "lobby.join.connecting" ||
        S.phase === "room" || S.phase === "starting" || S.phase === "playing" || S.phase === "ended") {
      dispatch({ t: "transport.closed" });
    }
  }

  // 릴레이 프레임 수신 (웹소켓 onmessage 또는 브리지 {t:"multi",kind:"frame"})
  function onRelayFrame(frame) {
    if (!frame || !frame.type) return;
    var t = frame.type, p = frame.payload || {};
    if (t === "pong") { relay.lastPongAt = Date.now(); return; }
    if (t === "created") { dispatch({ t: "relay.created", payload: p }); return; }
    if (t === "welcome") { dispatch({ t: "relay.welcome", payload: p }); return; }
    if (t === "seat") { dispatch({ t: "relay.seat", payload: p }); return; }
    if (t === "error") {
      if (S.actionPending) clearActionPending();   // 오류(error) 수신 시 확인 대기 해제
      dispatch({ t: "relay.error", payload: p });
      return;
    }
    if (t === "snapshot") {
      // 로비 스냅샷(setup) / 게임 상태 스냅샷(GuestNet, BoardSnapshot.BuildFor 결과)
      if (p.kind === "lobby") { dispatch({ t: "relay.lobbySnapshot", payload: p }); return; }
      if (p.kind === "start" || p.kind === "state") {
        if (p.setup) dispatch({ t: "relay.lobbySnapshot", payload: p });
        var st = p.state || p.snapshot || (p.t === "snapshot" ? p : null);
        if (st && window.MC && window.MC.recv) window.MC.recv(st);
        return;
      }
      if (window.MC && window.MC.recv) window.MC.recv(p);   // 엔진 스냅샷 → app.js applySnapshot → onState
      return;
    }
    if (t === "prompt") { deliverPromptPayload(p); return; }
    if (t === "action") {
      if (p.kind === "setup" && S.role === "host" && S.setup) { applyGuestAction(p); return; }
      if (p.kind === "ack" || p.kind === "action_ack") {   // 호스트 확인 응답 → 확인 대기 해제
        clearActionPending(p.actionId || p.ackActionId || p.ackOf || p.of || "");
        return;
      }
      // 호스트(휴대폰 방장)가 받은 게스트의 게임 행동 — 브리지/엔진 연결 자리(뮤쟈)
      if (S.role === "host" && typeof hooks.onGuestAction === "function") { try { hooks.onGuestAction(clone(p)); } catch (e) { if (window.console) console.error(e); } }
      return;
    }
    if (t === "resync") {   // 게스트 → 호스트: 전체 스냅샷 재요청
      if (S.role === "host" && typeof hooks.onResync === "function") { try { hooks.onResync(clone(p)); } catch (e2) { if (window.console) console.error(e2); } }
      return;
    }
    if (t === "restart") { applyRestartFrame(p); if (S.role === "host") bridgeCmd({ cmd: "multiGuestFrame", type: "restart", payload: clone(p) }); return; }
    if (t === "breakTimer") { applyBreakTimerFrame(p); return; }
    if (t === "help") { applyHelpFrame(p); if (S.role === "host") bridgeCmd({ cmd: "multiGuestFrame", type: "help", payload: clone(p) }); return; }
  }

  // 릴레이 prompt payload → app.js 프롬프트/결제 메시지로 전달.
  //  · { t:"prompt"|"pay", ... } 그대로  · { kind:"pay", pay:{...} }  · { kind:"choice", prompt:{...} }
  //  · 평면 { kind, id, title, options:[...] }   · id 가 없는 최소 통지({kind,owner,public,title})는 무시(스냅샷 pending 이 진실)
  function promptMessageOf(p) {
    if (!p) return null;
    if (p.t === "prompt" || p.t === "pay") return p;
    if (p.t === "bigcard" || p.t === "reveal") return p;   // M-13 확인 창(차례 플레이어가 넘김)
    if (p.kind === "pay" && p.pay && typeof p.pay === "object") return Object.assign({ t: "pay" }, p.pay);
    if (p.prompt && typeof p.prompt === "object") return Object.assign({ t: "prompt" }, p.prompt);
    if (typeof p.id === "number") return Object.assign({}, p, { t: p.kind === "pay" ? "pay" : "prompt" });
    return null;
  }
  function deliverPromptPayload(p) {
    var m = promptMessageOf(p);
    if (!m) return;
    // 쉬는 시간(44046) 타이머 창 — 열릴 때 breakTimer start 를 양쪽에 알린다(M-21)
    if (m.t === "prompt" && m.breakTimer && S.ov && S.ov.multi) {
      S.breakPromptId = m.id;
      S.breakStartedAt = Date.now();
      sendBreakTimer("start", 0);
    }
    // 대납 지원자에게 오는 엔진 pay 프롬프트(source:"help" 옵션) — 스냅샷 help.options 가 없어도
    // 손패·보드 카드 탭 선택 후보로 쓴다. [지원]/[반환]은 #payBar 버튼만 쓴다(카드 이름 버튼 없음).
    if (m.t === "pay" && Array.isArray(m.options)) {
      var hopts = m.options.filter(function (o) { return o && o.source === "help"; });
      if (hopts.length) { S.helpPromptOptions = clone(m.options); S.helpPromptId = m.id; }
    }
    if (window.MC && window.MC.recv) window.MC.recv(m);
    // app.js 가 결제 바(#payBar)를 그린 뒤 — 대납 지원 모드면 카드 이름 버튼을 지우고 카드 표시를 다시 입힌다
    if (S.ov && S.ov.multi) applyOverlayDom();
  }

  // 호스트: 게스트의 셋업 action 재검증 (해금은 게스트 기기 책임 — 존재·중복만 재확인)
  function applyGuestAction(ap) {
    var ev = { t: "setup." + (ap.type || "") };
    ["key", "d", "path", "value", "code", "stage", "deckJson"].forEach(function (k) { if (ap[k] !== undefined) ev[k] = ap[k]; });
    var res = applySetup(S.setup, ev, { seat: 1, role: "guest", data: menuData(), skipUnlock: true });
    if (!res.ok) return;
    S.setup = res.setup;
    S.setupVersion = S.setup.version;
    pushLobbySnapshot();
    syncViews(ev);
  }

  var actionSeq = 0;
  function nextActionId() { actionSeq++; return "a-" + actionSeq; }

  function pushLobbySnapshot() {
    if (S.role !== "host" || !S.setup) return;
    relay.send("snapshot", { kind: "lobby", setup: clone(S.setup) });
  }

  // ── 5단계 — 게스트 행동 전송(릴레이 action) · 확인 대기 · 대납/재시작/쉬는 시간 프레임 ──
  function currentStateVersion() { return num(S.snap && S.snap.stateVersion); }
  function isGuestMulti() {
    return !!(S.ov && S.ov.multi && S.ov.role === "guest") || (S.role === "guest" && (S.phase === "playing" || S.phase === "starting" || S.phase === "ended"));
  }
  function setActionPending(ap, state) {
    S.actionPending = {
      actionId: ap.actionId, kind: ap.kind, cmd: ap.cmd || "", id: ap.id != null ? ap.id : -1,
      stateVersion: num(ap.stateVersion), state: state, at: Date.now()
    };
    refreshOverlay();
  }
  function clearActionPending(actionId) {
    if (!S.actionPending) return;
    if (actionId && S.actionPending.actionId && String(actionId) !== String(S.actionPending.actionId)) return;
    S.actionPending = null;
    refreshOverlay();
  }
  // 게스트 행동 하나를 릴레이 action 메시지로 보낸다 — actionId + stateVersion(기준 스냅샷 버전) 포함
  function sendAction(kind, extra) {
    var ap = Object.assign({ kind: kind, actionId: nextActionId(), stateVersion: currentStateVersion() }, extra || {});
    ap.baseVersion = ap.stateVersion;
    var r = relay.send("action", ap);
    if (r === "queued") { setActionPending(ap, "sending"); return ap; }   // 재접속 중 → 전송 중
    if (r === true) { setActionPending(ap, "waiting"); return ap; }       // 전송됨 → 확인 대기
    toast("연결 끊김");
    return null;
  }
  // app.js 엔진 명령(cmd) → 게스트 릴레이 action
  function sendGuestCmd(obj) {
    var cmd = obj && obj.cmd;
    if (!cmd) return false;
    var extra = {};
    Object.keys(obj).forEach(function (k) { if (k !== "cmd") extra[k] = obj[k]; });
    if (cmd === "answer" || cmd === "choose") return !!sendAction("answer", { id: extra.id, index: extra.index });
    if (cmd === "answerMulti") return !!sendAction("answer", { id: extra.id, indexes: extra.indexes });
    if (cmd === "pay") return !!sendAction("pay", { id: extra.id, indexes: extra.indexes });
    if (cmd === "payAuto") return !!sendAction("pay", { id: extra.id, auto: true });
    if (cmd === "cancel") return !!sendAction("cancel", { id: extra.id });
    if (cmd === "boostAck") return !!sendAction("ack", { id: extra.id });
    if (cmd === "mulligan") return !!sendAction("action", { cmd: "mulligan", picks: extra.picks || [] });
    // 행동 명령 — play · playFromDiscard · activate · allyAttack · allyThwart · attack · attackTarget ·
    //            thwart · thwartTarget · recover · flip · heroAbility · alterAbility · endTurn · start …
    return !!sendAction("action", Object.assign({ cmd: cmd }, extra));
  }
  function sendBreakTimer(action, elapsedSec) {
    relay.send("breakTimer", { action: action, by: num(S.ov && S.ov.viewerIndex != null ? S.ov.viewerIndex : S.seat), elapsedSec: num(elapsedSec) });
  }

  // 재시작 프레임(M-14) — 스냅샷 restartRequest{state,from,seq} 가 진실이고 프레임은 즉시 반영용
  //   · 계약: state "none"|"asked"|"accepted"|"declined" · from(요청 좌석) · seq
  //   · 프레임은 {state, from, seq} 직접 또는 {decision:"request"|"accept"|"decline"|"cancel", by?}
  function applyRestartFrame(p) {
    if (!S.snap) return;
    var viewer = (S.ov && S.ov.viewerIndex != null) ? S.ov.viewerIndex : (S.seat >= 0 ? S.seat : (S.role === "host" ? 0 : 1));
    var rr = Object.assign({ state: "none", from: -1, seq: 0 }, S.snap.restartRequest || {});
    if (p && (p.state === "none" || p.state === "asked" || p.state === "accepted" || p.state === "declined")) {
      rr.state = p.state;
      if (p.from != null) rr.from = num(p.from);
      if (p.seq != null) rr.seq = num(p.seq);
      if (p.state === "declined") toast(num(rr.from) === viewer ? "재시작 거절" : "유지");
      if (p.state === "none") { rr.from = -1; }
      S.snap.restartRequest = rr;
      refreshOverlay();
      return;
    }
    var d = p.decision || "";
    if (d === "request") { rr.state = "asked"; rr.from = (p.by != null ? num(p.by) : 1 - viewer); rr.seq = (p.seq != null ? num(p.seq) : num(rr.seq) + 1); rr.requestId = p.requestId || rr.requestId || ""; }
    else if (d === "accept") { rr.state = "accepted"; }
    else if (d === "decline") { rr.state = "declined"; toast(num(rr.from) === viewer ? "재시작 거절" : "유지"); }
    else if (d === "cancel" || d === "ack") { rr.state = "none"; rr.from = -1; }
    S.snap.restartRequest = rr;
    refreshOverlay();
  }

  // 쉬는 시간 프레임(M-21) — 스냅샷 breakTimer 가 진실이고 프레임은 즉시 반영용
  function applyBreakTimerFrame(p) {
    if (!S.snap) return;
    var bt = Object.assign({ active: false, by: -1, elapsedSec: 0, healPerMinute: 1 }, S.snap.breakTimer || {});
    if (p.action === "stop") { bt.active = false; bt.elapsedSec = num(p.elapsedSec); }
    else { bt.active = true; bt.by = num(p.by); bt.elapsedSec = num(p.elapsedSec); }
    S.snap.breakTimer = bt;
    refreshOverlay();
  }

  // 대납(help) 프레임(M-7) — 결과(result)는 help.result 로 통일: return | some | all
  //   계약: phase idle|requested|helperTurn|resolved(엔진: returned|settled|cancelled) · available · options[] · result · picked[] · need · title · seq
  function applyHelpFrame(p) {
    if (!S.snap) return;
    var viewer = (S.ov && S.ov.viewerIndex != null) ? S.ov.viewerIndex : (S.seat >= 0 ? S.seat : 0);
    var h = Object.assign({ phase: "idle", requester: -1, helper: -1, title: "", need: 0, paid: 0, seq: 0 }, S.snap.help || {});
    if (p.available != null) h.available = (p.available !== false);
    if (p.phase === "returned" || p.phase === "resolved") {
      h.phase = p.phase === "resolved" ? "settled" : "returned";
      var res = normalizeHelpResult(p.result) || "return";
      h.result = res;
      if (p.picked) { h.picked = clone(p.picked); h.paid = h.picked.length; }
      if (res === "all") h.paid = num(h.need);
      if (h.requester === viewer) toast(res === "all" ? "전부 지원" : (res === "some" ? "일부 지원" : "반환"));
      else if (h.helper === viewer) toast(res === "all" ? "전부 지원됨" : (res === "some" ? "일부 지원됨" : "반환됨"));
    } else if (p.phase === "requested") {
      h.phase = "requested"; h.requester = num(p.requester); h.helper = num(p.helper); h.need = num(p.need); h.title = p.title || h.title; h.seq = (p.seq != null ? num(p.seq) : num(h.seq) + 1);
      if (h.helper === viewer) toast("지원 요청");
    } else if (p.phase === "helperTurn") {
      h.phase = "helperTurn"; h.requester = num(p.requester); h.helper = num(p.helper);
      if (p.need != null) h.need = num(p.need);
      if (p.options) h.options = clone(p.options);
      h.title = p.title || h.title; h.seq = (p.seq != null ? num(p.seq) : num(h.seq) + 1);
      if (h.helper === viewer) toast("지원 요청");
    } else if (p.phase === "settled" || p.phase === "cancelled") { h.phase = p.phase; }
    S.snap.help = h;
    refreshOverlay();
    syncHelpMarks();
  }

  // 5단계 — 게스트일 때 app.js 의 엔진 명령(MCBridge.send)을 릴레이 action 으로 가로챈다
  var origBridgeSend = (window.MCBridge && typeof window.MCBridge.send === "function") ? window.MCBridge.send : null;
  if (window.MCBridge) {
    window.MCBridge.send = function (obj) {
      if (isGuestMulti() && obj && obj.cmd) {
        if (obj.cmd === "restart") { requestRestart(); return true; }   // M-14 재시작 동의/거절 흐름
        if (obj.cmd === "quit") { dispatch({ t: "ui.leaveRoom" }); return true; }
        return sendGuestCmd(obj);
      }
      return origBridgeSend ? origBridgeSend.apply(this, arguments) : false;
    };
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  6. 이벤트 디스패치 · 부수효과
  // ══════════════════════════════════════════════════════════════════════════
  function bridgeCmd(obj) { return origBridgeSend ? origBridgeSend(obj) : false; }
  // 6단계 — 호스트 시작 요청: menu.js startGame() 과 같은 필드명 + 멀티 필드(multi·players:2·hero2·guestDeckJson)
  function guestDeckJsonOf(setup) {
    if (!setup || !setup.seats || !setup.seats[1]) return null;
    var g = setup.seats[1];
    if (g && g.deckJson && g.deckJson.cards && g.deckJson.cards.length) return g.deckJson;
    if (S.guestDeckJson && g && S.guestDeckJson.hero === g.heroKey) return S.guestDeckJson;
    return null;
  }
  function hostStartRequest(setup) {
    if (!setup) return null;
    var d = menuData() || {};
    var sc = scenOf(setup.scenarioKey, d);
    var s0 = setup.seats[0], s1 = setup.seats[1];
    var req = {
      cmd: "start", multi: true, players: 2,
      scenario: setup.scenarioKey,
      hero: s0.heroKey, hero2: s1.heroKey,
      difficulty: setup.difficulty || "normal",
      module: setup.module || "",
      decks: [s0.deckPath || "", s1.deckPath || ""]
    };
    if (setup.modules && setup.modules.length) req.modules = setup.modules.slice();
    if (sc && sc.cwMain) { req.mainScheme1 = setup.mainScheme1 || ""; req.mainScheme2 = setup.mainScheme2 || ""; }
    var gj = guestDeckJsonOf(setup);
    if (gj) req.guestDeckJson = clone(gj);
    return req;
  }
  var hooks = {
    // 6단계 — 호스트 시작: 멀티 호스트 세션(전송 통로)을 붙이고 실제 게임 시작 명령(cmd:"start")을 보낸다
    onStart: function (setup) {
      bridgeCmd({ cmd: "multiHostOn" });
      var req = hostStartRequest(setup || S.setup);
      if (req) bridgeCmd(req);
    },
    onGuestAction: function (p) { bridgeCmd({ cmd: "multiGuestAction", payload: p }); },
    onHostReconnected: function () { bridgeCmd({ cmd: "multiResync" }); },
    onResync: function () { bridgeCmd({ cmd: "multiResync" }); },
    getCampHeroes: null
  };

  function dispatch(ev) {
    ev = ev || {};
    if (!ev.t) return;
    if (ev.t === "ui.start") ev = { t: "ui.start", payload: { canStart: !!(S.setup && canStart(S.setup, menuData())) } };

    if (ev.t.indexOf("setup.") === 0) {
      if (!S.setup || (S.phase !== "room" && S.phase !== "starting")) return;
      var res = applySetup(S.setup, ev, { seat: S.seat, role: S.role, data: menuData() });
      if (!res.ok) { if (res.toast) toast(res.toast); return; }
      S.setup = res.setup;
      S.setupVersion = S.setup.version;
      afterSetupChange(ev);
      return;
    }
    var before = S;
    var next = reduce(S, ev);
    S = next;
    sideEffects(before, ev);
    syncViews(ev);
  }

  function afterSetupChange(ev) {
    if (S.role === "host") pushLobbySnapshot();
    else if (S.role === "guest") {
      var ap = { kind: "setup", actionId: nextActionId(), type: ev.t.slice(6), baseSetupVersion: S.setup.version };
      ["key", "d", "path", "value", "code", "stage", "deckJson"].forEach(function (k) { if (ev[k] !== undefined) ap[k] = ev[k]; });
      relay.send("action", ap);
    }
    syncViews(ev);
  }

  function deleteRoom(code, token) {
    try {
      var base = String(Cfg.relayUrl || "").replace(/^ws/, "http").replace(/\/ws.*$/, "");
      if (!base || !token) return;
      fetch(base + "/room/" + encodeURIComponent(code), { method: "DELETE", headers: { "X-Seat-Token": token } });
    } catch (e) { }
  }

  function sideEffects(before, ev) {
    var t = ev.t, P = ev.payload || {};
    if (t === "ui.create") {
      relay.openConn("create", { version: myVersion(), protocol: Cfg.protocol });
    } else if (t === "ui.cancelCreate") {
      if (before.role === "host" && before.roomId) deleteRoom(before.roomId, before.seatToken);
      relay.close(true);
    } else if (t === "ui.join") {
      if (S.phase === "lobby.join.connecting") relay.openConn("join", { roomId: S.joinInput, version: myVersion(), protocol: Cfg.protocol });
    } else if (t === "ui.backLobby") {
      relay.close(true);
    } else if (t === "relay.created" || t === "relay.welcome") {
      relay.startPing(S.timers && S.timers.pingIntervalSeconds);
      var wasInRoom = before.phase === "room" || before.phase === "starting" || before.phase === "playing" || before.phase === "ended" || before.phase === "lobby.create.waiting";
      if (wasInRoom && t === "relay.welcome") {
        // 5단계 재접속 복구 — welcome.seats[] 로 좌석을 되살렸다. 게스트는 전체 스냅샷을 다시 청한다(M-6).
        if (S.role === "guest" && (S.phase === "room" || S.phase === "starting" || S.phase === "playing" || S.phase === "ended")) {
          relay.send("resync", { reason: "reconnect", stateVersion: currentStateVersion() });
        }
        if (S.role === "host") {
          pushLobbySnapshot();
          if (typeof hooks.onHostReconnected === "function") { try { hooks.onHostReconnected(clone(P)); } catch (e) { if (window.console) console.error(e); } }
        }
        S.netModalDismissed = false;
        toast("재접속");
        relay.flushOutbox();
        refreshOverlay();
      }
    } else if (t === "relay.seat") {
      if (S.phase === "room" && S.role === "host" && !S.setup) {
        S.setup = createHostSetup();
        pushLobbySnapshot();
      } else if (S.phase === "room" && S.role === "host" && S.setup && P.changedSeat === 1 && P.connected) {
        pushLobbySnapshot();
      }
      if (S.role === "host" && P.changedSeat === 1) {
        if (P.connected) toast(P.reason === "reconnected" ? "P2 재접속" : "P2 입장");
        else toast("P2 연결 끊김");
      } else if (S.role === "guest" && P.changedSeat === 0) {
        toast(P.connected ? "P1 재접속" : "P1 연결 끊김");
      }
      refreshOverlay();
    } else if (t === "relay.lobbySnapshot") {
      // 2026-12-28 — 호스트가 [시나리오 선택]으로 돌아가 보낸 lobby 스냅샷: 게스트도 종료 화면에서 SCENARIO 화면으로
      if (before.phase === "ended" && S.phase === "room") openScenarioScreen();
    } else if (t === "relay.error") {
      if (P.fatal !== false) relay.close(true);
    } else if (t === "transport.closed") {
      if (!relay.reconnecting) relay.close(true);   // 재접속 중이면 소켓을 닫지 않고 백오프 재접속을 이어 간다
    } else if (t === "ui.start") {
      if (S.phase === "starting" && typeof hooks.onStart === "function") {
        try { hooks.onStart(clone(S.setup)); } catch (e) { if (window.console) console.error(e); }
      }
    } else if (t === "ui.leaveRoom") {
      relay.close(true);
      if (before.role === "host" && before.roomId) deleteRoom(before.roomId, before.seatToken);
      goLobbyIfMenuHidden();
    }
  }

  function goLobbyIfMenuHidden() {
    // 2026-12-28 — SCENARIO/DECK 화면 중(메뉴가 이미 열려 있을 때) 상대 나감 → 방 나가기가 타이틀로
    //  돌아가지 못하던 문제: 메뉴가 열려 있든 닫혀 있든 항상 타이틀 복귀까지 마친다.
    if (window.MCMenu && MCMenu.isOpen && !MCMenu.isOpen()) MCMenu.open();
    var ms = menuState();
    if (ms && ms.screen !== "title") { ms.screen = "title"; if (window.MCMenu && MCMenu.render) MCMenu.render(); }
    var over = byId("overSheet"); if (over) over.classList.remove("on");
    var net = byId("netModal"); if (net) { net.classList.remove("on"); net.setAttribute("aria-hidden", "true"); }
    if (window.MCBoardView && window.MCBoardView.restore) { try { window.MCBoardView.restore(); } catch (e) { } }
    renderPopup();
    renderNetModal(null);
  }

  // 2026-12-28 — 종료 화면에서 기존 SCENARIO 화면(셋업)으로 돌아갈 때의 공통 화면 전환
  function openScenarioScreen() {
    var over = byId("overSheet"); if (over) over.classList.remove("on");
    if (window.MCBoardView) window.MCBoardView.restore();
    if (window.MCMenu && MCMenu.isOpen && !MCMenu.isOpen()) MCMenu.open();
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  7. 화면 — 기존 menu.js SCENARIO/DECK 화면 재사용 + CREATE/JOIN 작은 팝업
  //     · 별도 멀티 로비·방 화면 없음. 방 코드/코드 입력만 #mlPopup 팝업 하나.
  //     · 접속되면 곧바로 menu.js 의 SCENARIO 화면(멀티 뷰)으로 들어간다.
  // ══════════════════════════════════════════════════════════════════════════
  function shortRelay(u) { return u ? String(u).replace(/^wss?:\/\//, "") : "오프라인"; }
  function relayEditHtml() {
    var v = (S.relayDraft != null && S.relayEdit ? S.relayDraft : Cfg.relayUrl) || "";
    return '<div class="ml-relaybox">' +
      '<input id="mlRelayInput" class="ml-relayinput" type="text" inputmode="url" autocomplete="off" autocapitalize="off" autocorrect="off" spellcheck="false" placeholder="ws://호스트:5088/ws" aria-label="릴레이 주소" value="' + esc(v) + '">' +
      '<div class="ml-relayacts">' +
      '<button class="ml-ghost gold" data-ml="relaySave">저장</button>' +
      '<button class="ml-ghost" data-ml="relayMock">오프라인</button>' +
      '</div></div>';
  }
  function relayFootHtml() {
    if (!Cfg.showRelayButton) return "";
    return '<div class="ml-poprelay"><span class="ml-relay' + (Cfg.relayUrl ? " on" : "") + '" id="mlRelayNow">' + esc(shortRelay(Cfg.relayUrl)) + '</span>' +
      '<button class="ml-ghost ml-relaybtn" data-ml="relayEdit">' + (S.relayEdit ? "닫기" : "릴레이") + '</button></div>';
  }
  function popupKind() {
    if (S.phase === "lobby.create.connecting" || S.phase === "lobby.create.waiting" || S.phase === "lobby.create.expired") return "create";
    if (S.phase === "lobby.join.input" || S.phase === "lobby.join.connecting" || S.phase === "lobby.join.error") return "join";
    return "";
  }
  function popupCreateHtml() {
    var connecting = S.phase === "lobby.create.connecting";
    var expired = S.phase === "lobby.create.expired";
    var code = connecting ? "····" : expired ? "----" : (S.roomId || "····");
    var state = connecting ? "연결 중" : expired ? "만료" : "대기";
    var acts = expired
      ? '<button class="ml-ghost gold" data-ml="create">다시</button><button class="ml-ghost" data-ml="cancelCreate">취소</button>'
      : '<button class="ml-ghost gold" data-ml="copyCode" id="mlCopyBtn"' + (connecting || expired ? " disabled" : "") + '>복사</button>' +
        '<button class="ml-ghost" data-ml="cancelCreate">취소</button>';
    return '<div class="ml-popbox" role="dialog" aria-modal="true" aria-label="방 만들기">' +
      '<div class="ml-poptop"><span class="ml-popttl">ROOM CODE</span><button class="ml-popx" data-ml="cancelCreate" aria-label="닫기">×</button></div>' +
      '<div class="ml-popcode' + (connecting || expired ? " dim" : "") + '" id="mlRoomCode">' + esc(code) + '</div>' +
      '<div class="ml-popstate">' + esc(state) + '</div>' +
      '<div class="ml-popacts">' + acts + '</div>' +
      relayFootHtml() + (S.relayEdit ? relayEditHtml() : "") +
      '</div>';
  }
  function popupJoinHtml() {
    var connecting = S.phase === "lobby.join.connecting";
    return '<div class="ml-popbox" role="dialog" aria-modal="true" aria-label="방 참가">' +
      '<div class="ml-poptop"><span class="ml-popttl">JOIN</span><button class="ml-popx" data-ml="backLobby" aria-label="닫기">×</button></div>' +
      '<input id="mlCodeInput" class="ml-codefield" type="text" inputmode="text" autocapitalize="characters" autocomplete="off" autocorrect="off" spellcheck="false" maxlength="' + Cfg.codeMax + '" aria-label="ROOM CODE" placeholder="방 코드" value="' + esc(S.joinInput) + '"' + (connecting ? " disabled" : "") + '>' +
      '<div class="ml-joinerr" id="mlJoinErr">' + esc(S.joinError || "") + '</div>' +
      '<div class="ml-popacts"><button class="go" data-ml="joinGo"' + (connecting || S.joinInput.length < Cfg.codeMin ? " disabled" : "") + '>' + (connecting ? "연결 중" : "참가") + '</button></div>' +
      relayFootHtml() + (S.relayEdit ? relayEditHtml() : "") +
      '</div>';
  }
  function renderPopup() {
    var el = byId("mlPopup");
    if (!el) return;
    var kind = popupKind();
    if (!kind) { el.classList.remove("on"); el.setAttribute("aria-hidden", "true"); el._mlKind = ""; el._mlRelayEdit = null; el.innerHTML = ""; return; }
    var sameKind = el._mlKind === kind && el._mlRelayEdit === !!S.relayEdit;
    // JOIN 팝업은 같은 모양이면 입력칸을 다시 만들지 않고 값·오류·버튼만 고친다(입력 중 포커스 유지)
    if (sameKind && kind === "join") { syncJoinPopup(); return; }
    el._mlKind = kind;
    el._mlRelayEdit = !!S.relayEdit;
    el.innerHTML = kind === "create" ? popupCreateHtml() : popupJoinHtml();
    el.classList.add("on");
    el.setAttribute("aria-hidden", "false");
  }
  function syncJoinPopup() {
    var el = byId("mlPopup"); if (!el) return;
    var inp = el.querySelector("#mlCodeInput");
    if (inp && inp.value !== S.joinInput) inp.value = S.joinInput;
    var err = el.querySelector("#mlJoinErr"); if (err) err.textContent = S.joinError || "";
    var btn = el.querySelector("[data-ml='joinGo']");
    if (btn) {
      if (S.phase === "lobby.join.connecting") { btn.disabled = true; btn.textContent = "연결 중"; }
      else { btn.textContent = "참가"; btn.disabled = S.joinInput.length < Cfg.codeMin; }
    }
    if (inp) inp.disabled = (S.phase === "lobby.join.connecting");
    var rel = el.querySelector("#mlRelayNow");
    if (rel) { rel.textContent = shortRelay(Cfg.relayUrl); rel.classList.toggle("on", !!Cfg.relayUrl); }
  }
  function copyText(t) {
    t = String(t || ""); if (!t) return false;
    try {
      if (navigator.clipboard && navigator.clipboard.writeText) {
        var pr = navigator.clipboard.writeText(t);
        if (pr && pr.catch) pr.catch(function () { });
        return true;
      }
    } catch (e) { }
    try {
      var ta = document.createElement("textarea");
      ta.value = t; ta.setAttribute("readonly", ""); ta.style.position = "fixed"; ta.style.opacity = "0";
      document.body.appendChild(ta); ta.select();
      var ok = document.execCommand("copy");
      document.body.removeChild(ta);
      return ok;
    } catch (e2) { return false; }
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  8. 화면 동기화 · 모달 · 인게임 오버레이 DOM
  // ══════════════════════════════════════════════════════════════════════════
  function desiredScreen() {
    if (S.phase === "room" || S.phase === "starting") {
      var stage = (S.setup && S.setup.stage) || "scenario";
      // PC 호스트(조합① · 공유 8 W-13)는 한 화면 방이라 항상 stage:"deck" 을 보낸다. 모바일 게스트가
      // 아직 영웅을 고르지 않았고 캠페인 자동 영웅도 없으면 SCENARIO 화면(영웅 타일)부터 보여 준다 —
      // 고르면(호스트 스냅샷에 heroKey) DECK 화면으로 넘어간다.
      if (stage === "deck" && S.role === "guest" && S.setup && S.setup.seats && S.setup.seats[1] &&
          !S.setup.seats[1].heroKey && !(S.setup.campHeroAuto && S.setup.campHeroAuto[1])) return "setup";
      return stage === "deck" ? "deckSetup" : "setup";
    }
    return null;
  }
  function syncViews(ev) {
    var ms = menuState();
    var open = !!(window.MCMenu && MCMenu.isOpen && MCMenu.isOpen());
    if (ev && ev.t === "ui.backTitle") {
      if (ms) ms.screen = "title";
      if (window.MCMenu) MCMenu.render();
      renderPopup();
      syncModalsAndOverlays();
      syncBoardView();
      return;
    }
    if (open && ms) {
      var want = desiredScreen();
      if (want) {
        if (ms.screen !== want) ms.screen = want;
        if (window.MCMenu && MCMenu.render) MCMenu.render();   // 기존 SCENARIO(setup)/DECK(deckSetup) 화면을 멀티 뷰로 다시 그린다
      } else if (S.phase === "title" || S.phase === "lobby.menu") {
        if (ms.screen !== "title") { ms.screen = "title"; if (window.MCMenu && MCMenu.render) MCMenu.render(); }
      }
    }
    renderPopup();
    syncModalsAndOverlays();
    syncBoardView();
  }

  // ── 기존 menu.js SCENARIO/DECK 화면용 멀티 뷰 · 조작 (방장=권위, 게스트=자기 영웅·덱·준비) ──
  function setupView() {
    if (S.role !== "host" && S.role !== "guest") return null;
    if (S.phase !== "room" && S.phase !== "starting") return null;
    var seat = S.seat === 1 ? 1 : 0;
    var d = menuData() || {};
    var st = S.setup;
    if (!st) {
      return { active: true, waiting: true, seat: seat, isHost: S.role === "host", stage: "scenario",
        setup: null, roomId: S.roomId || "", canNext: false, canStart: false };
    }
    return {
      active: true, waiting: false, seat: seat, isHost: S.role === "host",
      setup: st, stage: st.stage || "scenario", roomId: S.roomId || "",
      scenarioKey: st.scenarioKey, difficulty: st.difficulty, module: st.module || "",
      modules: (st.modules || []).slice(),
      mainScheme1: st.mainScheme1 || "", mainScheme2: st.mainScheme2 || "",
      campaign: !!st.campaign,
      campHeroAuto: (st.campHeroAuto || ["", ""]).slice(), campHeroes: (st.campHeroes || []).slice(),
      heroes: [st.seats[0].heroKey, st.seats[1].heroKey],
      decks: [st.seats[0].deckPath || "", st.seats[1].deckPath || ""],
      roles: [st.seats[0].role || "", st.seats[1].role || ""], roleTurn: st.roleTurn,
      ready: [true, !!st.seats[1].ready],
      canNext: canProceedScenario(st, d),
      canStart: canStart(st, d)
    };
  }
  function setupAct(ev) {
    if (!ev || !ev.t || ev.t.indexOf("setup.") !== 0) return;
    if (S.phase !== "room" && S.phase !== "starting") return;
    dispatch(ev);
  }
  function setupNext() {
    if (S.role !== "host" || !S.setup) return;
    if (!canProceedScenario(S.setup, menuData()) || !S.setup.seats[1].ready) return;
    dispatch({ t: "setup.stage", value: "deck" });
  }
  function setupBack() {
    if (S.role !== "host" || !S.setup) return;
    if ((S.setup.stage || "scenario") !== "deck") return;
    dispatch({ t: "setup.stage", value: "scenario" });
  }
  function setupDeck(path) {
    if (S.role !== "host" && S.role !== "guest") return;
    path = path || "";
    readyAfterDeck = false;
    dispatch({ t: "setup.deck", path: path });
    if (S.role === "guest" && path) rememberGuestDeck(path);
    else if (S.role === "guest") { guestDeckWait = ""; S.guestDeckJson = null; }
  }
  function setupReadyToggle() {
    if (S.role !== "guest" || !S.setup) return;
    if (!S.setup.seats[1].ready && guestDeckWait) {
      // W-4 — 저장 덱 본문(deckJson)이 호스트에게 가기 전에 준비하면 추천 덱으로 시작될 수 있다.
      // 본문을 보낸 뒤에 준비를 켠다(pollGuestDeck 이 이어서 처리).
      pollGuestDeck();
      if (guestDeckWait) { readyAfterDeck = true; toast("덱 불러오는 중"); return; }
    }
    readyAfterDeck = false;
    dispatch({ t: "setup.ready", value: !S.setup.seats[1].ready });
  }
  function setupToggleCampaign() {
    if (S.role !== "host" || !S.setup) return;
    dispatch({ t: "setup.campaign", v: !S.setup.campaign });
  }
  function startGameHost() {
    if (S.role !== "host" || !S.setup) return;
    if (!canStart(S.setup, menuData())) return;
    dispatch({ t: "ui.start" });
  }
  function leaveRoom() { dispatch({ t: "ui.leaveRoom" }); }

  // 2026-12-28 오상 님 확정 — 종료 화면 [시나리오 선택]: 방은 유지한 채 기존 SCENARIO 화면으로 돌아간다.
  //  · 호스트: room 으로 되돌리고 기존 setup.stage(scenario) 이벤트로 단계를 내린다 → lobby 스냅샷이 게스트도 같은 화면으로 합류시킨다
  //  · 게스트: 방 유지 상태로 SCENARIO 화면을 먼저 보여 준다(시나리오·난이도는 P1 권한 — 호스트가 고르면 스냅샷으로 반영)
  function selectScenario() {
    var role = S.role || (S.ov && S.ov.role) || "";
    if (role !== "host" && role !== "guest") return;
    if (!(S.ov && S.ov.multi) && S.phase !== "ended") return;
    if (!S.role) S.role = role;
    S.phase = "room";
    S.awaitStart = true;
    S.snap = null; S.ov = null; S.viewedSeat = null; S.modalMuteKind = ""; S.netModalDismissed = false;
    S.helpSel = {}; S.helpPromptOptions = null; S.helpPromptId = null;
    if (role === "guest" && S.setup) S.setup.stage = "scenario";
    openScenarioScreen();
    if (role === "host" && S.setup && (S.setup.stage || "scenario") === "deck") {
      dispatch({ t: "setup.stage", value: "scenario" });   // applySetup → pushLobbySnapshot → syncViews
    } else {
      if (role === "host") pushLobbySnapshot();
      syncViews();
    }
  }

  function currentModal() {
    if (S.ov && S.ov.modal) return S.ov.modal;
    var sm = S.modal || null;
    // 6단계 — '대기' 로 접은 모달(세션 모달 reconnecting 포함)은 같은 kind 가 이어지는 동안 숨긴다
    if (sm && ((S.ov && S.ov.modalMuted && S.ov.modalMuted === sm.kind) || (S.modalMuteKind && S.modalMuteKind === sm.kind))) return null;
    return sm;
  }

  function syncModalsAndOverlays() {
    renderNetModal(currentModal());
    applyOverlayDom();
  }

  function renderNetModal(modal) {
    var el = byId("netModal");
    if (!el) return;
    if (!modal || S.netModalDismissed) { el.classList.remove("on"); el.setAttribute("aria-hidden", "true"); return; }
    var title = "", titleCls = "", val = "", acts = "";
    var k = modal.kind;
    var camp = isCampaignMode();
    if (k === "versionMismatch") {
      title = "버전 불일치";
      val = '<div class="net-row"><span>내 버전</span><b>v' + esc(modal.mine || myVersion()) + '</b></div>' +
        (modal.theirs ? '<div class="net-row"><span>상대 버전</span><b>v' + esc(modal.theirs) + '</b></div>' : "");
      acts = '<button class="gold" data-mlnet="close">확인</button>';
    } else if (k === "restartAsked") {
      title = camp ? "현재 스테이지 재시작" : "재시작";
      acts = '<button class="gold" data-mlnet="restartAccept">동의</button><button data-mlnet="restartDecline">거절</button>';
    } else if (k === "restartMine") {
      title = camp ? "현재 스테이지 재시작" : "재시작";
      val = '<div class="net-wait">대기</div>';
      acts = '<button data-mlnet="restartCancel">취소</button>';
    } else if (k === "peerOfflineGrace") {
      title = "상대 연결 끊김";
      val = '<div class="net-big" id="netCountdown">' + mmss(graceRemaining()) + '</div>';
      // 6단계 — 캠페인 진행 중 상대 이탈: 대기 / 방 나가기 분리(유예 초는 그대로 표시)
      acts = camp
        ? '<button data-mlnet="wait">대기</button><button data-mlnet="leave">방 나가기</button>'
        : '<button data-mlnet="leave">나가기</button>';
    } else if (k === "peerGone") {
      title = "상대 나감"; titleCls = "red";
      acts = camp
        ? '<button data-mlnet="wait">대기</button><button data-mlnet="leave">방 나가기</button>'
        : '<button class="gold" data-mlnet="leave">방 나가기</button>';
    } else if (k === "reconnecting") {
      if (camp) {
        // 6단계 — 캠페인 진행 중 끊김: '캠페인 복구 중' + 대기 / 방 나가기
        title = "캠페인 복구 중";
        val = '<div class="net-dots"><i></i><i></i><i></i></div>';
        acts = '<button class="gold" data-mlnet="wait">대기</button><button data-mlnet="leave">방 나가기</button>';
      } else {
        title = "재접속 중";
        val = '<div class="net-dots"><i></i><i></i><i></i></div>';
        acts = '<button data-mlnet="cancelConnect">취소</button>';
      }
    } else if (k === "replay") {
      title = "복구 중";
      val = '<div class="net-big">' + num(modal.done) + ' / ' + num(modal.total) + '</div>';
    } else if (k === "replayFail") {
      title = "복구 실패"; titleCls = "red";
      acts = '<button class="gold" data-mlnet="close">확인</button>';
    } else if (k === "replaced") {
      title = "다른 연결"; titleCls = "red";
      acts = '<button class="gold" data-mlnet="leave">확인</button>';
    }
    el.innerHTML = '<div class="net-box" role="dialog" aria-modal="true">' +
      '<h3' + (titleCls ? ' class="' + titleCls + '"' : '') + '>' + esc(title) + '</h3>' +
      (val ? '<div class="net-val">' + val + '</div>' : '') +
      (acts ? '<div class="net-acts">' + acts + '</div>' : '') + '</div>';
    el.classList.add("on");
    el.setAttribute("aria-hidden", "false");
  }

  function breakSeconds() { return S.breakBase + Math.max(0, Math.floor((Date.now() - S.breakAt) / 1000)); }
  function graceRemaining() { return Math.max(0, S.graceBase - Math.floor((Date.now() - S.graceAt) / 1000)); }

  function uidAttr(uid) { return String(uid).replace(/["\\]/g, "\\$&"); }

  // ── 상대 매트 = 실제 app.js 플레이매트 그대로 (멀티 4단계 · #53134) ─────────────
  //  별도 오버레이·카드 타일을 그리지 않는다. opponent 블록(+ 캉 시간대 분리 시 상대 시간대
  //  빌런·메인 음모)을 app.js 표준 스냅샷 모양으로 바꿔 window.MCBoardView.show(...) 에 넘기면,
  //  app.js 의 같은 renderAll() 이 빌런·메인 음모·부가 음모·미니언·히어로·동료·업그레이드·서포트·
  //  덱/버림 더미를 내 매트와 100% 같은 자리·모양으로 그린다.
  //  내 매트와 다른 점은 둘뿐: ① 플레이 중 상대 손패는 뒷면(장수만 · 관전이면 공개) ② 읽기 전용(.ml-viewing-opp).
  function faceDownHand(n) {
    var out = [];
    for (var i = 0; i < n; i++) out.push({ uid: "opp-hand-" + i, code: "back_player", name: "", en: "", sub: "", type: "", kind: "", faction: "", set: "", text: "", flavor: "", traits: "", icon: "i-cards", color: "#2C3242", role: "hand", cost: -1, atk: 0, thw: 0, def: 0, sch: 0, maxHp: 0, hp: 0, damage: 0, threat: 0, counters: 0, exhausted: false, ready: true, faceDown: true, hidden: true, stats: [], attachments: [], playable: false, blockReason: "" });
    return out;
  }
  function buildOppBoardSnapshot(m) {
    if (!m || !m.opponent) return null;
    var op = m.opponent;
    var spectating = !!(m.viewer && m.viewer.spectating);
    var kangZone = (m.kang && m.kang.split) ? kangZoneOf(m.kang, m.kang.opponentZone) : null;
    // 공용 조우 영역(하수인·환경·승리·조우덱·다중 빌런 등)은 내 스냅샷과 같다 — clone(m) 을 바탕으로
    // 플레이어 매트와 시간대(빌런·메인 음모)만 상대 것으로 갈아 끼운다.
    var v = clone(m);
    v.mulligan = false;
    v.pendingId = -1;
    v.myTurn = false;
    v.net = null;
    v.pending = { id: -1, kind: "none", owner: -1, public: false, title: "" };
    v.help = { phase: "idle", requester: -1, helper: -1, title: "", need: 0, paid: 0, seq: 0 };
    v.breakTimer = { active: false, by: -1, elapsedSec: 0, healPerMinute: 1 };
    v.restartRequest = { state: "none", from: -1, seq: 0 };
    v.opponent = null;
    // 빌런 · 메인 음모 — 캉 시간대 분리 중이면 상대 시간대의 빌런·메인 음모를 같은 자리에 그린다
    if (kangZone) {
      v.villain = clone(kangZone.villain || null);
      v.mainScheme = clone(kangZone.scheme || null);
      v.mainThreat = num(kangZone.threat);
      v.mainMax = num(kangZone.threatMax);
      v.sideSchemes = clone((m.sideSchemes || []).filter(function (c) { return !(c && kangZone.scheme && c.uid === kangZone.scheme.uid); }));
    } else {
      v.villain = clone(m.villain || null);
      v.mainScheme = clone(m.mainScheme || null);
      v.mainThreat = num(m.mainThreat);
      v.mainMax = num(m.mainMax);
    }
    v.mainAccel = num(m.mainAccel);
    // 뒷면 조우 — 상대 몫
    var fd = m.facedownEncounters || {};
    v.facedownEncounters = { count: num(op.facedownCount), totalCount: num(fd.totalCount), activePlayerIndex: num(m.activePlayer), cards: [], players: clone(fd.players || []) };
    // 상대 매트 — hero(아이덴티티)·heroStats·영역 카드·덱/버림 더미
    var hero = clone(op.hero || null);
    if (hero) { hero.hp = num(op.hp); hero.maxHp = num(op.maxHp); }
    v.hero = hero;
    v.heroName = op.heroKo || (hero && hero.name) || "";
    v.alterName = op.alterKo || "";
    v.heroForm = !!op.heroForm;
    v.heroExhausted = !!op.heroExhausted;
    v.heroStats = clone(op.heroStats || { thw: 0, atk: 0, def: 0, rec: 0, hand: 0 });
    // 영능·형태 전환 버튼은 내 매트와 같은 자리에 두되 비활성(사용됨) 표시 — 읽기 전용
    v.heroPowerAvailable = undefined;
    v.heroPowerName = "";
    v.powerUsed = true;
    v.canPower = false;
    v.flippedThisTurn = false;
    v.canFlip = false;
    v.hand = spectating ? clone(op.hand || []) : faceDownHand(num(op.handCount));
    v.allies = clone(op.allies || []);
    v.upgrades = clone(op.upgrades || []);
    v.supports = clone(op.supports || []);
    v.events = clone(op.events || []);
    v.deckCount = num(op.deckCount);
    v.discardCount = num(op.discardCount);
    v.discard = clone(op.discard || []);
    v.invocationDiscard = [];
    v.deckCards = [];
    v.magikTop = null;
    v.invocationCount = 0;
    v.playerLabel = op.label || "";
    v.playerDefeated = !!op.defeated;
    v.players = clone(m.players || []);
    return v;
  }
  // 상대 매트로 전환할 수 있는가 — opponent 블록이 있고 관전(생존자 매트 단일)이 아닐 때
  function canViewOppMat(m) {
    return !!(m && m.opponent && !(m.viewer && m.viewer.spectating));
  }
  // 상대 매트를 보고 있으면 실제 보드를 상대 스냅샷으로 다시 그리고, 아니면 내 매트로 되돌린다.
  function syncBoardView() {
    var bv = window.MCBoardView;
    if (!bv) return;
    var m = S.snap, ov = S.ov || {};
    if (ov.multi && ov.viewingOpp && canViewOppMat(m)) bv.show(buildOppBoardSnapshot(m));
    else bv.restore();
  }

  // ── 대납 지원 (M-7) — 솔로 자원 지불(#payBar + 손패 카드 직접 탭)을 그대로 쓴다 ──
  //    요청자: 결제 바 안 [요청하기] / 지원자: 같은 #payBar 가 뜨고 손패·보드 자원 카드를 직접 눌러 담는다.
  //    [반환] = 0 지불 반환 · [지원] = 고른 만큼(없으면 반환·전부 고르면 전부·일부면 일부).
  function helpEntries(ov) {
    // 후보 — 스냅샷 help.options 우선, 없으면(실완진 W-3) 지원자에게 온 엔진 pay 프롬프트의 source:"help" 옵션
    var opts = (ov && ov.help && ov.help.options) || [];
    if ((!opts || !opts.length) && S.helpPromptOptions && S.helpPromptOptions.length) opts = S.helpPromptOptions;
    var out = [];
    for (var k = 0; k < opts.length; k++) {
      var o = opts[k];
      if (o) out.push({ key: (o.i != null ? o.i : k), o: o });
    }
    return out;
  }
  function helpHave(ov) {
    var have = 0;
    helpEntries(ov).forEach(function (e) { if (S.helpSel[e.key]) have += num(e.o.value); });
    return have;
  }
  function toggleHelpOpt(key) {
    var entries = helpEntries(S.ov || {});
    var hit = null;
    entries.forEach(function (e) { if (String(e.key) === String(key)) hit = e; });
    if (!hit || num(hit.o.value) <= 0) return;
    var next = !S.helpSel[hit.key];
    // 솔로 지불과 같은 규칙 — 같은 카드(uid)의 양수 옵션은 한꺼번에 켜고 끈다
    entries.forEach(function (e) {
      var same = hit.o.uid ? (e.o.uid === hit.o.uid && num(e.o.value) > 0) : String(e.key) === String(hit.key);
      if (!same) return;
      if (next) S.helpSel[e.key] = true; else delete S.helpSel[e.key];
    });
    refreshOverlay();
  }
  function toggleHelpByUid(uid) {
    var entries = helpEntries(S.ov || {});
    for (var i = 0; i < entries.length; i++) {
      if (entries[i].o.uid === uid && num(entries[i].o.value) > 0) { toggleHelpOpt(entries[i].key); return true; }
    }
    return false;
  }
  function clearHelpMarks() {
    var marked = board.querySelectorAll(".payable,.pay-selected");
    for (var i = 0; i < marked.length; i++) marked[i].classList.remove("payable", "pay-selected");
  }
  function syncHelpMarks() {
    if (S.ov && S.ov.multi && S.ov.helpHelperTurn) markHelpCards(S.ov);
  }
  function markHelpCards(ov) {
    if (!document.body.classList.contains("paying")) clearHelpMarks();
    // 고른 표시(.pay-selected)는 매번 다시 칠한다 — 다시 탭해 푼 카드에 표시가 남지 않게
    var stale = board.querySelectorAll(".pay-selected");
    for (var s = 0; s < stale.length; s++) stale[s].classList.remove("pay-selected");
    var payable = {}, selected = {};
    helpEntries(ov).forEach(function (e) {
      var o = e.o;
      if (!o.uid || num(o.value) <= 0) return;
      payable[o.uid] = true;
      if (S.helpSel[e.key]) selected[o.uid] = true;
    });
    Object.keys(payable).forEach(function (uid) {
      var els = board.querySelectorAll('[data-uid="' + uidAttr(uid) + '"]');
      for (var i = 0; i < els.length; i++) {
        if (els[i].closest(".mcsheet,.modal,.list-sheet,.reveal,.over,.center-modal,.menu-root,#fanOverlay")) continue;
        els[i].classList.add("payable");
        els[i].classList.toggle("pay-selected", !!selected[uid]);
      }
    });
  }
  function helpResName(t) {
    return t === "energy" ? "에너지" : t === "mental" ? "정신" : t === "physical" ? "육체" : t === "wild" ? "만능" : (t || "자원");
  }
  function applyHelpPayBar(on, ov) {
    var bar = byId("payBar");
    if (on) {
      if (!bar && window.MCEnsurePayBar) bar = window.MCEnsurePayBar();
      if (!bar) return;
      var h = (ov && ov.help) || {};
      if (S.helpSeq !== h.seq) { S.helpSeq = h.seq; S.helpSel = {}; }
      bar.dataset.mlHelp = "1";
      var need = num(h.need), have = helpHave(ov);
      var title = byId("pbTitle");
      if (title && title.textContent !== String(h.title || "지원")) title.textContent = String(h.title || "지원");
      var req = byId("pbReq"); if (req) req.textContent = "";
      var cnt = byId("pbCnt"), label = have + (need > 0 ? " / " + need : "");
      if (cnt && cnt.textContent !== label) cnt.textContent = label;
      // 카드 이름 버튼 없음(2026-12-28 사용자 피드백) — 손패·보드의 카드를 직접 탭해 고르고 다시 탭해 푼다.
      // #payBar 에는 확인 버튼 [지원]/[반환] 만 남긴다. app.js 가 채운 자원 버튼(#pbExtras)도 지운다.
      var ex = byId("pbExtras");
      if (ex) { ex._mlHelpSig = ""; if (ex.innerHTML !== "") ex.innerHTML = ""; }
      var ok = byId("pbOk"); if (ok) { ok.textContent = "지원"; ok.disabled = false; }
      var dec = byId("pbDecline"); if (dec) { dec.textContent = "반환"; dec.hidden = false; }
      bar.classList.remove("wide");
      bar.classList.add("on");
      // 손패 카드 자원을 고르는 자리면 솔로 지불처럼 손패를 올린다
      var handUids = {};
      var st = window.MCState ? window.MCState() : null;
      ((st && st.hand) || []).forEach(function (c) { if (c) handUids[c.uid] = true; });
      if (helpEntries(ov).some(function (e) { return e.o.uid && handUids[e.o.uid]; })) {
        var hu = byId("handUp");
        if (window.MCRaiseHand && !(hu && hu.classList.contains("on"))) window.MCRaiseHand();
      }
      markHelpCards(ov);
      return;
    }
    if (bar && bar.dataset.mlHelp === "1") {
      delete bar.dataset.mlHelp;
      bar.classList.remove("on", "wide", "org-pay");
      var ex2 = byId("pbExtras"); if (ex2) ex2._mlHelpSig = "";
      var ok2 = byId("pbOk"); if (ok2) { ok2.textContent = "지불하기"; ok2.disabled = true; }
      var dec2 = byId("pbDecline"); if (dec2) { dec2.hidden = true; dec2.textContent = ""; }
      if (!document.body.classList.contains("paying")) clearHelpMarks();
    }
  }

  function applyOverlayDom() {
    var ov = S.ov || { multi: false };
    var multi = !!ov.multi;
    board.classList.toggle("ml-multi", multi);

    var hud = byId("mlHud");
    if (hud) hud.hidden = !multi;

    var nb = byId("netBadge"), nbt = byId("netBadgeText");
    if (nb) { if (multi && ov.netBadge) { nb.hidden = false; if (nbt) nbt.textContent = ov.netBadge; } else nb.hidden = true; }

    var bb = byId("breakBadge"), bbt = byId("breakBadgeTime");
    if (bb) { if (multi && ov.breakActive) { bb.hidden = false; if (bbt) bbt.textContent = mmss(breakSeconds()); } else bb.hidden = true; }

    // 매트 전환 화살표 — 화면 세로 중간 라인 양끝 ‹ › (멀티이고 상대 매트가 있을 때만 · 관전은 매트 하나)
    var canFlip = !!(multi && ov.canViewOpp);
    var ap = byId("matPrev"), an = byId("matNext");
    if (ap) ap.hidden = !canFlip;
    if (an) an.hidden = !canFlip;

    // 상대 매트 — 별도 오버레이 없이 같은 실제 플레이매트(.board)를 상대 데이터로 그린다(조작만 비활성)
    var viewingOpp = !!(canFlip && ov.viewingOpp);
    board.classList.toggle("ml-viewing-opp", viewingOpp);

    applyHelpPayBar(!!(multi && ov.helpHelperTurn), ov);
    // 스냅샷 수신 시 app.js 가 onState 뒤에 보드를 다시 그리므로(손패 카드 재생성) 한 박자 뒤 표시를 다시 입힌다
    if (multi && ov.helpHelperTurn) setTimeout(syncHelpMarks, 0);
    var phb = byId("payHelpBtn"); if (phb) phb.hidden = !(multi && ov.helpCanRequest);
    var pbh = byId("payBarHelp"); if (pbh) pbh.hidden = !(multi && ov.helpCanRequest);
    var ps = byId("paySheet"); if (ps) ps.classList.toggle("ml-helpwait", !!(multi && ov.helpLocked));

    var oRestart = byId("overRestart"), oCancel = byId("overCancelRestart"), oMenu = byId("overMenu");
    var gameOverMulti = !!(multi && S.snap && S.snap.gameOver);
    // 2026-12-28 오상 님 확정 — 기존 승리창 그대로, 멀티 종료 버튼은 [시나리오 선택] / [나가기] 둘뿐
    if (oRestart) {
      if (gameOverMulti) {
        oRestart.hidden = false;
        oRestart.disabled = false;
        oRestart.textContent = "시나리오 선택";
      } else oRestart.hidden = true;
    }
    if (oCancel) oCancel.hidden = true;
    if (oMenu) oMenu.textContent = gameOverMulti ? "나가기" : "시작 화면";
  }

  var inApplySnapshot = false;   // app.js applySnapshot 안(onState)에서 불렸는지 — 보드 전환은 그 함수 끝에서 한 번에

  function refreshOverlay() {
    var m = S.snap;
    var ui = { viewedSeat: S.viewedSeat, actionPending: S.actionPending, seats: S.seats, graceDeadline: S.graceDeadline, modalMute: S.modalMuteKind, campaign: isCampaignMode() };
    var ov = deriveOverlay(m, ui);
    // 6단계 — '대기' 로 접은 모달은 그 상태가 바뀌면(다른 kind·해소) 스스로 풀린다
    if (S.modalMuteKind && ov.multi && ov.modalRaw !== S.modalMuteKind) { S.modalMuteKind = ""; ui.modalMute = ""; ov = deriveOverlay(m, ui); }
    // 대납 지원 차례(지원자) — 내 손패·보드 카드를 골라야 하므로 내 매트로 되돌린다
    if (ov.helpHelperTurn && S.viewedSeat != null) { S.viewedSeat = null; ui.viewedSeat = null; ov = deriveOverlay(m, ui); }
    S.ov = ov;
    if (ov.multi) {
      if (S.phase === "playing" && m.gameOver) S.phase = "ended";
      if (S.phase === "ended" && !m.gameOver) S.phase = "playing";
      if (ov.breakActive) { S.breakBase = num(m.breakTimer && m.breakTimer.elapsedSec); S.breakAt = Date.now(); }
      else { S.breakBase = 0; S.breakAt = Date.now(); }
      if (ov.net && ov.net.peerOnline === false) { S.graceBase = num(ov.net.graceLeftSec); S.graceAt = Date.now(); }
      if (!(ov.net && ov.net.replay && ov.net.replay.error)) S.netModalDismissed = false;
      if (S.phase === "room" || S.phase === "starting") S.phase = "playing";
    } else {
      S.netModalDismissed = false;
    }
    syncModalsAndOverlays();
    // app.js applySnapshot 진행 중이면 보드 전환은 applySnapshot 끝의 syncBoardView() 가 한다
    if (!inApplySnapshot) syncBoardView();
  }

  // 스냅샷 수신 (app.js applySnapshot 에서 호출)
  function onState(m) {
    if (!m) return;
    // 2026-12-28 — [시나리오 선택]으로 SCENARIO 화면(room)에 있을 때 옛 판의 종료 스냅샷이 늦게 오면
    // (호스트가 새 판을 시작하며 multiHostOn Refresh 가 이전 판 스냅샷을 한 번 방송) 승리창을 다시 띄우지 않는다.
    if (S.awaitStart && m.gameOver) {
      setTimeout(function () { if (S.awaitStart) { var ovs = byId("overSheet"); if (ovs) ovs.classList.remove("on"); } }, 0);
      return;
    }
    if (!m.gameOver) S.awaitStart = false;
    S.snap = m;
    // 대납 지원자 차례가 아니게 되면 프롬프트 폴백 옵션도 놓는다
    if (S.helpPromptOptions && !(m.help && m.help.phase === "helperTurn")) { S.helpPromptOptions = null; S.helpPromptId = null; }
    // 5단계 — 확인 대기 해제: state(stateVersion 증가) 또는 action_ack(actionId) 수신
    if (S.actionPending) {
      var sv = num(m.stateVersion);
      var ackId = m.ackActionId || m.lastActionId || m.lastAckActionId || (m.ack && m.ack.actionId) || "";
      if ((ackId && String(ackId) === String(S.actionPending.actionId)) || sv > num(S.actionPending.stateVersion)) S.actionPending = null;
    }
    // 5단계 — 쉬는 시간 프롬프트가 닫히면(스냅샷 pendingId 변경) breakTimer stop 송신(M-21)
    if (S.breakPromptId != null && m.pendingId !== S.breakPromptId) {
      var el = Math.max(0, Math.round((Date.now() - (S.breakStartedAt || Date.now())) / 1000));
      S.breakPromptId = null; S.breakStartedAt = 0;
      sendBreakTimer("stop", el);
    }
    inApplySnapshot = true;
    try { refreshOverlay(); } finally { inApplySnapshot = false; }
  }

  // 메뉴/브리지 메시지 — {t:"multi", kind:"frame", frame} 또는 {t:"multi", kind:"lobbySnapshot", setup}
  function onMessage(m) {
    if (!m || m.t !== "multi") return false;
    if (m.kind === "frame" && m.frame) { onRelayFrame(m.frame); return true; }
    if (m.kind === "lobbySnapshot" && m.setup) { dispatch({ t: "relay.lobbySnapshot", payload: { setup: m.setup } }); return true; }
    if (m.kind === "send" && m.type) { relay.send(m.type, m.payload || {}); return true; }
    return true;
  }

  function openMulti(mode) {
    // 타이틀의 MULTI → CREATE / JOIN — 중간 로비 화면 없이 작은 팝업 하나만 띄운다.
    if (S.phase === "room" || S.phase === "starting" || S.phase === "playing" || S.phase === "ended") dispatch({ t: "ui.leaveRoom" });
    else if (S.phase === "lobby.create.connecting" || S.phase === "lobby.create.waiting" || S.phase === "lobby.create.expired") dispatch({ t: "ui.cancelCreate" });
    else if (S.phase === "lobby.join.input" || S.phase === "lobby.join.connecting" || S.phase === "lobby.join.error") dispatch({ t: "ui.backLobby" });
    dispatch({ t: "ui.openMulti" });
    if (mode === "create") dispatch({ t: "ui.create" });
    else if (mode === "join") dispatch({ t: "ui.joinOpen" });
    var ms = menuState();
    if (ms && ms.screen !== "title") { ms.screen = "title"; if (window.MCMenu && MCMenu.render) MCMenu.render(); }
  }

  function isMultiActive() {
    return !!(S.role || (S.ov && S.ov.multi) || (S.snap && S.snap.net));
  }

  // ── 인게임 동작 ───────────────────────────────────────────────────────────
  function requestHelp() {
    var ov = S.ov || {};
    var viewer = ov.viewerIndex != null ? ov.viewerIndex : S.seat;
    var h = (S.snap && S.snap.help) || {};
    var seq = num(h.seq) + 1;
    relay.send("help", { phase: "requested", requester: viewer, helper: 1 - viewer, need: num(h.need), title: h.title || "", seq: seq });
    if (S.role === "host") bridgeCmd({ cmd: "multiHostFrame", type: "help", payload: { phase: "requested", requester: viewer, helper: 1 - viewer } });
    if (S.snap && S.snap.help) {
      S.snap.help = clone(S.snap.help); S.snap.help.phase = "requested"; S.snap.help.requester = viewer; S.snap.help.helper = 1 - viewer;
      S.snap.help.seq = seq;
    }
    refreshOverlay();
  }
  function sendHelpResult(forceReturn) {
    var ov = S.ov || {};
    var h = ov.help || {};
    var entries = helpEntries(ov);
    var picked = [];
    entries.forEach(function (e) { if (S.helpSel[e.key]) picked.push(e.key); });
    // [반환] = 0 지불 반환 · [지원] = 고른 만큼(0이면 반환 · 전부 고르면 전부 · 일부면 일부)
    var result;
    if (forceReturn || !picked.length) { result = "return"; picked = []; }
    else if (picked.length >= entries.length) result = "all";
    else result = "some";
    // help.result 통일 (return | some | all)
    relay.send("help", { phase: "returned", requester: h.requester, helper: h.helper, result: result, picked: picked, need: num(h.need), title: h.title || "" });
    if (S.role === "host") bridgeCmd({ cmd: "multiHostFrame", type: "help", payload: { phase: "returned", result: result, picked: picked } });
    if (S.snap && S.snap.help) {
      S.snap.help = clone(S.snap.help); S.snap.help.phase = "returned"; S.snap.help.result = result;
      S.snap.help.picked = picked.slice(); S.snap.help.paid = (result === "all") ? num(h.need) : picked.length;
    }
    S.helpSel = {};
    S.helpPromptOptions = null; S.helpPromptId = null;
    refreshOverlay();
  }
  function switchMat(dir) {
    var ov = S.ov || {};
    if (!ov.multi || !canViewOppMat(S.snap)) return;   // 상대 매트가 없으면(관전 등) 전환 없음
    var viewer = (ov.viewerIndex != null) ? ov.viewerIndex : S.seat;
    var cur = (S.viewedSeat != null && S.viewedSeat !== viewer) ? S.viewedSeat : viewer;
    var next = (((cur + dir) % 2) + 2) % 2;
    S.viewedSeat = (next === viewer) ? null : next;
    refreshOverlay();
  }
  function requestRestart() {
    var ov = S.ov || {};
    var viewer = ov.viewerIndex != null ? ov.viewerIndex : S.seat;
    relay.send("restart", { requestId: "r-" + Date.now(), decision: "request" });
    if (S.role === "host") bridgeCmd({ cmd: "multiHostFrame", type: "restart", payload: { decision: "request" } });
    if (S.snap) S.snap.restartRequest = { state: "asked", from: viewer, seq: num(S.snap.restartRequest && S.snap.restartRequest.seq) + 1 };
    refreshOverlay();
  }
  function cancelRestart() {
    relay.send("restart", { decision: "cancel" });
    if (S.role === "host") bridgeCmd({ cmd: "multiHostFrame", type: "restart", payload: { decision: "cancel" } });
    if (S.snap) S.snap.restartRequest = { state: "none", from: 0, seq: 0 };
    refreshOverlay();
  }
  function handleNetAct(n) {
    if (n === "close") {
      if (S.modal) { dispatch({ t: "ui.modalClose" }); }
      else { S.netModalDismissed = true; syncModalsAndOverlays(); }
      return;
    }
    if (n === "restartAccept") {
      relay.send("restart", { decision: "accept" });
      if (S.role === "host") bridgeCmd({ cmd: "multiHostFrame", type: "restart", payload: { decision: "accept" } });
      if (S.snap && S.snap.restartRequest) S.snap.restartRequest.state = "accepted";
      refreshOverlay(); return;
    }
    if (n === "restartDecline") {
      relay.send("restart", { decision: "decline" });
      if (S.role === "host") bridgeCmd({ cmd: "multiHostFrame", type: "restart", payload: { decision: "decline" } });
      if (S.snap && S.snap.restartRequest) S.snap.restartRequest.state = "declined";
      toast("유지"); refreshOverlay(); return;
    }
    if (n === "restartCancel") { cancelRestart(); return; }
    if (n === "wait") {
      // 6단계 — '대기': 지금 뜬 모달만 접고(같은 상태 이어지는 동안 숨김) 재접속·유예는 계속 흐른다
      var mk = (S.ov && S.ov.modalRaw) ? S.ov.modalRaw : ((S.modal && S.modal.kind) ? S.modal.kind : "");
      if (!mk) { var cm = currentModal(); mk = cm ? cm.kind : ""; }
      if (mk) S.modalMuteKind = mk;
      refreshOverlay(); syncModalsAndOverlays();
      return;
    }
    if (n === "leave" || n === "cancelConnect") { dispatch({ t: "ui.leaveRoom" }); return; }
  }

  function handleMlAct(act, el) {
    switch (act) {
      // 로비
      case "backTitle": dispatch({ t: "ui.backTitle" }); break;
      case "create": dispatch({ t: "ui.create" }); break;
      case "cancelCreate": dispatch({ t: "ui.cancelCreate" }); break;
      case "join": dispatch({ t: "ui.joinOpen" }); break;
      case "backLobby": dispatch({ t: "ui.backLobby" }); break;
      case "joinGo": dispatch({ t: "ui.join" }); break;
      case "leaveRoom": dispatch({ t: "ui.leaveRoom" }); break;
      case "copyCode":
        copyText(S.roomId || "");
        toast("복사");
        break;
      // 팝업 모서리 [릴레이] — 주소 설정(쿼리 ?relay= > localStorage > Cfg.defaultRelayUrl)
      case "relayEdit":
        S.relayEdit = !S.relayEdit;
        S.relayDraft = S.relayEdit ? (Cfg.relayUrl || "") : "";
        renderPopup();
        break;
      case "relaySave": {
        var iv = byId("mlRelayInput");
        var v = normalizeRelayUrl(iv ? iv.value : S.relayDraft);
        Cfg.relayUrl = v; saveRelayConfig(v);
        S.relayEdit = false; S.relayDraft = v;
        toast(v ? "릴레이 저장" : "오프라인");
        renderPopup();
        break;
      }
      case "relayMock":
        Cfg.relayUrl = ""; saveRelayConfig("");
        S.relayEdit = false; S.relayDraft = "";
        toast("오프라인");
        renderPopup();
        break;
      // 인게임
      case "matprev": switchMat(-1); break;
      case "matnext": switchMat(1); break;
      case "helprequest": requestHelp(); break;
      // 판 종료 — [시나리오 선택] / [나가기]
      case "rematch": selectScenario(); break;
      case "cancelRematch": cancelRestart(); break;
      case "leaveOver": dispatch({ t: "ui.leaveRoom" }); break;
    }
  }

  // ── 이벤트 연결 ───────────────────────────────────────────────────────────
  // 대납 지원(지원자 차례) — 솔로 자원 지불처럼 손패·보드 카드를 직접 탭해 고르고,
  // 같은 #payBar 의 [지원](pb-ok)·[반환](pb-decline)으로 확정한다. app.js 보다 먼저(캡처)
  // 받아 카드 사용·손패 내리기·app.js 결제 버튼 처리로 새지 않게 막는다.
  document.addEventListener("click", function (e) {
    var ov = S.ov;
    if (!ov || !ov.multi || !ov.helpHelperTurn) return;
    var t = e.target;
    if (!t || !t.closest) return;
    if (t.closest("#payBar")) {
      var pb = t.closest("#pbOk, #pbDecline");
      if (pb) {
        e.preventDefault(); e.stopPropagation();
        if (window.MCSound) MCSound.play("Click");
        sendHelpResult(pb.id === "pbDecline");
      }
      return;
    }
    var cel = t.closest("[data-uid]");
    if (!cel) return;
    if (cel.closest(".mcsheet,.modal,.list-sheet,.reveal,.over,.center-modal,.menu-root,#fanOverlay")) return;
    e.preventDefault(); e.stopPropagation();
    if (window.MCSound) MCSound.play("CardSnap");   // 대납 카드 클릭(2026-12-29)
    toggleHelpByUid(cel.getAttribute("data-uid"));
  }, true);
  document.addEventListener("click", function (e) {
    var tn = e.target.closest ? e.target.closest("[data-mlnet]") : null;
    if (tn) {
      if (window.MCSound) MCSound.play("Click");
      handleNetAct(tn.getAttribute("data-mlnet"));
      return;
    }
    var el = e.target.closest ? e.target.closest("[data-ml]") : null;
    if (!el) return;
    if (window.MCSound) MCSound.play("Click");
    handleMlAct(el.getAttribute("data-ml"), el);
  });
  document.addEventListener("input", function (e) {
    var t = e.target;
    if (!t || !t.id) return;
    if (t.id === "mlRelayInput") { S.relayDraft = t.value; return; }
    if (t.id !== "mlCodeInput") return;
    var v = sanitizeCode(t.value);
    if (t.value !== v) t.value = v;
    dispatch({ t: "ui.joinInput", payload: { value: v } });
  });
  document.addEventListener("focusin", function (e) {
    if (e.target && e.target.id === "mlCodeInput") syncJoinPopup();
  });
  document.addEventListener("focusout", function (e) {
    if (e.target && e.target.id === "mlCodeInput") setTimeout(syncJoinPopup, 0);
  });
  document.addEventListener("keydown", function (e) {
    if (e.target && e.target.id === "mlCodeInput" && e.key === "Enter") {
      if (S.phase === "lobby.join.input" && S.joinInput.length >= Cfg.codeMin) dispatch({ t: "ui.join" });
    }
  });

  var oRestartBtn = byId("overRestart");
  if (oRestartBtn) oRestartBtn.addEventListener("click", function (e) {
    e.stopPropagation();
    if (window.MCSound) MCSound.play("Click");
    if (S.ov && S.ov.multi) selectScenario();
  });
  var oCancelBtn = byId("overCancelRestart");
  if (oCancelBtn) oCancelBtn.addEventListener("click", function (e) {
    e.stopPropagation();
    if (window.MCSound) MCSound.play("Click");
    if (S.ov && S.ov.multi) cancelRestart();
  });
  var oMenuBtn = byId("overMenu");
  if (oMenuBtn) oMenuBtn.addEventListener("click", function (e) {
    if (S.ov && S.ov.multi) {
      e.stopPropagation();
      if (window.MCSound) MCSound.play("Click");
      dispatch({ t: "ui.leaveRoom" });
    }
  });

  // 결제 바(#payBar .pb-extras)에 [요청하기] 자리 — 바는 app.js 가 동적으로 만든다
  function ensurePayBarHelp() {
    if (!(S.ov && S.ov.multi)) return;
    var bar = byId("payBar");
    if (!bar || bar.dataset.mlHelp === "1") return;   // 지원자 차례엔 같은 바를 지원자가 쓴다
    if (bar.classList.contains("on") && !byId("payBarHelp")) {
      var extras = byId("pbExtras");
      if (extras) {
        extras.insertAdjacentHTML("beforeend", '<button type="button" class="pb-extra" id="payBarHelp" data-ml="helprequest">요청하기</button>');
        applyOverlayDom();
      }
    }
  }
  // 6단계 — 게스트 자기 덱 JSON 확보: deckOpen 응답(menu.js MCMenu.state().deckState)에서 cards 를 뽑아 setup.deck action 을 다시 보낸다
  var guestDeckWait = "";
  var readyAfterDeck = false;   // W-4 — 덱 본문 전송 뒤 준비를 켜는 예약
  function deckJsonFromState(ds, path) {
    if (!ds || !ds.deck || ds.deck.empty || ds.saved !== path) return null;
    var dk = ds.deck;
    var cards = [];
    (dk.cards || []).forEach(function (c) { if (c && c.code) cards.push({ code: c.code, n: num(c.n != null ? c.n : c.count) }); });
    if (!cards.length) return null;
    return { name: dk.name || "", hero: dk.hero || "", aspectKey: dk.aspectKey || "", cards: cards };
  }
  function rememberGuestDeck(path) {
    guestDeckWait = path || "";
    if (path && S.role === "guest" && typeof bridgeCmd === "function") bridgeCmd({ cmd: "deckOpen", path: path });
  }
  function pollGuestDeck() {
    if (!guestDeckWait || S.role !== "guest" || !S.setup) return;
    var ms = menuState();
    var js = deckJsonFromState(ms && ms.deckState, guestDeckWait);
    if (!js) return;
    if (S.setup.seats[1].heroKey && js.hero !== S.setup.seats[1].heroKey) { guestDeckWait = ""; return; }
    var prev = S.guestDeckJson;
    if (prev && prev.hero === js.hero && prev.cards && prev.cards.length === js.cards.length && S.setup.seats[1].deckJson) { guestDeckWait = ""; return; }
    S.guestDeckJson = js;
    guestDeckWait = "";
    var path = S.setup.seats[1].deckPath;
    if (path) {
      var ap = { kind: "setup", actionId: nextActionId(), type: "deck", path: path, deckJson: clone(js), baseSetupVersion: S.setup.version };
      relay.send("action", ap);
    }
    if (readyAfterDeck) {
      readyAfterDeck = false;
      if (S.setup && !S.setup.seats[1].ready) dispatch({ t: "setup.ready", value: true });
    }
  }

  function tick() {
    var ov = S.ov;
    pollGuestDeck();
    if (!ov || !ov.multi) { ensurePayBarHelp(); return; }
    if (ov.breakActive) { var bbt = byId("breakBadgeTime"); if (bbt) bbt.textContent = mmss(breakSeconds()); }
    var cd = byId("netCountdown"); if (cd) cd.textContent = mmss(graceRemaining());
    // 대납 지원자 차례 — app.js 가 결제 바를 다시 그려도 카드 이름 버튼(#pbExtras)은 남기지 않는다
    if (ov.helpHelperTurn) applyHelpPayBar(true, ov);
    ensurePayBarHelp();
  }
  setInterval(tick, 1000);

  function resetAll() {
    relay.close(true);
    S = initialState();
    S.snap = null;
    renderPopup();
    applyOverlayDom();
    renderNetModal(null);
    if (window.MCBoardView) window.MCBoardView.restore();   // 상대 매트 보기 중이었으면 내 매트로 복원
  }
  function render() {
    // menu.js render() 가 화면을 그린 뒤에도 팝업·모달을 다시 맞춘다
    renderPopup();
    syncModalsAndOverlays();
  }

  // ── 공개 ──────────────────────────────────────────────────────────────────
  window.MCMulti = {
    config: Cfg,
    hooks: hooks,
    openMulti: openMulti,
    render: render,
    // 기존 menu.js SCENARIO/DECK 화면용 — 멀티 뷰와 조작
    setupView: setupView,
    setupAct: setupAct,
    setupNext: setupNext,
    setupBack: setupBack,
    setupDeck: setupDeck,
    setupReadyToggle: setupReadyToggle,
    setupToggleCampaign: setupToggleCampaign,
    startGameHost: startGameHost,
    leaveRoom: leaveRoom,
    onMessage: onMessage,
    onState: onState,
    syncBoardView: syncBoardView,
    dispatch: dispatch,
    isMultiActive: isMultiActive,
    state: function () { return S; },
    overlay: function () { return S.ov; },
    transport: relay,
    _test: {
      initialState: initialState,
      reduce: reduce,
      applySetup: applySetup,
      canStart: canStart,
      canProceedScenario: canProceedScenario,
      createHostSetup: createHostSetup,
      setupView: setupView,
      helpEntries: helpEntries,
      deriveOverlay: deriveOverlay,
      buildOppBoardSnapshot: buildOppBoardSnapshot,
      canViewOppMat: canViewOppMat,
      syncBoardView: syncBoardView,
      sanitizeCode: sanitizeCode,
      mmss: mmss,
      onRelayFrame: onRelayFrame,
      onTransportClosed: onTransportClosed,
      normalizeRelayUrl: normalizeRelayUrl,
      sendGuestCmd: sendGuestCmd,
      sendAction: sendAction,
      setActionPending: setActionPending,
      clearActionPending: clearActionPending,
      applyHelpFrame: applyHelpFrame,
      applyRestartFrame: applyRestartFrame,
      applyBreakTimerFrame: applyBreakTimerFrame,
      // 6단계 — 캠페인 멀티 화면 흐름
      campStageText: campStageText,
      campTotalOf: campTotalOf,
      isCampaignMode: isCampaignMode,
      helpStageOf: helpStageOf,
      normalizeHelpResult: normalizeHelpResult,
      selectScenario: selectScenario,
      hostStartRequest: hostStartRequest,
      guestDeckJsonOf: guestDeckJsonOf,
      deckJsonFromState: deckJsonFromState,
      requestHelp: requestHelp,
      sendHelpResult: sendHelpResult,
      requestRestart: requestRestart,
      cancelRestart: cancelRestart,
      handleNetAct: handleNetAct,
      // 실제 소켓을 의도 플래그 없이 끊어 '네트워크 끊김'을 재현(자동 재접속→welcome.seats[] 복구 검증용)
      dropSocket: function () {
        var tr = relay.ws;
        if (!tr || !tr.ws) return false;
        try { tr.ws.close(4100, "drop"); } catch (e) { }
        return true;
      },
      reset: resetAll,
      ROLE_KEYS: ROLE_KEYS
    }
  };

  // 초기 표시 상태
  applyOverlayDom();
})();
