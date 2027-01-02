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
     · 초상화는 cards/{code}.webp에서 좌표로 잘라냄(MCPortrait) · 카드 cards/{code}.webp · 토큰/심볼/자원 ui/*.png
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
  // 카드 클릭음(2026-12-29) — PC판 SoundKind.CardSnap 과 같은 파일.
  function cardSnap() { if (window.MCSound) MCSound.play("CardSnap"); }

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
      .replace(/\{\{crisis\}\}|\[crisis\]/gi, "위기")
      .replace(/\{\{(?:accel|acceleration)\}\}|\[(?:accel|acceleration)\]/gi, "가속")
      .replace(/\{\{amplify\}\}|\[amplify\]/gi, "증폭")
      .replace(/\{\{(?:hazard|quagmire)\}\}|\[(?:hazard|quagmire)\]/gi, "수렁")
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
      crisis: { src: uiSrc("symbols/sym_crisis"), alt: "위기", sym: true },
      acceleration: { src: uiSrc("symbols/sym_acceleration"), alt: "가속", sym: true },
      // 카드 본문 토큰은 {{accel}} 형태다(24장). 별칭이 없어 [accel]로 새던 것 수정(2026-12-18).
      accel: { src: uiSrc("symbols/sym_acceleration"), alt: "가속", sym: true },
      amplify: { src: uiSrc("symbols/sym_amplify"), alt: "증폭", sym: true },
      hazard: { src: uiSrc("symbols/sym_quagmire"), alt: "수렁", sym: true },
      quagmire: { src: uiSrc("symbols/sym_quagmire"), alt: "수렁", sym: true }
    };
    function sub(key) {
      var k = String(key || "").toLowerCase();
      if (map[k]) return '<img class="inline-ico' + (map[k].sym ? " sym-ico" : "") + '" src="' + map[k].src + '" alt="' + map[k].alt + '">';
      if (k === "per_player" || k === "player" || k === "per_hero") return "👤";
      if (k === "star") return "★";
      if (k === "boost") return "✦";
      return "";
    }
    t = t.replace(/\{\{([a-zA-Z0-9_]+)\}\}/g, function (_, k) { return sub(k) || ("[" + k + "]"); });
    t = t.replace(/\[(energy|mental|physical|wild|crisis|accel|acceleration|amplify|hazard|quagmire|per_player|player|per_hero|star|boost)\]/gi, function (_, k) { return sub(k); });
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
    //  (본문에 그 단어가 없어도 아이콘이 있으면 설명을 붙인다)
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
  // 양면 아이덴티티 상세(2026-12-17) — PC판 CardHover 처럼 현재 폼을 위에
  // 파란 제목으로 밝게, 반대 폼은 아래에 흐리게(제목 .6·본문 .45) 보여 준다.
  // 스냅샷 forms 가 현재 폼 먼저 순서로 온다. 아이덴티티가 아니면 "".
  function identityDetailHtml(c) {
    if (!c || !c.forms || c.forms.length < 2) return "";
    return c.forms.map(function (f) {
      return '<div class="idsec' + (f.current ? " active" : " dim") + '">' +
        '<div class="idhead"><b>' + esc(f.label + " — " + (f.name || "")) + "</b>" +
        (f.stats ? '<span class="idstats"> ' + esc(f.stats) + "</span>" : "") + "</div>" +
        traitsHtml(f, "idtraits") +
        iconNamesHtml(f) +
        (f.text ? '<div class="idtext">' + richText(f.text) + "</div>" : "") +
        keywordGlossHtml(f.text, cardIconNames(f)) + "</div>";
    }).join("");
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
  // 카드 특성 줄 — 종류·성향 줄 바로 아래, 같은 크기·흰색(2026-12-18).
  function traitsHtml(c, cls) {
    return c && c.traits ? '<span class="' + cls + '">' + esc(c.traits) + "</span>" : "";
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
  // ★ 부스트 — 별 부스트 효과(BoostText)가 실제로 있는 카드만 상세에 보여 준다(없으면 아무것도 안 붙인다).
  // "[star] <b>부스트</b>: …"로 시작하는 카드(엘렉트라·저스티스 조우)는 부스트 문구가 본문(text)에도
  // 들어 있어 머리말과 겹친다 — 그 카드들은 본문에 이미 있으므로 따로 붙이지 않는다.
  function boostStarHtml(c, cls) {
    var bt = String((c && c.boostText) || "").trim();
    if (!bt) return "";
    var inText = /^\s*\[star\]\s*<b>\s*부스트\s*<\/b>/i.test(bt);
    bt = bt.replace(/^\s*\[star\]\s*/i, "").replace(/^\s*<b>\s*부스트\s*<\/b>\s*:?\s*/i, "").trim();
    if (!bt) return "";
    if (inText) {
      var plain = function (s) { return String(s || "").replace(/\[star\]/gi, "").replace(/<[^>]*>/g, " ").replace(/\s+/g, " ").trim(); };
      if (plain(c.text).indexOf(plain(bt)) >= 0) return "";
    }
    return '<div class="' + (cls || "pboost") + '"><b>★ 부스트:</b> ' + richText(bt) + "</div>";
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
    // 결정8 — 캉 시간의 지배자(2B)는 위협이 쌓이지 않고 가속 토큰만 모이므로
    // 위협 숫자와 함께 가속 개수를 글자로도 보여 준다.
    var label = c && c.code === "11008" ? threat + " · 가속 " + num(c.accel) : String(threat);
    return { label: label, width: peak > 0 ? pct(threat, peak) * 100 : (threat > 0 ? 100 : 0), peak: peak };
  }
  // 지금 판에 없는 부가 음모의 peak 기록은 지운다(새 게임에서 uid가 재사용돼도 옛 최대치가 남지 않게).
  function prunePeakThreat() {
    var alive = {};
    (ST.sideSchemes || []).forEach(function (c) { if (c && c.uid) alive[c.uid] = true; });
    multiVillains().forEach(function (v) { if (v.scheme && v.scheme.uid) alive[v.scheme.uid] = true; });
    Object.keys(peakThreatByUid).forEach(function (k) { if (!alive[k]) delete peakThreatByUid[k]; });
  }

  // ── 그림 경로(번들: Resources/web/ 아래 같은 이름) ───────────────────────
  var IMG = { card: "cards/", ui: "ui/" };
  function cardSrc(code) { return code ? IMG.card + code + ".webp?v=2" : ""; }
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
    if (!c) return false;
    // 보드 카드는 kind(영문 enum)가 실려 오지만, 선택지·미리보기 카드(버린 더미·덱 탐색·
    // 반응 출처)는 종류명(type)만 온다 — 어느 쪽이든 음모(가로형 210×150)로 판정해야
    // 카드 상세 팝업이 가로 상자(165×118)로 떠서 카드가 잘리지 않는다.
    if (c.kind) return c.kind === "MainScheme" || c.kind === "SideScheme" || c.kind === "PlayerSideScheme";
    return /음모|Scheme/i.test(c.type || "");
  }

  function tokenRow(c) {
    var h = "";
    if (!c) return h;
    if (c.tough) h += '<img class="tok" src="' + uiSrc("tokens/tok_tough") + '" alt="강인함" title="강인함">';
    if (c.stunned) h += '<img class="tok" src="' + uiSrc("tokens/tok_stun") + '" alt="기절" title="기절">';
    if (c.confused) h += '<img class="tok" src="' + uiSrc("tokens/tok_confuse") + '" alt="혼란" title="혼란">';
    if (num(c.counters) > 0) {
      h += '<span class="tokn"><img src="' + uiSrc("tokens/tok_counter") + '" alt="카운터"><b>' + num(c.counters) + '</b></span>';
    }
    return h ? '<span class="toks">' + h + '</span>' : "";
  }
  // 경호 아이콘은 작은 토큰 줄이 아니라 카드 한가운데 크게 박는다(2026-12-18
  // 사용자 요청, PC판 CardView 경호 토큰과 같은 방식). 크기는 CSS에서 카드
  // 폭의 68%·높이 82%를 넘지 않게 잡아 카드 밖으로 나가지 않는다.
  // 2026-12-30 — 순찰 아이콘(tok_patrol)도 같은 자리에 박는다. 둘 다 있으면
  // .guard-marks 줄로 나란히 두고 반씩 줄여 서로 가려지지 않게 한다.
  function guardMark(c) {
    if (!c) return "";
    var g = c.guard ? '<img class="guard-mark" src="' + uiSrc("tokens/tok_guard") + '" alt="경호" title="경호">' : "";
    var p = c.patrol ? '<img class="guard-mark" src="' + uiSrc("tokens/tok_patrol") + '" alt="순찰" title="순찰">' : "";
    if (g && p) return '<span class="guard-marks">' + g + p + '</span>';
    return g || p;
  }
  // 보호막 바는 피해를 대신 이 카드에 쌓는 진짜 보호막에만 붙인다(2026-12-18
  // 전수조사): 라이노 슈트·염동 방패·자기 방울·얼음 벽류 — 쌓인 피해는
  // counters가 아니라 damage 필드, 남은 보호막 = 기준치 N - damage.
  // 에너지 배리어·역장 발생기·현장 요원·작전 통제실처럼 카운터를 제거해
  // 피해를 방지하는 카드는 카운터 토큰 표시만으로 충분해 바를 붙이지 않는다
  // (토큰과 바가 같은 수치를 중복 표시했음).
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
    // "이 카드에"뿐 아니라 "여기에/이곳에 놓습니다" 표기도 같은 흡수 보호막이다
    // (사이오닉 역장·마크 V 아머·얼음 벽·자기 방울 장착판 등이 이 표기라
    // 전에는 바가 아예 안 떴음).
    var absorb = text.match(/피해를?\s*(?:대신\s*)?(?:이\s*카드|여기|이곳)에\s*놓/) ||
                 text.match(/대신\s*그\s*피해를\s*(?:이\s*카드|여기|이곳)에/);
    if (absorb) {
      var tm = text.match(/피해가\s*(\d+)\s*점?\s*이상/) || text.match(/피해\s*(\d+)\s*점?\s*이상/);
      var max = tm ? parseInt(tm[1], 10) : 0;
      if (max > 0) return { value: Math.max(0, max - num(c.damage)), max: max };
      if (num(c.damage) > 0) return { value: num(c.damage), max: num(c.damage) };
      return null;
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

  // 음모 심볼(수렁/위기/가속/증폭) — 같은 아이콘이 여러 개면 하나만 그리고 ×n으로 합쳐
  // 카드 안에 다 들어오게 한다(2026-12-18 사용자 요청).
  function symIcons(c) {
    if (!c) return "";
    function one(src, alt, n) {
      if (!(n > 0)) return "";
      return '<span class="symn"><img class="sym" src="' + uiSrc(src) + '" alt="' + alt + '" title="' + alt + " " + n + '">' +
        (n > 1 ? '<span class="sym-num">×' + n + "</span>" : "") + "</span>";
    }
    return one("symbols/sym_quagmire", "수렁", num(c.hazard)) +
      one("symbols/sym_crisis", "위기", c.crisis ? 1 : 0) +
      one("symbols/sym_acceleration", "가속", num(c.accel)) +
      one("symbols/sym_amplify", "증폭", num(c.amplify));
  }
  function symRow(c) {
    var h = symIcons(c);
    return h ? '<span class="syms">' + h + '</span>' : "";
  }
  // v3.17.20 (2026-12-29) — 카드에 인쇄된 아이콘 이름. 카드 상세에 "아이콘 수렁 · 증폭"처럼 쓰고
  //  하단 키워드 설명(keywordGlossHtml)에도 같은 이름을 넘긴다. 순서는 보드 아이콘(symIcons)과 같다.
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

  // ── 상태 ──────────────────────────────────────────────────────────────────
  var ST = emptyState();
  // 멀티 4단계 — 상대 매트 보기: ST 는 지금 보드에 그린 스냅샷, realST 는 그동안 내 실제 스냅샷.
  // (MCBoardView.show 가 상대 매트 스냅샷을 ST 에 넣고 내 스냅샷을 realST 에 잡아 둔다)
  var realST = null;
  var targeting = null;
  var prompt = null;
  var promptTapIndex = null;   // 확인만 있는 알람/조우: 화면 터치로 답할 선택지 번호
  var promptPeekCard = null;   // 조우·반응 이미지 롱프레스 상세용 카드
  var promptImmediate = false; // 다중 난입 창: 토글+확인이 아니라 고른 선택지를 즉시 실행
  var multiCardLastTap = null; // 다중 카드 선택지(핸드컷): {id, i, t} — 같은 카드 두 번째 탭=사용 확정
  var promptTab = null;        // 탭 카드 선택(역할 빌딩)의 지금 탭 {group, sub}
  var payReq = null;
  var paySelOrder = [];   // 선택 순서 보존 — 마지막으로 고른 카드가 버린 더미 맨 위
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
  var heldPay = null;        // 버린 카드 확인 창을 탭할 때까지 미뤄 둔 결제 프롬프트
  var discardBatch = [];     // 한 번에 버려진 손패 카드들(모아서 한 창으로)
  var discardTimer = null;
  var discardPending = false; // 버린 카드 창이 뜨기 전(모으는 중)에도 다음 프롬프트를 미룬다
  var strikeHidden = {};     // uid -> 진행 중인 타격 연출 수. 복제본이 날아가는 동안
                             // 원본이 제자리에 남아 복제처럼 보이지 않게 숨긴다(2026-12-18).
                             // 스냅샷 재렌더로 원본 DOM이 새로 생겨도 renderAll이 다시 숨긴다.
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
      minions: [], missionAllies: [], missionMinions: [], sideSchemes: [], environments: [], specialCards: [], victory: [], encounterCount: 0, victoryCount: 0,
      collection: [], collectionCount: 0,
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
    heldPay = null; discardBatch = []; clearTimeout(discardTimer); discardTimer = null; discardPending = false;
    handUp = false; mulliganOpen = false; prevStage = null; peakThreatByUid = {};
    try { closeAttachedCards(); } catch (e) {}
    try { closeAllSheets(true); } catch (e) {}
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
    playFromDiscard: function (u) { cmd("playFromDiscard", { uid: u }); },
    activate: function (u) { cmd("activate", { uid: u }); },
    allyAttack: function (u, targetUid) { cmd("allyAttack", { uid: u, targetUid: targetUid || "" }); },
    allyThwart: function (u, targetUid) { cmd("allyThwart", { uid: u, targetUid: targetUid || "" }); },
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
      log(josaQEul(c.name) + " 사용했습니다. (예시)");
      toast(c.name + " 사용 (예시 화면)");
      renderAll();
    },
    playFromDiscard: function (u) {
      var c = byUid(u);
      if (!c) return;
      ST.discard = (ST.discard || []).filter(function (x) { return x.uid !== u; });
      ST.discardCount = ST.discard.length;
      log(josaQEul(c.name) + " 버린 더미에서 사용했습니다. (예시)");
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
      if (a.exhausted) { toast(josaEun(a.name) + " 이미 소진됐어요."); return; }
      var t = targetUid ? byUid(targetUid) : ST.villain;
      strikeFx(u, t && t.uid);
      a.exhausted = true;
      if (t && t.role === "minion") damageMinion(t, num(a.atk));
      else damageVillain(num(a.atk), josaIga(a.name) + " 공격했습니다.");
    },
    allyThwart: function (u, targetUid) {
      var a = byUid(u);
      if (!a) return;
      if (a.exhausted) { toast(josaEun(a.name) + " 이미 소진됐어요."); return; }
      var t = targetUid ? byUid(targetUid) : ST.mainScheme;
      strikeFx(u, t && t.uid);
      a.exhausted = true;
      thwartScheme(t || ST.mainScheme, num(a.thw), josaIga(a.name) + " 저지했습니다.");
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
      banner("빌런 단계", josaIga(ST.villain ? ST.villain.name : "빌런") + " 움직입니다…");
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
      kind: o.kind || "", text: o.text || "", flavor: o.flavor || "", traits: o.traits || "", faction: o.faction || "",
      icon: o.icon || "i-cards", color: o.color || (g150() + "#2C3242,#171A23)"),
      cost: typeof o.cost === "number" ? o.cost : -1,
      sch: num(o.sch), atk: num(o.atk), thw: num(o.thw), def: num(o.def),
      hp: num(o.hp), maxHp: num(o.maxHp || o.hp), damage: num(o.damage),
      threat: num(o.threat), counters: num(o.counters), counterName: o.counterName || "",
      exhausted: !!o.exhausted, ready: !o.exhausted, guard: !!o.guard, patrol: !!o.patrol, tough: !!o.tough,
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
    // 붙은/밑에 쌓인 카드까지 재귀해 롱프레스 상세·byUid가 찾게 한다(2026-12-18).
    // 전에는 업그레이드·서포트·음모 아래 카드가 목록에 없어 상세를 못 봤다.
    function add(arr) {
      if (!arr) return;
      for (var i = 0; i < arr.length; i++) {
        if (!arr[i]) continue;
        list.push(arr[i]);
        add(arr[i].attachments);
      }
    }
    add(ST.hand); add(ST.allies); add(ST.upgrades); add(ST.supports); add(ST.events);
    // 멀리건 손패(2P 손패는 ST.hand에 없다) — 롱프레스 상세 조회용
    (ST.mulliganHands || []).forEach(function (h) { if (h) add(h.hand); });
    add(ST.minions); add(ST.missionAllies); add(ST.missionMinions);
    add(ST.sideSchemes); add(ST.environments); add(ST.specialCards);
    add(ST.victory); add(ST.collection); add(ST.discard); add(ST.invocationDiscard); add(ST.deckCards);
    if (ST.magikTop) add([ST.magikTop]);
    if (ST.hero) add([ST.hero]);
    if (ST.villain) add([ST.villain]);
    if (ST.mainScheme) add([ST.mainScheme]);
    multiVillains().forEach(function (v) {
      add([v]);
      if (v.scheme) add([v.scheme]);
    });
    return list;
  }
  function byUid(uid) {
    if (!uid) return null;
    var list = allCards();
    for (var i = 0; i < list.length; i++) if (list[i] && list[i].uid === uid) return list[i];
    return null;
  }
  // ── 카드 밑에 쌓인/붙은 카드 보기(2026-12-18) ─────────────────────────────
  // 브루노 카렐리 밑에 뒷면으로 붙인 카드처럼, 호스트 카드 아래 쌓인 카드를
  // 볼 방법이 없었다. 호스트를 탭하면 나열 창이 뜨고(꾹 누르면 상세, 탭하면
  // 확대 상세), 행동 발동·조준은 창 안 버튼으로 이어진다. 대상 선택·결제·
  // 조준 중에는 가로채지 않는다.
  function underCards(c) { return (c && c.attachments) || []; }
  function tuckedCards(c) {
    return underCards(c).filter(function (a) { return a && (a.tucked || a.faceDown); });
  }
  function hasUnder(c) {
    if (!c || !underCards(c).length) return false;
    // 동료·하수인·빌런·영웅은 장착물이 따로 보이므로 끼운 카드가 있을 때만.
    if (c.role === "ally" || c.role === "minion" || c.role === "villain" || c.role === "hero")
      return tuckedCards(c).length > 0;
    return true;
  }
  function underBadge(c) {
    if (!hasUnder(c)) return "";
    var n = (c.role === "ally" || c.role === "minion" || c.role === "villain" || c.role === "hero")
      ? tuckedCards(c).length : underCards(c).length;
    return '<span class="underbadge" data-under-host="' + esc(c.uid) +
      '" aria-label="밑에 놓인 카드 ' + n + '장 보기">밑 ' + n + "</span>";
  }
  function openPileList(title, cards, acts) {
    $("#listTitle").textContent = title;
    $("#listDesc").textContent = "";
    var body = $("#listBody");
    body.innerHTML = "";
    (acts || []).forEach(function (a) {
      var b = document.createElement("button");
      b.className = "under-act";
      b.textContent = a.label;
      b.addEventListener("click", function () { closeSheet("#listSheet"); a.fn(); });
      body.appendChild(b);
    });
    var grid = document.createElement("div");
    grid.className = "pilegrid";
    (cards || []).forEach(function (c) { grid.appendChild(discardCardEl(c)); });
    if (!grid.children.length) grid.innerHTML = '<p class="pileempty">—</p>';
    body.appendChild(grid);
    $("#listSheet").classList.add("pilecards");
    peekMarkOverlay("#listSheet");
    openSheet("#listSheet");
    $("#listSheet").scrollTop = 0;
  }
  // 붙은/밑에 놓인 카드 보기 — 2027-01-02 통합: 예전에는 오른쪽 큰 목록 창(#listSheet,
  // openPileList)을 열었는데, 붙은 카드 보기 3곳(배지 탭·카드 직접 탭·더미 한 장 탭)을
  // 모두 작은 중앙 창(#attModal, openAttachedCards)으로 모은다. #listSheet 는 덱·버린
  // 더미·조우 덱·승리·수집품 전용으로만 남긴다.
  function openUnder(host) {
    if (!underCards(host).length) return;
    closeFan();
    // 2027-01-02 — 창 아래 행동 버튼 줄을 없앴다(사용자 지시). 창에는 제목·카드만 두고,
    // 카드를 짧게 누르면 그 카드의 능력 사용(발동 불가면 확대 상세), 꾹 누르면 .cardpeek 상세.
    openAttachedCards(host.uid);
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
        showReveal(m.cards || [], m.caption, null, m.boostId, m);
        break;
      case "notice":
        if ((m.title || "") === "버린 카드" && m.code && !/덱 맨 위/.test(m.message || "")) {
          // 강제·무작위 손패 버림 — 뭐가 버려졌는지 확인 창을 띄우고 탭해야 넘어간다.
          // 한 번에 여러 장 버려지면 잠깐 모아 한 창으로 다 보여 준다(PC판 배치와 동일).
          discardBatch.push({ code: m.code, name: m.name || "", sub: m.sub || "" });
          discardPending = true;
          clearTimeout(discardTimer);
          discardTimer = setTimeout(function () {
            var cards = discardBatch; discardBatch = []; discardTimer = null; discardPending = false;
            if (cards.length) showReveal(cards, "버린 카드!", null, null, null, true);
          }, 150);
        }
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
        // 승리 기록 알람은 띄우지 않는다(2026-12-18). 종료 화면이 이미 뜬다.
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
      case "imageCacheProgress":
      case "heroChoice":
      case "startFail":
      case "quit":
      case "multi":
        if (window.MCMenu) MCMenu.onMessage(m);
        break;
      case "sfx":
        if (window.MCSound) MCSound.play(m.kind);
        break;
    }
  };

  function applySnapshot(m) {
    // 상대 매트를 보는 중 새 스냅샷이 왔다 — 먼저 내 실제 스냅샷으로 반영하고, 마지막에 다시 상대 매트를 그린다
    if (realST != null) { ST = realST; realST = null; }
    var wasMulligan = ST.mulligan;
    // 드로우 연출 대상 — 직전 손패에 없던 카드가 새로 들어온 경우만(PC판
    // RefreshHand의 isNew 판정과 같다). 멀리건 중에는 미루고, 멀리건이
    // 끝나면 시작 손패 전체가 날아온다(PC판 _suppressDrawAnim/_startDraw).
    // 활성 플레이어가 바뀐 스냅샷은 상대 손패로 갈아탄 것이라 연출하지 않는다.
    var prevHandUids = {};
    (ST.hand || []).forEach(function (c) { if (c && c.uid) prevHandUids[c.uid] = true; });
    var drawFresh = [];
    if (!m.mulligan && m.loaded) {
      if (wasMulligan) drawFresh = (m.hand || []).slice();
      else if (ST.loaded && m.activePlayer === ST.activePlayer)
        drawFresh = (m.hand || []).filter(function (c) { return c && c.uid && !prevHandUids[c.uid]; });
    }
    ST = m;
    if (window.MCMulti) window.MCMulti.onState(ST);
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
    if (payReq && m.pendingId !== payReq.id) { payReq = null; paySelOrder = []; if (targeting) clearTargeting(); closePayUi(); }
    if (targeting && m.pendingId !== targeting.id) clearTargeting();
    // 조준 유효성 검증 — 조준한 공격자가 이미 소진됐거나(행동 완료) 형태가
    // 바뀌었거나 플레이어 단계가 아니면 조준은 끝난 것이다. 어느 행동
    // 경로로든 조준 해제를 빠뜨려도 스냅샷에서 흐림이 잔류하지 않게 한다.
    if (aim) {
      var aimAllyCard = aim === "ally"
        ? (ST.allies || []).filter(function (a) { return a && a.uid === aimAlly; })[0] : null;
      if (ST.phase !== "Player" ||
          (aim === "hero" && (!ST.heroForm || ST.heroExhausted)) ||
          (aim === "ally" && (!aimAllyCard || aimAllyCard.exhausted)))
        clearAimState();
    }
    renderAll();
    if (drawFresh.length) playDrawFx(drawFresh);
    // 멀티: 상대 매트를 보고 있으면 방금 받은 스냅샷으로 상대 매트를 다시 그린다(아니면 내 매트 그대로)
    if (window.MCMulti && window.MCMulti.syncBoardView) window.MCMulti.syncBoardView();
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
    renderMission();
    renderAllies();
    renderHero();
    renderPiles();
    renderDock();
    if (handUp) renderHandUp();
    markTargets();
    markPayCards();
    applyStrikeHidden();
  }

  function renderHud() {
    $("#encounterCount").textContent = num(ST.encounterCount);
    $("#victoryCount").textContent = num(ST.victoryCount);
    // 승리는 승점이 0보다 클 때만 보인다.
    $("#victoryBtn").style.display = num(ST.victoryCount) > 0 ? "" : "none";
    var remChip = $("#removedChip");
    if (remChip) {
      $("#removedCount").textContent = num(ST.removedCount);
      remChip.style.display = num(ST.removedCount) > 0 ? "" : "none";
    }
    var colBtn = $("#collectionBtn");
    if (colBtn) {
      $("#collectionCount").textContent = num(ST.collectionCount);
      colBtn.style.display = num(ST.collectionCount) > 0 ? "" : "none";
    }
    $("#deckCount").textContent = num(ST.deckCount);
    // 덱이 0장이면(턴 종료 손패 채우기로 바닥난 경우 포함) 덱 칩 테두리를
    // 빨갛게 점등해 다음 드로우 때 재셔플+조우 카드가 오는 걸 알린다.
    $("#deckChip").classList.toggle("deck-empty", num(ST.deckCount) <= 0);
    $("#discardCount").textContent = num(ST.discardCount);
    // 구간43 모바일 패리티 — 매직 덱 맨 위 앞면 카드(탭하면 상세).
    var mt = ST.magikTop, mtBtn = $("#magikTopBtn");
    if (mtBtn) {
      mtBtn.style.display = mt ? "" : "none";
      if (mt) {
        $("#magikTopName").textContent = mt.name || "";
        var mtImg = $("#magikTopImg");
        var src = mt.code ? cardSrc(mt.code) : "";
        if (mtImg.getAttribute("src") !== src) mtImg.setAttribute("src", src);
        mtBtn.setAttribute("aria-label", "덱 맨 위 카드 " + (mt.name || ""));
      }
    }
    // 턴 종료도 사용 불가면 비활성화 표시(플레이어 단계가 아니거나 멀리건·게임 종료).
    var et = $("#endTurnBtn");
    if (et) et.disabled = ST.phase !== "Player" || !!ST.mulligan || !!ST.gameOver;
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
        return '<span class="mini' + (a.exhausted ? " exhausted" : "") + (a.activatable ? " actionable" : "") + '" data-uid="' + esc(a.uid) + '" style="--i:' + i + '">' +
          art(a, { cls: "art mini-art", name: false, crop: "tight" }) + symRow(a) + tokenRow(a) + shieldBar(a) + "</span>";
      }).join("");
      var sch = "";
      if (v.scheme) {
        var tv = sideThreatView(v.scheme, true);
        var label = tv.label;
        var w = tv.width;
        // 뒷면 조우 카드는 빌런 음모 아래에 붙이지 않는다. 음모 밑에 쌓으면
        // 하수인 줄까지 내려와 겹치므로, 메인 음모 아래 공용 선반
        // (renderFacedown)에 둔다(2026-12-19).
        sch = '<button class="mv-scheme' + (v.scheme.activatable ? " actionable" : "") + '" data-uid="' + esc(v.scheme.uid) + '" aria-label="음모 ' + esc(v.scheme.name) + '">' +
          art(v.scheme, { cls: "art mini-art", name: false, crop: "scheme" }) + symRow(v.scheme) + tokenRow(v.scheme) + underBadge(v.scheme) +
          '<span class="threatwrap"><span class="threat">' + label + '</span>' +
          '<span class="threatbar"><i style="width:' + w + '%"></i></span></span></button>';
      }
      var boosts = "";
      for (var i = 0; i < num(v.facedownBoostCount); i++)
        boosts += '<span class="mv-boost"><img src="' + esc(cardSrc("back_encounter")) + '" alt="" onerror="this.remove()"></span>';
      // 단일 빌런·영웅과 동일: 원형 테두리 곡선 게이지(hparc) + 중앙 위 숫자(v7, 직선 바 삭제)
      var arcLen = (v.infiniteHp ? 1 : pct(num(v.hp), num(v.maxHp))) * 84.19;
      var arcOff = 0;   // v8: 왼쪽 끝 고정, 오른쪽부터 줄어든다(양쪽 줄어듦 금지)
      return '<div class="mv-unit' + (v.active ? " active" : "") + '">' +
        '<span class="mv-portwrap">' +
          '<button class="mv-port' + (v.exhausted ? " exhausted" : "") + (v.activatable ? " actionable" : "") + '" data-uid="' + esc(v.uid) + '" aria-label="빌런 ' + esc(v.name) + '">' +
            (v.code ? '<img alt="" data-port="' + esc(v.portraitCode || v.code) + '" src="data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7" onload="MCPortrait.crop(this,this.dataset.port)">' : "") +
            boosts +
            (v.underCode ? '<span class="mv-under" aria-label="아래 B 빌런">B</span>' : "") +
            (tokenRow(v) ? '<span class="port-toks">' + tokenRow(v) + "</span>" : "") +
          "</button>" +
          '<svg class="hparc mv-arc" viewBox="0 0 72 72" aria-hidden="true">' +
            '<path class="track" d="M3.6 47.8 A34.5 34.5 0 0 0 68.4 47.8"/>' +
            '<path class="fill v" d="M3.6 47.8 A34.5 34.5 0 0 0 68.4 47.8" style="stroke-dasharray:' + arcLen + ' 84.19;stroke-dashoffset:' + arcOff + '"/>' +
            '<path class="hptextpath" id="mvHpPath' + vi + '" d="M3.6 47.8 A34.5 34.5 0 0 0 68.4 47.8"/>' +
            '<text class="hptext"><textPath href="#mvHpPath' + vi + '" startOffset="50%" text-anchor="middle">' + (v.infiniteHp ? "∞" : num(v.hp) + " | " + num(v.maxHp)) + "</textPath></text>" +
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
    if (!n) { shelf.style.display = "none"; setHtml(shelf, ""); return; }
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
      return '<button class="env-card' + (c.exhausted ? " exhausted" : "") + (c.activatable ? " actionable" : "") + '" data-uid="' + esc(c.uid) + '" aria-label="환경 ' + esc(c.name) + '">' +
        art(c, { cls: "art", name: false, crop: "scheme" }) + symRow(c) + tokenRow(c) + shieldBar(c) + underBadge(c) + "</button>";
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
      return '<button class="sp-card' + (c.exhausted ? " exhausted" : "") + (c.activatable ? " actionable" : "") + '" data-uid="' + esc(c.uid) + '" aria-label="특수 ' + esc(c.name) + '">' +
        art(c, { cls: "art", name: false, crop: "tight" }) + symRow(c) + tokenRow(c) + shieldBar(c) + underBadge(c) + "</button>";
    }).join(""));
  }

  function renderVillain() {
    var v = ST.villain;
    var btn = $("#villainBtn");
    $("#villainHp").textContent = v ? (v.infiniteHp ? "∞" : num(v.hp) + " | " + num(v.maxHp)) : "0 | 0";
    var img = $("#villainImg");
    if (v && v.code) {
      if (img.dataset.port !== v.code) { img.dataset.port = v.code; delete img.dataset.portDone; MCPortrait.crop(img, v.code); }
      img.style.display = "";
    } else img.style.display = "none";
    btn.setAttribute("aria-label", "빌런 " + (v ? v.name : ""));
    if (v) { btn.dataset.uid = v.uid; } else { delete btn.dataset.uid; }
    btn.classList.toggle("exhausted", !!(v && v.exhausted));
    btn.classList.toggle("actionable", !!(v && v.activatable));
    var va = v ? (v.infiniteHp ? 1 : pct(num(v.hp), num(v.maxHp))) * 84.19 : 0; $("#villainArc").style.strokeDasharray = va + " 84.19"; $("#villainArc").style.strokeDashoffset = 0;   // v8: 왼쪽 고정
    setHtml($("#villainStats"), v
      ? '<span class="st atk" title="공격">' + num(v.atk) + '</span>' +
        '<span class="st sch" title="암약">' + num(v.sch) + '</span>'
      : "");
    setPortraitTokens(btn, v);
    var vu = $("#villainUnder");
    if (vu) {
      if (v && hasUnder(v)) {
        vu.textContent = "밑 " + tuckedCards(v).length;
        vu.dataset.underHost = v.uid;
        vu.style.display = "";
      } else vu.style.display = "none";
    }

    // 빌런 장착 카드(겹침)
    var pile = $("#attachPile");
    var atts = (v && v.attachments) ? v.attachments : [];
    var html = ""; // 장착 장수 배지 제거(2026-12-17 사용자 지시)
    for (var i = 0; i < atts.length; i++) {
      html += '<span class="mini' + (atts[i].exhausted ? " exhausted" : "") + (atts[i].activatable ? " actionable" : "") + '" data-uid="' + esc(atts[i].uid) + '" style="--i:' + i + '">' + art(atts[i], { cls: "art mini-art", name: false, crop: "tight" }) + symRow(atts[i]) + tokenRow(atts[i]) + shieldBar(atts[i]) + "</span>";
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
    btn.classList.toggle("actionable", !!(m && m.activatable));
    if (m) { btn.dataset.uid = m.uid; btn.setAttribute("aria-label", "메인 음모 " + m.name); }
    else { delete btn.dataset.uid; }
    var su = $("#schemeUnder");
    if (su) {
      if (m && hasUnder(m)) {
        su.textContent = "밑 " + underCards(m).length;
        su.dataset.underHost = m.uid;
        su.style.display = "";
      } else su.style.display = "none";
    }
    // 메인 음모의 심볼 — 부가 음모와 같은 위치(오른쪽 위)·같은 순서, 여러 개면 ×n으로 합침.
    // 가속은 플레이 영역 전체 합계(mainAccel), 나머지는 메인 음모 자체 값.
    setHtml($("#schemeSyms"), symIcons({
      hazard: m ? num(m.hazard) : 0,
      crisis: !!(m && m.crisis),
      accel: num(ST.mainAccel),
      amplify: m ? num(m.amplify) : 0
    }));

    var side = $("#sidePile");
    var hs = "";
    var sideList = (ST.sideSchemes || []).filter(function (c) { return !schemeUids[c.uid]; });
    for (var i = 0; i < sideList.length; i++) {
      var c = sideList[i];
      var tv = sideThreatView(c);
      var label = tv.label;
      var w = tv.width;
      hs += '<span class="mini scheme' + (c.activatable ? " actionable" : "") + '" data-uid="' + esc(c.uid) + '" style="--i:' + i + ";z-index:" + (20 - i) + '">' +
        art(c, { cls: "art mini-art", name: false, crop: "scheme" }) + symRow(c) + underBadge(c) +
        '<span class="threatwrap"><span class="threat">' + label + '</span>' +
        '<span class="threatbar"><i style="width:' + w + '%"></i></span></span></span>';
    }
    if (!sideList.length) { setHtml(side, ""); side.style.display = "none"; return; }
    setHtml(side, hs);
    side.style.display = "";
  }

  function battlefieldCard(c, kind) {
    var cls = "fcard " + kind + (c.exhausted ? " exhausted" : "") + (kind === "minion" && c.activatable ? " actionable" : "");
    var atts = (c.attachments && c.attachments.length) ? c.attachments : [];
    var attHtml = atts.length
      ? '<span class="fatt-pile" data-owner-uid="' + esc(c.uid) + '">' +
          atts.map(function (a, i) {
            return '<span class="fatt' + (a.exhausted ? " exhausted" : "") + (a.activatable ? " actionable" : "") + '" data-uid="' + esc(a.uid) + '" style="--ai:' + i + '" aria-label="' + esc(a.name) + '">' +
              art(a, { cls: "art", name: false, crop: "tight" }) + tokenRow(a) + shieldBar(a) + '</span>';
          }).join("") +
        '</span>'
      : '';
    return '<span class="funit">' +
      '<button class="' + cls + '" data-uid="' + esc(c.uid) + '" aria-label="' + esc(c.name) + '">' +
        art(c, { cls: "fart", name: false, crop: "hand" }) +
        tokenRow(c) + guardMark(c) + symRow(c) + underBadge(c) +
        '<span class="fb">' +
          '<span class="hpwrap">' +
            '<span class="hpbar"><i style="width:' + ((c.infiniteHp ? 1 : pct(num(c.hp), num(c.maxHp))) * 100) + '%"></i></span>' +
            '<span class="hp">' + (c.infiniteHp ? "∞" : num(c.hp) + "/" + num(c.maxHp)) + '</span>' +
          '</span>' +
        '</span></button>' + attHtml + '</span>';
  }

  function renderMinions() {
    var row = $("#minionRow");
    setHtml(row, (ST.minions || []).map(function (c) { return battlefieldCard(c, "minion"); }).join(""));
    $("#minionField").classList.toggle("empty", !(ST.minions || []).length);
  }

  // 구간45 8절 — 캠페인 임무 지역 동료·감독관·아포칼립스의 요원.
  // role은 missionAlly/missionMinion이라 탭 조준·공격 대상에 섞이지 않고,
  // 그림·체력바만 동료/하수인 카드와 같은 모양으로 그린다.
  function renderMission() {
    var field = $("#missionField");
    if (!field) return;
    var allies = ST.missionAllies || [], minions = ST.missionMinions || [];
    if (!allies.length && !minions.length) {
      field.style.display = "none";
      setHtml($("#missionRow"), "");
      return;
    }
    field.style.display = "";
    setHtml($("#missionRow"),
      allies.map(function (c) { return battlefieldCard(c, "ally"); }).join("") +
      minions.map(function (c) { return battlefieldCard(c, "minion"); }).join(""));
  }

  function renderAllies() {
    var row = $("#allyRow");
    setHtml(row, (ST.allies || []).map(function (c) { return battlefieldCard(c, "ally"); }).join(""));
    // armed는 조준 시작 때 수동으로 붙으므로, HTML이 안 바뀌어 재렌더가 생략돼도
    // 조준 취소 뒤 표시가 남지 않게 매 렌더마다 조준 상태와 맞춘다.
    $$("#allyRow .fcard.ally").forEach(function (el) {
      el.classList.toggle("armed", aim === "ally" && el.dataset.uid === aimAlly);
    });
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
    if (h && h.code) { if (img.dataset.port !== h.code) { img.dataset.port = h.code; delete img.dataset.portDone; MCPortrait.crop(img, h.code); } img.style.display = ""; } else img.style.display = "none";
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
    var hu = $("#heroUnder");
    if (hu) {
      if (h && hasUnder(h)) {
        hu.textContent = "밑 " + tuckedCards(h).length;
        hu.dataset.underHost = h.uid;
        hu.style.display = "";
      } else hu.style.display = "none";
    }
    $("#powerBtn").setAttribute("aria-label", ST.heroForm ? "영웅 능력" : "일상 능력");
    // 사용 불가면 비활성화 표시(.used 회색)로 교체한다.
    // 폼체인지: 이번 라운드 이미 전환했거나 잠금 효과·빌런 단계면 꺼진다(canFlip).
    // 영능: 이번 기간에 이미 썼으면(powerUsed) 꺼진다(사령관처럼 소진 없이
    //   라운드 1회인 영능 포함). canPower 가 false 인 경우(빌런 단계·게임
    //   종료 등)도 꺼진다. 단 소진 자체로는 끄지 않는다 — 소진이 비용이
    //   아닌 영능(사령관 등)은 소진 중에도 쓸 수 있고, 소진이 비용인
    //   영능(쾌속 사격·주문 숙련·뛰어난 도둑·마리아 힐·슈리)은 스냅샷
    //   powerUsed 판정에 이미 들어 있다(2026-12-18 오표시 수정).
    var flipOff = (ST.canFlip === false) || !!ST.flippedThisTurn;
    var powerOff = !!ST.powerUsed || ST.canPower === false;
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
        c.stunned ? 1 : 0, c.confused ? 1 : 0, c.guard ? 1 : 0,
        (c.attachments || []).length].join(":");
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
      d.innerHTML = art(c, { cls: "art", name: false, crop: "tight" }) + symRow(c) + tokenRow(c) + guardMark(c) + shieldBar(c) + underBadge(c);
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
    // 눈 버튼(#boardPeekBtn)이 올라온 손패 카드 밑으로 들어가게 한다(2027-01-02).
    document.body.classList.add("hand-up");
    renderHandUp();
    markTargets();
    markPayCards();
  }
  function lowerHand() {
    handUp = false;
    $("#handUp").classList.remove("on");
    $("#handDock").classList.remove("down");
    document.body.classList.remove("hand-up");
  }

  // 대상 선택 중 손패 위치 — 손패에서 고르는 선택(TargetHand, 손패 후보가
  // 섞인 선택, 손패 난입/방어 수단이 있는 방어 선택)일 때만 손패를 올리고,
  // 캐릭터·적·음모를 보드에서 고르는 선택에서는 자동으로 내린다.
  // 올라온 손패가 영웅 초상 가운데를 가려 치료 대상 등을 탭할 수 없던 문제
  // (의료팀 대상 선택, 2026-12-18 봇 e2e에서 확인).
  function syncHandForTargeting() {
    if (!targeting) return;
    var handUids = {};
    (ST.hand || []).forEach(function (c) { if (c) handUids[c.uid] = true; });
    var needHand = targeting.mode === "TargetHand" ||
      Object.keys(targeting.uids || {}).some(function (uid) { return handUids[uid]; }) ||
      (targeting.mode === "Defense" && Object.keys(interruptUids()).length > 0);
    if (needHand) raiseHand(); else lowerHand();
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
      // 다중 빌런(렉킹 크루·네 기사 등)은 활성 빌런만이 아니라 전원이 공격 대상이다.
      if (!guard) multiVillains().forEach(function (v) { if (v && v.uid) keep[v.uid] = true; });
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
  // 조준 해제 공통 — 행동을 시작하는 모든 경로(확대 창 행동 버튼·영능·
  // 대상 선택/결제/선택 창 진입 등)는 조준을 먼저 풀어야 한다. 안 풀면
  // 행동이 끝나 스냅샷이 와도 aim이 남아 빌런·음모만 밝고 나머지가 흐린
  // 상태로 굳고, 빈 공간을 탭해야만 풀렸다(2026-12-18).
  function clearAimState() {
    if (!aim && !aimAlly) return;
    aim = null; aimAlly = null; clearHint();
  }

  // ── 카드 탭 & 빈 공간 취소 ────────────────────────────────────────────────
  document.addEventListener("click", function (e) {
    // 플레이매트 보기 중(boardPeek)에는 게임 행동으로 이어지지 않는다 —
    // 손패·더미·창 안 카드 탭은 peekBoardTap 이 읽기 전용으로만 처리한다(2026-12-31).
    if (boardPeek) { peekBoardTap(e); return; }
    var ub = e.target.closest ? e.target.closest("[data-under-host]") : null;
    if (ub && !targeting && !payReq && !aim) {
      var host = byUid(ub.dataset.underHost);
      if (host) { openUnder(host); return; }
    }
    var el = e.target.closest ? e.target.closest("[data-uid]") : null;
    if (!el) {
      if ($("#fanOverlay").classList.contains("on")) return;
      // 의무 대상 선택(취소 불가)은 빈 공간 탭으로 취소되지 않는다 — 선택 유지.
      if (targeting && targeting.mandatory && targeting.mode !== "Defense") return;
      if (payReq && !e.target.closest("button") && !e.target.closest("#payBar") &&
          !e.target.closest("#upgradePile") && !e.target.closest("#supportPile") &&
          !e.target.closest(".mcsheet,.list-sheet,#reveal,#fanOverlay,#logModal,#gameMenuModal,#overSheet,.center-modal,#cardPeek") &&
          !e.target.closest("#modal")) {
        cancelPay();
        return;
      }
      if ((aim || (targeting && targeting.cancelable)) &&
          !e.target.closest("button") &&
          !e.target.closest(".mcsheet,.list-sheet,#reveal,#fanOverlay,#logModal,#gameMenuModal,#overSheet,.center-modal,#cardPeek") &&
          !e.target.closest("#modal")) {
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
        openPileFan("", atts, true);   // 하수인 장착 더미도 전부 + 히어로 행동 가능 카드 앞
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
      if (aimAlly && uid === aimAlly) {
        // PC 방식: 조준 중인 동료를 다시 탭하면 행동 능력 발동(가능할 때), 아니면 조준 취소.
        if (c.activatable) {
          aim = null; aimAlly = null; clearHint();
          API.activate(uid);
          renderAll();
        } else cancelAim();
        return;
      }
      if (c.role === "ally" && !c.exhausted) { startAllyAim(c); return; }
      if (c.role !== "hand" && c.role !== "upgrade" && c.role !== "support") {
        toast("적을 탭하면 공격, 음모를 탭하면 저지해요.");
        return;
      }
      aim = null; aimAlly = null; clearHint(); refreshPickDim();   // 손패/필드 카드를 탭하면 조준을 풀고 그 카드를 쓴다
    }
    // 밑에 쌓인/붙은 카드가 있으면 붙은 카드 창 먼저 — 능력 사용·조준은 창 안 버튼으로.
    // 2026-12-31 — 카드 자신이 쓸 수 있는 행동이 있고(주요 음모의 첫 번째 플레이어 행동 등)
    // 붙은 카드 중 스스로 발동하는 카드가 없으면, 붙은 카드 창 대신 행동 선택 창을 띄우고
    // 붙은 카드는 그 창 아래 '붙은 카드 확인 N' 버튼으로 본다(사용자 확정 시안).
    // 붙은 카드 중 발동하는 카드가 있거나(인질·강화 드론) 호스트가 발동할 수 없으면
    // openUnder 로 붙은 카드 창(#attModal, 2027-01-02 #listSheet 에서 통합)을 연다
    // (능력 사용 버튼이 그 창에만 있다).
    if (hasUnder(c)) {
      var anyAttAct = underCards(c).some(function (a) { return a && a.activatable; });
      if (!(c.activatable && !anyAttAct)) { openUnder(c); return; }
    }
    // 즉시 사용 — 상세/확인 창 없이 바로. 상세는 롱프레스.
    if (c.role === "hand") {
      if (c.playable === false) {
        if (isResourceBlock(c.blockReason)) showResourceAlarm();
        else toast(c.blockReason || "지금은 낼 수 없어요.");
        return;
      }
      if (resourceShortage(c)) { showResourceAlarm(); return; }
      cardSnap();
      lowerHand();
      API.play(uid);
      return;
    }
    if (c.role === "ally") {
      if (c.exhausted) {
        // PC 방식: 소진 동료라도 행동 능력이 가능하면(소진 비용이 아닌 능력 등) 발동한다.
        if (c.activatable) { cardSnap(); API.activate(uid); }
        else toast(josaEun(c.name) + " 이미 소진됐어요.");
        return;
      }
      cardSnap();
      startAllyAim(c);
      return;
    }
    if (c.role === "upgrade" || c.role === "support") {
      activateFieldCard(c);
      return;
    }
    // 보드 카드 클릭 행동(2026-12-18) — 빌런 장착물 히어로 행동 해제,
    // GMW 음모·환경의 첫 번째 플레이어 행동(밀라노로 위협 제거) 등.
    // 장착 더미를 눌러 펼친 뒤 카드를 다시 누르면 행동이 발동하고,
    // 상세는 꾹 누르기(롱프레스)로 본다. 전에는 확대 창만 열렸다.
    if (c.activatable) {
      cardSnap();
      closeFan();
      API.activate(uid);
      return;
    }
    if (c.blockReason) { toast(c.blockReason); return; }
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
      if (c.exhausted) { toast(josaEun(c.name) + " 이미 소진됐어요."); return; }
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
  var peekClosedAt = 0;      // 롱프레스 상세(.cardpeek)를 닫은 시각(ms)

  function showCardPeek(c, clientX, clientY) {
    var board = $(".board");
    var peek = $("#cardPeek");
    var pcls = "pimg" + (isSchemeKind(c) ? " scheme" : "");
    var image = c.code
      ? '<span class="' + pcls + '"><img src="' + esc(cardSrc(c.code)) + '" alt="" onerror="this.remove()"></span>'
      : '<span class="' + pcls + '"><span class="ico">' + icon(c.icon || "i-cards") + '</span></span>';
    var idHtml = identityDetailHtml(c);
    var icNames = cardIconNames(c);
    peek.classList.toggle("identity", !!idHtml);
    // v3.17.20 — 인쇄 아이콘 이름(아이콘 수렁·증폭 …)을 종류·특성 아래에, statBonus(공격 +3 등)는
    //  왼쪽 그림 아래가 아니라 오른쪽 상세 본문 바로 아래에(기존 폰트 크기 유지), 키워드 설명은 맨 아래.
    peek.innerHTML = '<span class="peekrow">' + image +
      '<span class="pinfo"><b>' + esc(c.name || "") + "</b>" +
      (c.sub && c.sub !== c.type ? '<span class="psub">' + esc(c.sub) + "</span>" : "") +
      (c.type ? '<span class="ptype">' + esc(typeFactionLine(c)) + "</span>" : "") +
      (idHtml ? "" : traitsHtml(c, "ptraits")) +
      (idHtml ? "" : iconNamesHtml(c)) +
      (idHtml || (c.text ? '<span class="ptext">' + richText(c.text) + "</span>" : "")) +
      (idHtml ? "" : statBonusHtml(c)) +
      (idHtml ? "" : boostStarHtml(c, "pboost")) +
      "</span></span>" + (idHtml ? "" : keywordGlossHtml(c.text, icNames));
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
    peekClosedAt = Date.now();   // 롱프레스 상세를 닫은 시각 — 직후의 클릭을 각 창이 스스로 걸러낸다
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
      { code: o.code, name: o.name || stripTags(o.label || "").replace(/\s*\(HP [^)]*\)\s*$/, ""), sub: o.sub || "", type: o.typeName || o.type || "", text: o.text || "", boostText: o.boostText || "", traits: o.traits || "",
        atkBonus: o.atkBonus || 0, schBonus: o.schBonus || 0,
        hazard: o.hazard || 0, crisis: !!o.crisis, accel: o.accel || 0, amplify: o.amplify || 0 };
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
  // iOS 롱프레스 돋보기(loupe)·콜아웃 차단(2026-12-31) — 게임 UI 안에서는 텍스트 선택·
  // 콜아웃·이미지 드래그를 시작하지 않는다. 입력칸과 .allow-select만 선택을 허용한다.
  // (CSS 의 user-select/touch-callout/user-drag 금지와 겹으로 막는다. touchstart 는
  //  건드리지 않아 스크롤·기존 롱프레스 타이머·passive 처리와 충돌하지 않는다.)
  function textSelectable(t) {
    return !!(t && t.closest && t.closest("input,textarea,select,[contenteditable='true'],.allow-select"));
  }
  document.addEventListener("selectstart", function (e) {
    if (!textSelectable(e.target)) e.preventDefault();
  });
  // 롱프레스로 선택이 잡히면 그 자리에서 풀어 준다(돋보기가 뜨기 전에).
  document.addEventListener("selectionchange", function () {
    var sel = window.getSelection ? window.getSelection() : null;
    if (!sel || !sel.rangeCount || sel.isCollapsed) return;
    var node = sel.anchorNode;
    var el = node && node.nodeType === 1 ? node : (node && node.parentElement);
    if (textSelectable(el) || textSelectable(document.activeElement)) return;
    sel.removeAllRanges();
  });
  document.addEventListener("contextmenu", function (e) {
    if (textSelectable(e.target)) return;
    e.preventDefault();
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
  // opts.readOnly: 로그에서 카드 상세를 열 때처럼 보기 전용(2026-12-31).
  // 행동 버튼(사용하기·공격·저지·능력 사용)을 만들지 않고 #modalActs를 숨긴다.
  function openCardModal(c, opts) {
    // 플레이매트 보기 중에는 언제 열어도 보기 전용으로 강제한다(2026-12-31).
    var readOnly = !!(opts && opts.readOnly) || boardPeek;
    var big = $("#bigCard");
    big.classList.toggle("scheme", isSchemeKind(c));
    var image = c.code
      ? '<span class="bimg' + (isSchemeKind(c) ? " scheme" : "") + '"><img src="' + esc(cardSrc(c.code)) + '" alt="" onerror="this.remove()"></span>'
      : '<span class="bimg' + (isSchemeKind(c) ? " scheme" : "") + '"><span class="ico">' + icon(c.icon || "i-cards") + '</span></span>';
    var idHtml = identityDetailHtml(c);
    var icNames = cardIconNames(c);
    big.innerHTML = image +
      "<div class=\"binfo\"><h3>" + esc(c.name) + "</h3>" +
      (c.sub && c.sub !== c.type ? '<div class="sub">' + esc(c.sub) + "</div>" : "") +
      '<div class="btype">' + esc(typeFactionLine(c)) + "</div>" +
      (idHtml ? "" : traitsHtml(c, "btraits")) +
      (idHtml ? "" : iconNamesHtml(c)) +
      (idHtml || '<p class="btext">' + richText(c.text || "문구가 없습니다.") + "</p>") +
      statBonusHtml(c) +
      (c.flavor ? '<div class="flavor">' + richText(c.flavor) + "</div>" : "") +
      boostStarHtml(c, "bboost") +
      (idHtml ? "" : keywordGlossHtml(c.text, icNames)) +
      "</div>";

    var acts = $("#modalActs");
    acts.innerHTML = "";

    function addAct(label, enabled, fn, ghost) {
      var b = document.createElement("button");
      b.className = ghost ? "ghost" : "primary";
      b.textContent = label;
      b.disabled = !enabled;
      // 확대 창 행동(공격·저지·능력 사용·사용하기)은 조준을 끝낸다 —
      // 꾹 눌러 연 창에서 행동하면 조준이 남아 흐림이 굳던 문제.
      b.addEventListener("click", function () { clearAimState(); refreshPickDim(); fn(); });
      acts.appendChild(b);
    }

    if (!readOnly) {
      if (c.role === "hand") {
        addAct(c.playable ? "사용하기" : (c.blockReason || "지금은 낼 수 없음"), !!c.playable, function () {
          if (resourceShortage(c)) { showResourceAlarm(); return; }
          closeModal(); API.play(c.uid);
        });
      } else if (c.role === "ally") {
        addAct("공격", !c.exhausted, function () { closeModal(); API.allyAttack(c.uid); });
        addAct(c.exhausted ? "저지 (소진)" : "저지", !c.exhausted, function () { closeModal(); API.allyThwart(c.uid); }, true);
      } else if (c.role === "upgrade" || c.role === "support" || c.activatable || c.blockReason) {
        // 능력 사용 — 붙은 카드 목록(#listSheet)에서 연 상세라면 목록도 함께 닫는다(2027-01-01).
        // 목록이 남으면 지불 바·자원 카드 위를 가려 지불할 수 없다.
        addAct(c.activatable ? "능력 사용" : (c.blockReason || "지금은 사용할 수 없음"), !!c.activatable, function () { closeModal(); closeFan(); closeSheet("#listSheet"); API.activate(c.uid); });
      }
    }
    // 닫기 버튼은 없다(2026-12-17) — 창을 다시 탭하면 꺼진다.
    // 행동 버튼이 없으면 빈 acts 줄이 여백만 차지하므로 숨긴다.
    acts.style.display = !readOnly && acts.children.length ? "" : "none";
    peekMarkOverlay("#modal");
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
    wrap.scrollLeft = 0;
    var n = items.length;
    // 카드는 겹치지 않게 좌우로 나열하고, 넘치면 터치 슬라이드(가로 스크롤)로
    // 움직여 고른다(2026-12-18). 예전에는 화면 폭에 맞춰 겹쳐서 카드가
    // 많아지면 고르기 어려웠다. 슬라이드바는 CSS로 숨긴다.
    for (var i = 0; i < n; i++) {
      var it = items[i], c = it.card;
      var b = document.createElement("button");
      b.className = "fan-card" + (c.exhausted ? " exhausted" : "") + (c.activatable ? " actionable" : "") + (it.usable === false ? " fan-unusable" : "") + (isSchemeKind(c) ? " scheme" : "");
      b.dataset.uid = esc(c.uid);
      var fanExtra = symRow(c) + tokenRow(c) + guardMark(c) + shieldBar(c);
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
      b.innerHTML = art(c, { cls: "art", name: false, crop: isSchemeKind(c) ? "scheme" : "tight" }) + fanExtra + underBadge(c);
      wrap.appendChild(b);
    }
    peekMarkOverlay("#fanOverlay");
    openSheet("#fanOverlay");
    markTargets();
    markPayCards();
  }
  function closeFan() { closeSheet("#fanOverlay"); }

  // ── 붙은/밑에 놓인 카드 창(#attModal, 2026-12-31 → 2027-01-02 통합) ──────
  // 주요 음모(행성을 지켜라 2B 등)처럼 능력 선택지가 있는 카드를 눌렀을 때 기존에는
  // 큰 나들 창(#listSheet 드로어)이 먼저 떠서 '비어 보이는' 창이 떴다. 선택지 창
  // (.reaction-side) 맨 아래 ‘붙은 카드 확인 N’ 버튼이 이 작은 중앙 창을 띄운다.
  // 2027-01-02 부터 openUnder(배지 탭·카드 직접 탭·더미 한 장 탭)도 같은 창을 쓰고,
  // 창에는 제목과 카드만 둔다(아래 버튼 줄 없음 — 사용자 지시).
  // 덱·버린 더미·조우 덱·승리·수집품의 목록 창(#listSheet)만 종전 그대로다.
  function openAttachedCards(uid) {
    var host = byUid(uid);
    if (!host) return;
    var cards = underCards(host);
    if (!cards.length) { toast("붙은 카드가 없어요."); return; }
    var m = $("#attModal");
    if (!m) return;
    var tucked = tuckedCards(host).length > 0;
    m.innerHTML = '<div class="att-box">' +
      '<div class="att-head"><span class="att-title">' + esc(host.name) +
        ' — ' + (tucked ? "밑에 놓인 카드 " : "붙은 카드 ") + cards.length + '</span>' +
        '<button type="button" class="att-x" data-att-close aria-label="닫기">' + icon("i-x") + '</button></div>' +
      '<div class="att-cards">' + cards.map(function (c) {
        return '<button type="button" class="att-card" data-uid="' + esc(c.uid) +
          '" aria-label="' + esc(c.name || "") + '">' +
          art(c, { cls: "art", name: false, crop: "hand" }) + '</button>';
      }).join("") + '</div></div>';
    m.classList.add("on");
    m.setAttribute("aria-hidden", "false");
  }
  function closeAttachedCards() {
    var m = $("#attModal");
    if (!m || !m.classList.contains("on")) return;
    m.classList.remove("on");
    m.setAttribute("aria-hidden", "true");
    m.innerHTML = "";
  }
  // 창 안 탭 — ✕·바깥은 닫기, 카드는 짧게 누르면 그 카드의 능력 사용(발동 가능한 카드만),
  // 발동할 수 없으면 확대 상세(#modal). 꾹 누르면 기존 .cardpeek 상세(pointerdown 롱프레스).
  // (캡처 단계 핸들러가 stopPropagation 으로 이벤트를 여기서 끝내므로 버튼마다 따로 달지 않고 여기서 처리한다.)
  document.addEventListener("click", function (e) {
    var m = e.target.closest ? e.target.closest("#attModal") : null;
    if (!m) return;
    e.stopPropagation();
    // 꾹 눌러 상세를 본 뒤의 클릭은 무시한다(상세를 닫으면서 바로 확대 창·능력 사용으로 이어지는 것을 막음).
    // suppressClickUntil 은 먼저 도는 전역 억제 핸들러가 0 으로 되돌리므로, 닫힌 시각으로 직접 본다.
    if (Date.now() - peekClosedAt < 400) return;
    if (e.target.closest("[data-att-close]")) { closeAttachedCards(); return; }
    var cardBtn = e.target.closest(".att-card");
    if (cardBtn) {
      var c = byUid(cardBtn.dataset.uid);
      // 상세 창(#modal, z130)이 이 창(z97)보다 위다 — 붙은 카드 창을 먼저 닫는다.
      closeAttachedCards();
      if (!c) return;
      if (c.activatable) { clearAimState(); refreshPickDim(); API.activate(c.uid); }
      else openCardModal(c);
      return;
    }
    if (e.target === m) closeAttachedCards();
  }, true);

  // ── 시트 공통 ─────────────────────────────────────────────────────────────
  function openSheet(sel) {
    if (sel === "#listSheet" || sel === "#modal" || sel === "#paySheet" || sel === "#promptSheet" || sel === "#gameMenuModal" || sel === "#logModal") { $("#scrim").classList.add("on"); }
    else if (sel === "#fanOverlay") { $("#scrim").classList.add("on", "clear"); }
    $(sel).classList.add("on");
    syncBoardPeek();
  }
  function closeSheet(sel) {
    if (sel === "#promptSheet") closeAttachedCards();   // 선택지 창을 닫으면 붙은 카드 창도 함께 닫는다
    $(sel).classList.remove("on");
    syncBoardPeek();
    var gm = $("#gameMenuModal"), lm = $("#logModal");
    if (!$("#listSheet").classList.contains("on") && !$("#fanOverlay").classList.contains("on") &&
        !$("#modal").classList.contains("on") && !$("#paySheet").classList.contains("on") && !$("#promptSheet").classList.contains("on") &&
        !(gm && gm.classList.contains("on")) && !(lm && lm.classList.contains("on"))) {
      $("#scrim").classList.remove("on", "clear");
    }
  }
  // forceAll: 겹친 창을 층별로 닫지 않고 한 번에 전부 닫는다(새 게임 시작 직전 등).
  function closeAllSheets(forceAll) {
    // 플레이매트 보기 중 겹쳐 연 창(목록·펼침·상세·로그)이 있으면 그것만 닫는다 —
    // 뒤에 숨겨 둔 선택·지불·조준은 건드리지 않고 보기 상태로 그대로 돌아간다.
    if (typeof boardPeek !== "undefined" && boardPeek && peekOverlayAny()) {
      peekOverlayCloseOne();
      return;
    }
    // 카드 상세(#modal)·로그(#logModal)·게임 메뉴(#gameMenuModal)는 선택 창·의무 조준
    // 위에 겹쳐 뜬다(2026-12-31). 이들이 열려 있으면 뒤에서 엔진이 기다리는 선택을
    // 건드리기 전에 겹친 창 하나만 먼저 닫는다 — 예전에는 로그창의 ✕·바깥 탭이
    // closeAllSheets()로 들어와, 뒤에 방어 선택·의무 선택이 있으면 조기 return으로
    // 로그창이 닫히지 않았고(취소 가능한 선택 창이 있으면 그 선택을 취소해 버렸다).
    if (!forceAll) {
      if ($("#modal").classList.contains("on")) { closeModal(); return; }
      var logTop = $("#logModal"), gmenuTop = $("#gameMenuModal");
      if (logTop && logTop.classList.contains("on")) { closeSheet("#logModal"); return; }
      if (gmenuTop && gmenuTop.classList.contains("on")) { closeSheet("#gameMenuModal"); return; }
      // 붙은/밑에 놓인 카드 창(#attModal, z97) — 열려 있으면 그것만 먼저 닫는다(2027-01-02).
      if ($("#attModal").classList.contains("on")) { closeAttachedCards(); return; }
    }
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
  // ── 지불이 시작되면 보기 창을 모두 닫는다(2027-01-01 사용자 지시) ──────────
  // 환경 밑에 붙은 카드 목록(#listSheet)·카드 상세(#modal)·펼침(#fanOverlay)·
  // 로그(#logModal)·게임 메뉴(#gameMenuModal)·붙은 카드 확인 창(#attModal)은
  // 지불 바(#payBar, z85)보다 위(z55~97)에 겹쳐 지불 버튼과 자원 카드 탭을 막았다
  // ("밑에 카드 보는 창이 안 꺼져서 화면을 가려서 지불이 안 된다"). 지불이 시작되면
  // 지불을 가리는 보기 창을 닫아 보드와 손패가 그대로 보이게 한다.
  // 선택 창(#promptSheet)은 엔진의 대기(pending)가 하나라 지불과 공존하지 않고,
  // 닫아 버리면 남은 선택(prompt)을 답할 수 없게 되므로 건드리지 않는다.
  // 버림·공개 확인 창(#reveal)도 heldPay 로 지불을 미뤄 두므로 대상이 아니다.
  function closeSheetsForPay() {
    ["#modal", "#fanOverlay", "#listSheet", "#logModal", "#gameMenuModal"].forEach(function (s) {
      var el = $(s);
      if (el && el.classList.contains("on")) closeSheet(s);
    });
    closeAttachedCards();
  }
  $("#scrim").addEventListener("click", function () { closeAllSheets(); });
  $("#listClose").addEventListener("click", function () { closeAllSheets(); });
  $("#fanOverlay").addEventListener("click", function (e) {
    if (!(e.target.closest && e.target.closest(".fan-card"))) closeFan();
  });
  // 펼침 가로 슬라이드 뒤에 따라오는 클릭이 카드 선택·창 닫기로 이어지지
  // 않게 막는다. 꾹 누르기 상세는 이동 10px에서 기존 롱프레스 처리가
  // 취소하므로 슬라이드와 충돌하지 않는다.
  var fanDrag = null;   // {id, x, y, moved}
  $("#fanCards").addEventListener("pointerdown", function (e) {
    fanDrag = { id: e.pointerId, x: e.clientX, y: e.clientY, moved: false };
  });
  $("#fanCards").addEventListener("pointermove", function (e) {
    if (fanDrag && e.pointerId === fanDrag.id &&
        (Math.abs(e.clientX - fanDrag.x) > 10 || Math.abs(e.clientY - fanDrag.y) > 10))
      fanDrag.moved = true;
  });
  function endFanDrag(e) {
    if (!fanDrag || e.pointerId !== fanDrag.id) return;
    if (fanDrag.moved) suppressClickUntil = Date.now() + 350;
    fanDrag = null;
  }
  $("#fanCards").addEventListener("pointerup", endFanDrag);
  $("#fanCards").addEventListener("pointercancel", endFanDrag);
  $("#fanCards").addEventListener("scroll", function () {
    if (fanDrag) fanDrag.moved = true;
  });
  // 버린 카드 목록(.pilegrid) 가로 슬라이드도 마찬가지 — 슬라이드 뒤
  // 클릭이 카드 확대·플레이로 이어지지 않게 막는다. 목록은 열 때마다
  // 새로 만들어지므로 #listBody에 위임한다.
  var pileDrag = null;   // {id, x, y, moved}
  $("#listBody").addEventListener("pointerdown", function (e) {
    if (!(e.target.closest && e.target.closest(".pilegrid"))) return;
    pileDrag = { id: e.pointerId, x: e.clientX, y: e.clientY, moved: false };
  });
  $("#listBody").addEventListener("pointermove", function (e) {
    if (pileDrag && e.pointerId === pileDrag.id &&
        (Math.abs(e.clientX - pileDrag.x) > 10 || Math.abs(e.clientY - pileDrag.y) > 10))
      pileDrag.moved = true;
  });
  function endPileDrag(e) {
    if (!pileDrag || e.pointerId !== pileDrag.id) return;
    if (pileDrag.moved) suppressClickUntil = Date.now() + 350;
    pileDrag = null;
  }
  $("#listBody").addEventListener("pointerup", endPileDrag);
  $("#listBody").addEventListener("pointercancel", endPileDrag);
  $("#listBody").addEventListener("scroll", function () {
    if (pileDrag) pileDrag.moved = true;
  }, true);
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

  // ── 플레이매트 보기 눈 버튼 (2026-12-18, PC판 AddPeekToggle 대응) ─────────
  // PC판은 창 아래 왼쪽의 글씨 없는 □ 버튼으로 창을 숨겨 플레이매트를 보고,
  // 다시 누르면 창이 돌아온다(버튼 위치는 숨긴 동안에도 그대로). 모바일은
  // 눈 모양 버튼 하나로 통일한다 — 선택·반응·확인 창이 떠 있을 때만 창
  // 아래 왼쪽에 붙고, 누르면 떠 있는 창 전부(어둡게 깔린 배경 포함)를
  // 자리 그대로 숨겨 보드가 보인다. 숨긴 동안에는 꾹 눌러 카드 상세만 볼 수
  // 있고, 보드 탭이 게임 행동으로 이어지지 않게 클릭을 막는다(PC판 호버
  // 상세만 되는 것과 같은 취지). 다시 누르면 창이 그대로 돌아온다.
  // 숨긴 사이 새 창이 뜨면(엔진이 기다리는 선택 등) 자동으로 창을 되돌린다.
  var PEEK_WINDOWS = [
    { sel: "#logModal", box: ".log-box" },
    { sel: "#gameMenuModal", box: ".gmenu-box" },
    { sel: "#modal", box: ".box" },
    { sel: "#promptSheet", box: ".mcbox" },
    { sel: "#mullSheet", box: ".mcbox" },
    { sel: "#paySheet", box: ".mcbox" },
    { sel: "#overSheet", box: ".in" },
    { sel: "#payBar", box: null },
    { sel: "#defendBar", box: null },
    { sel: "#reveal", box: "#revealStack" },
    { sel: ".ingame-options", box: ".ingame-options-box", ingame: true },
    { sel: "#fanOverlay", box: "#fanCards", fan: true },
    { sel: "#attModal", box: ".att-box" },
    { sel: "#listSheet", box: null }
  ];
  var boardPeek = false;       // 지금 창을 숨기고 보드를 보고 있는가
  // 플레이매트 보기 중 위에 겹쳐 보는 읽기 전용 창(2026-12-31) — 목록·펼침·로그·상세.
  // 이 창들이 열려 있는 동안에도 boardPeek 은 유지되고, 뒤에 숨긴 선택·지불·조준은 그대로다.
  var peekOpen = {};           // {셀렉터: true} — boardPeek 위에 지금 겹쳐 보이는 창
  var boardPeekSig = "";       // 숨길 때 떠 있던 창 목록(새 창 감지용)
  var boardPeekLastSig = null; // 마지막으로 본 창 목록(열림 애니메이션 뒤 재배치용)
  // boardPeek 위에 겹쳐 여는 창을 등록한다 — openSheet 보다 먼저 부른다(openSheet 가 곧바로
  // syncBoardPeek 을 부르므로, 그때 이 창이 '새 창'으로 보여 보기 상태가 풀리지 않게).
  function peekMarkOverlay(sel) {
    if (!boardPeek || !sel) return;
    peekOpen[sel] = true;
    // 원래 숨겨 두었던 창을 다시 열어 본 경우에도 보기 상태를 끊지 않는다.
    if (boardPeekSig) boardPeekSig = boardPeekSig.split(",").filter(function (s) { return s && s !== sel; }).join(",");
  }
  function peekOverlayAny() {
    for (var k in peekOpen) if (peekOpen[k]) return true;
    return false;
  }
  // 겹친 창을 위에서부터 하나만 닫는다(상세 → 펼침 → 목록 → 로그). 나머지 보기 상태는 유지.
  function peekOverlayCloseOne() {
    var order = ["#modal", "#fanOverlay", "#listSheet", "#logModal"];
    for (var i = 0; i < order.length; i++) {
      var sel = order[i], el = $(sel);
      if (peekOpen[sel] && el && el.classList.contains("on")) {
        closeSheet(sel);
        delete peekOpen[sel];
        syncBoardPeek();
        return true;
      }
    }
    return false;
  }
  // 플레이매트 보기 중 보드 탭 — 게임 상태를 바꾸지 않는 읽기 전용 동작만 한다.
  // (각자 읽기 전용 핸들러가 있는 영역은 peek 클릭 허용 목록으로 그쪽에 맡긴다.)
  function peekBoardTap(e) {
    var t = e.target;
    if (!t || !t.closest) return;
    if (t.closest("#listSheet,#logModal,#modal,#scrim,#upgradePile,#supportPile,#attachPile")) return;
    if (t.closest("#handDock")) { raiseHand(); return; }        // 손패 누르면 위로 올라온다
    var el = t.closest("[data-uid]");
    if (el) {                                                  // 손패·펼침·더미 카드 → 읽기 전용 상세
      var c = byUid(el.dataset.uid);
      if (c) openCardModal(c, { readOnly: true });
      return;
    }
    if (t.closest("#fanRow") || t.id === "handUp") lowerHand();  // 올라온 손패 바깥 → 내린다
  }
  var peekBtn = document.createElement("button");
  peekBtn.type = "button";
  peekBtn.id = "boardPeekBtn";
  peekBtn.setAttribute("aria-label", "플레이매트 보기");
  peekBtn.setAttribute("aria-pressed", "false");
  peekBtn.innerHTML = icon("i-eye");
  // 2027-01-02 — 손패(.handup, z46) 밑으로 들어가게 z-index 를 낮추려면 같은 겹침 문맥 안에
  // 있어야 한다. #boardPeekBtn 을 .phone 안(position:absolute — .phone 이 position:relative 라
  // 기준이 분명하고, container-type 으로 겹침 문맥이 생기는 브라우저에서도 손패와 같은 문맥이
  // 된다)으로 옮기고 자리 계산도 .phone 기준으로 바꾼다. body.hand-up 일 때 z-index 를
  // 손패(46) 밑(44)으로 낮춘다.
  (document.querySelector(".phone") || document.body).appendChild(peekBtn);

  function peekWindowsOn() {
    var out = [];
    PEEK_WINDOWS.forEach(function (w) {
      var el = $(w.sel);
      if (!el) return;
      if (w.ingame) {
        var root = $("#menuRoot");
        if (!root || !root.classList.contains("on") ||
            !root.classList.contains("ingame-options-root")) return;
      } else if (!el.classList.contains("on")) return;
      out.push({ w: w, el: el });
    });
    return out;
  }
  function peekBoxRect(top) {
    if (top.w.fan) {
      // 펼침 카드는 가로 슬라이드라 보이는 카드들의 합집합이 창 자리다.
      var cards = $$("#fanCards .fan-card");
      var r = null;
      cards.forEach(function (c) {
        var cr = c.getBoundingClientRect();
        if (cr.width === 0) return;
        if (!r) r = { left: cr.left, top: cr.top, right: cr.right, bottom: cr.bottom };
        else {
          r.left = Math.min(r.left, cr.left); r.top = Math.min(r.top, cr.top);
          r.right = Math.max(r.right, cr.right); r.bottom = Math.max(r.bottom, cr.bottom);
        }
      });
      if (r) return r;
    }
    var box = top.w.box ? top.el.querySelector(top.w.box) : top.el;
    return (box || top.el).getBoundingClientRect();
  }
  function placePeekBtn(top) {
    var r = peekBoxRect(top);
    var size = 36, gap = 6, edge = 4;
    // #boardPeekBtn 이 .phone 안(position:absolute)이라 좌표를 .phone 기준으로 바꾼다.
    // 앱·가로 전체화면에서는 .phone 이 화면과 같아 값이 그대로다(2027-01-02).
    var W = window.innerWidth, H = window.innerHeight;
    var phone = document.querySelector(".phone");
    if (phone) {
      var pr = phone.getBoundingClientRect();
      var ox = pr.left + phone.clientLeft, oy = pr.top + phone.clientTop;
      W = phone.clientWidth; H = phone.clientHeight;
      r = { left: r.left - ox, right: r.right - ox, top: r.top - oy, bottom: r.bottom - oy };
    }
    function clampX(x) { return Math.max(edge, Math.min(x, W - size - edge)); }
    function clampY(y) { return Math.max(edge, Math.min(y, H - size - edge)); }
    // 창 바깥에 붙이는 자리만 순서대로 본다: 아래 왼쪽 → 위 왼쪽 →
    // 왼쪽 아래(창 왼쪽 바깥, 아래끝 맞춤) → 오른쪽 아래. 로그 창처럼
    // 세로로 큰 창은 위·아래 공간이 없어도 옆 공간이 남는데, 예전에는
    // 그 경우 창 안쪽 아래 왼쪽으로 들어가 로그 글자를 가렸다(2026-12-19).
    var left, topPx;
    if (r.bottom + gap + size <= H - edge) {
      left = clampX(r.left); topPx = r.bottom + gap;
    } else if (r.top - gap - size >= edge) {
      left = clampX(r.left); topPx = r.top - gap - size;
    } else if (r.left - gap - size >= edge) {
      left = r.left - gap - size; topPx = clampY(r.bottom - size);
    } else if (r.right + gap + size <= W - edge) {
      left = r.right + gap; topPx = clampY(r.bottom - size);
    } else {
      // 사방 다 막힌 화면 꽉 찬 창만 안쪽 아래 왼쪽(붙일 바깥이 없음).
      left = clampX(r.left + gap); topPx = clampY(r.bottom - size - gap);
    }
    var l = Math.round(left) + "px", t = Math.round(topPx) + "px";
    if (peekBtn.style.left !== l) peekBtn.style.left = l;
    if (peekBtn.style.top !== t) peekBtn.style.top = t;
  }
  function syncBoardPeek() {
    var wins = peekWindowsOn();
    var sig = wins.map(function (x) { return x.w.sel; }).join(",");
    // 겹쳐 보는 창이 닫혔으면 보기 목록에서 지운다.
    //(목록·펼침·로그·상세는 구성 변화에서 빠지고, 닫으면 보기 상태로 그대로 돌아온다.)
    Object.keys(peekOpen).forEach(function (sel) {
      var el = $(sel);
      if (!el || !el.classList.contains("on")) delete peekOpen[sel];
    });
    if (!boardPeek && peekOverlayAny()) peekOpen = {};
    var coreSig = wins.filter(function (x) { return !peekOpen[x.w.sel]; })
      .map(function (x) { return x.w.sel; }).join(",");
    if (boardPeek && coreSig !== boardPeekSig) {
      // 숨긴 사이 창 구성이 바뀌었다(새 선택이 떴거나 창이 닫혔다) —
      // 새 창을 못 보고 지나치지 않게 보기를 풀고 창을 되돌린다.
      boardPeek = false;
      peekOpen = {};
      peekBtn.setAttribute("aria-pressed", "false");
    }
    // 숨김 클래스는 지금 상태에 맞게 전부 다시 맞춘다(잔류 방지).
    PEEK_WINDOWS.forEach(function (w) {
      var el = $(w.sel);
      if (el) el.classList.toggle("peek-hidden",
        boardPeek && !peekOpen[w.sel] && sig.split(",").indexOf(w.sel) >= 0);
    });
    var scrim = $("#scrim");
    if (scrim) scrim.classList.toggle("peek-hidden", boardPeek && !peekOverlayAny());
    if (!wins.length) {
      peekBtn.classList.remove("on");
      boardPeekLastSig = sig;
      return;
    }
    peekBtn.classList.add("on");
    // 2027-01-02 — 보기 중에 손패를 올려도(handUp) 눈 버튼은 놓인 자리 그대로 둔다.
    // (예전에는 boardPeek && handUp 일 때 왼쪽 가운데(pbL=6px)로 옮겨서, 손패만 올려도
    //  버튼이 제자리에서 날아갔다 — 사용자 제보. 손을 내려도 왼쪽 가운데에 남았다.)
    if (!boardPeek) {
      placePeekBtn(wins[0]);
      if (sig !== boardPeekLastSig) {
        // 열림 애니메이션(popIn 등)이 끝난 뒤 최종 자리로 한 번 더 맞춘다.
        setTimeout(function () {
          if (boardPeek) return;
          var now = peekWindowsOn();
          if (now.length) placePeekBtn(now[0]);
        }, 280);
      }
    }
    boardPeekLastSig = sig;
  }
  peekBtn.addEventListener("click", function (e) {
    e.preventDefault();
    e.stopPropagation();
    var wins = peekWindowsOn();
    if (!wins.length) return;
    boardPeek = !boardPeek;
    if (!boardPeek) peekOpen = {};
    if (boardPeek) boardPeekSig = wins.map(function (x) { return x.w.sel; }).join(",");
    peekBtn.setAttribute("aria-pressed", boardPeek ? "true" : "false");
    syncBoardPeek();
  });
  // 숨긴 동안 보드 탭이 카드 사용·대상 선택·취소로 이어지지 않게 막는다.
  // 꾹 누르기 상세(pointerdown)는 그대로 된다. 아래 영역만 읽기 전용으로 눌리게 연다(2026-12-31):
  // 손패(올리기·카드 상세)·로그·더미(펼침)·위에 겹쳐 보는 창(목록·펼침·로그·상세)·스크림.
  var PEEK_CLICK_OK = "#handDock,#handUp,#logBtn,#logModal,#discardChip,#encounterChip," +
    "#upgradePile,#supportPile,#attachPile,#sidePile,#envShelf,#facedownShelf,#multiRow,#specialPile," +
    "#fanOverlay,#listSheet,#modal,#scrim";
  document.addEventListener("click", function (e) {
    if (!boardPeek) return;
    if (e.target.closest && e.target.closest("#boardPeekBtn")) return;
    if (e.target.closest && e.target.closest(PEEK_CLICK_OK)) return;
    // 그 밖의 보드 탭 — 게임 행동으로 이어지지 않게 막고, 올라온 손패만 내린다.
    if (handUp) lowerHand();
    e.preventDefault();
    e.stopPropagation();
  }, true);
  // openSheet를 안 거치는 창(지불·방어 바, 종료 화면, 게임 내 옵션 등)도
  // 눈 버튼이 따라붙게 DOM 변화를 본다. 눈 버튼 자신의 변화는 무시한다.
  var peekSyncing = false;
  new MutationObserver(function (muts) {
    if (peekSyncing) return;
    for (var i = 0; i < muts.length; i++) {
      if (muts[i].target === peekBtn) continue;
      // rAF로 미루면 새 창이 뜬 프레임에 눈 버튼이 늦게 붙거나, 숨긴 사이
      // 뜬 창이 한 박자 늦게 되돌아온다 — 바로 맞춘다(동기화가 만드는
      // 클래스 변화는 peekSyncing으로 한 번만 더 돌고 멈춘다).
      peekSyncing = true;
      try { syncBoardPeek(); } finally { peekSyncing = false; }
      return;
    }
  }).observe(document.body, { childList: true, subtree: true, attributes: true, attributeFilter: ["class"] });
  window.addEventListener("resize", function () { if (!boardPeek) syncBoardPeek(); });

  // ── 손패 열기/닫기 ────────────────────────────────────────────────────────
  $("#handUp").addEventListener("click", function (e) {
    // 자원 결제 중에는 빈 곳을 눌러도 손패를 내리지 않는다(자원 아이콘 유지).
    // 플레이매트 보기 중에는 올려 본 손패를 내리는 것은 막지 않는다(2026-12-31 — 숨긴 지불은 그대로).
    if ((!payReq || boardPeek) && (e.target === this || e.target.id === "fanRow")) lowerHand();
  });

  // ── 더미/칩 ───────────────────────────────────────────────────────────────
  function activateFieldCard(c) {
    if (!c) return;
    if (!c.activatable) { toast(c.blockReason || "지금은 사용할 수 없어요."); return; }
    cardSnap();
    clearAimState(); refreshPickDim();
    closeFan();
    API.activate(c.uid);
  }
  // 더미는 왼쪽이 맨 앞 카드(배열의 마지막)라 화면에 보이는 왼쪽→오른쪽
  // 순서는 배열 역순이다. 펼침 창도 보이는 순서 그대로 열어야 눌러 본
  // 위치와 어긋나지 않는다(2026-12-17 사용자 지시).
  function pileFanItems(cards) {
    return (cards || []).slice().reverse().map(function (c) { return { card: c }; });
  }
  // 더미 펼침은 사용 가능한 카드만 거르지 않고 전부 보여 준다(2026-12-18).
  // 지금 사용 가능한(activatable) 카드를 앞에 배치하고, 나머지는 뒤에
  // 원래 보이는 순서 그대로 둔다. dimUnusable이면 못 쓰는 카드를 흐리게
  // 표시한다(부가 음모처럼 원래 발동 개념이 없는 더미는 흐리게 하지 않는다).
  function openPileFan(title, visibleCards, dimUnusable) {
    var usable = [], rest = [];
    (visibleCards || []).forEach(function (c) {
      if (!c) return;
      (c.activatable ? usable : rest).push(c);
    });
    openFan(title, usable.concat(rest).map(function (c) {
      return { card: c, usable: dimUnusable ? !!c.activatable : undefined };
    }));
  }
  // 업그레이드·서포트 더미: 누르면 가로 슬라이드 펼침으로 전부 보여 주고
  // 사용 가능한 카드를 앞에 둔다(2026-12-18). 한 장뿐이면 펼침 없이 바로
  // 사용한다. 밑에 쌓인 카드가 있는 카드는 펼침에서 그 카드를 누르면
  // 나열 창이 먼저 열린다(onCardTap).
  function fieldPileTap(items, emptyMsg, e) {
    if (!items.length) { toast(emptyMsg); return; }
    var tappedEl = e && e.target && e.target.closest ? e.target.closest(".stackcard") : null;
    var tapped = tappedEl ? byUid(tappedEl.dataset.uid) : null;
    if (boardPeek) {
      // 플레이매트 보기 중 — 발동(능력 사용·소진) 없이 펼침으로만 보여 준다(2026-12-31).
      if (e && e.target && e.target.closest && e.target.closest("[data-under-host]")) return;
      openPileFan("", items.slice().reverse(), false);
      return;
    }
    if (targeting) {
      if (tapped && targeting.uids[tapped.uid]) { onCardTap(tapped.uid, tappedEl); return; }
      var cands = items.filter(function (c) { return c && targeting.uids[c.uid]; });
      if (cands.length) { openFan("", pileFanItems(cands)); return; }
      toast("지금은 이 카드를 고를 수 없어요.");
      return;
    }
    if (payReq) return;   // 지불 중 더미 탭은 지불 선택 경로가 처리한다
    if (e && e.target && e.target.closest && e.target.closest("[data-under-host]")) return;
    if (items.length === 1) {
      if (hasUnder(items[0])) { openUnder(items[0]); return; }
      activateFieldCard(items[0]); return;
    }
    openPileFan("", items.slice().reverse(), true);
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
    openPileFan("", atts.slice().reverse(), true);   // 장착 더미도 왼쪽이 맨 앞(배열 역순으로 보임), 히어로 행동 가능 카드 앞
  });
  $("#sidePile").addEventListener("click", function (e) {
    var el = e.target.closest ? e.target.closest("[data-uid]") : null;
    if (el) return;   // 카드 자체 탭은 위임 처리로
    if (!ST.sideSchemes.length) { toast("부가 음모가 없어요."); return; }
    openPileFan("부가 음모", ST.sideSchemes, false);   // 발동 가능(GMW 등) 음모 앞, 나머지는 흐리게 하지 않음
  });

  // 버린 더미만 누르면 목록을 본다. 내 덱은 남은 장수 숫자만 표시한다(목록 보기 없음).
  // PC판 버린 카드 창처럼 이름 목록이 아니라 손패 모양(잘린 크기) 카드를
  // 쭈욱 나열한다(2026-12-18). 꾹 누르면 상세(data-uid 롱프레스 공용 경로),
  // 탭하면 확대 상세. 록죠처럼 버린 더미에서 플레이 가능한 카드는 금색으로
  // 강조하고 탭하면 비용을 지불하고 플레이한다(PC판과 동일).
  // 인보케이션 버린 더미는 PC판처럼 아래 칸으로 붙인다.
  function discardCardEl(c) {
    var b = document.createElement("button");
    b.className = "pilecard" + (c.playableFromDiscard ? " playable" : "");
    b.dataset.uid = esc(c.uid);
    b.setAttribute("aria-label", c.name + (c.playableFromDiscard ? " — 탭하면 비용을 지불하고 플레이합니다" : ""));
    b.innerHTML = art(c, { cls: "art", name: false, crop: "hand" });
    b.addEventListener("click", function () {
      if (c.playableFromDiscard && !(typeof boardPeek !== "undefined" && boardPeek)) { cardSnap(); clearAimState(); refreshPickDim(); closeAllSheets(); API.playFromDiscard(c.uid); return; }
      openCardModal(c);
    });
    return b;
  }
  function openDiscardList() {
    $("#listTitle").textContent = "버린 카드 " + num(ST.discardCount) + "장";
    $("#listDesc").textContent = "";
    var body = $("#listBody");
    body.innerHTML = "";
    var grid = document.createElement("div");
    grid.className = "pilegrid";
    (ST.discard || []).forEach(function (c) { grid.appendChild(discardCardEl(c)); });
    if (!grid.children.length) grid.innerHTML = '<p class="pileempty">—</p>';
    body.appendChild(grid);
    var inv = ST.invocationDiscard || [];
    if (inv.length) {
      var head = document.createElement("h3");
      head.className = "pilehead";
      head.textContent = "인보케이션 버린 카드 (" + inv.length + "장)";
      body.appendChild(head);
      var igrid = document.createElement("div");
      igrid.className = "pilegrid";
      inv.forEach(function (c) { igrid.appendChild(discardCardEl(c)); });
      body.appendChild(igrid);
    }
    $("#listSheet").classList.add("pilecards");
    peekMarkOverlay("#listSheet");
    openSheet("#listSheet");
    $("#listSheet").scrollTop = 0;
  }
  $("#discardChip").addEventListener("click", openDiscardList);
  $("#magikTopBtn").addEventListener("click", function () { if (ST.magikTop) openCardModal(ST.magikTop); });
  $("#encounterChip").addEventListener("click", function () {
    // 구간28 근사5 — 구역 스캔(29008) 중이면 조우 덱 맨 위 카드를 보여 준다.
    var top = ST.sectorScanTop || [];
    if (top.length) { openPileList("조우 덱 맨 위 (앞면 공개)", top); return; }
    // 버린 조우 카드는 공개 정보라 버린 더미처럼 카드 나열로 보여 준다.
    // 남은 조우 덱은 장수만 제목에 적고 목록은 보이지 않는다.
    var enc = ST.encounterDiscardCards || [];
    openPileList("버린 조우 카드 " + enc.length + "장 · 조우 덱 " + num(ST.encounterCount) + "장", enc);
  });
  // 승리 영역도 버린 더미처럼 손패 모양 카드 나열로 보여 준다(2026-12-18).
  // 이름·종류 목록이 아니라 카드만, 꾹 누르면 상세(data-uid), 탭하면 확대 상세.
  $("#victoryBtn").addEventListener("click", function () {
    var cards = ST.victory || [];
    openPileList("승리 (" + cards.length + "장)", cards);
  });
  $("#collectionBtn").addEventListener("click", function () {
    var cards = ST.collection || [];
    openPileList("수집품 (" + cards.length + "장)", cards);
  });

  // ── 목록 시트 ─────────────────────────────────────────────────────────────
  function openList(title, desc, items, actions) {
    $("#listSheet").classList.remove("pilecards");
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
      // 로그창만 닫는다 — 뒤에 떠 있는 선택 창·의무 조준·지불 상태는 건드리지 않는다.
      if (e.target === m || e.target.closest(".log-close")) { closeSheet("#logModal"); return; }
      var lk = e.target.closest(".log-card-link");
      if (lk) {
        // 실제로 쓰인 카드 그대로 연다: 판에 있으면 그 인스턴스(uid),
        // 없으면 스냅샷이 실어 보낸 코드별 상세(logCards).
        // 로그에서 연 상세는 보기 전용 — 행동 버튼(능력 사용·사용하기 등)을 띄우지 않는다(2026-12-31).
        var uid = lk.getAttribute("data-uid");
        var code = lk.getAttribute("data-code");
        var found = uid ? allCards().find(function (x) { return x && x.uid === uid; }) : null;
        if (!found && code && ST.logCards) found = ST.logCards[code];
        if (found) openCardModal(found, { readOnly: true });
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
    peekMarkOverlay("#logModal");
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
    lowerHand();   // 적·음모 대상 선택 — 올라온 손패가 보드를 가리지 않게 내린다
    renderAll();
    markAimTargets();
  }
  function startAllyAim(c) {
    aim = "ally";
    aimAlly = c.uid;
    lowerHand();   // 적·음모 대상 선택 — 올라온 손패가 보드를 가리지 않게 내린다
    renderAll();
    markAimTargets();
    $$('#allyRow [data-uid="' + String(c.uid).replace(/"/g, '\\"') + '"]').forEach(function (el) {
      el.classList.add("armed");
    });
  }
  // 조준 상태에서 대상 확정 — 영웅·동료 모두 대상 uid를 명령에 실어 보낸다.
  // 동료는 전에는 명령 뒤 "공격 대상/음모 선택" 프롬프트에 자동 응답했는데,
  // 그 전에 다른 선택 창(리더십 스킬 등 저지 보정 제안)이 먼저 뜨면 자동
  // 응답이 버려져 조준한 음모가 저지되지 않았다(렉킹 크루 빌런별 음모,
  // 2026-12-19). PC판처럼 대상을 직접 넘긴다.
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
      if (allyUid) API.allyAttack(allyUid, c.uid);
      else API.attackTarget(c.uid);
    } else if (isSchemeCard(c)) {
      if (allyUid) API.allyThwart(allyUid, c.uid);
      else API.thwartTarget(c.uid);
    }
    renderAll();
  }
  function markAimTargets() {
    if (!aim) return;
    var guard = (ST.minions || []).some(function (m) { return m.guard; });
    (ST.minions || []).forEach(markUid);
    if (!guard && ST.villain) markUid(ST.villain);
    // 다중 빌런(렉킹 크루·네 기사 등)은 활성 빌런만이 아니라 전원이 공격 대상이다.
    if (!guard) multiVillains().forEach(markUid);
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
    // 임무 지역 하수인(kind Minion)은 기본 공격 대상이 아니다(구간45).
    return !!c && c.role !== "missionMinion" &&
      (c.role === "villain" || c.role === "minion" || c.kind === "Villain" || c.kind === "Minion");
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
    if (boardPeek) return null;   // 플레이매트 보기 중에는 상세만, 조준 드래그는 막는다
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
      '<span class="db-attacker" id="dbAttacker"></span>' +
      '<span class="db-main">' +
      '<span class="pb-title" id="dbTitle">방어 선택</span>' +
      '<span class="pb-cnt" id="dbMath"></span>' +
      '<div class="db-kws" id="dbKws"></div>' +
      '<div class="db-stars" id="dbStars"></div>' +
      '<span class="pb-extras" id="dbBtns"></span>' +
      '</span>';
    document.body.appendChild(bar);
    return bar;
  }
  function kwColor(kw) {
    if (kw.indexOf("관통") >= 0) return "#FF6B6B";
    if (kw.indexOf("압살") >= 0) return "#F7931E";
    if (kw.indexOf("원거리") >= 0) return "#F2C14E";
    return "#9FC3F5";
  }
  // 보드에서 실제로 탭할 수 있는 카드 요소인가 — 닫힌 창의 잔재는 보드가 아니다.
  // 로그 창 카드 링크·더미 펼침·목록·상세 등 창 안 요소는 창을 닫아도 DOM에
  // 남아 있어서, 제외 목록이 하나라도 빠지면 버린 더미 카드가 보드에 있는
  // 것으로 오판돼 안내만 뜨고 탭할 카드가 없어진다(아미르 칸, 2026-12-19:
  // 로그를 한 번 열었다 닫으면 버린 카드 3장이 전부 로그 링크로 잡혔다).
  // 그래서 창 종류를 나열하는 대신, 지금 화면에 실제로 그려진 요소만 인정한다.
  function boardElForUid(uid) {
    if (!uid) return null;
    var els = document.querySelectorAll('[data-uid="' + String(uid).replace(/"/g, '\\"') + '"]');
    for (var i = 0; i < els.length; i++) {
      var el = els[i];
      if (el.closest("#promptSheet,#listSheet,#modal,#paySheet,#mullSheet," +
                     "#fanOverlay,#logModal,#gameMenuModal,#reveal,#cardPeek,.center-modal")) continue;
      if (!el.getClientRects().length) continue;   // display:none 조상 아래(닫힌 창·빈 더미)
      return el;
    }
    return null;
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
        return !boardElForUid(o.uid);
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
    clearAimState();   // 엔진 대상 선택이 시작되면 로컬 조준은 끝난다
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
      // 손패에서 고르는 선택은 손패를 올리고, 보드 대상 선택은 내린다.
      syncHandForTargeting();
    }
    if (isDef) {
      var bar = ensureDefendBar();
      $("#dbTitle").textContent = (p.playerLabel ? p.playerLabel + " — " : "") +
        stripTags(p.title || "방어 선택");
      // 누가 공격하는지 창만 봐서는 알 수 없어, 창 왼쪽에 공격자 카드
      // 커팅(hand 비율)을 창 높이에 맞게 작게 붙인다(2026-12-18).
      var atkBox = $("#dbAttacker");
      if (atkBox) {
        atkBox.innerHTML = p.attackerCode
          ? art({ code: p.attackerCode, name: p.attackerName || "" }, { crop: "hand", name: false })
          : "";
        atkBox.title = p.attackerName || "";
        atkBox.style.display = p.attackerCode ? "" : "none";
      }
      // 두 줄 표시 — 첫 줄 "공격 2", 둘째 줄 빨간 "부스터 x장"(뒷면 부스트 장수).
      var math = (p.attackWord && p.amount != null)
        ? (esc(p.attackWord) + " " + num(p.baseAmount) + "<br>" +
           '<span class="math-result">부스터 ' + num(p.boostCardCount) + "장</span>")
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
      syncHandForTargeting();   // 손패 방어 수단이 있을 때만 올리고, 아니면 내려 영웅/동료를 가리지 않는다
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
    if (revealHold && !$("#reveal").classList.contains("on") && !discardPending) revealHold = false;
    if (discardPending || revealHold) { heldPrompt = p; return; }   // 확인 창을 탭하면 그때 다음 단계로
    if (pendingAutoPick) {
      var ap = pendingAutoPick;
      pendingAutoPick = null;
      var hit = (p.options || []).filter(function (o) { return o.enabled && o.uid === ap.uid; })[0];
      if (hit && ap.titles.indexOf(p.title || "") >= 0) { clearAimState(); refreshPickDim(); API.answer(p.id, hit.i); return; }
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
    clearAimState();   // 선택 창이 뜨면 로컬 조준은 끝난다(흐림 잔류 방지)
    refreshPickDim();  // 조준만 풀고 표시를 안 맞추면 창을 닫은 뒤에도 흐림이 남는다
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

  // 능력 종류 판정 — 이 창의 제목·설명에 적힌 종류만 쓴다. 제목·설명에
  // 없으면 카드 본문에서 "능력명 — 종류:" 머리말이 제목과 일치할 때만
  // 그 종류를 쓴다. 본문 전체를 훑으면 다른 능력의 종류까지 걸린다
  // (미즈 마블 일상 행동인데 히어로 반응 문구가 있어 "반응!"으로 뜨던 문제).
  function abilityKind(p) {
    var kindRe = /(강제 반응|강제 난입|히어로 반응|히어로 난입|일상 반응|일상 난입|히어로 행동|일상 행동|★\s*부스트|반응|난입|행동|부스트)/;
    var m = plainText((p.title || "") + " " + (p.message || "")).match(kindRe);
    if (m) return m[1];
    var title = String(p.title || "").trim();
    var text = plainText(p.previewText || p.effectSourceText || "");
    if (title.length >= 2 && text) {
      var idx = text.indexOf(title);
      while (idx >= 0) {
        var head = text.substr(idx + title.length, 40)
          .match(/^[\s"'“”‘’]*[—\-–:：]?[\s"'“”‘’]*(강제 반응|강제 난입|히어로 반응|히어로 난입|일상 반응|일상 난입|히어로 행동|일상 행동|반응|난입|행동)/);
        if (head) return head[1];
        idx = text.indexOf(title, idx + 1);
      }
    }
    return "";
  }
  function effectTitle(p) {
    var title = String(p.title || "").trim();
    var src = String(p.effectSource || p.sourceName || p.previewName || "").trim();
    if (!src || title.indexOf("—") >= 0) return title || "선택";
    var kw = abilityKind(p);
    if (/행동$/.test(kw)) kw = "행동";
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
      sub: p.effectSourceSub || p.previewSub || "",
      type: p.effectSourceType || p.previewType || "",
      traits: p.effectSourceTraits || p.previewTraits || "",
      atkBonus: p.effectSourceAtkBonus || p.previewAtkBonus || 0,
      schBonus: p.effectSourceSchBonus || p.previewSchBonus || 0,
      hazard: p.effectSourceHazard || p.previewHazard || 0,
      crisis: !!(p.effectSourceCrisis || p.previewCrisis),
      accel: p.effectSourceAccel || p.previewAccel || 0,
      amplify: p.effectSourceAmplify || p.previewAmplify || 0,
      text: p.effectSourceText || p.previewText || "",
      boostText: p.previewBoostText || "" };
    return { code: code, name: p.previewName || p.sourceName || p.title || "",
      sub: p.previewSub || "",
      type: p.previewType || "", traits: p.previewTraits || "", text: p.previewText || "", boostText: p.previewBoostText || "",
      atkBonus: p.previewAtkBonus || 0, schBonus: p.previewSchBonus || 0,
      hazard: p.previewHazard || 0, crisis: !!p.previewCrisis, accel: p.previewAccel || 0, amplify: p.previewAmplify || 0 };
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
  // 탭 카드 선택(뮤턴트 제네시스 역할 빌딩) — 위 탭은 이벤트/업그레이드,
  // 그 아래 성향 필터 탭(브롤러면 공격·보호). 고른 카드는 탭을 옮겨도
  // 유지되고, 같은 카드를 한 번 더 누르면 선택이 풀린다(안 골라도 됨).
  function promptTabsEl() {
    var el = $("#prTabs");
    if (!el) {
      el = document.createElement("div");
      el.id = "prTabs";
      el.className = "pr-tabs";
      var opts = $("#prOpts");
      opts.parentNode.insertBefore(el, opts);
    }
    return el;
  }
  function refreshPromptTabs() {
    if (!promptTab) return;
    var pressed = $$("#prOpts .mcopt[aria-pressed='true']");
    $$("#prTabs .pr-tab").forEach(function (b) {
      var has = pressed.some(function (x) { return x.dataset.group === b.dataset.group; });
      b.textContent = b.dataset.group;
      b.classList.toggle("has-pick", has);
      b.classList.toggle("on", b.dataset.group === promptTab.group);
    });
    $$("#prTabs .pr-subtab").forEach(function (b) {
      var has = pressed.some(function (x) {
        return x.dataset.group === promptTab.group && x.dataset.subgroup === b.dataset.subgroup;
      });
      b.textContent = b.dataset.subgroup;
      b.classList.toggle("has-pick", has);
      b.classList.toggle("on", b.dataset.subgroup === promptTab.sub);
    });
    $$("#prOpts .mcopt").forEach(function (b) {
      var show = b.dataset.group === promptTab.group &&
        (!promptTab.sub || b.dataset.subgroup === promptTab.sub);
      b.style.display = show ? "" : "none";
    });
  }
  function renderPromptTabs(p) {
    var el = promptTabsEl();
    if (!p.tabbedCards) { el.innerHTML = ""; el.style.display = "none"; promptTab = null; return; }
    var groups = [], subs = [];
    (p.options || []).forEach(function (o) {
      if (o.group && groups.indexOf(o.group) < 0) groups.push(o.group);
      if (o.subGroup && subs.indexOf(o.subGroup) < 0) subs.push(o.subGroup);
    });
    promptTab = { group: groups[0] || "", sub: subs.length > 1 ? subs[0] : "" };
    el.style.display = "";
    el.innerHTML =
      '<div class="pr-tabrow">' + groups.map(function (g) {
        return '<button type="button" class="pr-tab" data-group="' + esc(g) + '">' + esc(g) + "</button>";
      }).join("") + "</div>" +
      (subs.length > 1
        ? '<div class="pr-tabrow sub">' + subs.map(function (s) {
            return '<button type="button" class="pr-subtab" data-subgroup="' + esc(s) + '">' + esc(s) + "</button>";
          }).join("") + "</div>"
        : "");
    el.onclick = function (e) {
      var t = e.target.closest ? e.target.closest(".pr-tab,.pr-subtab") : null;
      if (!t || !promptTab) return;
      e.stopPropagation();
      if (t.classList.contains("pr-tab")) promptTab.group = t.dataset.group;
      else promptTab.sub = t.dataset.subgroup;
      refreshPromptTabs();
    };
    refreshPromptTabs();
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
    $("#promptSheet").classList.remove("reaction", "tap-advance", "encounter-card", "notice-card");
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
    var msg = isEncounter ? "" : (p.tabbedCards ? stripTags(String(p.message || ""))
      : (p.effectSource ? effectMsg(p) : cleanPromptMsg(p)));
    if (p.mode === "Defense" && num(p.amount) > 0) {
      var line = (p.attackWord || "공격") + " " + num(p.baseAmount) + "\n부스터 " + num(p.boostCardCount) + "장";
      msg = (msg ? msg + "\n" : "") + line;
      if (p.defense) msg += "\n내 방어력 " + num(p.defense);
      if (p.boostStars && p.boostStars.length) {
        msg += "\n" + p.boostStars.map(function (b) { return "★ " + b.card + ": " + b.text; }).join("\n");
      }
    }
    // 강제 반응 확인 창의 "→ …기절시켰습니다" 같은 결과 줄은 보여 주지 않는다
    // (초인적 힘·태스크마스터). 비용→효과처럼 줄 중간에 있는 화살표는 그대로다.
    msg = msg.split("\n").filter(function (line) {
      return !/^\s*→/.test(line);
    }).join("\n").trim();
    $("#prMsg").textContent = stripTags(msg);
    $("#prMsg").style.display = msg ? "" : "none";
    // 잔존 근사 14(2026-12-26) — 쉬는 시간(44046) 타이머 창: 경과 시간과
    // 현재 회복량(1분당 1)을 실시간으로 보여 준다. 실제 경과 측정은
    // 브리지가 창을 띄운 시점부터 [회복한다]를 누를 때까지 재서 엔진에
    // 돌려주므로, 여기 표시는 그 측정과 같은 시작점에서 센다.
    if (p.breakTimer) {
      if (!p.previewUid) p.previewUid = "44046";
      if (!p.effectSourceCode) p.effectSourceCode = "44046";
      if (!p.effectSource) p.effectSource = "쉬는 시간";
      var breakPid = p.id, breakStart = Date.now();
      var breakBase = stripTags(msg);
      var breakTick = function () {
        // 창이 열리기 전 첫 틱에서도 꺼지지 않게 프롬프트 id만 본다.
        // 답하면 prompt가 비거나 다음 프롬프트로 바뀌어 스스로 멈춘다.
        if (!prompt || prompt.id !== breakPid) {
          clearInterval(breakIv); return;
        }
        var sec = Math.floor((Date.now() - breakStart) / 1000);
        var mm = Math.floor(sec / 60), ss = sec % 60;
        var breakLine = (breakBase ? breakBase + "\n" : "") +
          "경과 " + mm + ":" + (ss < 10 ? "0" : "") + ss + " · 회복 " + mm;
        $("#prMsg").textContent = breakLine;
        $("#prMsg").style.display = "";
        // 반응 레이아웃은 .msg를 숨기고 복사본(.reaction-msg)을 보여 준다.
        var breakSide = document.querySelector("#promptSheet .reaction-msg");
        if (breakSide) breakSide.textContent = breakLine;
      };
      var breakIv = setInterval(breakTick, 250);
      breakTick();
    }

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
    // 카드 선택 창 — 선택지가 카드면 이름 목록이 아니라 버린 더미 창처럼
    // 손패 모양 카드만 나열해 고른다(2026-12-18). 덱 탐색(forceCardChoice)은
    // 전 옵션이 비활성이어도 본 카드를 그림으로 보여 준다. 대상 선택
    // (TargetCharacter 등 PickCharacter/PickSchemeList)도 보드에 없는 후보
    // (아미르 칸의 버린 더미, 슈리의 덱 속 업그레이드, 조우 덱 맨 위 등)라
    // 선택 창으로 떨어지면 같은 카드 나열로 보여 준다 — 예전에는 모드가
    // Dialog가 아니라는 이유로 "카드명 (HP 0/0) 종류" 목록 버튼이 떴고,
    // 눌러서 쓴 출처 카드까지 크게 함께 떴다. 반응/난입(Interrupt)과
    // 방어(Defense)는 기존 창을 유지한다. 카드 선택지에 '넘어간다' 같은
    // 거절 선택지만 섞인 경우도 카드 나열 + 거절 버튼으로 보여 준다.
    var cardOpts = (p.options || []).filter(function (o) { return o.code; });
    var skipOpts = (p.options || []).filter(function (o) { return !o.code && isSkipOpt(o); });
    var cardChoice = !isEncounter && !handCards && !multiInterrupt && !confirmOnly &&
      cardOpts.length >= 1 &&
      (cardOpts.length === (p.options || []).length ||
        (cardOpts.length >= 2 && !p.allowMulti &&
          cardOpts.length + skipOpts.length === (p.options || []).length)) &&
      (!!p.forceCardChoice || p.mode === "Dialog" ||
        p.mode === "TargetCharacter" || p.mode === "TargetEnemy" ||
        p.mode === "TargetScheme" || p.mode === "TargetHand");
    opts.classList.toggle("cardchoice", cardChoice);
    $("#promptSheet").classList.toggle("cardchoice", cardChoice);
    $("#promptSheet").classList.toggle("tabbedcards", !!p.tabbedCards);
    // 창 폭은 카드 장수에 맞게 늘어난다(theme.css --cc-n, 최대 화면 가로 76%).
    if (cardChoice) $("#promptSheet .mcbox").style.setProperty("--cc-n", cardOpts.length);
    else $("#promptSheet .mcbox").style.removeProperty("--cc-n");
    // 다중 카드 선택지(2026-12-31 시안 v3) — 선택 옵션에 카드가 2장 이상 묶인 창
    // (부스트 조정·난입 여러 장·반응 여러 장·레이스 부스트 취소 등)은 오른쪽 버튼
    // 목록 대신 핸드컷(99×107) 카드를 가로로 나열한다. 노란 제목 하나만 두고
    // 우측 '부스트' 같은 중복 라벨·설명 문구는 없다. 한 번 탭=금색 포커스, 같은
    // 카드를 두 번째 탭(더블탭)=사용 확정, 꾹 누르기=기존 .cardpeek 상세.
    // 건너뛰기('넘어간다' 등)는 오른쪽 아래 버튼으로 분리한다. 카드가 없거나
    // 1장짜리 창·손패 버림·기존 카드 선택 그리드·방어 창은 그대로 둔다.
    // 같은 카드 코드가 두 번 이상이면(한 카드에 선택지가 여러 개 걸린 경우) 카드 그림만으로는
    // 구별할 수 없으므로 카드 나열을 쓰지 않고 기존 텍스트 버튼 창으로 둔다(2026-12-31).
    var seenCardCode = {}, dupCardCode = false;
    cardOpts.forEach(function (o) {
      if (seenCardCode[o.code]) dupCardCode = true;
      seenCardCode[o.code] = true;
    });
    var reactionLike = p.mode === "Interrupt" ||
      /반응|난입|interrupt|response/i.test((p.title || "") + " " + (p.message || "") + " " + (p.sourceName || ""));
    var multiCard = !isEncounter && !handCards && !cardChoice && !p.tabbedCards && !confirmOnly &&
      p.mode !== "Defense" && !p.breakTimer && reactionLike && cardOpts.length >= 2 && !dupCardCode &&
      cardOpts.length + skipOpts.length === (p.options || []).length;
    opts.classList.toggle("multicard", multiCard);
    $("#promptSheet").classList.toggle("multicard", multiCard);
    // 다중 카드 선택지의 상단 노란 제목은 "사용할 카드 선택"으로 통일한다(2026-12-31).
    if (multiCard) $("#prTitle").innerHTML = '<span class="fx-title">사용할 카드 선택</span>' + playerHtml;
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
      if (cardChoice && !o.code) {
        // 카드 선택지에 섞인 거절 선택지('넘어간다' 등)만 글자 버튼으로 남긴다.
        return '<button class="mcopt skip-opt pr-skip" data-i="' + o.i + '"' +
          (o.enabled ? "" : " disabled") + ">" +
          '<span class="opt-label">' + esc(stripTags(o.label)) + "</span></button>";
      }
      if (cardChoice) {
        // 카드만 보여 준다 — 이름·HP·종류 글자는 붙이지 않는다(꾹 누르면 상세).
        return '<button class="mcopt pr-card" data-i="' + o.i + '" data-optpeek="' + o.i + '"' +
          ' data-group="' + esc(o.group || "") + '" data-subgroup="' + esc(o.subGroup || "") + '"' +
          (o.uid ? ' data-uid="' + esc(o.uid) + '"' : "") +
          (o.enabled ? "" : " disabled") +
          (p.allowMulti ? ' aria-pressed="false"' : "") +
          ' aria-label="' + esc(o.name || stripTags(o.label)) + '">' +
          '<span class="pr-card-art">' +
            art({ code: o.code, name: o.name || o.label }, { cls: "art", name: false, crop: "hand" }) +
          "</span>" +
          (o.playerIndex >= 0 ? '<span class="k">P' + (o.playerIndex + 1) + "</span>" : "") +
          "</button>";
      }
      if (multiCard) {
        // 건너뛰기 선택지('넘어간다' 등)는 아래 .acts 오른쪽 아래 버튼으로 뺀다.
        if (!o.code) return "";
        // 카드만 나열한다 — 아래 이름·설명 없음(꾹 누르면 상세, 두 번 탭하면 사용).
        return '<button type="button" class="mcopt pr-handcard pr-hccard" data-i="' + o.i + '" data-optpeek="' + o.i + '"' +
          (o.uid ? ' data-uid="' + esc(o.uid) + '"' : "") +
          (o.enabled ? "" : " disabled") +
          ' aria-pressed="false" aria-label="' + esc(o.name || stripTags(o.label)) + '">' +
          art({ code: o.code, name: o.name || o.label }, { cls: "art", name: false, crop: "hand" }) +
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
    $("#prOk").style.display = (!tapAdvance && !multiCard && (p.allowMulti || noOpts)) ? "" : "none";
    $("#prOk").textContent = p.tabbedCards ? (p.confirmLabel || "선택완료")
      : handMulti ? (p.emptyConfirmLabel || "넘기기") : "확인";
    $("#prOk").disabled = handMulti && num(p.multiMinPick) > 0;
    // 선택지에 이미 '넘어간다' 같은 거절 선택지가 있으면 같은 뜻의 취소 버튼을
    // 중복으로 두지 않는다(PC판 ChoiceUi.ShowCancel과 같은 기준).
    // 거절 선택지가 없을 때는 취소가 유일한 탈출구라 그대로 둔다.
    var dupCancel = (p.options || []).some(function (o) {
      return o.enabled && (isSkipOpt(o) || (p.cancelLabel && o.label === p.cancelLabel));
    });
    $("#prCancel").style.display = (!tapAdvance && !handMulti && p.cancelable && !dupCancel) ? "" : "none";
    $("#prCancel").textContent = p.cancelLabel || "취소";
    // 다중 카드 선택지의 건너뛰기 선택지('넘어간다' 등)는 오른쪽 아래 버튼으로 분리한다
    // (라벨은 엔진이 준 선택지 문구 그대로). 다시 그릴 때마다 이전 버튼은 지운다.
    $$("#promptSheet .acts .pr-hcskip").forEach(function (b) { b.remove(); });
    if (multiCard && skipOpts.length) {
      skipOpts.forEach(function (o) {
        if (!o.enabled) return;
        var sb = document.createElement("button");
        sb.type = "button";
        sb.className = "mcl pr-hcskip";
        sb.dataset.i = o.i;
        sb.textContent = stripTags(o.label);
        $("#promptSheet .acts").appendChild(sb);
      });
    }
    if (isEncounter) {
      // 왼쪽 절반은 카드로만 채우고, 오른쪽 절반에 제목/이름/효과 텍스트.
      var found = p.previewUid
        ? allCards().filter(function (x) { return x && x.code === p.previewUid; })[0]
        : null;
      promptPeekCard = sourceCardOf(p);
      var encText = (promptPeekCard && promptPeekCard.text) || p.previewText || "";
      var encNames = cardIconNames(promptPeekCard || {});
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
            iconNamesHtml(promptPeekCard || {}) +
            (encText ? '<div class="enc-text">' + richTextForm(encText) + "</div>" : "") +
            keywordGlossHtml(encText, encNames) +
          "</div></div>"
        : "";
    } else if (tapAdvance && (p.effectSourceCode || p.previewUid)) {
      // 확인만 있는 알람(강제 반응·강제 난입 등)도 다른 알림창처럼 왼쪽에
      // 카드 이미지를 넣는다. 예전에는 tapAdvance라 선택지를 지우면서
      // 미리보기 이미지까지 함께 사라져 글자만 떴다(초인적 힘·태스크마스터).
      // 제목·설명은 오른쪽 칸으로 옮기고, 터치하면 넘어가는 동작은 그대로다.
      var noticeCard = sourceCardOf(p);
      if (noticeCard && noticeCard.code) {
        promptPeekCard = noticeCard;
        $("#promptSheet").classList.add("notice-card");
        var noticeWide = /음모|Scheme/i.test(noticeCard.type || p.previewType || "");
        opts.innerHTML = '<div class="notice-layout">' +
          '<div class="notice-img-wrap"><button type="button" class="notice-img' +
            (noticeWide ? " wide" : "") + '" data-peek="1"' +
            (noticeCard.uid ? ' data-uid="' + esc(noticeCard.uid) + '"' : "") +
            ' aria-label="' + esc(noticeCard.name || "") + '">' +
            (noticeWide
              ? '<img draggable="false" src="' + esc(cardSrc(noticeCard.code)) + '" alt="" onerror="this.remove()">'
              : art(noticeCard, { cls: "art", name: false, crop: "hand" })) +
          "</button></div>" +
          '<div class="notice-side">' +
            '<div class="notice-title">' + esc(stripTags(effectTitle(p))) + "</div>" +
            (p.playerLabel ? '<div class="player-label">' + esc(p.playerLabel) + "</div>" : "") +
            (msg ? '<div class="notice-msg">' + esc(stripTags(msg)) + "</div>" : "") +
          "</div></div>";
      }
    } else if (!tapAdvance && !handCards && !cardChoice && !multiCard && (!p.allowMulti || multiInterrupt) &&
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
      var kindFound = abilityKind(p);
      var kindMatch = kindFound ? [kindFound, kindFound] : null;
      var srcName = p.effectSource || p.sourceName || p.previewName || srcCard.name || "";
      // 반응 창은 제목/설명을 숨기고 이름·종류·버튼만 보여 준다. 그래서
      // ★부스트 선택(극한의 위험 등)이나 종류를 알 수 없는 선택은 왜 고르는지
      // 화면에서 사라진다 — 이 경우에만 설명 문장을 오른쪽 칸에 함께 보여 준다.
      // 메시지 앞부분의 일반 단어 "부스트 카드"가 먼저 걸려 종류가 그냥
      // "부스트"로 나올 수 있다 — ★가 있으면 ★부스트로 표시한다.
      var kindLabel = kindMatch ? kindMatch[1] : "";
      if (kindLabel === "부스트" &&
          /★/.test(String(p.message || "") + " " + String(p.previewBoostText || srcCard.boostText || "")))
        kindLabel = "★부스트";
      var reactionMsg = "";
      if (!kindMatch || /부스트/.test(kindMatch[1])) {
        reactionMsg = stripTags(String(p.message || "")).trim()
          .replace(/\s*\(\s*★?\s*부스트\s*\)\s*$/, "");
        if (reactionMsg === srcName || reactionMsg === stripTags(String(p.title || "")).trim())
          reactionMsg = "";
      }
      // 붙은 카드가 있으면 오른쪽 선택지 맨 아래에 얇은 구분선 하나 + '붙은 카드 확인 N'.
      // 누르면 붙은 카드만 작은 중앙 창으로 본다(2026-12-31, 사용자 확정 시안).
      var attCount = underCards(srcCard).length;
      var attHtml = attCount
        ? '<div class="reaction-attsep"></div>' +
          '<button type="button" class="reaction-attbtn" data-att-host="' + esc(srcCard.uid) + '">' +
            '붙은 카드 확인 <span class="n">' + attCount + '</span></button>'
        : "";
      opts.innerHTML = '<div class="reaction-layout">' +
        '<div class="reaction-card">' + heroHtml + "</div>" +
        '<div class="reaction-side">' +
          (srcName ? '<div class="reaction-name">' + esc(srcName) + "</div>" : "") +
          (srcCard.sub && srcCard.sub !== srcCard.type ? '<div class="reaction-sub">' + esc(srcCard.sub) + "</div>" : "") +
          (p.playerLabel ? '<div class="player-label">' + esc(p.playerLabel) + "</div>" : "") +
          (kindLabel ? '<div class="reaction-kind">' + esc(kindLabel) + "</div>" : "") +
          (reactionMsg ? '<div class="reaction-msg">' + esc(reactionMsg) + "</div>" : "") +
          '<div class="reaction-opts">' + opts.innerHTML + cancelHtml + "</div>" +
          attHtml +
        "</div></div>";
      }
      // 선택지 하나면 [사용한다]/[넘어간다] 두 버튼으로 즉시 실행.
      if (enabledOpts.length === 1 && p.cancelable) {
        var onlyBtn = opts.querySelector(".reaction-opts .mcopt:not(.reaction-cancel) .opt-label");
        var onlyLabel = String(enabledOpts[0].label || "");
        if (onlyBtn && (onlyLabel.indexOf("—") >= 0 || (p.sourceName && onlyLabel.indexOf(p.sourceName) >= 0)))
          onlyBtn.textContent = "사용한다";
      }
    } else if ((p.effectSourceCode || p.previewUid) && !tapAdvance && !cardChoice && !multiCard) {
      // 미리보기 카드를 꾹 누르면 상세 — img는 pointer-events가 없어 감싸는 span이 받는다.
      // 그림과 상세는 같은 카드(effectSourceCode 우선)여야 한다.
      promptPeekCard = sourceCardOf(p);
      if (promptPeekCard && promptPeekCard.code)
        opts.innerHTML = '<span class="pr-preview-wrap" data-peek="1"><img class="pr-preview" src="' + esc(cardSrc(promptPeekCard.code)) + '" alt="" onerror="this.remove()"></span>' + opts.innerHTML;
    }
    if (tapAdvance && !isEncounter && !$("#promptSheet").classList.contains("notice-card"))
      opts.innerHTML = "";
    renderPromptTabs(p);
    openSheet("#promptSheet");
  }

  $("#prOpts").addEventListener("click", function (e) {
    // 붙은 카드 확인 버튼 — 답하지 않고 붙은 카드만 보여 준다(2026-12-31).
    var attBtn = e.target.closest ? e.target.closest(".reaction-attbtn") : null;
    if (attBtn) {
      e.stopPropagation();
      openAttachedCards(attBtn.dataset.attHost);
      return;
    }
    // 선택지를 고른 탭이 문서 핸들러까지 올라가면, 답을 받아 바로 열린
    // 다음 대상 선택(나눠 제거의 남은 제거량 등)을 빈 공간 취소로 먹을 수
    // 있다(2026-12-21 눈에 띄지 않기·찻주전자 제보). 선택지 탭만 창 안에서 끝낸다.
    // 조우 공개처럼 카드 그림이 선택지 영역 안에 있는 탭-진행 창은 그림 탭이
    // #promptSheet 핸들러까지 올라가야 넘어간다.
    if (!e.target.closest(".mcopt,.reaction-cancel")) return;
    e.stopPropagation();
    if (e.target.closest(".reaction-cancel")) { $("#prCancel").click(); return; }
    var b = e.target.closest(".mcopt");
    if (!b || b.disabled || !prompt) return;
    var i = parseInt(b.dataset.i, 10);
    if ($("#promptSheet").classList.contains("multicard")) {
      // 다중 카드 선택지 — 한 번 탭=포커스(금색 테두리), 같은 카드를 500ms 안에
      // 두 번째 탭(더블탭·더블클릭)=사용 확정. 한 번 탭만으로는 전송하지 않는다.
      var now = Date.now();
      var dbl = multiCardLastTap && multiCardLastTap.id === prompt.id &&
        multiCardLastTap.i === i && now - multiCardLastTap.t < 500;
      if (!dbl) {
        multiCardLastTap = { id: prompt.id, i: i, t: now };
        $$("#prOpts .pr-hccard").forEach(function (x) {
          x.setAttribute("aria-pressed", x === b ? "true" : "false");
        });
        return;
      }
      multiCardLastTap = null;
      var hcId = prompt.id;
      prompt = null;
      closeSheet("#promptSheet");
      clearAimState(); refreshPickDim();
      refreshHand();
      API.answer(hcId, i);
      return;
    }
    if (prompt.allowMulti && !promptImmediate) {
      var on = b.getAttribute("aria-pressed") === "true";
      if (!on && prompt.tabbedCards && num(prompt.groupPickLimit) > 0) {
        // 탭(이벤트/업그레이드)마다 최대 1장 — 같은 탭에서 새로 고르면 교체된다.
        var same = $$("#prOpts .mcopt[aria-pressed='true']").filter(function (x) {
          return x.dataset.group === b.dataset.group;
        });
        while (same.length >= num(prompt.groupPickLimit)) {
          same[0].setAttribute("aria-pressed", "false");
          same.shift();
        }
      }
      // 고른 카드를 한 번 더 누르면 선택이 풀린다 — 안 고르고 넘어갈 수도 있다.
      b.setAttribute("aria-pressed", on ? "false" : "true");
      if (prompt.tabbedCards) refreshPromptTabs();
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
    clearAimState(); refreshPickDim();
    refreshHand();
    API.answer(id, i);
  });
  $("#prOk").addEventListener("click", function (e) {
    e.stopPropagation();
    if (!prompt || $("#prOk").disabled) return;
    var sel = [];
    $$("#prOpts .mcopt[aria-pressed='true']").forEach(function (b) { sel.push(parseInt(b.dataset.i, 10)); });
    var id = prompt.id;
    var multi = prompt.allowMulti;
    prompt = null;
    closeSheet("#promptSheet");
    clearAimState(); refreshPickDim();
    refreshHand();
    if (multi) API.answerMulti(id, sel); else API.answer(id, -1);
  });
  $("#prCancel").addEventListener("click", function (e) {
    if (e) e.stopPropagation();
    if (!prompt) return;
    var id = prompt.id;
    prompt = null;
    promptTapIndex = null;
    closeSheet("#promptSheet");
    clearAimState(); refreshPickDim();
    refreshHand();
    API.cancel(id);
  });
  // 다중 카드 선택지 오른쪽 아래 건너뛰기 버튼 — 그 선택지 번호를 그대로 보낸다.
  $("#promptSheet .acts").addEventListener("click", function (e) {
    var b = e.target.closest ? e.target.closest(".pr-hcskip") : null;
    if (!b || b.disabled || !prompt) return;
    e.stopPropagation();
    var id = prompt.id;
    prompt = null;
    promptTapIndex = null;
    closeSheet("#promptSheet");
    clearAimState(); refreshPickDim();
    refreshHand();
    API.answer(id, parseInt(b.dataset.i, 10));
  });
  // 조우 알람·확인만 있는 알람: 확인 버튼 없이 화면 어디를 터치해도 넘어간다.
  // (이미지를 꾹 눌러 상세를 본 뒤의 클릭은 롱프레스 억제가 막는다.)
  $("#promptSheet").addEventListener("click", function (e) {
    if (!prompt || promptTapIndex == null) return;
    e.stopPropagation();   // 확인 탭이 보드 빈 공간 취소로 새지 않게
    var id = prompt.id;
    var idx = promptTapIndex;
    prompt = null;
    promptTapIndex = null;
    promptPeekCard = null;
    closeSheet("#promptSheet");
    clearAimState(); refreshPickDim();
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
      '<button type="button" class="pb-decline" id="pbDecline" hidden></button>';
    $(".board").appendChild(bar);
    $("#pbOk").addEventListener("click", function () {
      if (!payReq || !paySatisfied(payReq, paySelectedOptions())) return;
      var id = payReq.id, sel = paySelected();
      finishPay(function () { API.pay(id, sel); });
    });
    $("#pbDecline").addEventListener("click", function () { cancelPay(); });
    // 일반 취소 버튼은 두지 않는다 — 창이 서포트를 가려서, 빈 공간 탭으로 취소한다
    // (문서 클릭 핸들러의 payReq 분기). 다만 취소 문구가 "자원을 쓰지 않는다"처럼
    // 대안 결과를 고르는 선택지인 결제(위협·음파 폭발·방해 공작)는 그 버튼을
    // 보여 줘야 한다 — 안 보이면 지불 거부 쪽을 고를 방법이 없어 보인다(2026-12-19).
    // 자동 지불 버튼도 넣지 않는다 — 자원은 전부 수동으로 고른다.
    return bar;
  }
  function closePayUi() {
    closeSheet("#paySheet");
    var bar = $("#payBar");
    if (bar) { bar.classList.remove("on"); bar.classList.remove("org-pay"); }
    document.body.classList.remove("paying");
    markPayCards();
  }
  // 지불 종료/취소 공통 정리 — payReq·targeting·지불 UI 잔류가 없게 한다.
  function finishPay(send) {
    payReq = null;
    paySelOrder = [];
    if (targeting) clearTargeting();
    clearAimState();
    closePayUi();
    if (send) send();
  }
  function cancelPay() {
    if (!payReq) { finishPay(null); return; }
    // 취소 불가 결제(음파 폭발 등 다른 선택지가 없는 경우)는 빈 공간 탭으로도
    // 취소되지 않는다 — 반드시 자원을 골라 지불해야 한다.
    if (payReq.cancelable === false) return;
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
    var affected = group.slice();
    if (next) {
      // 항목18 — 소진 후보는 본체를 먼저 골랐고 3장 미만일 때만 고를 수 있다.
      // 같은 카드에 다른 자원 옵션이 있으면 그쪽만 골라진다.
      var selectedOpts = paySelectedOptions();
      affected = group.filter(function (o) { return payOrgSelectable(o, selectedOpts); });
      if (!affected.length) return;
      affected.forEach(function (o) { if (paySelOrder.indexOf(o.i) < 0) paySelOrder.push(o.i); });
    } else {
      // 항목18 — 조직 지원 본체를 풀면 소진 후보 선택도 함께 푼다.
      if (group.some(function (o) { return o.source === "hand" && o.code === "50014"; })) {
        (payReq.options || []).forEach(function (o) {
          if (o.source === "w91org" && affected.indexOf(o) < 0) affected.push(o);
        });
      }
      paySelOrder = paySelOrder.filter(function (i) {
        return !affected.some(function (o) { return o.i === i; });
      });
    }
    affected.forEach(function (o) {
      var b = document.querySelector('#payOpts .mcopt[data-i="' + o.i + '"]');
      if (b) b.setAttribute("aria-pressed", next ? "true" : "false");
      var eb = document.querySelector('#pbExtras .pb-extra[data-i="' + o.i + '"], #pbExtras .pb-orgcard[data-i="' + o.i + '"]');
      if (eb) eb.classList.toggle("on", next);
    });
    cardSnap();   // 결제 카드 클릭/토글(2026-12-29)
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
    var selectedOpts2 = paySelectedOptions();
    (payReq.options || []).forEach(function (o) {
      if (!o.uid || num(o.value) <= 0) return;   // 0값(자원 없음)은 낼 수 있는 카드로 표시하지 않는다
      // 항목18 — 조직 지원 후보는 본체를 먼저 골라야 선택 가능하게 표시한다.
      if (!payOrgSelectable(o, selectedOpts2)) return;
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
    // 업그레이드·서포트는 지불 중에도 제자리에 둔다(2026-12-23).
    // 예전에는 pay-pop으로 위로 튀어나와 벌어졌는데, 서포트는 오른쪽
    // 지불 확인 칸 뒤로 올라가 가려졌다. 제자리에서 파란 테두리(.payable)로만
    // 표시하고, 겹친 더미에서는 z-index로 위로 올려 탭할 수 있게 한다.
    refreshPickDim();
  }
  // ── 결제 요구 표시(2027-01-01 사용자 지시) ─────────────────────────────────
  // 지불 바 요구 줄을 PC판 PaymentRequirementMarkup 과 같은 규칙으로 바꿨다 —
  // 혼합 요구(requireMix)·단일 종류 요구(requirePhysical/requireEnergy)는 글자 대신
  // 자원 아이콘(ui/res/*.png, resIcon)을 ' · '로 이어 보여 준다.
  // 예전에는 stripTags 가 [energy] 토큰을 '에너지' 글자로 바꾸고, '에너지 + 정신 + 육체
  // 각 1개' 뒤에 r.message('히어로 행동: 에너지 정신 육체 자원을…')를 한 번 더 붙여
  // 같은 요구가 두 번 보이고 아이콘도 사라졌다.
  var PAY_RES_WORD = "(?:\\[(?:energy|mental|physical|wild)\\]|에너지|정신|육체|만능)";
  var PAY_RES_WORD_RE = new RegExp(PAY_RES_WORD, "i");
  // 혼합·단일 종류 요구를 아이콘 조각으로. 구조화된 종류 요구가 아니면 null.
  function payReqIcons(r) {
    var items = [], names = [];
    function add(type, n) {
      for (var i = 0; i < n; i++) { items.push(resIcon(type)); names.push(resName(type)); }
    }
    if (r.requireMix) {
      var mix = String(r.requireMix);
      for (var i = 0; i < mix.length; i++) {
        var ch = mix.charAt(i);
        if (ch === "e") add("energy", 1);
        else if (ch === "m") add("mental", 1);
        else if (ch === "p") add("physical", 1);
        else if (ch === "w") add("wild", 1);
        else if (ch === "a") { items.push('<span class="pb-any">종류 무관</span>'); names.push("종류 무관"); }
      }
      return items.length ? { items: items, plain: mixText(mix).replace(/\s*\+\s*/g, " · ") } : null;
    }
    if (r.requirePhysical) {
      var np = Math.max(0, num(r.physicalNeeded));
      if (np > 0) { add("physical", np); return { items: items, plain: names.join(" · ") }; }
    }
    if (r.requireEnergy) {
      add("energy", Math.max(1, num(r.energyNeeded), num(r.cost)));
      return { items: items, plain: names.join(" · ") };
    }
    return null;
  }
  // r.message 에서 '요구 줄에 이미 아이콘으로 보여 준 비용 문구'를 떼고 효과 설명만 남긴다.
  //   "[mental] 자원 1개를 소비해 이 카드를 버립니다." → "이 카드를 버립니다."
  //   "[mental] 자원 1개를 소비합니다."                → "" (요구 줄만 보여 준다)
  //   "… 자원을 소비하지 않으면 위협 2를 놓습니다."     → "소비하지 않으면 위협 2를 놓습니다."
  //   "육체 자원 1개를 지불하고 히어로를 준비시킵니다."  → "히어로를 준비시킵니다."
  function payEffectText(r) {
    var raw = String(r.message == null ? "" : r.message).trim();
    if (!raw) return "";
    // 구조화된 종류 요구가 아니면(일반 비용·개방 금액) 문장을 그대로 둔다 —
    // 자원 태그 아이콘은 richText 가 그린다.
    if (!(r.requireMix || r.requirePhysical || r.requireEnergy)) return raw;
    var vm = /(?:소모|소비|지불)/.exec(raw);
    if (!vm) return raw;
    var pre = raw.slice(0, vm.index);
    if (!PAY_RES_WORD_RE.test(pre) && !/자원/.test(pre)) return raw;
    // 비용 문구의 시작: 첫 자원 토큰(또는 '자원') 앞까지는 앞 행동 설명(접두어).
    var sm = PAY_RES_WORD_RE.exec(pre);
    var prefix = raw.slice(0, sm ? sm.index : pre.lastIndexOf("자원")).trim();
    var after = raw.slice(vm.index + vm[0].length);
    // '소비하지 않으면 …' 같은 부정문은 동사부터 그대로 효과 설명으로 남긴다.
    if (/^\s*(?:하)?지\s*않/.test(after)) {
      var neg = raw.slice(vm.index).trim();
      return (prefix ? prefix + " " : "") + neg;
    }
    // 동사 활용형(해/하여/하고/합니다/하세요/…)과 이어 주는 기호(→, ,)를 걷어 낸다.
    var rest = after.replace(/^\s*[가-힣]{0,4}\s*/, "");
    rest = rest.replace(/^(?:[\s→,·—\-–>:]+|뒤(?:에|에서)?\s*)*/, "").trim();
    if (!/[가-힣A-Za-z0-9\[\]]/.test(rest)) return "";   // 남은 것이 문장부호뿐이면 요구만
    return (prefix ? prefix + " " : "") + rest;
  }
  // 지불 바 요구 줄 전체 — 아이콘 요구 줄 + (있으면) 효과 설명 줄.
  function payRequirementHtml(r) {
    var icons = payReqIcons(r);
    var reqHtml, reqPlain;
    if (icons) {
      reqHtml = icons.items.join(' <span class="pb-dot">·</span> ');
      reqPlain = icons.plain;
    } else {
      var reqText = r.openAmount ? "자원 " + Math.max(1, num(r.minAmount)) + "개 이상"
        : num(r.cost) > 0 ? "자원 " + num(r.cost) + "개" : "자원 0개";
      reqHtml = esc(reqText);
      reqPlain = reqText;
    }
    // 헬리캐리어 할인은 cost에 이미 반영된 표시 전용 값 — 또 빼지 않는다.
    if (num(r.discountInfo) > 0) {
      var extra = num(r.cost) + num(r.discountInfo) - num(r.printedCost);
      var dtext = "(헬리캐리어 -" + num(r.discountInfo) + (extra > 0 ? ", 비용 +" + extra + " 상쇄" : " 반영") + ")";
      reqHtml += ' <span class="pb-disc">' + esc(dtext) + "</span>";
      reqPlain += " " + dtext;
    }
    var eff = payEffectText(r);
    var html = '<span class="pb-reqline">' + reqHtml + "</span>";
    // 효과 설명은 richText 로 그린다 — esc 를 거친 뒤 자원 태그([energy]…)만 아이콘으로.
    if (eff) html += '<span class="pb-reqeff">' + richText(eff) + "</span>";
    return { html: html, plain: reqPlain + (eff ? " " + stripTags(eff) : "") };
  }
  function applyPay(r) {
    // 버린 카드 확인 창이 떠 있으면 탭한 뒤에 결제 창을 연다(위에 겹쳐 뜨지 않게).
    if (discardPending || (revealHold && $("#reveal").classList.contains("on"))) { heldPay = r; return; }
    // 낼 수 있는 자원으로 요구(총액·종류)를 채울 수 없으면 결제 창을 열지 않고
    // 알람만 띄운다. 총합만 보면 육체 요구에 정신 자원만 있는 경우를 놓친다.
    if (!payFeasible(r)) {
      finishPay(null);
      showResourceAlarm();
      API.cancel(r.id);
      return;
    }
    payReq = r;
    paySelOrder = [];
    clearTargeting();
    clearAimState();   // 결제가 시작되면 로컬 조준은 끝난다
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
    var pbTitleText = stripTags(r.cardKo ? r.cardKo : (r.title || "비용 지불"));
    var pbReq = payRequirementHtml(r);
    var pbReqText = pbReq.plain;
    $("#pbTitle").textContent = pbTitleText;
    $("#pbReq").innerHTML = pbReq.html;
    $("#pbOk").textContent = stripTags(r.confirmLabel || "지불하기");
    // 대안 선택지(취소 문구가 "취소"가 아닌 결제)만 거부 버튼을 보여 준다.
    // 취소 불가(cancelable=false, 음파 폭발에서 소진 선택지가 없을 때 등)는 숨긴다.
    var declineLabel = stripTags(r.cancelLabel || "");
    var declineBtn = $("#pbDecline");
    if (declineBtn) {
      var showDecline = r.cancelable !== false && !!declineLabel && declineLabel !== "취소";
      declineBtn.hidden = !showDecline;
      declineBtn.textContent = showDecline ? declineLabel : "";
    }
    var extras = (r.options || []).filter(function (o) {
      if (num(o.value) <= 0) return false;   // 0값 옵션은 버튼으로도 고를 수 없다
      // 다른 플레이어 대납처럼 보드에 없는 카드는 지불 창 버튼으로 고를 수 있게 한다.
      // 닫힌 로그·펼침 창의 잔재를 보드 카드로 오판하면 버튼이 사라진다(아미르 칸과 같은 경로).
      return !o.uid || o.source === "help" || !boardElForUid(o.uid);
    });
    // 조직 지원(50014) 결제 — 창을 화면 가운데로 옮기고, 본체와 소진 후보를
    // 텍스트 목록이 아니라 카드 모습으로 나열한다(2026-12-26 사용자 요청).
    // 후보는 보드에 있어도 창 안에서 바로 고를 수 있게 카드 버튼으로 낸다.
    var orgOpts = (r.options || []).filter(function (o) { return o && o.source === "w91org" && num(o.value) > 0; });
    var orgPay = orgOpts.length > 0;
    bar.classList.toggle("org-pay", orgPay);
    var orgCardsHtml = "";
    if (orgPay) {
      var seenUid = {}, orgCards = [];
      var bodyOpt = (r.options || []).filter(function (o) {
        return o && o.source === "hand" && o.code === "50014" && num(o.value) > 0;
      })[0];
      if (bodyOpt) orgCards.push({ opt: bodyOpt, body: true });
      orgOpts.forEach(function (o) {
        if (seenUid[o.uid]) return;
        seenUid[o.uid] = true;
        orgCards.push({ opt: o, body: false });
      });
      orgCardsHtml = orgCards.map(function (entry) {
        var o = entry.opt;
        // 본체도 후보와 같은 방식으로 생성 자원(인쇄 자원)을 카드 아래에 표시한다.
        var res = (r.options || []).filter(function (x) {
            return x && x.uid === o.uid && num(x.value) > 0 &&
              (entry.body ? x.source === "hand" : x.source === "w91org");
          })
          .map(function (x) { return resIcon(x.type) + (num(x.value) > 1 ? "×" + num(x.value) : ""); }).join("");
        var tag = res;
        return '<button type="button" class="pb-orgcard' + (entry.body ? " body" : "") +
          '" data-i="' + o.i + '"' + (o.code ? ' data-paypeek="' + o.i + '"' : "") +
          ' aria-label="' + esc(o.name || "") + '">' +
          art({ code: o.code, name: o.name }, { crop: "hand" }) +
          '<span class="pb-orgtag">' + tag + "</span></button>";
      }).join("");
      extras = extras.filter(function (o) { return o.source !== "w91org"; });
    }
    $("#pbExtras").innerHTML = orgCardsHtml + extras.map(function (o) {
      // 대납·보드 밖 자원은 플레이어와 자원 종류까지 적어 동명 카드를 구분한다.
      // 엔진 라벨에는 이미 "카드명 (자원) — P2 대납"이 들어 있다.
      var text = o.source === "help"
        ? (stripTags(o.label || "") || ((o.name || "자원") + " · " + resName(o.type)))
        : ((o.name || stripTags(o.label || "") || resName(o.type)) + " · " + resName(o.type) +
           (num(o.value) > 1 ? " " + num(o.value) : ""));
      return '<button type="button" class="pb-extra" data-i="' + o.i + '"' +
        (o.code ? ' data-paypeek="' + o.i + '"' : "") + ">" + esc(text) + "</button>";
    }).join("");
    // 설명 문장이 길거나 보조 버튼이 여럿이면 창을 가로로 넓혀 세로 높이를
    // 줄인다 — 좁은 창(152u)에서는 문장이 여러 줄로 쌓여 창이 커지고
    // 서포트 더미를 가렸다. 넓혀도 오른쪽 고정·지불하기 중심=가운데 규칙은
    // 그대로라 창 아래쪽이 서포트 위에서 끝난다.
    bar.classList.toggle("wide",
      pbReqText.length > 26 || pbTitleText.length > 14 || extras.length >= 2);
    $$("#pbExtras .pb-extra, #pbExtras .pb-orgcard").forEach(function (eb) {
      eb.addEventListener("click", function () {
        // 같은 카드의 양수 옵션은 함께 토글된다(대납 다중 자원 카드 포함).
        togglePayOption(payOptionByIndex(parseInt(eb.dataset.i, 10)));
      });
    });
    updatePayTotal();
    // 지불을 가리던 보기 창(붙은 카드 목록·상세·펼침·로그·메뉴)을 닫고 지불을 띄운다(2027-01-01).
    closeSheetsForPay();
    bar.classList.add("on");
    document.body.classList.add("paying");
    // 자원 선택이 필요한 프롬프트(카드 비용·의무 자원 소모 등)는 손패를
    // 올려 카드 아래 자원 아이콘이 보이게 한다. 출처 표기가 hand가 아니어도
    // 내 손패 카드가 후보면 올린다.
    var handUids = {};
    (ST.hand || []).forEach(function (c) { if (c) handUids[c.uid] = true; });
    if ((r.options || []).some(function (o) {
      return o.source === "hand" || (o.uid && handUids[o.uid]);
    })) raiseHand();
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
    // 구간62 E6·E7 — 엔진 PaymentRules.Score와 동일: 종류 지정 칸을 먼저
    // 채우고, 'a'(종류 무관)는 남은 자원 아무거나, 'w'(만능)는 만능으로만 채운다.
    for (var i = 0; i < mix.length; i++) {
      var ok = false, ch = mix[i];
      if (ch !== "e" && ch !== "m" && ch !== "p") continue;
      if (ch === "e") { if (e > 0) { e--; ok = true; } }
      else if (ch === "m") { if (m > 0) { m--; ok = true; } }
      else if (ch === "p") { if (p > 0) { p--; ok = true; } }
      if (!ok && w > 0) { w--; ok = true; }
      if (ok) filled++;
    }
    for (var j = 0; j < mix.length; j++) {
      var ch2 = mix[j];
      if (ch2 === "a") {
        if (e > 0) { e--; filled++; }
        else if (m > 0) { m--; filled++; }
        else if (p > 0) { p--; filled++; }
        else if (w > 0) { w--; filled++; }
      } else if (ch2 === "w" && w > 0) { w--; filled++; }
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
  // 구간48 A1 — 조직 지원 소진은 본체(50014) 동반·서로 다른 최대 3장까지만 유효하다.
  function payOrgValid(opts) {
    var uids = {};
    (opts || []).forEach(function (o) { if (o && o.source === "w91org") uids[o.uid] = true; });
    var n = Object.keys(uids).length;
    if (n === 0) return true;
    if (n > 3) return false;
    return (opts || []).some(function (o) {
      return o && o.source === "hand" && o.code === "50014";
    });
  }
  // 항목18 — 조직 지원 소진 후보는 본체(50014)를 먼저 골라야 고를 수 있고
  // 서로 다른 후보는 최대 3장까지다(엔진 W91OrgOptionSelectable과 동일).
  // 이미 고른 후보는 해제할 수 있게 항상 true다.
  function payOrgSelectable(opt, selectedOpts) {
    if (!opt || opt.source !== "w91org") return true;
    var sel = selectedOpts || [];
    if (sel.some(function (o) { return o && o.source === "w91org" && o.uid === opt.uid; })) return true;
    var body = sel.some(function (o) { return o && o.source === "hand" && o.code === "50014"; });
    if (!body) return false;
    var uids = {};
    sel.forEach(function (o) { if (o && o.source === "w91org") uids[o.uid] = true; });
    return Object.keys(uids).length < 3;
  }
  function paySatisfied(r, opts) { return payHave(r, opts) >= payNeed(r) && payOrgValid(opts); }
  // 결제 가능 여부(전 옵션 기준) — 조직 지원 후보가 4장 이상이면 전부를 고른
  // 상태는 무효라 paySatisfied(전부)로 보면 창이 안 열린다. 본체+후보 최대
  // 3장 조합 중 하나라도 요구를 채우면 가능하다고 본다.
  function payFeasible(r) {
    var all = r.options || [];
    var orgUids = [];
    all.forEach(function (o) {
      if (o && o.source === "w91org" && orgUids.indexOf(o.uid) < 0) orgUids.push(o.uid);
    });
    if (orgUids.length <= 3) return paySatisfied(r, all);
    var base = all.filter(function (o) { return !o || o.source !== "w91org"; });
    // 후보 조합(최대 3장) 전수 — 후보가 많아도 조합 수는 제한적이다.
    var combos = [[]];
    orgUids.forEach(function (uid) {
      var cur = combos.slice();
      cur.forEach(function (c) { if (c.length < 3) combos.push(c.concat([uid])); });
    });
    return combos.some(function (c) {
      var opts = base.concat(all.filter(function (o) {
        return o && o.source === "w91org" && c.indexOf(o.uid) >= 0;
      }));
      return paySatisfied(r, opts);
    });
  }
  function payOptionByIndex(i) {
    if (!payReq) return null;
    return (payReq.options || []).filter(function (o) { return o.i === i; })[0] || null;
  }
  function paySelectedOptions() {
    return paySelected().map(payOptionByIndex).filter(function (o) { return !!o; });
  }
  function mixText(mix) {
    var out = [];
    // 구간62 E6 — 'a'(종류 무관)·'w'(만능)도 그대로 표시한다(예전엔 육체로 표시됐다).
    for (var i = 0; i < mix.length; i++) out.push(mix[i] === "e" ? "에너지" : mix[i] === "m" ? "정신" : mix[i] === "p" ? "육체" : mix[i] === "a" ? "종류 무관" : "만능");
    return out.join(" + ");
  }
  function resName(t) {
    return t === "energy" ? "에너지" : t === "mental" ? "정신" : t === "physical" ? "육체" : t === "wild" ? "만능" : (t || "자원");
  }
  function srcName(s) {
    return s === "hand" ? "손패" : s === "webshooter" ? "웹슈터" : s === "scientist" ? "과학자" : s === "help" ? "대납" : (s || "손패");
  }
  function paySelected() {
    var pressed = {};
    $$("#payOpts .mcopt[aria-pressed='true']").forEach(function (b) { pressed[parseInt(b.dataset.i, 10)] = true; });
    return paySelOrder.filter(function (i) { return pressed[i]; });
  }
  function updatePayTotal() {
    if (!payReq) return;
    var opts = paySelectedOptions();
    var have = payHave(payReq, opts), need = payNeed(payReq);
    var okPay = have >= need && payOrgValid(opts);
    // 단일 종류 요구는 종류를 붙여 보여 준다(불굴의 의지: 육체 0 / 1).
    var kind = payReq.requireMix ? "" :
      payReq.requirePhysical ? "육체 " : payReq.requireEnergy ? "에너지 " : "";
    var label = kind + have + " / " + need;
    $("#payBadge").textContent = label;
    $("#payOk").disabled = !okPay;
    var cnt = $("#pbCnt"), ok = $("#pbOk");
    if (cnt) cnt.textContent = label;
    if (ok) ok.disabled = !okPay;
    // 항목18 — 본체를 고르기 전(또는 후보 3장을 다 고른 뒤)에는 소진 후보
    // 버튼을 비활성화해 합계·확정 가능 여부와 어긋나지 않게 한다.
    (payReq.options || []).forEach(function (o) {
      if (!o || o.source !== "w91org") return;
      var selectable = payOrgSelectable(o, opts);
      var b = document.querySelector('#payOpts .mcopt[data-i="' + o.i + '"]');
      if (b) b.disabled = !selectable;
      var eb = document.querySelector('#pbExtras .pb-extra[data-i="' + o.i + '"], #pbExtras .pb-orgcard[data-i="' + o.i + '"]');
      if (eb) eb.disabled = !selectable;
    });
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
    cardSnap();   // 멀리건 카드 클릭(2026-12-29)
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
  // bigcard 의 extra(부가 음모 등 — 코드·이름·종류만 실려 온다)를 단일 카드 창이 쓰는
  // 카드 모양으로 맞춘다. 종류(type)로 가로 음모 여부(isSchemeKind)를 판정한다.
  function revealExtraCard(e) {
    return { uid: "", code: e.code || "", name: e.name || "", sub: e.type || "", type: e.type || "",
             kind: "", icon: e.icon || "", color: e.color || "", text: "", stats: [] };
  }
  function showReveal(cards, caption, extra, boostId, boostInfo, hold) {
    // 부스트는 엔진이 탭 확인(boostAck)을 기다리며 멈춰 있다. 띄울 수 없는
    // 상황이면 즉시 확인을 보내 엔진이 영원히 기다리지 않게 한다.
    if (ST.gameOver) { if (boostId != null) API.boostAck(boostId); return; }
    // 탭 대기 id(boostId)는 부스트뿐 아니라 음모 완성 확인 창 등 모든
    // 확인 창이 쓴다 — id가 있다고 부스트로 보면 확인 창의 카드 본문이
    // 숨겨져 뭐가 발동하는지 알 수 없다(2026-12-19 렉킹 크루 음모 완성).
    // 실제 부스트는 브릿지가 boostKind를 실어 보낸다.
    var isBoost = !!(boostInfo && boostInfo.boostKind) || (caption || "").indexOf("부스트") >= 0;
    if (revealHold && $("#reveal").classList.contains("on")) {
      revealQueue.push({ cards: cards, caption: caption, extra: extra, boostId: boostId, boostInfo: boostInfo, hold: hold });
      return;
    }
    var stack = $("#revealStack");
    var list = (cards || []).filter(function (c) { return !!c; });
    var extras = (extra || []).filter(function (e) { return !!e; });
    if (!list.length && !extras.length) { if (boostId != null) API.boostAck(boostId); return; }
    // 2027-01-02 — 여러 장(단계 전환의 빌런+부가 음모, 다중 공개)은 한 창에 우겨 넣지 않는다.
    // 첫 장은 아래 단일 카드 창(.reveal-pc)으로 보여 주고, 나머지는 탭할 때마다
    // 기존 revealQueue 흐름으로 1장씩 이어서 보여 준다(빌런 → 탭 → 부가 음모 → 탭 → 닫힘).
    // 예전에는 .revealcard.full + .reveal .mini2(흰 카드 바탕·캡션 잘림)를 한 줄에 붙이고
    // 캐션을 화면 위 알약(#revealCap)으로 띄우는 바람에 포트레이트를 덮었다.
    if (list.length + extras.length > 1) {
      var seq = list.concat(extras.map(revealExtraCard));
      for (var qi = seq.length - 1; qi >= 1; qi--)
        revealQueue.unshift({ cards: [seq[qi]], caption: caption, extra: null, boostId: null, boostInfo: boostInfo, hold: hold });
      list = [seq[0]];
    } else if (!list.length) {
      list = [revealExtraCard(extras[0])];
    }
    revealHold = true;   // 모든 공개/확인 창은 탭할 때까지 유지 — 저절로 넘어가지 않는다
    revealBoostId = boostId != null ? boostId : null;
    if (list.length === 1) {
      var c = list[0];
      // 카드 확인(RevealTaken → t === "reveal") 창은 PC판처럼 카드 그림 + 캡션 + 짧은 이름만 보여 준다.
      // 아이콘만 세는 카드인데 카드 본문이 크게 뜨면 그 효과가 발동하는 것처럼 헷갈렸다(2026-12-30).
      // 큰 카드 공개(bigcard: 빌런 단계 전환·음모 진행)는 기존대로 본문을 보여 준다.
      var isRevealCheck = !!(boostInfo && boostInfo.t === "reveal");
      var isAtk = (caption || "").indexOf("공격") >= 0;
      var isSch = (caption || "").indexOf("암약") >= 0;
      var capCls = isAtk ? "atk" : isSch ? "sch" : "enc";
      $("#revealCap").textContent = "";
      // 2026-12-30 — 부스트는 한 장씩 순차 누적 공개: baseValue=직전 누적, totalIcons=이번 카드 몫.
      // 식은 "직전 누적 + 이번 부스트 = 새 누적"(3+0=3 → 3+1=4 → 4+2=6).
      var boostMath = "";
      if (isBoost && boostInfo && boostInfo.baseValue != null && boostInfo.totalIcons != null) {
        var bAtk = boostInfo.boostKind ? boostInfo.boostKind === "attack" : isAtk;
        var bTotal = num(boostInfo.baseValue) + num(boostInfo.totalIcons);
        // 방어 창과 같은 형식 — "공격 2 + 0 = 2" / "암약 2 + 1 = 3", 흰색에 결과값만 빨강.
        boostMath = '<div class="rv-boostmath">' +
          (bAtk ? "공격 " : "암약 ") + num(boostInfo.baseValue) +
          " + " + num(boostInfo.totalIcons) + " = " +
          '<span class="math-result">' + bTotal + "</span></div>";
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
            (c.sub && c.sub !== c.type ? '<div class="rv-sub">' + esc(c.sub) + '</div>' : '') +
            (c.stats && c.stats.length ? '<div class="rv-stats">' + c.stats.map(function (st) {
              var bm = String(st).match(/^(\d+)\s*아이콘$/);
              return bm ? '<span class="boost-plus">+' + bm[1] + "</span>" : esc(cleanBoostText(st));
            }).join(" · ") + '</div>' : '') +
            boostMath +
            (starText ? '<div class="rv-star-head">★ 부스트</div><div class="rv-text">' + richText(starText) + '</div>' : '') +
            (!isBoost && !isRevealCheck && c.text ? '<div class="rv-text">' + richTextForm(c.text) + '</div>' : '') +
          '</div>' +
        '</div>';
    }
    openSheet("#reveal");
    // 부스트 공개 창은 엔진이 Reveal 효과음을 보내지 않는다(PC판 ShowBoost/ShowBoosts 는 직접 울림) —
    // 모바일도 부스트 창이 실제로 뜰 때 조우 카드 소리를 한 번 낸다(2026-12-29).
    if (isBoost && window.MCSound) MCSound.play("Reveal");
    clearTimeout(revealTimer);
    // 공개/확인 창은 자동으로 넘어가지 않는다 — 화면을 탭하면 그때 엔진이 다음
    // 단계로 진행한다(boostAck). 게임이 끝나도 종료 화면은 탭한 뒤에야 뜬다.
  }
  $("#reveal").addEventListener("click", function (e) {
    // 확인 창 탭이 보드 빈 공간 탭으로 새면 안 된다 — 여기서 미뤄 둔
    // 대상 선택/결제를 여는 즉시 같은 클릭이 문서 핸들러까지 올라가
    // 취소로 처리됐다(케이트 비숍: 버린 카드 확인 탭 → 피해 대상 취소).
    e.stopPropagation();
    clearTimeout(revealTimer);
    var ackId = revealBoostId;
    revealBoostId = null;
    if (revealQueue.length) {
      var next = revealQueue.shift();
      revealHold = false;
      showReveal(next.cards, next.caption, next.extra, next.boostId, next.boostInfo, next.hold);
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
    if (wasHold && heldPay) {
      var hpay2 = heldPay;
      heldPay = null;
      applyPay(hpay2);
    }
  });

  // ── 연출 ──────────────────────────────────────────────────────────────────
  // 엔진이 연출 인자(text)에 싣는 카드 코드인가 — 카드 코드는 영문·숫자뿐이다
  // ("drone", "01121" …). 사람이 읽는 문구(한글)와 구분한다(2027-01-02 Defeat 코드 노출 수정).
  function isCardCodeText(text) {
    var s = String(text || "").trim();
    return !!s && /^[A-Za-z0-9_\-./]+$/.test(s);
  }
  function playAnim(m) {
    var kind = m.kind || "";
    if (kind === "Transform") { banner(m.text || "", ""); setTimeout(hideBanner, 450); return; }
    if (kind === "Banner" || kind === "BigBanner" || kind === "PhaseChange") {
      if (/꽈광|꽝!|쾅!/.test(m.text || "")) { impactFx(null, 8, true); return; }
      banner(m.text || kind, "");
      return;
    }
    if (kind === "PlayerShuffle" || kind === "EncounterShuffle") {
      showShuffleFx(kind === "EncounterShuffle");
      return;
    }
    if (kind === "Defeat") {
      // 격파 — 엔진은 text 에 격파된 카드의 코드(Def.Code: "drone", "01121" 등)를 싣는다
      // (PC판 부서짐 연출이 카드 그림을 고르는 용도 — 엔진 Defeat 호출부 6곳 모두 카드 코드).
      // 그대로 flash 에 넘기면 노란 글씨로 카드 코드가 노출된다(2027-01-02 제보).
      // 카드 코드가 아닌 실제 표시 문구일 때만 글자를 띄운다.
      flash(m.target, isCardCodeText(m.text) ? "" : (m.text || ""), { plain: true });
      return;
    }
    if (kind === "Damage" || kind === "ToughBreak" || kind === "Status") {
      // 피해(Damage)만 빨간 별모양 배지로. 강인함(ToughBreak)·상태 문구는 기존 글자 팝업 그대로.
      flash(m.target, m.text, kind !== "Damage" ? { plain: true } : null);
      // 기절/혼란으로 활성화가 취소되면 화면 가운데에도 크게 띄운다(2026-12-18).
      if (kind === "Status" && /^(기절|혼란)!$/.test(m.text || "")) {
        banner(m.text, "");
      }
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
    // Flash — 위협·카운터 증감이면 엔진이 "+N"/"-N" 숫자를 실어 보낸다(푸른 별모양 배지). 숫자가 없으면 밝아짐만.
    if (kind === "Flash") { flash(m.target, m.text || ""); return; }
    // Charge — 적 활성화 예고: 카드가 살짝 떠올랐다 번쩍하며 제자리로(PC Charge 연출의 모바일판).
    if (kind === "Charge") { actorPulse(m.target); return; }
  }
  // 피해량 표기: 큰 피해는 "!8"처럼 온다. "!"는 텍스트로 보여 주지 않고
  // 강한 파티클·섬광·흔들림으로만 표현한다.
  function animAmount(text) {
    var n = parseInt(String(text || "").replace(/[^0-9-]/g, ""), 10);
    return isFinite(n) ? Math.abs(n) : 0;
  }
  // ── 하스스톤식 타격감 (2026-12-26) ────────────────────────────────────────
  // 피해량 5단계 — PC판 DamageTier 와 같은 기준(1:1~2, 2:3~4, 3:5~7, 4:8~11, 5:12+).
  function damageTier(amount) {
    var n = num(amount);
    if (n >= 12) return 5;
    if (n >= 8) return 4;
    if (n >= 5) return 3;
    if (n >= 3) return 2;
    return 1;
  }
  var HS_SHAKE_BY_TIER = [0, 3, 6, 10, 15, 21];   // 단계별 카메라 셰이크 최대 진폭(px)
  var lastImpactAt = {};   // uid -> 시각. 돌진 타격 직후 오는 Damage 가 이중 폭발하지 않게.
  var strikeDue = {};      // uid -> { at: 돌진이 닿는 시각(ms) }. 그 전에 오는 Damage 는 닿는 순간으로 미룬다.

  // 방향성 카메라 셰이크 — 공격 벡터(attacker→target) 방향으로 쿵 밀었다가 수직으로 떨며 잦아든다.
  function screenShake(amount, big, dirX, dirY) {
    var board = $(".board");
    if (!board || !board.animate) return;
    var tier = damageTier(amount);
    var amp = HS_SHAKE_BY_TIER[tier] || 3;
    if (big && tier < 3) amp += 3;
    var dx = num(dirX), dy = num(dirY);
    var len = Math.sqrt(dx * dx + dy * dy);
    if (!(len > 0.001)) { dx = 0; dy = 1; len = 1; }
    dx /= len; dy /= len;
    var px = -dy, py = dx;   // 공격 벡터의 수직 성분
    var dur = 190 + tier * 42;
    var f = function (a, p) {
      return "translate(" + (dx * a + px * p).toFixed(1) + "px," + (dy * a + py * p).toFixed(1) + "px)";
    };
    board.animate([
      { transform: "translate(0,0)" },
      { transform: f(amp, 0), offset: 0.14 },
      { transform: f(-amp * 0.52, amp * 0.34), offset: 0.32 },
      { transform: f(amp * 0.32, -amp * 0.26), offset: 0.52 },
      { transform: f(-amp * 0.14, amp * 0.1), offset: 0.74 },
      { transform: "translate(0,0)" }
    ], { duration: dur, easing: "ease-out" });
  }

  // 충격파 링 하나 — 중심 (cx,cy)에서 r0 → r1 로 퍼지며 테두리가 가늘어지고 사라진다.
  // 하얀/모래 먼지 원은 내지 않는다(붉은 블룸 · 하늘색 충격파 전용).
  function hsRing(cx, cy, r0, r1, dur, color, fill, lineW) {
    try {
      var el = document.createElement("div");
      el.className = "hs-ring";
      el.style.left = cx + "px";
      el.style.top = cy + "px";
      el.style.width = (r0 * 2) + "px";
      el.style.height = (r0 * 2) + "px";
      el.style.borderColor = color;
      el.style.borderWidth = Math.max(2, lineW) + "px";
      if (fill) el.style.background = "radial-gradient(circle," + fill + " 0%," + fill + " 54%,rgba(0,0,0,0) 78%)";
      document.body.appendChild(el);
      if (el.animate) {
        var a = el.animate([
          { width: (r0 * 2) + "px", height: (r0 * 2) + "px", borderWidth: Math.max(2, lineW) + "px", opacity: 1, offset: 0 },
          { opacity: 0.85, offset: 0.45 },
          { width: (r1 * 2) + "px", height: (r1 * 2) + "px", borderWidth: "1px", opacity: 0, offset: 1 }
        ], { duration: dur, easing: "cubic-bezier(0.2,0.75,0.35,1)", fill: "forwards" });
        a.onfinish = function () { if (el.parentNode) el.parentNode.removeChild(el); };
      }
      setTimeout(function () { if (el.parentNode) el.parentNode.removeChild(el); }, dur + 90);
    } catch (e) {}
  }

  // 대상 흰 섬광 — 맞은 카드 자리에 흰 오버레이가 번쩍했다 사라진다.
  function hsWhiteFlash(el) {
    try {
      var r = el.getBoundingClientRect();
      if (!r.width) return;
      var f = document.createElement("div");
      f.className = "hs-hitflash";
      f.style.left = r.left + "px";
      f.style.top = r.top + "px";
      f.style.width = r.width + "px";
      f.style.height = r.height + "px";
      document.body.appendChild(f);
      if (f.animate) f.animate([
        { opacity: 0.95, offset: 0 },
        { opacity: 0.5, offset: 0.45 },
        { opacity: 0, offset: 1 }
      ], { duration: 150, easing: "ease-out" });
      setTimeout(function () { if (f.parentNode) f.parentNode.removeChild(f); }, 190);
    } catch (e) {}
  }

  // 피격 밀림 — 타격 벡터 방향으로 확 밀렸다가 탄성으로 돌아온다.
  // translate/scale 개별 속성이라 카드 고유 transform(소진 회전 등)을 건드리지 않는다.
  function hsKnockback(el, dx, dy, tier) {
    try {
      if (!el.animate) return;
      if (window.CSS && CSS.supports && !CSS.supports("translate", "1px 1px")) return;
      var p = 10 + tier * 3;
      el.animate([
        { translate: "0px 0px", scale: "1" },
        { translate: (dx * p).toFixed(1) + "px " + (dy * p).toFixed(1) + "px", scale: "0.94 1.06", offset: 0.25 },
        { translate: (-dx * p * 0.36).toFixed(1) + "px " + (-dy * p * 0.36).toFixed(1) + "px", scale: "1.02", offset: 0.65 },
        { translate: "0px 0px", scale: "1" }
      ], { duration: 240, easing: "ease-out" });
    } catch (e) {}
  }

  // 뾰족한 스파크·파편 — 둥근 먼지 원 대신 각진 별·파편 조각이 튀어 오른다.
  function hsSparks(cx, cy, dmg, tier, scale) {
    var strong = tier >= 4;
    var count = Math.round((strong ? 30 : 16) * Math.min(1.4, scale));
    if (tier >= 5) count = Math.round(36 * Math.min(1.4, scale));
    for (var i = 0; i < count; i++) {
      try {
        var ang = Math.random() * Math.PI * 2;
        var spd = (170 + Math.random() * 320) * scale;
        var shard = strong && (i % 2 === 0);
        var size = shard ? (8 + Math.random() * 8) : (5 + Math.random() * 6);
        var s = document.createElement("span");
        s.className = "hs-spark" + (shard ? " shard" : "");
        s.style.width = size + "px";
        s.style.height = size + "px";
        s.style.left = cx + "px";
        s.style.top = cy + "px";
        s.style.background = shard
          ? (i % 4 === 0 ? "#f7d26a" : "#4a6e82")
          : (i % 2 === 0 ? "#fff5be" : "#ff6b2b");
        document.body.appendChild(s);
        var vx = Math.cos(ang) * spd * 0.42;
        var vy = Math.sin(ang) * spd * 0.42 - 12;
        var dur = 320 + Math.random() * 300;
        var rot = Math.random() * 360;
        var vrot = (Math.random() - 0.5) * 560;
        if (s.animate) {
          s.animate([
            { transform: "translate(-50%,-50%) rotate(" + rot.toFixed(0) + "deg) scale(1)", opacity: 1, offset: 0 },
            { transform: "translate(calc(-50% + " + (vx * 0.62).toFixed(1) + "px),calc(-50% + " + (vy * 0.62).toFixed(1) + "px)) rotate(" + (rot + vrot * 0.6).toFixed(0) + "deg) scale(.85)", opacity: 0.95, offset: 0.55 },
            { transform: "translate(calc(-50% + " + vx.toFixed(1) + "px),calc(-50% + " + (vy + 46).toFixed(1) + "px)) rotate(" + (rot + vrot).toFixed(0) + "deg) scale(.35)", opacity: 0, offset: 1 }
          ], { duration: dur, easing: "cubic-bezier(.15,.75,.35,1)" });
        }
        (function (node) {
          setTimeout(function () { if (node.parentNode) node.parentNode.removeChild(node); }, dur + 80);
        })(s);
      } catch (e) {}
    }
  }

  // 별모양 배지(-N / +N) — 하스스톤 프로토타입 그대로.
  // 빨간 별(피해): 바깥 별 #c91812 / 테두리 #450503, 안쪽 별 #ff4938, 흰 숫자 + #1e0b02 외곽선.
  // 파란 별(위협·카운터 감소/증가, 2026-12-26 2차): 바깥 별 #125dc9 / 테두리 #061c45, 안쪽 별 #49a4ff,
  //   흰 숫자 + #08142b 외곽선(.dmg-burst.threat .dmg-num).
  var HS_BURST_SVG =
    '<svg viewBox="0 0 120 120" aria-hidden="true">' +
      '<polygon points="60,4 72,33 102,16 86,45 117,56 88,69 108,97 75,85 68,116 54,87 26,108 38,76 6,70 33,52 14,24 47,36" fill="#c91812" stroke="#450503" stroke-width="5.5" stroke-linejoin="round"/>' +
      '<polygon points="60,14 69,37 92,24 80,47 104,56 82,66 96,87 72,78 66,102 55,79 34,94 43,70 19,66 40,51 25,31 50,41" fill="#ff4938"/>' +
    '</svg>';
  var HS_BURST_BLUE_SVG =
    '<svg viewBox="0 0 120 120" aria-hidden="true">' +
      '<polygon points="60,4 72,33 102,16 86,45 117,56 88,69 108,97 75,85 68,116 54,87 26,108 38,76 6,70 33,52 14,24 47,36" fill="#125dc9" stroke="#061c45" stroke-width="5.5" stroke-linejoin="round"/>' +
      '<polygon points="60,14 69,37 92,24 80,47 104,56 82,66 96,87 72,78 66,102 55,79 34,94 43,70 19,66 40,51 25,31 50,41" fill="#49a4ff"/>' +
    '</svg>';
  // 별 크기 곡선 (2026-12-26 2차) — -1 이 기존(0.89)의 50%(0.45), 숫자가 1 커질 때마다 0.07씩 커지고
  // 16+ 는 1.48 상한. 1:0.45 · 2:0.52 · 3:0.59 · 4:0.66 · 5:0.73 · 6:0.80 · 8:0.94 · 10:1.08 · 12:1.22 · 15:1.43 · 16+:1.48
  // 숫자·외곽선·별 모두 한 요소에 그려 두고 transform:scale 로 함께 비례한다.
  function burstScale(amount) {
    var n = Math.max(1, Math.round(num(amount)));
    return Math.min(1.48, 0.45 + (n - 1) * 0.07);
  }
  // threat=true 면 푸른 별(위협·카운터·환경 카운터), sign 은 "-"(감소·피해) 또는 "+"(증가).
  function showDamageBurst(uid, amount, threat, sign) {
    try {
      var n = Math.round(num(amount));
      if (!(n > 0)) return;
      var el = uid ? document.querySelector('[data-uid="' + String(uid).replace(/"/g, '\\"') + '"]') : null;
      var cx = window.innerWidth / 2, cy = window.innerHeight / 2;
      if (el) {
        var r = el.getBoundingClientRect();
        if (r.width) { cx = r.left + r.width / 2; cy = r.top + r.height / 2; }
      }
      cx += (Math.random() - 0.5) * 18;
      cy -= 8;
      var scale = burstScale(n);
      var base = 118;
      var burst = document.createElement("div");
      burst.className = "dmg-burst" + (threat ? " threat" : "");
      burst.style.left = cx + "px";
      burst.style.top = cy + "px";
      burst.style.width = base + "px";
      burst.style.height = base + "px";
      burst.style.marginLeft = (-base / 2) + "px";
      burst.style.marginTop = (-base / 2) + "px";
      burst.innerHTML = (threat ? HS_BURST_BLUE_SVG : HS_BURST_SVG) +
        '<div class="dmg-num">' + (sign || "-") + n + '</div>';
      document.body.appendChild(burst);
      if (burst.animate) {
        var a = burst.animate([
          { transform: "scale(0.18) rotate(-14deg)", opacity: 1, offset: 0 },
          { transform: "scale(" + (1.26 * scale).toFixed(3) + ") rotate(6deg)", opacity: 1, offset: 0.2 },
          { transform: "scale(" + (0.96 * scale).toFixed(3) + ") rotate(-2deg)", opacity: 1, offset: 0.36 },
          { transform: "scale(" + (1.04 * scale).toFixed(3) + ") rotate(0deg)", opacity: 1, offset: 0.68 },
          { transform: "scale(" + (0.75 * scale).toFixed(3) + ") translateY(-18px) rotate(4deg)", opacity: 0, offset: 1 }
        ], { duration: 760, easing: "ease-out", fill: "forwards" });
        a.onfinish = function () { if (burst.parentNode) burst.parentNode.removeChild(burst); };
      }
      setTimeout(function () { if (burst.parentNode) burst.parentNode.removeChild(burst); }, 880);
    } catch (e) {}
  }

  // 충격 폭발 — 붉은 블룸(바깥) + 하늘색/흰 충격파(안쪽) + 뾰족한 스파크·파편 + 대상 흰 섬광·밀림
  // + 방향성 카메라 셰이크. 하얀 먼지 원은 없다. 실패해도 게임 진행에는 영향이 없다.
  function impactFx(targetUid, amount, big, dirX, dirY) {
    try {
      var el = targetUid
        ? document.querySelector('[data-uid="' + String(targetUid).replace(/"/g, '\\"') + '"]')
        : null;
      var cx = window.innerWidth / 2, cy = window.innerHeight / 2;
      if (el) {
        var r = el.getBoundingClientRect();
        if (r.width) { cx = r.left + r.width / 2; cy = r.top + r.height / 2; }
      }
      var n = num(amount);
      var tier = damageTier(n);
      var scale = Math.min(1.65, 0.72 + n * 0.07);
      var dx = num(dirX), dy = num(dirY);
      if (!dx && !dy) { dx = 0; dy = 1; }
      var dlen = Math.sqrt(dx * dx + dy * dy) || 1;
      dx /= dlen; dy /= dlen;

      // 1) 붉은 블룸(바깥) + 하늘색/흰 충격파(안쪽)
      hsRing(cx, cy, 14, 92 * scale, 280, "rgba(255,58,36,0.9)", "rgba(255,36,20,0.5)", 16 * scale);
      hsRing(cx, cy, 8, 68 * scale, 220, "rgba(220,245,255,0.95)", "rgba(180,232,255,0.45)", 8 * scale);
      // 2) 뾰족한 스파크·파편 (하얀 먼지 원 없음)
      hsSparks(cx, cy, n, tier, scale);
      // 3) 대상 흰 섬광 + 방향성 피격 밀림
      if (el) {
        hsWhiteFlash(el);
        hsKnockback(el, dx, dy, tier);
      }
      // 4) 방향성 카메라 셰이크 (피해 등급 비례)
      screenShake(n, big || tier >= 3, dx, dy);
      if (targetUid) lastImpactAt[targetUid] = Date.now();
    } catch (e) { /* 연출 실패는 무시 */ }
  }
  // 타격 연출 중인 공격자 원본 숨기기. 복제본만 날아가고 원본이 제자리에
  // 남아 있으면 카드가 두 장으로 보인다(2026-12-18). 스냅샷이 오면 원본
  // DOM이 새로 그려지므로, renderAll 끝에서 이걸 다시 불러 계속 숨긴다.
  // 복제본은 body에 붙어 .board 밖이라 여기서 같이 숨겨지지 않는다.
  function applyStrikeHidden() {
    for (var uid in strikeHidden) {
      if (!strikeHidden[uid]) continue;
      $$('.board [data-uid="' + String(uid).replace(/"/g, '\\"') + '"]').forEach(function (el) {
        el.classList.add("strike-src-hidden");
      });
    }
  }
  // 원본 DOM은 스냅샷 갱신으로 다시 그려지므로, 복제본을 body에 띄워 움직인다.
  // 하스스톤 5단계 돌진: ① 예비동작(뒤로 당김·들어올림·확대·기울기) → ② 곡선 가속 돌진 →
  // ③ 타격 순간 충격 폭발 + 히트스톱(피해량 비례) → ④ 반동·탄성 복귀.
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
      if (!atkEl || !tgtEl || atkEl === tgtEl) { impactFx(targetUid, amount, num(amount) >= 5); return; }
      var a = atkEl.getBoundingClientRect(), t = tgtEl.getBoundingClientRect();
      if (!a.width || !t.width) return;
      var clone = atkEl.cloneNode(true);
      clone.removeAttribute("id");
      clone.removeAttribute("data-uid");   // 연출 중 다른 효과가 복제본을 원본으로 찾지 않게
      clone.classList.remove("strike-src-hidden");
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
      // 복제본이 뜬 뒤 원본을 숨긴다 — 날아가는 동안 제자리에 카드가 남지 않게.
      if (attackerUid) strikeHidden[attackerUid] = (strikeHidden[attackerUid] || 0) + 1;
      atkEl.classList.add("strike-src-hidden");
      applyStrikeHidden();

      var dx = (t.left + t.width / 2) - (a.left + a.width / 2);
      var dy = (t.top + t.height / 2) - (a.top + a.height / 2);
      var dist = Math.sqrt(dx * dx + dy * dy) || 1;
      var nx = dx / dist, ny = dy / dist;
      var dmg = num(amount);
      var tier = damageTier(dmg);
      var hitK = Math.max(0.55, Math.min(0.94, (dist - 46) / dist));
      var hitX = dx * hitK, hitY = dy * hitK;
      var tiltDeg = Math.max(-14, Math.min(14, nx * 17));   // 돌진 속도 A(살짝 묵직): ±28°→±14°
      var curveSign = dx < -10 ? 1 : (dx > 10 ? -1 : 0.6);
      var arcX = hitX * 0.42 + (-ny) * 16 * curveSign;      // 휘어짐 34/20 → 16/10
      var arcY = hitY * 0.42 + (nx) * 10 * curveSign;
      var liftMs = 190, lungeMs = 155, backMs = 360;        // 125/92/280 → 190/155/360
      var hitstopMs = Math.min(78, 26 + dmg * 4.1);   // 가벼운 타격 ~30ms, 12+ ~75ms
      var LIFT = [0, 1.10, 1.16, 1.22, 1.26, 1.30];
      var HIT = [0, 1.06, 1.11, 1.17, 1.22, 1.26];
      var liftScale = LIFT[tier], hitScale = HIT[tier];
      var lk = 0.8 + tier * 0.07;   // 1~2단계는 뒤로 덜 당긴다
      var pull = 22, liftY = 16;    // 당김 30→22, 들어올림 20→16
      var lx1 = -nx * (pull * 0.85) * lk, ly1 = -ny * (pull * 0.85) * lk - liftY * 0.85;
      var lx2 = -nx * pull * lk, ly2 = -ny * pull * lk - liftY;
      var token = { at: Date.now() + liftMs + lungeMs };
      strikeDue[targetUid] = token;
      var finished = false, timers = [];
      var done = function () {
        if (finished) return;
        finished = true;
        for (var ti = 0; ti < timers.length; ti++) clearTimeout(timers[ti]);
        if (strikeDue[targetUid] === token) delete strikeDue[targetUid];
        if (clone.parentNode) clone.parentNode.removeChild(clone);
        if (attackerUid && strikeHidden[attackerUid]) {
          strikeHidden[attackerUid]--;
          if (!strikeHidden[attackerUid]) {
            delete strikeHidden[attackerUid];
            $$('.board [data-uid="' + String(attackerUid).replace(/"/g, '\\"') + '"]').forEach(function (el) {
              el.classList.remove("strike-src-hidden");
            });
          }
        }
        atkEl.classList.remove("strike-src-hidden");
      };
      var hitTransform = "translate3d(" + hitX.toFixed(1) + "px," + hitY.toFixed(1) + "px,0) scale(" + hitScale.toFixed(3) + "," + (hitScale * 0.91).toFixed(3) + ") rotate(" + tiltDeg.toFixed(1) + "deg)";
      var impact = function () {
        if (strikeDue[targetUid] === token) delete strikeDue[targetUid];
        impactFx(targetUid, amount, tier >= 3, nx, ny);
      };
      if (clone.animate) {
        // ① 예비동작 — 뒤로 살짝 당기며 들어올림·확대·기울기
        var liftAnim = clone.animate([
          { transform: "translate3d(0,0,0) scale(1) rotate(0deg)", offset: 0 },
          { transform: "translate3d(" + lx1.toFixed(1) + "px," + ly1.toFixed(1) + "px,0) scale(" + (liftScale * 0.97).toFixed(3) + ") rotate(" + (-tiltDeg * 0.5).toFixed(1) + "deg)", offset: 0.65 },
          { transform: "translate3d(" + lx2.toFixed(1) + "px," + ly2.toFixed(1) + "px,0) scale(" + liftScale.toFixed(3) + ") rotate(" + (-tiltDeg * 0.65).toFixed(1) + "deg)", offset: 1 }
        ], { duration: liftMs, easing: "cubic-bezier(0.22,0.85,0.35,1)", fill: "forwards" });
        liftAnim.onfinish = function () {
          if (finished) return;
          // ② 곡선 가속 돌진 — 중간 지점이 공격 벡터의 수직으로 살짝 휘어 돈다
          var lungeAnim = clone.animate([
            { transform: "translate3d(" + lx2.toFixed(1) + "px," + ly2.toFixed(1) + "px,0) scale(" + liftScale.toFixed(3) + ") rotate(" + (-tiltDeg * 0.65).toFixed(1) + "deg)", offset: 0 },
            { transform: "translate3d(" + arcX.toFixed(1) + "px," + arcY.toFixed(1) + "px,0) scale(" + (liftScale * 0.98).toFixed(3) + ") rotate(" + (tiltDeg * 0.9).toFixed(1) + "deg)", offset: 0.5 },
            { transform: hitTransform, offset: 1 }
          ], { duration: lungeMs, easing: "cubic-bezier(0.62,0.05,0.92,0.32)", fill: "forwards" });
          lungeAnim.onfinish = function () {
            if (finished) return;
            impact();
            // ③ 히트스톱 — 타격 순간 미세 정지(무게감의 핵심) 뒤 ④ 반동·탄성 복귀
            timers.push(setTimeout(function () {
              if (finished) return;
              var retAnim = clone.animate([
                { transform: hitTransform, offset: 0 },
                { transform: "translate3d(" + (hitX * 0.65 - nx * 24).toFixed(1) + "px," + (hitY * 0.65 - ny * 24).toFixed(1) + "px,0) scale(" + (hitScale * 0.93).toFixed(3) + ") rotate(" + (-tiltDeg * 0.3).toFixed(1) + "deg)", offset: 0.3 },
                { transform: "translate3d(" + (-nx * 6).toFixed(1) + "px," + (-ny * 6).toFixed(1) + "px,0) scale(" + (hitScale * 0.76).toFixed(3) + ") rotate(" + (tiltDeg * 0.12).toFixed(1) + "deg)", offset: 0.72 },
                { transform: "translate3d(0,0,0) scale(1) rotate(0deg)", offset: 1 }
              ], { duration: backMs, easing: "cubic-bezier(0.22,0.9,0.35,1.06)", fill: "forwards" });
              retAnim.onfinish = function () { done(); };
            }, hitstopMs));
          };
        };
      } else {
        timers.push(setTimeout(impact, liftMs + lungeMs));
      }
      timers.push(setTimeout(done, liftMs + lungeMs + hitstopMs + backMs + 240));
    } catch (e) { /* 연출 실패는 무시 */ }
  }
  function showShuffleFx(isEncounter) {
    var board = $("#board") || document.body;
    var old = document.getElementById("shuffleFx");
    if (old && old.parentNode) old.parentNode.removeChild(old);
    var fx = document.createElement("div");
    fx.id = "shuffleFx";
    fx.className = "shuffle-fx";
    // 정리1D — 뒷면 2종도 card_image_sources 캐시 코드(back_player/back_encounter)로 받는다.
    // 아직 캐시에 없으면 onerror로 깨진 이미지 자리 없이 폴백만 남긴다.
    var src = cardSrc(isEncounter ? "back_encounter" : "back_player");
    fx.innerHTML =
      '<img class="shuffle-card left" src="' + src + '" alt="셔플" onerror="this.remove()">' +
      '<img class="shuffle-card right" src="' + src + '" alt="셔플" onerror="this.remove()">';
    board.appendChild(fx);
    setTimeout(function () { if (fx.parentNode) fx.parentNode.removeChild(fx); }, 580);
  }

  // 드로우 연출 — PC판 SlideIn 그대로: 오른쪽 화면 밖에서 한 장씩 55ms
  // 간격으로 날아와 손패 자리에 앉는다(360ms, 축소 0.82→1, 페이드인).
  // 손패가 내려가 있으면 아래 띠(42u)만 보여 띠째 날리면 카드가 안 보이므로,
  // 올라온 손패 크기(99×107) 복제본을 날리고 원본은 도착할 때까지 숨긴다
  // (타격 연출과 같은 복제 방식 — 스냅샷 재렌더에도 원본 DOM이 새로 생겨
  // applyStrikeHidden이 계속 숨긴다). 실패해도 게임 진행에는 영향이 없다.
  function playDrawFx(cards) {
    try {
      var boardEl = document.querySelector(".board");
      var bw = boardEl ? boardEl.getBoundingClientRect().width : window.innerWidth;
      var u = bw / 852;
      var rowSel = handUp ? "#fanRow" : "#peekFan";
      cards.forEach(function (c, i) {
        if (!c || !c.uid) return;
        var el = document.querySelector(rowSel + ' [data-uid="' + String(c.uid).replace(/"/g, '\\"') + '"]');
        if (!el) return;
        var r = el.getBoundingClientRect();
        if (!r.width) return;
        var w = handUp ? r.width : 99 * u;
        var h = handUp ? r.height : 107 * u;
        var left = handUp ? r.left : r.left + (r.width - w) / 2;
        var top = r.top;
        var clone = document.createElement("div");
        clone.className = "hcard draw-clone";
        clone.style.setProperty("--u", u + "px");   // body에 붙으면 --u가 없어 내부 크기가 무효가 된다
        clone.style.left = left + "px";
        clone.style.top = top + "px";
        clone.style.width = w + "px";
        clone.style.height = h + "px";
        clone.innerHTML = art(c, { cls: "art", name: false, crop: "hand" });
        document.body.appendChild(clone);
        // 복제본이 뜬 뒤 원본을 숨긴다 — 도착 전에 제자리에 카드가 보이지 않게.
        strikeHidden[c.uid] = (strikeHidden[c.uid] || 0) + 1;
        applyStrikeHidden();
        var fromX = window.innerWidth - left + 16;   // 오른쪽 화면 밖에서 출발
        var finished = false;
        var done = function () {
          if (finished) return;
          finished = true;
          if (clone.parentNode) clone.parentNode.removeChild(clone);
          if (strikeHidden[c.uid]) {
            strikeHidden[c.uid]--;
            if (!strikeHidden[c.uid]) {
              delete strikeHidden[c.uid];
              $$('.board [data-uid="' + String(c.uid).replace(/"/g, '\\"') + '"]').forEach(function (n) {
                n.classList.remove("strike-src-hidden");
              });
            }
          }
        };
        if (clone.animate) {
          var anim = clone.animate([
            { transform: "translateX(" + fromX + "px) scale(.82)", opacity: 0, offset: 0 },
            { opacity: 1, offset: 0.61 },
            { transform: "translateX(0) scale(1)", opacity: 1, offset: 1 }
          ], { duration: 360, delay: i * 55, easing: "cubic-bezier(.2,.7,.25,1)", fill: "backwards" });
          anim.onfinish = done;
          anim.oncancel = done;
        }
        setTimeout(done, i * 55 + 560);
      });
    } catch (e) { /* 연출 실패는 무시 */ }
  }

  function flash(uid, text, opts) {
    var raw = String(text || "");
    if (/꽈광|꽝!|쾅!/.test(raw)) { impactFx(uid, 8, true); return; }
    // 위협·카운터 증감(+N / -N, 2026-12-26 2차) — 파란 별모양 배지. 피해가 아니므로
    // 붉은 충격파·카메라 셰이크는 내지 않는다(PC 처럼 카드도 잠깐 밝아지게만 한다).
    if (!(opts && opts.plain) && /^[+-]\d+$/.test(raw)) {
      var tn = parseInt(raw.slice(1), 10) || 0;
      if (tn > 0) {
        var tel = uid ? document.querySelector('[data-uid="' + String(uid).replace(/"/g, '\\"') + '"]') : null;
        if (tel) {
          tel.style.transition = "filter .12s";
          tel.style.filter = "brightness(1.5)";
          setTimeout(function () { tel.style.filter = ""; }, 180);
        }
        showDamageBurst(uid, tn, true, raw.charAt(0));
      }
      return;
    }
    var heavy = raw.charAt(0) === "!";
    var amount = animAmount(raw);
    var label = raw.replace(/^!/, "");
    var plain = !!(opts && opts.plain);   // 강인함·상태 문구 — 별모양 배지를 쓰지 않는다
    // 돌진 타격이 아직 닿기 전에 오는 Damage 는, 돌진이 닿는 순간에 맞춰 띄운다.
    var due = uid ? strikeDue[uid] : null;
    var dueAt = due ? due.at : 0;
    var now0 = Date.now();
    if (dueAt && now0 < dueAt - 6) {
      setTimeout(function () { flash(uid, text, opts); }, dueAt - now0);
      return;
    }
    // 바로 직전에 돌진 타격(impactFx)이 터졌으면 폭발을 두 번 내지 않는다(숫자·섬광은 이대로).
    var skipBurst = !!(dueAt && Date.now() <= dueAt + 140) ||
                    !!(uid && lastImpactAt[uid] && Date.now() - lastImpactAt[uid] < 420);
    var isNum = !plain && amount >= 0 && /^!?\d+$/.test(raw);   // 순수 피해 숫자만 빨간 별모양 배지로
    var el = uid ? document.querySelector('[data-uid="' + String(uid).replace(/"/g, '\\"') + '"]') : null;
    if (!el) {
      if (amount > 0) {
        if (!skipBurst) impactFx(uid, amount, heavy || amount >= 5);
        if (isNum) showDamageBurst(uid, amount);
      }
      else if (label) toast(label);
      return;
    }
    el.style.transition = "filter .12s";
    el.style.filter = "brightness(" + (heavy || amount >= 5 ? "2.4" : "1.8") + ")";
    setTimeout(function () { el.style.filter = ""; }, heavy || amount >= 5 ? 240 : 160);
    if (amount > 0 && !skipBurst) impactFx(uid, amount, heavy || amount >= 5);
    if (isNum) showDamageBurst(uid, amount);
    else if (label) {
      var t = document.createElement("span");
      t.className = "dmg" + (heavy || amount >= 5 ? " big" : "");
      t.textContent = label;
      el.appendChild(t);
      setTimeout(function () { if (t.parentNode) t.parentNode.removeChild(t); }, 700);
    }
  }

  // 적 활성화 예고(Charge) — 카드가 살짝 떠올랐다 번쩍하며 제자리로 돌아온다.
  // 엔진은 Animate(Charge) 직후에 Refresh 를 잇달아 보내므로, 스냅샷으로 새로 그려진
  // 카드를 잡도록 50ms 뒤에 건다(그 전 DOM 은 곧 갈아 끼워진다).
  function actorPulse(uid) {
    if (!uid) return;
    setTimeout(function () {
      try {
        var el = document.querySelector('[data-uid="' + String(uid).replace(/"/g, '\\"') + '"]');
        if (!el) return;
        el.style.transition = "filter .12s";
        el.style.filter = "brightness(1.7)";
        setTimeout(function () { el.style.filter = ""; }, 220);
        if (!el.animate) return;
        if (window.CSS && CSS.supports && !CSS.supports("translate", "1px 1px")) return;
        el.animate([
          { translate: "0px 0px", scale: "1" },
          { translate: "0px -10px", scale: "1.12", offset: 0.45 },
          { translate: "0px 0px", scale: "1" }
        ], { duration: 360, easing: "ease-out" });
      } catch (e) {}
    }, 50);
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
  // 게임 중 토스트는 아래 알약이 아니라 화면 가운데 알람 문구로 띄운다
  // (2026-12-18, 배경 없이 글자만 — theme.css 말미 .toast 규칙).
  // 메뉴 토스트(menu.js .mtoast)는 그대로 아래에 뜬다.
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
  var bannerHideTimer = null;
  function banner(title, sub) {
    if (/카드 버림|버린 카드/.test((title || "") + " " + (sub || ""))) return;
    if (/꽈광|꽝!|쾅!/.test(title || "")) { impactFx(null, 8, true); return; }
    $("#bannerTitle").textContent = stripTags(title || "");
    $("#bannerSub").textContent = stripTags(sub || "");
    $("#banner").classList.add("on");
    // 배너가 잇달아 뜰 때 앞 배너의 숨김 타이머가 새 배너를 일찍 지우지 않게 하나만 굴린다(2026-12-26 2차).
    clearTimeout(bannerHideTimer);
    bannerHideTimer = setTimeout(hideBanner, 1200);
  }
  function hideBanner() { clearTimeout(bannerHideTimer); bannerHideTimer = null; $("#banner").classList.remove("on"); }

  // ── 게임 종료 ─────────────────────────────────────────────────────────────
  function showOver(win, unlockScenario, unlockHero) {
    // 부스트 화면을 아직 확인하지 않았으면 종료 화면을 탭한 뒤로 미룬다.
    if (revealHold && $("#reveal").classList.contains("on")) {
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
    revealHold = false; revealBoostId = null; revealQueue = []; heldPay = null;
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
  $("#overSheet").addEventListener("click", function (e) {
    e.stopPropagation();   // 종료 화면 탭이 보드 빈 공간 취소로 새지 않게
    if (window.MCMulti && window.MCMulti.isMultiActive()) return;   // 멀티: 버튼으로만 닫는다(재대결 동의 흐름)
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

  // ── 멀티 4단계 대납 지원 훅 — 지원자도 솔로 지불과 같은 #payBar·올라온 손패를 쓴다 ──
  window.MCEnsurePayBar = ensurePayBar;
  window.MCRaiseHand = raiseHand;

  // ── 멀티 4단계 상대 매트 보기 — 실제 플레이매트 렌더러(renderAll) 그대로 다른 좌석의 스냅샷을 그린다 ──
  //  · show(snap): 내 스냅샷을 realST 에 잡아 두고 snap(상대 매트 표준 스냅샷)을 ST 에 넣어 renderAll()
  //  · restore(): 내 스냅샷으로 되돌린다  · viewing(): 상대 매트를 보는 중인가
  //  · 보는 동안 보드·손패 조작은 막고, 읽기용 UI(메뉴·로그·조우/승리 칩·목록·창·‹› 화살표)만 통과시킨다
  window.MCBoardView = {
    viewing: function () { return realST != null; },
    show: function (snap) {
      if (snap == null) { this.restore(); return; }
      if (realST == null) realST = ST;
      ST = snap;
      if (handUp) lowerHand();
      ["#listSheet", "#fanOverlay", "#modal"].forEach(function (s) { if ($(s).classList.contains("on")) closeSheet(s); });
      renderAll();
    },
    restore: function () {
      if (realST == null) return;
      ST = realST; realST = null;
      renderAll();
    }
  };
  function viewReadOnlyTarget(t) {
    return !!(t && t.closest && t.closest(".menu-root,#menuBtn,#logBtn,.vcorner.left,.ml-arrow,#scrim,#netModal,.center-modal,.over,.list-sheet,.modal,.reveal,.mcsheet,.fan-overlay,#toast,#banner,#hint,#cardPeek"));
  }
  function viewPeekPointerTarget(t) {
    return !!(t && t.closest && !t.closest("#handDock") && t.closest("[data-uid],[data-peek],[data-optpeek],[data-paypeek]"));
  }
  ["click", "pointerdown", "pointerup", "pointermove", "contextmenu"].forEach(function (evt) {
    document.addEventListener(evt, function (e) {
      if (realST == null) return;
      if (viewReadOnlyTarget(e.target)) return;
      if (evt !== "click" && evt !== "contextmenu" && viewPeekPointerTarget(e.target)) return;
      e.preventDefault();
      e.stopPropagation();
      if (e.stopImmediatePropagation) e.stopImmediatePropagation();
    }, true);
  });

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
    // 소진 자체로는 막지 않는다 — 소진이 비용이 아닌 영능(사령관 등)은 소진
    // 중에도 쓸 수 있고, 소진이 비용인 영능은 스냅샷 powerUsed 판정에 이미
    // 들어 있다. 버튼 표시(powerOff)와 같은 판정으로 통일(2026-12-18).
    if (ST.powerUsed || ST.canPower === false) return;
    clearAimState(); refreshPickDim();   // 조준 중 영능을 쓰면 조준은 끝난다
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
      if (targeting.mode === "Defense") { if (ST.hero) { cardSnap(); defenseTap(ST.hero); } return; }
      var hUid2 = ST.hero && ST.hero.uid;
      if (hUid2 && targeting.uids[hUid2]) {
        var tt = targeting;
        var idx2 = optionIndexForUid(tt.id, hUid2);
        cardSnap();
        clearTargeting();
        prompt = null;
        API.answer(tt.id, idx2);
        return;
      }
      if (targeting.mandatory) return;   // 의무 선택 중 영웅 탭으로 취소되지 않게
      var t = targeting; cardSnap(); clearTargeting(); API.cancel(t.id); return;
    }
    if (aim && aimAlly) { cardSnap(); startAim(); return; }
    if (aim) { cardSnap(); cancelAim(); return; }
    if (!ST.heroForm) {
      if (ST.heroExhausted) { toast("이미 소진됐어요. 다음 라운드에 준비됩니다."); return; }
      cardSnap();
      API.recover();
      return;
    }
    if (ST.heroExhausted) { toast("이미 소진됐어요. 다음 라운드에 준비됩니다."); return; }
    cardSnap();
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
