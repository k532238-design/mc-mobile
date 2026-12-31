/* ═══════════════════════════════════════════════════════════════════════════
   모바일 메뉴 — PC판 UI 흐름을 그대로 옮긴 것

     타이틀(START GAME → SOLO/DUO · DECK BUILDER · OPTIONS)
       → SCENARIO(영웅 | 시나리오+난이도 | 모듈러) → 덱 선택 → 게임
     DECK BUILDER: 내 덱 목록 → 편집(성향·카드 담기/빼기·저장)

   값은 전부 C# 브릿지(EngineBridge)가 엔진 진행도에서 읽어 보낸 JSON 이다.
   브라우저에서 열면(엔진 없음) menu_preview.js 의 실제 덤프로 같은 화면을 그린다.
   ═══════════════════════════════════════════════════════════════════════════ */
(function () {
  "use strict";

  var root = document.getElementById("menuRoot");
  var layer = document.getElementById("menuLayer");
  if (!root || !layer) return;

  var live = !!(window.MCBridge && window.MCBridge.live);

  // 한국어 조사 받침 판정 (엔진 Josa 헬퍼와 같은 규칙: 한글 종성·숫자/영문 읽기).
  function josaJong(v) {
    var s = String(v == null ? "" : v);
    for (var i = s.length - 1; i >= 0; i--) {
      var c = s.charAt(i), code = s.charCodeAt(i);
      if (code >= 0xAC00 && code <= 0xD7A3) return (code - 0xAC00) % 28;
      if (c >= "0" && c <= "9") return { "0": 21, "1": 8, "3": 16, "6": 1, "7": 8, "8": 8 }[c] || 0;
      if (/[A-Za-z]/.test(c)) return { F: 26, L: 8, M: 16, N: 4, R: 8, S: 19, X: 19 }[c.toUpperCase()] || 0;
      if (/[\s'"’”‘“()\[\]{}<>.,·…!?~★☆/\\|:_-]/.test(c)) continue;
      return -1;
    }
    return -1;
  }
  function josaIga(v) { return String(v == null ? "" : v) + (josaJong(v) > 0 ? "이" : "가"); }
  function josaEul(v) { return String(v == null ? "" : v) + (josaJong(v) > 0 ? "을" : "를"); }
  function josaQEul(v) { return "'" + String(v == null ? "" : v) + "'" + (josaJong(v) > 0 ? "을" : "를"); }
  function josaEun(v) { return String(v == null ? "" : v) + (josaJong(v) > 0 ? "은" : "는"); }
  function josaEuro(v) { var j = josaJong(v); return String(v == null ? "" : v) + (j > 0 && j !== 8 ? "으로" : "로"); }

  var M = {
    open: false,
    screen: "title",
    data: null,          // menu JSON
    hero: "", hero2: "",
    player: 0,           // (예전) 듀오 탭 — 지금은 pickTurn 이 대신한다
    pickTurn: 0,         // 듀오 — 다음 클릭이 정할 플레이어(0=1P, 1=2P). 클릭마다 번갈아 바뀐다.
    mode: 1,             // 1 = SOLO, 2 = DUO
    scenario: "", difficulty: "normal", module: "",
    mainScheme1: "", mainScheme2: "",   // 시빌 워 메인 음모 선택(빈 값 = 사전 구성 추천)
    deckPick: [null, null],   // null = 아직 안 고름(가장 왼쪽 덱이 초기 선택), "" = 추천 기본 덱을 직접 고름
    mods: [],            // 다중 모듈러 선택(더 후드 7 · 모조매니아 등)
    extraMods: [],       // 개수 밖 추가 세트(호프 서머스·롱샷, 결정 사안 4)
    standardII: false,   // 대체 세트 토글(표준 II, 결정 사안 13)
    expertII: false,     // 대체 세트 토글(전문가 II, 결정 사안 13)
    modMode: "single",   // single / hood / pick
    deckState: null,
    deckReturn: "deckList",
    filter: { aspect: "justice", type: "전체", cost: "전체", res: "전체", wave: "전체", q: "", view: "pool" }, // view: pool(공용 풀, 기본) / signature(고유) / nemesis(숙적) / signature(고유) / nemesis(숙적) — PC판 토글과 상호 배타
    deckHeroPick: false,
    keepScroll: false,
    campaign: null,
    marketSel: null,       // 마켓에서 고른 카드 { code, player, cost, can } — [구매]로 확정한다(2026-12-29)
    importText: "",
    importStatus: "",
    modal: null,           // campaign / reward / confirm / card / import
    toTimer: 0
  };

  // ── 작은 도우미 ────────────────────────────────────────────────────────────
  function esc(v) {
    return String(v == null ? "" : v).replace(/[&<>"']/g, function (c) {
      return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c];
    });
  }
  function ic(id) { return '<svg class="ic"><use href="#' + id + '"/></svg>'; }
  function $(s) { return layer.querySelector(s); }
  function num(v) { return typeof v === "number" && isFinite(v) ? v : 0; }

  // ── 그림 경로(앱 번들과 같은 상대 경로 — csproj 가 Assets 를 링크한다) ─────
  function cardSrc(code) { return code ? "cards/" + code + ".webp?v=2" : ""; }

  // ── 초상화: 번들 이미지 없이 카드 캐시 이미지에서 좌표 비율로 잘라낸다 ──
  // 좌표는 300x419 기준(x,y,size), 가로 카드 42001c만 419x300 기준.
  // 원본 데이터: MarvelChampionsPC.Engine/Data/portrait_crops.json (tools/portrait_crops.json 사본)
  var PORTRAIT_CROPS = {"01001a":[70,1,186],"01001b":[75,20,144],"01010a":[45,25,140],"01010b":[47,20,106],"01019a":[70,21,194],"01019b":[95,38,175],"01029a":[72,21,169],"01029b":[55,21,175],"01040a":[84,71,151],"01040b":[51,5,157],"01094":[45,44,167],"01095":[45,44,167],"01096":[45,44,167],"01113":[125,35,175],"01114":[125,35,175],"01115":[125,35,175],"01134":[32,0,222],"01135":[32,0,222],"01136":[32,0,222],"02001a":[82,9,175],"02001b":[87,22,150],"02002a":[82,9,175],"02002b":[87,22,150],"02003a":[82,9,175],"02003b":[87,22,150],"02014":[67,38,187],"02015":[67,38,187],"02016":[67,38,187],"03001a":[40,13,171],"03001b":[64,0,155],"04001a":[38,52,170],"04001b":[158,27,116],"04031a":[87,0,191],"04031b":[101,32,118],"04058":[30,8,174],"04059":[30,8,174],"04060":[30,8,174],"04076":[91,29,175],"04077":[91,29,175],"04078":[91,29,175],"04093":[72,21,175],"04094":[72,21,175],"04095":[72,21,175],"04109":[79,51,175],"04110":[79,51,175],"04111":[79,51,175],"04125":[54,29,145],"04126":[54,29,145],"04127":[54,29,145],"05001a":[79,38,174],"05001b":[119,17,142],"06001a":[105,20,175],"06001b":[76,0,175],"07002":[77,36,173],"07003":[77,36,173],"07017":[59,37,175],"07018":[59,37,175],"07032":[44,31,175],"07033":[44,31,175],"07046":[100,64,175],"07047":[100,64,175],"08001a":[49,53,141],"08001b":[48,18,163],"09001a":[115,37,135],"09001b":[66,8,154],"10001a":[54,39,175],"10001b":[41,23,186],"11001":[74,30,175],"11002":[45,33,140],"11003":[34,62,183],"11004":[55,55,158],"11005":[100,26,147],"11006":[42,20,148],"11034":[74,30,175],"11035":[45,33,140],"11036":[34,62,183],"11037":[55,55,158],"11038":[100,26,147],"11039":[42,20,148],"12001a":[61,0,163],"12001b":[92,15,175],"12001c":[73,26,202],"13001a":[81,5,167],"13001b":[49,40,142],"13001c":[87,33,195],"14001a":[104,0,167],"14001b":[160,30,140],"15001a":[74,39,175],"15001b":[50,38,175],"16001a":[65,41,175],"16001b":[95,0,198],"16029a":[40,35,175],"16029b":[62,17,208],"16058":[65,30,170],"16059":[65,30,170],"16060":[65,30,170],"16070":[95,35,175],"16071":[95,35,175],"16072":[95,35,175],"16080a":[125,35,175],"16080b":[125,49,153],"16081a":[125,35,175],"16081b":[125,49,153],"16088":[98,23,175],"16089":[98,23,175],"16090":[98,23,175],"16103":[91,27,151],"16104":[91,27,151],"16105":[91,27,151],"17001a":[53,26,175],"17001b":[81,0,205],"18001a":[85,8,173],"18001b":[150,2,150],"19001a":[76,33,158],"19001b":[119,14,175],"20001a":[130,40,151],"20001b":[45,8,150],"21001a":[85,0,180],"21001b":[162,53,138],"21031a":[70,5,175],"21031b":[85,39,150],"21071":[50,40,131],"21072":[50,40,131],"21073":[50,40,131],"21092":[72,11,175],"21093":[72,11,175],"21094":[72,11,175],"21095":[73,39,158],"21096":[73,39,158],"21097":[73,39,158],"21111":[66,42,142],"21112":[66,42,142],"21113":[66,42,142],"21136a":[67,37,175],"21136b":[67,37,175],"21137a":[67,37,175],"21137b":[67,37,175],"21160":[63,39,175],"21161":[121,49,175],"21162":[107,54,140],"21163":[40,38,211],"21164":[53,73,150],"22001a":[76,33,175],"22001b":[78,6,175],"23001a":[89,50,141],"23001b":[62,3,206],"24001":[98,41,175],"24002":[98,41,175],"24003":[98,41,175],"25001a":[91,0,180],"25001b":[109,12,147],"26001a":[78,0,175],"26001b":[77,0,150],"27001a":[44,26,170],"27001b":[60,42,193],"27030a":[98,51,175],"27030b":[83,29,140],"27061":[46,37,175],"27062":[46,37,175],"27063":[46,37,175],"27073":[47,48,160],"27074":[47,48,160],"27075":[47,48,160],"27084":[60,52,175],"27085":[60,52,175],"27086":[60,52,175],"27094":[30,78,131],"27095":[92,31,175],"27096":[27,51,175],"27097":[79,54,175],"27098":[127,55,170],"27099":[93,58,175],"27113":[102,43,175],"27114":[102,43,175],"27115":[102,43,175],"28001a":[70,44,175],"28001b":[57,15,196],"29001a":[51,12,198],"29001b":[69,29,175],"29002a":[51,12,198],"29002b":[69,29,175],"29003a":[51,12,198],"29003b":[69,29,175],"30001a":[47,33,235],"30001b":[45,40,195],"31001a":[109,50,179],"31002a":[107,18,175],"32001a":[60,6,182],"32001b":[51,19,175],"32030a":[74,29,157],"32030b":[122,45,155],"32060":[108,21,175],"32061":[108,21,175],"32062":[108,21,175],"32084":[44,22,157],"32085":[44,22,157],"32086":[44,22,157],"32109":[83,35,175],"32110":[83,35,175],"32111":[83,35,175],"32121a":[121,20,132],"32121b":[121,20,132],"32122a":[100,45,120],"32122b":[100,45,120],"32123a":[77,76,141],"32123b":[77,76,141],"32124a":[109,29,175],"32124b":[109,29,175],"32138":[82,24,161],"32139":[82,24,161],"32140":[82,24,161],"33001a":[74,14,148],"33001b":[42,0,175],"34001a":[57,4,196],"34001b":[60,20,175],"35001a":[48,22,179],"35001b":[58,20,154],"36001a":[110,18,175],"36001b":[169,52,131],"37001a":[103,41,131],"37001b":[58,0,175],"38001a":[68,29,175],"38001b":[86,6,175],"39001a":[71,33,175],"39001b":[71,33,175],"39012a":[90,38,131],"39012b":[94,46,109],"39013a":[90,38,131],"39013b":[94,46,109],"39014a":[90,38,131],"39014b":[94,46,109],"39022":[77,48,142],"39023":[77,48,142],"39024":[77,48,142],"40001a":[137,7,163],"40001b":[135,32,150],"40037a":[91,23,175],"40037b":[140,11,160],"40070a":[60,0,216],"40070b":[60,0,216],"40071a":[91,64,142],"40071b":[91,64,142],"40072a":[60,52,138],"40072b":[60,52,138],"40073a":[112,27,154],"40073b":[112,27,154],"40074a":[58,40,125],"40074b":[58,40,125],"40075a":[60,46,160],"40075b":[60,46,160],"40076a":[125,20,175],"40076b":[129,23,171],"40118":[103,28,175],"40119":[103,28,175],"40120":[103,28,175],"40136":[143,21,125],"40137":[143,21,125],"40138":[143,21,125],"40163":[119,23,175],"40164":[119,23,175],"40165":[119,23,175],"41001a":[100,28,135],"41001b":[109,20,175],"42001a":[102,50,132],"42001b":[54,16,151],"42001c":[59,93,147],"43001a":[82,23,175],"43001b":[40,47,175],"44001a":[131,39,169],"44001b":[70,62,176],"45001a":[73,43,175],"45001b":[79,0,186],"45030a":[50,15,175],"45030b":[85,15,175],"45059":[62,40,170],"45060":[62,40,170],"45061":[62,40,170],"45081a":[82,23,218],"45081b":[82,23,218],"45082a":[75,36,192],"45082b":[75,36,192],"45083a":[119,44,163],"45083b":[119,44,163],"45084a":[109,27,175],"45084b":[109,27,175],"45101a":[87,27,187],"45101b":[87,27,187],"45102a":[87,27,187],"45102b":[87,27,187],"45118":[95,43,176],"45119":[95,43,176],"45120":[95,43,176],"45184a":[49,61,145],"45184b":[70,43,171],"45184c":[126,26,153],"45185a":[49,61,145],"45185b":[70,43,171],"45185c":[126,26,153],"45186a":[49,61,145],"45186b":[70,43,171],"45186c":[126,26,153],"46001a":[126,37,140],"46001b":[46,53,145],"47001a":[144,44,142],"47001b":[83,24,148],"48001a":[109,32,126],"48001b":[78,133,129],"49001a":[84,52,142],"49001b":[105,38,175],"50001a":[93,27,175],"50001b":[93,43,153],"50034a":[148,26,125],"50034b":[112,33,95],"50064":[102,26,148],"50065":[102,26,148],"50066":[102,26,148],"50086a":[151,39,145],"50086b":[151,39,145],"50103a":[83,22,175],"50103b":[83,22,175],"50129a":[131,36,150],"50129b":[131,36,150],"50165a":[97,33,140],"50165b":[97,33,140],"50166a":[97,33,140],"50166b":[97,33,140],"51001a":[109,18,175],"51001b":[132,49,163],"52001a":[77,45,161],"52001b":[77,16,163],"53001a":[105,41,132],"53001b":[165,51,120],"54001a":[89,19,175],"54001b":[144,43,151],"55001":[89,26,140],"55002":[89,26,140],"55003":[89,26,140],"55027a":[84,55,134],"55027b":[84,55,134],"55029a":[75,42,141],"55029b":[62,31,175],"55030a":[75,42,141],"55030b":[62,31,175],"55031a":[75,42,141],"55031b":[62,31,175],"55032a":[75,42,141],"55032b":[62,31,175],"56001a":[82,44,175],"56001b":[133,24,118],"56029a":[88,57,152],"56029b":[117,38,130],"56059":[78,44,122],"56060":[78,44,122],"56061":[78,44,122],"56062":[78,44,122],"56092":[91,46,142],"56093":[91,46,142],"56094":[91,46,142],"56095":[91,46,142],"56137":[76,38,131],"56138":[76,38,131],"56139":[76,38,131],"56140":[76,38,131],"56168":[56,48,141],"56169":[56,48,141],"56170":[56,48,141],"56171":[56,48,141],"57001":[92,45,175],"57002":[92,45,175],"57003":[92,45,175],"57004":[92,45,175],"57040":[125,19,144],"57041":[125,19,144],"57042":[125,19,144],"57043":[125,19,144],"58001a":[87,47,175],"58001b":[56,46,175],"59001a":[90,29,134],"59001b":[85,52,141],"60001a":[78,24,144],"60001b":[89,43,163],"60037a":[59,6,160],"60037b":[50,44,170],"60065":[64,36,134],"60066":[64,36,134],"60067":[64,36,134],"60076":[85,39,175],"60077":[85,39,175],"60078":[85,39,175],"60086":[82,28,175],"60087":[82,28,175],"60088":[82,28,175],"60097":[92,34,128],"60098":[92,34,128],"60099":[92,34,128],"60110a":[95,35,175],"60110b":[89,42,140],"60111a":[95,35,175],"60111b":[89,42,140],"60159a":[72,26,157],"60159b":[90,24,175],"60160a":[72,26,157],"60160b":[90,24,175],"61001a":[81,37,140],"61001b":[87,50,148],"62001a":[53,6,169],"62001b":[90,10,140],"63001a":[73,53,142],"63001b":[76,38,142],"64001a":[90,55,158],"64001b":[96,10,175]};
  var portraitCache = {};
  // 초상화 로더 — 2026-12-24 실기기 보고(영웅·시나리오 칸만 빈칸, 모듈러는 정상) 수정.
  // 모듈러는 DOM <img>가 cards/를 직접 받지만, 초상화는 DOM 밖 new Image()로 받아
  // canvas로 자른다. 종전 코드는 그 Image 참조를 붙잡지 않아 캐시 미스 다운로드가
  // 오래 걸리면 WebKit이 로드를 취소할 수 있었고, 실패하면 타일 <img>를 지워
  // 다시 그리기 전까지 빈칸으로 남았다. 또 선택 화면은 영웅+전 시나리오 타일을
  // 한꺼번에 그려 수십 개 요청이 동시에 스킴 핸들러로 몰렸다.
  // 그래서 (1) 진행 중 Image를 코드별로 붙잡고 같은 코드 요청을 합치고,
  // (2) 동시 로드를 4개로 제한해 큐로 흘리고, (3) 실패하면 지우지 않고 재시도한다.
  var portraitPending = {};   // code -> { imgs: [대기 <img>...], tries: n }
  var portraitQueue = [];     // 아직 시작 안 한 code 목록
  var portraitActive = 0;
  var PORTRAIT_MAX_ACTIVE = 4;
  function portraitApply(img, code, src) {
    // 기다리는 동안 다른 코드로 바뀐 <img>(히어로/빌런 원형)는 건드리지 않는다.
    if (img.dataset.port && img.dataset.port !== code) return;
    img.style.display = "";
    img.src = src;
  }
  function portraitPump() {
    while (portraitActive < PORTRAIT_MAX_ACTIVE && portraitQueue.length) {
      var code = portraitQueue.shift();
      var job = portraitPending[code];
      if (!job) continue;
      portraitActive++;
      portraitLoad(code, job);
    }
  }
  function portraitLoad(code, job) {
    var c = PORTRAIT_CROPS[code];
    var src = "cards/" + code + ".webp?raw=1";
    var im = new Image();
    job.image = im;   // 로드 끝날 때까지 참조 유지(취소 방지)
    im.onload = function () {
      var out = src;
      if (c) {
        try {
          var bw = code === "42001c" ? 419 : 300, bh = code === "42001c" ? 300 : 419;
          var sx = c[0] / bw * im.naturalWidth, sy = c[1] / bh * im.naturalHeight;
          var ss = c[2] / bw * im.naturalWidth;
          var cv = document.createElement("canvas"); cv.width = 128; cv.height = 128;
          cv.getContext("2d").drawImage(im, sx, sy, ss, ss, 0, 0, 128, 128);
          out = cv.toDataURL("image/png");
        } catch (e) { out = src; }
      }
      portraitCache[code] = out;
      var imgs = job.imgs;
      delete portraitPending[code];
      portraitActive--;
      imgs.forEach(function (img) { portraitApply(img, code, out); });
      portraitPump();
    };
    im.onerror = function () {
      job.image = null;
      portraitActive--;
      job.tries++;
      if (job.tries < 3) {
        // 캐시 다운로드가 몰려 실패한 경우 — 지우지 않고 잠시 뒤 다시 받는다.
        setTimeout(function () {
          if (portraitPending[code] === job && portraitQueue.indexOf(code) < 0) {
            portraitQueue.unshift(code);
            portraitPump();
          }
        }, 800 * job.tries);
      } else {
        // 최종 실패: 타일은 남기고 portDone을 풀어 다음 렌더에서 다시 시도한다.
        var imgs = job.imgs;
        delete portraitPending[code];
        imgs.forEach(function (img) {
          if (img.dataset.port === code) delete img.dataset.portDone;
        });
      }
      portraitPump();
    };
    im.src = src;
  }
  function portraitCrop(img, code) {
    if (!img || !code || img.dataset.portDone) return;
    img.dataset.portDone = "1";
    if (portraitCache[code]) { portraitApply(img, code, portraitCache[code]); return; }
    var job = portraitPending[code];
    if (!job) {
      job = portraitPending[code] = { imgs: [], tries: 0, image: null };
      portraitQueue.push(code);
    }
    if (job.imgs.indexOf(img) < 0) job.imgs.push(img);
    portraitPump();
  }
  window.MCPortrait = { crop: portraitCrop };

  function uiSrc(name) { return "ui/" + name + ".png"; }
  function pimg(code, cls) {
    if (!code) return "";
    return '<img class="' + (cls || "pt") + '" alt="" data-port="' + esc(code) + '" src="data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7" onload="MCPortrait.crop(this,this.dataset.port)">';
  }
  function cimg(code, cls) {
    if (!code) return "";
    return '<img class="' + (cls || "ct") + '" src="' + esc(cardSrc(code)) + '" alt="" loading="lazy" onerror="this.remove()">';
  }
  function dres(r) {
    var name = r === "mental" ? "res_mental" : r === "physical" ? "res_physical" : r === "energy" ? "res_energy" : "res_wild";
    return '<img class="ri" src="' + uiSrc("res/" + name) + '" alt="' + esc(resKo(r)) + '">';
  }
  function send(o) {
    if (live) { window.MCBridge.send(o); return; }
    previewHandle(o);
  }
  function toast(msg) {
    var t = $("#mtoast");
    if (!t) return;
    t.textContent = msg;
    t.classList.add("on");
    clearTimeout(M.toTimer);
    M.toTimer = setTimeout(function () { t.classList.remove("on"); }, 2200);
  }

  // ── 키보드 가림 ──────────────────────────────────────────────────────────
  // iOS 키보드는 화면 위에 겹쳐 뜨고 웹뷰 스크롤도 꺼져 있어(MainViewController
  // ScrollEnabled=false) 덱 불러오기 창의 닫기·불러오기 버튼이 키보드 뒤로 숨었다.
  // visualViewport 로 가려진 높이를 재서 --kb 로 넘기면 CSS(.kb-open)가 모달·
  // 화면을 키보드 위 영역 안에 다시 앉힌다. vv 가 안 변하는 기기용 폴백은
  // iOS 터치에서만 화면 높이 52% 로 잡는다(데스크톱 미리보기 오작동 방지).
  // 주의: 처음 포커스할 때 iOS 가 입력칸을 보이려고 visualViewport 자체를
  // 위로 밀어(offsetTop>0) 레이아웃 위쪽이 화면 밖으로 잘린다. --kb 만
  // 맞추면 창 제목·입력칸이 잘리고 버튼만 보이는 상태가 되므로(2026-12-19
  // 실기기 보고), 밀린 양을 --kboff 로 넘겨 CSS 가 그만큼 아래로 내려
  // 실제로 보이는 영역 안에 창을 앉힌다.
  var kbTimer = 0;
  var kbFallback = false;   // vv 가 키보드를 못 재서 추정치로 올린 상태
  function kbSetOff() {
    var vv = window.visualViewport;
    var off = vv ? Math.max(0, Math.round(vv.offsetTop)) : 0;
    if (off > 0) root.style.setProperty("--kboff", off + "px");
    else root.style.removeProperty("--kboff");
    return off;
  }
  function kbApply() {
    var vv = window.visualViewport;
    var kb = 0;
    if (vv) kb = Math.max(0, window.innerHeight - vv.height - vv.offsetTop);
    if (kb > 40) {
      kbFallback = false;
      root.style.setProperty("--kb", Math.round(kb) + "px");
      kbSetOff();
      root.classList.add("kb-open");
    } else if (kbFallback) {
      kbSetOff();   // 폴백 중에도 iOS 가 더 밀면 그만큼 따라 내린다
    } else {
      root.classList.remove("kb-open");
      root.style.removeProperty("--kb");
      root.style.removeProperty("--kboff");
    }
    return kb;
  }
  root.addEventListener("focusin", function (e) {
    var t = e.target;
    if (!t || !/^(INPUT|TEXTAREA)$/.test(t.tagName) || t.type === "range") return;
    kbApply();
    clearTimeout(kbTimer);
    kbTimer = setTimeout(function () {
      kbTimer = 0;
      if (kbApply() > 40) return;
      if (/iPhone|iPad|iPod/.test(navigator.userAgent) && document.activeElement === t) {
        kbFallback = true;
        root.style.setProperty("--kb", Math.round(window.innerHeight * 0.52) + "px");
        kbSetOff();
        root.classList.add("kb-open");
      }
    }, 350);
  });
  root.addEventListener("focusout", function () {
    clearTimeout(kbTimer);
    kbTimer = 0;
    kbFallback = false;
    setTimeout(kbApply, 50);
  });
  if (window.visualViewport) {
    window.visualViewport.addEventListener("resize", kbApply);
    window.visualViewport.addEventListener("scroll", kbApply);
  }

  // ── 데이터 도우미 ─────────────────────────────────────────────────────────
  function heroOf(key) {
    if (!M.data) return null;
    for (var i = 0; i < M.data.heroes.length; i++) if (M.data.heroes[i].key === key) return M.data.heroes[i];
    return null;
  }
  function scenOf(key) {
    if (!M.data) return null;
    for (var i = 0; i < M.data.scenarios.length; i++) if (M.data.scenarios[i].key === key) return M.data.scenarios[i];
    return null;
  }
  function moduleOf(key) {
    if (!M.data) return null;
    for (var i = 0; i < M.data.modules.length; i++) if (M.data.modules[i].key === key) return M.data.modules[i];
    return null;
  }
  function unlockedHeroes() {
    return (M.data ? M.data.heroes : []).filter(function (h) { return h.unlocked; });
  }
  function decksOf(heroKey) {
    return (M.data ? M.data.decks : []).filter(function (d) { return d.hero === heroKey; });
  }
  // 덱 선택 초기값 — 아직 직접 고르지 않았으면 가장 왼쪽 덱(저장 덱이 있으면 첫 저장 덱,
  // 없으면 추천 기본 덱). 직접 고른 뒤에는 그 선택(기본 덱 포함)을 그대로 유지한다.
  function deckPickOf(i) {
    var path = M.deckPick[i];
    if (path != null) return path;
    var ds = decksOf(i === 0 ? M.hero : M.hero2);
    return ds.length ? ds[0].path : "";
  }
  function openScenarios() {
    return (M.data ? M.data.scenarios : []).filter(function (s) { return s.open; });
  }
  // 'Pool 성향 탭은 데드풀 해금 후에만 보인다(PC판과 같다).
  function poolUnlocked() {
    if (M.data && typeof M.data.poolUnlocked === "boolean") return M.data.poolUnlocked;
    if (M.deckState && typeof M.deckState.poolUnlocked === "boolean") return M.deckState.poolUnlocked;
    var h = heroOf("deadpool");
    return !!(h && h.unlocked);
  }

  // 덱 빌더 웨이브 필터 — 브리지가 내려준 해금 웨이브만 보여 준다.
  // 미리보기(엔진 없음)는 전체 해금 상태라 Wave1~Wave11을 모두 보여 준다.
  function unlockedWaves() {
    if (M.data && M.data.unlockAll) return [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11];
    if (M.deckState && Array.isArray(M.deckState.waves)) {
      var waves = M.deckState.waves.map(Number).filter(function (w) { return w >= 1 && w <= 11; });
      return waves.length ? waves : [1];
    }
    return [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11];
  }

  // 모듈러 정렬 — PC판 ModuleCatalog.Order(추천 → 팩 동봉 → 나머지).
  // 캠페인 전용(결정 18), 개수 밖 추가 세트 호프·롱샷(결정 4),
  // 대체 세트 표준 II·전문가 II(결정 13)는 일반 풀에서 제외.
  function isExtraMod(m) { return m && (m.extra || m.key === "hope_summers" || m.key === "longshot"); }
  function isReplacementMod(m) { return m && (m.replacement || m.key === "standard_ii" || m.key === "expert_ii"); }
  function modulesFor(sc) {
    if (!M.data || !sc) return [];
    var list = M.data.modules.filter(function (m) { return m.unlocked && !m.campaignOnly && !isExtraMod(m) && !isReplacementMod(m); });
    var rec = sc.recommend || "";
    var extra = sc.mods || [];
    return list.map(function (m, i) {
      m = Object.assign({}, m);
      m._tier = m.key === rec ? 0 : (extra.indexOf(m.key) >= 0 ? 1 : 2);
      m._i = i;
      return m;
    }).sort(function (a, b) {
      if (a._tier !== b._tier) return a._tier - b._tier;
      return a._i - b._i;
    });
  }

  function defaultScenarioFor(heroKey) {
    // PC판 EnsureSetupValid — 진행 중인 캠페인의 다음 단계가 있으면 그 단계부터.
    var list = M.data ? M.data.scenarios : [];
    var open = list.filter(function (s) { return s.open; });
    if (!open.length) return list.length ? list[0] : null;
    // 진행 중인 캠페인 단계 우선
    for (var j = 0; j < open.length; j++) {
      var c = open[j];
      if (c.campaign && c.camp && c.camp.stage > 0 && !c.camp.done) return c;
    }
    return open[0];
  }

  // ── 화면 틀 ───────────────────────────────────────────────────────────────
  function screenFrame(cls, title, backAct, right, bodyHtml, footHtml) {
    return '<div class="screen ' + cls + '">' +
      '<img class="bg" src="img/title_bg.jpg" alt="">' +
      '<div class="bgveil"></div>' +
      '<div class="topbar">' +
      '<button class="back" data-act="' + backAct + '">' + ic("i-chev") + ' BACK</button>' +
      '<span class="ttl">' + esc(title) + '</span>' +
      (right || "") +
      '</div>' +
      '<div class="body">' + bodyHtml + '</div>' +
      (footHtml || "") +
      '<div class="mtoast" id="mtoast"></div>' +
      '</div>';
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  멀티(기존 화면 재사용) — SCENARIO/DECK 화면을 MCMulti 셋업 뷰로 그린다
  //  · 별도 멀티 로비/방 화면 없음. 방장=권위, 게스트=자기 영웅·덱·준비만 조작.
  // ══════════════════════════════════════════════════════════════════════════
  var ROLE_KEYS = ["brawler", "commander", "defender", "peacekeeper"];
  var ROLE_KO = { brawler: "브롤러", commander: "커맨더", defender: "디펜더", peacekeeper: "피스키퍼" };
  function multiView() {
    var mm = window.MCMulti;
    if (!mm || typeof mm.setupView !== "function") return null;
    try { return mm.setupView(); } catch (e) { return null; }
  }
  function isMutGenScen(sc) {
    if (!sc) return false;
    return sc.campKey === "mut_gen" || sc.pack === "mut_gen" || String(sc.packName || "").indexOf("뮤턴트 제네시스") === 0;
  }
  function multiCampText(st, sc) {
    if (!st || !st.campaign || !sc || !sc.campaign) return "";
    var list = (M.data && M.data.scenarios) || [];
    var total = 0;
    for (var i = 0; i < list.length; i++) if (list[i] && list[i].campaign && list[i].pack === sc.pack) total++;
    var order = num(sc.order) > 0 ? num(sc.order) : 1;
    var nm = sc.packName || sc.ko || "";
    return (nm ? nm + " · " : "") + order + (total > 1 ? "/" + total : "");
  }
  function multiHeroTiles(mv) {
    var st = mv.setup, seat = mv.seat, list = unlockedHeroes();
    var s0 = st.seats[0].heroKey, s1 = st.seats[1].heroKey;
    var auto = st.campHeroAuto || ["", ""];
    var out = "";
    list.forEach(function (h) {
      var cls = "hero-tile icononly";
      var tags = "";
      var p0 = s0 === h.key, p1 = s1 === h.key;
      if (p0) { cls += " p1"; tags += '<span class="ptag p1">1P</span>'; }
      if (p1) { cls += " p2"; tags += '<span class="ptag p2">2P</span>'; }
      var isOther = (seat === 0 && p1) || (seat === 1 && p0);
      var autoSeat = -1;
      if (auto[0] === h.key) autoSeat = 0; else if (auto[1] === h.key) autoSeat = 1;
      var locked = false, lockText = "";
      if (autoSeat >= 0) cls += " campauto";
      if (autoSeat === seat) { locked = true; lockText = '<span class="ml-locktext">고정</span>'; }
      else if (h.unlocked === false) { locked = true; lockText = '<span class="ml-locktext">잠김</span>'; }
      else if (isOther) locked = true;
      if (autoSeat >= 0) tags += '<span class="ml-camp">캠페인</span>';
      if (locked) cls += " locked";
      out += '<button class="' + cls + '" data-act="hero" data-key="' + esc(h.key) + '" data-heropeek="' + esc(h.key) + '" aria-label="' + esc(h.ko) + '"' + (locked ? ' aria-disabled="true"' : "") + '>' + tags +
        '<span class="face">' + pimg(h.code, "pt") + '</span>' + lockText + '</button>';
    });
    return out || '<span class="note">해금된 영웅이 없습니다.</span>';
  }
  function multiRoleRow(st, sc, seat) {
    if (!isMutGenScen(sc)) return "";
    var turn = st.roleTurn;
    var turnText = turn === 0 ? "P1 차례" : turn === 1 ? "P2 차례" : "고정";
    var r0 = st.seats[0].role, r1 = st.seats[1].role;
    var btns = ROLE_KEYS.map(function (k) {
      var who = r0 === k ? 0 : (r1 === k ? 1 : -1);
      var cls = "ml-role";
      if (who === 0) cls += " on p1"; else if (who === 1) cls += " on p2";
      var locked = who < 0 && turn !== seat;
      if (who >= 0 && who !== seat) locked = true;
      if (locked) cls += " locked";
      var tag = who === 0 ? '<span class="ptag p1">P1</span>' : (who === 1 ? '<span class="ptag p2">P2</span>' : "");
      return '<button class="' + cls + '" data-act="multi-role" data-key="' + k + '"' + (locked ? ' aria-disabled="true"' : "") + '>' + ROLE_KO[k] + tag + '</button>';
    }).join("");
    return '<div class="ml-roles"><div class="ml-rolehead"><b>역할</b><span>' + turnText + '</span></div><div class="ml-rolebtns">' + btns + '</div></div>';
  }
  function mirrorMultiSetup(st, sc) {
    M.mode = 2;
    M.hero = st.seats[0].heroKey; M.hero2 = st.seats[1].heroKey;
    M.scenario = st.scenarioKey; M.difficulty = st.difficulty;
    M.module = st.module || ""; M.mods = (st.modules || []).slice();
    M.mainScheme1 = st.mainScheme1 || ""; M.mainScheme2 = st.mainScheme2 || "";
    if (sc && (sc.hood || num(sc.pick) > 0)) M.modMode = sc.hood ? "hood" : "pick";
    else M.modMode = "single";
    M.extraMods = []; M.standardII = false; M.expertII = false;
  }
  function renderMultiSetup(mv) {
    if (mv.waiting || !mv.setup) {
      var wfoot = '<div class="foot"><span class="sp"></span><button class="go" data-act="next" disabled>다음 →</button></div>';
      layer.innerHTML = screenFrame("setup multi-setup multi-wait", "SCENARIO", "multi-leave", "", '<div class="col-panel" style="flex:1"><div class="scroll"><span class="note">불러오는 중…</span></div></div>', wfoot);
      return;
    }
    var st = mv.setup, seat = mv.seat, isHost = mv.isHost;
    var campOn = !!st.campaign;
    var sc = scenOf(st.scenarioKey);
    mirrorMultiSetup(st, sc);
    var campText = multiCampText(st, sc);
    var campHead = "";
    if (isHost) {
      if (sc && sc.campaign) campHead = '<button class="barbtn gold ml-camptog' + (campOn ? " on" : "") + '" data-act="campaign" aria-pressed="' + (campOn ? "true" : "false") + '">캠페인</button>';
    } else if (campOn) campHead = '<span class="ml-campbadge">캠페인</span>';
    var keepLabel = (campOn && st.campHeroAuto && st.campHeroAuto[seat]) ? '<span class="ml-campkeep" id="mlCampKeep">캠페인 추가 카드 유지</span>' : "";
    var body = '<div class="col-panel" style="width:calc(var(--u)*208)">' +
      '<div class="head">영웅' + keepLabel + '</div>' +
      '<div class="scroll"><div class="hero-grid">' + multiHeroTiles(mv) + '</div></div>' +
      '</div>' +
      '<div class="col-panel ml-setup-scen' + (isHost ? "" : " ml-locked") + '" style="flex:1">' +
      '<div class="head">SCENARIO' + (isHost ? "" : '<span class="ml-lock p1">P1</span>') + '</div>' +
      (campText ? '<div class="ml-campinfo" id="mlCampInfo">' + esc(campText) + '</div>' : "") +
      diffRow(sc) +
      '<div class="scroll">' + scenarioList() + '</div>' +
      '</div>' +
      '<div class="col-panel' + (isHost ? "" : " ml-locked") + '" style="width:calc(var(--u)*206)">' +
      '<div class="head">' + (sc && sc.cwMain ? '메인 음모 · 모듈러' : '모듈러') + campHead + '</div>' +
      '<div class="scroll">' + mainSchemeList(sc) +
      (sc && sc.cwMain ? '<div class="modhead" style="margin-top:calc(var(--u)*8)"><span class="mu-gold">모듈러</span></div>' : '') +
      moduleList(sc, true) + '</div>' +
      '</div>';
    var footBtn;
    if (isHost) {
      var canNext = !!(mv.canNext && st.seats[1].ready);
      footBtn = '<button class="go" data-act="next" id="nextBtn"' + (canNext ? "" : " disabled") + '>다음 →</button>';
    } else {
      var rdy = !!st.seats[1].ready;
      footBtn = '<button class="go' + (rdy ? " on" : "") + '" data-act="multi-ready" id="nextBtn"' + (st.seats[1].heroKey ? "" : " disabled") + '>' + (rdy ? "준비 취소" : "준비") + '</button>';
    }
    var foot = '<div class="foot"><span class="sp"></span>' + footBtn + '</div>';
    layer.innerHTML = screenFrame("setup multi-setup", "SCENARIO", "multi-leave", "", body, multiRoleRow(st, sc, seat) + foot);
    scrollSelectedIntoView();
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  타이틀
  // ══════════════════════════════════════════════════════════════════════════
  function renderTitle() {
    var p = M.data ? M.data.progress : null;
    var pending = p && p.pendingChoices ? p.pendingChoices.length : 0;
    layer.innerHTML =
      '<div class="title">' +
      '<img class="bg" src="img/title_bg.jpg" alt="">' +
      '<div class="veil"></div>' +
      '<div class="col">' +
      '<img class="logo" src="img/mc_logo.png" alt="Marvel Champions">' +
      '<div class="row">' +
      '<button class="titem primary" data-act="start-menu">START GAME</button>' +
      '<div class="tmodes" id="tModes">' +
      '<button class="titem" data-act="mode" data-mode="1">SOLO</button>' +
      '<button class="titem" data-act="mode" data-mode="2">DUO</button>' +
      '</div>' +
      '</div>' +
      '<div class="row">' +
      '<button class="titem" data-act="multi-menu">MULTI</button>' +
      '<div class="tmodes" id="tMultiModes">' +
      '<button class="titem" data-act="multi-create">CREATE</button>' +
      '<button class="titem" data-act="multi-join">JOIN</button>' +
      '</div>' +
      '</div>' +
      '<button class="titem" data-act="deckbuilder">DECK BUILDER</button>' +
      '<button class="titem" data-act="options">OPTIONS</button>' +
      '</div>' +
      (pending ? '<button class="badgePending" data-act="reward">영웅 해금 보상 ' + pending + '</button>' : '') +
      '<div class="appver">v' + esc((M.data && M.data.appVersion) || "") + '</div>' +
      '<div class="mtoast" id="mtoast"></div>' +
      '</div>';
    if (M.modal === "reward") renderReward();
  }

  function toggleModes() {
    var el = $("#tModes"), m = $("#tMultiModes");
    if (m) m.classList.remove("on");
    if (el) el.classList.toggle("on");
  }
  function toggleMultiModes() {
    var el = $("#tMultiModes"), s = $("#tModes");
    if (s) s.classList.remove("on");
    if (el) el.classList.toggle("on");
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  새 게임 설정 — 영웅 | 시나리오+난이도 | 모듈러
  // ══════════════════════════════════════════════════════════════════════════
  function renderSetup() {
    var mv = multiView();
    if (mv) return renderMultiSetup(mv);
    var sc = scenOf(M.scenario);
    applyCampaignDuoLock(sc);   // 듀오 캠페인 — 1P 기준 2P 영웅 자동 고정(2026-12-31)

    var body = '<div class="col-panel" style="width:calc(var(--u)*208)">' +
      '<div class="head">영웅</div>' +
      '<div class="scroll"><div class="hero-grid">' + heroTiles() + '</div></div>' +
      '</div>' +
      '<div class="col-panel" style="flex:1">' +
      '<div class="head">SCENARIO' + campaignResetBtn(sc) + '</div>' +
      diffRow(sc) +
      '<div class="scroll">' + scenarioList() + '</div>' +
      '</div>' +
      '<div class="col-panel" style="width:calc(var(--u)*206)">' +
      // 2026-12-31 — 모듈러 머리말의 노란 '캠페인' 버튼을 없앴다. GMW 에서는 시나리오 이름 옆
      // '마켓' 버튼과 똑같은 창이 떠 중복이었고, 나머지 캠페인은 같은 내용이 SCENARIO 화면 아래
      // 캠페인 초기화 버튼·시나리오 목록으로 이미 보인다(마켓·캠페인 진행 기능은 그대로).
      '<div class="head">' + (sc && sc.cwMain ? '메인 음모 · 모듈러' : '모듈러') + '</div>' +
      '<div class="scroll">' + mainSchemeList(sc) +
      (sc && sc.cwMain ? '<div class="modhead" style="margin-top:calc(var(--u)*8)"><span class="mu-gold">모듈러</span></div>' : '') +
      moduleList(sc) + '</div>' +
      '</div>';

    var foot = '<div class="foot">' +
      '<span class="sp"></span>' +
      '<button class="go" data-act="next" id="nextBtn"' + (canProceed(sc) ? "" : " disabled") + '>다음 →</button>' +
      '</div>';

    layer.innerHTML = screenFrame("setup", "SCENARIO", "back-title", "", body, foot);
    scrollSelectedIntoView();
    if (M.modal === "campaign") renderCampaign();
    if (M.modal === "reward") renderReward();
  }

  // ── 캠페인 초기화 버튼(2026-12-31) — PC판 Menu.cs 의 '캠페인 초기화'(1497·3516·3654) 대응.
  // 모바일에는 아예 없어서 진행이 꼬였을 때 되돌릴 길이 없었다. 진행 중이거나 완료·실패한
  // 캠페인 시나리오를 골랐을 때만 SCENARIO 머리말 오른쪽에 작게 보인다.
  function campaignHasProgress(sc) {
    if (!sc || !sc.campaign || !sc.camp) return false;
    return num(sc.camp.stage) > 0 || !!sc.camp.done || !!sc.camp.failed;
  }
  function campaignResetBtn(sc) {
    if (!campaignHasProgress(sc)) return "";
    return '<button class="campresetbtn" data-act="campaignreset">캠페인 초기화</button>';
  }

  // ── 듀오 캠페인 2P 고정(2026-12-31) — 멀티 로비(campHeroAuto)처럼 로컬 듀오도 1P 기준으로
  // 저장된 영웅 쌍(sc.campHeroes = [1P, 2P])으로 2P 를 자동 선택하고 바꿀 수 없게 잠근다.
  function campaignDuoLock(sc) {
    if (M.mode !== 2 || !sc || !sc.campaign || !sc.camp) return "";
    var pair = sc.campHeroes || [];
    if (pair.length !== 2 || !pair[0] || !pair[1]) return "";
    if (pair[0] !== M.hero) return "";   // 1P 가 그 슬롯의 영웅일 때만 고정
    if (num(sc.camp.stage) <= 0 && !sc.camp.duo) return "";   // 시작만 한 흔적은 고정하지 않는다
    return pair[1];
  }
  function applyCampaignDuoLock(sc) {
    var fixed2 = campaignDuoLock(sc);
    if (fixed2 && M.hero2 !== fixed2) { M.hero2 = fixed2; M.deckPick[1] = null; }
  }

  /// 고른 시나리오가 목록 밖에 있으면 그 줄이 보이도록 스크롤한다.
  function scrollSelectedIntoView() {
    var on = $(".scen.on");
    if (!on) return;
    var row = on.closest ? on.closest(".scenrow") : null;
    if (row) {
      var left = on.offsetLeft - row.offsetLeft;
      if (left < row.scrollLeft || left + on.offsetWidth > row.scrollLeft + row.clientWidth) {
        row.scrollLeft = Math.max(0, left - Math.round(row.clientWidth / 2));
      }
    }
    var box = on.closest ? on.closest(".scroll") : null;
    if (!box) return;
    var top = on.offsetTop - box.offsetTop;
    if (top < box.scrollTop || top + on.offsetHeight > box.scrollTop + box.clientHeight) {
      box.scrollTop = Math.max(0, top - Math.round(box.clientHeight / 2));
    }
  }

  function setupNote(sc) {
    if (!sc) return "시나리오를 고를 수 없습니다.";
    if (!sc.open) return sc.why || "잠긴 시나리오입니다.";
    var parts = [];
    parts.push((heroOf(M.hero) || {}).ko || "");
    if (M.mode === 2) parts.push("+ " + ((heroOf(M.hero2) || {}).ko || ""));
    parts.push("vs " + sc.ko);
    parts.push(diffLabel(sc.key, M.difficulty));
    if (M.modMode !== "single") {
      parts.push("모듈러 " + M.mods.length + "종: " + M.mods.map(function (k) {
        var m = moduleOf(k); return m ? m.ko : k;
      }).join(", "));
    } else if (M.module) {
      var m2 = moduleOf(M.module);
      parts.push(m2 ? m2.ko : M.module);
    }
    return parts.join("  ·  ");
  }

  function canProceed(sc) {
    if (!sc || !sc.open) return false;
    if (sc.camp && sc.camp.done) return false;
    if (M.mode === 2 && !M.hero2) return false;
    if (M.modMode !== "single") {
      if (M.mods.length < multiMin(sc) || M.mods.length > multiMax(sc)) return false;
    }
    return true;
  }

  function heroTabs() {
    var a = heroOf(M.hero) || {}, b = heroOf(M.hero2) || {};
    function tab(i, label, h) {
      var on = M.player === i ? " on" : "";
      return '<button class="' + on.trim() + '" data-act="player" data-i="' + i + '"><b>' + label + '</b>' +
        esc(h.ko || "-") + '</button>';
    }
    return '<div class="hero-tabs">' + tab(0, "1P", a) + tab(1, "2P", b) + '</div>';
  }

  function heroTiles() {
    var list = unlockedHeroes();
    var out = "";
    var fixed2 = campaignDuoLock(scenOf(M.scenario));
    list.forEach(function (h) {
      var p1 = M.hero === h.key;
      var p2 = M.mode === 2 && M.hero2 === h.key;
      var cls = "hero-tile";
      if (M.mode === 2) { if (p1) cls += " p1"; if (p2) cls += " p2"; }
      else if (p1) cls += " on";
      var tag = (M.mode === 2)
        ? (p1 ? '<span class="ptag p1">1P</span>' : "") + (p2 ? '<span class="ptag p2">2P</span>' : "")
        : "";
      // 듀오 캠페인 — 2P 영웅은 1P 기준 저장된 찍으로 고정(바꾸려 하면 안내만 한다).
      if (fixed2 && h.key === fixed2) { cls += " campauto"; tag += '<span class="ml-camp">캠페인</span>'; }
      out += '<button class="' + cls + ' icononly" data-act="hero" data-key="' + esc(h.key) + '" data-heropeek="' + esc(h.key) +
        '" aria-label="' + esc(h.ko) + '"' + (fixed2 && h.key === fixed2 ? ' aria-disabled="true"' : '') + '>' + tag +
        '<span class="face">' + pimg(h.code, "pt") + '</span></button>';
    });
    return out || '<span class="note">해금된 영웅이 없습니다.</span>';
  }

  // 캠페인 빌런 난이도 고정값("" = 고정 없음). 고정된 캠페인을 고르면 선택 난이도를
  // 고정값으로 맞춘다 — 안 맞추면 실제로는 고정 난이도로 들어가는데 버튼 표시만
  // 이전 선택(보통 STANDARD)에 남아 헷갈린다(2026-12-24 실기기 지적).
  function lockedDifficulty(sc) {
    return sc && sc.camp && sc.camp.villainExpert ? sc.camp.villainExpert : "";
  }
  // 결정 사안 5·6 — 맨션 어택(스커미시/히로익)·로키(루키/히로익)는 스탠/익스 양옆 버튼.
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
  function normalizeDifficulty(key) {
    if (diffOptions(key).indexOf(M.difficulty) < 0) M.difficulty = "normal";
  }
  function applyLockedDifficulty(sc) {
    var locked = lockedDifficulty(sc);
    // 캠페인 고정 구성과 반대쪽일 때만 고정값으로 맞춘다(스커미시/루키·히로익은 같은 쪽이면 유지).
    if (locked && diffExpertBase(M.difficulty) !== (locked === "expert")) M.difficulty = locked;
    return locked;
  }

  function diffRow(sc) {
    var locked = applyLockedDifficulty(sc);
    var opts = diffOptions(sc && sc.key);
    var btns = opts.map(function (d) {
      var dis = locked && diffExpertBase(d) !== (locked === "expert") ? " disabled" : "";
      return '<button data-act="diff" data-d="' + d + '" class="' +
        (M.difficulty === d ? "on" : "") + '"' + dis + '>' + diffLabel(sc && sc.key, d) + '</button>';
    }).join("");
    return '<div class="diffrow' + (opts.length > 2 ? " many" : "") + '">' + btns +
      (locked ? '<span class="lock">🔒 캠페인 빌런 난이도 고정: ' + (locked === "expert" ? "EXPERT" : "STANDARD") + '</span>' : "") +
      '</div>';
  }

  function scenarioList() {
    if (!M.data) return "";
    var packs = M.data.packs || [];
    var out = "";
    packs.forEach(function (pk) {
      var list = M.data.scenarios.filter(function (s) { return s.pack === pk.key; });
      if (!list.length || !list.some(function (s) { return s.open; })) return; // 열린 시나리오 없는 팩은 숨김
      out += '<div class="packlabel">' + esc(pk.name) + '</div><div class="scenrow">';
      list.forEach(function (s) {
        var sel = s.key === M.scenario;
        var cls = "scen" + (sel ? " on" : "") + (s.open ? "" : " locked");
        // 클리어 기록: 글자 없이 턴수만, 색으로 구분. 상위 2개 난이도만 표시한다(결정 사안 5·6).
        // 기록이 없어도 빈 칸을 남겨 타일 높이가 늘어나지 않게 한다.
        var recTop = s.recTop || [
          s.recN ? { d: "normal", t: s.recNT } : null,
          s.recE ? { d: "expert", t: s.recET } : null
        ].filter(Boolean);
        var st = '<span class="st">' + recTop.slice(-2).map(function (r) {
          var cls = r.d === "low" ? "l" : r.d === "expert" ? "e" : r.d === "heroic" ? "h" : r.d === "extreme" ? "x" : "";
          return '<i' + (cls ? ' class="' + cls + '"' : "") + '>' + (r.t ? r.t + "턴" : "✓") + '</i>';
        }).join("") + '</span>';
        var lk = s.open ? "" : '<span class="lk">🔒</span>';
        var camp = s.campaign && s.order ? '<span class="campord">' + s.order + '</span>' : "";
        // GMW 시나리오는 이름 옆 '마켓' 버튼으로 시나리오 사이사이 바로 마켓을 연다.
        var market = (s.open && (s.campKey === "gmw" || (!s.campKey && s.pack === "gmw" && s.campaign))
          ? '<button class="marketbtn" data-act="market" data-key="' + esc(s.key) + '">마켓</button>' : "");
        out += '<span class="scenwrap"><button class="' + cls + '" data-act="scenario" data-key="' + esc(s.key) + '">' +
          '<b>' + esc(s.ko) + '</b>' +
          '<span class="face">' + pimg(s.villain, "pt") + camp + lk + '</span>' +
          st + '</button>' + market + '</span>';
      });
      out += '</div>';
    });
    return out;
  }

  // ── 모듈러 — 다중 선택이 필요한 시나리오(더 후드 7 · 모조매니아 · 썬더볼츠) ──
  function multiNeed(sc) {
    if (!sc) return 0;
    if (sc.hood) return 7;
    if (sc.key === "mojo" || sc.key === "thunderbolts") return 1 + Math.max(1, M.mode);
    return num(sc.pick);
  }
  function multiMin(sc) { return multiNeed(sc); }
  function multiMax(sc) { return multiNeed(sc); }
  function hoodEligible(m) {
    if (!m || !m.unlocked || m.campaignOnly || isExtraMod(m)) return false;
    if (typeof m.hoodEligible === "boolean") return m.hoodEligible;
    return m.key !== "standard_ii" && m.key !== "expert_ii" && m.key.indexOf("standard_pvp") !== 0;
  }
  function multiPool(sc) {
    if (!sc || !M.data) return [];
    // 결정 사안 10 — 더 후드는 전체 모듈러 풀에서 7종.
    if (sc.hood) return M.data.modules.filter(hoodEligible);
    var keys = sc.pickMods || [];
    var list = [];
    keys.forEach(function (k) {
      var m = moduleOf(k);
      if (m && m.unlocked !== false) list.push(m);
    });
    return list;
  }
  function mojoChecked(sc) {
    return (sc && sc.pack === "mojo" && sc.mojoChecked) ? sc.mojoChecked : [];
  }
  function mojoAllowChecked(sc) {
    var checked = mojoChecked(sc);
    if (!checked.length) return false;
    var fresh = multiPool(sc).filter(function (m) { return checked.indexOf(m.key) < 0; }).length;
    return multiNeed(sc) > fresh;
  }
  function randomModules(sc, n) {
    var pool = multiPool(sc).slice();
    // 모조매니아 캠페인 — 체크된 장르는 남은 세트가 모자랄 때만 뒤에서 채운다.
    var checked = mojoChecked(sc);
    if (checked.length) {
      var fresh = pool.filter(function (m) { return checked.indexOf(m.key) < 0; });
      var used = pool.filter(function (m) { return checked.indexOf(m.key) >= 0; });
      function sh(a) {
        for (var i = a.length - 1; i > 0; i--) {
          var j = Math.floor(Math.random() * (i + 1));
          var t = a[i]; a[i] = a[j]; a[j] = t;
        }
        return a;
      }
      pool = sh(fresh).concat(sh(used));
      return pool.slice(0, Math.min(n, pool.length)).map(function (m) { return m.key; });
    }
    for (var i = pool.length - 1; i > 0; i--) {
      var j = Math.floor(Math.random() * (i + 1));
      var t = pool[i]; pool[i] = pool[j]; pool[j] = t;
    }
    return pool.slice(0, Math.min(n, pool.length)).map(function (m) { return m.key; });
  }
  function ensureMods(sc) {
    if (!sc) { M.mods = []; M.modMode = "single"; return; }
    if (sc.hood || num(sc.pick) > 0) {
      M.modMode = sc.hood ? "hood" : "pick";
      var need = multiNeed(sc);
      var poolKeys = multiPool(sc).map(function (m) { return m.key; });
      var stale = M.mods.some(function (k) { return poolKeys.indexOf(k) < 0; });
      if (sc.hood) {
        // 6종 이하로 빼 둔 상태는 교체 중이라 그대로 둔다(시작은 7종일 때만).
        if (stale || M.mods.length === 0 || M.mods.length > 7) M.mods = randomModules(sc, 7);
      } else if (stale || M.mods.length !== need) {
        M.mods = randomModules(sc, need);
      }
      // 체크된 장르가 허용분보다 많이 골라져 있으면 다시 고른다.
      var checked = mojoChecked(sc);
      if (checked.length) {
        var freshCount = poolKeys.filter(function (k) { return checked.indexOf(k) < 0; }).length;
        var allowed = Math.max(0, need - freshCount);
        var picked = M.mods.filter(function (k) { return checked.indexOf(k) >= 0; }).length;
        if (picked > allowed) M.mods = randomModules(sc, need);
      }
      M.module = M.mods.length ? M.mods[0] : "";
    } else {
      M.modMode = "single";
      M.mods = [];
      // 캠페인 전용 모듈러가 예전 선택으로 남아 있으면 추천 모듈러로 되돌린다.
      var pool = modulesFor(sc);
      if (M.module && !pool.some(function (m) { return m.key === M.module; }))
        M.module = sc.recommend || (pool.length ? pool[0].key : "");
    }
  }

  // 결정 사안 4 — 개수 밖 추가 세트(호프·롱샷) 토글. 고정 구성에 이미 든 세트와
  // 넥스트 에볼루션 박스의 호프(전용 셋업으로 이미 등장)는 보여 주지 않는다.
  function extraModulePanel(sc) {
    if (!sc || sc.noMods || !M.data) return "";
    var fixedKeys = sc.fixedKeys || [];
    var keys = ["hope_summers", "longshot"].filter(function (k) {
      if (fixedKeys.indexOf(k) >= 0) return false;
      if (k === "hope_summers" && sc.pack === "next_evol") return false;
      if (k === "longshot" && sc.pack === "mojo") return false;
      var m = moduleOf(k);
      return m && m.unlocked;
    });
    if (!keys.length) return "";
    var out = '<div class="modhead" style="margin-top:calc(var(--u)*10)"><span class="mu-gold">개수 밖 추가</span></div><div class="modgrid">';
    keys.forEach(function (k) {
      var m = moduleOf(k);
      var on = M.extraMods.indexOf(k) >= 0;
      out += '<button class="mod modsel' + (on ? " on" : "") + '" data-act="extratoggle" data-key="' + esc(k) + '">' +
        '<span class="face">' + cimg(m.rep, "ct") + '</span>' +
        '<b>' + esc(m.ko) + '</b><span>개수 밖</span></button>';
    });
    return out + '</div>';
  }

  // 결정 사안 13 — 대체 세트 토글(표준 II·전문가 II). 모듈러 목록 맨 밑에 따로 두고,
  // 켜면 조우 덱의 표준/전문가 세트 카드가 교체돼 들어간다(요구 개수 차지 없음).
  // 스탠다드 III 시나리오는 III가 우선이라 표준 II 토글을 보여 주지 않는다.
  function replacementPanel(sc) {
    if (!sc || sc.noMods || !M.data) return "";
    var keys = ["standard_ii", "expert_ii"].filter(function (k) {
      if (k === "standard_ii" && sc.standard3) return false;
      var m = moduleOf(k);
      return m && m.unlocked;
    });
    if (!keys.length) return "";
    var out = '<div class="modhead" style="margin-top:calc(var(--u)*10)"><span class="mu-gold">대체 세트</span></div><div class="modgrid">';
    keys.forEach(function (k) {
      var m = moduleOf(k);
      var on = k === "standard_ii" ? M.standardII : M.expertII;
      out += '<button class="mod modsel' + (on ? " on" : "") + '" data-act="repltoggle" data-key="' + esc(k) + '">' +
        '<span class="face">' + cimg(m.rep, "ct") + '</span>' +
        '<b>' + esc(m.ko) + '</b><span>' + (k === "standard_ii" ? "표준 교체" : "전문가 교체") + '</span></button>';
    });
    return out + '</div>';
  }

  function moduleList(sc, isMulti) {
    if (!sc) return '<span class="note">시나리오를 먼저 고르세요.</span>';
    if (sc.fixed && sc.fixed.length) {
      var names = sc.fixed.map(function (n) { return "· " + esc(n); }).join("<br>");
      return '<div class="fixednote">원작 구성대로 고정됩니다<br>' + names + '</div>' + (isMulti ? "" : extraModulePanel(sc) + replacementPanel(sc));
    }
    if (sc.noMods) return '<div class="fixednote">모듈러 사용 X</div>';
    if (M.modMode !== "single") return multiModulePanel(sc, isMulti) + (isMulti ? "" : extraModulePanel(sc) + replacementPanel(sc));
    var list = modulesFor(sc);
    var head = isMulti ? "" : ('<div class="modhead">' +
      '<span class="mu-sm">' + list.length + '</span>' +
      '<button class="barbtn" data-act="random">무작위</button>' +
      '</div>');
    var out = "";
    list.forEach(function (m) {
      var sel = m.key === M.module ? " on" : "";
      var star = m._tier === 0 ? '<span class="star">★</span>' : "";
      out += '<button class="mod' + sel + '" data-act="module" data-key="' + esc(m.key) + '">' + star +
        '<span class="face">' + cimg(m.rep, "ct") + '</span>' +
        '<b>' + esc(m.ko) + '</b><span>' + (m._tier === 0 ? "추천" : m._tier === 1 ? "팩 동봉" : "") + '</span></button>';
    });
    return head + '<div class="modgrid">' + out + '</div>' + (isMulti ? "" : extraModulePanel(sc) + replacementPanel(sc));
  }

  // ── 시빌 워 메인 음모 선택 — 같은 진영 1단계/2단계 각 4종, 사전 구성에 '추천' ──
  function ensureMainScheme(sc) {
    if (!sc || !sc.cwMain) { M.mainScheme1 = ""; M.mainScheme2 = ""; return; }
    function fix(list, cur) {
      var rec = "";
      for (var i = 0; i < list.length; i++) {
        if (list[i].code === cur) return cur;
        if (list[i].rec) rec = list[i].code;
      }
      return rec;
    }
    M.mainScheme1 = fix(sc.cwMain.stage1 || [], M.mainScheme1);
    M.mainScheme2 = fix(sc.cwMain.stage2 || [], M.mainScheme2);
  }
  function mainSchemeList(sc) {
    if (!sc || !sc.cwMain) return "";
    ensureMainScheme(sc);
    function stage(title, list, cur, act) {
      var out = '<div class="modhead" style="margin-top:calc(var(--u)*8)"><span class="mu-gold">' + title + '</span></div><div class="modgrid">';
      list.forEach(function (m) {
        var sel = m.code === cur ? " on" : "";
        var star = m.rec ? '<span class="star">★</span>' : "";
        out += '<button class="mod' + sel + '" data-act="' + act + '" data-key="' + esc(m.code) + '">' + star +
          '<span class="face">' + cimg(m.code, "ct") + '</span>' +
          '<b>' + esc(m.ko) + '</b><span>' + (m.rec ? "추천" : "") + '</span></button>';
      });
      return out + '</div>';
    }
    return stage("메인 음모 1단계", sc.cwMain.stage1 || [], M.mainScheme1, "mainscheme1") +
      stage("메인 음모 2단계", sc.cwMain.stage2 || [], M.mainScheme2, "mainscheme2");
  }

  function multiModulePanel(sc, isMulti) {
    var pool = multiPool(sc);
    var need = multiNeed(sc);
    var min = multiMin(sc), max = multiMax(sc);
    var note = sc.hood
      ? M.mods.length + "/7 선택 — 전체 모듈러 중 7종"
      : M.mods.length + "/" + need + " 선택 — " + (sc.key === "thunderbolts" ? "썬더볼트 모듈러" : "장르 모듈러");
    var head = '<div class="modhead"><span class="mu-gold">' + esc(note) + '</span>' +
      (isMulti ? "" : '<button class="barbtn" data-act="randommods">무작위</button>') + '</div>';
    var out = "";
    var checked = mojoChecked(sc);
    pool.forEach(function (m) {
      var on = M.mods.indexOf(m.key) >= 0;
      var used = checked.indexOf(m.key) >= 0;
      out += '<button class="mod modsel' + (on ? " on" : "") + '" data-act="modtoggle" data-key="' + esc(m.key) + '">' +
        '<span class="face">' + cimg(m.rep, "ct") + '</span>' +
        '<b>' + esc(m.ko) + (used ? " (사용함)" : "") + '</b><span>' + esc(used ? "캠페인 체크" : (m.packName || "")) + '</span>' +
        '<span class="ord">' + (on ? (M.mods.indexOf(m.key) + 1) : "") + '</span></button>';
    });
    if (!pool.length) out = '<span class="note">열린 모듈러가 없습니다.</span>';
    var warn = (M.mods.length < min || M.mods.length > max)
      ? '<div class="fixednote">' + min + (max !== min ? "~" + max : "") + '종을 골라야 합니다.</div>' : "";
    return head + warn + '<div class="modgrid">' + out + '</div>';
  }

  function toggleMod(key) {
    var sc = scenOf(M.scenario);
    if (!sc) return;
    var min = multiMin(sc), max = multiMax(sc);
    var i = M.mods.indexOf(key);
    if (i >= 0) {
      // 더 후드는 교체할 수 있게 7종 아래로 빼는 것을 허용한다(시작은 7종일 때만).
      if (!sc.hood && M.mods.length <= min) { toast(min + "종을 골라야 합니다. 빼려면 다른 세트를 먼저 넣으세요."); return; }
      M.mods.splice(i, 1);
    } else {
      if (mojoChecked(sc).indexOf(key) >= 0 && !mojoAllowChecked(sc)) {
        toast("캠페인 로그에서 체크된 장르 세트는 고를 수 없습니다."); return;
      }
      if (M.mods.length >= max) { toast(sc.hood ? "더 후드는 정확히 7종입니다. 고른 세트를 먼저 빼세요." : max + "종까지만 고를 수 있습니다. 빼려면 고른 세트를 먼저 누르세요."); return; }
      M.mods.push(key);
    }
    M.module = M.mods.length ? M.mods[0] : "";
    render();
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  덱 선택(2단계)
  // ══════════════════════════════════════════════════════════════════════════
  function renderMultiDeckSetup(mv) {
    var st = mv.setup, seat = mv.seat, isHost = mv.isHost;
    var heroKey = st.seats[seat].heroKey;
    var h = heroOf(heroKey) || {};
    var pick = st.seats[seat].deckPath || "";
    var campOn = !!st.campaign;
    var keep = (campOn && st.campHeroAuto && st.campHeroAuto[seat]) ? '<span class="ml-campkeep" id="mlCampKeep">캠페인 추가 카드 유지</span>' : "";
    var out = '<div class="head" style="padding-left:0">' + (seat === 0 ? "1P " : "2P ") + esc(h.ko || "") + keep + '</div>' +
      '<div class="deckrow" style="margin-bottom:calc(var(--u)*8)">';
    decksOf(heroKey).forEach(function (d) {
      var sel = pick === d.path ? " on" : "";
      out += '<button class="decktile' + sel + '" data-act="pickdeck" data-i="' + seat + '" data-path="' + esc(d.path) + '">' +
        '<span class="art">' + cimg(h.code, "cardart") + '</span>' +
        '<b>' + esc(d.name) + '</b>' +
        '<span>' + esc(d.aspect) + ' · ' + num(d.total) + '장</span>' +
        (d.valid ? "" : '<span class="mu-red">' + esc(d.summary) + '</span>') +
        '</button>';
    });
    out += '<button class="decktile' + (pick === "" ? " on" : "") + '" data-act="pickdeck" data-i="' + seat + '" data-path="">' +
      '<span class="art">' + cimg(h.code, "cardart") + '</span>' +
      '<b>추천 기본 덱</b><span>' + esc(h.faction || "") + ' · 기본 40장</span></button>';
    out += '</div>';
    var body = '<div class="col-panel" style="flex:1"><div class="scroll">' + out + '</div></div>';
    var footBtn;
    if (isHost) {
      footBtn = '<button class="go" data-act="gostart" id="startBtn"' + (mv.canStart ? "" : " disabled") + '>게임 시작</button>';
    } else {
      var rdy = !!st.seats[1].ready;
      footBtn = '<button class="go' + (rdy ? " on" : "") + '" data-act="multi-ready" id="nextBtn">' + (rdy ? "준비 취소" : "준비") + '</button>';
    }
    layer.innerHTML = screenFrame("decksetup multi-deck", "덱 선택", isHost ? "back-setup" : "multi-noop", "", body, '<div class="foot"><span class="sp"></span>' + footBtn + '</div>');
  }
  function renderDeckSetup() {
    var mv = multiView();
    if (mv && mv.setup) return renderMultiDeckSetup(mv);
    var right = "";

    var body = '<div class="col-panel" style="flex:1">' +
      '<div class="scroll">' + deckSetupBody() + '</div>' +
      '</div>';

    var foot = '<div class="foot">' +
      '<span class="sp"></span>' +
      '<button class="go" data-act="gostart">게임 시작</button>' +
      '</div>';

    layer.innerHTML = screenFrame("decksetup", "덱 선택", "back-setup", right, body, foot);
    if (M.modal === "reward") renderReward();
  }

  function deckNote() {
    var parts = [];
    for (var i = 0; i < M.mode; i++) {
      var path = deckPickOf(i);
      if (!path) { parts.push((i + 1) + "P 추천 기본 덱"); continue; }
      var d = (M.data.decks || []).filter(function (x) { return x.path === path; })[0];
      parts.push((i + 1) + "P " + (d ? d.name : "내 덱") + (d && !d.valid ? " ⚠ " + d.summary : ""));
    }
    return parts.join("  ·  ");
  }

  function deckSetupBody() {
    var out = "";
    for (var i = 0; i < M.mode; i++) {
      var heroKey = i === 0 ? M.hero : M.hero2;
      var h = heroOf(heroKey) || {};
      out += '<div class="head" style="padding-left:0">' + (i + 1) + 'P ' + esc(h.ko || "") + '</div>';
      out += '<div class="deckrow" style="margin-bottom:calc(var(--u)*8)">';
      decksOf(heroKey).forEach(function (d) {
        var sel = deckPickOf(i) === d.path ? " on" : "";
        out += '<button class="decktile' + sel + '" data-act="pickdeck" data-i="' + i + '" data-path="' + esc(d.path) + '">' +
          '<span class="art">' + cimg(h.code, "cardart") + '</span>' +
          '<b>' + esc(d.name) + '</b>' +
          '<span>' + esc(d.aspect) + ' · ' + num(d.total) + '장</span>' +
          (d.valid ? "" : '<span class="mu-red">' + esc(d.summary) + '</span>') +
          '</button>';
      });
      var recSel = deckPickOf(i) ? "" : " on";
      out += '<button class="decktile' + recSel + '" data-act="pickdeck" data-i="' + i + '" data-path="">' +
        '<span class="art">' + cimg(h.code, "cardart") + '</span>' +
        '<b>추천 기본 덱</b><span>' + esc(h.faction || "") + ' · 기본 40장</span></button>';
      out += '<button class="decktile empty" data-act="deckbuilder" data-hero="' + esc(heroKey) + '">' +
        '<b style="font-size:calc(var(--u)*20)">+</b><b>덱 빌딩</b></button>';
      out += '</div>';
    }
    return out;
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  덱 빌더 — 목록
  // ══════════════════════════════════════════════════════════════════════════
  function renderDeckList() {
    var body = '<div class="col-panel" style="flex:1">' +
      '<div class="scroll"><div class="deckrow">' + deckListBody() + '</div></div>' +
      '</div>';
    layer.innerHTML = screenFrame("decklist", "DECK BUILDER", "back-title", "", body, "");
    if (M.modal === "reward") renderReward();
  }

  function deckListBody() {
    var out = "";
    (M.data ? M.data.decks : []).forEach(function (d) {
      out += '<div class="decktile" style="padding-top:calc(var(--u)*8)">' +
        '<button class="del" data-act="deckdel" data-path="' + esc(d.path) + '" aria-label="덱 삭제">×</button>' +
        '<button style="display:flex;flex-direction:column;gap:calc(var(--u)*2);text-align:left" data-act="deckopen" data-path="' + esc(d.path) + '">' +
        '<span class="art">' + cimg((heroOf(d.hero) || {}).code, "cardart") + '</span>' +
        '<b>' + esc(d.name) + '</b>' +
        '<span>' + esc(d.heroKo) + ' · ' + esc(d.aspect) + '</span>' +
        '<span class="' + (d.valid ? "" : "mu-red") + '">' + num(d.total) + '장' + (d.valid ? "" : " · " + esc(d.summary)) + '</span>' +
        '</button></div>';
    });
    out += '<button class="decktile empty" data-act="decknew"><b style="font-size:calc(var(--u)*20)">+</b><b>NEW DECK</b></button>';
    return out;
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  덱 빌더 — 편집기
  // ══════════════════════════════════════════════════════════════════════════
  function renderDeckEditor() {
    var st = M.deckState;
    var d = st ? st.deck : null;
    var right = "";
    var barbtns = '<button class="barbtn blue mcdb" data-act="mcdb" style="margin-left:auto">MarvelCDB</button>' +
      '<button class="barbtn gold" data-act="decksave">SAVE</button>' +
      '<button class="barbtn sky" data-act="decknew">NEW</button>';
    if (M.filter.aspect === "pool" && !poolUnlocked()) M.filter.aspect = "justice";
    if (M.filter.wave !== "전체" && unlockedWaves().indexOf(Number(String(M.filter.wave).slice(4))) < 0)
      M.filter.wave = "전체";
    if (["pool", "signature", "nemesis"].indexOf(M.filter.view) < 0) M.filter.view = "pool";
    var picking = !d || !d.heroChosen || M.deckHeroPick;
    var leftHead, leftBody;
    if (picking) {
      leftHead = '<div class="head">영웅 선택</div>';
      leftBody = editorHeroPicker();
    } else {
      // 공용 카드 확인 버튼 없음 — 고유/숙적을 보고 있지 않으면 공용 풀이 기본으로 보인다.
      // 고유/숙적 보기는 오른쪽 패널 버튼으로 전환하고, 켜진 버튼을 다시 누르면 공용으로 돌아온다.
      leftHead = aspectsRow(d) + filtersRow();
      leftBody = poolRows(st);
    }

    var body = '<div class="col-panel pool-col">' +
      leftHead +
      '<div class="scroll" id="poolScroll">' + leftBody + '</div>' +
      '</div>' +
      '<div class="col-panel deck-col">' +
      deckSummary(d) +
      '<div class="scroll" id="deckScroll">' + deckRows(d, st) + '</div>' +
      '</div>';

    layer.innerHTML = screenFrame("builder-screen", "DECK BUILDER", "back-decklist", right + barbtns, body, "")
      .replace('<div class="body">', '<div class="body builder">');
    if (M.modal === "reward") renderReward();
    if (M.modal === "import") renderImport();
  }

  function aspectBtn(key, label, color) {
    var on = M.filter.aspect === key;
    var style = on ? ' style="border-color:' + color + ';background:' + color + '33;color:' + color + '"' : '';
    return '<button data-act="aspect" data-key="' + key + '"' + style + '>' + label + '</button>';
  }

  function aspectsRow(d) {
    return '<div class="aspects">' +
      aspectBtn("justice", "정의", "#E9C349") +
      aspectBtn("leadership", "지휘", "#4EA3F2") +
      aspectBtn("aggression", "공격", "#E2545C") +
      aspectBtn("protection", "보호", "#57BE8C") +
      (poolUnlocked() ? aspectBtn("pool", "Pool", "#E06AA8") : "") +
      aspectBtn("basic", "공용", "#98A0B3") +
      '</div>';
  }

  function fchip(kind, val, label) {
    var on = M.filter[kind] === val ? " on" : "";
    return '<button class="fchip' + on + '" data-act="filter" data-kind="' + kind + '" data-val="' + esc(val) + '">' + esc(label) + '</button>';
  }

  // 카드 코드 앞 두 자리(팩 번호) → Wave — Engine DeckRules.WaveOf와 같은 표(미리보기 필터용)
  function waveOfCode(code) {
    var pack = parseInt(String(code || "").slice(0, 2), 10);
    if (isNaN(pack)) return 1;
    if (pack === 4 || (pack >= 11 && pack <= 15)) return 2;
    if (pack >= 16 && pack <= 20) return 3;
    if (pack >= 21 && pack <= 26) return 4;
    if (pack >= 27 && pack <= 31) return 5;
    if (pack >= 32 && pack <= 39) return 6;
    if (pack >= 40 && pack <= 44) return 7;
    if (pack >= 45 && pack <= 49) return 8;
    if (pack >= 50 && pack <= 55) return 9;
    if (pack >= 56 && pack <= 59) return 10;
    if (pack >= 60 && pack <= 64) return 11;
    return 1;
  }

  function filtersRow() {
    var types = ["전체", "동료", "업그레이드", "서포트", "이벤트", "자원"];
    var costs = ["전체", "0", "1", "2", "3+"];
    var res = ["전체", "정신", "육체", "에너지", "만능"];
    var out = '<div class="filters"><span class="grp"><i>종류</i>';
    types.forEach(function (t) { out += fchip("type", t, t); });
    out += '<input id="poolQ" placeholder="검색" value="' + esc(M.filter.q) + '"></span></div>';
    out += '<div class="filters" style="padding-top:0"><span class="grp"><i>비용</i>';
    costs.forEach(function (t) { out += fchip("cost", t, t); });
    out += '</span><span class="grp"><i>자원</i>';
    res.forEach(function (t) { out += fchip("res", t, t); });
    out += '</span></div>';
    // 웨이브 구분 필터(전체 + 해금된 웨이브만) — 해금 판정은 브리지(DeckRules.UnlockedWaves)
    var waves = ["전체"].concat(unlockedWaves().map(function (w) { return "Wave" + w; }));
    out += '<div class="filters" style="padding-top:0"><span class="grp wavegrp"><i>웨이브</i>';
    waves.forEach(function (t) { out += fchip("wave", t, t); });
    out += '</span></div>';
    return out;
  }

  function poolRows(st) {
    if (!st || !st.deck || !st.deck.heroChosen) return '<span class="note">영웅을 먼저 선택하세요.</span>';
    var cards = st.pool || [];
    if (!cards.length) return "";
    var out = '<div class="poolgrid">';
    cards.forEach(function (c) {
      var sig = (c.readOnly ? " sig" : "") + (c.aspectBlocked ? " aspect-blocked" : "");
      var n = num(c.inDeck);
      out += '<div class="pcard' + sig + '"' +
        (c.readOnly ? "" : ' data-act="addcard"') + ' data-code="' + esc(c.code) +
        '" data-longpeek="' + esc(c.code) + '" role="button" aria-label="' + esc(c.name) + '">' +
        // CardCrop.Hand — 상단 0~65.87% + 하단 자원줄 88.54%~100% 이어붙임(중간 효과칸 제거)
        '<span class="crop"><span class="ctop">' + cimg(c.code, "ct") + '</span>' +
        '<span class="cbot">' + cimg(c.code, "ct") + '</span></span>' +
        (n > 0 ? '<span class="n">×' + n + '</span>' : "") + '</div>';
    });
    return out + '</div>';
  }

  // 덱 빌더의 영웅 선택(PC판 ShowHeroPicker — 해금된 영웅만)
  function editorHeroPicker() {
    var out = '<div class="hero-grid">';
    unlockedHeroes().forEach(function (h) {
      out += '<button class="hero-tile" data-act="deckhero" data-key="' + esc(h.key) + '" data-heropeek="' + esc(h.key) + '">' +
        '<span class="face">' + pimg(h.code, "pt") + '</span>' +
        '<span class="txt"><b>' + esc(h.ko) + '</b><span>' + esc(h.sub || h.faction || "") + '</span></span></button>';
    });
    return out + '</div>';
  }

  function resKo(r) {
    return r === "mental" ? "정" : r === "physical" ? "육" : r === "energy" ? "에" : r === "wild" ? "만" : "";
  }

  function allDeckCards(d) {
    return (d && d.heroChosen ? (d.signature || []) : []).concat((d && d.cards) || []);
  }

  /** 마나커브(비용 0~5+) — PC판 덱 빌더의 비용 분포 막대그래프 */
  function manaCurve(d) {
    var buckets = [0, 0, 0, 0, 0, 0];
    var labels = ["0", "1", "2", "3", "4", "5+"];
    allDeckCards(d).forEach(function (c) {
      var n = num(c.count) || 1;
      var cost = typeof c.cost === "number" ? c.cost : -1;
      if (cost < 0) return;
      var b = cost >= 5 ? 5 : cost;
      buckets[b] += n;
    });
    var max = Math.max.apply(null, buckets.concat([1]));
    var bars = buckets.map(function (v, i) {
      var h = Math.max(2, Math.round(v / max * 18));
      return '<span class="cb">' +
        '<i style="height:' + h + 'px"></i><em>' + (v || "") + '</em><small>' + labels[i] + '</small></span>';
    }).join("");
    return '<div class="curve"><div class="cbars">' + bars + '</div></div>';
  }

  /** 자원 종류별 분포 — res_energy / res_mental / res_physical / res_wild */
  function resSpread(d) {
    var kinds = ["energy", "mental", "physical", "wild"];
    var counts = { energy: 0, mental: 0, physical: 0, wild: 0 };
    allDeckCards(d).forEach(function (c) {
      var n = num(c.count) || 1;
      (c.res || []).forEach(function (r) {
        if (counts[r] != null) counts[r] += n;
      });
    });
    var total = kinds.reduce(function (a, k) { return a + counts[k]; }, 0) || 1;
    var cells = kinds.map(function (k) {
      return '<span class="rp">' + dres(k) + '<b>' + counts[k] + '</b></span>';
    }).join("");
    return '<div class="resrow"><div class="rcells">' + cells + '</div>' +
      '<div class="rbar">' + kinds.map(function (k) {
        var w = Math.round(counts[k] / total * 100);
        return w > 0 ? '<i class="' + k + '" style="width:' + w + '%"></i>' : "";
      }).join("") + '</div></div>';
  }

  // 편성 카드 정렬 — 성향순(고유 → 영웅 성향 → 나머지 성향 → 공용)으로 묶고,
  // 각 성향 안에서는 코스트 오름차순(같으면 이름순).
  function sortDeckCards(d, list) {
    var order = [];
    function push(x) {
      x = String(x || "").trim();
      if (x && x !== "공용" && x !== "기본" && order.indexOf(x) < 0) order.push(x);
    }
    String((d && d.aspect) || "").split("+").forEach(push);
    String((heroOf(d && d.hero) || {}).faction || "").split("+").forEach(push);
    ["정의", "지휘", "공격", "보호", "Pool"].forEach(push);
    function rank(c) {
      if (c._sig || c.faction === "히어로") return 0;
      if (!c.faction || c.faction === "기본" || c.faction === "공용") return 99;
      var i = order.indexOf(c.faction);
      return i >= 0 ? i + 1 : 50;
    }
    return (list || []).slice().sort(function (a, b) {
      if (rank(a) !== rank(b)) return rank(a) - rank(b);
      var ca = typeof a.cost === "number" && a.cost >= 0 ? a.cost : 99;
      var cb = typeof b.cost === "number" && b.cost >= 0 ? b.cost : 99;
      if (ca !== cb) return ca - cb;
      return String(a.name || "").localeCompare(String(b.name || ""), "ko");
    });
  }

  // 평상시 왼쪽 칸 — 덱에 추가한 카드만 카드 모양으로. 누르면 한 장 뺀다.
  function deckTiles(d) {
    var cards = sortDeckCards(d, (d && d.cards) || []);
    if (!cards.length) return "";
    var out = '<div class="poolgrid">';
    cards.forEach(function (c) {
      out += '<div class="pcard" data-act="removecard" data-code="' + esc(c.code) +
        '" data-longpeek="' + esc(c.code) + '" role="button" aria-label="' + esc(c.name) + '">' +
        '<span class="crop"><span class="ctop">' + cimg(c.code, "ct") + '</span>' +
        '<span class="cbot">' + cimg(c.code, "ct") + '</span></span>' +
        '<span class="n">×' + num(c.count) + '</span></div>';
    });
    return out + '</div>';
  }

  function deckSummary(d) {
    if (!d) return "";
    var hero = heroOf(d.hero) || {};
    var warn = (!d.heroChosen || d.valid) ? "" :
      '<span class="bad" style="margin-left:auto">' +
      esc(d.problems && d.problems[0] ? d.problems[0] : d.summary) + '</span>';
    return '<div class="decksum">' +
      '<div class="nm"><input id="deckName" value="' + esc(d.name) + '" maxlength="30"></div>' +
      '<div class="deckhead">' +
      '<div class="herobox"><span class="face"' +
      (d.heroChosen ? ' data-act="deckheropick"' : "") +
      ' data-heropeek="' + esc(hero.key || d.hero || "") + '">' + pimg(hero.code, "pt") + '</span></div>' +
      (d.heroChosen ? '<div class="charts">' + manaCurve(d) + resSpread(d) + '</div>' : "") +
      '</div>' +
      (d.heroChosen ? '<div class="deckviews sigviews">' +
        '<button class="barbtn' + (M.filter.view === "signature" ? " on" : "") + '" data-act="deckview" data-view="signature">' +
        (M.filter.view === "signature" ? "고유 카드 닫기" : "고유 카드 보기") + '</button>' +
        '<button class="barbtn' + (M.filter.view === "nemesis" ? " on" : "") + '" data-act="deckview" data-view="nemesis">' +
        (M.filter.view === "nemesis" ? "숙적 세트 닫기" : "숙적 세트 보기") + '</button>' +
        '</div>' : "") +
      '<div class="sub"><span>' + esc(d.aspect) + '</span><span>·</span><span>' + num(d.total) + '장</span>' +
      warn + '</div>' +
      '</div>';
  }

  // 우측 덱 리스트 이름 색상(2026-12-17) — 공용·고유·숙적은 흰색,
  // 성향 카드는 성향 탭과 같은 색(정의 노랑·지휘 파랑·공격 빨강·보호 초록·Pool 분홍).
  function deckNameColor(c) {
    if (!c || c._sig) return "#fff";
    switch (c.faction) {
      case "정의": return "#E9C349";
      case "지휘": return "#4EA3F2";
      case "공격": return "#E2545C";
      case "보호": return "#57BE8C";
      case "Pool": return "#E06AA8";
      default: return "#fff";   // 공용·기본·히어로·조우(숙적)
    }
  }

  function deckRows(d, st) {
    if (!d) return "";
    var out = "";
    // PC판과 같다 — 기본 목록은 추가한 카드만, 고유/숙적은 보기 버튼을 눌렀을 때만 그 목록으로 바뀐다.
    if (M.filter.view === "nemesis") {
      ((st && st.pool) || []).forEach(function (c) {
        out += '<div class="drow sig" data-longpeek="' + esc(c.code) + '">' +
          '<b style="color:#fff">' + esc(c.name) + '</b><span class="n">' + (num(c.count) || 1) + '</span></div>';
      });
      return out;
    }
    var list = M.filter.view === "signature" && d.heroChosen
      ? (d.signature || []).map(function (c) { return Object.assign({}, c, { _sig: true }); })
      : (d.cards || []);
    sortDeckCards(d, list).forEach(function (c) {
      if (c._sig) {
        out += '<div class="drow sig" data-longpeek="' + esc(c.code) + '">' +
          '<b style="color:#fff">' + esc(c.name) + '</b><span class="n">' + num(c.count) + '</span></div>';
      } else {
        out += '<div class="drow" data-act="removecard" data-code="' + esc(c.code) +
          '" data-longpeek="' + esc(c.code) + '">' +
          '<b style="color:' + deckNameColor(c) + '">' + esc(c.name) + '</b><span class="n">' + num(c.count) + '</span></div>';
      }
    });
    return out;
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  옵션
  // ══════════════════════════════════════════════════════════════════════════
  function imgCacheLabel(p) {
    if (!p || !p.total) return "";
    var done = num(p.done), total = num(p.total), failed = num(p.failed);
    var pct = Math.min(100, Math.floor((done * 100) / total));
    var s = done.toLocaleString() + " / " + total.toLocaleString() + " (" + pct + "%)";
    if (!p.running && done >= total && total > 0 && failed === 0) s = "완료 " + s;
    else if (!p.running && p.canceled) s = "중지 " + s;
    if (failed > 0) s += " · 실패 " + failed.toLocaleString();
    return s;
  }

  function updateImageCacheUi() {
    var p = M.imgCache;
    var btn = $('[data-act="dlallcache"], [data-act="cancelcache"]');
    if (btn) {
      var running = !!(p && p.running);
      btn.setAttribute("data-act", running ? "cancelcache" : "dlallcache");
      btn.textContent = running ? "다운로드 중지" : "카드 전부 받기";
    }
    var st = $("#imgCacheStatus");
    if (st) st.textContent = imgCacheLabel(p);
  }

  function renderOptions() {
    var vol = window.MCSound ? MCSound.getVolume() : 100;
    var p = M.imgCache;
    var running = !!(p && p.running);
    var dlBtn = '<button class="go" data-act="' + (running ? "cancelcache" : "dlallcache") + '">' +
      (running ? "다운로드 중지" : "카드 전부 받기") + '</button>';
    var dlStatus = '<div id="imgCacheStatus" class="mu-sm" style="text-align:center;min-height:18px;font-variant-numeric:tabular-nums">' +
      esc(imgCacheLabel(p)) + '</div>';
    var slider = '<div class="optrow" style="border:0">' +
      '<input type="range" class="vol-slider" id="volSlider" min="0" max="100" value="' + vol + '" aria-label="볼륨">' +
      '<span class="vol-val" id="volVal">' + vol + '%</span></div>';
    if (M.inGameOptions) {
      // 게임 내 옵션은 전체 화면으로 넘어가지 않고 게임 화면 위 작은 창으로 띄운다.
      layer.innerHTML = '<div class="ingame-options">' +
        '<div class="ingame-options-backdrop" data-act="back-title"></div>' +
        '<div class="ingame-options-box" role="dialog" aria-modal="true" aria-label="설정">' +
        '<h3>OPTIONS</h3>' + slider +
        dlBtn + dlStatus +
        '<button class="go" data-act="clearcache">캐시 삭제</button>' +
        '<button class="go ingame-options-close" data-act="back-title">닫기</button>' +
        '</div></div>';
      send({ cmd: "imageCacheStatus" });
      return;
    }
    var body = '<div class="col-panel options-panel">' + slider +
      '<div class="optrow" style="flex-direction:column;gap:8px">' + dlBtn + dlStatus + '</div>' +
      '<div class="optrow"><button class="go" data-act="clearcache">캐시 삭제</button></div></div>';
    var foot = '<div class="foot"><span class="sp"></span><button class="go" data-act="back-title">닫기</button></div>';
    layer.innerHTML = screenFrame("options", "OPTIONS", "back-title", "", body, foot);
    send({ cmd: "imageCacheStatus" });
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  모달(캠페인 · 영웅 해금 · 확인)
  // ══════════════════════════════════════════════════════════════════════════
  function modalBox(title, bodyHtml, acts, cls) {
    return '<div class="modal on' + (cls ? " " + cls : "") + '" data-act="modalback"><div class="box' + (cls ? " " + cls : "") + '" data-act="modalstop">' +
      '<h3>' + esc(title) + '</h3>' + bodyHtml +
      (acts ? '<div class="acts">' + acts + '</div>' : '') + '</div></div>';
  }

  function renderCampaignRefresh() {
    var m = layer.querySelector(".modal");
    if (m) m.remove();
    renderCampaign();
  }

  // 마켓 카드 선택(2026-12-29) — 카드를 한 번 누르면 바로 사지 않고 선택만 표시하고,
  // 모달 아래 [구매] 버튼으로 확정한다(PC ShowCampaignPanel 과 같은 흐름).
  function marketSeatOf(player) {
    var c = M.campaign;
    if (!c) return null;
    var seats = (c.seats && c.seats.length) ? c.seats
      : [{ i: 0, units: num(c.units), owned: c.owned || [] }];
    for (var i = 0; i < seats.length; i++)
      if (num(seats[i].i) === num(player)) return seats[i];
    return null;
  }
  function marketCardOf(code, player) {
    var c = M.campaign;
    if (!c) return null;
    var list = c.market || [];
    for (var i = 0; i < list.length; i++)
      if (list[i].code === code) return { card: list[i], seat: marketSeatOf(player) };
    return null;
  }
  // 선택 표시·[구매] 버튼 활성만 국소 갱신(카드 그림·스크롤 위치를 다시 그리지 않는다).
  function marketSelPaint() {
    var m = layer.querySelector(".modal");
    if (!m) return;
    var cards = m.querySelectorAll(".market .mktcard");
    for (var i = 0; i < cards.length; i++) {
      var btn = cards[i].querySelector(".mktimg[data-act='campselect']");
      var on = !!btn && !!M.marketSel &&
        btn.getAttribute("data-code") === M.marketSel.code &&
        (Number(btn.getAttribute("data-player")) || 0) === M.marketSel.player;
      cards[i].classList.toggle("sel", on);
      if (btn) btn.setAttribute("aria-pressed", on ? "true" : "false");
    }
    var bb = m.querySelector("#mktBuyBtn");
    if (bb) bb.disabled = !(M.marketSel && M.marketSel.can);
  }

  /// 캠페인 상세 — 단계·모드 + (캠페인별) 마켓·평판·역할.
  function renderCampaign() {
    var c = M.campaign;
    // 선택 상태가 지금 마켓 목록·유닛과 어긋났으면 정리한다(구매 반영·보유 토글 뒤).
    if (M.marketSel) {
      var selInfo = marketCardOf(M.marketSel.code, M.marketSel.player);
      if (!selInfo || !selInfo.seat) M.marketSel = null;
      else {
        M.marketSel.cost = num(selInfo.card.cost);
        M.marketSel.can = num(selInfo.seat.units) >= num(selInfo.card.cost);
      }
    }
    var html = "";
    if (!c || !c.ok) html = '<p>캠페인 정보를 읽지 못했습니다.</p>';
    else {
      var isMarket = (c.units != null || c.market);
      html = isMarket ? "" : '<p>' + esc(c.scenario) + ' — ' + num(c.order) + '번째 단계' + (c.done ? ' · 완료' : '') + '</p>' +
        '<div class="campmeta">' +
        '<span>캠페인 모드 <b>' + (c.campaignExpert === "expert" ? "익스퍼트" : c.campaignExpert === "normal" ? "스탠다드" : "1단계 시작 때") + '</b></span>' +
        '<span>빌런 난이도 <b>' + (c.villainExpert === "expert" ? "EXPERT" : c.villainExpert === "normal" ? "STANDARD" : "시작 때 고정") + '</b></span>' +
        (c.duo ? '<span>듀오 진행</span>' : '') + '</div>' +
        '<div class="list">' +
        (c.stages || []).map(function (s) {
          return '<div class="stage-row">' + num(s.order) + '. ' + esc(s.ko) +
            '<span class="st">' + (s.cleared ? "클리어" : s.open ? "도전 가능" : "잠김") + '</span></div>';
        }).join("") + '</div>';
      if (isMarket) html = "";

      if (c.units != null || c.market) {
        // PC판 ShowCampaignPanel 과 같은 모습 — 왼쪽 상단 '유닛 비용: X', 좌석별 보유/구매 목록.
        var seats = (c.seats && c.seats.length) ? c.seats
          : [{ i: 0, label: "1P", hero: "", units: num(c.units), owned: c.owned || [] }];
        var unitParts = seats.map(function (s) {
          return seats.length > 1 ? esc(s.label) + " " + num(s.units) : String(num(s.units));
        });
        html = '<div class="unitcost">유닛 비용: ' + unitParts.join(" · ") + '</div>' + html;
        html += '<div class="campsec"><h4>마켓</h4>' + seats.map(function (s) {
          var who = seats.length > 1 ? esc(s.label) + " " + esc(s.hero || "") + " · " : "";
          var owned = (s.owned || []).map(function (o) { return typeof o === "string" ? { name: o } : o; });
          var showOwned = M.showOwned === num(s.i);
          var ownedHtml = "";
          if (showOwned) {
            ownedHtml = '<div class="market ownedgrid">' + (owned.length ? owned.map(function (m) {
              return '<div class="mktcard owned">' +
                '<button class="mktimg" data-act="camppeek" data-code="' + esc(m.code || "") + '" data-mktpeek="' + esc(m.code || "") + '">' +
                cimg(m.code, "ct") + '</button>' +
                '<b>' + esc(m.name) + '</b><span>유닛 ' + num(m.cost) + '</span>' +
                (m.refundable
                  ? '<button class="refund" data-act="camprefund" data-code="' + esc(m.code) + '" data-player="' + num(s.i) + '">구매 취소</button>'
                  : '<span class="mu-sm">취소 불가</span>') +
                '</div>';
            }).join("") : '<span class="mu-sm">보유한 마켓 카드가 없습니다.</span>') + '</div>';
          }
          return '<div class="seat"><b>' + who + '유닛 ' + num(s.units) + '</b>' +
            '<button class="ownbtn" data-act="campowned" data-player="' + num(s.i) + '">보유 카드' +
            (owned.length ? " " + owned.length + "장" : "") + '</button></div>' + ownedHtml +
            '<div class="market">' + ((c.market || []).length ? (c.market || []).map(function (m) {
              var can = num(s.units) >= num(m.cost);
              var sel = M.marketSel && M.marketSel.code === m.code && M.marketSel.player === num(s.i);
              return '<div class="mktcard' + (can ? " can" : " dim") + (sel ? " sel" : "") + '">' +
                '<button class="mktimg" data-act="campselect" data-code="' + esc(m.code) +
                '" data-player="' + num(s.i) + '" data-can="' + (can ? "1" : "0") + '" data-cost="' + num(m.cost) +
                '" data-mktpeek="' + esc(m.code) + '" aria-pressed="' + (sel ? "true" : "false") + '">' +
                cimg(m.code, "ct") + '</button>' +
                '<b>' + esc(m.name) + '</b><span>유닛 ' + num(m.cost) + '</span></div>';
            }).join("") : '<span class="mu-sm">살 수 있는 마켓 카드가 없습니다.</span>') + '</div>';
        }).join("") + '</div>';
      }

      if (c.reputation != null) {
        html += '<div class="campsec"><h4>평판 <em>' + num(c.reputation) + '</em></h4>' +
          (c.track ? '<p class="mu-sm">' + esc(c.track) + '</p>' : '') +
          (c.tech || []).map(function (t) {
            return '<div class="stage-row">' + esc(t.label) + ' S.H.I.E.L.D. 기술<span class="st">' + esc(t.tech) + '</span></div>' +
              (t.aspectFavor ? '<div class="stage-row">' + esc(t.label) + ' 성향 우대<span class="st">' + esc(t.aspectFavor) + '</span></div>' : '') +
              (t.planningAhead ? '<div class="stage-row">' + esc(t.label) + ' Planning Ahead<span class="st">' + esc(t.planningAhead) + '</span></div>' : '');
          }).join("") +
          ((c.osborn || []).length ? '<p class="mu-sm">기록한 오스본 기술: ' + esc(c.osborn.join(", ")) + '</p>' : "") + '</div>';
      }

      if (c.roles) {
        html += '<div class="campsec"><h4>역할 <span>플레이어마다 하나</span></h4>' +
          c.roles.map(function (r) {
            return '<div class="rolerow"><b>' + esc(r.label) + '</b><span class="cur">' + esc(r.roleName) + '</span>' +
              '<span class="ropts">' + (r.options || []).map(function (o) {
                var used = c.roles.some(function (x) { return x.i !== r.i && x.role === o.key; });
                return '<button class="role' + (r.role === o.key ? " on" : "") + '" data-act="camprole" data-player="' + num(r.i) + '" data-role="' + esc(o.key) + '"' +
                  (used ? " disabled" : "") + '>' + esc(o.name) + '</button>';
              }).join("") + '</span></div>';
          }).join("") +
          ((c.log || []).length ? '<p class="mu-sm">' + esc(c.log.join(" · ")) + '</p>' : "") + '</div>';
      }

      if (c.summaryStage != null) {
        html += '<div class="campsec"><h4>진행</h4><p class="mu-sm">' + num(c.summaryStage) + '단계 완료' +
          (c.summaryDone ? ' · 캠페인 완료' : '') + (c.summaryFailed ? ' · 실패(초기화 필요)' : '') + '</p></div>';
      }
      if (c.note) html += '<p class="mu-sm">' + esc(c.note) + '</p>';
      if (c.detailError) html += '<p class="mu-sm">상세 정보를 읽지 못했습니다: ' + esc(c.detailError) + '</p>';
    }
    // 카드 선택이 없거나 유닛이 부족하면 [구매]는 비활성. 닫기 옆(오른쪽 끝)에 둔다.
    var buyDis = !(M.marketSel && M.marketSel.can);
    layer.insertAdjacentHTML("beforeend", modalBox("캠페인", html,
      '<button data-act="closemodal">닫기</button>' +
      '<button class="ok mktbuy" id="mktBuyBtn" data-act="campbuy"' + (buyDis ? " disabled" : "") + '>구매</button>'));
  }

  // ── 카드 미리보기(덱 빌더 썸네일 탭) ───────────────────────────────────────
  function findCard(code) {
    var st = M.deckState;
    if (!st) return null;
    var lists = [st.pool || [], (st.deck && st.deck.cards) || [], (st.deck && st.deck.signature) || []];
    for (var i = 0; i < lists.length; i++) {
      for (var j = 0; j < lists[i].length; j++) if (lists[i][j].code === code) return lists[i][j];
    }
    return null;
  }


  // 카드 문구 표시용 — 데이터의 <b>/<i> 는 실제 굵기/기울임으로 살리고,
  // 그 밖의 태그(<span>/<p>/<b class=…> 등)는 걷어 낸다.
  // (예전에는 b/i/hr 만 남긴 뒤 esc() 로 전부 이스케이프해서 "<b>반응</b>"이
  //  덱 빌더·영웅·마켓 상세에 태그째 보였다 — 2026-12-17 전면 수정.)
  function plainText(t) {
    var s = esc(String(t || ""));
    s = s.replace(/&lt;(\/?)(b|i|em|strong)(?:\s(?:[^&]|&quot;|&#39;)*?)?&gt;/gi, "<$1$2>");
    s = s.replace(/&lt;br\s*\/?&gt;/gi, "<br/>");
    s = s.replace(/&lt;hr\s*\/?&gt;/gi, "<hr/>");
    s = s.replace(/&lt;\/?[a-z](?:[^&]|&quot;|&#39;)*?&gt;/gi, " ");
    return s.replace(/\[\[([^\]\n]+)\]\]/g, "<b>$1</b>")
      .replace(/\[star\]/g, "★").replace(/\[boost\]/g, "✦")
      .replace(/\[per_hero\]|\[per_player\]/g, "인당")
      .replace(/\[energy\]/g, "에너지").replace(/\[mental\]/g, "정신")
      .replace(/\[physical\]/g, "육체").replace(/\[wild\]/g, "만능")
      .replace(/\{\{(?:accel|acceleration)\}\}|\[(?:accel|acceleration)\]/gi, "가속")
      .replace(/\{\{(?:hazard|quagmire)\}\}|\[(?:hazard|quagmire)\]/gi, "수렁")
      .replace(/\{\{crisis\}\}|\[crisis\]/gi, "위기")
      .replace(/\{\{amplify\}\}|\[amplify\]/gi, "증폭")
      .replace(/\n+/g, "<br/>");
  }

  // ── 키워드 설명(PC판 RichText.Glossary/KeywordsOf 그대로, 2026-12-17) ──────
  // 본문에 실제로 등장하는 키워드만 본문 아래에 작은 글씨로 붙인다.
  // 판정은 PC와 동일하게 순수 텍스트 부분 문자열 일치 — {{hazard}} 같은
  // 아이콘 토큰은 PC Plain 처럼 키워드 단어로 바꿔서 본다.
  // 단, 일반 단어로도 쓰이는 키워드(제한=1회 제한, 승리=승리합니다,
  // 순찰=하이드라 순찰 세트명, 위기=카드명, 관통 피해=압살, 돌진=카드명)는
  // 아래 패턴에 걸릴 때만 키워드로 본다(2026-12-18 오부착 수정).
  var KEYWORD_GLOSSARY = [
    ["기절", "다음번 공격을 할 수 없습니다. 암약은 막지 못합니다. (공격 대신 기절이 제거됩니다)"],
    ["혼란", "빌런은 다음 암약을, 아군은 다음 저지를 취소합니다. (해당 행동 대신 혼란이 제거됩니다)"],
    ["강인함", "다음에 받는 피해를 1회 모두 막습니다. (그 피해를 받는 대신 강인함 상태가 제거됩니다)"],
    ["경호", "이 하수인과 교전하는 동안에는 빌런을 공격할 수 없습니다."],
    ["제한", "플레이어당 제한 카드는 최대 2장입니다."],
    ["보복", "이 캐릭터가 공격받은 뒤, 공격한 캐릭터에게 피해를 줍니다. (피해를 입지 않았더라도 발동합니다)"],
    ["압살", "동료나 하수인이 받은 초과 피해가 플레이어(또는 빌런)에게 들어옵니다."],
    ["관통", "공격 전에 대상의 강인함 상태 카드를 먼저 제거한 뒤 피해를 줍니다."],
    ["원거리", "이 공격은 반격(보복)을 무시합니다."],
    ["과잉", "동료나 하수인이 받은 초과 피해가 플레이어(또는 빌런)에게 들어옵니다."],
    ["돌진", "이 공격은 압살을 얻습니다. (공격이 끝나면 이 카드를 버립니다)"],
    ["방해", "이 카드가 공개될 때, 이곳에 방해 X(플레이어 수만큼)만큼 위협을 놓습니다."],
    ["위기", "플레이 영역에 위기 아이콘이 있는 카드가 있는 동안, 플레이어 카드로는 메인 음모의 위협을 제거할 수 없습니다. (조우 카드의 능력은 영향받지 않습니다)"],
    ["가속", "빌런 단계 1단계에, 플레이 영역의 가속 아이콘 1개마다 메인 음모에 위협 +1."],
    ["수렁", "빌런 단계 3단계에, 플레이 영역의 수렁 아이콘 1개마다 플레이어 한 명에게 조우 카드 +1장(선 플레이어부터 순서대로)."],
    ["신속", "이 하수인이 히어로와 교전한 뒤 곧바로 공격합니다."],
    ["쇄도", "이 카드가 공개되면 조우 덱에서 카드를 1장 더 공개합니다."],
    ["승리", "해결되어 버려질 때 버린 더미 대신 승점 구역에 놓습니다."],
    ["증폭", "플레이 영역에 있는 증폭 아이콘 1개마다, 적이 활성화할 때 공개하는 부스트 카드의 부스트 아이콘이 +1 됩니다."],
    ["영속", "이 카드는 플레이를 떠날 수 없습니다. (캠페인 전용 강화)"],
    ["선동", "이 카드가 공개될 때 메인 음모에 위협을 X만큼 놓습니다."],
    ["순찰", "이 하수인과 교전하는 동안에는 메인 음모를 저지할 수 없습니다."],
    ["간접 피해", "피해를 받는 플레이어가 자신이 조종하는 캐릭터들에게 나누어 받는 피해입니다."],
    ["확고", "기절하거나 혼란 상태가 될 수 없습니다."]
  ];
  // 키워드 이름 색 — PC판 RichText.KeywordBrush 계열 구분 그대로.
  var KEYWORD_CAT = {
    "보복": "red", "돌진": "red", "관통": "red", "압살": "red", "원거리": "red", "과잉": "red",
    "위기": "purple", "가속": "purple", "방해": "purple", "쇄도": "purple", "승리": "purple",
    "증폭": "purple", "수렁": "purple", "제한": "white"
  };
  var KEYWORD_PATTERN = {
    "제한": /(^|[.|]\s*)제한\.|제한 카드|제한 키워드|제한을 얻/,
    "승리": /승리\s*-?\d|승리 영역|승리 표시/,
    "순찰": /순찰\.|순찰을|순찰 키워드|순찰,|경호와 순찰|순찰도/,
    "위기": /위기(?=[\s.,)]|$)/,
    "관통": /관통을|관통과|관통도|관통,|관통·|관통 중|관통 공격/,
    "돌진": /돌진\.|돌진을 얻|돌진 키워드/
  };
  function keywordGlossHtml(text, icons) {
    // v3.17.20 — 카드에 인쇄된 아이콘 이름(수렁·위기·가속·증폭)도 키워드 판정에 넣는다.
    var extra = (icons && icons.length) ? " " + icons.join(" ") : "";
    if (!text && !extra) return "";
    var plain = String(text || "")
      .replace(/\s*<i>\((?:수렁|하자드|해저드) 아이콘:[^)]*\)<\/i>/g, " 수렁")
      .replace(/\s*<i>\(가속 아이콘:[^)]*\)<\/i>/g, " 가속")
      .replace(/\s*<i>\(위기 아이콘:[^)]*\)<\/i>/g, " 위기")
      .replace(/\{\{crisis\}\}|\[crisis\]/gi, "위기")
      .replace(/\{\{(?:accel|acceleration)\}\}|\[(?:accel|acceleration)\]/gi, "가속")
      .replace(/\{\{hazard\}\}|\[(?:hazard|quagmire)\]/gi, "수렁")
      .replace(/\{\{amplify\}\}|\[amplify\]/gi, "증폭")
      .replace(/<[^>]*>/g, " ") + extra;
    var rows = [];
    KEYWORD_GLOSSARY.forEach(function (row) {
      var pat = KEYWORD_PATTERN[row[0]];
      if (pat ? pat.test(plain) : plain.indexOf(row[0]) >= 0)
        rows.push('<div class="kwline"><b class="kw kw-' + (KEYWORD_CAT[row[0]] || "gold") + '">' +
          esc(row[0]) + "</b>: " + esc(row[1]) + "</div>");
    });
    return rows.length ? '<div class="kwgloss">' + rows.join("") + "</div>" : "";
  }

  // 종류·성향 줄 — 같으면 하나만(히어로·히어로), 성향이 아닌 값(조우)과
  // 아이덴티티 면의 히어로 성향(일상·히어로)은 붙이지 않는다(2026-12-18).
  // 동료·이벤트 등의 히어로 성향은 영웅 고유 카드 표시라 그대로 둔다.
  function typeFactionLine(c) {
    var type = (c && c.type) || "", faction = (c && c.faction) || "";
    if (!faction || faction === type || faction === "조우") return type;
    if (faction === "히어로" && (type === "히어로" || type === "일상")) return type;
    return type ? type + " · " + faction : faction;
  }
  // 인쇄 공격/암약 보너스(장착 카드 +1 아이콘) — 본문에 없어 본문 바로 밑에
  // 본문보다 크게 박고, 키워드 설명이 맨 아래로 간다. 공격 빨강, 암약 파랑.
  function statBonusHtml(c) {
    if (!c) return "";
    var parts = [];
    if (num(c.atkBonus)) parts.push('<span class="sb-atk">공격 ' +
      (num(c.atkBonus) > 0 ? "+" : "") + num(c.atkBonus) + "</span>");
    if (num(c.schBonus)) parts.push('<span class="sb-sch">암약 ' +
      (num(c.schBonus) > 0 ? "+" : "") + num(c.schBonus) + "</span>");
    return parts.length ? '<div class="statbonus">' + parts.join(" · ") + "</div>" : "";
  }
  // 영웅 상세 — 인게임이 아니므로 일상·히어로 두 면 모두 활성(밝은 헤더/텍스트)으로 표시한다.
  function heroDetailHtml(h) {
    if (!h) return "";
    function sec(label, name, stats, text, traits) {
      return '<div class="idsec active"><b>' + esc(label) + " — " + esc(name || h.ko || "") + "</b>" +
        (stats ? '<span class="mu-sm"> ' + esc(stats) + "</span>" : "") +
        (traits ? '<span class="mu-traits">' + esc(traits) + "</span>" : "") +
        (text ? '<p class="peektext">' + plainText(text) + "</p>" : "") +
        keywordGlossHtml(text) + "</div>";
    }
    return sec("일상", h.alterName, h.alterStats, h.alterText, h.alterTraits) +
      sec("히어로", h.heroName, h.heroStats, h.heroText, h.heroTraits);
  }

  function marketAllCards() {
    var c = M.campaign || {};
    var list = (c.market || []).slice();
    (c.seats || []).forEach(function (s) {
      (s.owned || []).forEach(function (o) { if (o && typeof o === "object") list.push(o); });
    });
    return list;
  }

  // v3.17.20 (2026-12-29) — 카드에 인쇄된 아이콘 이름(보드 아이콘과 같은 순서: 수렁·위기·가속·증폭).
  function cardIconNames(c) {
    if (!c) return [];
    var names = [];
    if (num(c.hazard) > 0) names.push("수렁");
    if (c.crisis) names.push("위기");
    if (num(c.accel) > 0) names.push("가속");
    if (num(c.amplify) > 0) names.push("증폭");
    return names;
  }
  function iconNamesHtml(c) {
    var names = cardIconNames(c);
    if (!names.length) return "";
    var map = { "수렁": "symbols/sym_quagmire", "위기": "symbols/sym_crisis", "가속": "symbols/sym_acceleration", "증폭": "symbols/sym_amplify" };
    return '<span class="psyms" aria-label="아이콘 ' + esc(names.join(", ")) + '">' +
      names.map(function (n) {
        return '<span class="psym"><img class="sym-ico" src="' + uiSrc(map[n]) + '" alt="">' + esc(n) + "</span>";
      }).join("") + "</span>";
  }

  function showMarketPeek(code) {
    var list = marketAllCards();
    var m = null;
    for (var i = 0; i < list.length; i++) if (list[i].code === code) m = list[i];
    if (!m) return;
    var html = '<div class="peekwrap">' +
      '<span class="bigart">' + cimg(code, "ct") + '</span>' +
      '<div class="peekinfo"><b>' + esc(m.name) + '</b>' +
      '<span class="mu-sm">' + esc((m.type || "") + " · 유닛 " + num(m.cost)) + '</span>' +
      (m.traits ? '<span class="mu-traits">' + esc(m.traits) + '</span>' : "") +
      iconNamesHtml(m) +
      (m.text ? '<p class="peektext">' + plainText(m.text) + '</p>' : "") +
      statBonusHtml(m) + keywordGlossHtml(m.text, cardIconNames(m)) +
      '</div></div>';
    // 카드 상세는 닫기 버튼 없이 창을 다시 탭하면 꺼진다(2026-12-17).
    layer.insertAdjacentHTML("beforeend", modalBox(m.name, html, "", "detailmodal"));
  }

  function showCardPeek(code) {
    var c = findCard(code);
    if (!c) return;
    var html = '<div class="peekwrap">' +
      '<span class="bigart">' + cimg(code, "ct") + '</span>' +
      '<div class="peekinfo"><b>' + esc(c.name) + '</b>' +
      '<span class="mu-sm">' + esc(typeFactionLine(c)) + (c.cost >= 0 ? " · 비용 " + c.cost : "") + '</span>' +
      (c.traits ? '<span class="mu-traits">' + esc(c.traits) + '</span>' : "") +
      (c.sub ? '<span class="mu-sm">' + esc(c.sub) + '</span>' : "") +
      ((c.res || []).length ? '<span class="rs">' + c.res.map(dres).join("") + '</span>' : "") +
      iconNamesHtml(c) +
      (c.text ? '<p class="peektext">' + plainText(c.text) + '</p>' : "") +
      statBonusHtml(c) +
      (c.count ? '<span class="mu-gold">덱에 ' + num(c.count) + '장</span>' : "") +
      keywordGlossHtml(c.text, cardIconNames(c)) +
      '</div></div>';
    // 카드 상세는 닫기 버튼 없이 창을 다시 탭하면 꺼진다(2026-12-17).
    layer.insertAdjacentHTML("beforeend", modalBox(c.name, html, "", "detailmodal"));
  }


  // ── 롱프레스 카드 상세(덱 빌더) ──────────────────────────────────────────
  // 꾹 누르면 포인터 우상단과 상세창 좌하단이 맞닿게 띄우고(화면 밖이면 경계
  // 안쪽으로만 보정), 움직여도 따라가지 않으며, 떼면(pointerup/cancel) 즉시
  // 사라진다. 롱프레스 뒤에 따라오는 클릭(담기/빼기)은 억제한다.
  var lp = { timer: 0, id: null, x: 0, y: 0, code: "", shown: false, suppressUntil: 0 };

  function lpHide() {
    if (lp.timer) { clearTimeout(lp.timer); lp.timer = 0; }
    lp.shown = false;
    var el = root.querySelector(".lpdetail");
    if (el) el.remove();
  }

  function lpShow(code, x, y, kind) {
    var inner = "";
    if (kind === "hero") {
      var h = heroOf(code);
      if (!h) return;
      inner = '<div class="lprow"><span class="bigart">' + cimg(h.code, "ct") + '</span>' +
        '<div class="peekinfo"><b>' + esc(h.ko) + '</b>' + heroDetailHtml(h) + '</div></div>';
    } else if (kind === "market") {
      var list = marketAllCards();
      var m = null;
      for (var i = 0; i < list.length; i++) if (list[i].code === code) m = list[i];
      if (!m) return;
      inner = '<div class="lprow"><span class="bigart">' + cimg(code, "ct") + '</span>' +
        '<div class="peekinfo"><b>' + esc(m.name) + '</b>' +
        '<span class="mu-sm">' + esc((m.type || "") + " · 유닛 " + num(m.cost)) + '</span>' +
      (m.traits ? '<span class="mu-traits">' + esc(m.traits) + '</span>' : "") +
        iconNamesHtml(m) +
        (m.text ? '<p class="peektext">' + plainText(m.text) + '</p>' : "") +
        statBonusHtml(m) + keywordGlossHtml(m.text, cardIconNames(m)) + '</div></div>';
    } else {
      var c = findCard(code);
      if (!c) return;
      inner = '<div class="lprow"><span class="bigart">' + cimg(code, "ct") + '</span>' +
        '<div class="peekinfo"><b>' + esc(c.name) + '</b>' +
        '<span class="mu-sm">' + esc(typeFactionLine(c)) +
        (c.cost >= 0 ? " · 비용 " + c.cost : "") + '</span>' +
        (c.traits ? '<span class="mu-traits">' + esc(c.traits) + '</span>' : "") +
      (c.sub ? '<span class="mu-sm">' + esc(c.sub) + '</span>' : "") +
        ((c.res || []).length ? '<span class="rs">' + c.res.map(dres).join("") + '</span>' : "") +
        iconNamesHtml(c) +
        (c.text ? '<p class="peektext">' + plainText(c.text) + '</p>' : "") +
        statBonusHtml(c) + keywordGlossHtml(c.text, cardIconNames(c)) + '</div></div>';
    }
    lpHide();
    var el = document.createElement("div");
    el.className = "lpdetail";
    el.innerHTML = inner;
    root.appendChild(el);
    var m = 6;
    var w = el.offsetWidth, h = el.offsetHeight;
    el.style.left = Math.max(m, Math.min(x, window.innerWidth - w - m)) + "px";
    el.style.top = Math.max(m, Math.min(y - h, window.innerHeight - h - m)) + "px";
    el.classList.add("on");
    lp.shown = true;
  }

  root.addEventListener("pointerdown", function (e) {
    if (e.button != null && e.button > 0) return;
    var el = e.target.closest ? e.target.closest("[data-longpeek],[data-heropeek],[data-mktpeek]") : null;
    if (!el) return;
    lpHide();
    lp.id = e.pointerId;
    lp.x = e.clientX; lp.y = e.clientY;
    lp.kind = el.hasAttribute("data-heropeek") ? "hero" : el.hasAttribute("data-mktpeek") ? "market" : "card";
    lp.code = el.getAttribute("data-heropeek") || el.getAttribute("data-mktpeek") || el.getAttribute("data-longpeek");
    lp.timer = setTimeout(function () {
      lp.timer = 0;
      lpShow(lp.code, lp.x, lp.y, lp.kind);
    }, 350);
  });

  window.addEventListener("pointermove", function (e) {
    if (lp.id !== e.pointerId || !lp.timer) return;
    // 뜨기 전에 움직이면 스크롤로 보고 취소한다. 뜬 뒤에는 고정(따라가지 않음).
    if (Math.abs(e.clientX - lp.x) > 10 || Math.abs(e.clientY - lp.y) > 10) {
      clearTimeout(lp.timer);
      lp.timer = 0;
    }
  });

  function lpEnd(e, suppress) {
    if (lp.id !== e.pointerId) return;
    var wasShown = lp.shown;
    lpHide();
    lp.id = null;
    if (suppress && wasShown) lp.suppressUntil = Date.now() + 500;
  }
  window.addEventListener("pointerup", function (e) { lpEnd(e, true); });
  window.addEventListener("pointercancel", function (e) { lpEnd(e, false); });

  root.addEventListener("click", function (e) {
    if (Date.now() < lp.suppressUntil) {
      lp.suppressUntil = 0;
      e.stopPropagation();
      e.preventDefault();
    }
  }, true);

  root.addEventListener("contextmenu", function (e) {
    if (e.target.closest && e.target.closest("[data-longpeek],[data-heropeek],[data-mktpeek]")) e.preventDefault();
  });
  root.addEventListener("dragstart", function (e) {
    if (e.target.closest && e.target.closest("[data-longpeek],[data-heropeek],[data-mktpeek]")) e.preventDefault();
  });

  // ── MarvelCDB 덱 가져오기(주소/ID 또는 덱 텍스트) ───────────────────────
  // 클립보드 자동 붙여넣기 — 창을 열 때 복사해 둔 텍스트가 있으면 채운다.
  // iOS WKWebView(mc-app://)에서는 navigator.clipboard 가 없을 수 있어
  // 네이티브 브릿지(clipboardRead → UIPasteboard)로 폴백한다. 다른 앱에서
  // 복사한 내용은 iOS 가 붙여넣기 허용 프롬프트를 띄울 수 있다(시스템 동작).
  // 자동으로는 입력칸이 비었거나, 클립보드가 덱 주소/텍스트로 보일 때만
  // 교체해 손으로 고친 내용을 덮지 않는다. "붙여넣기" 버튼은 항상 교체한다.
  function looksLikeDeck(t) {
    t = String(t || "").trim();
    if (!t) return false;
    if (/marvelcdb\.com\/(decklist|deck)\/view\//i.test(t)) return true;
    if (/^\d{3,}$/.test(t)) return true;
    return /(^|\n)\s*\d+\s*x\s+\S/.test(t);
  }
  function applyClipboard(text, force, before) {
    var ta = $("#mcdbInput");
    if (!ta || M.modal !== "import") return false;
    text = String(text == null ? "" : text);
    if (!text.trim()) {
      if (force) setImportStatus("클립보드에 복사한 텍스트가 없습니다.");
      return false;
    }
    if (!force) {
      if (before != null && ta.value !== before) return false;   // 그새 직접 입력했으면 덮지 않음
      if (ta.value.trim() && !(looksLikeDeck(text) && text.trim() !== ta.value.trim())) return false;
    }
    ta.value = text;
    M.importText = text;
    setImportStatus("클립보드에서 붙여넣었습니다.");
    return true;
  }
  function setImportStatus(msg) {
    M.importStatus = msg;
    var st = $("#mcdbStatus");
    if (st) st.textContent = msg;
  }
  function requestClipboard(force) {
    var ta = $("#mcdbInput");
    var before = ta ? ta.value : "";
    function nativeFallback() {
      if (live) { M.clipForce = !!force; M.clipBefore = before; send({ cmd: "clipboardRead", force: force ? 1 : 0 }); return; }
      if (force) setImportStatus("자동 붙여넣기를 사용할 수 없습니다. 입력칸을 길게 눌러 붙여넣으세요.");
    }
    if (navigator.clipboard && navigator.clipboard.readText) {
      navigator.clipboard.readText().then(function (t) {
        if (!applyClipboard(t, force, before) && !String(t || "").trim()) nativeFallback();
      }, nativeFallback);
    } else nativeFallback();
  }
  function renderImport() {
    var html = '<p class="mu-sm">덱 주소(marvelcdb.com/decklist/view/… 또는 /deck/view/…)나 덱 ID 숫자를 넣거나,' +
      ' 덱 텍스트(첫 줄에 영웅 이름, 그 아래 “2x 카드이름” 줄)를 붙여넣으세요.</p>' +
      '<textarea id="mcdbInput" placeholder="https://marvelcdb.com/decklist/view/12345&#10;또는&#10;스파이더맨&#10;2x 웹슈터" spellcheck="false"></textarea>' +
      '<p class="mcdbStatus" id="mcdbStatus">' + esc(M.importStatus || "") + '</p>';
    layer.insertAdjacentHTML("beforeend", modalBox("MarvelCDB 덱 불러오기", html,
      '<button data-act="closemodal">닫기</button>' +
      '<button data-act="importpaste">붙여넣기</button>' +
      '<button class="ok" data-act="importok">불러오기</button>', "importmodal"));
    var ta = $("#mcdbInput");
    if (ta) {
      ta.value = M.importText || "";
      // 자동 포커스 때 iOS 가 입력칸을 보이려고 화면을 위로 미는 것을
      // 줄인다. 그래도 밀리면 kbApply 의 --kboff 보상이 받는다.
      try { ta.focus({ preventScroll: true }); } catch (e) { ta.focus(); }
      // 복사해 둔 덱 주소/텍스트가 있으면 저절로 채운다. 키보드·프롬프트가
      // 겹치지 않게 살짝 늦추고, 그새 창을 닫았으면 아무것도 하지 않는다.
      setTimeout(function () { if (M.modal === "import") requestClipboard(false); }, 250);
    }
  }

  function renderReward() {
    var p = M.data ? M.data.progress : null;
    var list = (p && p.pendingChoices) || [];
    if (!list.length) { M.modal = null; return; }
    var g = list[0];
    // 제목만 두고 후보 영웅 카드 커팅을 보여 준다(2026-12-17). 탭=해금 선택,
    // 꾹 누르면 영웅 상세(data-heropeek). 나중에 버튼 없이 반드시 고른다 —
    // 이 창에서 비정상 종료되면 다음 실행 때 첫 번째 후보가 자동 해금된다.
    var html = '<div class="list"><div class="hero-pick">' +
      (g.heroes || []).map(function (h) {
        var hero = heroOf(h.key) || {};
        var code = h.code || hero.code || "";
        return '<button class="reward-hero" data-act="pickreward" data-pack="' + esc(g.pack) +
          '" data-key="' + esc(h.key) + '" data-heropeek="' + esc(h.key) +
          '" aria-label="' + esc(h.ko) + '">' +
          '<span class="reward-card"><span class="crop">' +
          '<span class="ctop">' + cimg(code, "ct") + '</span>' +
          '<span class="cbot">' + cimg(code, "ct") + '</span></span></span>' +
          '<span class="reward-name">' + esc(h.ko) + '</span>' +
          (h.sub ? '<span class="reward-sub">' + esc(h.sub) + '</span>' : '') +
          '</button>';
      }).join("") + '</div></div>';
    layer.insertAdjacentHTML("beforeend", modalBox("영웅 해금!", html, "", "rewardmodal"));
  }

  function renderConfirm(title, msg, okLabel, act, danger, narrow) {
    var html = '<p>' + esc(msg) + '</p>';
    layer.insertAdjacentHTML("beforeend", modalBox(title, html,
      '<button data-act="closemodal">취소</button>' +
      '<button class="' + (danger ? "danger" : "ok") + '" data-act="' + act + '">' + esc(okLabel) + '</button>',
      narrow ? "narrow" : ""));
  }

  function closeModal() {
    M.modal = null;
    M.marketSel = null;
    var m = $(".modal");
    if (m) m.remove();
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  렌더 진입
  // ══════════════════════════════════════════════════════════════════════════
  function render() {
    lpHide();
    if (!M.open) return;
    // 게임 내 옵션(볼륨만)은 메뉴 데이터 없이도 바로 띄운다.
    if (M.inGameOptions && M.screen === "options") return renderOptions();
    if (!M.data) {
      layer.innerHTML = '<div class="screen"><div class="bgveil"></div>' +
        '<div style="margin:auto;color:var(--mut);font-size:calc(var(--u)*12);font-weight:800">불러오는 중…</div></div>';
      return;
    }
    switch (M.screen) {
      case "setup": return renderSetup();
      case "deckSetup": return renderDeckSetup();
      case "deckList": return renderDeckList();
      case "deckEditor": return renderDeckEditor();
      case "options": return renderOptions();
      default: return renderTitle();
    }
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  열기 / 닫기
  // ══════════════════════════════════════════════════════════════════════════
  function open() {
    M.open = true;
    M.inGameOptions = false;
    M.screen = "title";
    M.modal = null;
    M.marketSel = null;
    root.classList.remove("ingame-options-root");
    root.classList.add("on");
    document.body.classList.add("in-menu");
    render();
    if (live) send({ cmd: "menu", hero: M.hero || "" });
    else { M.data = window.MC_PREVIEW_MENU || null; afterMenu(); }
  }

  function hide() {
    lpHide();
    M.open = false;
    M.inGameOptions = false;
    M.marketSel = null;
    root.classList.remove("on");
    root.classList.remove("ingame-options-root");
    document.body.classList.remove("in-menu");
  }

  function afterMenu() {
    if (!M.data) return;
    if (!M.hero || !heroOf(M.hero) || !(heroOf(M.hero) || {}).unlocked) {
      M.hero = M.data.hero || ((unlockedHeroes()[0] || {}).key || "");
    }
    if (M.mode === 2 && (!M.hero2 || !(heroOf(M.hero2) || {}).unlocked)) {
      var other = unlockedHeroes().filter(function (h) { return h.key !== M.hero; })[0];
      M.hero2 = other ? other.key : M.hero;
    }
    var list = openScenarios();
    var cur = scenOf(M.scenario);
    if (!cur || !cur.open) {
      // 2026-12-26 — 캠페인 완료 후 자동 초기화됐으면 같은 캠페인의 열린 단계
      // (1단계)를 먼저 고른다. 진행 중이면 다음 차례가 열린 단계다.
      var pick = null;
      if (cur && cur.campaign && cur.campKey) {
        var sameCamp = list.filter(function (s) { return s.campaign && s.campKey === cur.campKey; });
        sameCamp.sort(function (a, b) { return (a.order || 0) - (b.order || 0); });
        pick = sameCamp[0] || null;
      }
      if (!pick) pick = defaultScenarioFor(M.hero) || list[0];
      if (pick) { M.scenario = pick.key; M.module = pick.recommend || ""; M.mainScheme1 = ""; M.mainScheme2 = ""; }
    } else if (!M.module) {
      M.module = cur.recommend || "";
    }
    ensureMainScheme(scenOf(M.scenario));
    ensureMods(scenOf(M.scenario));
    applyLockedDifficulty(scenOf(M.scenario));
    var p = M.data.progress;
    if (p && p.pendingChoices && p.pendingChoices.length && M.screen === "title") M.modal = "reward";
    render();
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  동작
  // ══════════════════════════════════════════════════════════════════════════
  function beginSetup(mode) {
    M.mode = mode;
    M.player = 0;
    M.pickTurn = 0;
    M.deckPick = [null, null];
    if (mode === 2) {
      if (!M.hero2 || M.hero2 === M.hero || !(heroOf(M.hero2) || {}).unlocked) {
        var one = unlockedHeroes().filter(function (h) { return h.key !== M.hero; })[0];
        M.hero2 = one ? one.key : M.hero;
      }
    }
    M.screen = "setup";
    M.modal = null;
    render();
    // 시나리오 선택 진입 때마다 클리어 기록·캠페인 진행을 다시 읽는다(2026-12-23).
    // 캠페인 깨고 메인으로 나갔다 들어오면 선택은 그대로인데 반영이 안 돼,
    // 다른 영웅을 눌렀다 돌아와야 했던 문제 — 그때만 scenarios를 다시 받았기 때문.
    refreshScenarios(M.hero);
  }

  function pickHero(key) {
    if (M.mode === 2) {
      // 듀오 캠페인 — 2P 영웅은 1P 기준으로 고정된 찍만 쓸 수 있다(2026-12-31).
      var fixed2 = campaignDuoLock(scenOf(M.scenario));
      if (fixed2) {
        var target0 = M.pickTurn === 1 ? 1 : 0;
        if (target0 === 1 && key !== fixed2) {
          toast("듀오 캠페인은 1P 기준으로 2P 영웅이 고정되어 있습니다.");
          return;
        }
        if (target0 === 0 && key === fixed2) {
          toast("2P로 고정된 영웅입니다. 다른 영웅을 골라 주세요.");
          return;
        }
      }
      // 듀오 — 탭 대신 '누를 때마다 1P → 2P → 1P …' 순서로 들어간다.
      var target = M.pickTurn === 1 ? 1 : 0;
      var otherKey = target === 0 ? M.hero2 : M.hero;
      if (key === otherKey) {
        toast((target === 0 ? "2P" : "1P") + "가 이미 고른 영웅입니다. 다른 영웅을 골라 주세요.");
        return;
      }
      if (target === 0) {
        if (M.hero !== key) { M.hero = key; M.deckPick = [null, null]; }
      } else {
        if (M.hero2 !== key) { M.hero2 = key; M.deckPick = [null, null]; }
      }
      M.pickTurn = 1 - target;
      if (target === 0) refreshScenarios(M.hero);
      else render();
      return;
    }
    M.hero = key;
    M.deckPick = [null, null];
    refreshScenarios(key);
  }

  function refreshScenarios(heroKey) {
    if (live) { send({ cmd: "scenarios", hero: heroKey }); return; }
    afterMenu();
  }

  function pickScenario(key) {
    var s = scenOf(key);
    if (!s) return;
    if (!s.open) { toast(s.why || "잠긴 시나리오입니다."); return; }
    if (s.camp && s.camp.done) { toast("이미 클리어한 캠페인입니다."); return; }
    M.scenario = key;
    // 다른 시나리오로 옮기면 전용 난이도 버튼이 사라지고 선택은 스탠다드로 이동한다.
    normalizeDifficulty(key);
    // 캠페인 고정 난이도가 있으면 선택 표시를 그쪽으로 저절로 이동시킨다.
    applyLockedDifficulty(s);
    M.module = s.recommend || "";
    M.mods = [];
    M.mainScheme1 = ""; M.mainScheme2 = "";
    ensureMainScheme(s);
    ensureMods(s);
    applyCampaignDuoLock(s);   // 듀오 캠페인 — 1P 기준 2P 영웅 고정(2026-12-31)
    render();
  }

  function randomModule() {
    var sc = scenOf(M.scenario);
    if (!sc) return;
    if (M.modMode !== "single") {
      M.mods = randomModules(sc, multiMin(sc));
      M.module = M.mods.length ? M.mods[0] : "";
      render();
      return;
    }
    var list = modulesFor(sc).filter(function (m) { return m.key !== M.module; });
    if (!list.length) return;
    M.module = list[Math.floor(Math.random() * list.length)].key;
    render();
  }

  function goDeckSetup() {
    var sc = scenOf(M.scenario);
    if (!canProceed(sc)) { toast(setupNote(sc)); return; }
    if (M.mode === 2 && M.hero === M.hero2) { toast("두 플레이어는 서로 다른 영웅을 골라 주세요."); return; }
    M.screen = "deckSetup";
    render();
  }

  function startGame() {
    var sc = scenOf(M.scenario);
    if (!canProceed(sc)) { toast(setupNote(sc)); return; }
    var req = {
      cmd: "start",
      scenario: M.scenario,
      hero: M.hero,
      difficulty: M.difficulty,
      module: M.module,
      players: M.mode,
      decks: [deckPickOf(0), deckPickOf(1)]
    };
    if (M.modMode !== "single" && M.mods.length) req.modules = M.mods.slice();
    if (M.extraMods.length) req.extraModules = M.extraMods.slice();
    if (M.standardII) req.standardII = true;
    if (M.expertII) req.expertII = true;
    if (sc && sc.cwMain) { req.mainScheme1 = M.mainScheme1; req.mainScheme2 = M.mainScheme2; }
    if (M.mode === 2) req.hero2 = M.hero2;
    // 새 판 셋업 선택창이 먼저 떠도 직전 판 영웅·손패가 뒤에 남지 않게 보드를 비운다.
    if (window.MCResetBoardForNewGame) window.MCResetBoardForNewGame();
    send(req);
    if (!live) { hide(); if (window.MCPreviewStart) window.MCPreviewStart(); }
  }

  function openDeckList(from) {
    M.deckReturn = from || "deckList";
    M.screen = "deckList";
    render();
    if (live) send({ cmd: "deckList" });
  }

  function openDeckEditor(kind, key) {
    M.screen = "deckEditor";
    M.filter.view = "pool";
    M.deckHeroPick = false;
    if (kind === "open") send({ cmd: "deckOpen", path: key });
    else send({ cmd: "deckNew", hero: key || "" , aspect: M.filter.aspect });
    render();
  }

  function deckCommand(o) {
    var f = {
      aspect: M.filter.aspect, type: M.filter.type, cost: M.filter.cost,
      res: M.filter.res, wave: M.filter.wave, q: M.filter.q || "", view: M.filter.view
    };
    for (var k in f) o[k] = f[k];
    send(o);
  }

  // ══════════════════════════════════════════════════════════════════════════
  //  클릭 처리(위임)
  // ══════════════════════════════════════════════════════════════════════════
  // 카드 상세(detailmodal)는 닫기 버튼 없이 창을 다시 탭하면 꺼진다(2026-12-17).
  // 정보 칸 스크롤 드래그로는 꺼지지 않게 최대 이동·누른 시간을 보고 탭일 때만 닫는다.
  var detailTap = null;   // {id, x, y, t, moved}
  root.addEventListener("pointerdown", function (e) {
    if (e.target.closest && e.target.closest(".modal.detailmodal"))
      detailTap = { id: e.pointerId, x: e.clientX, y: e.clientY, t: Date.now(), moved: false };
  });
  root.addEventListener("pointermove", function (e) {
    if (detailTap && e.pointerId === detailTap.id &&
        (Math.abs(e.clientX - detailTap.x) > 10 || Math.abs(e.clientY - detailTap.y) > 10))
      detailTap.moved = true;
  });
  root.addEventListener("pointercancel", function () { detailTap = null; });

  root.addEventListener("click", function (e) {
    if (e.target.closest && e.target.closest(".modal.detailmodal")) {
      var tap = detailTap;
      detailTap = null;
      if (e.target.closest("button")) return;
      if (tap && (tap.moved || Date.now() - tap.t > 600)) return;   // 스크롤 드래그·길게 누르기
      if (window.MCSound) MCSound.play("Click");
      // 상세 탭 모달만 닫는다 — 2026-12-29: 예전 closeModal() 은 layer 의 첫 .modal(마켓 모달)을
      // 지워 버려, 상세를 닫으면 마켓이 사라지고 상세가 남았다(두 창이 겹쳤을 때).
      var dm = e.target.closest(".modal.detailmodal");
      if (dm) dm.remove();
      e.stopPropagation();
      return;
    }
    var el = e.target.closest ? e.target.closest("[data-act]") : null;
    if (!el) return;
    var act = el.getAttribute("data-act");
    if (window.MCSound) MCSound.play("Click");
    if (act === "modalback") { if (M.modal !== "reward") closeModal(); return; }
    if (act === "modalstop") { e.stopPropagation(); return; }

    switch (act) {
      case "multi": if (window.MCMulti) window.MCMulti.openMulti(); break;
      case "multi-menu": toggleMultiModes(); break;
      case "multi-create": if (window.MCMulti) window.MCMulti.openMulti("create"); break;
      case "multi-join": if (window.MCMulti) window.MCMulti.openMulti("join"); break;
      case "start-menu": toggleModes(); break;
      case "mode": beginSetup(Number(el.getAttribute("data-mode")) || 1); break;
      case "deckbuilder": openDeckList("deckList"); break;
      case "options": M.inGameOptions = false; root.classList.remove("ingame-options-root"); M.screen = "options"; M.modal = null; render(); break;
      case "reward": M.modal = "reward"; renderReward(); break;
      case "pickreward":
        send({ cmd: "chooseHero", pack: el.getAttribute("data-pack"), hero: el.getAttribute("data-key") });
        closeModal();
        break;
      case "closemodal": closeModal(); break;

      case "dlallcache": send({ cmd: "downloadAllImages" }); break;
      case "cancelcache": send({ cmd: "cancelDownloadAllImages" }); break;
      case "clearcache": send({ cmd: "clearImageCache" }); break;
      case "back-title":
        if (multiView() && window.MCMulti && window.MCMulti.leaveRoom) { window.MCMulti.leaveRoom(); break; }
        if (M.inGameOptions) { M.inGameOptions = false; hide(); break; }
        M.screen = "title"; M.modal = null; render(); break;
      case "back-setup":
        if (multiView() && window.MCMulti && window.MCMulti.setupBack) { window.MCMulti.setupBack(); break; }
        M.screen = "setup"; M.modal = null; render(); break;
      case "back-decklist": openDeckList(M.deckReturn); break;
      case "multi-leave": if (window.MCMulti && window.MCMulti.leaveRoom) window.MCMulti.leaveRoom(); break;
      case "multi-noop": break;
      case "multi-ready": if (multiView() && window.MCMulti && window.MCMulti.setupReadyToggle) window.MCMulti.setupReadyToggle(); break;
      case "multi-role": if (multiView() && window.MCMulti) window.MCMulti.setupAct({ t: "setup.role", key: el.getAttribute("data-key") }); break;

      case "player": M.player = Number(el.getAttribute("data-i")) || 0; render(); break;
      case "hero":
        if (multiView()) { if (window.MCMulti) window.MCMulti.setupAct({ t: "setup.hero", key: el.getAttribute("data-key") }); break; }
        pickHero(el.getAttribute("data-key")); break;
      case "diff": {
        if (multiView()) { if (window.MCMulti) window.MCMulti.setupAct({ t: "setup.difficulty", d: el.getAttribute("data-d") }); break; }
        var lockedD = lockedDifficulty(scenOf(M.scenario));
        var wantD = el.getAttribute("data-d");
        if (!lockedD || diffExpertBase(wantD) === (lockedD === "expert")) M.difficulty = wantD;
        render(); break;
      }
      case "scenario":
        if (multiView()) { if (window.MCMulti) window.MCMulti.setupAct({ t: "setup.scenario", key: el.getAttribute("data-key") }); break; }
        pickScenario(el.getAttribute("data-key")); break;
      case "module":
        if (multiView()) { if (window.MCMulti) window.MCMulti.setupAct({ t: "setup.module", key: el.getAttribute("data-key") }); break; }
        M.module = el.getAttribute("data-key"); render(); break;
      case "mainscheme1":
        if (multiView()) { if (window.MCMulti) window.MCMulti.setupAct({ t: "setup.mainscheme", stage: 1, code: el.getAttribute("data-key") }); break; }
        M.mainScheme1 = el.getAttribute("data-key"); render(); break;
      case "mainscheme2":
        if (multiView()) { if (window.MCMulti) window.MCMulti.setupAct({ t: "setup.mainscheme", stage: 2, code: el.getAttribute("data-key") }); break; }
        M.mainScheme2 = el.getAttribute("data-key"); render(); break;
      case "modtoggle":
        if (multiView()) { if (window.MCMulti) window.MCMulti.setupAct({ t: "setup.modToggle", key: el.getAttribute("data-key") }); break; }
        toggleMod(el.getAttribute("data-key")); break;
      case "extratoggle": {
        var ek = el.getAttribute("data-key");
        var ei = M.extraMods.indexOf(ek);
        if (ei >= 0) M.extraMods.splice(ei, 1); else M.extraMods.push(ek);
        render(); break;
      }
      case "repltoggle": {
        if (el.getAttribute("data-key") === "standard_ii") M.standardII = !M.standardII;
        else M.expertII = !M.expertII;
        render(); break;
      }
      case "randommods": randomModule(); break;
      case "random": randomModule(); break;
      case "campaign":
        if (multiView()) { if (window.MCMulti && window.MCMulti.setupToggleCampaign) window.MCMulti.setupToggleCampaign(); break; }
        M.modal = "campaign";
        M.marketSel = null;
        send({ cmd: "campaign", hero: M.hero, scenario: M.scenario });
        break;
      case "campaignreset": {
        // 캠페인 초기화 — PC판과 같이 확인창을 먼저 띄우고, 확인해야 진행도를 되돌린다(2026-12-31).
        // 모바일에는 이 버튼이 아예 없어 진행이 꼬였을 때 되돌릴 길이 없었다.
        if (multiView()) { toast("멀티에서는 호스트가 캠페인을 관리합니다."); break; }
        var rsc = scenOf(M.scenario);
        if (!campaignHasProgress(rsc)) { toast("초기화할 캠페인 진행이 없습니다."); break; }
        M.modal = "confirm";
        renderConfirm("캠페인 초기화",
          rsc.ko + " 캠페인의 진행도와 듀오 영웅 짝을 지우고 처음 상태로 되돌립니다.\n" +
          "(캠페인 모드와 빌런 난이도도 처음부터 다시 정합니다. 시나리오 클리어 기록은 남습니다.)",
          "초기화", "campresetok", true);
        break;
      }
      case "campresetok":
        closeModal();
        send({ cmd: "campaignReset", hero: M.hero, scenario: M.scenario, order: 1 });
        break;
      case "market":
        // 이름 옆 마켓 버튼 — 그 GMW 시나리오 기준으로 마켓(캠페인) 창을 연다.
        M.modal = "campaign";
        M.marketSel = null;
        send({ cmd: "campaign", hero: M.hero, scenario: el.getAttribute("data-key") || M.scenario });
        break;
      case "next":
        if (multiView()) { if (window.MCMulti && window.MCMulti.setupNext) window.MCMulti.setupNext(); break; }
        goDeckSetup(); break;
      case "pickdeck":
        if (multiView()) { if (window.MCMulti && window.MCMulti.setupDeck) window.MCMulti.setupDeck(el.getAttribute("data-path") || ""); break; }
        M.deckPick[Number(el.getAttribute("data-i")) || 0] = el.getAttribute("data-path") || "";
        render();
        break;
      case "gostart":
        if (multiView()) { if (window.MCMulti && window.MCMulti.startGameHost) window.MCMulti.startGameHost(); break; }
        startGame(); break;

      case "decknew": M.deckReturn = M.screen; openDeckEditor("new", ""); break;
      case "deckopen": openDeckEditor("open", el.getAttribute("data-path")); break;
      case "deckdel":
        M.modal = "confirm";
        renderConfirm("덱 삭제", "이 덱을 삭제할까요?", "삭제", "deckdelok", false, true);
        M.pendingDelete = el.getAttribute("data-path");
        break;
      case "deckdelok":
        send({ cmd: "deckDelete", path: M.pendingDelete || "" });
        M.pendingDelete = "";
        closeModal();
        break;
      case "decksave":
        var nm = $("#deckName");
        if (nm) send({ cmd: "deckName", name: nm.value });
        send({ cmd: "deckSave" });
        break;
      case "aspect": {
        var aspectKey = el.getAttribute("data-key");
        var deckNow = M.deckState && M.deckState.deck;
        var removes = deckNow && deckNow.aspectSwitchRemoves
          ? num(deckNow.aspectSwitchRemoves[aspectKey]) : 0;
        if (removes > 0) {
          // 다른 성향 탭 — 확인창을 띄우고, 수락하면 기존 성향 카드를 빼고 바꾼다.
          // 취소하면 탭도 덱도 그대로다(2026-12-26).
          var aspectKo = { justice: "정의", leadership: "지휘", aggression: "공격",
            protection: "보호", pool: "Pool" }[aspectKey] || aspectKey;
          M.pendingAspect = aspectKey;
          M.pendingAddCode = "";
          M.modal = "confirm";
          renderConfirm("성향 변경",
            "성향을 " + josaEuro(aspectKo) + " 변경하시겠습니까?\n기존 성향 카드 " + removes + "장이 제거됩니다.",
            "변경", "switchaspect");
          break;
        }
        M.filter.aspect = aspectKey;
        deckCommand({ cmd: "deck" });
        break;
      }
      case "switchaspect": break;   // 아래(확인창 처리)에서 따로 다룬다
      case "filter":
        M.filter[el.getAttribute("data-kind")] = el.getAttribute("data-val");
        deckCommand({ cmd: "deck" });
        break;
      case "deckview":
        M.filter.view = M.filter.view === el.getAttribute("data-view") ? "pool" : el.getAttribute("data-view");
        deckCommand({ cmd: "deck" });   // 공용 풀 데이터는 응답으로 받아 그린다
        break;
      case "deckheropick": M.deckHeroPick = !M.deckHeroPick; render(); break;
      case "deckhero":
        M.deckHeroPick = false;
        deckCommand({ cmd: "deckSetHero", hero: el.getAttribute("data-key") });
        break;
      case "addcard":
        M.keepScroll = true;
        deckCommand({ cmd: "deckAdd", code: el.getAttribute("data-code") });
        break;
      case "removecard":
        M.keepScroll = true;
        deckCommand({ cmd: "deckRemove", code: el.getAttribute("data-code") });
        break;
      case "peek": showCardPeek(el.getAttribute("data-code")); break;
      case "mcdb":
        M.modal = "import";
        M.importStatus = "";
        renderImport();
        break;
      case "importpaste":
        requestClipboard(true);
        break;
      case "importok":
        var ta = $("#mcdbInput");
        M.importText = ta ? ta.value : "";
        M.importStatus = "불러오는 중… (인터넷 연결이 필요합니다)";
        var st = $("#mcdbStatus");
        if (st) st.textContent = M.importStatus;
        send({ cmd: "deckImport", input: M.importText });
        break;
      case "campselect": {
        // 카드 탭 = 구매가 아니라 선택(2026-12-29). 같은 카드를 다시 누르면 선택 해제.
        var scode = el.getAttribute("data-code"), splayer = Number(el.getAttribute("data-player")) || 0;
        var scan = el.getAttribute("data-can") === "1";
        var same = !!(M.marketSel && M.marketSel.code === scode && M.marketSel.player === splayer);
        M.marketSel = same ? null : { code: scode, player: splayer, cost: Number(el.getAttribute("data-cost")) || 0, can: scan };
        marketSelPaint();
        if (!same && !scan) toast("유닛이 부족합니다.");
        break;
      }
      case "campbuy": {
        // 모달 아래 [구매] 버튼 — 고른 카드가 있고 살 수 있을 때만 실제로 보낸다.
        if (!M.marketSel) break;
        if (!M.marketSel.can) { toast("유닛이 부족합니다."); break; }
        var bsel = M.marketSel;
        M.marketSel = null;
        marketSelPaint();
        send({ cmd: "campaignBuy", hero: M.hero, code: bsel.code, player: bsel.player });
        break;
      }
      case "campowned":
        M.showOwned = M.showOwned === (Number(el.getAttribute("data-player")) || 0) ? -1 : (Number(el.getAttribute("data-player")) || 0);
        renderCampaignRefresh();
        break;
      case "camppeek":
        showMarketPeek(el.getAttribute("data-code"));
        break;
      case "camprefund":
        send({ cmd: "campaignRefund", hero: M.hero, code: el.getAttribute("data-code"), player: Number(el.getAttribute("data-player")) || 0 });
        break;
      case "camprole":
        send({ cmd: "campaignRole", hero: M.hero, player: Number(el.getAttribute("data-player")) || 0, role: el.getAttribute("data-role") });
        break;

    }
  });

  // 검색 입력
  root.addEventListener("input", function (e) {
    if (e.target && e.target.id === "volSlider") {
      if (window.MCSound) MCSound.setVolume(Number(e.target.value));
      var vv = $("#volVal");
      if (vv) vv.textContent = e.target.value + "%";
      return;
    }
    if (!e.target || e.target.id !== "poolQ") return;
    M.filter.q = e.target.value;
    clearTimeout(M.qTimer);
    M.qTimer = setTimeout(function () { deckCommand({ cmd: "deck" }); }, 260);
  });

  // 덱 이름 · 영웅 선택창
  root.addEventListener("change", function (e) {
    if (!e.target) return;
    if (e.target.id === "deckName") { send({ cmd: "deckName", name: e.target.value }); return; }
  });

  document.addEventListener("keydown", function (e) {
    if (!M.open) return;
    if (e.key !== "Escape") return;
    if ($(".modal")) { closeModal(); return; }
    if (M.screen === "title") return;
    if (M.screen === "setup") { M.screen = "title"; render(); return; }
    if (M.screen === "deckSetup") { M.screen = "setup"; render(); return; }
    if (M.screen === "options") {
      if (M.inGameOptions) { hide(); return; }
      M.screen = "title"; render(); return;
    }
    if (M.screen === "deckEditor") { openDeckList(M.deckReturn); return; }
    if (M.screen === "deckList") { M.screen = "title"; render(); }
  });

  // ══════════════════════════════════════════════════════════════════════════
  //  브릿지 메시지
  // ══════════════════════════════════════════════════════════════════════════
  function onMessage(m) {
    if (!m) return;
    if (window.MCMulti && window.MCMulti.onMessage && window.MCMulti.onMessage(m)) return;
    switch (m.t) {
      case "menu":
        M.data = m;
        afterMenu();
        break;
      case "scenarios":
        if (M.data && m.scenarios) {
          M.data.scenarios = m.scenarios;
          M.data.hero = m.hero || M.data.hero;
          afterMenu();
        }
        break;
      case "decks":
        if (M.data) M.data.decks = m.items || [];
        if (M.screen === "deckList" || M.screen === "deckSetup") render();
        break;
      case "deck": {
        var keep = M.keepScroll;
        M.keepScroll = false;
        var ps = $("#poolScroll"), ds = $("#deckScroll");
        var pst = ps ? ps.scrollTop : 0, dst = ds ? ds.scrollTop : 0;
        M.deckState = m;
        // 덱을 열거나 영웅을 바꾼 응답의 성향 탭(덱/영웅 성향)을 따라간다.
        if (m.filter && m.filter.aspect) M.filter.aspect = m.filter.aspect;
        if (m.filter && m.filter.wave) M.filter.wave = m.filter.wave;
        if (M.screen === "deckEditor") {
          render();
          if (keep) {
            ps = $("#poolScroll"); if (ps) ps.scrollTop = pst;
            ds = $("#deckScroll"); if (ds) ds.scrollTop = dst;
          }
        }
        break;
      }
      case "deckSaved":
        if (M.data) M.data.decks = m.items || [];
        toast("저장했습니다 — " + (m.path || "").split("/").pop());
        if (M.deckReturn === "deckSetup") {
          // 저장한 덱을 그 자리에서 골라 두고 덱 선택으로 돌아간다(PC판과 같다).
          var saved = (M.data.decks || []).filter(function (d) { return d.path === m.path; })[0];
          if (saved) {
            if (M.mode === 2) {
              if (saved.hero === M.hero) M.deckPick[0] = saved.path;
              else if (saved.hero === M.hero2) M.deckPick[1] = saved.path;
            } else M.deckPick[0] = saved.path;
          }
          M.screen = "deckSetup";
          render();
          return;
        }
        M.screen = "deckList";
        render();
        break;
      case "deckBlock":
        if (m.canSwitch) {
          M.pendingAspect = m.factionKey;
          M.pendingAddCode = m.code || "";
          M.modal = "confirm";
          renderConfirm("성향 변경", m.message + "\n성향을 " + josaEuro(m.faction) + " 바꾸시겠습니까?\n기존 성향 카드가 제거됩니다.",
            "변경", "switchaspect");
        } else {
          toast(m.message || "담을 수 없습니다.");
        }
        break;
      case "campaignReset":
        // 캠페인 초기화 완료 — 뒤이어 오는 scenarios 응답으로 목록이 갱신된다.
        closeModal();
        toast(m.ok ? "캠페인을 초기화했습니다." : "캠페인을 초기화하지 못했습니다.");
        break;
      case "campaign":
        M.campaign = m;
        // closeModal 이 M.modal 을 null 로 지우므로, 캠페인 창이 열려 있으면 상태를 되돌려 둔다.
        // (그래야 구매·환불·역할 변경 응답 뒤에도 다시 그려지고, 구매 완료 때 선택이 초기화된다 — 2026-12-29)
        if (M.modal === "campaign") { closeModal(); M.modal = "campaign"; renderCampaign(); }
        break;
      case "clipboard":
        applyClipboard(m.text || "", !!(m.force || M.clipForce), M.clipBefore);
        M.clipForce = false; M.clipBefore = null;
        break;
      case "deckImport":
        M.importStatus = m.message || (m.ok ? "불러왔습니다." : "불러오지 못했습니다.");
        toast(M.importStatus);
        if (m.ok) {
          M.modal = null;
          var mm = $(".modal");
          if (mm) mm.remove();
        } else {
          var st2 = $("#mcdbStatus");
          if (st2) st2.textContent = M.importStatus;
        }
        break;
      case "imageCacheProgress":
        M.imgCache = m;
        updateImageCacheUi();
        break;
      case "heroChoice":
        if (m.ok) toast("영웅을 해금했습니다.");
        break;
      case "startFail":
        toast(m.message || "게임을 시작할 수 없습니다.");
        break;
      case "quit":
        break;
    }
  }

  // 성향 강제 변경(PC판 '성향을 바꾸시겠습니까?' 확인)
  root.addEventListener("click", function (e) {
    var el = e.target.closest ? e.target.closest('[data-act="switchaspect"]') : null;
    if (!el) return;
    e.stopPropagation();
    e.preventDefault();
    closeModal();
    M.filter.aspect = M.pendingAspect || M.filter.aspect;
    send({ cmd: "deckSetAspect", aspect: M.pendingAspect || "" });
    if (M.pendingAddCode) {
      var code = M.pendingAddCode;
      M.pendingAddCode = "";
      deckCommand({ cmd: "deckAdd", code: code });
    }
  }, true);

  // ══════════════════════════════════════════════════════════════════════════
  //  브라우저 미리보기(엔진 없이) — menu_preview.js 의 실제 덤프를 쓴다
  // ══════════════════════════════════════════════════════════════════════════
  var PV = { deck: null, aspect: "justice" };

  function previewDeckState(o) {
    if (!PV.deck) PV.deck = JSON.parse(JSON.stringify(window.MC_PREVIEW_DECK || { deck: null, pool: [] }));
    var st = PV.deck;
    if (o.cmd === "deckNew") {
      st = PV.deck = {
        t: "deck", saved: "", view: "pool",
        deck: { empty: false, name: "새 덱", hero: o.hero || "", heroKo: ((heroOf(o.hero) || {}).ko || ""), heroChosen: !!o.hero,
          aspect: "공용", aspectKey: "", total: 15, entries: 0, cards: [], signature: [], valid: false,
          summary: "40장보다 적습니다 (15장).", problems: [] },
        pool: (window.MC_PREVIEW_DECK.pool || [])
      };
      // 고유 카드는 영웅 카드에서 가져온다
      var sig = ((window.MC_PREVIEW_SIGNATURE || []).map(function (c) { return c; }));
      st.deck.signature = sig;
    }
    if (o.cmd === "deckOpen") { st.saved = o.path || ""; }
    if (o.cmd === "deckSetHero" && o.hero) {
      st.deck.hero = o.hero;
      st.deck.heroKo = (heroOf(o.hero) || {}).ko || "";
      st.deck.heroChosen = true;
    }
    if (o.cmd === "deckSetAspect" && o.aspect) { st.deck.aspectKey = o.aspect; M.filter.aspect = o.aspect; }
    if (o.cmd === "deckAdd" || o.cmd === "deckRemove") {
      var list = st.deck.cards;
      var found = null;
      for (var i = 0; i < list.length; i++) if (list[i].code === o.code) { found = list[i]; break; }
      var card = null;
      for (var j = 0; j < st.pool.length; j++) if (st.pool[j].code === o.code) { card = st.pool[j]; break; }
      if (o.cmd === "deckAdd") {
        if (found) { if (found.count < (found.limit || 3)) found.count++; }
        else if (card) {
          list.push({ code: card.code, name: card.name, type: card.type, faction: card.faction, cost: card.cost,
            res: card.res || [], count: 1, limit: card.limit || 3, unique: !!card.unique });
        }
        if (card) card.inDeck = (card.inDeck || 0) + 1;
      } else if (found) {
        found.count--;
        if (card && card.inDeck > 0) card.inDeck--;
        if (found.count <= 0) list.splice(list.indexOf(found), 1);
      }
      var total = 15;
      list.forEach(function (c) { total += c.count; });
      st.deck.total = total;
      st.deck.entries = total - 15;
      st.deck.valid = total >= 40 && total <= 50;
      st.deck.summary = st.deck.valid ? "" : (total < 40 ? "40장보다 적습니다 (" + total + "장)." : "50장을 넘습니다 (" + total + "장).");
    }
    if (o.cmd === "deck" || o.cmd === "deckOpen" || o.cmd === "deckNew" || o.cmd === "deckAdd" ||
        o.cmd === "deckRemove" || o.cmd === "deckSetAspect" || o.cmd === "deckSetHero") {
      st.filter = { aspect: M.filter.aspect, type: M.filter.type, cost: M.filter.cost, res: M.filter.res, wave: M.filter.wave, q: M.filter.q };
      st.view = M.filter.view;
      if (M.filter.view === "deck") {
        st.pool = [];
        onMessage(st);
        return;
      }
      if (M.filter.view === "signature" || M.filter.view === "nemesis") {
        // 미리보기 덤프에는 네메시스 세트가 없어 숙적 보기에서도 고유 카드만 보여 준다.
        st.pool = (window.MC_PREVIEW_SIGNATURE || []).map(function (c) {
          return Object.assign({}, c, { readOnly: true, inDeck: c.count || 0 });
        });
        onMessage(st);
        return;
      }
      st.pool = (window.MC_PREVIEW_DECK.pool || []).filter(function (c) {
        if (M.filter.type !== "전체" && c.type !== M.filter.type) return false;
        if (M.filter.cost !== "전체") {
          if (M.filter.cost === "3+" ? c.cost < 3 : c.cost !== Number(M.filter.cost)) return false;
        }
        if (M.filter.res !== "전체") {
          var want = M.filter.res === "정신" ? "mental" : M.filter.res === "육체" ? "physical" : M.filter.res === "에너지" ? "energy" : "wild";
          if (!(c.res || []).length || c.res.indexOf(want) < 0) return false;
        }
        if (M.filter.wave !== "전체" && waveOfCode(c.code) !== Number(M.filter.wave.slice(4))) return false;
        if (M.filter.q && (c.name + " " + (c.text || "")).toLowerCase().indexOf(M.filter.q.toLowerCase()) < 0) return false;
        return true;
      });
      onMessage(st);
    }
  }

  function previewHandle(o) {
    var t = o.cmd;
    if (t === "menu") {
      onMessage(window.MC_PREVIEW_MENU || { t: "menu", heroes: [], scenarios: [], modules: [], decks: [], packs: [], progress: {} });
      return;
    }
    if (t === "scenarios") {
      var m = window.MC_PREVIEW_MENU;
      onMessage({ t: "scenarios", hero: o.hero, scenarios: m ? m.scenarios : [] });
      return;
    }
    if (t === "deckList") { onMessage({ t: "decks", items: (M.data ? M.data.decks : []) }); return; }
    if (t === "deckSave") {
      onMessage({ t: "deckSaved", path: "preview/새_덱.json", items: (M.data ? M.data.decks : []) });
      return;
    }
    if (t === "deckName") {
      if (M.deckState && M.deckState.deck) M.deckState.deck.name = o.name || "새 덱";
      return;
    }
    if (t === "campaign") {
      onMessage({ t: "campaign", ok: true, scenario: (scenOf(M.scenario) || {}).ko, order: 1, stages: [], campaignExpert: "", villainExpert: "" });
      return;
    }
    if (t === "deckImport") {
      onMessage({ t: "deckImport", ok: false, message: "미리보기에서는 MarvelCDB에 연결하지 않습니다. (앱에서 동작합니다)" });
      return;
    }
    if (t === "campaignBuy" || t === "campaignRole") {
      toast("미리보기에서는 캠페인 진행이 저장되지 않습니다.");
      return;
    }
    if (t === "start") {
      hide();
      if (window.MCPreviewStart) window.MCPreviewStart();
      return;
    }
    if (t === "quit") { open(); return; }
    if (t === "unlockAll" || t === "resetProgress") {
      if (M.data) {
        M.data.heroes.forEach(function (h) { h.unlocked = true; });
        M.data.scenarios.forEach(function (s) { s.open = true; s.camp = null; });
        M.data.progress.heroes = M.data.progress.heroesTotal;
        M.data.progress.scenarios = M.data.progress.scenariosTotal;
        M.data.progress.pendingChoices = [];
      }
      toast("미리보기에서는 저장되지 않습니다.");
      render();
      return;
    }
    previewDeckState(o);
  }

  function openOptions() {
    M.inGameOptions = true;
    M.open = true;
    M.screen = "options";
    M.modal = null;
    root.classList.add("on");
    root.classList.add("ingame-options-root");
    root.setAttribute("aria-hidden", "false");
    render();
  }
  // ── 바깥에 공개 ────────────────────────────────────────────────────────────
  window.MCMenu = {
    open: open,
    openOptions: openOptions,
    hide: hide,
    render: render,
    onMessage: onMessage,
    isOpen: function () { return M.open; },
    screen: function () { return M.screen; },
    state: function () { return M; }
  };
})();
