/* 브라우저 미리보기용 예시 상태 — 첨부해 주신 가로 시안의 예시 카드 그대로.
   아이폰 앱 안에서는 쓰이지 않는다(엔진 스냅샷이 같은 모양으로 들어온다). */
(function () {
  "use strict";
  function g(a, b) { return "linear-gradient(150deg," + a + "," + b + ")"; }

  function C(o) {
    var c = {
      uid: o.uid, code: o.code || "", name: o.name, sub: o.sub || "", type: o.type || "", kind: o.kind || "",
      text: o.text || "", flavor: o.flavor || "", icon: o.icon || "i-cards", color: o.color || g("#2C3242", "#171A23"),
      cost: (typeof o.cost === "number") ? o.cost : -1,
      sch: o.sch || 0, atk: o.atk || 0, thw: o.thw || 0, def: o.def || 0,
      hp: o.hp || 0, maxHp: o.maxHp || o.hp || 0, damage: o.damage || 0,
      threat: o.threat || 0, threatMax: o.threatMax || 0, counters: o.counters || 0, counterName: o.counterName || "",
      exhausted: !!o.exhausted, ready: !o.exhausted, guard: !!o.guard, tough: !!o.tough,
      stunned: false, confused: false, role: o.role || "", note: o.note || "",
      stats: o.stats || [], playable: o.playable !== false, activatable: !!o.activatable,
      blockReason: o.blockReason || "", attachments: o.attachments || []
    };
    return c;
  }

  var villain = C({
    uid: "p-violain", code: "01098", name: "라이노", sub: "빌런 · 단계 I", type: "빌런", kind: "Villain", role: "villain",
    icon: "i-skull", color: g("#6b5b95", "#33294f"),
    text: "강인함. 라이노가 공격한 뒤, 메인 음모에 위협 1개를 놓습니다. (예시 문구)", sch: 1, atk: 2,
    hp: 14, maxHp: 16, damage: 2, tough: true, note: "강인함",
    stats: ["음모 1", "공격 2", "체력 14 / 16"],
    attachments: [
      C({ uid: "p-suit", name: "강화 라이노 슈트", type: "장착", kind: "Attachment", role: "attachment", icon: "i-shield", color: g("#4a4266", "#262038") }),
      C({ uid: "p-horn", name: "강화 상아 뿔", type: "장착", kind: "Attachment", role: "attachment", icon: "i-rhino", color: g("#4a4266", "#262038") })
    ]
  });

  var main = C({
    uid: "p-main", name: "은행 강도", sub: "메인 음모", type: "메인 음모", kind: "MainScheme", role: "main",
    icon: "i-target", color: g("#9b2226", "#4a0e10"), threat: 4,
    text: "위협이 7개에 도달하면 패배합니다. (예시 문구)", stats: ["위협 4 / 7", "가속 1"]
  });

  window.MC_PREVIEW = {
    loaded: true, round: 3, phase: "Player", stage: "플레이어 단계", mulligan: false, pendingId: null,
    gameOver: false, win: false, endReason: "", activePlayer: 0, playerCount: 1,
    scenario: "라이노", scenarioKey: "rhino", difficulty: "normal",
    villain: villain,
    mainScheme: main,
    mainThreat: 4, mainMax: 7, mainAccel: 1,
    minions: [
      C({ uid: "p-hydra", name: "하이드라 요원", type: "하수인", kind: "Minion", role: "minion", icon: "i-skull", color: g("#6b4fa1", "#38255e"), sch: 1, atk: 1, hp: 3, maxHp: 3, guard: true, note: "경호" }),
      C({ uid: "p-soldier", name: "하이드라 병사", type: "하수인", kind: "Minion", role: "minion", icon: "i-fist", color: g("#6b4fa1", "#38255e"), sch: 1, atk: 2, hp: 3, maxHp: 3 }),
      C({ uid: "p-drone", name: "정찰 드론", type: "하수인", kind: "Minion", role: "minion", icon: "i-bot", color: g("#5a6b8a", "#2c3750"), sch: 0, atk: 1, hp: 2, maxHp: 2 })
    ],
    sideSchemes: [
      C({ uid: "p-side1", name: "인질극", type: "부가 음모", kind: "SideScheme", role: "scheme", icon: "i-target", color: g("#b45309", "#5c2b05"), threat: 2, threatMax: 3 }),
      C({ uid: "p-side2", name: "폭주", type: "부가 음모", kind: "SideScheme", role: "scheme", icon: "i-fist", color: g("#9b2226", "#4a0e10"), threat: 3, threatMax: 4 })
    ],
    victory: [
      C({ uid: "p-v1", name: "바둔의 맹공", type: "부가 음모 · 격파됨", kind: "SideScheme", role: "victory", icon: "i-trophy", color: g("#b45309", "#5c2b05") }),
      C({ uid: "p-v2", name: "밀수 작전", type: "부가 음모 · 격파됨", kind: "SideScheme", role: "victory", icon: "i-trophy", color: g("#b45309", "#5c2b05") })
    ],
    encounterCount: 18, encounterDiscard: 0, victoryCount: 2,

    hero: C({
      uid: "p-hero", code: "01001a", name: "스파이더맨", sub: "히어로 형태", type: "히어로", kind: "Hero", role: "hero",
      icon: "i-spider", color: g("#E2545C", "#7c1622"),
      text: "스파이더 감각 — 빌런이 당신을 상대로 공격을 개시한 뒤, 카드 1장을 뽑습니다.",
      flavor: "친절한 이웃 스파이더맨.", hp: 9, maxHp: 10, damage: 1, thw: 2, atk: 2, def: 3,
      stats: ["저지 2", "공격 2", "방어 3", "체력 9 / 10"]
    }),
    heroName: "스파이더맨", alterName: "피터 파커", heroForm: true, heroExhausted: false,
    heroStats: { thw: 2, atk: 2, def: 3, rec: 3, hand: 6 },

    allies: [
      C({ uid: "p-blackcat", name: "블랙 캣", type: "동료", kind: "Ally", role: "ally", icon: "i-cat", color: g("#2b6cb0", "#1a365d"), cost: 2, thw: 1, atk: 1, hp: 3, maxHp: 3, activatable: true, note: "준비됨",
        text: "블랙 캣이 플레이에 들어온 뒤, 당신의 덱 맨 위 2장을 버립니다. 그중 정신 자원이 있으면 자원 1개를 얻습니다.", flavor: "행운은 준비된 자에게 온다." }),
      C({ uid: "p-daredevil", name: "데어데블", type: "동료", kind: "Ally", role: "ally", icon: "i-eye", color: g("#9b2226", "#4a0e10"), cost: 4, thw: 2, atk: 2, hp: 2, maxHp: 2, activatable: true, note: "준비됨",
        text: "데어데블이 공격한 뒤, 메인 음모에서 위협 1개를 제거합니다." }),
      C({ uid: "p-moonknight", name: "문 나이트", type: "동료", kind: "Ally", role: "ally", icon: "i-moon", color: g("#4a5568", "#1a202c"), cost: 3, thw: 1, atk: 2, hp: 3, maxHp: 3, activatable: true, note: "준비됨",
        text: "문 나이트가 공격한 뒤, 피해 1을 입습니다. (예시 문구)" })
    ],
    upgrades: [
      C({ uid: "p-webshooter", name: "웹 슈터", type: "업그레이드 · 테크", kind: "Upgrade", role: "upgrade", icon: "i-web", color: g("#2C7BE5", "#173a7c"), cost: 1, counters: 2, counterName: "카운터", activatable: true, note: "카운터 2",
        text: "사용 횟수 3. 행동: 웹 슈터를 소진하고 카운터 1개를 제거해 정신 자원 1개를 생성합니다." }),
      C({ uid: "p-sense", name: "거미 감각", type: "업그레이드", kind: "Upgrade", role: "upgrade", icon: "i-bolt", color: g("#E2545C", "#7c1622"), cost: 1, activatable: false, blockReason: "난입 카드", note: "난입",
        text: "난입: 빌런이 당신을 상대로 공격을 개시할 때, 카드 1장을 뽑습니다." }),
      C({ uid: "p-lens", name: "강화 렌즈", type: "업그레이드 · 테크", kind: "Upgrade", role: "upgrade", icon: "i-eye", color: g("#0f766e", "#134e4a"), cost: 1, activatable: false, blockReason: "상시 효과", note: "저지 +1",
        text: "당신의 히어로는 저지 +1을 얻습니다. (예시 문구)" }),
      C({ uid: "p-webwing", name: "웹 윙", type: "업그레이드", kind: "Upgrade", role: "upgrade", icon: "i-flip", color: g("#7c3aed", "#3b1470"), cost: 1, exhausted: true, activatable: false, blockReason: "소진됨", note: "소진됨",
        text: "행동: 웹 윙을 소진해 카드 1장을 뽑습니다. (예시 문구)" }),
      C({ uid: "p-suit2", name: "충격 흡수 슈트", type: "업그레이드 · 갑옷", kind: "Upgrade", role: "upgrade", icon: "i-shield", color: g("#b45309", "#5c2b05"), cost: 2, activatable: false, blockReason: "상시 효과", note: "방어 +1",
        text: "당신의 히어로는 방어 +1을 얻습니다. (예시 문구)" }),
      C({ uid: "p-drone2", name: "스파이더 드론", type: "업그레이드 · 테크", kind: "Upgrade", role: "upgrade", icon: "i-bot", color: g("#5a6b8a", "#2c3750"), cost: 2, counters: 3, counterName: "카운터", activatable: true, note: "카운터 3",
        text: "행동: 스파이더 드론을 소진하고 카운터 1개를 제거해 적에게 피해 1을 줍니다. (예시 문구)" }),
      C({ uid: "p-tracker", name: "추적 장치", type: "업그레이드 · 테크", kind: "Upgrade", role: "upgrade", icon: "i-target", color: g("#9b2226", "#4a0e10"), cost: 1, activatable: false, blockReason: "난입 카드", note: "난입",
        text: "난입: 하수인이 플레이에 들어온 뒤, 그 하수인에게 피해 1을 줍니다. (예시 문구)" }),
      C({ uid: "p-cartridge", name: "예비 웹 카트리지", type: "업그레이드 · 테크", kind: "Upgrade", role: "upgrade", icon: "i-cards", color: g("#2b8a3e", "#14532d"), cost: 1, activatable: true, note: "자원",
        text: "행동: 예비 웹 카트리지를 소진해 정신 자원 1개를 생성합니다. (예시 문구)" })
    ],
    supports: [
      C({ uid: "p-helicarrier", code: "01092", name: "헬리캐리어", type: "서포트 · 장소", kind: "Support", role: "support", icon: "i-home", color: g("#98A0B3", "#171A23"), cost: 3, activatable: true, note: "준비됨",
        text: "플레이어당 최대 1장. 행동: 헬리캐리어를 소진 → 플레이어 1명을 정합니다. 그 플레이어가 이번 단계에 플레이하는 다음 카드의 비용을 1만큼 감소시킵니다." }),
      C({ uid: "p-auntmay", name: "메이 숙모", type: "서포트 · 인물", kind: "Support", role: "support", icon: "i-home", color: g("#2b8a3e", "#14532d"), cost: 1, activatable: true, note: "일상 전용",
        text: "행동: 메이 숙모를 소진해 피터 파커를 4만큼 회복시킵니다.", flavor: "피터, 저녁 먹었니?" }),
      C({ uid: "p-bugle", name: "데일리 뷰글", type: "서포트 · 장소", kind: "Support", role: "support", icon: "i-book", color: g("#92600a", "#4a3205"), cost: 1, activatable: true, note: "카드 뽑기",
        text: "행동: 데일리 뷰글을 소진해 카드 1장을 뽑습니다. (예시 문구)" }),
      C({ uid: "p-police", name: "경찰 연락망", type: "서포트", kind: "Support", role: "support", icon: "i-person", color: g("#2C7BE5", "#173a7c"), cost: 1, activatable: true, note: "위협 제거",
        text: "행동: 경찰 연락망을 소진해 메인 음모에서 위협 1개를 제거합니다. (예시 문구)" }),
      C({ uid: "p-lab", name: "연구실", type: "서포트 · 장소", kind: "Support", role: "support", icon: "i-gear", color: g("#0f766e", "#134e4a"), cost: 2, exhausted: true, activatable: false, blockReason: "소진됨", note: "소진됨",
        text: "행동: 연구실을 소진해 자원 1개를 생성합니다. (예시 문구)" }),
      C({ uid: "p-hideout", name: "은신처", type: "서포트 · 장소", kind: "Support", role: "support", icon: "i-home", color: g("#4a5568", "#1a202c"), cost: 1, activatable: true, note: "회복",
        text: "행동: 은신처를 소진해 히어로를 2만큼 회복시킵니다. (예시 문구)" }),
      C({ uid: "p-medkit", name: "의료 키트", type: "서포트 · 아이템", kind: "Support", role: "support", icon: "i-plus", color: g("#57BE8C", "#1e6b30"), cost: 1, counters: 2, counterName: "카운터", activatable: true, note: "카운터 2",
        text: "행동: 의료 키트를 소진하고 카운터 1개를 제거해 캐릭터 1명을 3만큼 회복시킵니다. (예시 문구)" })
    ],
    events: [],
    hand: [
      C({ uid: "p-h1", name: "스윙 킥", type: "이벤트 · 공격", kind: "Event", role: "hand", icon: "i-fist", color: g("#E2545C", "#7c1622"), cost: 3, playable: true,
        text: "행동 (공격): 적에게 피해 4.", stats: ["육체 자원"] }),
      C({ uid: "p-h2", name: "백플립", type: "이벤트 · 방어", kind: "Event", role: "hand", icon: "i-flip", color: g("#57BE8C", "#0f5e55"), cost: 0, playable: false, blockReason: "방어 때만 낼 수 있음",
        text: "방어 난입: 당신이 방어할 때, 피해 3을 방지합니다.", stats: ["민첩 자원"] }),
      C({ uid: "p-h3", name: "거미줄로 묶기", type: "업그레이드 · 부착", kind: "Upgrade", role: "hand", icon: "i-web", color: g("#2C7BE5", "#173a7c"), cost: 2, playable: true,
        text: "적에게 부착합니다. 그 적은 기절합니다.", stats: ["정신 자원"] }),
      C({ uid: "p-h4", name: "영웅적 직감", type: "자원", kind: "Resource", role: "hand", icon: "i-bolt", color: g("#F2C14E", "#92600a"), cost: 0, playable: true,
        text: "자원 2개를 제공합니다.", stats: ["만능 자원 ×2"] }),
      C({ uid: "p-h5", name: "응급 처치", type: "이벤트", kind: "Event", role: "hand", icon: "i-plus", color: g("#57BE8C", "#1e6b30"), cost: 1, playable: true,
        text: "행동: 캐릭터 1명을 3만큼 회복시킵니다.", stats: ["정신 자원"] })
    ],
    deckCount: 24, discardCount: 2, deckCards: [], playerLabel: "플레이어 1", playerDefeated: false,
    discard: [
      C({ uid: "p-d1", name: "스윙 킥", type: "이벤트 · 공격", kind: "Event", role: "discard", icon: "i-fist", color: g("#E2545C", "#7c1622"), cost: 3,
        text: "행동 (공격): 적에게 피해 4." }),
      C({ uid: "p-d2", name: "백플립", type: "이벤트 · 방어", kind: "Event", role: "discard", icon: "i-flip", color: g("#57BE8C", "#0f5e55"), cost: 0,
        text: "방어 난입: 당신이 방어할 때, 피해 3을 방지합니다." })
    ],
    log: [
      "라운드 3 · 플레이어 단계 시작. 카드 5장을 뽑았습니다.",
      "라운드 2 · 라이노가 공격해 피해 2를 입혔습니다.",
      "라운드 2 · 블랙 캣이 하이드라 요원을 공격했습니다.",
      "라운드 1 · 메인 음모 「은행 강도」에 위협 2개가 놓였습니다."
    ]
  };
})();
