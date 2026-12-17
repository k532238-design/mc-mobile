/* ═══════════════════════════════════════════════════════════════════════════
   마블 챔피언스 모바일 보드 — v3 (실제 그림 · 4단 보드 · 내려간 손패)

   배치(아이폰 가로 852×393) — HUD 바 없음, 빌런·히어로는 화면 가로 정중앙
     ┌ 조우덱·승리 │ 장착·빌런·메인음모·부가음모 │ 로그·메뉴 ┐
     │                    하수인 (필드)                    │
     │  ────────────────────────────────────────────────  │
     │                    동료 (필드)                      │
     │ 내덱·버린더미 │ 업그레이드·히어로·서포트 │ 턴 종료  │
     └ 화면 아래로 내려간 손패(탭하면 올라옴) ┘
     단계 문구는 상시 표시하지 않고, 단계가 바뀔 때만 가운데 배너로 잠깐 띄운다.
     손패·필드 카드를 꾹 누르면(롱프레스) 포인터 우상단에 카드 상세가 뜨고 떼면 사라진다.

   그림
     · 초상화 portraits/{code}.webp · 카드 cards/{code}.webp · 토큰/심볼/자원 ui/*.png
     · 그림이 없는 카드(01137a~01139a 3장)는 그림 자리에 색 타일+이름으로 대신한다.
   ═══════════════════════════════════════════════════════════════════════════ */
(function () {
  "use strict";

  // ── 도우미 ────────────────────────────────────────────────────────────────
  function $(s) { return document.querySelector(s); }
  function $$(s) { return Array.prototype.slice.call(document.querySelectorAll(s)); }
  function icon(id) { return '<svg class="ic"><use href="#' + id + '"/></svg>'; }
  function esc(v) {
    return String(v == null ? "" : v).replace(/[&<>"']/g, function (c) {
      return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c];
    });
  }
  function num(v) { return (typeof v === "number" && isFinite(v)) ? v : 0; }
  function plainText(v) {
    return String(v == null ? "" : v).replace(/<[^>]*>/g, " ").replace(/\s+/g, " ").trim();
  }
  // 엔진 안내문·로그·선택지에 섞여 올 수 있는 서식 태그만 걷어 낸다(2026-12-17).
  // 카드 본문은 richText 가 굵기/기울임으로 살리므로 이쪽은 순수 텍스트 자리 전용.
  // [mental] 같은 영문 자원 태그를 한국어로(브릿지가 Game.Ko로 이미 바꾸지만
  // 미리보기·예시 데이터처럼 브릿지를 안 거친 문구도 날것으로 보이지 않게).
  function koTags(v) {
    return String(v == null ? "" : v)
      .replace(/\[mental\]|\[metal\]/gi, "정신")
      .replace(/\[physical\]/gi, "육체")
      .replace(/\[energy\]/gi, "에너지")
      .replace(/\[wild\]/gi, "만능")
      .replace(/\[per_hero\]|\[per_player\]/gi, "인당")
      .replace(/\[crisis\]/gi, "위기")
      .replace(/\[acceleration\]/gi, "가속")
      .replace(/\[amplify\]/gi, "증폭")
      .replace(/\[hazard\]|\[quagmire\]/gi, "수렁")
      .replace(/\[star\]/gi, "★")
      .replace(/\[boost\]/gi, "✦");
  }
  function stripTags(v) {
    return koTags(String(v == null ? "" : v)
      .replace(/<\/?(b|i|u|em|strong|small|sup|sub|span|p|alter|hero)(\s[^>]*)?>/gi, "")
      .replace(/<(br|hr)\s*\/?>/gi, " "));
  }
  function richText(v) {
    var t = esc(v);
    t = t.replace(/&lt;(\/?)(b|i|u|em|strong|small|sup|sub)(?:\s(?:[^&]|&quot;|&#39;)*?)?&gt;/gi, "<$1$2>");
    t = t.replace(/&lt;br\s*\/?&gt;/gi, "<br/>");
    t = t.replace(/&lt;hr\s*\/?&gt;/gi, "<hr/>");
    // <span class="icon-star">·<p> 같은 나머지 태그는 날것으로 보이지 않게 제거
    t = t.replace(/&lt;\/?[a-z](?:[^&]|&quot;|&#39;)*?&gt;/gi, " ");
    t = t.replace(/\[\[([^\]\n]+)\]\]/g, "<b>$1</b>");
    var map = {
      energy: { src: uiSrc("res/res_energy"), alt: "에너지" },
      mental: { src: uiSrc("res/res_mental"), alt: "정신" },
      physical: { src: uiSrc("res/res_physical"), alt: "육체" },
      wild: { src: uiSrc("res/res_wild"), alt: "만능" },
      crisis: { src: uiSrc("symbols/sym_crisis"), alt: "위기" },
      acceleration: { src: uiSrc("symbols/sym_acceleration"), alt: "가속" },
      amplify: { src: uiSrc("symbols/sym_amplify"), alt: "증폭" },
      hazard: { src: uiSrc("symbols/sym_quagmire"), alt: "수렁" },
      quagmire: { src: uiSrc("symbols/sym_quagmire"), alt: "수렁" }
    };
    function sub(key) {
      var k = String(key || "").toLowerCase();
      if (map[k]) return '<img class="inline-ico" src="' + map[k].src + '" alt="' + map[k].alt + '">';
      if (k === "per_player" || k === "player" || k === "per_hero") return "👤";
      if (k === "star") return "★";
      if (k === "boost") return "✦";
      return "";
    }
    t = t.replace(/\{\{([a-zA-Z0-9_]+)\}\}/g, function (_, k) { return sub(k) || ("[" + k + "]"); });
    t = t.replace(/\[(energy|mental|physical|wild|crisis|acceleration|amplify|hazard|quagmire|per_player|player|per_hero|star|boost)\]/gi, function (_, k) { return sub(k); });
    return t;
  }
  // 조우 텍스트: 지금 폼(일상/히어로) 문단만 밝게, 반대 폼 문단은 흐리게.
  function richTextForm(v) {
    return String(v == null ? "" : v).split(/\n+/).map(function (line) {
      var alter = /\((일상|Alter-Ego)\)/i.test(line);
      var hero = /\((히어로|Hero)\)/i.test(line);
      var dim = (alter && ST.heroForm) || (hero && !ST.heroForm);
      var html = richText(line);
      return dim ? '<span class="form-dim">' + html + '</span>' : html;
    }).join("<br/>");
  }
  // ── 키워드 설명(PC판 RichText.Glossary/KeywordsOf 그대로, 2026-12-17) ──────
  // 본문에 실제로 등장하는 키워드만 본문 아래에 작은 글씨로 붙인다.
  // 판정은 PC와 동일하게 순수 텍스트 부분 문자열 일치 — {{hazard}} 같은
  // 아이콘 토큰은 PC Plain 처럼 키워드 단어로 바꿔서 본다.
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
    ["간접 피해", "피해를 받는 플레이어가 자신이 조종하는 캐릭터들에게 나누어 받는 피해입니다."]
  ];
  // 키워드 이름 색 — PC판 RichText.KeywordBrush 계열 구분 그대로.
  var KEYWORD_CAT = {
    "보복": "red", "돌진": "red", "관통": "red", "압살": "red", "원거리": "red", "과잉": "red",
    "위기": "purple", "가속": "purple", "방해": "purple", "쇄도": "purple", "승리": "purple",
    "증폭": "purple", "수렁": "purple", "제한": "white"
  };
  function keywordGlossHtml(text) {
    if (!text) return "";
    var plain = String(text)
      .replace(/\s*<i>\((?:수렁|하자드|해저드) 아이콘:[^)]*\)<\/i>/g, " 수렁")
      .replace(/\s*<i>\(가속 아이콘:[^)]*\)<\/i>/g, " 가속")
      .replace(/\s*<i>\(위기 아이콘:[^)]*\)<\/i>/g, " 위기")
      .replace(/\{\{crisis\}\}|\[crisis\]/gi, "위기")
      .replace(/\{\{accel\}\}|\[acceleration\]/gi, "가속")
      .replace(/\{\{hazard\}\}|\[(?:hazard|quagmire)\]/gi, "수렁")
      .replace(/\{\{amplify\}\}|\[amplify\]/gi, "증폭")
      .replace(/<[^>]*>/g, " ");
    var rows = [];
    KEYWORD_GLOSSARY.forEach(function (row) {
      if (plain.indexOf(row[0]) >= 0)
        rows.push('<div class="kwline"><b class="kw kw-' + (KEYWORD_CAT[row[0]] || "gold") + '">' +
          esc(row[0]) + "</b>: " + esc(row[1]) + "</div>");
    });
    return rows.length ? '<div class="kwgloss">' + rows.join("") + "</div>" : "";
  }
  // 양면 아이덴티티 상세(2026-12-17) — PC판 CardHover 처럼 현재 폼을 위에
  // 파란 제목으로 밝게, 반대 폼은 아래에 흐리게(제목 .6·본문 .45) 보여 준다.
  // 스냅샷 forms 가 현재 폼 먼저 순서로 온다. 아이덴티티가 아니면 "".
  function identityDetailHtml(c) {
    if (!c || !c.forms || c.forms.length < 2) return "";
    return c.forms.map(function (f) {
      return '<div class="idsec' + (f.current ? " active" : " dim") + '">' +
        '<div class="idhead"><b>' + esc(f.label + " — " + (f.name || "")) + "</b>" +
        (f.stats ? '<span class="idstats"> ' + esc(f.stats) + "</span>" : "") + "</div>" +
        (f.text ? '<div class="idtext">' + richText(f.text) + "</div>" : "") +
        keywordGlossHtml(f.text) + "</div>";
    }).join("");
  }
  function pct(a, b) { return b > 0 ? Math.max(0, Math.min(1, a / b)) : 0; }
  // 부가 음모 위협 표시(v8): 숫자는 현재 위협 분자만, 게이지는 역대 최대치 기준.
  // peak = max(기존 peak, 시작 위협(baseThreat/threatMax), 현재 threat). 저지로 줄어도 peak 유지.
  // 다중 빌런 음모는 임계치(threatMax)가 게이지 바닥이라 floorMax=true 로 넘긴다.
  function sideThreatView(c, floorMax) {
    var threat = num(c && c.threat);
    var base = floorMax
      ? Math.max(num(c && c.baseThreat), num(c && c.threatMax))
      : (num(c && c.baseThreat) || num(c && c.threatMax));
    var key = c && (c.uid || c.code);
    var peak = Math.max(num(key && peakThreatByUid[key]), base, threat);
    if (key) peakThreatByUid[key] = peak;
    return { label: String(threat), width: peak > 0 ? pct(threat, peak) * 100 : (threat > 0 ? 100 : 0), peak: peak };
  }
  // 지금 판에 없는 부가 음모의 peak 기록은 지운다(새 게임에서 uid가 재사용돼도 옛 최대치가 남지 않게).
  function prunePeakThreat() {
    var alive = {};
    (ST.sideSchemes || []).forEach(function (c) { if (c && c.uid) alive[c.uid] = true; });
    multiVillains().forEach(function (v) { if (v.scheme && v.scheme.uid) alive[v.scheme.uid] = true; });
    Object.keys(peakThreatByUid).forEach(function (k) { if (!alive[k]) delete peakThreatByUid[k]; });
  }

  // ── 그림 경로(번들: Resources/web/ 아래 같은 이름) ───────────────────────
  var IMG = { card: "cards/", portrait: "portraits/", ui: "ui/" };
  function cardSrc(code) { return code ? IMG.card + code + ".webp" : ""; }
  function portSrc(code) { return code ? IMG.portrait + code + ".webp" : ""; }
  function uiSrc(name) { return IMG.ui + name + ".png"; }

  /* 색 타일(그림이 없을 때 뒤에 깔린다) + 그 위에 실제 카드 그림.
     crop 은 PC판 CardView.cs CardCrop 규격 그대로다(원본 300×419 기준):
       hand   — 손패·하수인·동료: 상단 0~65.87%(276/419)와 맨 아래 자원 줄
                88.54%~100%(371/419~)만 이어 붙이고 중간 효과 칸을 자른다.
       tight  — 서포트·업그레이드·장착: 상단 0~58.5%만 남긴다.
       scheme — 음모: 0~90.0%까지만 남기고 하단 푸터를 자른다.
       (없음) — 확대 상세(Full): 자르지 않고 원본 전체. */
  // 카드 그림 디코드 캐시(2026-12-17 턴 전환 깜빡임 수정).
  // 스냅샷마다 보드를 다시 그리며 img 가 새로 만들어지는데, 그림이 다시
  // 로딩·디코드되는 동안 뒤에 깔린 아이콘이 비쳐 보였다. 한 번 본 카드
  // 그림은 Image 객체를 붙잡아 둬 디코드된 비트맵이 메모리 캐시에 남게 한다.
  var imgWarm = {}, imgWarmOrder = [];
  function warmImg(src) {
    if (!src || imgWarm[src]) return;
    var im = new Image();
    im.src = src;
    imgWarm[src] = im;
    imgWarmOrder.push(src);
    if (imgWarmOrder.length > 400) delete imgWarm[imgWarmOrder.shift()];
  }
  // 내용이 같으면 innerHTML 을 다시 쓰지 않는다 — img 재생성 자체를 막는다.
  function setHtml(el, html) {
    if (!el || el._html === html) return;
    el._html = html;
    el.innerHTML = html;
  }
  function art(c, opt) {
    opt = opt || {};
    var crop = opt.crop || "";
    var cls = "art " + (opt.cls || "") + (crop ? " crop-" + crop : "");
    var code = c && c.code ? c.code : "";
    if (code) warmImg(cardSrc(code));
    function img() {
      // loading="lazy" 금지: 로컬 번들 그림이라 늦게 읽을 이유가 없고,
      // 재렌더 때마다 아이콘이 비치는 원인이 됐다.
      return code ? '<img draggable="false" src="' + esc(cardSrc(code)) + '" alt=""' +
        ' onerror="this.remove()">' : "";
    }
    var pic = crop === "hand"
      ? '<span class="cropseg top">' + img() + '</span><span class="cropseg bot">' + img() + "</span>"
      : img();
    return '<span class="' + cls + '" style="background:' + ((c && c.color) || "#2C3242") + '">' +
      '<span class="ico">' + icon((c && c.icon) || "i-cards") + '</span>' + pic +
      (opt.name !== false ? '<span class="nm">' + esc((c && c.name) || "") + '</span>' : "") +
      '</span>';
  }
  function isSchemeKind(c) {
    return !!c && (c.kind === "MainScheme" || c.kind === "SideScheme" || c.kind === "PlayerSideScheme");
  }

  function tokenRow(c) {
    var h = "";
    if (!c) return h;
    if (c.tough) h += '<img class="tok" src="' + uiSrc("tokens/tok_tough") + '" alt="강인함" title="강인함">';
    if (c.stunned) h += '<img class="tok" src="' + uiSrc("tokens/tok_stun") + '" alt="기절" title="기절">';
    if (c.confused) h += '<img class="tok" src="' + uiSrc("tokens/tok_confuse") + '" alt="혼란" title="혼란">';
    if (c.guard) h += '<img class="tok" src="' + uiSrc("tokens/tok_guard") + '" alt="경호" title="경호">';
    if (num(c.counters) > 0) {
      h += '<span class="tokn"><img src="' + uiSrc("tokens/tok_counter") + '" alt="카운터"><b>' + num(c.counters) + '</b></span>';
    }
    return h ? '<span class="toks">' + h + '</span>' : "";
  }
  // 보호막/방어 카운터 장착: 장착 카드 밑에 위협 바처럼 파란 바로 수치 표시.
  // 스냅샷 전용 필드(shield 등)가 오면 우선하고, 없으면 있는 필드로 판단한다.
  //  · 라이노 슈트류: 피해를 대신 이 카드에 놓고 N 이상이면 버림
  //    → 쌓인 피해는 counters가 아니라 damage 필드, 남은 보호막 = N - damage
  //  · 역장 발생기류: 카운터를 제거해 피해 방지 → 남은 카운터가 보호막 수치
  function shieldView(c) {
    if (!c) return null;
    var explicit = [c.shield, c.shieldCounters, c.barrier, c.protectionCounters];
    for (var i = 0; i < explicit.length; i++) {
      if (typeof explicit[i] === "number" && isFinite(explicit[i])) {
        var emax = num(c.shieldMax) || num(c.barrierMax) || explicit[i];
        return { value: Math.max(0, explicit[i]), max: Math.max(emax, explicit[i], 1) };
      }
    }
    var text = plainText(c.text || "");
    var absorb = text.match(/피해를\s*(?:대신\s*)?이\s*카드에\s*놓/) ||
                 text.match(/대신\s*그\s*피해를\s*이\s*카드에/);
    if (absorb) {
      var tm = text.match(/피해가\s*(\d+)\s*점?\s*이상/) || text.match(/피해\s*(\d+)\s*점?\s*이상/);
      var max = tm ? parseInt(tm[1], 10) : 0;
      if (max > 0) return { value: Math.max(0, max - num(c.damage)), max: max };
      if (num(c.damage) > 0) return { value: num(c.damage), max: num(c.damage) };
      return null;
    }
    if (num(c.counters) > 0 &&
        (/카운터[\s\S]*?제거[\s\S]*?피해[\s\S]*?방지/.test(text) ||
         /피해[\s\S]*?방지[\s\S]*?카운터[\s\S]*?제거/.test(text) ||
         /보호막|방어막|역장/.test((c.counterName || "") + " " + (c.name || "")))) {
      var um = text.match(/카운터\s*(\d+)\s*(?:개|를|을)?[^.]*?(?:사용|가진 채|놓)/) ||
               text.match(/사용\s*\([^)]*카운터\s*(\d+)/);
      var cmax = um ? parseInt(um[1], 10) : (num(c.defaultCounters) || num(c.counters));
      return { value: num(c.counters), max: Math.max(cmax, num(c.counters), 1) };
    }
    return null;
  }
  function shieldBar(c) {
    var v = shieldView(c);
    if (!v) return "";
    var w = pct(v.value, v.max) * 100;
    return '<span class="shieldwrap"><span class="shieldbar"><i style="width:' + w + '%"></i></span>' +
      '<span class="shieldnum">' + v.value + "/" + v.max + "</span></span>";
  }
  // 상태 토큰은 스탯 숫자 옆이 아니라 초상화 위에 겹쳐 표시한다(숫자 위치 고정).
  function setPortraitTokens(el, c) {
    if (!el) return;
    var old = el.querySelector(".port-toks");
    if (old) old.remove();
    var h = tokenRow(c || {});
    if (!h) return;
    var s = document.createElement("span");
    s.className = "port-toks";
    s.innerHTML = h;
    el.appendChild(s);
  }

  function symRow(c) {
    if (!c) return "";
    var h = "";
    if (num(c.hazard) > 0) h += '<img class="sym" src="' + uiSrc("symbols/sym_quagmire") + '" alt="수렁" title="수렁 ' + num(c.hazard) + '">';
    if (c.crisis) h += '<img class="sym" src="' + uiSrc("symbols/sym_crisis") + '" alt="위기" title="위기">';
    if (num(c.accel) > 0) h += '<img class="sym" src="' + uiSrc("symbols/sym_acceleration") + '" alt="가속" title="가속 ' + num(c.accel) + '">';
    if (num(c.amplify) > 0) h += '<img class="sym" src="' + uiSrc("symbols/sym_amplify") + '" alt="증폭" title="증폭 ' + num(c.amplify) + '">';
    return h ? '<span class="syms">' + h + '</span>' : "";
  }

  // ── 상태 ──────────────────────────────────────────────────────────────────
  var ST = emptyState();
  var targeting = null;
  var prompt = null;
  var promptTapIndex = null;   // 확인만 있는 알람/조우: 화면 터치로 답할 선택지 번호
  var promptPeekCard = null;   // 조우·반응 이미지 롱프레스 상세용 카드
  var promptImmediate = false; // 다중 난입 창: 토글+확인이 아니라 고른 선택지를 즉시 실행
  var payReq = null;
  var aim = null;            // "hero" | "ally" — 기본 공격/저지 대상 대기
  var aimAlly = null;        // aim==="ally"일 때 동료 uid
  var pendingAutoPick = null; // {uid, titles[]} — 동료 공격/저지·동료 방어 뒤 대상 프롬프트 자동 응답
  var heldPrompt = null;     // 부스트 공개를 탭할 때까지 미뤄 둔 다음 프롬프트
  var revealHold = false;    // 부스트 공개 중(자동으로 넘어가지 않음)
  var revealBoostId = null;  // 엔진이 탭 확인을 기다리는 부스트 id(탭하면 boostAck)
  var heldGameOver = null;   // 부스트 확인 전에 도착한 종료 화면(탭한 뒤에 띄움)
  var overDismissed = false; // 종료 화면을 탭해 시작 화면으로 넘어간 뒤 스냅샷이 다시 띄우지 않게
  var overShownAt = 0;
  var revealQueue = [];      // 부스트 공개 중 도착한 다음 공개들
  var handUp = false;
  var mulliganSel = [{}, {}];
  var mulliganTab = 0;
  var mulliganOpen = false;
  var engineCardCount = 0;
  var prevStage = null;   // 단계 전환 때만 배너를 띄우기 위한 직전 단계
  var peakThreatByUid = {};   // 부가 음모 uid별 역대 최대 위협(게이지 분모, v8)

  function emptyState() {
    return {
      loaded: false, round: 1, phase: "Setup", stage: "준비", mulligan: false, pendingId: null,
      gameOver: false, win: false, endReason: "",
      villain: null, mainScheme: null, mainThreat: 0, mainMax: 0, mainAccel: 0,
      minions: [], sideSchemes: [], environments: [], specialCards: [], victory: [], encounterCount: 0, victoryCount: 0,
      hero: null, heroName: "", alterName: "", heroForm: false, heroExhausted: false,
      heroStats: { thw: 0, atk: 0, def: 0, rec: 0, hand: 0 },
      hand: [], allies: [], upgrades: [], supports: [], events: [],
      deckCount: 0, discardCount: 0, discard: [], deckCards: [], players: [], mulliganHands: [], log: []
    };
  }
  window.MCState = function () { return ST; };
  // 새 게임 시작 직전 보드를 비운다 — 셋업 선택창이 먼저 떠도 직전 판 영웅·손패가 남지 않게.
  window.MCResetBoardForNewGame = function () {
    ST = emptyState();
    targeting = null; prompt = null; payReq = null; aim = null; aimAlly = null;
    pendingAutoPick = null; heldPrompt = null; revealHold = false; revealBoostId = null; heldGameOver = null; revealQueue = [];
    handUp = false; mulliganOpen = false; prevStage = null; peakThreatByUid = {};
    try { closeAllSheets(); } catch (e) {}
    try { renderAll(); } catch (e) {}
  };

  // ── 엔진/예시 공통 API ────────────────────────────────────────────────────
  function cmd(name, extra) {
    var o = { cmd: name };
    if (extra) for (var k in extra) if (Object.prototype.hasOwnProperty.call(extra, k)) o[k] = extra[k];
    return MCBridge.send(o);
  }

  var engineApi = {
    play: function (u) { cmd("play", { uid: u }); },
    activate: function (u) { cmd("activate", { uid: u }); },
    allyAttack: function (u) { cmd("allyAttack", { uid: u }); },
    allyThwart: function (u) { cmd("allyThwart", { uid: u }); },
    attack: function () { cmd("attack"); },
    attackTarget: function (u) { cmd("attackTarget", { uid: u }); },
    thwart: function () { cmd("thwart"); },
    thwartTarget: function (u) { cmd("thwartTarget", { uid: u }); },
    recover: function () { cmd("recover"); },
    flip: function () { cmd("flip"); },
    heroAbility: function () { cmd("heroAbility"); },
    alterAbility: function () { cmd("alterAbility"); },
    endTurn: function () { cmd("endTurn"); },
    answer: function (id, i) { cmd("answer", { id: id, index: i }); },
    choose: function (id, i) { cmd("answer", { id: id, index: i }); },
    answerMulti: function (id, idx) { cmd("answerMulti", { id: id, indexes: idx }); },
    cancel: function (id) { cmd("cancel", { id: id }); },
    boostAck: function (id) { cmd("boostAck", { id: id }); },
    pay: function (id, idx) { cmd("pay", { id: id, indexes: idx }); },
    payAuto: function (id) { cmd("payAuto", { id: id }); },
    mulligan: function (picks) { cmd("mulligan", { picks: picks }); },
    start: function (o) { cmd("start", o); },
    restart: function () { if (window.MCResetBoardForNewGame) window.MCResetBoardForNewGame(); cmd("restart"); },
    quit: function () { cmd("quit"); }
  };

  // 브라우저 미리보기용 — 규칙 흉내만 낸다.
  var previewApi = {
    play: function (u) {
      var c = byUid(u), i = indexOfHand(u);
      if (!c) return;
      if (i >= 0) ST.hand.splice(i, 1);
      log("'" + c.name + "'을(를) 사용했습니다. (예시)");
      toast(c.name + " 사용 (예시 화면)");
      renderAll();
    },
    activate: function (u) {
      var c = byUid(u);
      if (!c) return;
      if (!c.activatable) { toast(c.blockReason || "지금은 사용할 수 없어요."); return; }
      c.exhausted = true;
      log(c.name + " 능력을 사용했습니다. (예시)");
      toast(c.name + " — 능력 사용 (예시)");
      renderAll();
    },
    allyAttack: function (u, targetUid) {
      var a = byUid(u);
      if (!a) return;
      if (a.exhausted) { toast(a.name + "은(는) 이미 소진됐어요."); return; }
      var t = targetUid ? byUid(targetUid) : ST.villain;
      strikeFx(u, t && t.uid);
      a.exhausted = true;
      if (t && t.role === "minion") damageMinion(t, num(a.atk));
      else damageVillain(num(a.atk), a.name + "이(가) 공격했습니다.");
    },
    allyThwart: function (u, targetUid) {
      var a = byUid(u);
      if (!a) return;
      if (a.exhausted) { toast(a.name + "은(는) 이미 소진됐어요."); return; }
      var t = targetUid ? byUid(targetUid) : ST.mainScheme;
      strikeFx(u, t && t.uid);
      a.exhausted = true;
      thwartScheme(t || ST.mainScheme, num(a.thw), a.name + "이(가) 저지했습니다.");
    },
    attack: function () { startAim(); },
    thwart: function () { startAim(); },
    attackTarget: function (u) {
      if (!ST.heroForm || ST.heroExhausted) { toast("지금은 공격할 수 없어요."); return; }
      strikeFx(ST.hero && ST.hero.uid, u);
      ST.heroExhausted = true;
      var c = byUid(u);
      if (!c) return;
      if (c.role === "villain" || c.kind === "Villain") damageVillain(num(ST.heroStats.atk), "기본 공격 — " + c.name + "에게 피해 " + num(ST.heroStats.atk) + "!");
      else damageMinion(c, num(ST.heroStats.atk));
    },
    thwartTarget: function (u) {
      if (!ST.heroForm || ST.heroExhausted) { toast("지금은 저지할 수 없어요."); return; }
      strikeFx(ST.hero && ST.hero.uid, u);
      ST.heroExhausted = true;
      var c = byUid(u);
      if (!c) return;
      thwartScheme(c, num(ST.heroStats.thw), "저지 — " + c.name);
    },
    recover: function () {
      if (ST.heroForm) { toast("일상 형태에서만 회복할 수 있어요."); return; }
      if (ST.heroExhausted) { toast("이미 소진됐어요."); return; }
      ST.hero.damage = Math.max(0, num(ST.hero.damage) - num(ST.heroStats.rec));
      ST.hero.hp = num(ST.hero.maxHp) - num(ST.hero.damage);
      ST.heroExhausted = true;
      log("회복 — " + ST.alterName + " (예시)");
      toast("회복 — 체력 " + ST.hero.hp);
      renderAll();
    },
    flip: function () {
      ST.heroForm = !ST.heroForm;
      ST.heroExhausted = false;
      log((ST.heroForm ? ST.heroName : ST.alterName) + "으로 형태를 전환했습니다. (예시)");
      toast(ST.heroForm ? ST.heroName + "으로 변신!" : ST.alterName + "로 변신!");
      renderAll();
    },
    heroAbility: function () { toast("영웅 능력은 엔진이 처리합니다(예시 화면)."); },
    alterAbility: function () { toast("일상 능력은 엔진이 처리합니다(예시 화면)."); },
    endTurn: function () {
      banner("빌런 단계", (ST.villain ? ST.villain.name : "빌런") + "이(가) 움직입니다…");
      setTimeout(function () {
        ST.mainThreat = Math.min(num(ST.mainMax), num(ST.mainThreat) + 1);
        ST.round = num(ST.round) + 1;
        ST.heroExhausted = false;
        (ST.allies || []).forEach(function (c) { c.exhausted = false; });
        (ST.upgrades || []).forEach(function (c) { c.exhausted = false; });
        (ST.supports || []).forEach(function (c) { c.exhausted = false; });
        log("빌런 단계 — 메인 음모에 위협 1개. 라운드 " + ST.round + " 시작 (예시)");
        banner("빌런 단계", "카드를 준비하고 손패를 다시 뽑았어요");
        renderAll();
        setTimeout(function () { hideBanner(); }, 1100);
      }, 900);
    },
    answer: function (id, i) { closeSheet("#promptSheet"); prompt = null; },
    choose: function (id, i) { closeSheet("#promptSheet"); prompt = null; },
    answerMulti: function (id, idx) { closeSheet("#promptSheet"); prompt = null; },
    cancel: function (id) { closeSheet("#promptSheet"); prompt = null; },
    boostAck: function (id) { },
    pay: function (id, idx) { closeSheet("#paySheet"); payReq = null; toast("비용을 지불했어요. (예시)"); },
    payAuto: function (id) { closeSheet("#paySheet"); payReq = null; toast("자동 지불했어요. (예시)"); },
    mulligan: function (picks) {
      closeMulligan();
      var n = 0;
      (picks || []).forEach(function (p) { n += (p.uids || []).length; });
      toast(n ? n + "장을 교체했어요. (예시)" : "이대로 시작합니다. (예시)");
    },
    start: function () { if (window.MCMenu) MCMenu.hide(); },
    quit: function () { if (window.MCMenu) MCMenu.open(); },
    restart: function () { }
  };

  var API = MCBridge.live ? engineApi : previewApi;

  // ── 예시 상태(브라우저 미리보기) ──────────────────────────────────────────
  function g150() { return "linear-gradient(150deg,"; }
  function card(o) {
    return {
      uid: o.uid, code: o.code || "", name: o.name, sub: o.sub || "", type: o.type || "",
      kind: o.kind || "", text: o.text || "", flavor: o.flavor || "",
      icon: o.icon || "i-cards", color: o.color || (g150() + "#2C3242,#171A23)"),
      cost: typeof o.cost === "number" ? o.cost : -1,
      sch: num(o.sch), atk: num(o.atk), thw: num(o.thw), def: num(o.def),
      hp: num(o.hp), maxHp: num(o.maxHp || o.hp), damage: num(o.damage),
      threat: num(o.threat), counters: num(o.counters), counterName: o.counterName || "",
      exhausted: !!o.exhausted, ready: !o.exhausted, guard: !!o.guard, tough: !!o.tough,
      stunned: !!o.stunned, confused: !!o.confused, role: o.role || "", note: o.note || "",
      stats: o.stats || [], playable: o.playable !== false, activatable: !!o.activatable,
      blockReason: o.blockReason || "", attachments: o.attachments || [],
      crisis: !!o.crisis, accel: num(o.accel), hazard: num(o.hazard), amplify: num(o.amplify)
    };
  }

  function damageVillain(n, msg) {
    if (!ST.villain || !n) return;
    ST.villain.damage = num(ST.villain.damage) + n;
    ST.villain.hp = Math.max(0, num(ST.villain.maxHp) - num(ST.villain.damage));
    log(msg || ("빌런에게 피해 " + n));
    toast(msg || ("피해 " + n));
    if (ST.villain.hp <= 0) { showOver(true, ST.villain.name + " 격파! (예시 화면)"); }
    renderAll();
  }
  function damageMinion(c, n) {
    if (!c || !n) return;
    c.damage = num(c.damage) + n;
    c.hp = Math.max(0, num(c.maxHp) - num(c.damage));
    log(c.name + "에게 피해 " + n + " — 남은 체력 " + c.hp);
    toast(c.name + "에게 피해 " + n);
    if (c.hp <= 0) {
      ST.minions = (ST.minions || []).filter(function (m) { return m.uid !== c.uid; });
      toast(c.name + " 격파!");
    }
    renderAll();
  }
  function thwartScheme(c, n, msg) {
    if (!c || !n) return;
    if (c.role === "main" || c.kind === "MainScheme") ST.mainThreat = Math.max(0, num(ST.mainThreat) - n);
    else {
      c.threat = Math.max(0, num(c.threat) - n);
      if (c.threat <= 0) {
        ST.sideSchemes = (ST.sideSchemes || []).filter(function (s) { return s.uid !== c.uid; });
        toast(c.name + " 격파!");
      }
    }
    log(msg || ("위협 -" + n));
    toast(msg || ("위협 -" + n));
    renderAll();
  }

  function loadPreview() {
    // 브라우저 미리보기 — 실제 엔진 스냅샷(js/board_preview.js)이 있으면 그것을, 없으면 예시 상태를 쓴다.
    var P = window.MC_PREVIEW_BOARD || window.MC_PREVIEW;
    ST = P ? JSON.parse(JSON.stringify(P)) : emptyState();
    ST.loaded = true;
    if (!ST.discard) ST.discard = [];
    ST.deckCards = [];   // 내 덱 목록은 보여 주지 않는다(남은 장수만)
    peakThreatByUid = {};
    prevStage = ST.stage || null;
    window.MCState = function () { return ST; };
    if (window.MCMenu) MCMenu.hide();
    renderAll();
    toast("예시 화면이에요 — 실제 규칙은 아이폰 앱에서 엔진과 함께 동작합니다.");
  }

  // ── 카드 찾기 ─────────────────────────────────────────────────────────────
  function allCards() {
    var list = [];
    function add(arr) { if (arr) for (var i = 0; i < arr.length; i++) list.push(arr[i]); }
    add(ST.hand); add(ST.allies); add(ST.upgrades); add(ST.supports); add(ST.events);
    // 멀리건 손패(2P 손패는 ST.hand에 없다) — 롱프레스 상세 조회용
    (ST.mulliganHands || []).forEach(function (h) { if (h) add(h.hand); });
    add(ST.minions); add(ST.sideSchemes); add(ST.environments); add(ST.specialCards); add(ST.victory); add(ST.discard); add(ST.deckCards);
    (ST.minions || []).forEach(function (m) { if (m) add(m.attachments); });
    (ST.allies || []).forEach(function (a) { if (a) add(a.attachments); });
    if (ST.hero) { list.push(ST.hero); add(ST.hero.attachments); }
    if (ST.villain) { list.push(ST.villain); add(ST.villain.attachments); }
    if (ST.mainScheme) list.push(ST.mainScheme);
    multiVillains().forEach(function (v) {
      list.push(v); add(v.attachments);
      if (v.scheme) { list.push(v.scheme); add(v.scheme.attachments); }
    });
    return list;
  }
  function byUid(uid) {
    if (!uid) return null;
    var list = allCards();
    for (var i = 0; i < list.length; i++) if (list[i] && list[i].uid === uid) return list[i];
    return null;
  }
  function indexOfHand(uid) {
    for (var i = 0; i < ST.hand.length; i++) if (ST.hand[i].uid === uid) return i;
    return -1;
  }

  // ── 엔진 메시지 ───────────────────────────────────────────────────────────
  MCBridge.onMessage = function (m) {
    switch (m.t) {
      case "ready":
        engineCardCount = num(m.cardCount);
        break;
      case "catalog":
        break;   // 메뉴는 'menu' 명령으로 진행도까지 함께 받는다.
      case "snapshot":
        applySnapshot(m);
        break;
      case "prompt":
        applyPrompt(m);
        break;
      case "pay":
        applyPay(m);
        break;
      case "bigcard":
        showReveal([m.card], m.caption, m.extra, m.boostId, m);
        break;
      case "reveal":
        showReveal(m.cards || [], m.caption);
        break;
      case "notice":
        if (/카드 버림|버린 카드/.test((m.title || "") + " " + (m.message || ""))) { /* 버림 알람 없음 */ }
        else if (isResourceBlock((m.title || "") + " " + (m.message || ""))) showResourceAlarm();
        else toast((m.title ? m.title + " — " : "") + (m.message || ""));
        log((m.title ? m.title + ": " : "") + (m.message || ""));
        break;
      case "anim":
        playAnim(m);
        break;
      case "gameover":
        overDismissed = false;
        showOver(m.win, m.unlockScenario, m.unlockHero);
        break;
      case "victoryProgress":
        toast("승리 기록 — " + (m.hero || "") + " · " + (m.scenario || ""));
        break;
      case "error":
        showError(m.message);
        break;
      case "menu":
      case "scenarios":
      case "decks":
      case "deck":
      case "deckSaved":
      case "deckBlock":
      case "deckImport":
      case "campaign":
      case "heroChoice":
      case "startFail":
      case "quit":
        if (window.MCMenu) MCMenu.onMessage(m);
        break;
      case "sfx":
        if (window.MCSound) MCSound.play(m.kind);
        break;
    }
  };

  function applySnapshot(m) {
    var wasMulligan = ST.mulligan;
    ST = m;
    window.MCState = function () { return ST; };
    if (!ST.discard) ST.discard = [];
    ST.deckCards = [];   // 내 덱 목록은 보여 주지 않는다(남은 장수만)
    if (m.loaded && m.stage && prevStage && m.stage !== prevStage) {
      banner(m.stage, "");
      setTimeout(hideBanner, 1200);
    }
    if (m.stage) prevStage = m.stage;
    prunePeakThreat();
    if (!ST.players) ST.players = [];
    if (!ST.mulliganHands) ST.mulliganHands = [];
    if (m.loaded && window.MCMenu) MCMenu.hide();
    if (m.mulligan) openMulligan(); else if (wasMulligan || mulliganOpen) closeMulligan();
    if (m.gameOver) { if (!overDismissed) showOver(m.win, m.unlockScenario, m.unlockHero); }
    else { overDismissed = false; hideOver(); }
    if (prompt && m.pendingId !== prompt.id) { prompt = null; closeSheet("#promptSheet"); }
    if (heldPrompt && m.pendingId !== heldPrompt.id) heldPrompt = null;
    if (payReq && m.pendingId !== payReq.id) { payReq = null; if (targeting) clearTargeting(); closePayUi(); }
    if (targeting && m.pendingId !== targeting.id) clearTargeting();
    renderAll();
  }

  // ── 렌더 ──────────────────────────────────────────────────────────────────
  function renderAll() {
    renderHud();
    renderVillain();
    renderMulti();
    renderMainScheme();
    renderFacedown();
    renderEnvShelf();
    renderSpecialPile();
    renderMinions();
    renderAllies();
    renderHero();
    renderPiles();
    renderDock();
    if (handUp) renderHandUp();
    markTargets();
    markPayCards();
  }

  function renderHud() {
    $("#encounterCount").textContent = num(ST.encounterCount);
    $("#victoryCount").textContent = num(ST.victoryCount);
    // 승리는 승점이 0보다 클 때만 보인다.
    $("#victoryBtn").style.display = num(ST.victoryCount) > 0 ? "" : "none";
    $("#deckCount").textContent = num(ST.deckCount);
    $("#discardCount").textContent = num(ST.discardCount);
  }


  // ── 다중 빌런 · 뒷면 조우 (v6) ──────────────────────────────────────────
  function multiVillains() {
    var mv = ST.multiVillain;
    return (mv && mv.enabled && mv.villains && mv.villains.length) ? mv.villains : [];
  }
  function multiSchemeUids() {
    var set = {};
    multiVillains().forEach(function (v) { if (v.scheme) set[v.scheme.uid] = true; });
    return set;
  }
  function renderMulti() {
    var vs = multiVillains();
    var row = $("#multiRow");
    var single = document.querySelector(".vrow .char.villain");
    if (!vs.length) {
      row.style.display = "none"; setHtml(row, "");
      document.querySelector(".vrow").classList.remove("multi");
      if (single) single.style.display = "";
      $("#attachPile").style.display = (ST.villain && ST.villain.attachments && ST.villain.attachments.length) ? "" : "none";
      return;
    }
    if (single) single.style.display = "none";
    $("#attachPile").style.display = "none";
    row.style.display = "";
    document.querySelector(".vrow").classList.add("multi");
    row.className = "multirow n" + vs.length + (ST.mainScheme && !multiSchemeUids()[ST.mainScheme.uid] ? " withmain" : "");
    setHtml(row, vs.map(function (v, vi) {
      var atts = (v.attachments || []).map(function (a, i) {
        return '<span class="mini' + (a.exhausted ? " exhausted" : "") + '" data-uid="' + esc(a.uid) + '" style="--i:' + i + '">' +
          art(a, { cls: "art mini-art", name: false, crop: "tight" }) + tokenRow(a) + shieldBar(a) + "</span>";
      }).join("");
      var sch = "";
      if (v.scheme) {
        var tv = sideThreatView(v.scheme, true);
        var label = tv.label;
        var w = tv.width;
        var fdHtml = "";
        if (v.active && ST.facedownEncounters && num(ST.facedownEncounters.count) > 0) {
          for (var fi = 0; fi < num(ST.facedownEncounters.count); fi++)
            fdHtml += '<span class="fd-card"><img src="' + esc(cardSrc("back_encounter")) + '" alt="" onerror="this.remove()"></span>';
          fdHtml = '<span class="mv-fd-shelf">' + fdHtml + '</span>';
        }
        sch = '<button class="mv-scheme" data-uid="' + esc(v.scheme.uid) + '" aria-label="음모 ' + esc(v.scheme.name) + '">' +
          art(v.scheme, { cls: "art mini-art", name: false, crop: "scheme" }) + symRow(v.scheme) + tokenRow(v.scheme) +
          '<span class="threatwrap"><span class="threat">' + label + '</span>' +
          '<span class="threatbar"><i style="width:' + w + '%"></i></span></span></button>' + fdHtml;
      }
      var boosts = "";
      for (var i = 0; i < num(v.facedownBoostCount); i++)
        boosts += '<span class="mv-boost"><img src="' + esc(cardSrc("back_encounter")) + '" alt="" onerror="this.remove()"></span>';
      // 단일 빌런·영웅과 동일: 원형 테두리 곡선 게이지(hparc) + 중앙 위 숫자(v7, 직선 바 삭제)
      var arcLen = pct(num(v.hp), num(v.maxHp)) * 84.19;
      var arcOff = 0;   // v8: 왼쪽 끝 고정, 오른쪽부터 줄어든다(양쪽 줄어듦 금지)
      return '<div class="mv-unit' + (v.active ? " active" : "") + '">' +
        '<span class="mv-portwrap">' +
          '<button class="mv-port' + (v.exhausted ? " exhausted" : "") + '" data-uid="' + esc(v.uid) + '" aria-label="빌런 ' + esc(v.name) + '">' +
            (v.code ? '<img src="' + esc(portSrc(v.portraitCode || v.code)) + '" alt="" onerror="this.remove()">' : "") +
            boosts +
            (tokenRow(v) ? '<span class="port-toks">' + tokenRow(v) + "</span>" : "") +
          "</button>" +
          '<svg class="hparc mv-arc" viewBox="0 0 72 72" aria-hidden="true">' +
            '<path class="track" d="M3.6 47.8 A34.5 34.5 0 0 0 68.4 47.8"/>' +
            '<path class="fill v" d="M3.6 47.8 A34.5 34.5 0 0 0 68.4 47.8" style="stroke-dasharray:' + arcLen + ' 84.19;stroke-dashoffset:' + arcOff + '"/>' +
            '<path class="hptextpath" id="mvHpPath' + vi + '" d="M3.6 47.8 A34.5 34.5 0 0 0 68.4 47.8"/>' +
            '<text class="hptext"><textPath href="#mvHpPath' + vi + '" startOffset="50%" text-anchor="middle">' + num(v.hp) + " | " + num(v.maxHp) + "</textPath></text>" +
          "</svg>" +
        "</span>" +
        '<span class="stats mv-stats"><span class="st atk">' + num(v.atk) + '</span><span class="st sch">' + num(v.sch) + "</span></span>" +
        (atts ? '<span class="mv-atts">' + atts + "</span>" : "") +
        sch +
      "</div>";
    }).join(""));
  }
  function renderFacedown() {
    var fd = ST.facedownEncounters;
    var n = fd ? num(fd.count) : 0;
    var shelf = $("#facedownShelf");
    var hasActiveMultiScheme = multiVillains().some(function (v) { return v.active && v.scheme; });
    if (!n || hasActiveMultiScheme) { shelf.style.display = "none"; setHtml(shelf, ""); return; }
    var html = "";
    for (var i = 0; i < n; i++)
      html += '<span class="fd-card"><img src="' + esc(cardSrc("back_encounter")) + '" alt="" onerror="this.remove()"></span>';
    setHtml(shelf, html);
    shelf.style.display = "";
    var mainVisible = ST.mainScheme && !multiSchemeUids()[ST.mainScheme.uid];
    shelf.classList.toggle("spare", !mainVisible);
  }
  function renderEnvShelf() {
    var el = $("#envShelf");
    if (!el) return;
    var list = ST.environments || [];
    if (!list.length) { el.style.display = "none"; setHtml(el, ""); return; }
    el.style.display = "";
    setHtml(el, list.map(function (c) {
      return '<button class="env-card' + (c.exhausted ? " exhausted" : "") + '" data-uid="' + esc(c.uid) + '" aria-label="환경 ' + esc(c.name) + '">' +
        art(c, { cls: "art", name: false, crop: "scheme" }) + tokenRow(c) + shieldBar(c) + "</button>";
    }).join(""));
  }
  function renderSpecialPile() {
    var el = $("#specialPile");
    if (!el) return;
    var list = ST.specialCards || [];
    document.body.classList.toggle("has-special", list.length > 0);
    if (!list.length) { el.style.display = "none"; setHtml(el, ""); return; }
    el.style.display = "";
    setHtml(el, list.map(function (c) {
      return '<button class="sp-card' + (c.exhausted ? " exhausted" : "") + '" data-uid="' + esc(c.uid) + '" aria-label="특수 ' + esc(c.name) + '">' +
        art(c, { cls: "art", name: false, crop: "tight" }) + tokenRow(c) + shieldBar(c) + "</button>";
    }).join(""));
  }

  function renderVillain() {
    var v = ST.villain;
    var btn = $("#villainBtn");
    $("#villainHp").textContent = v ? num(v.hp) + " | " + num(v.maxHp) : "0 | 0";
    var img = $("#villainImg");
    if (v && v.code) {
      var vsrc = portSrc(v.code); warmImg(vsrc);
      if (img.getAttribute("src") !== vsrc) img.src = vsrc;
      img.style.display = "";
    } else img.style.display = "none";
    btn.setAttribute("aria-label", "빌런 " + (v ? v.name : ""));
    if (v) { btn.dataset.uid = v.uid; } else { delete btn.dataset.uid; }
    btn.classList.toggle("exhausted", !!(v && v.exhausted));
    var va = v ? pct(num(v.hp), num(v.maxHp)) * 84.19 : 0; $("#villainArc").style.strokeDasharray = va + " 84.19"; $("#villainArc").style.strokeDashoffset = 0;   // v8: 왼쪽 고정
    setHtml($("#villainStats"), v
      ? '<span class="st atk" title="공격">' + num(v.atk) + '</span>' +
        '<span class="st sch" title="암약">' + num(v.sch) + '</span>'
      : "");
    setPortraitTokens(btn, v);

    // 빌런 장착 카드(겹침)
    var pile = $("#attachPile");
    var atts = (v && v.attachments) ? v.attachments : [];
    var html = ""; // 장착 장수 배지 제거(2026-12-17 사용자 지시)
    for (var i = 0; i < atts.length; i++) {
      html += '<span class="mini' + (atts[i].exhausted ? " exhausted" : "") + '" data-uid="' + esc(atts[i].uid) + '" style="--i:' + i + '">' + art(atts[i], { cls: "art mini-art", name: false, crop: "tight" }) + tokenRow(atts[i]) + shieldBar(atts[i]) + "</span>";
    }
    setHtml(pile, html);
    pile.style.setProperty("--n", atts.length);
    pile.style.display = atts.length ? "" : "none";
  }

  function renderMainScheme() {
    var m = ST.mainScheme;
    var schemeUids = multiSchemeUids();
    var mainIsMulti = !!(m && schemeUids[m.uid]);
    $("#mainSchemeBtn").style.display = (m && !mainIsMulti) ? "" : "none";
    $("#threatLabel").textContent = num(ST.mainThreat) + "/" + num(ST.mainMax);
    $("#threatBar").style.width = (pct(num(ST.mainThreat), num(ST.mainMax)) * 100) + "%";
    var img = $("#schemeImg");
    if (m && m.code) { var msrc = cardSrc(m.code); warmImg(msrc); if (img.getAttribute("src") !== msrc) img.src = msrc; img.style.display = ""; } else img.style.display = "none";
    var btn = $("#mainSchemeBtn");
    if (m) { btn.dataset.uid = m.uid; btn.setAttribute("aria-label", "메인 음모 " + m.name); }
    else { delete btn.dataset.uid; }
    // 메인 음모의 심볼 — 위기/가속/수렁/증폭(엔진 값)
    var syms = document.createElement("span");
    var h = "";
    if (num(ST.mainAccel) > 0) {
      var ac = num(ST.mainAccel);
      var show = ac <= 4 ? ac : 1;
      for (var ai = 0; ai < show; ai++) h += '<img class="sym" src="' + uiSrc("symbols/sym_acceleration") + '" alt="가속" title="가속 ' + ac + '">';
      if (ac > 4) h += '<span class="accel-num">×' + ac + '</span>';
    }
    if (m) {
      if (m.crisis) h += '<img class="sym" src="' + uiSrc("symbols/sym_crisis") + '" alt="위기" title="위기">';
      if (num(m.hazard) > 0) h += '<img class="sym" src="' + uiSrc("symbols/sym_quagmire") + '" alt="수렁" title="수렁">';
      if (num(m.amplify) > 0) h += '<img class="sym" src="' + uiSrc("symbols/sym_amplify") + '" alt="증폭" title="증폭">';
    }
    setHtml($("#schemeSyms"), h);

    var side = $("#sidePile");
    var hs = "";
    var sideList = (ST.sideSchemes || []).filter(function (c) { return !schemeUids[c.uid]; });
    for (var i = 0; i < sideList.length; i++) {
      var c = sideList[i];
      var tv = sideThreatView(c);
      var label = tv.label;
      var w = tv.width;
      hs += '<span class="mini scheme" data-uid="' + esc(c.uid) + '" style="--i:' + i + ";z-index:" + (20 - i) + '">' +
        art(c, { cls: "art mini-art", name: false, crop: "scheme" }) + symRow(c) +
        '<span class="threatwrap"><span class="threat">' + label + '</span>' +
        '<span class="threatbar"><i style="width:' + w + '%"></i></span></span></span>';
    }
    if (!sideList.length) { setHtml(side, ""); side.style.display = "none"; return; }
    setHtml(side, hs);
    side.style.display = "";
  }

  function battlefieldCard(c, kind) {
    var cls = "fcard " + kind + (c.exhausted ? " exhausted" : "");
    var atts = (c.attachments && c.attachments.length) ? c.attachments : [];
    var attHtml = atts.length
      ? '<span class="fatt-pile" data-owner-uid="' + esc(c.uid) + '">' +
          atts.map(function (a, i) {
            return '<span class="fatt' + (a.exhausted ? " exhausted" : "") + '" data-uid="' + esc(a.uid) + '" style="--ai:' + i + '" aria-label="' + esc(a.name) + '">' +
              art(a, { cls: "art", name: false, crop: "tight" }) + tokenRow(a) + shieldBar(a) + '</span>';
          }).join("") +
        '</span>'
      : '';
    return '<span class="funit">' +
      '<button class="' + cls + '" data-uid="' + esc(c.uid) + '" aria-label="' + esc(c.name) + '">' +
        art(c, { cls: "fart", name: false, crop: "hand" }) +
        tokenRow(c) + symRow(c) +
        '<span class="fb">' +
          '<span class="hpwrap">' +
            '<span class="hpbar"><i style="width:' + (pct(num(c.hp), num(c.maxHp)) * 100) + '%"></i></span>' +
            '<span class="hp">' + num(c.hp) + "/" + num(c.maxHp) + '</span>' +
          '</span>' +
        '</span></button>' + attHtml + '</span>';
  }

  function renderMinions() {
    var row = $("#minionRow");
    setHtml(row, (ST.minions || []).map(function (c) { return battlefieldCard(c, "minion"); }).join(""));
    $("#minionField").classList.toggle("empty", !(ST.minions || []).length);
  }

  function renderAllies() {
    var row = $("#allyRow");
    setHtml(row, (ST.allies || []).map(function (c) { return battlefieldCard(c, "ally"); }).join(""));
    $("#allyField").classList.toggle("empty", !(ST.allies || []).length);
  }

  // 현재 폼에 버튼으로 발동할 영능이 있는가.
  // 스냅샷에 전용 필드가 오면(hasPower 등) 그것을 우선하고, 없으면 현재 폼
  // 아이덴티티 본문(hero.text)의 행동/자원 능력 유무로 판단한다.
  // 반응·난입·셋업·지속 능력만 있는 폼은 프롬프트/자동 처리라 버튼을 숨긴다.
  // 본문 정보 자체가 없으면 숨기지 않는다(정보 없음으로 기능을 없애지 않음).
  function hasFormPower() {
    var h = ST.hero || {};
    var explicit = ST.heroForm
      ? [ST.hasHeroPower, ST.heroPower, h.hasHeroPower, h.heroPower]
      : [ST.hasAlterPower, ST.alterPower, h.hasAlterPower, h.alterPower];
    explicit = explicit.concat([ST.heroPowerAvailable, ST.hasPower, ST.powerAvailable, h.hasPower, h.powerAvailable]);
    for (var i = 0; i < explicit.length; i++)
      if (typeof explicit[i] === "boolean") return explicit[i];
    if (ST.canPower === true || h.canPower === true) return true;
    var text = plainText(h.text || ST.heroText || ST.identityText || "");
    if (!text) return true;
    return /(히어로 행동|일상 행동|행동|자원)\s*:/.test(text) ||
           /\b(Hero Action|Alter-Ego Action|Action|Resource)\s*:/i.test(text);
  }
  function renderHero() {
    var h = ST.hero;
    var btn = $("#heroBtn");
    $("#heroHp").textContent = h ? num(h.hp) + " | " + num(h.maxHp) : "0 | 0";
    var img = $("#heroImg");
    if (h && h.code) { var hsrc = portSrc(h.code); warmImg(hsrc); if (img.getAttribute("src") !== hsrc) img.src = hsrc; img.style.display = ""; } else img.style.display = "none";
    btn.classList.toggle("alter", !ST.heroForm);
    btn.classList.toggle("exhausted", !!ST.heroExhausted);
    btn.classList.toggle("armed", aim === "hero");
    btn.setAttribute("aria-label", (ST.heroForm ? ST.heroName : ST.alterName) || "히어로");
    if (h) btn.dataset.uid = h.uid; else delete btn.dataset.uid;

    var ha = h ? pct(num(h.hp), num(h.maxHp)) * 84.19 : 0; $("#heroArc").style.strokeDasharray = ha + " 84.19"; $("#heroArc").style.strokeDashoffset = 0;   // v8: 왼쪽 고정
    var s = ST.heroStats || {};

    // 일상 형태에서는 회복만, 히어로 형태에서는 공격·저지·방어
    setHtml($("#heroStats"), ST.heroForm
      ? '<span class="st atk" title="공격">' + num(s.atk) + '</span>' +
        '<span class="st thw" title="저지">' + num(s.thw) + '</span>' +
        '<span class="st def" title="방어">' + num(s.def) + '</span>'
      : '<span class="st rec" title="회복">' + num(s.rec) + '</span>');
    setPortraitTokens(btn, h);
    $("#powerBtn").setAttribute("aria-label", ST.heroForm ? "영웅 능력" : "일상 능력");
    var flipOff = (ST.canFlip === false) || !!ST.flippedThisTurn;
    var powerOff = !!ST.heroExhausted;
    $("#flipBtn").classList.toggle("used", flipOff);
    $("#flipBtn").disabled = flipOff;
    $("#powerBtn").classList.toggle("used", powerOff);
    $("#powerBtn").disabled = powerOff;
    $("#powerBtn").style.display = hasFormPower() ? "" : "none";
  }

  function renderPiles() {
    renderStack($("#upgradePile"), ST.upgrades || []);
    renderStack($("#supportPile"), ST.supports || []);
    // 카드가 없으면 더미 자체를 감춘다(빈 자리만 남기지 않는다).
    $("#upgradePile").closest(".pilearea").classList.toggle("empty", !(ST.upgrades || []).length);
    $("#supportPile").closest(".pilearea").classList.toggle("empty", !(ST.supports || []).length);
  }

  function rowSig(items, extra) {
    return (extra || "") + "|" + (items || []).map(function (c) {
      return [c.uid, c.code, c.exhausted ? 1 : 0, c.playable === false ? 0 : 1,
        num(c.counters), num(c.damage), num(c.hp), c.tough ? 1 : 0,
        c.stunned ? 1 : 0, c.confused ? 1 : 0, c.guard ? 1 : 0].join(":");
    }).join(",");
  }
  function renderStack(el, items) {
    if (!el) return;
    var sig = rowSig(items);
    if (el._sig === sig) { el.style.display = items.length ? "" : "none"; return; }
    el._sig = sig;
    el.innerHTML = "";
    el.style.setProperty("--n", items.length);
    // v9 동적 겹침: 할당 폭 252(더미 안쪽 끝~화면 가장자리) 안에서
    // 카드 폭 76 + 간격 6이면 안 겹치고, 넘치면 간격을 줄여 겹친다(최소 14).
    var n = items.length;
    var step = n <= 1 ? 0 : Math.max(14, Math.min(82, (252 - 76) / (n - 1)));
    el.style.setProperty("--step", step);
    el.style.width = "calc(var(--u)*" + (n ? 76 + step * (n - 1) : 76) + ")";
    for (var i = 0; i < items.length; i++) {
      var c = items[i];
      var d = document.createElement("span");
      d.className = "stackcard" + (c.exhausted ? " exhausted" : "");
      d.dataset.uid = c.uid;
      d.style.setProperty("--i", i);
      d.style.zIndex = i + 1;
      d.innerHTML = art(c, { cls: "art", name: false, crop: "tight" }) + tokenRow(c) + shieldBar(c);
      el.appendChild(d);
    }
    el.style.display = items.length ? "" : "none";
  }

  // ── 손패(아래에 걸쳐 있다가 탭하면 올라온다) ──────────────────────────────
  function dockStep(n, w, gapMin, overlap) {
    if (n <= 1) return 0;
    var avail = Math.max(320, window.innerWidth - 32);
    var step = (avail - w) / (n - 1);
    return Math.max(gapMin, Math.min(w * (overlap || 0.62), step));
  }

  // 난입 가능 손패 — 스냅샷에 전용 필드는 없고, 엔진 프롬프트(방어/난입·반응 창)의
  // 선택지에 실린 카드 uid 가 손패와 일치하는 카드가 난입 가능 카드다.
  // (스냅샷에 interrupt 류 필드가 생기면 그것도 함께 인정한다.)
  function interruptUids() {
    var set = {};
    (ST.hand || []).forEach(function (c) {
      if (c && (c.interrupt || c.interruptible || c.canInterrupt)) set[c.uid] = true;
    });
    var opts = null;
    if (prompt && (prompt.mode === "Defense" ||
        /난입|반응|interrupt|response/i.test((prompt.title || "") + " " + (prompt.message || "") + " " + (prompt.sourceName || "")))) opts = prompt.options;
    else if (targeting && targeting.mode === "Defense") opts = targeting.options;
    if (opts) {
      var handUids = {};
      (ST.hand || []).forEach(function (c) { if (c) handUids[c.uid] = true; });
      opts.forEach(function (o) {
        if (!o || !o.enabled) return;
        if (o.uid && handUids[o.uid]) set[o.uid] = true;
        // 방어 선택지는 uid 없이 이름으로만 온다(공중제비 등) — 이름이 맞는 손패를 표시한다.
        (ST.hand || []).forEach(function (c) {
          if (c && c.name && o.label && o.label.indexOf(c.name) >= 0) set[c.uid] = true;
        });
      });
    }
    return set;
  }
  function refreshHand() {
    renderDock();
    if (handUp) renderHandUp();
  }

  function renderDock() {
    var fan = $("#peekFan");
    var n = ST.hand ? ST.hand.length : 0;
    if (!n) { fan.innerHTML = ""; fan._sig = ""; $("#handDock").classList.add("empty"); return; }
    $("#handDock").classList.remove("empty");
    var step = dockStep(n, 72, 22);
    var intr = interruptUids();
    var sig = rowSig(ST.hand, step + "/" + Object.keys(intr).sort().join("."));
    if (fan._sig === sig) return;
    fan._sig = sig;
    fan.innerHTML = "";
    fan.style.width = (72 + step * (n - 1)) + "px";
    for (var i = 0; i < n; i++) {
      var c = ST.hand[i];
      var b = document.createElement("button");
      b.className = "dockcard" + (c.playable === false ? " unplayable" : "") + (intr[c.uid] ? " interrupt" : "");
      b.dataset.uid = esc(c.uid);
      b.style.marginLeft = i === 0 ? "0" : (step - 72) + "px";
      b.style.zIndex = i + 1;
      b.setAttribute("aria-label", "손패 " + c.name + " — 탭하면 손패를 폅니다");
      b.innerHTML = art(c, { cls: "art", name: false, crop: "hand" }) +
        (intr[c.uid] ? '<span class="intrbadge">난입 가능</span>' : "");
      fan.appendChild(b);
    }
  }

  function renderHandUp() {
    var row = $("#fanRow");
    var n = ST.hand ? ST.hand.length : 0;
    if (!n) { $("#handUp").classList.add("empty"); row.innerHTML = ""; row._sig = ""; return; }
    $("#handUp").classList.remove("empty");
    var w = 99, h = 138;
    // 올라온 손패는 겹침을 줄여 카드 문구가 읽히게 하고, 양옆이 화면 밖으로 잘리지 않게 폭을 계산한다.
    var step = dockStep(n, w, 55, 0.82);
    var intr = interruptUids();
    var sig = rowSig(ST.hand, step + "/" + Object.keys(intr).sort().join("."));
    if (row._sig === sig) return;
    row._sig = sig;
    row.innerHTML = "";
    row.style.width = (w + step * (n - 1)) + "px";
    for (var i = 0; i < n; i++) {
      var c = ST.hand[i];
      var b = document.createElement("button");
      b.className = "hcard" + (c.exhausted ? " exhausted" : "") + (c.playable === false ? " unplayable" : "") + (intr[c.uid] ? " interrupt" : "");
      b.dataset.uid = esc(c.uid);
      b.style.marginLeft = i === 0 ? "0" : (step - w) + "px";
      b.style.zIndex = i + 1;
      b.setAttribute("aria-label", "손패 " + c.name);
      b.innerHTML = art(c, { cls: "art", name: false, crop: "hand" }) +
        (intr[c.uid] ? '<span class="intrbadge">난입 가능</span>' : "");
      row.appendChild(b);
    }
  }

  function raiseHand() {
    handUp = true;
    $("#handUp").classList.add("on");
    $("#handDock").classList.add("down");
    renderHandUp();
    markTargets();
    markPayCards();
  }
  function lowerHand() {
    handUp = false;
    $("#handUp").classList.remove("on");
    $("#handDock").classList.remove("down");
  }

  function markTargets() {
    $$(".targetable,.defendable").forEach(function (el) { el.classList.remove("targetable", "defendable"); });
    if (!targeting) { refreshPickDim(); return; }
    var cls = targeting.mode === "Defense" ? "defendable" : "targetable";
    Object.keys(targeting.uids).forEach(function (uid) {
      $$('[data-uid="' + uid.replace(/"/g, '\\"') + '"]').forEach(function (el) {
        el.classList.add(cls);
      });
    });
    refreshPickDim();
  }

  // ── 선택 중 보드 어둡게 (2026-12-17) ─────────────────────────────────────
  // 결제 카드 선택·대상 선택(공격/저지 조준·효과 대상·방어·버리기) 중에는
  // 고를 수 있는 카드와 선택 창(결제 창·방어 바·안내 띠)만 밝게 두고
  // 나머지 게임판은 어둡게 해서 선택지가 확 눈에 띄게 한다.
  // 밝게 둘 카드는 표시 클래스(.payable/.targetable 등)가 아니라 실제
  // 선택 상태(payReq/targeting/aim)에서 추적한다 — 재렌더링 순서와 무관하게
  // 같은 결과가 나오고, 동명 카드와도 섞이지 않는다.
  function pickKeepUids() {
    var keep = {};
    if (payReq) {
      (payReq.options || []).forEach(function (o) { if (o && o.uid) keep[o.uid] = true; });
      if (payReq.playingUid) keep[payReq.playingUid] = true;   // 지금 내는 카드도 밝게
    }
    if (targeting) Object.keys(targeting.uids || {}).forEach(function (uid) { keep[uid] = true; });
    if (aim) {
      // 조준 중인 공격자 본인과 공격/저지 대상만 밝게 (markAimTargets와 같은 판정)
      var attackerUid = aim === "hero" ? (ST.hero && ST.hero.uid) : aimAlly;
      if (attackerUid) keep[attackerUid] = true;
      var guard = (ST.minions || []).some(function (m) { return m.guard; });
      (ST.minions || []).forEach(function (m) { if (m && m.uid) keep[m.uid] = true; });
      if (!guard && ST.villain && ST.villain.uid) keep[ST.villain.uid] = true;
      if (ST.mainScheme && ST.mainScheme.uid) keep[ST.mainScheme.uid] = true;
      (ST.sideSchemes || []).forEach(function (s) { if (s && s.uid) keep[s.uid] = true; });
    }
    return keep;
  }
  function refreshPickDim() {
    var keep = (payReq || targeting || aim) ? pickKeepUids() : {};
    var active = Object.keys(keep).length > 0;
    document.body.classList.toggle("picking", active);
    $$(".board [data-uid]").forEach(function (el) {
      // 선택 창·상세·목록 안의 카드는 이미 창이 앞에 있어 어둡게 하지 않는다.
      var inSheet = el.closest(".mcsheet,.modal,.list-sheet,.menu-root,.reveal,.over,.center-modal");
      el.classList.toggle("pick-dim", active && !inSheet && !keep[el.dataset.uid]);
    });
  }

  // ── 카드 탭 & 빈 공간 취소 ────────────────────────────────────────────────
  document.addEventListener("click", function (e) {
    var el = e.target.closest ? e.target.closest("[data-uid]") : null;
    if (!el) {
      if ($("#fanOverlay").classList.contains("on")) return;
      // 의무 대상 선택(취소 불가)은 빈 공간 탭으로 취소되지 않는다 — 선택 유지.
      if (targeting && targeting.mandatory && targeting.mode !== "Defense") return;
      if (payReq && !e.target.closest("button") && !e.target.closest("#payBar") &&
          !e.target.closest("#upgradePile") && !e.target.closest("#supportPile") &&
          !e.target.closest(".sheet") && !e.target.closest("#modal")) {
        cancelPay();
        return;
      }
      if ((aim || (targeting && targeting.cancelable)) &&
          !e.target.closest("button") && !e.target.closest(".sheet") && !e.target.closest("#modal")) {
        cancelAim();
        return;
      }
      if (handUp && !e.target.closest("#fanRow") && !e.target.closest("#payBar") &&
          !e.target.closest("#upgradePile") && !e.target.closest("#supportPile")) lowerHand();
      return;
    }
    if (el.disabled) return;
    if (el.closest("#mullOpts")) return;      // 멀리건 카드는 그 시트가 직접 처리한다
    if (el.closest("#prOpts")) return;        // 선택 창 카드(손패 버림 등)는 그 시트가 직접 처리한다
    if (el.closest("#attachPile")) return;
    var fp = el.closest(".fatt-pile");
    if (fp) {
      var owner = byUid(fp.dataset.ownerUid);
      var atts = (owner && owner.attachments) ? owner.attachments : [];
      if (atts.length > 1) {
        openFan("", atts.map(function (a) { return { card: a }; }));
        return;
      }
    }
    if ((el.closest("#upgradePile") || el.closest("#supportPile")) && !(payReq && el.classList.contains("payable"))) {
      if (targeting) { onCardTap(el.dataset.uid, el); return; }  // 버리기 등 대상 선택 중이면 능력 발동이 아니라 대상 선택
      return;  // 겹침 더미는 펼치기가 처리(지불 튀어나온 카드는 바로 탭)
    }
    if (el.closest("#handDock")) { raiseHand(); return; }   // 내려간 손패를 탭 → 올라온다
    onCardTap(el.dataset.uid, el);
  });

  function onCardTap(uid, el) {
    var c = byUid(uid);
    if (!c) return;

    if (payReq) {
      togglePayByUid(uid);
      return;
    }

    if (targeting) {
      if (targeting.mode === "Defense") { defenseTap(c); return; }
      if (targeting.uids[uid]) {
        var t = targeting;
        var idx = optionIndexForUid(t.id, uid);
        clearTargeting();
        prompt = null;
        closeFan();
        API.answer(t.id, idx);
      } else {
        toast("지금은 이 카드를 고를 수 없어요.");
      }
      return;
    }
    if (aim) {
      if (isEnemy(c) || isSchemeCard(c)) { executeAimTarget(c); return; }
      if (aimAlly && uid === aimAlly) { cancelAim(); return; }
      if (c.role === "ally" && !c.exhausted) { startAllyAim(c); return; }
      if (c.role !== "hand" && c.role !== "upgrade" && c.role !== "support") {
        toast("적을 탭하면 공격, 음모를 탭하면 저지해요.");
        return;
      }
      aim = null; aimAlly = null; clearHint(); refreshPickDim();   // 손패/필드 카드를 탭하면 조준을 풀고 그 카드를 쓴다
    }
    // 즉시 사용 — 상세/확인 창 없이 바로. 상세는 롱프레스.
    if (c.role === "hand") {
      if (c.playable === false) {
        if (isResourceBlock(c.blockReason)) showResourceAlarm();
        else toast(c.blockReason || "지금은 낼 수 없어요.");
        return;
      }
      if (resourceShortage(c)) { showResourceAlarm(); return; }
      lowerHand();
      API.play(uid);
      return;
    }
    if (c.role === "ally") {
      if (c.exhausted) { toast(c.name + "은(는) 이미 소진됐어요."); return; }
      startAllyAim(c);
      return;
    }
    if (c.role === "upgrade" || c.role === "support") {
      activateFieldCard(c);
      return;
    }
    openCardModal(c);
  }

  // 방어 선택 중 보드 카드 직접 터치 — 영웅/동료/이름이 맞는 방어 수단(공중제비 등)
  function defenseTap(c) {
    var opts = (targeting && targeting.options) || [];
    function findOpt(test) {
      for (var i = 0; i < opts.length; i++)
        if (opts[i] && opts[i].enabled && test(opts[i].label || "")) return opts[i];
      return null;
    }
    var pick = null;
    if (c.role === "hero" || (ST.hero && c.uid === ST.hero.uid)) {
      pick = findOpt(function (l) { return l.indexOf("방어한다") === 0; });
      if (!pick) { toast("지금은 영웅으로 방어할 수 없어요."); return; }
    } else if (c.role === "ally") {
      if (c.exhausted) { toast(c.name + "은(는) 이미 소진됐어요."); return; }
      pick = findOpt(function (l) { return l.indexOf("동료가 방어") === 0; });
      if (!pick) { toast("지금은 동료로 방어할 수 없어요."); return; }
      // 엔진이 이어서 "방어할 동료"를 묻는다 — 방금 탭한 동료로 자동 응답한다.
      pendingAutoPick = { uid: c.uid, titles: ["방어할 동료"] };
    } else if (c.name) {
      pick = findOpt(function (l) {
        return l.indexOf(c.name) >= 0 && l.indexOf("맞는다") < 0 &&
               l.indexOf("방어한다") !== 0 && l.indexOf("동료가 방어") !== 0;
      });
      if (!pick) { toast("지금은 이 카드로 방어할 수 없어요."); return; }
    }
    if (!pick) return;
    var id = targeting.id;
    clearTargeting();
    prompt = null;
    closeFan();
    lowerHand();
    API.answer(id, pick.i);
  }

  // ── 롱프레스 카드 상세 ────────────────────────────────────────────────────
  // 손패·필드 카드를 꾹 누르면 포인터의 우상단과 상세 창의 좌하단이 맞닿는
  // 위치에 상세를 띄운다(화면 밖이면 경계 안쪽으로만 보정). 움직여도 고정되고,
  // 떼면(pointerup/pointercancel) 즉시 사라진다. 롱프레스 뒤의 클릭은 억제한다.
  var LONGPRESS_MS = 350;
  var press = null;          // {uid, x, y, id, timer, shown}
  var suppressClickUntil = 0;

  function showCardPeek(c, clientX, clientY) {
    var board = $(".board");
    var peek = $("#cardPeek");
    var pcls = "pimg" + (isSchemeKind(c) ? " scheme" : "");
    var image = c.code
      ? '<span class="' + pcls + '"><img src="' + esc(cardSrc(c.code)) + '" alt="" onerror="this.remove()"></span>'
      : '<span class="' + pcls + '"><span class="ico">' + icon(c.icon || "i-cards") + '</span></span>';
    var idHtml = identityDetailHtml(c);
    peek.classList.toggle("identity", !!idHtml);
    peek.innerHTML = '<span class="peekrow">' + image +
      '<span class="pinfo"><b>' + esc(c.name || "") + "</b>" +
      (c.type ? '<span class="ptype">' + esc(c.type + (c.faction ? " · " + c.faction : "")) + "</span>" : "") +
      (idHtml || (c.text ? '<span class="ptext">' + richText(c.text) + "</span>" : "")) +
      "</span></span>" + (idHtml ? "" : keywordGlossHtml(c.text));
    peek.classList.add("on");
    peek.setAttribute("aria-hidden", "false");
    // 기본: 포인터 우상단 = 상세 좌하단. 화면 밖으로 나가면 맞닿는 모서리를 반전시킨다.
    var r = board.getBoundingClientRect();
    var x = clientX - r.left, y = clientY - r.top;
    var w = peek.offsetWidth, h = peek.offsetHeight;
    var left = (x + w > r.width - 4) ? Math.max(4, x - w) : Math.max(4, x);
    var top = (y - h < 4) ? Math.min(r.height - h - 4, Math.max(4, y)) : (y - h);
    peek.style.left = left + "px";
    peek.style.top = top + "px";
  }
  function hideCardPeek() {
    var peek = $("#cardPeek");
    peek.classList.remove("on");
    peek.setAttribute("aria-hidden", "true");
  }
  function endPress() {
    if (!press) return;
    clearTimeout(press.timer);
    if (press.shown) { hideCardPeek(); suppressClickUntil = Date.now() + 600; }
    press = null;
  }
  // 선택지 카드 상세 — 보드에 없는 카드(덱 탐색·버린 더미·대납)도 브릿지가
  // 실어 준 코드·종류·본문으로 상세를 띄운다. 비활성 선택지(선택 불가 카드)도
  // 꾹 눌러 확인할 수 있어야 한다.
  function optionPeekCard(kind, idx) {
    var list = kind === "pay" ? (payReq && payReq.options) : (prompt && prompt.options);
    var o = (list || []).filter(function (x) { return x && x.i === idx; })[0];
    if (!o || !o.code) return null;
    return (o.uid ? byUid(o.uid) : null) ||
      { code: o.code, name: o.name || stripTags(o.label || ""), type: o.type || "", text: o.text || "" };
  }
  document.addEventListener("pointerdown", function (e) {
    if (e.button != null && e.button !== 0) return;
    var el = e.target.closest ? e.target.closest("[data-uid],[data-peek],[data-optpeek],[data-paypeek]") : null;
    if (!el) return;
    var optPeek = el.dataset.optpeek != null || el.dataset.paypeek != null;
    if (el.disabled && !optPeek) return;
    var c = (el.dataset.optpeek != null ? optionPeekCard("prompt", parseInt(el.dataset.optpeek, 10)) : null) ||
      (el.dataset.paypeek != null ? optionPeekCard("pay", parseInt(el.dataset.paypeek, 10)) : null) ||
      (el.dataset.uid ? byUid(el.dataset.uid) : null) ||
      (el.dataset.peek ? promptPeekCard : null);
    if (!c) return;
    endPress();
    suppressClickUntil = 0;
    var p = { uid: c.uid, x: e.clientX, y: e.clientY, id: e.pointerId, shown: false, timer: null };
    p.timer = setTimeout(function () {
      if (press !== p) return;
      p.shown = true;
      showCardPeek(c, p.x, p.y);
    }, LONGPRESS_MS);
    press = p;
  });
  document.addEventListener("pointermove", function (e) {
    if (!press || e.pointerId !== press.id || press.shown) return;   // 뜬 뒤에는 움직여도 고정
    if (Math.abs(e.clientX - press.x) > 10 || Math.abs(e.clientY - press.y) > 10) endPress();
  });
  document.addEventListener("pointerup", function (e) {
    if (press && e.pointerId === press.id) endPress();
  });
  document.addEventListener("pointercancel", function (e) {
    if (press && e.pointerId === press.id) endPress();
  });
  // 롱프레스로 상세를 본 뒤 떼면서 생기는 클릭이 카드 탭으로 이어지지 않게 막는다.
  document.addEventListener("click", function (e) {
    if (Date.now() > suppressClickUntil) return;
    suppressClickUntil = 0;
    e.preventDefault();
    e.stopPropagation();
  }, true);
  document.addEventListener("contextmenu", function (e) {
    if (e.target.closest && e.target.closest("[data-uid]")) e.preventDefault();
  });
  document.addEventListener("dragstart", function (e) { e.preventDefault(); });

  var targetingOptions = [];
  function optionIndexForUid(id, uid) {
    for (var i = 0; i < targetingOptions.length; i++) {
      if (targetingOptions[i].uid === uid) return targetingOptions[i].i;
    }
    return -1;
  }

  // ── 카드 확대 창 — 실제 카드 그림 + 문구 + 행동 ─────────────────────────
  function openCardModal(c) {
    var big = $("#bigCard");
    big.classList.toggle("scheme", isSchemeKind(c));
    var image = c.code
      ? '<span class="bimg' + (isSchemeKind(c) ? " scheme" : "") + '"><img src="' + esc(cardSrc(c.code)) + '" alt="" onerror="this.remove()"></span>'
      : '<span class="bimg' + (isSchemeKind(c) ? " scheme" : "") + '"><span class="ico">' + icon(c.icon || "i-cards") + '</span></span>';
    var idHtml = identityDetailHtml(c);
    big.innerHTML = image +
      "<div class=\"binfo\"><h3>" + esc(c.name) + "</h3>" +
      (c.sub && c.sub !== c.type ? '<div class="sub">' + esc(c.sub) + "</div>" : "") +
      '<div class="btype">' + esc((c.type || "") + (c.faction ? " · " + c.faction : "")) + "</div>" +
      (idHtml || '<p class="btext">' + richText(c.text || "문구가 없습니다.") + "</p>") +
      (c.flavor ? '<div class="flavor">' + richText(c.flavor) + "</div>" : "") +
      (idHtml ? "" : keywordGlossHtml(c.text)) +
      "</div>";

    var acts = $("#modalActs");
    acts.innerHTML = "";

    function addAct(label, enabled, fn, ghost) {
      var b = document.createElement("button");
      b.className = ghost ? "ghost" : "primary";
      b.textContent = label;
      b.disabled = !enabled;
      b.addEventListener("click", fn);
      acts.appendChild(b);
    }

    if (c.role === "hand") {
      addAct(c.playable ? "사용하기" : (c.blockReason || "지금은 낼 수 없음"), !!c.playable, function () {
        if (resourceShortage(c)) { showResourceAlarm(); return; }
        closeModal(); API.play(c.uid);
      });
    } else if (c.role === "ally") {
      addAct("공격", !c.exhausted, function () { closeModal(); API.allyAttack(c.uid); });
      addAct(c.exhausted ? "저지 (소진)" : "저지", !c.exhausted, function () { closeModal(); API.allyThwart(c.uid); }, true);
    } else if (c.role === "upgrade" || c.role === "support") {
      addAct(c.activatable ? "능력 사용" : (c.blockReason || "지금은 사용할 수 없음"), !!c.activatable, function () { closeModal(); API.activate(c.uid); });
    }
    // 닫기 버튼은 없다(2026-12-17) — 창을 다시 탭하면 꺼진다.
    // 행동 버튼이 없으면 빈 acts 줄이 여백만 차지하므로 숨긴다.
    acts.style.display = acts.children.length ? "" : "none";
    openSheet("#modal");
  }
  function closeModal() { closeSheet("#modal"); }

  // ── 겹친 카드 펼치기 ──────────────────────────────────────────────────────
  function openFan(title, items) {
    var ft = $("#fanTitle");
    ft.innerHTML = title ? title + " <em>" + items.length + "</em>" : "";
    ft.style.display = title ? "" : "none";
    var wrap = $("#fanCards");
    wrap.innerHTML = "";
    var n = items.length;
    var w = (n && isSchemeKind(items[0].card)) ? 210 : 150;
    var step = n > 1 ? Math.min(w * 0.7, (Math.max(360, window.innerWidth - 80) - w) / (n - 1)) : 0;
    wrap.style.width = (w + step * (n - 1)) + "px";
    for (var i = 0; i < n; i++) {
      var it = items[i], c = it.card;
      var b = document.createElement("button");
      b.className = "fan-card" + (c.exhausted ? " exhausted" : "") + (isSchemeKind(c) ? " scheme" : "");
      b.style.marginLeft = i === 0 ? "0" : (step - w) + "px";
      b.style.zIndex = n - i;   // 가장 앞 카드는 무조건 왼쪽
      b.dataset.uid = esc(c.uid);
      var fanExtra = tokenRow(c) + shieldBar(c);
      if (isSchemeKind(c)) {
        var tlabel, tw;
        if (c.kind === "MainScheme" || c.role === "main") {
          var mx = num(c.threatMax) || num(ST.mainMax);
          var mt = num(c.threat) || num(ST.mainThreat);
          tlabel = mx > 0 ? mt + "/" + mx : String(mt);
          tw = mx > 0 ? pct(mt, mx) * 100 : (mt > 0 ? 100 : 0);
        } else {
          var ftv = sideThreatView(c);
          tlabel = ftv.label; tw = ftv.width;
        }
        fanExtra += '<span class="threatwrap"><span class="threat">' + tlabel + '</span>' +
          '<span class="threatbar"><i style="width:' + tw + '%"></i></span></span>';
      }
      b.innerHTML = art(c, { cls: "art", name: false, crop: isSchemeKind(c) ? "scheme" : "tight" }) + fanExtra;
      wrap.appendChild(b);
    }
    openSheet("#fanOverlay");
    markTargets();
    markPayCards();
  }
  function closeFan() { closeSheet("#fanOverlay"); }

  // ── 시트 공통 ─────────────────────────────────────────────────────────────
  function openSheet(sel) {
    if (sel === "#listSheet" || sel === "#modal" || sel === "#paySheet" || sel === "#promptSheet" || sel === "#gameMenuModal" || sel === "#logModal") { $("#scrim").classList.add("on"); }
    else if (sel === "#fanOverlay") { $("#scrim").classList.add("on", "clear"); }
    $(sel).classList.add("on");
  }
  function closeSheet(sel) {
    $(sel).classList.remove("on");
    var gm = $("#gameMenuModal"), lm = $("#logModal");
    if (!$("#listSheet").classList.contains("on") && !$("#fanOverlay").classList.contains("on") &&
        !$("#modal").classList.contains("on") && !$("#paySheet").classList.contains("on") && !$("#promptSheet").classList.contains("on") &&
        !(gm && gm.classList.contains("on")) && !(lm && lm.classList.contains("on"))) {
      $("#scrim").classList.remove("on", "clear");
    }
  }
  function closeAllSheets() {
    if ($("#fanOverlay").classList.contains("on")) { closeFan(); return; }
    if (payReq) { cancelPay(); return; }
    if (targeting && targeting.mandatory) return;   // 의무 선택 유지
    if (targeting && targeting.cancelable) { cancelAim(); return; }
    if (prompt && prompt.cancelable) {
      var pid = prompt.id; prompt = null; closeSheet("#promptSheet"); API.cancel(pid); return;
    }
    ["#listSheet", "#fanOverlay", "#modal", "#gameMenuModal", "#logModal"].forEach(function (s) {
      var el = $(s);
      if (el) el.classList.remove("on");
    });
    $("#scrim").classList.remove("on", "clear");
    lowerHand();
  }
  $("#scrim").addEventListener("click", function () { closeAllSheets(); });
  $("#listClose").addEventListener("click", function () { closeAllSheets(); });
  $("#fanOverlay").addEventListener("click", function (e) {
    if (!(e.target.closest && e.target.closest(".fan-card"))) closeFan();
  });
  // 카드 상세는 닫기 버튼 없이 창을 다시 탭하면 꺼진다(2026-12-17).
  // 정보 칸 스크롤 드래그로는 꺼지지 않게, 눌렀다 뗄 때까지의 최대 이동과
  // 누른 시간을 보고 탭일 때만 닫는다. 행동 버튼 탭은 닫기로 오작동하지 않게 제외.
  var modalTap = null;   // {id, x, y, t, moved}
  $("#modal").addEventListener("pointerdown", function (e) {
    modalTap = { id: e.pointerId, x: e.clientX, y: e.clientY, t: Date.now(), moved: false };
  });
  $("#modal").addEventListener("pointermove", function (e) {
    if (modalTap && e.pointerId === modalTap.id &&
        (Math.abs(e.clientX - modalTap.x) > 10 || Math.abs(e.clientY - modalTap.y) > 10))
      modalTap.moved = true;
  });
  $("#modal").addEventListener("pointercancel", function () { modalTap = null; });
  $("#modal").addEventListener("click", function (e) {
    if (e.target.closest && e.target.closest("button")) return;
    var tap = modalTap;
    modalTap = null;
    if (tap && (tap.moved || Date.now() - tap.t > 600)) return;   // 스크롤 드래그·길게 누르기
    closeModal();
  });

  // ── 손패 열기/닫기 ────────────────────────────────────────────────────────
  $("#handUp").addEventListener("click", function (e) {
    if (e.target === this || e.target.id === "fanRow") lowerHand();
  });

  // ── 더미/칩 ───────────────────────────────────────────────────────────────
  function activateFieldCard(c) {
    if (!c) return;
    if (!c.activatable) { toast(c.blockReason || "지금은 사용할 수 없어요."); return; }
    closeFan();
    API.activate(c.uid);
  }
  // 더미는 왼쪽이 맨 앞 카드(배열의 마지막)라 화면에 보이는 왼쪽→오른쪽
  // 순서는 배열 역순이다. 펼침 창도 보이는 순서 그대로 열어야 눌러 본
  // 위치와 어긋나지 않는다(2026-12-17 사용자 지시).
  function pileFanItems(cards) {
    return (cards || []).slice().reverse().map(function (c) { return { card: c }; });
  }
  // 업그레이드·서포트 더미: 장수가 적어 카드를 직접 짚을 수 있으면 펼침 창 없이
  // 바로 사용하고, 여러 장이라 선택 창이 필요하면 지금 사용 가능한 카드만 보여 준다.
  function fieldPileTap(items, emptyMsg, e) {
    if (!items.length) { toast(emptyMsg); return; }
    var tappedEl = e && e.target && e.target.closest ? e.target.closest(".stackcard") : null;
    var tapped = tappedEl ? byUid(tappedEl.dataset.uid) : null;
    if (targeting) {
      if (tapped && targeting.uids[tapped.uid]) { onCardTap(tapped.uid, tappedEl); return; }
      var cands = items.filter(function (c) { return c && targeting.uids[c.uid]; });
      if (cands.length) { openFan("", pileFanItems(cands)); return; }
      toast("지금은 이 카드를 고를 수 없어요.");
      return;
    }
    if (payReq) return;   // 지불 중 더미 탭은 지불 선택 경로가 처리한다
    if (items.length === 1) { activateFieldCard(items[0]); return; }
    if (items.length <= 3 && tapped) { activateFieldCard(tapped); return; }
    var usable = items.filter(function (c) { return c && c.activatable; });
    if (usable.length === 1) { activateFieldCard(usable[0]); return; }
    if (!usable.length) {
      var blocked = tapped || items[0];
      toast((blocked && blocked.blockReason) || "지금은 사용할 수 없어요.");
      return;
    }
    openFan("", pileFanItems(usable));
  }
  $("#upgradePile").addEventListener("click", function (e) {
    if (payReq && e.target && e.target.closest && e.target.closest(".stackcard.payable")) return;
    fieldPileTap(ST.upgrades || [], "업그레이드가 없어요.", e);
  });
  $("#supportPile").addEventListener("click", function (e) {
    if (payReq && e.target && e.target.closest && e.target.closest(".stackcard.payable")) return;
    fieldPileTap(ST.supports || [], "서포트가 없어요.", e);
  });
  $("#attachPile").addEventListener("click", function () {
    var atts = (ST.villain && ST.villain.attachments) ? ST.villain.attachments : [];
    if (!atts.length) { toast("빌런에 붙은 카드가 없어요."); return; }
    openFan("", pileFanItems(atts));   // 장착 더미도 왼쪽이 맨 앞(배열 역순으로 보임)
  });
  $("#sidePile").addEventListener("click", function (e) {
    var el = e.target.closest ? e.target.closest("[data-uid]") : null;
    if (el) return;   // 카드 자체 탭은 위임 처리로
    if (!ST.sideSchemes.length) { toast("부가 음모가 없어요."); return; }
    openFan("부가 음모", ST.sideSchemes.map(function (c) { return { card: c }; }));
  });

  // 버린 더미만 누르면 목록을 본다. 내 덱은 남은 장수 숫자만 표시한다(목록 보기 없음).
  function pileList(title, cards, desc) {
    var items = (cards || []).map(function (c) { return { card: c, note: (c.type || "") + (c.cost >= 0 ? " · 비용 " + c.cost : "") }; });
    openList(title, desc, items);
  }
  $("#discardChip").addEventListener("click", function () {
    pileList("버린 더미 " + num(ST.discardCount) + "장", ST.discard, "사용·버림으로 버린 더미에 간 카드입니다.");
  });
  $("#encounterChip").addEventListener("click", function () {
    openList("조우 덱", "남은 조우 카드 " + num(ST.encounterCount) + "장 · 버린 조우 " + num(ST.encounterDiscard || 0) + "장", []);
  });
  $("#victoryBtn").addEventListener("click", function () {
    var items = (ST.victory || []).map(function (c) { return { card: c, note: c.type }; });
    openList("승리 (" + items.length + "장)", "격파되어 승리 영역으로 간 카드입니다.", items);
  });

  // ── 목록 시트 ─────────────────────────────────────────────────────────────
  function openList(title, desc, items, actions) {
    $("#listTitle").textContent = title;
    $("#listDesc").textContent = desc || "";
    var body = $("#listBody");
    body.innerHTML = "";
    (actions || []).forEach(function (a) {
      var b = document.createElement("button");
      b.className = "litem";
      b.innerHTML = '<span class="lic" style="background:' + (a.color || "#2C3242") + '">' + icon(a.icon || "i-chev") + "</span>" +
        "<span><b>" + esc(a.name) + "</b><span>" + esc(a.note || "") + "</span></span>" + icon("i-chev");
      b.addEventListener("click", function () { closeAllSheets(); a.fn(); });
      body.appendChild(b);
    });
    (items || []).forEach(function (it) {
      if (it.log) {
        var d = document.createElement("div");
        d.className = "logline";
        d.innerHTML = "<span>" + esc(it.log) + "</span>";
        body.appendChild(d);
        return;
      }
      var b = document.createElement("button");
      b.className = "litem withart";
      b.innerHTML = '<span class="lic art" style="background:' + (it.card.color || "#2C3242") + '">' +
        '<span class="ico">' + icon(it.card.icon || "i-cards") + '</span>' +
        (it.card.code ? '<img src="' + esc(cardSrc(it.card.code)) + '" alt="" onerror="this.remove()">' : '') +
        '</span>' +
        "<span><b>" + esc(it.card.name) + "</b><span>" + esc(it.note || it.card.type) + "</span></span>" + icon("i-chev");
      b.addEventListener("click", function () { openCardModal(it.card); });
      body.appendChild(b);
    });
    if (!body.children.length) body.innerHTML = '<p style="color:var(--mut);font-size:13px;line-height:1.6">표시할 항목이 없습니다.</p>';
    openSheet("#listSheet");
  }

  // ── 로그/메뉴 (PC판과 동일한 가운데 모달) ────────────────────────────────
  function ensureGameMenuModal() {
    var m = $("#gameMenuModal");
    if (m) return m;
    m = document.createElement("div");
    m.id = "gameMenuModal";
    m.className = "center-modal gmenu-modal";
    m.innerHTML =
      '<div class="gmenu-box">' +
        '<button class="gmenu-btn blue" data-act="restart">처음부터</button>' +
        '<button class="gmenu-btn slate" data-act="options">설정</button>' +
        '<button class="gmenu-btn gold" data-act="main">메인 메뉴</button>' +
      '</div>';
    m.addEventListener("click", function (e) {
      if (e.target === m) { closeAllSheets(); return; }
      var b = e.target.closest("[data-act]");
      if (!b) return;
      var act = b.getAttribute("data-act");
      closeAllSheets();
      if (act === "restart") API.restart();
      else if (act === "options") { if (window.MCMenu && MCMenu.openOptions) MCMenu.openOptions(); }
      else if (act === "main") { API.quit(); if (window.MCMenu) MCMenu.open(); }
    });
    document.body.appendChild(m);
    return m;
  }

  // 로그 한 줄 — 엔진이 실제로 쓰인 카드 참조(refs)를 실어 보낸다(2026-12-17).
  // 이름으로 찾지 않으므로 버려졌거나 격파된 카드, 동명 카드도 정확히 열린다.
  function formatLogLine(entry) {
    var line = typeof entry === "string" ? entry : (entry && entry.t) || "";
    if (!line) return "";
    var refs = (entry && entry.refs) || [];
    if (!refs.length) return esc(stripTags(line));
    var out = "";
    var pos = 0;
    refs.slice().sort(function (a, b) { return a.s - b.s; }).forEach(function (r) {
      if (r.s < pos || r.s + r.l > line.length) return;
      if (r.s > pos) out += esc(line.slice(pos, r.s));
      out += '<button type="button" class="log-card-link" data-code="' + esc(r.code || "") +
        '" data-uid="' + esc(r.uid || "") + '">' + esc(line.slice(r.s, r.s + r.l)) + '</button>';
      pos = r.s + r.l;
    });
    if (pos < line.length) out += esc(line.slice(pos));
    return out;
  }

  function ensureLogModal() {
    var m = $("#logModal");
    if (m) return m;
    m = document.createElement("div");
    m.id = "logModal";
    m.className = "center-modal log-modal";
    m.innerHTML =
      '<div class="log-box">' +
        '<div class="log-head">' +
          '<b>전투 로그</b>' +
          '<button type="button" class="iconbtn log-close" aria-label="닫기">' + icon("i-x") + '</button>' +
        '</div>' +
        '<div class="log-body" id="logBody"></div>' +
      '</div>';
    m.addEventListener("click", function (e) {
      if (e.target === m || e.target.closest(".log-close")) { closeAllSheets(); return; }
      var lk = e.target.closest(".log-card-link");
      if (lk) {
        // 실제로 쓰인 카드 그대로 연다: 판에 있으면 그 인스턴스(uid),
        // 없으면 스냅샷이 실어 보낸 코드별 상세(logCards).
        var uid = lk.getAttribute("data-uid");
        var code = lk.getAttribute("data-code");
        var found = uid ? allCards().find(function (x) { return x && x.uid === uid; }) : null;
        if (!found && code && ST.logCards) found = ST.logCards[code];
        if (found) openCardModal(found);
      }
    });
    document.body.appendChild(m);
    return m;
  }

  $("#logBtn").addEventListener("click", function () {
    ensureLogModal();
    var body = $("#logBody");
    var raw = ST.log || [];
    if (!raw.length) {
      body.innerHTML = '<p style="color:var(--mut);font-size:12px;margin:0">아직 기록이 없습니다.</p>';
    } else {
      body.innerHTML = raw.map(function (entry) {
        var line = typeof entry === "string" ? entry : (entry && entry.t) || "";
        var isSep = line && line.indexOf("──") === 0;
        // 단계 전환 줄(2026-12-17) — 조금 크게, 플레이어 단계 초록·그 외(빌런 쪽) 빨강.
        var isStage = isSep && (line.indexOf("단계") >= 0 || line.indexOf("빌런 페이즈") >= 0);
        var stageCls = isStage ? (line.indexOf("플레이어 단계") >= 0 ? " stage-player" : " stage-villain") : "";
        return '<div class="pclog-line' + (isSep ? " sep" : "") + stageCls + '">' +
          (isStage ? esc(stripTags(line)) : formatLogLine(entry)) + '</div>';
      }).join("");
    }
    openSheet("#logModal");
    body.scrollTop = body.scrollHeight;
  });

  $("#menuBtn").addEventListener("click", function () {
    ensureGameMenuModal();
    openSheet("#gameMenuModal");
  });

  // ── 영웅 기본 행동 ───────────────────────────────────────────────────────
  function startAim() {
    if (!ST.heroForm) { toast("일상 형태에서는 회복만 됩니다. 형태를 바꿔 주세요."); return; }
    if (ST.heroExhausted) { toast("이미 소진됐어요. 다음 라운드에 준비됩니다."); return; }
    aim = "hero";
    aimAlly = null;
    renderAll();
    markAimTargets();
  }
  function startAllyAim(c) {
    aim = "ally";
    aimAlly = c.uid;
    renderAll();
    markAimTargets();
    $$('#allyRow [data-uid="' + String(c.uid).replace(/"/g, '\\"') + '"]').forEach(function (el) {
      el.classList.add("armed");
    });
  }
  // 조준 상태에서 대상 확정 — 영웅은 직접 명령, 동료는 명령 뒤 대상 프롬프트에 자동 응답
  function executeAimTarget(c) {
    var allyUid = aimAlly;
    var guard = (ST.minions || []).some(function (m) { return m.guard; });
    var wasp = allyUid && byUid(allyUid) && (byUid(allyUid).code === "29034" || byUid(allyUid).code === "32002");
    if (isEnemy(c) && c.role === "villain" && guard && !wasp) {
      toast("경호 하수인이 있어요 — 하수인을 먼저 공격하세요.");
      return;
    }
    aim = null; aimAlly = null; clearHint();
    closeFan();
    if (isEnemy(c)) {
      if (allyUid) {
        pendingAutoPick = { uid: c.uid, titles: ["공격 대상"] };
        API.allyAttack(allyUid, c.uid);
      } else API.attackTarget(c.uid);
    } else if (isSchemeCard(c)) {
      if (allyUid) {
        pendingAutoPick = { uid: c.uid, titles: ["음모 선택"] };
        API.allyThwart(allyUid, c.uid);
      } else API.thwartTarget(c.uid);
    }
    renderAll();
  }
  function markAimTargets() {
    if (!aim) return;
    var guard = (ST.minions || []).some(function (m) { return m.guard; });
    (ST.minions || []).forEach(markUid);
    if (!guard && ST.villain) markUid(ST.villain);
    if (ST.mainScheme) markUid(ST.mainScheme);
    (ST.sideSchemes || []).forEach(markUid);
    refreshPickDim();
  }
  function markUid(c) {
    if (!c || !c.uid) return;
    $$('[data-uid="' + String(c.uid).replace(/"/g, '\\"') + '"]').forEach(function (el) {
      el.classList.add("targetable");
    });
  }
  function isEnemy(c) {
    return !!c && (c.role === "villain" || c.role === "minion" || c.kind === "Villain" || c.kind === "Minion");
  }
  function isSchemeCard(c) {
    return !!c && (c.role === "main" || c.role === "scheme" || c.kind === "MainScheme" || c.kind === "SideScheme");
  }
  function cancelAim() {
    if (targeting && targeting.mandatory) return;   // 의무 선택은 취소 불가
    if (targeting) { var t = targeting; clearTargeting(); API.cancel(t.id); return; }
    if (aim) { aim = null; aimAlly = null; clearHint(); renderAll(); }
  }

  // ── 드래그 조준: 캐릭터를 누른 채 끌면 화살표, 대상 위에서 떼면 즉시 실행 ──
  var dragAim = null;   // {kind:"hero"|"ally", uid, x, y, id, active, svg, line, head}
  function dragCandidate(e) {
    if (payReq || targeting || prompt || mulliganOpen || heldPrompt) return null;
    if ($("#fanOverlay").classList.contains("on") || $("#modal").classList.contains("on") ||
        $("#promptSheet").classList.contains("on") || $("#mullSheet").classList.contains("on")) return null;
    var el = e.target.closest ? e.target.closest("[data-uid]") : null;
    if (!el || el.disabled) return null;
    if (el.id === "heroBtn") {
      if (!ST.heroForm || ST.heroExhausted) return null;
      return { kind: "hero", uid: ST.hero && ST.hero.uid, el: el };
    }
    if (el.closest("#allyRow")) {
      var c = byUid(el.dataset.uid);
      if (!c || c.role !== "ally" || c.exhausted) return null;
      return { kind: "ally", uid: c.uid, el: el };
    }
    return null;
  }
  function dragTargetAt(x, y) {
    var el = document.elementFromPoint(x, y);
    var card = el && el.closest ? el.closest("[data-uid]") : null;
    if (!card) return null;
    var c = byUid(card.dataset.uid);
    return (c && (isEnemy(c) || isSchemeCard(c))) ? { card: c, el: card } : null;
  }
  function endDragAim() {
    if (!dragAim) return;
    if (dragAim.svg && dragAim.svg.parentNode) dragAim.svg.parentNode.removeChild(dragAim.svg);
    $$(".drag-target").forEach(function (el) { el.classList.remove("drag-target"); });
    dragAim = null;
  }
  document.addEventListener("pointerdown", function (e) {
    if (e.button != null && e.button !== 0) return;
    var cand = dragCandidate(e);
    if (!cand) return;
    dragAim = { kind: cand.kind, uid: cand.uid, x: e.clientX, y: e.clientY, id: e.pointerId, active: false, svg: null };
  });
  document.addEventListener("pointermove", function (e) {
    if (!dragAim || e.pointerId !== dragAim.id) return;
    if (!dragAim.active) {
      if (Math.abs(e.clientX - dragAim.x) < 12 && Math.abs(e.clientY - dragAim.y) < 12) return;
      dragAim.active = true;
      endPress();   // 드래그 시작 — 롱프레스 상세 취소
      var NS = "http://www.w3.org/2000/svg";
      var svg = document.createElementNS(NS, "svg");
      svg.setAttribute("class", "drag-arrow");
      var line = document.createElementNS(NS, "line");
      line.setAttribute("class", "drag-arrow-line");
      var head = document.createElementNS(NS, "polygon");
      head.setAttribute("class", "drag-arrow-head");
      svg.appendChild(line); svg.appendChild(head);
      document.body.appendChild(svg);
      dragAim.svg = svg; dragAim.line = line; dragAim.head = head;
    }
    var x1 = dragAim.x, y1 = dragAim.y, x2 = e.clientX, y2 = e.clientY;
    var ang = Math.atan2(y2 - y1, x2 - x1);
    var hl = 18, hw = 9;
    dragAim.line.setAttribute("x1", x1); dragAim.line.setAttribute("y1", y1);
    dragAim.line.setAttribute("x2", x2 - Math.cos(ang) * hl * 0.7);
    dragAim.line.setAttribute("y2", y2 - Math.sin(ang) * hl * 0.7);
    dragAim.head.setAttribute("points",
      x2 + "," + y2 + " " +
      (x2 - Math.cos(ang) * hl + Math.cos(ang + Math.PI / 2) * hw) + "," +
      (y2 - Math.sin(ang) * hl + Math.sin(ang + Math.PI / 2) * hw) + " " +
      (x2 - Math.cos(ang) * hl - Math.cos(ang + Math.PI / 2) * hw) + "," +
      (y2 - Math.sin(ang) * hl - Math.sin(ang + Math.PI / 2) * hw));
    var t = dragTargetAt(x2, y2);
    $$(".drag-target").forEach(function (el) { if (!t || el !== t.el) el.classList.remove("drag-target"); });
    if (t) t.el.classList.add("drag-target");
  });
  document.addEventListener("pointerup", function (e) {
    if (!dragAim || e.pointerId !== dragAim.id) return;
    var d = dragAim;
    var wasActive = d.active;
    var t = wasActive ? dragTargetAt(e.clientX, e.clientY) : null;
    endDragAim();
    if (!wasActive) return;   // 그냥 탭 — 기존 클릭 흐름(조준 시작) 그대로
    suppressClickUntil = Date.now() + 600;
    if (!t) return;
    if (d.kind === "hero") { aim = "hero"; aimAlly = null; }
    else { aim = "ally"; aimAlly = d.uid; }
    executeAimTarget(t.card);
  });
  document.addEventListener("pointercancel", function (e) {
    if (dragAim && e.pointerId === dragAim.id) endDragAim();
  });

  function ensureDefendBar() {
    var bar = $("#defendBar");
    if (bar) return bar;
    bar = document.createElement("div");
    bar.id = "defendBar";
    bar.className = "pay-bar defendbar";
    bar.innerHTML =
      '<span class="pb-title" id="dbTitle">방어 선택</span>' +
      '<span class="pb-cnt" id="dbMath"></span>' +
      '<div class="db-kws" id="dbKws"></div>' +
      '<div class="db-stars" id="dbStars"></div>' +
      '<span class="pb-extras" id="dbBtns"></span>';
    document.body.appendChild(bar);
    return bar;
  }
  function kwColor(kw) {
    if (kw.indexOf("관통") >= 0) return "#FF6B6B";
    if (kw.indexOf("압살") >= 0) return "#F7931E";
    if (kw.indexOf("원거리") >= 0) return "#F2C14E";
    return "#9FC3F5";
  }
  function setTargeting(p) {
    var uids = {};
    targetingOptions = [];
    (p.options || []).forEach(function (o) {
      if ((o.enabled !== false) && o.uid) { uids[o.uid] = true; targetingOptions.push(o); }
    });
    var isDef = p.mode === "Defense";
    if (!isDef && !Object.keys(uids).length) return false;
    if (!isDef) {
      // 보드에 그려져 있지 않은 대상(버린 더미·덱 속 카드, 다른 플레이어 매트 등)은
      // 보드 탭으로 고를 수 없다 — 안내만 뜨고 탭할 카드가 없어 멈추던 문제
      // (메이크 더 콜 버린 더미 동료 등, 2026-12-17). 선택 창으로 대신 보여 준다.
      var offBoard = (p.options || []).some(function (o) {
        if (!o.enabled) return false;
        if (!o.uid) return true;
        var els = document.querySelectorAll('[data-uid="' + String(o.uid).replace(/"/g, '\\"') + '"]');
        for (var i = 0; i < els.length; i++)
          if (!els[i].closest("#promptSheet,#listSheet,#modal,#paySheet,#mullSheet")) return false;
        return true;
      });
      if (offBoard) { targetingOptions = []; return false; }
    }
    if (isDef) {
      // 방어 선택지는 uid 없이 온다 — 방어 가능한 영웅/동료와 이름이 맞는
      // 방어 수단 카드를 보드에서 직접 터치할 수 있게 표시 대상으로 모은다.
      var opts = p.options || [];
      var heroOpt = opts.some(function (o) { return o.enabled && (o.label || "").indexOf("방어한다") === 0; });
      var allyOpt = opts.some(function (o) { return o.enabled && (o.label || "").indexOf("동료가 방어") === 0; });
      if (heroOpt && ST.hero) uids[ST.hero.uid] = true;
      if (allyOpt) (ST.allies || []).forEach(function (a) { if (a && !a.exhausted) uids[a.uid] = true; });
      allCards().forEach(function (c) {
        if (!c || !c.name || (c.role !== "hand" && c.role !== "upgrade" && c.role !== "support")) return;
        if (opts.some(function (o) {
          return o.enabled && (o.label || "").indexOf(c.name) >= 0 &&
                 (o.label || "").indexOf("맞는다") < 0;
        })) uids[c.uid] = true;
      });
    }
    targeting = { id: p.id, mode: p.mode, title: p.title, uids: uids, cancelable: p.cancelable,
      // 의무 여부는 엔진의 cancelable을 그대로 따른다. 제목에 '버릴'이 있는지로
      // 추측하면 선택 가능한 버리기는 취소가 막히고, 제목이 다른 의무 선택은
      // 취소가 열려 첫 후보가 대신 골라졌다. 의무 선택은 엔진이
      // cancelable=false로 보낸다(PickCharacter mandatory 등).
      mandatory: !p.cancelable,
      options: p.options || [] };
    $("#hint").classList.remove("on");
    if (!isDef) {
      // 대상 선택 안내 — 맨 위에 효과 출처와 무슨 일이 일어나는지 띄운다.
      // 예: "스파이더 추적기! 음모에서 위협 3을 제거합니다. — 음모를 탭하세요"
      var head = effectHead(p);
      var what = effectMsg(p).replace(/\n+/g, " ");
      var tap = p.mode === "TargetScheme" ? "음모를 탭하세요"
        : p.mode === "TargetEnemy" ? "적을 탭하세요"
        : p.mode === "TargetCharacter" ? "캐릭터를 탭하세요"
        : p.mode === "TargetHand" ? "손패에서 고르세요" : "대상을 탭하세요";
      var hint = [head, what].filter(Boolean).join(" ");
      if (!hint) hint = stripTags(p.title || "대상 선택");
      if (p.playerLabel) hint = p.playerLabel + " — " + hint;
      $("#hintText").textContent = hint + " — " + tap;
      // 취소 버튼은 cancelable일 때만, 문구는 엔진의 cancelLabel 그대로
      // (간접 피해 배분의 '되돌리기'처럼 취소가 아닌 동작일 수 있다).
      $("#hintCancel").textContent = stripTags(p.cancelLabel || "취소");
      $("#hintCancel").style.display = p.cancelable ? "" : "none";
      $("#hint").classList.add("on");
      // 손패에서 고르는 선택은 손패를 자동으로 올려 준다 — 내려간 손패를
      // 먼저 탭해야 하는 줄 모르고 멈추던 문제.
      if (p.mode === "TargetHand") raiseHand();
    }
    if (isDef) {
      var bar = ensureDefendBar();
      $("#dbTitle").textContent = (p.playerLabel ? p.playerLabel + " — " : "") +
        stripTags(p.title || "방어 선택");
      var math = (p.attackWord && p.amount != null)
        ? ('<span class="boost-plus">' + esc(p.attackWord) + " " + num(p.baseAmount) + "</span>" +
           (num(p.boostIcons) > 0 ? ' <span class="boost-plus">+' + num(p.boostIcons) + "</span>" : "") +
           " = " + num(p.amount))
        : "";
      $("#dbMath").innerHTML = math;
      $("#dbMath").style.display = math ? "" : "none";
      var kws = (p.message || "").split(" · ").map(function (s) { return s.trim(); }).filter(Boolean);
      var kwBox = $("#dbKws");
      if (kws.length) {
        kwBox.innerHTML = kws.map(function (k) {
          return '<span style="color:' + kwColor(k) + ';font-weight:900">' + esc(stripTags(k)) + '</span>';
        }).join('<span style="color:#8B95A8"> · </span>');
        kwBox.style.display = "";
      } else { kwBox.innerHTML = ""; kwBox.style.display = "none"; }
      var stars = (p.boostStars || []).filter(function (s) { return s && (s.card || s.text); });
      var starBox = $("#dbStars");
      if (stars.length) {
        starBox.innerHTML = stars.map(function (s) {
          return '<div class="db-star-head">★ 부스트 — ' + esc(stripTags(s.card || "")) + '</div>' +
            (s.text ? '<div class="db-star-body">' + richText(s.text) + '</div>' : '');
        }).join("");
        starBox.style.display = "";
      } else { starBox.innerHTML = ""; starBox.style.display = "none"; }
      var btns = $("#dbBtns");
      // 하단 버튼은 '맞는다'만 — 방어는 보드의 영웅/동료/방어 수단 카드를 직접 터치한다.
      // (다른 플레이어의 교차 방어만 보드에 없어 작은 버튼으로 남긴다.)
      var takeOpt = (p.options || []).filter(function (o) { return (o.label || "").indexOf("맞는다") >= 0; })[0];
      // 교차 방어는 '공격 대상(p.playerIndex)과 다른 플레이어'의 선택지다.
      // playerIndex>0으로 거르면 2P가 맞을 때 1P(index 0) 교차 방어가 사라진다.
      var crossOpts = (p.options || []).filter(function (o) {
        return o.enabled && p.playerIndex >= 0 && o.playerIndex >= 0 &&
          o.playerIndex !== p.playerIndex;
      });
      btns.innerHTML =
        (takeOpt ? '<button type="button" class="pb-ok db-pass db-take" data-i="' + takeOpt.i + '"' +
          (takeOpt.enabled ? "" : " disabled") + '>맞는다</button>' : "") +
        crossOpts.map(function (o) {
          return '<button type="button" class="pb-ok db-pass" data-i="' + o.i + '">' + esc(o.label || "") + '</button>';
        }).join("");
      btns.querySelectorAll("button").forEach(function (b) {
        b.addEventListener("click", function (e) {
          e.stopPropagation();
          var id = targeting ? targeting.id : p.id;
          clearTargeting();
          prompt = null;
          lowerHand();
          API.answer(id, parseInt(b.dataset.i, 10));
        });
      });
      bar.classList.add("on");
      if (Object.keys(interruptUids()).length) raiseHand();
    }
    renderAll();
    if (targeting && !isDef) {
      // 후보가 전부 업그레이드·서포트 더미 안에 있으면(겹쳐 있어 직접 탭 불가)
      // 펼침 창을 자동으로 연다. 손패 등 다른 곳 후보가 섞이면 가리지 않는다.
      var pileCands = (ST.upgrades || []).slice().reverse()
        .concat((ST.supports || []).slice().reverse())
        .filter(function (c) { return c && targeting.uids[c.uid]; });
      if (pileCands.length && pileCands.length === Object.keys(targeting.uids).length)
        openFan("", pileCands.map(function (c) { return { card: c }; }));
    }
    return true;
  }
  function hintTextFor(p) {
    if (p.mode === "TargetEnemy") return (p.title || "대상") + " — 적을 탭하세요";
    if (p.mode === "TargetScheme") return (p.title || "대상") + " — 음모를 탭하세요";
    if (p.mode === "TargetCharacter") return (p.title || "대상") + " — 캐릭터를 탭하세요";
    if (p.mode === "TargetHand") return (p.title || "카드") + " — 손패에서 고르세요";
    return p.title || "대상을 고르세요";
  }
  function clearTargeting() {
    targeting = null;
    targetingOptions = [];
    $("#hint").classList.remove("on");
    var db = $("#defendBar");
    if (db) db.classList.remove("on");
    $$(".targetable,.defendable").forEach(function (el) { el.classList.remove("targetable", "defendable"); });
    refreshPickDim();
    refreshHand();   // 난입 가능 표시·밝기를 현재 상태로 되돌린다
  }

  function showHint(text, cancelable) {
    $("#hint").classList.remove("on");
  }
  function clearHint() { $("#hint").classList.remove("on"); }
  $("#hintCancel").addEventListener("click", cancelAim);

  // ── 엔진 선택 창 ──────────────────────────────────────────────────────────
  function applyPrompt(p) {
    if (revealHold && !$("#reveal").classList.contains("on")) revealHold = false;
    if (revealHold) { heldPrompt = p; return; }   // 부스트 카드를 탭하면 그때 다음 단계로
    if (pendingAutoPick) {
      var ap = pendingAutoPick;
      pendingAutoPick = null;
      var hit = (p.options || []).filter(function (o) { return o.enabled && o.uid === ap.uid; })[0];
      if (hit && ap.titles.indexOf(p.title || "") >= 0) { API.answer(p.id, hit.i); return; }
      // 예상과 다른 프롬프트면 자동 응답을 버리고 평소대로 보여 준다.
    }
    prompt = p;
    var targetMode = (p.mode === "Defense" || p.mode === "TargetEnemy" || p.mode === "TargetScheme" || p.mode === "TargetCharacter" || p.mode === "TargetHand");
    // 게임 종료 뒤 캠페인 보상(afterGame)은 종료 화면 위에 선택 창으로 띄운다.
    // 보드 탭 방식이면 종료 화면에 가려 탭할 수 없으므로 시트 방식을 강제한다.
    if (targetMode && !p.allowMulti && !p.afterGame) {
      if (setTargeting(p)) { prompt = null; closeSheet("#promptSheet"); return; }
    }
    clearTargeting();
    renderPromptSheet(p);
    refreshHand();
  }

  function cleanPromptMsg(p) {
    var msg = cleanBoostText(String(p.message || "").trim());
    if (!msg) return "";
    // 괄호 안 수치 정보(비용 등)는 필수라 남긴다.
    var parens = [];
    msg.replace(/\(([^)]*\d[^)]*)\)/g, function (_, inner) { parens.push(inner.trim()); return ""; });
    var sentences = msg.replace(/\.\s+/g, ".\n").split(/\n+/).map(function (x) { return x.trim(); }).filter(Boolean);
    var kept = sentences.filter(function (x) {
      if (/[?？]$/.test(x) || /할까요|하시겠|고르세요|선택하세요|골라 주세요|눌러|클릭|탭하/.test(x)) return false;
      return /\d/.test(x);   // 수치가 없는 서술 문장은 부가 설명으로 보고 지운다
    });
    var out = kept.join(" ");
    parens.forEach(function (x) { if (out.indexOf(x) < 0) out = out ? out + " (" + x + ")" : x; });
    return out;
  }

  function effectTitle(p) {
    var title = String(p.title || "").trim();
    var src = String(p.effectSource || p.sourceName || p.previewName || "").trim();
    if (!src || title.indexOf("—") >= 0) return title || "선택";
    var hay = (p.previewText || "") + " " + title + " " + (p.message || "");
    var kw = /강제 반응/.test(hay) ? "강제 반응" : /강제 난입/.test(hay) ? "강제 난입"
      : /난입/.test(hay) ? "난입" : /반응/.test(hay) ? "반응"
      : /(히어로 행동|일상 행동|행동)/.test(hay) ? "행동" : "";
    if (!kw) return title || src;
    if (title === src || !title || /반응|난입/.test(title)) return src + " — " + kw + "!";
    return title;
  }
  // 효과 출처 문구 — 창 맨 위에 "카드 이름!"과 무슨 일이 일어나는지 보여 준다.
  // 출처는 엔진이 실제 발동 카드에서 추적해 실어 보낸다(effectSource).
  function effectHead(p) {
    var src = String(p.effectSource || "").trim();
    if (!src) return "";
    var title = String(p.title || "");
    if (title.indexOf(src) >= 0) return "";   // 제목에 이미 카드 이름이 있다
    return src + "!";
  }
  function effectMsg(p) {
    var lines = [];
    var summary = stripTags(String(p.effectSummary || "").trim());
    var message = stripTags(String(p.message || "").trim());
    if (summary) lines.push(summary);
    if (message && message !== summary && lines.join(" ").indexOf(message) < 0) lines.push(message);
    return lines.join("\n");
  }
  function sourceCardOf(p) {
    // 출처 카드는 코드로만 연결한다 — 이름이 같은 다른 카드(동명 동료 등)를
    // 잘못 집지 않게 이름 매칭은 쓰지 않는다.
    var code = p.effectSourceCode || p.previewUid || "";
    if (!code) return null;
    var found = allCards().filter(function (x) { return x && x.code === code; })[0];
    if (found) return found;
    if (p.effectSourceCode) return { code: code,
      name: p.effectSource || p.previewName || p.sourceName || p.title || "",
      type: p.effectSourceType || p.previewType || "",
      text: p.effectSourceText || p.previewText || "",
      boostText: p.previewBoostText || "" };
    return { code: code, name: p.previewName || p.sourceName || p.title || "",
      type: p.previewType || "", text: p.previewText || "", boostText: p.previewBoostText || "" };
  }
  // 조우 공개 멘트 — "조우카드 공개! (1/3)", 수렁/쇄도 추가분은 뒤에 사유를 붙인다.
  function encounterTitle(p) {
    var t = "조우카드 공개!";
    if (num(p.encounterTotal) > 0 && num(p.encounterIndex) > 0) {
      t += " (" + num(p.encounterIndex) + "/" + num(p.encounterTotal) + ")";
      if (p.encounterReason) t += " - " + p.encounterReason;
    }
    return t;
  }
  function renderPromptSheet(p) {
    var isEncounter = p.mode === "EncounterReveal";
    promptTapIndex = null;
    promptPeekCard = null;
    promptImmediate = false;
    $("#promptSheet").classList.toggle("encounter", isEncounter);
    // afterGame(캠페인 보상 등)은 게임 종료 화면(z85)보다 위(z86)에 뜬다 — PC판에서
    // 선택 창이 종료 화면 위에 얹히는 것과 같은 순서. 안 그러면 보상 선택이
    // 종료 화면 아래 깔려 고를 수 없고 엔진이 영원히 기다린다(소프트락).
    $("#promptSheet").classList.toggle("after-game", !!p.afterGame);
    $("#promptSheet").classList.remove("reaction", "tap-advance", "encounter-card");
    var playerHtml = p.playerLabel
      ? '<span class="player-label">' + esc(p.playerLabel) + "</span>" : "";
    if (isEncounter) {
      $("#prTitle").innerHTML =
        '<span class="enc-title">' + esc(encounterTitle(p)) + "</span>" +
        (p.title ? '<span class="enc-name">' + esc(p.title) + "</span>" : "") + playerHtml;
    } else {
      var head = effectHead(p);
      $("#prTitle").innerHTML = (head
        ? '<span class="fx-head">' + esc(head) + "</span>" : "") +
        '<span class="fx-title">' + esc(stripTags(effectTitle(p))) + "</span>" + playerHtml;
    }
    var badge = $("#prBadge");
    var attackTitle = p.attackTitle || "";
    var useBadge = (p.mode === "Defense" && num(p.amount) > 0) || attackTitle;
    if (useBadge) {
      badge.style.display = "";
      badge.textContent = stripTags(attackTitle) || ("공격 " + num(p.amount));
    } else {
      badge.style.display = "none";
    }
    // 출처가 있는 효과 창은 설명 문장을 지우지 않고 그대로 보여 준다.
    var msg = isEncounter ? "" : (p.effectSource ? effectMsg(p) : cleanPromptMsg(p));
    if (p.mode === "Defense" && num(p.amount) > 0) {
      var line = "공격 " + num(p.amount);
      if (num(p.boostIcons) > 0) line = p.attackWord + " " + num(p.baseAmount) + " +" + num(p.boostIcons) + " = " + num(p.amount);
      msg = (msg ? msg + "\n" : "") + line;
      if (p.defense) msg += "\n내 방어력 " + num(p.defense);
      if (p.boostStars && p.boostStars.length) {
        msg += "\n" + p.boostStars.map(function (b) { return "★ " + b.card + ": " + b.text; }).join("\n");
      }
    }
    $("#prMsg").textContent = stripTags(msg);
    $("#prMsg").style.display = msg ? "" : "none";

    var opts = $("#prOpts");
    // 손패 버림은 이름 목록이 아니라 손패에 있는 카드 모양 그대로 — 손패와 같은
    // 잘라내기(crop-hand)·같은 비율(300:324)로 모든 카드를 통일한다.
    var handCards = !!p.handCards && (p.options || []).length &&
      (p.options || []).every(function (o) { return o.code; });
    opts.classList.toggle("handcards", handCards);
    $("#promptSheet").classList.toggle("handdiscard", handCards);
    if (handCards) $("#promptSheet .mcbox").style.setProperty("--hd-n", (p.options || []).length);
    else $("#promptSheet .mcbox").style.removeProperty("--hd-n");
    // PC판 ChoiceUi.IsSkipChoice와 같은 판정 — '아무 것도 하지 않기' 선택지인가.
    // '그냥 받는다 (피해 5)'처럼 꼬리표가 붙은 변형도 같은 선택지로 본다.
    var skipLabels = ["넘어간다", "취소", "사용하지 않는다", "그만둔다", "그냥 둔다", "그냥 받는다", "그냥 맞는다", "건너뛴다"];
    var isSkipOpt = function (o) {
      var lab = String((o && o.label) || "").trim();
      return skipLabels.some(function (x) {
        if (lab === x) return true;
        if (lab.indexOf(x) === 0 && lab.length > x.length)
          return " (:—-".indexOf(lab.charAt(x.length)) >= 0;
        return false;
      });
    };
    // 다중 선택 난입 창(비상사태·큰 힘에는 큰 책임이 따른다·난입 목록)도
    // 일반 반응 창과 같은 반반 레이아웃으로 보여 준다. 예전에는 allowMulti라
    // 반응 레이아웃 조건에서 빠져 카드가 가운데 뜨고 [사용한다 토글]/[확인]/
    // [넘어간다] 세 버튼이 나왔다. 고른 카드를 즉시 쓰고, 남은 난입 카드가
    // 있으면 엔진이 다시 묻는 구조라 확인 버튼이 필요 없다.
    var multiInterrupt = !!p.allowMulti && !handCards &&
      (p.mode === "Interrupt" ||
       /반응|난입|interrupt|response/i.test((p.title || "") + " " + (p.message || "") + " " + (p.sourceName || "")));
    var enabledOpts = (p.options || []).filter(function (o) { return o.enabled; });
    var confirmOnly = !handCards && !p.allowMulti && !p.cancelable &&
      (!(p.options || []).length || (enabledOpts.length === 1 &&
        /^(확인|닫기|넘어간다|넘기기|계속|알겠다|ok)$/i.test(String(enabledOpts[0].label || "").trim())));
    // 카드 선택 창 — PC판 ShowCardChoice와 같은 기준: 덱 탐색(forceCardChoice)은
    // 전 옵션이 비활성이어도 본 카드를 그림으로 보여 주고, 일반(Dialog) 선택도
    // 선택지가 전부 카드면 이름 목록이 아니라 카드 그림으로 고른다.
    var cardChoice = !isEncounter && !handCards && !multiInterrupt && !confirmOnly &&
      (p.options || []).length >= 1 &&
      (p.options || []).every(function (o) { return o.code; }) &&
      (!!p.forceCardChoice || p.mode === "Dialog");
    opts.classList.toggle("cardchoice", cardChoice);
    $("#promptSheet").classList.toggle("cardchoice", cardChoice);
    // 동명 카드 구분 — 라벨이 겹치면 종류를 함께 적는다(그림·롱프레스 상세와 병행).
    var labelCount = {};
    (p.options || []).forEach(function (o) {
      var k = stripTags(o.label || ""); labelCount[k] = (labelCount[k] || 0) + 1;
    });
    var emphasizeFirst = !handCards && !cardChoice && (p.options || []).length > 0 && (p.options || []).length <= 3;
    opts.innerHTML = (p.options || []).map(function (o, oi) {
      var dupLabel = labelCount[stripTags(o.label || "")] > 1;
      var sub = o.detail || (dupLabel && o.type ? o.type : "");
      if (handCards) {
        return '<button class="mcopt pr-handcard" data-i="' + o.i + '" data-optpeek="' + o.i + '"' +
          (o.uid ? ' data-uid="' + esc(o.uid) + '"' : "") +
          (o.enabled ? "" : " disabled") +
          (p.allowMulti ? ' aria-pressed="false"' : "") +
          ' aria-label="' + esc(stripTags(o.label + (o.detail ? " " + o.detail : ""))) + '">' +
          art({ code: o.code, name: o.label }, { cls: "art", name: false, crop: "hand" }) +
          "</button>";
      }
      if (cardChoice) {
        return '<button class="mcopt pr-card" data-i="' + o.i + '" data-optpeek="' + o.i + '"' +
          (o.enabled ? "" : " disabled") +
          (p.allowMulti ? ' aria-pressed="false"' : "") +
          ' aria-label="' + esc(stripTags(o.label + (sub ? " " + sub : ""))) + '">' +
          '<span class="pr-card-art">' +
            art({ code: o.code, name: o.name || o.label }, { cls: "art", name: false, crop: "hand" }) +
          "</span>" +
          '<span class="opt-label pr-card-name">' + esc(stripTags(o.label)) +
            (sub ? '<span class="d">' + esc(stripTags(sub)) + "</span>" : "") + "</span>" +
          (o.playerIndex >= 0 ? '<span class="k">P' + (o.playerIndex + 1) + "</span>" : "") +
          "</button>";
      }
      // 일반·반응 옵션도 카드 그림(작은 썸네일)과 롱프레스 상세를 붙인다.
      // 단일 반응처럼 왼쪽에 같은 카드가 크게 뜨는 경우는 중복이라 생략한다.
      var thumb = (o.code && !((p.options || []).length === 1 && o.code === p.previewUid))
        ? '<span class="opt-thumb">' +
            art({ code: o.code, name: o.name || o.label }, { cls: "art", name: false, crop: "hand" }) +
          "</span>" : "";
      return '<button class="mcopt' + (emphasizeFirst && oi === 0 && o.enabled && !isSkipOpt(o) ? " primary-opt" : "") +
        (isSkipOpt(o) ? " skip-opt" : "") +
        '" data-i="' + o.i + '"' + (o.code ? ' data-optpeek="' + o.i + '"' : "") +
        (o.enabled ? "" : " disabled") +
        (p.allowMulti && !multiInterrupt ? ' aria-pressed="false"' : "") + ">" +
        thumb +
        '<span class="opt-label">' + esc(stripTags(o.label)) + (sub ? '<span class="d">' + esc(stripTags(sub)) + "</span>" : "") + "</span>" +
        (o.playerIndex >= 0 ? '<span class="k">P' + (o.playerIndex + 1) + "</span>" : "") +
        "</button>";
    }).join("");
    var noOpts = !(p.options || []).length;
    // 손패 버림 — 버튼 하나: 고른 카드가 있으면 [버린다], 없으면 [넘기기]. 취소 버튼은 없다.
    var handMulti = handCards && p.allowMulti;
    // 확인만 있는 알람(선택지 없음, 또는 확인류 선택지 하나뿐)과 조우 알람은
    // 확인 버튼 없이 화면을 터치하면 넘어간다. (enabledOpts/confirmOnly는 위에서 계산)
    if (isEncounter) {
      promptTapIndex = enabledOpts.length ? enabledOpts[0].i : -1;
    } else if (confirmOnly) {
      promptTapIndex = enabledOpts.length ? enabledOpts[0].i : -1;
    }
    var tapAdvance = promptTapIndex != null;
    $("#promptSheet").classList.toggle("tap-advance", tapAdvance);
    $("#prOk").style.display = (!tapAdvance && (p.allowMulti || noOpts)) ? "" : "none";
    $("#prOk").textContent = handMulti ? (p.emptyConfirmLabel || "넘기기") : "확인";
    $("#prOk").disabled = handMulti && num(p.multiMinPick) > 0;
    // 선택지에 이미 '넘어간다' 같은 거절 선택지가 있으면 같은 뜻의 취소 버튼을
    // 중복으로 두지 않는다(PC판 ChoiceUi.ShowCancel과 같은 기준).
    // 거절 선택지가 없을 때는 취소가 유일한 탈출구라 그대로 둔다.
    var dupCancel = (p.options || []).some(function (o) {
      return o.enabled && (isSkipOpt(o) || (p.cancelLabel && o.label === p.cancelLabel));
    });
    $("#prCancel").style.display = (!tapAdvance && !handMulti && p.cancelable && !dupCancel) ? "" : "none";
    $("#prCancel").textContent = p.cancelLabel || "취소";
    if (isEncounter) {
      // 왼쪽 절반은 카드로만 채우고, 오른쪽 절반에 제목/이름/효과 텍스트.
      var found = p.previewUid
        ? allCards().filter(function (x) { return x && x.code === p.previewUid; })[0]
        : null;
      promptPeekCard = sourceCardOf(p);
      var encText = (promptPeekCard && promptPeekCard.text) || p.previewText || "";
      var encScheme = /음모|Scheme/i.test((promptPeekCard && (promptPeekCard.type || promptPeekCard.kind)) || p.previewType || "");
      if (p.previewUid) $("#promptSheet").classList.add("encounter-card");
      opts.innerHTML = p.previewUid
        ? '<div class="enc-layout"><span class="enc-img' + (encScheme ? " wide" : "") + '" data-peek="1"' +
          (found && found.uid ? ' data-uid="' + esc(found.uid) + '"' : "") + '>' +
          (encScheme
            ? '<img draggable="false" src="' + esc(cardSrc(p.previewUid)) + '" alt="" onerror="this.remove()">'
            : art({ code: p.previewUid }, { cls: "art", name: false, crop: "hand" })) + '</span>' +
          '<div class="enc-side">' +
            '<span class="enc-title">' + esc(encounterTitle(p)) + "</span>" +
            (p.title ? '<span class="enc-name">' + esc(p.title) + "</span>" : "") +
            (p.playerLabel ? '<span class="player-label">' + esc(p.playerLabel) + "</span>" : "") +
            (encText ? '<div class="enc-text">' + richTextForm(encText) + "</div>" : "") +
          "</div></div>"
        : "";
    } else if (!tapAdvance && !handCards && !cardChoice && (!p.allowMulti || multiInterrupt) &&
               (p.options || []).length >= 1 && (p.options || []).length <= 6 &&
               (p.previewUid || /반응|난입|interrupt|response/i.test(
                 (p.title || "") + " " + (p.message || "") + " " + (p.sourceName || "")))) {
      // 반응 창: 왼쪽 절반 정중앙에 카드, 오른쪽 절반 맨 위에 카드명,
      // 줄 띄고 종류(반응/강제 반응 등), 오른쪽 절반 중앙에 선택지들.
      var srcCard = sourceCardOf(p);
      if (!srcCard) {
        // 카드 정보가 없으면 빈 절반을 만들지 않고 일반 선택 창으로 둔다.
        if (p.previewUid) {
          promptPeekCard = sourceCardOf(p);
          opts.innerHTML = '<span class="pr-preview-wrap" data-peek="1"><img class="pr-preview" src="' + esc(cardSrc(p.previewUid)) + '" alt="" onerror="this.remove()"></span>' + opts.innerHTML;
        }
      } else {
      $("#promptSheet").classList.add("reaction");
      promptPeekCard = srcCard;
      // 다중 난입은 [사용한다]/[넘어간다]만 — 확인 버튼 없이 고른 즉시 실행.
      promptImmediate = multiInterrupt;
      if (promptImmediate) $("#prOk").style.display = "none";
      var heroHtml = '<button type="button" class="reaction-hero" data-peek="1"' +
          (srcCard.uid ? ' data-uid="' + esc(srcCard.uid) + '"' : "") +
          ' aria-label="' + esc(srcCard.name || "") + '">' +
          art(srcCard, { cls: "art", name: false, crop: "hand" }) + "</button>";
      var cancelHtml = (p.cancelable && !dupCancel)
        ? '<button type="button" class="mcopt reaction-cancel"><span>' + esc(p.cancelLabel || "넘어간다") + "</span></button>" : "";
      if (cancelHtml) $("#prCancel").style.display = "none";
      var kindRe = /(강제 반응|강제 난입|히어로 반응|히어로 난입|일상 반응|일상 난입|반응|난입|행동)/;
      var kindMatch = plainText((p.title || "") + " " + (p.message || "")).match(kindRe) ||
        plainText(p.previewText || srcCard.text || "").match(kindRe);
      var srcName = p.effectSource || p.sourceName || p.previewName || srcCard.name || "";
      opts.innerHTML = '<div class="reaction-layout">' +
        '<div class="reaction-card">' + heroHtml + "</div>" +
        '<div class="reaction-side">' +
          (srcName ? '<div class="reaction-name">' + esc(srcName) + "</div>" : "") +
          (p.playerLabel ? '<div class="player-label">' + esc(p.playerLabel) + "</div>" : "") +
          (kindMatch ? '<div class="reaction-kind">' + esc(kindMatch[1]) + "</div>" : "") +
          '<div class="reaction-opts">' + opts.innerHTML + cancelHtml + "</div>" +
        "</div></div>";
      }
      // 선택지 하나면 [사용한다]/[넘어간다] 두 버튼으로 즉시 실행.
      if (enabledOpts.length === 1 && p.cancelable) {
        var onlyBtn = opts.querySelector(".reaction-opts .mcopt:not(.reaction-cancel) .opt-label");
        var onlyLabel = String(enabledOpts[0].label || "");
        if (onlyBtn && (onlyLabel.indexOf("—") >= 0 || (p.sourceName && onlyLabel.indexOf(p.sourceName) >= 0)))
          onlyBtn.textContent = "사용한다";
      }
    } else if ((p.effectSourceCode || p.previewUid) && !tapAdvance && !cardChoice) {
      // 미리보기 카드를 꾹 누르면 상세 — img는 pointer-events가 없어 감싸는 span이 받는다.
      // 그림과 상세는 같은 카드(effectSourceCode 우선)여야 한다.
      promptPeekCard = sourceCardOf(p);
      if (promptPeekCard && promptPeekCard.code)
        opts.innerHTML = '<span class="pr-preview-wrap" data-peek="1"><img class="pr-preview" src="' + esc(cardSrc(promptPeekCard.code)) + '" alt="" onerror="this.remove()"></span>' + opts.innerHTML;
    }
    if (tapAdvance && !isEncounter) opts.innerHTML = "";
    openSheet("#promptSheet");
  }

  $("#prOpts").addEventListener("click", function (e) {
    if (e.target.closest(".reaction-cancel")) { $("#prCancel").click(); return; }
    var b = e.target.closest(".mcopt");
    if (!b || b.disabled || !prompt) return;
    var i = parseInt(b.dataset.i, 10);
    if (prompt.allowMulti && !promptImmediate) {
      var on = b.getAttribute("aria-pressed") === "true";
      b.setAttribute("aria-pressed", on ? "false" : "true");
      if (prompt.handCards) {
        var selCount = $$("#prOpts .mcopt[aria-pressed='true']").length;
        $("#prOk").textContent = selCount > 0 ? (prompt.confirmLabel || "버린다") : (prompt.emptyConfirmLabel || "넘기기");
        $("#prOk").disabled = selCount < num(prompt.multiMinPick);
      }
      return;
    }
    var id = prompt.id;
    prompt = null;
    closeSheet("#promptSheet");
    refreshHand();
    API.answer(id, i);
  });
  $("#prOk").addEventListener("click", function () {
    if (!prompt || $("#prOk").disabled) return;
    var sel = [];
    $$("#prOpts .mcopt[aria-pressed='true']").forEach(function (b) { sel.push(parseInt(b.dataset.i, 10)); });
    var id = prompt.id;
    var multi = prompt.allowMulti;
    prompt = null;
    closeSheet("#promptSheet");
    refreshHand();
    if (multi) API.answerMulti(id, sel); else API.answer(id, -1);
  });
  $("#prCancel").addEventListener("click", function () {
    if (!prompt) return;
    var id = prompt.id;
    prompt = null;
    promptTapIndex = null;
    closeSheet("#promptSheet");
    refreshHand();
    API.cancel(id);
  });
  // 조우 알람·확인만 있는 알람: 확인 버튼 없이 화면 어디를 터치해도 넘어간다.
  // (이미지를 꾹 눌러 상세를 본 뒤의 클릭은 롱프레스 억제가 막는다.)
  $("#promptSheet").addEventListener("click", function () {
    if (!prompt || promptTapIndex == null) return;
    var id = prompt.id;
    var idx = promptTapIndex;
    prompt = null;
    promptTapIndex = null;
    promptPeekCard = null;
    closeSheet("#promptSheet");
    refreshHand();
    API.answer(id, idx);
  });

  // ── 결제 창 — 자원 아이콘은 ui/res/*.png ─────────────────────────────────
  function resIcon(t) {
    var name = t === "energy" ? "res_energy" : t === "mental" ? "res_mental" : t === "physical" ? "res_physical" : "res_wild";
    return '<img class="res" src="' + uiSrc("res/" + name) + '" alt="' + resName(t) + '">';
  }
  function ensurePayBar() {
    var bar = $("#payBar");
    if (bar) return bar;
    bar = document.createElement("div");
    bar.id = "payBar";
    bar.className = "pay-bar";
    bar.innerHTML =
      '<span class="pb-title" id="pbTitle"></span>' +
      '<span class="pb-req" id="pbReq"></span>' +
      '<span class="pb-cnt" id="pbCnt">0 / 0</span>' +
      '<span class="pb-extras" id="pbExtras"></span>' +
      '<button type="button" class="pb-ok" id="pbOk" disabled>지불하기</button>' +
      '<button type="button" class="pb-cancel" id="pbCancel">취소</button>';
    $(".board").appendChild(bar);
    $("#pbOk").addEventListener("click", function () {
      if (!payReq || !paySatisfied(payReq, paySelectedOptions())) return;
      var id = payReq.id, sel = paySelected();
      finishPay(function () { API.pay(id, sel); });
    });
    // 취소는 바깥 탭에만 기대지 않고 바 안에 명시 버튼으로 둔다.
    // 자동 지불 버튼은 넣지 않는다 — 자원은 전부 수동으로 고른다.
    $("#pbCancel").addEventListener("click", function () { cancelPay(); });
    return bar;
  }
  function closePayUi() {
    closeSheet("#paySheet");
    var bar = $("#payBar");
    if (bar) bar.classList.remove("on");
    document.body.classList.remove("paying");
    markPayCards();
  }
  // 지불 종료/취소 공통 정리 — payReq·targeting·지불 UI 잔류가 없게 한다.
  function finishPay(send) {
    payReq = null;
    if (targeting) clearTargeting();
    closePayUi();
    if (send) send();
  }
  function cancelPay() {
    if (!payReq) { finishPay(null); return; }
    var id = payReq.id;
    finishPay(function () { API.cancel(id); });
  }
  // 자원 옵션 토글 — PC판 PaymentToggle과 같은 규칙: 같은 카드(uid)의 양수
  // 옵션은 한꺼번에 켜고 끈다(샤와르마·잭팟!처럼 한 카드가 여러 종류 자원을
  // 주는 경우 첫 옵션만 켜지면 나머지 자원이 결제에서 빠진다).
  // 0값 옵션(자원 없는 카드)은 토글되지 않는다.
  function togglePayOption(opt) {
    if (!payReq || !opt || num(opt.value) <= 0) return;
    var group = opt.uid
      ? (payReq.options || []).filter(function (o) { return o.uid === opt.uid && num(o.value) > 0; })
      : [opt];
    var sel = {};
    paySelected().forEach(function (i) { sel[i] = true; });
    var next = !group.some(function (o) { return sel[o.i]; });
    group.forEach(function (o) {
      var b = document.querySelector('#payOpts .mcopt[data-i="' + o.i + '"]');
      if (b) b.setAttribute("aria-pressed", next ? "true" : "false");
      var eb = document.querySelector('#pbExtras .pb-extra[data-i="' + o.i + '"]');
      if (eb) eb.classList.toggle("on", next);
    });
    updatePayTotal();
    markPayCards();
  }
  function togglePayByUid(uid) {
    if (!payReq || !uid) return;
    var matched = (payReq.options || []).filter(function (o) {
      return o.uid === uid && num(o.value) > 0;
    })[0];
    if (matched) togglePayOption(matched);
  }
  function markPayCards() {
    $$(".payable").forEach(function (el) { el.classList.remove("payable"); });
    $$(".pay-selected").forEach(function (el) { el.classList.remove("pay-selected"); });
    $$(".pay-playing").forEach(function (el) { el.classList.remove("pay-playing"); });
    $$(".pay-pop").forEach(function (el) {
      el.classList.remove("pay-pop");
      el.style.removeProperty("--pi");
    });
    if (!payReq) { refreshPickDim(); return; }
    if (payReq.playingUid) {
      var pq = '[data-uid="' + String(payReq.playingUid).replace(/"/g, '\\"') + '"]';
      $$(pq).forEach(function (el) { el.classList.add("pay-playing"); });
    }
    var selMap = {};
    paySelected().forEach(function (i) { selMap[i] = true; });
    var payableUids = {}, selectedUids = {};
    (payReq.options || []).forEach(function (o) {
      if (!o.uid || num(o.value) <= 0) return;   // 0값(자원 없음)은 낼 수 있는 카드로 표시하지 않는다
      payableUids[o.uid] = true;
      if (selMap[o.i]) selectedUids[o.uid] = true;
    });
    Object.keys(payableUids).forEach(function (uid) {
      var q = '[data-uid="' + String(uid).replace(/"/g, '\\"') + '"]';
      $$(q).forEach(function (el) {
        el.classList.add("payable");
        if (selectedUids[uid]) el.classList.add("pay-selected");
      });
    });
    ["#upgradePile", "#supportPile"].forEach(function (pileSel) {
      var pops = $$(pileSel + " .stackcard.payable");
      for (var i = 0; i < pops.length; i++) {
        pops[i].classList.add("pay-pop");
        // 업그레이드 지불 튀어나옴은 왼쪽→오른쪽으로 벌어져 DOM(배열) 순서면
        // 더미에서 보이는 순서와 반대가 된다. 서포트는 오른쪽 기준이라 그대로 맞다.
        pops[i].style.setProperty("--pi", pileSel === "#upgradePile" ? pops.length - 1 - i : i);
      }
    });
    refreshPickDim();
  }
  // 결제 요구 설명 — 무엇을 내야 하는지 한 줄로(PC판 PaymentRequirementLine 대응).
  function payRequirementText(r) {
    var parts = [];
    if (r.requireMix) parts.push(mixText(r.requireMix) + " 각 1개");
    else if (r.requirePhysical) parts.push("육체 자원 " + Math.max(0, num(r.physicalNeeded)) + "개");
    else if (r.requireEnergy) parts.push("에너지 자원 " + Math.max(1, num(r.energyNeeded)) + "개");
    else if (r.openAmount) parts.push("자원 " + Math.max(1, num(r.minAmount)) + "개 이상");
    else if (num(r.cost) > 0) parts.push("자원 " + num(r.cost) + "개");
    else parts.push("자원 0개");
    // 헬리캐리어 할인은 cost에 이미 반영된 표시 전용 값 — 또 빼지 않는다.
    if (num(r.discountInfo) > 0) parts.push("(헬리캐리어 -" + num(r.discountInfo) + ")");
    var msg = stripTags(String(r.message || "").trim());
    if (msg && parts.join(" ").indexOf(msg) < 0) parts.push(msg);
    return parts.join(" ");
  }
  function applyPay(r) {
    // 낼 수 있는 자원으로 요구(총액·종류)를 채울 수 없으면 결제 창을 열지 않고
    // 알람만 띄운다. 총합만 보면 육체 요구에 정신 자원만 있는 경우를 놓친다.
    if (!paySatisfied(r, r.options || [])) {
      finishPay(null);
      showResourceAlarm();
      API.cancel(r.id);
      return;
    }
    payReq = r;
    clearTargeting();
    clearHint();
    $("#payOpts").innerHTML = (r.options || []).map(function (o) {
      var label = o.name || o.label || "자원";
      var who = o.source === "help"
        ? ((o.helpFromLabel || (o.helpFromIndex >= 0 ? "플레이어 " + (o.helpFromIndex + 1) : "")) + " 대납")
        : srcName(o.source);
      return '<button class="mcopt" data-i="' + o.i + '" aria-pressed="false"' +
        (o.code ? ' data-paypeek="' + o.i + '"' : "") + ">" + resIcon(o.type) +
        '<span class="opt-label">' + esc(label) + '<span class="d">' + esc(resName(o.type) + " · " + o.value + " · " + who) + "</span></span>" +
        '<span class="k">' + esc(resName(o.type)) + "</span></button>";
    }).join("");
    var bar = ensurePayBar();
    // 혼합 요구는 제목에 종류를 붙여 보여 준다(예: 카드명 (에너지 + 정신 + 육체)).
    // 육체/에너지 단일 요구는 아래 개수 표시 앞에 종류가 붙는다(육체 0 / 1).
    $("#pbTitle").textContent = stripTags(r.cardKo ? r.cardKo : (r.title || "비용 지불"));
    $("#pbReq").textContent = payRequirementText(r);
    $("#pbOk").textContent = stripTags(r.confirmLabel || "지불하기");
    $("#pbCancel").textContent = stripTags(r.cancelLabel || "취소");
    var extras = (r.options || []).filter(function (o) {
      if (num(o.value) <= 0) return false;   // 0값 옵션은 버튼으로도 고를 수 없다
      // 다른 플레이어 대납처럼 보드에 없는 카드는 지불 창 버튼으로 고를 수 있게 한다.
      return !o.uid || o.source === "help" ||
        !document.querySelector('[data-uid="' + String(o.uid).replace(/"/g, '\\"') + '"]');
    });
    $("#pbExtras").innerHTML = extras.map(function (o) {
      // 대납·보드 밖 자원은 플레이어와 자원 종류까지 적어 동명 카드를 구분한다.
      // 엔진 라벨에는 이미 "카드명 (자원) — P2 대납"이 들어 있다.
      var text = o.source === "help"
        ? (stripTags(o.label || "") || ((o.name || "자원") + " · " + resName(o.type)))
        : ((o.name || stripTags(o.label || "") || resName(o.type)) + " · " + resName(o.type) +
           (num(o.value) > 1 ? " " + num(o.value) : ""));
      return '<button type="button" class="pb-extra" data-i="' + o.i + '"' +
        (o.code ? ' data-paypeek="' + o.i + '"' : "") + ">" + esc(text) + "</button>";
    }).join("");
    $$("#pbExtras .pb-extra").forEach(function (eb) {
      eb.addEventListener("click", function () {
        // 같은 카드의 양수 옵션은 함께 토글된다(대납 다중 자원 카드 포함).
        togglePayOption(payOptionByIndex(parseInt(eb.dataset.i, 10)));
      });
    });
    updatePayTotal();
    bar.classList.add("on");
    document.body.classList.add("paying");
    if ((r.options || []).some(function (o) { return o.source === "hand"; })) raiseHand();
    markPayCards();
  }
  // ── 결제 요구 검증 — PC판 UpdatePayText/PaymentRules와 같은 판정 ──────────
  // 우선순위: 혼합(requireMix) → 육체(requirePhysical) → 에너지(requireEnergy)
  // → 총액(cost/openAmount). 브릿지는 세 요구를 모두 실어 보내는데 예전 JS는
  // 읽지 않아, 종류가 안 맞아도 총액만 차면 지불 버튼이 켜졌다.
  // (불굴의 의지 01093은 Cost 0 + 육체 1 요구라 0/0으로 바로 켜지던 문제 포함)
  function payNeed(r) {
    if (r.requireMix) return r.requireMix.length;
    if (r.requirePhysical) return Math.max(0, num(r.physicalNeeded));
    if (r.requireEnergy) return Math.max(1, num(r.energyNeeded), num(r.cost));
    if (r.openAmount) return Math.max(1, num(r.minAmount));
    return Math.max(0, num(r.cost)); // cost는 엔진이 이미 할인 반영한 최종 비용 (discount 재차감 금지)
  }
  // 엔진 PaymentRules.Score와 동일 — 만능은 요구 칸 하나에만 배분한다.
  function payMixScore(mix, opts) {
    var e = 0, m = 0, p = 0, w = 0;
    (opts || []).forEach(function (o) {
      if (!o) return;
      if (o.type === "energy") e += num(o.value);
      else if (o.type === "mental" || o.type === "metal") m += num(o.value);
      else if (o.type === "physical") p += num(o.value);
      else if (o.type === "wild") w += num(o.value);
    });
    var filled = 0;
    for (var i = 0; i < mix.length; i++) {
      var ok = false, ch = mix[i];
      if (ch === "e") { if (e > 0) { e--; ok = true; } }
      else if (ch === "m") { if (m > 0) { m--; ok = true; } }
      else if (ch === "p") { if (p > 0) { p--; ok = true; } }
      if (!ok && w > 0) { w--; ok = true; }
      if (ok) filled++;
    }
    return filled;
  }
  function payTypeSum(opts, type) {
    var t = 0;
    (opts || []).forEach(function (o) {
      if (o && (o.type === type || o.type === "wild")) t += num(o.value);
    });
    return t;
  }
  // 지금 고른 옵션으로 요구를 얼마나 채웠는가(표시·활성화 공용).
  function payHave(r, opts) {
    if (r.requireMix) return payMixScore(r.requireMix, opts);
    if (r.requirePhysical) return payTypeSum(opts, "physical");
    if (r.requireEnergy) return payTypeSum(opts, "energy");
    var t = 0;
    (opts || []).forEach(function (o) { if (o) t += num(o.value); });
    return t;
  }
  function paySatisfied(r, opts) { return payHave(r, opts) >= payNeed(r); }
  function payOptionByIndex(i) {
    if (!payReq) return null;
    return (payReq.options || []).filter(function (o) { return o.i === i; })[0] || null;
  }
  function paySelectedOptions() {
    return paySelected().map(payOptionByIndex).filter(function (o) { return !!o; });
  }
  function mixText(mix) {
    var out = [];
    for (var i = 0; i < mix.length; i++) out.push(mix[i] === "e" ? "에너지" : mix[i] === "m" ? "정신" : "육체");
    return out.join(" + ");
  }
  function resName(t) {
    return t === "energy" ? "에너지" : t === "mental" ? "정신" : t === "physical" ? "육체" : t === "wild" ? "만능" : (t || "자원");
  }
  function srcName(s) {
    return s === "hand" ? "손패" : s === "webshooter" ? "웹슈터" : s === "scientist" ? "과학자" : s === "help" ? "대납" : (s || "손패");
  }
  function paySelected() {
    var list = [];
    $$("#payOpts .mcopt[aria-pressed='true']").forEach(function (b) { list.push(parseInt(b.dataset.i, 10)); });
    return list;
  }
  function updatePayTotal() {
    if (!payReq) return;
    var opts = paySelectedOptions();
    var have = payHave(payReq, opts), need = payNeed(payReq);
    var okPay = have >= need;
    // 단일 종류 요구는 종류를 붙여 보여 준다(불굴의 의지: 육체 0 / 1).
    var kind = payReq.requireMix ? "" :
      payReq.requirePhysical ? "육체 " : payReq.requireEnergy ? "에너지 " : "";
    var label = kind + have + " / " + need;
    $("#payBadge").textContent = label;
    $("#payOk").disabled = !okPay;
    var cnt = $("#pbCnt"), ok = $("#pbOk");
    if (cnt) cnt.textContent = label;
    if (ok) ok.disabled = !okPay;
  }
  $("#payOpts").addEventListener("click", function (e) {
    var b = e.target.closest(".mcopt");
    if (!b || b.disabled || !payReq) return;
    togglePayOption(payOptionByIndex(parseInt(b.dataset.i, 10)));
  });
  $("#payOk").addEventListener("click", function () {
    if (!payReq || !paySatisfied(payReq, paySelectedOptions())) return;
    var id = payReq.id, sel = paySelected();
    finishPay(function () { API.pay(id, sel); });
  });
  $("#payAuto").addEventListener("click", function () {
    if (!payReq) return;
    var id = payReq.id;
    finishPay(function () { API.payAuto(id); });
  });
  $("#payCancel").addEventListener("click", function () { cancelPay(); });

  // ── 멀리건(1P·2P 각각) ───────────────────────────────────────────────────
  function mullHands() {
    if (ST.mulliganHands && ST.mulliganHands.length) return ST.mulliganHands;
    return [{ i: 0, label: "1P", heroKo: ST.heroName || "", hand: ST.hand || [] }];
  }
  function openMulligan() {
    if (mulliganOpen) return;
    mulliganOpen = true;
    mulliganSel = [{}, {}];
    mulliganTab = 0;
    renderMulligan();
    openSheet("#mullSheet");
  }
  function renderMulligan() {
    var mullTitle = $("#mullSheet .top h3");
    if (mullTitle) mullTitle.textContent = "멀리건";
    var hands = mullHands();
    $("#mullTabs").innerHTML = hands.length > 1 ? hands.map(function (h, k) {
      return '<button class="' + (mulliganTab === k ? "on" : "") + '" data-mull="' + k + '">' +
        esc((h.label || ((k + 1) + "P"))) + " " + esc(h.heroKo || "") + "</button>";
    }).join("") : "";
    var cur = hands[Math.min(mulliganTab, hands.length - 1)] || hands[0];
    var sel = mulliganSel[mulliganTab] || (mulliganSel[mulliganTab] = {});
    $("#mullOpts").innerHTML = (cur.hand || []).map(function (c) {
      var on = !!sel[c.uid];
      return '<button class="mcard" data-uid="' + esc(c.uid) + '" aria-pressed="' + on +
        '" aria-label="' + esc(c.name || "") + '">' +
        art(c, { cls: "art", name: false, crop: "hand" }) + "</button>";
    }).join("");
    $("#mullOk").textContent = "시작";
  }
  function totalMulligan() {
    var n = 0;
    mulliganSel.forEach(function (m) { n += Object.keys(m).length; });
    return n;
  }
  function closeMulligan() {
    if (!mulliganOpen) return;
    mulliganOpen = false;
    closeSheet("#mullSheet");
  }
  $("#mullTabs").addEventListener("click", function (e) {
    var b = e.target.closest("[data-mull]");
    if (!b) return;
    mulliganTab = parseInt(b.getAttribute("data-mull"), 10) || 0;
    renderMulligan();
  });
  $("#mullOpts").addEventListener("click", function (e) {
    var b = e.target.closest(".mcard");
    if (!b) return;
    var uid = b.dataset.uid;
    var sel = mulliganSel[mulliganTab] || (mulliganSel[mulliganTab] = {});
    if (sel[uid]) delete sel[uid]; else sel[uid] = true;
    b.setAttribute("aria-pressed", sel[uid] ? "true" : "false");
  });
  $("#mullOk").addEventListener("click", function () {
    var picks = [];
    var hands = mullHands();
    for (var i = 0; i < hands.length; i++) {
      var sel = mulliganSel[i] || {};
      picks.push({ player: hands[i].i != null ? hands[i].i : i, uids: Object.keys(sel) });
    }
    mulliganOpen = false;
    closeSheet("#mullSheet");
    API.mulligan(picks);
  });

  // ── 큰 카드 공개 ──────────────────────────────────────────────────────────
  var revealTimer = null;
  // 부스트 결과의 "(기본 2 → 0)" 같은 괄호 설명은 보여 주지 않는다.
  function cleanBoostText(s) {
    return String(s == null ? "" : s)
      .replace(/\s*\(\s*기본[^)]*\)/g, "")
      .replace(/\s*\(\s*[^)]*(?:->|→)[^)]*\)/g, "")
      .trim();
  }
  function showReveal(cards, caption, extra, boostId, boostInfo) {
    // 부스트는 엔진이 탭 확인(boostAck)을 기다리며 멈춰 있다. 띄울 수 없는
    // 상황이면 즉시 확인을 보내 엔진이 영원히 기다리지 않게 한다.
    if (ST.gameOver) { if (boostId != null) API.boostAck(boostId); return; }
    var isBoost = boostId != null || (caption || "").indexOf("부스트") >= 0;
    if (revealHold && $("#reveal").classList.contains("on")) {
      revealQueue.push({ cards: cards, caption: caption, extra: extra, boostId: boostId, boostInfo: boostInfo });
      return;
    }
    var stack = $("#revealStack");
    var list = (cards || []).filter(function (c) { return !!c; });
    if (!list.length && !(extra && extra.length)) { if (boostId != null) API.boostAck(boostId); return; }
    revealHold = isBoost;
    revealBoostId = boostId != null ? boostId : null;
    if (list.length === 1 && !(extra && extra.length)) {
      var c = list[0];
      var isAtk = (caption || "").indexOf("공격") >= 0;
      var isSch = (caption || "").indexOf("암약") >= 0;
      var capCls = isAtk ? "atk" : isSch ? "sch" : "enc";
      $("#revealCap").textContent = "";
      // PC판 부스트 창처럼 기본값 + 부스트 = 총합을 보여 준다.
      var boostMath = "";
      if (isBoost && boostInfo && boostInfo.baseValue != null && boostInfo.totalIcons != null) {
        var bAtk = boostInfo.boostKind ? boostInfo.boostKind === "attack" : isAtk;
        var bTotal = num(boostInfo.baseValue) + num(boostInfo.totalIcons);
        boostMath = '<div class="rv-boostmath">' +
          (bAtk ? "공격 " : "암약 ") + num(boostInfo.baseValue) +
          ' + <span class="boost-plus">부스트 ' + num(boostInfo.totalIcons) + "</span> = " +
          '<b>' + (bAtk ? "총 피해 " + bTotal : "총 위협 +" + bTotal) + "</b></div>";
      }
      // ★ 문구는 실제 ★ 부스트 효과가 있을 때만(브릿지 hasBoostStar 판정).
      // 구버전 메시지처럼 판정값이 없으면 기존처럼 boostText를 보여 준다.
      var starText = isBoost
        ? (boostInfo && boostInfo.hasBoostStar === false ? "" : (c.boostText || ""))
        : "";
      stack.innerHTML =
        '<div class="reveal-pc ' + capCls + '">' +
          '<div class="reveal-left' + (isSchemeKind(c) ? " scheme" : "") + '">' + art(c, { cls: "art", name: false, crop: isSchemeKind(c) ? "scheme" : "hand" }) + '</div>' +
          '<div class="reveal-right">' +
            (caption ? '<div class="rv-cap ' + capCls + '">' + esc(stripTags(cleanBoostText(caption))) + '</div>' : '') +
            '<div class="rv-name">' + esc(c.name) + '</div>' +
            (c.stats && c.stats.length ? '<div class="rv-stats">' + c.stats.map(function (st) {
              var bm = String(st).match(/^(\d+)\s*아이콘$/);
              return bm ? '<span class="boost-plus">+' + bm[1] + "</span>" : esc(cleanBoostText(st));
            }).join(" · ") + '</div>' : '') +
            boostMath +
            (starText ? '<div class="rv-star-head">★ 부스트</div><div class="rv-text">' + richText(starText) + '</div>' : '') +
            (!isBoost && c.text ? '<div class="rv-text">' + richTextForm(c.text) + '</div>' : '') +
          '</div>' +
        '</div>';
    } else {
      $("#revealCap").textContent = stripTags(caption || "");
      stack.innerHTML = list.map(function (c) {
        return '<div class="revealcard full' + (isSchemeKind(c) ? " scheme" : "") + '">' + art(c, { cls: "art", name: false, crop: "full" }) + '</div>';
      }).join("");
      if (extra && extra.length) {
        stack.innerHTML += extra.map(function (e) {
          return '<div class="revealcard mini2"><span class="art" style="background:' + e.color + '">' +
            '<span class="ico">' + icon(e.icon) + "</span>" +
            (e.code ? '<img src="' + esc(cardSrc(e.code)) + '" alt="" onerror="this.remove()">' : "") +
            '</span><span class="rc-name">' + esc(e.name) + "</span></div>";
        }).join("");
      }
    }
    openSheet("#reveal");
    clearTimeout(revealTimer);
    if (!revealHold) {
      revealTimer = setTimeout(function () {
        closeSheet("#reveal");
        // 부스트 뒤에 이어진 공개가 자동으로 닫힐 때도 미뤄 둔 프롬프트를 연다.
        if (heldPrompt) { var hp = heldPrompt; heldPrompt = null; applyPrompt(hp); }
      }, 2600);
    }
    // 부스트는 자동으로 넘어가지 않는다 — 화면을 탭하면 그때 엔진이 다음 단계로
    // 진행한다(boostAck). 암약으로 게임이 끝나도 종료 화면은 탭한 뒤에야 뜬다.
  }
  $("#reveal").addEventListener("click", function () {
    clearTimeout(revealTimer);
    var ackId = revealBoostId;
    revealBoostId = null;
    if (revealQueue.length) {
      var next = revealQueue.shift();
      revealHold = false;
      showReveal(next.cards, next.caption, next.extra, next.boostId, next.boostInfo);
      if (ackId != null) API.boostAck(ackId);
      return;
    }
    var wasHold = revealHold;
    revealHold = false;
    closeSheet("#reveal");
    if (ackId != null) API.boostAck(ackId);
    if (heldGameOver) {
      var g = heldGameOver;
      heldGameOver = null;
      showOver(g.win, g.unlockScenario, g.unlockHero);
      return;
    }
    if (wasHold && heldPrompt) {
      var p = heldPrompt;
      heldPrompt = null;
      applyPrompt(p);
    }
  });

  // ── 연출 ──────────────────────────────────────────────────────────────────
  function playAnim(m) {
    var kind = m.kind || "";
    if (kind === "Transform") { banner(m.text || "", ""); setTimeout(hideBanner, 450); return; }
    if (kind === "Banner" || kind === "BigBanner" || kind === "PhaseChange") {
      if (/꽈광|꽝!|쾅!/.test(m.text || "")) { impactFx(null, 8, true); return; }
      banner(m.text || kind, "");
      setTimeout(hideBanner, 1200);
      return;
    }
    if (kind === "PlayerShuffle" || kind === "EncounterShuffle") {
      showShuffleFx(kind === "EncounterShuffle");
      return;
    }
    if (kind === "Damage" || kind === "ToughBreak" || kind === "Defeat" || kind === "Status") {
      flash(m.target, m.text);
      return;
    }
    if (kind === "Strike") {
      strikeFx(m.attacker, m.target, animAmount(m.text));
      return;
    }
    if (kind === "HeroStrike") {
      var tc = byUid(m.target);
      if (tc && (isEnemy(tc) || isSchemeCard(tc))) {
        strikeFx(ST.hero && ST.hero.uid, m.target, animAmount(m.text));
      } else flash(m.target, m.text);
      return;
    }
    if (kind === "Shake") { impactFx(m.target, animAmount(m.text) || 3, animAmount(m.text) >= 5); return; }
    if (kind === "Flash" || kind === "Charge") flash(m.target, "");
  }
  // 피해량 표기: 큰 피해는 "!8"처럼 온다. "!"는 텍스트로 보여 주지 않고
  // 강한 파티클·섬광·흔들림으로만 표현한다.
  function animAmount(text) {
    var n = parseInt(String(text || "").replace(/[^0-9-]/g, ""), 10);
    return isFinite(n) ? Math.abs(n) : 0;
  }
  function screenShake(amount, big) {
    var board = $(".board");
    if (!board || !board.animate) return;
    var amp = Math.min(big ? 16 : 11, 2 + num(amount) * 1.3 + (big ? 4 : 0));
    board.animate([
      { transform: "translate(0,0)" },
      { transform: "translate(" + (-amp) + "px," + (amp * 0.45) + "px)" },
      { transform: "translate(" + (amp * 0.8) + "px," + (-amp * 0.35) + "px)" },
      { transform: "translate(" + (-amp * 0.55) + "px," + (-amp * 0.2) + "px)" },
      { transform: "translate(" + (amp * 0.3) + "px," + (amp * 0.15) + "px)" },
      { transform: "translate(0,0)" }
    ], { duration: big ? 380 : 260, easing: "ease-out" });
  }
  function impactFx(targetUid, amount, big) {
    try {
      var el = targetUid
        ? document.querySelector('[data-uid="' + String(targetUid).replace(/"/g, '\\"') + '"]')
        : null;
      var cx = window.innerWidth / 2, cy = window.innerHeight / 2;
      if (el) {
        var r = el.getBoundingClientRect();
        if (r.width) { cx = r.left + r.width / 2; cy = r.top + r.height / 2; }
      }
      screenShake(amount, big);
      if (big) {
        var flashEl = document.createElement("div");
        flashEl.className = "impact-flash";
        flashEl.style.left = cx + "px";
        flashEl.style.top = cy + "px";
        document.body.appendChild(flashEl);
        setTimeout(function () { if (flashEl.parentNode) flashEl.parentNode.removeChild(flashEl); }, 420);
      }
      var count = Math.min(big ? 40 : 26, 10 + num(amount) * 3 + (big ? 10 : 0));
      var colors = ["#FFD24A", "#F08C00", "#FF6B6B", "#FFF3D6", "#E2545C"];
      for (var i = 0; i < count; i++) {
        var p = document.createElement("span");
        p.className = "impact-particle";
        var size = (big ? 5 : 4) + Math.random() * (big ? 7 : 5);
        p.style.width = size + "px";
        p.style.height = size + "px";
        p.style.left = cx + "px";
        p.style.top = cy + "px";
        p.style.background = colors[i % colors.length];
        document.body.appendChild(p);
        var ang = Math.random() * Math.PI * 2;
        var dist = (big ? 70 : 46) + Math.random() * (big ? 110 : 70);
        var dx = Math.cos(ang) * dist;
        var dy = Math.sin(ang) * dist * 0.75 + 26;
        if (p.animate) {
          p.animate([
            { transform: "translate(-50%,-50%) scale(1)", opacity: 1 },
            { transform: "translate(calc(-50% + " + dx + "px),calc(-50% + " + dy + "px)) scale(.25)", opacity: 0 }
          ], { duration: 380 + Math.random() * 260, easing: "cubic-bezier(.15,.8,.35,1)" });
        }
        (function (node) {
          setTimeout(function () { if (node.parentNode) node.parentNode.removeChild(node); }, 700);
        })(p);
      }
    } catch (e) { /* 연출 실패는 무시 */ }
  }
  // 원본 DOM은 스냅샷 갱신으로 다시 그려지므로, 복제본을 body에 띄워 움직인다.
  // 실패해도 게임 진행에는 영향이 없다.
  function strikeFx(attackerUid, targetUid, amount) {
    try {
      if (!targetUid) return;
      if (!num(amount)) {
        var atkCard = byUid(attackerUid);
        amount = atkCard ? num(atkCard.atk) : num(ST.heroStats && ST.heroStats.atk);
      }
      var atkEl = null;
      if (ST.hero && attackerUid === ST.hero.uid) atkEl = $("#heroBtn");
      if (!atkEl && attackerUid)
        atkEl = document.querySelector('#allyRow [data-uid="' + String(attackerUid).replace(/"/g, '\\"') + '"]') ||
                document.querySelector('[data-uid="' + String(attackerUid).replace(/"/g, '\\"') + '"]');
      var tgtEl = document.querySelector('[data-uid="' + String(targetUid).replace(/"/g, '\\"') + '"]');
      if (!atkEl || !tgtEl || atkEl === tgtEl) { impactFx(targetUid, amount, amount >= 5); return; }
      var a = atkEl.getBoundingClientRect(), t = tgtEl.getBoundingClientRect();
      if (!a.width || !t.width) return;
      var clone = atkEl.cloneNode(true);
      clone.removeAttribute("id");
      clone.classList.add("strike-clone");
      // --u 는 .board 에만 정의돼 있다. 복제본을 body 에 붙이면 var(--u) 를
      // 쓰는 내부 크기(상태 토큰 calc(var(--u)*19) 등)가 전부 무효가 돼,
      // 혼란 아이콘이 원본 크기로 커져 초상화를 덮었다(2026-12-17).
      // 보드 폭 기준 px 값으로 복사해 내부 크기를 그대로 유지한다.
      var boardEl = document.querySelector(".board");
      if (boardEl) {
        var bw = boardEl.getBoundingClientRect().width;
        if (bw) clone.style.setProperty("--u", (bw / 852) + "px");
      }
      // 날아가는 동안 상태 아이콘(기절/혼란/강인함 등)은 잠시 숨긴다.
      clone.querySelectorAll(".port-toks,.toks").forEach(function (n) { n.remove(); });
      clone.style.left = a.left + "px";
      clone.style.top = a.top + "px";
      clone.style.width = a.width + "px";
      clone.style.height = a.height + "px";
      document.body.appendChild(clone);
      var dx = (t.left + t.width / 2) - (a.left + a.width / 2);
      var dy = (t.top + t.height / 2) - (a.top + a.height / 2);
      var hitX = dx * 0.82, hitY = dy * 0.82;
      var done = function () { if (clone.parentNode) clone.parentNode.removeChild(clone); };
      // 약 0.3초 대기 → 빠르게 날아가 타격 → 약간 느리게 복귀.
      var WAIT = 300, FLY = 150, HOLD = 70, BACK = 330;
      var total = WAIT + FLY + HOLD + BACK;
      if (clone.animate) {
        var anim = clone.animate([
          { transform: "translate(0,0) scale(1)", offset: 0, easing: "linear" },
          { transform: "translate(0,0) scale(1.04)", offset: WAIT / total, easing: "cubic-bezier(.55,0,.85,.4)" },
          { transform: "translate(" + hitX + "px," + hitY + "px) scale(1.1)", offset: (WAIT + FLY) / total, easing: "ease-out" },
          { transform: "translate(" + hitX + "px," + hitY + "px) scale(0.95)", offset: (WAIT + FLY + HOLD) / total, easing: "cubic-bezier(.25,.7,.35,1)" },
          { transform: "translate(0,0) scale(1)", offset: 1 }
        ], { duration: total });
        anim.onfinish = done;
        anim.oncancel = done;
      }
      setTimeout(function () { impactFx(targetUid, amount, amount >= 5); }, WAIT + FLY);
      setTimeout(done, total + 120);
    } catch (e) { /* 연출 실패는 무시 */ }
  }
  function showShuffleFx(isEncounter) {
    var board = $("#board") || document.body;
    var old = document.getElementById("shuffleFx");
    if (old && old.parentNode) old.parentNode.removeChild(old);
    var fx = document.createElement("div");
    fx.id = "shuffleFx";
    fx.className = "shuffle-fx";
    var src = cardSrc(isEncounter ? "back_encounter" : "back_player");
    fx.innerHTML =
      '<img class="shuffle-card left" src="' + src + '" alt="셔플">' +
      '<img class="shuffle-card right" src="' + src + '" alt="셔플">';
    board.appendChild(fx);
    setTimeout(function () { if (fx.parentNode) fx.parentNode.removeChild(fx); }, 580);
  }

  function flash(uid, text) {
    var raw = String(text || "");
    if (/꽈광|꽝!|쾅!/.test(raw)) { impactFx(uid, 8, true); return; }
    var heavy = raw.charAt(0) === "!";
    var amount = animAmount(raw);
    var label = raw.replace(/^!/, "");
    var el = uid ? document.querySelector('[data-uid="' + String(uid).replace(/"/g, '\\"') + '"]') : null;
    if (!el) {
      if (amount > 0) impactFx(uid, amount, heavy || amount >= 5);
      else if (label) toast(label);
      return;
    }
    el.style.transition = "filter .12s";
    el.style.filter = "brightness(" + (heavy || amount >= 5 ? "2.4" : "1.8") + ")";
    setTimeout(function () { el.style.filter = ""; }, heavy || amount >= 5 ? 240 : 160);
    if (amount > 0) impactFx(uid, amount, heavy || amount >= 5);
    if (label) {
      var t = document.createElement("span");
      t.className = "dmg" + (heavy || amount >= 5 ? " big" : "");
      t.textContent = label;
      el.appendChild(t);
      setTimeout(function () { if (t.parentNode) t.parentNode.removeChild(t); }, 700);
    }
  }

  // ── 자원 부족 ─────────────────────────────────────────────────────────────
  // 원칙: 화면 추정으로 플레이를 차단하지 않는다. 엔진이 최종 판정한다.
  // 할인(헬리캐리어 소진 등)·자원 생성(피터 파커 과학자 등) 가능성을
  // 보수적으로(넉넉히) 세어, 그래도 확실히 모자랄 때만 알람으로 막는다.
  // 스냅샷에 할인 반영 비용(effectiveCost 등)이 오면 인쇄 비용보다 우선한다.
  function isResourceBlock(msg) {
    return /자원[^.]*부족|부족[^.]*자원|비용을 지불할 자원/.test(String(msg || ""));
  }
  function resourceValueOf(c) {
    if (!c) return 0;
    if (Array.isArray(c.resources) && c.resources.length) return c.resources.length;
    var n = num(c.resourceCount) || (typeof c.resources === "number" ? num(c.resources) : 0);
    if (n > 0) return n;
    return c.type === "자원" ? 2 : 1;
  }
  function effectiveCostOf(c) {
    if (!c) return 0;
    var fields = [c.effectiveCost, c.costEffective, c.discountedCost, c.finalCost,
                  c.playCost, c.costAfterDiscount];
    for (var i = 0; i < fields.length; i++)
      if (typeof fields[i] === "number" && isFinite(fields[i]) && fields[i] >= 0) return fields[i];
    var cost = num(c.cost);
    if (typeof c.discount === "number" && isFinite(c.discount))
      cost = Math.max(0, cost - c.discount);
    return cost;
  }
  // 할인/자원 생성 가능성 1건당 넉넉히 센다. 소진 여부·발동 가능 여부로
  // 제외하지 않는다 — 이미 쓴 할인(헬리캐리어 소진 후 비용 감소)은
  // 인쇄 비용에 반영돼 있지 않으므로, 제외하면 오탐으로 막는다.
  function discountOrResourceValue(c) {
    if (!c) return 0;
    var text = plainText(c.text || "");
    if (!text) return 0;
    var v = 0, m;
    if ((m = text.match(/비용이\s*(\d+)\s*(?:만큼\s*)?감소/))) v += parseInt(m[1], 10) || 0;
    else if (/비용[^.]*감소|할인/.test(text)) v += 1;
    if (/자원을\s*생성|자원\s*1개를\s*생성|\[\w+\]\s*자원을/.test(text) ||
        /자원\s*:/.test(text)) v += 1;
    return v;
  }
  function resourceShortage(c) {
    if (!c) return false;
    var cost = effectiveCostOf(c);
    if (cost <= 0) return false;
    if (typeof c.canAfford === "boolean") return !c.canAfford;  // 엔진 판정(할인·자원 생성 포함)
    if (isResourceBlock(c.blockReason)) return true;   // 엔진 판정
    var avail = 0;
    (ST.hand || []).forEach(function (h) { if (h && h.uid !== c.uid) avail += resourceValueOf(h); });
    // 필드 카드 전부(업그레이드·서포트·동료·영웅 장착): 할인/자원 생성 가능성
    var field = (ST.upgrades || []).concat(ST.supports || [], ST.allies || [],
      (ST.hero && ST.hero.attachments) || []);
    field.forEach(function (f) { avail += discountOrResourceValue(f); });
    // 현재 폼 아이덴티티: 피터 파커 과학자(자원 생성)·스티브 로저스(할인) 등
    avail += discountOrResourceValue(ST.hero);
    // 낼 카드 자체의 비용 감소 문구
    avail += discountOrResourceValue(c);
    return cost > avail;
  }
  var resourceAlarmTimer = null;
  function showResourceAlarm() {
    var el = $("#resourceAlarm");
    if (!el) {
      el = document.createElement("div");
      el.id = "resourceAlarm";
      el.className = "center-alarm";
      el.textContent = "자원 부족!";
      document.body.appendChild(el);
    }
    el.classList.remove("on");
    void el.offsetWidth;   // 연속 시도 때도 애니메이션이 다시 재생되게
    el.classList.add("on");
    clearTimeout(resourceAlarmTimer);
    resourceAlarmTimer = setTimeout(function () { el.classList.remove("on"); }, 950);
  }

  // ── 배너/토스트 ───────────────────────────────────────────────────────────
  var toastTimer = null;
  function toast(msg) {
    if (!msg) return;
    if (/카드 버림|버린 카드/.test(msg)) return;
    var t = $("#toast");
    t.textContent = stripTags(msg);
    t.classList.add("on");
    clearTimeout(toastTimer);
    toastTimer = setTimeout(function () { t.classList.remove("on"); }, 2800);
  }
  function log(msg) {
    if (!msg) return;
    ST.log = ST.log || [];
    ST.log.push(msg);
    if (ST.log.length > 200) ST.log.shift();
  }
  function banner(title, sub) {
    if (/카드 버림|버린 카드/.test((title || "") + " " + (sub || ""))) return;
    if (/꽈광|꽝!|쾅!/.test(title || "")) { impactFx(null, 8, true); return; }
    $("#bannerTitle").textContent = stripTags(title || "");
    $("#bannerSub").textContent = stripTags(sub || "");
    $("#banner").classList.add("on");
  }
  function hideBanner() { $("#banner").classList.remove("on"); }

  // ── 게임 종료 ─────────────────────────────────────────────────────────────
  function showOver(win, unlockScenario, unlockHero) {
    // 부스트 화면을 아직 확인하지 않았으면 종료 화면을 탭한 뒤로 미룬다.
    if (revealBoostId != null && $("#reveal").classList.contains("on")) {
      heldGameOver = { win: win, unlockScenario: !!unlockScenario, unlockHero: !!unlockHero };
      return;
    }
    // 종료 화면이 뜨면 부스트 공개·대기 프롬프트를 모두 비운다(계속 뜨는 것 방지).
    // 비우는 큐에 확인 대기 중인 부스트가 있으면 엔진이 멈추지 않게 확인을 보낸다.
    // 단, 종료 뒤 캠페인 보상(afterGame) 프롬프트는 비우지 않는다 — 스냅샷이 올
    // 때마다 showOver가 다시 불리므로, 여기서 닫으면 보상 선택이 사라진다.
    revealQueue.forEach(function (q) { if (q.boostId != null) API.boostAck(q.boostId); });
    ST.gameOver = true;
    var keepAfterGame = (prompt && prompt.afterGame) || (heldPrompt && heldPrompt.afterGame);
    revealHold = false; revealBoostId = null; revealQueue = [];
    if (!keepAfterGame) heldPrompt = null;
    clearTimeout(revealTimer); closeSheet("#reveal");
    if (!keepAfterGame) closeSheet("#promptSheet");
    $("#overTitle").textContent = win ? "승리!" : "패배";
    $("#overTitle").style.color = win ? "#F2C14E" : "#E2545C";
    // 해금 안내는 승리 때만, 실제로 해금됐을 때만 띄운다.
    $("#overUnlockScenario").hidden = !(win && unlockScenario);
    $("#overUnlockHero").hidden = !(win && unlockHero);
    if (!$("#overSheet").classList.contains("on")) overShownAt = Date.now();
    $("#overSheet").classList.add("on");
    // 부스트 확인을 기다리며 미뤄 둔 캠페인 보상 프롬프트는 종료 화면 위에 바로 연다.
    if (heldPrompt && heldPrompt.afterGame) {
      var hp = heldPrompt; heldPrompt = null; applyPrompt(hp);
    }
  }
  function hideOver() { $("#overSheet").classList.remove("on"); }
  // 종료 화면은 어디를 터치해도 시작 화면으로 넘어간다(버튼 포함).
  // 뜨자마자 닿은 탭(부스트 확인 탭 등)으로 해금 문구를 못 보고 넘어가지 않게 잠깐 막는다.
  $("#overSheet").addEventListener("click", function () {
    if (Date.now() - overShownAt < 350) return;
    // 캠페인 보상 선택이 남아 있으면 종료 화면을 닫지 않는다(선택 뒤에 닫힌다).
    if ((prompt && prompt.afterGame) || (heldPrompt && heldPrompt.afterGame)) return;
    overDismissed = true;
    hideOver();
    if (window.MCMenu) MCMenu.open();
  });

  function showError(message) {
    if (window.console) console.error("[MC]", message);
    var m = String(message || "").split("\n")[0];
    toast("오류: " + (m.length > 90 ? m.slice(0, 90) + "…" : m));
  }

  // ── 메뉴 ──────────────────────────────────────────────────────────────────
  window.MCPreviewStart = function () { if (!MCBridge.live) loadPreview(); };

  // ── 구역 표시 ─────────────────────────────────────────────────────────────
  function setZones(on) {
    document.body.classList.toggle("show-zones", on);
    var zt = $("#zoneToggle");
    if (zt) { zt.setAttribute("aria-pressed", on); zt.textContent = on ? "구역 표시 끄기" : "구역 표시 켜기"; }
  }
  window.MCToggleZones = function () { setZones(!document.body.classList.contains("show-zones")); };
  var zt2 = $("#zoneToggle");
  if (zt2) zt2.addEventListener("click", function () { setZones(!document.body.classList.contains("show-zones")); });
  var ph = $("#panelHand");
  if (ph) ph.addEventListener("click", function () { raiseHand(); });

  // ── 형태 전환 / 능력 ──────────────────────────────────────────────────────
  $("#flipBtn").addEventListener("click", function () {
    if (aim) { aim = null; clearHint(); refreshPickDim(); }
    API.flip();
  });
  $("#powerBtn").addEventListener("click", function () {
    if (ST.heroExhausted) { toast("이미 소진됐어요. 다음 라운드에 준비됩니다."); return; }
    if (ST.heroForm) API.heroAbility(); else API.alterAbility();
  });

  // ── 턴 종료 ───────────────────────────────────────────────────────────────
  $("#endTurnBtn").addEventListener("click", function () {
    if (targeting || prompt || payReq) { toast("먼저 선택을 끝내 주세요."); return; }
    if (aim) { aim = null; clearHint(); refreshPickDim(); }
    if (handUp) lowerHand();
    API.endTurn();
  });

  // ── 영웅 본체 탭 ──────────────────────────────────────────────────────────
  $("#heroBtn").addEventListener("click", function (e) {
    e.stopPropagation();
    if (payReq) {
      var hUid = ST.hero && ST.hero.uid;
      if (hUid && (payReq.options || []).some(function (o) { return o.uid === hUid; })) {
        togglePayByUid(hUid);
      } else {
        var sci = (payReq.options || []).filter(function (o) { return !o.uid && o.source === "scientist"; })[0];
        if (sci) togglePayOption(sci);
      }
      return;
    }
    if (targeting) {
      if (targeting.mode === "Defense") { if (ST.hero) defenseTap(ST.hero); return; }
      var hUid2 = ST.hero && ST.hero.uid;
      if (hUid2 && targeting.uids[hUid2]) {
        var tt = targeting;
        var idx2 = optionIndexForUid(tt.id, hUid2);
        clearTargeting();
        prompt = null;
        API.answer(tt.id, idx2);
        return;
      }
      if (targeting.mandatory) return;   // 의무 선택 중 영웅 탭으로 취소되지 않게
      var t = targeting; clearTargeting(); API.cancel(t.id); return;
    }
    if (aim && aimAlly) { startAim(); return; }
    if (aim) { cancelAim(); return; }
    if (!ST.heroForm) {
      if (ST.heroExhausted) { toast("이미 소진됐어요. 다음 라운드에 준비됩니다."); return; }
      API.recover();
      return;
    }
    if (ST.heroExhausted) { toast("이미 소진됐어요. 다음 라운드에 준비됩니다."); return; }
    startAim();
  });
  $("#heroBtn").addEventListener("contextmenu", function (e) { e.preventDefault(); });

  // ── 키보드(데스크톱 확인용) ───────────────────────────────────────────────
  document.addEventListener("keydown", function (e) {
    if (e.key === "Escape") { closeAllSheets(); cancelAim(); }
  });

  // ── 시작 ──────────────────────────────────────────────────────────────────
  document.body.classList.toggle("in-app", MCBridge.live);
  if (MCBridge.live) {
    MCBridge.send({ cmd: "hello" });
    if (window.MCMenu) MCMenu.open();
  } else {
    loadPreview();
    if (window.MCMenu) MCMenu.open();
  }
})();
