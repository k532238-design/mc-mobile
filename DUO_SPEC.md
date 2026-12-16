# 마블 챔피언스 PC — 듀오 모드(2핸드 솔로) 사전 분석 · 설계 · 테스트 명세

> **상태**: **Phase 0(안전망) + Phase 1(`PlayerState` 구조 분리) + Phase 2(엔진 2인 기본 룰) + Phase 3(다인 카드 136장) + Phase 4(화살표 매트 전환 UI · v2.0-alpha) 완료** — 2026-12-04. 아래 9장에 실행 기록이 있다.
> 이 문서의 2~8장은 **코드를 수정하기 전**에 현재 소스와 `cards.json`을 전수 조사해 작성한 설계서이고,
> 9장만 실제로 반영된 결과를 적는다.
> **대상 버전**: v2.0 (Duo Mode)
> **작성 기준 소스**: 엔진 24개 파일 22,254줄 · UI 13개 파일 13,485줄 · 테스트 21개 파일 10,416줄 · `cards.json` 918장
> **기준 확인**: 2026-12-03, **v1.9.14 패치(B1~B4) 적용 후** 엔진 테스트 **2,059 통과 / 0 실패**. 이 시점이 1인용 회귀 기준선이다(8.1 D-5).
> Phase 1 후 **2,059/2,059 · 골든 해시 12/12** 재확인. Phase 2 후 **2,140/2,140(기존 2,059 + 듀오 81) · 골든 12/12** · 2인 스모크 12/12 무예외.
> Phase 3 후 **2,317/2,317** · 136/136 · 골든 12/12. Phase 4(v2.0-alpha) 후 **2,345/2,345** · 골든 12/12 · 2인 60라운드 스모크 3시드 무예외 · G5 통과.

---

## 0. 요약

| 항목 | 값 |
|---|---|
| 분리 대상(플레이어별 상태) | **필드 58개 + 파생 속성 14개**(+보조 4개), 참조 **1,378곳**(핵심 6개 심볼) + `HeroDef/AlterDef` 85곳 |
| 공유로 남길 상태 | 조우 덱·하수인·부가 음모·빌런·메인 음모·위협·라운드/페이즈·진행도 등 **36개**(표 A-5) |
| 1인 하드코딩 지점 | **13곳** (H1~H13: 스케일링 9 · 카드 수치 2 · 페이즈 구조 1 · 조우 배분 1) |
| 다인 관련 카드 | 918장 중 **136장**(14.8%) — 카테고리 언급 165건 |
| └ 그중 엔진에 코드가 있는 카드 | **116장** / 코드 참조 없는 카드 **20장**(메인 음모 19 + 부가 음모 1) |
| UI 수정 대상 | `MainWindow.cs`(매트 전환·보드·손패) · `Menu.cs`(영웅 1·2 선택) · `Dialogs2.cs` · `CardHover.cs` · `TestMode.cs` |
| 테스트 게이트 | ① 기존 **2,059개 100% 유지** → ② 2인 기본 룰 **68개** → ③ 다인 카드 **136장 = 136테스트 커버리지 강제** |
| 진행 단계 (2026-12-03 확정·변경) | **① P0 안전망 + P1 구조 분리** → **② UI 제외 엔진 2인 기본 룰 + 136장 카드 이식**(1인플 2,059개 + 골든 해시 무손상 확인) → **③ 화살표 전환 UI + 캠페인/캉** |

**핵심 설계 결정 3가지**
1. **`PlayerState` + `Active`(주변 컨텍스트) 방식.** 기존 1,378곳의 참조를 고치지 않고, `Game.Hand`/`Game.Identity` 등을 `Active`를 가리키는 **호환 프로퍼티**로 바꾼다. 1인 플레이에서는 `Active = Players[0]`이므로 **기존 테스트가 그대로 통과**한다(실측: 2,059/2,059 · 골든 12/12 — 9장).
2. **"한 사람이 두 명을 조종"은 엔진 규칙만 2인으로 만들면 된다.** 네트워크·턴 타이머·동시 입력이 필요 없고, 모든 프롬프트는 한 사람에게 간다. 엔진이 구분해야 하는 것은 "**어느 플레이어의 카드가 지금 유효한가**" 하나다.
3. **카드 검증은 데이터 기반 커버리지 테스트.** `CardRulesValidationTests.cs`가 이미 쓰는 방식(카드 데이터를 훑어 전수를 강제)을 그대로 재사용해, **새 카드가 추가되어도 다인 카드 목록이 자동으로 늘어나 테스트 누락이 불가능**하게 만든다.

---

## 1. 확정 기준과 범위

### 1.1 사용자가 확정한 사항 (이 문서의 전제)

| # | 항목 | 확정 내용 |
|---|---|---|
| 1 | 플레이 형태 | 혼자 두 영웅을 조종하는 **2핸드 솔로**. 온라인/로컬 2인 멀티 아님 |
| 2 | UI 전환 | 상대 영웅 **요약 바/미니 패널 없음**. **플레이매트 1 ↔ 2를 화살표 버튼으로 전환** |
| 3 | 자동 전환 | 특정 영웅에게 방어·반응·선택 창이 뜰 때 그 영웅 매트로 자동 전환하는 UX는 **검토 대상**(이 문서 5.2에서 설계) |
| 4 | 검증 방식 | 풀게임 봇 자동 완주 **제외**. ①기존 2,059 유지 ②2인 기본 룰 단위 테스트 ③다인 카드 1장씩 타겟 테스트 |
| 5 | 스케일링 | 빌런 체력·음모 **2배** 스케일링 |
| 6 | 설계 단계 원칙 | 설계서를 쓰는 동안은 코드·`cards.json` 수정 금지. 설계 확정 뒤 **P0·P1 은 9장에서 실행 완료**(`PlayerCount` 는 여전히 1, `Ui/*.cs`·`cards.json` 무수정) |
| 7 | **타이틀 진입 UI** | 타이틀의 `START GAME` 을 누르면 **그 옆에 `SOLO` / `DUO` 두 줄이 세로로 펼쳐져** 고르는 방식. 시나리오 선택창에는 1인/2인 토글을 따로 두지 않는다 (9장, 8.1 D-9) |
| 8 | **진행 순서** | ① P0+P1(1인 무손상 못박기) → ② UI를 빼고 엔진 2인 기본 룰 + 다인 카드 136장 이식 → ③ 화살표 전환 UI + 캠페인/캉 (9장, 8.2) |

### 1.2 v2.0 범위 밖 (이 문서에서 "제외"로 표시한 것)

- 실시간 2인(네트워크/로컬 멀티), 플레이어별 화면 분리, 동시 입력 처리
- 3인 이상 (`PlayerState`는 N인 확장이 가능한 구조로 두되, UI·테스트는 2인 기준)
- 풀게임 봇 자동 완주 · 밸런스 자동 탐색

### 1.3 원작 룰 근거 (다인 규칙의 출처)

이 문서의 2인 규칙은 공식 **Rules Reference**(marvelchampions.net/rules)의 다음 항목을 근거로 한다.

| 룰 항목 | 원문 요지 | 엔진에 주는 영향 |
|---|---|---|
| Activation | "the villain activates **once per player**… If the player resolving the activation is in hero form, the villain attacks. …in alter-ego form, the villain schemes." | 빌런 페이즈 2단계를 플레이어 수만큼 반복 |
| Activation | "Each time the villain activates, give the villain **one boost card**… for that activation." | 부스트 상태를 **활성화 단위**로 초기화 (지금은 라운드 단위처럼 남아 있음) |
| Minions | "Minions **engaged with a player** activate… after the villain activates. If the engaged player is in hero form, these minions attack." | 하수인에 **교전 상대** 필요 |
| Villain Phase | "Deal one encounter card to each player. Deal **one additional card for each hazard symbol**… These additional cards are dealt in **player order**." | 조우 배분이 `1+H` 총량 → **플레이어별 `1+H`** |
| Villain Phase | "Players reveal their dealt encounter cards. **The first player** reveals each… Each player repeats **in player order**." | 공개·해결도 플레이어 순서 |
| First Player | "Pass the first player token to the next clockwise player and end the round." | 선 플레이어 토큰 **신규 구현** |
| Enemy Attacks | "If a player other than the target player defends, **the defending player becomes the target player** for this attack." | 교차 방어 훅(현재 데이터에 해당 카드 0장 → 훅만) |
| Main scheme | 임계치·가속은 **플레이어 수 ×** (예: Rhino 1B 7 → 2인 14, 가속 1 → 2) | `MainSchemeMax`, `Esc` 스케일링 |
| Wrecking Crew | "Only one member of the crew gets to act during the villain phase" + 활성 빌런이 **각 히어로에게** 공격/암약 | 크루 전용 페이즈도 플레이어 수만큼 |

> 빌런 히트 포인트 ×플레이어 수는 위 1.1-5에서 사용자가 이미 확정했다. 데이터(`Villain.Def.Hp`, `MainStageInfo.Threat`, `Esc`)는 **1인 인쇄값**으로 저장되어 있으므로 엔진에서 곱한다.

---

## 2. 현재 구조 진단 (실측)

### 2.1 코드 규모

| 영역 | 파일 | 줄 수 |
|---|---|---|
| 엔진 | `MarvelChampionsPC.Engine/*.cs` 24개 | 22,237 |
| UI | `MarvelChampionsPC/Ui/*.cs` 13개 | 13,485 |
| 테스트 | `MarvelChampionsPC.Engine.Tests/*.cs` 20개 | 10,240 |
| 카드 데이터 | `MarvelChampionsPC.Engine/Data/cards.json` | 918장 (852KB) |

엔진에서 **가장 큰 파일**이 `PlayerActions.cs`(2,910줄), `Game.cs`(2,266줄), `Wave1B.cs`(2,178줄), `Wave1.cs`(2,107줄)이다. 즉 상태 분리의 실제 부담은 이 4개 파일에 몰려 있다.

### 2.2 `Game`의 상태 지도

`Game`은 `partial class`로 여러 파일에 흩어져 있고, 인스턴스 필드가 80여 개다. 2인화 관점에서 **셋**으로 나뉜다.

#### 표 A-1. 플레이어 카드 구역 → **PlayerState로 이동**

| 필드 | 선언 | 참조 수(엔진) | 비고 |
|---|---|---|---|
| `List<Card> Deck` | Game.cs:13 | 122 | |
| `List<Card> Hand` | Game.cs:14 | 213 | |
| `List<Card> Discard` | Game.cs:15 | 97 | |
| `List<Card> Play` | Game.cs:16 | 271 | 동료·업그레이드·서포트·아이덴티티 부착물의 집 |

#### 표 A-2. 신원 → **PlayerState로 이동**

| 필드 | 선언 | 참조 수 | 비고 |
|---|---|---|---|
| `Card Identity` | Game.cs:33 | **350** | 피해·소진·상태이상·부착물의 중심. 가장 큰 분리 대상 |
| `CardDef HeroDef` | Game.cs:34 | 54 | |
| `CardDef AlterDef` | Game.cs:35 | 31 | |
| `Form Form` | Game.cs:40 | **325** | 공격/암약 분기(빌런 활성화·하수인 활성화·조우)에 모두 걸림 |
| `bool FormChangedThisRound` | Game.cs:43 | 4 | |

**함께 이동하는 파생 속성**(필드는 아니지만 `Identity`/`Form`/`Play`를 읽는다):
`MaxHandSize`(Game.cs:411) · `HeroHandSize`(423) · `IdentityName/HeroName/AlterName`(446~448) · `HeroRetaliate`(487) · `HeroThw`(496) · `HeroAtk`(517) · `HeroDef_`(541) · `HeroRec` · `AllyLimit` · `AllyCount` · `TechUpgradeCount`(435) · `Aerial`(451) · `ScientistAvailable`(PlayerActions.cs:617) · `IsThreeForm/IsTiny/IsGiant`(V192.cs:31~42)

#### 표 A-3. "라운드/페이즈/턴 1회" 플래그 → **PlayerState로 이동**

이 플래그들이 **한 사람의 행동을 두 사람이 나눠 쓰면 규칙 위반**이 되는 지점이다.

| 필드 | 선언 | 의미 |
|---|---|---|
| `ScientistUsed` | Game.cs:44 | 피터 파커 과학자 (라운드 1회) |
| `HeroAbilityUsed` | Game.cs:45 | 히어로 능력 (캡틴 마블·캡틴 아메리카·닥터 스트레인지 등) |
| `FuturistUsed` | Game.cs:46 | 아이언맨 퓨처리스트 |
| `ObjectUsed` | Game.cs:48 | 제니퍼 월터스 "이의 있습니다!" |
| `AerialTemp` | Game.cs:52 | 이번 페이즈 [[비행]] |
| `LeadFromTheFront` | Game.cs:53 | 선두 지휘 (페이즈) |
| `HelicarrierBonus` | Game.cs:54 | 헬리캐리어 비용 -1 (다음 카드 1장) |
| `AllyDiscountUsed`, `AvengerAllyDiscount`, `AvengersAssembleUsed` | Wave1.cs:16~20 | 캡틴 아메리카 계열 |
| `EventDamageBonus`, `EventThreatBonus`, `_bonusSource` | Wave1.cs:22~24 | 이벤트 보정 |
| `Wave1BPhaseUsed` | Wave1B.cs:20 | 토르 "덤벼라!"·닥터 스트레인지 "타고난 재능" (페이즈 1회) |
| `DesperateDefenseUsed` | Wave1B.cs:23 | 필사의 방어 |
| `OdinsonUsed` | Wave1B.cs:25 | 토르 "자격" |
| `BannerResearchUsed` | Wave1B.cs:27 | 브루스 배너 "실험 연구" |
| `MissionPrepUsed` | Wave1B.cs:29 | 블랙 위도우 |
| `AttackBoost`, `AttackBoostOverkill` | Wave1B.cs:31~32 | 공격 1회 보정 |
| `EnemyAttackDamage` | Wave1B.cs:36 | 방어 반응 계산 |
| `CancelBoostAbility` | Wave1B.cs:1743 | 부스트 능력 취소 |
| `EventCostPenalty` | Wave1B.cs:1978 | 신체적 피로 |
| `InvocationTop`, `InvocationSummary`, `InvocationDiscard` | Wave1B.cs:44~47 | 닥터 스트레인지 인보케이션 덱 (영웅 전용 덱) |
| `V192PhaseUsed`, `V192RoundUsed`, `V192HandBonus`, `V192RoundAtk/Thw/Def`, `V192TurnAtk/Thw` | V192.cs:45~57 | 앤트맨·와스프·퀵실버·스칼렛 위치 |
| `Size`, `TinyHeroDef`, `GiantHeroDef` | V192.cs:22~28 | 3면 변신 |
| `V193LastStandUsed`, `V193SpeedReadyUsed` | V193.cs:275, 385 | 최후의 저항·스피드 |
| `Wave2PhaseUsed` | Wave2Cards.cs:57 | 레드 스컬 계열 |
| `Wave2AspectUsedThisRound` | Wave2.cs (HashSet) | 성향 카드 라운드 제한 |
| `GoliathBoosted` | Wave2Cards.cs:280 | 골리앗 |
| `VillainTempAtkBonus` | WreckingCrew.cs:871 | 이번 활성화 공격 보정 |

#### 표 A-4. 일시(한 번의 행동·활성화 안에서만 유효) → **PlayerState에 두되 스택 스코프**

| 필드 | 선언 | 수명 |
|---|---|---|
| `BoostCard`, `BoostIcons`, `BoostMathBase`, `BoostCards`, `_boostFocus` | Game.cs:62~66, VillainPhase.cs:378 | **활성화 1회** (지금은 `EndOfVillainPhase`에서야 비움 → 2인에서 P1 부스트가 P2 방어 창으로 새는 버그가 된다) |
| `LastDefender` | Game.cs:61 | 공격 1회 |
| `PayingCost` | Game.cs:56 | 결제 1회 |
| `_playTxn` (PlayTxn), `PlayingPayment` | PlayerActions.cs:41, V192Cards.cs:972 | 카드 1장 사용 |
| `_teamworkAlly`, `_wakandaTarget`, `_wakandaRetaliate` | Wave1B.cs:34, PlayerActions.cs:1442~1443 | 능력 1회 |

#### 표 A-5. **공유로 남길 상태** (Game)

| 그룹 | 필드 | 선언 |
|---|---|---|
| 조우 | `EncounterDeck`, `EncounterDiscard`, `SideSchemes`, `Minions`, `SetAside` | Game.cs:19~23 |
| 빌런 | `Villain`, `VillainStage`, `MainScheme`, `Threat`, `MainStageIndex` | Game.cs:26~30 |
| 진행 | `Round`, `Phase`, `StageLabel` | Game.cs:38~42 |
| 공유 보정 | `MainAccel` (메인 음모 가속 토큰) | Game.cs:50 |
| 승패 | `GameEnded`, `Abandoned`, `PlayerWon`, `EndReason` | Game.cs:68~72 |
| 설정 | `Setup`, `Scenario`, `MainStages`, `Progress`, `LastVictory`, `Log`, `Rng`, `Ui` | Game.cs:9~10, 75~83 |
| 시나리오 특수 | `CrewVillains`, `CrewSchemes`, `ActiveCrewIndex`, `_crewDecks`, `_crewDiscards`, `KangRegionIndex`, `_kangStages`, `ExperimentalWeaponCount`, `SideSchemeDeckCount`, `IsRedSkullCampaign` | WreckingCrew.cs, V192Kang.cs, Wave2.cs |

#### 표 A-6. **새로 추가할 공유 상태**

| 필드 | 의미 |
|---|---|
| `int PlayerCount` | 1 또는 2 |
| `List<PlayerState> Players` | 길이 = PlayerCount |
| `PlayerState Active` | 지금 행동/피격/해결 중인 플레이어 (**읽기 전용 프로퍼티**) |
| `int ActiveIndex`, `int FirstPlayerIndex` | 0-based |
| `int ViewerIndex` | UI가 보여 주는 매트 (엔진은 읽지 않음) |
| `bool[] TurnDoneThisRound` | 플레이어별 턴 종료 여부 |
| `Queue<(Card card, int player)> EncounterQueue` | 조우 카드 배분 대기열 (플레이어 순서) |

### 2.3 참조 규모 — "1,378곳"의 의미

엔진 24개 파일에서 여섯 심볼이 나오는 횟수(주석 제외 없음, 코드+주석):

| 심볼 | 횟수 | 심볼 | 횟수 |
|---|---|---|---|
| `Identity` | 350 | `Play` | 271 |
| `Form` | 325 | `Hand` | 213 |
| `Deck` | 122 | `Discard` | 97 |
| **합계** | **1,378** | | |

파일별 분포(상위): `PlayerActions.cs` 78/76/38/24/26/19 · `Wave1B.cs` 45/39/49/38/21/15 · `Wave1.cs` 39/38/36/27/6/13 · `VillainPhase.cs` 33/20/16/14/0/1 · `Encounter.cs` 21/32/13/17/8/4 · `V192Cards.cs` 24/8/16/12/13/5.

**그러나 이 1,378곳을 손으로 고칠 필요는 없다.** 3.2의 호환 프로퍼티 전략으로 **대부분 자동으로 `Active`를 따라간다**. 실제 사람이 판단해야 하는 지점은 **플레이어 경계를 넘는 60~80곳**이다(3.12 목록).

### 2.4 1인 가정 하드코딩 전수 (실측 13곳)

| # | 위치 | 현재 코드 | 2인에서 필요한 처리 |
|---|---|---|---|
| H1 | Game.cs:777 | `Villain.MaxHp = Villain.Def.Hp` | `× PlayerCount` |
| H2 | Game.cs:1950 | `AdvanceVillain` → `next.MaxHp = next.Def.Hp` | `× PlayerCount` |
| H3 | Wave1.cs:1446 | 위험한 사업 단계 전환 → `next.MaxHp` | `× PlayerCount` |
| H4 | WreckingCrew.cs:107 | 크루 4명 `v.MaxHp = v.Def.Hp` | `× PlayerCount` |
| H5 | Game.cs:107~118 | `MainSchemeMaxBase` = `MainStages[i].Threat` | `× PlayerCount` |
| H6 | VillainPhase.cs:50 / WreckingCrew.cs:257 | `int esc = CurrentMainStage.Esc` | `Esc × PlayerCount` (+가속 아이콘/토큰은 그대로) |
| H7 | VillainPhase.cs `HazardTotal()` | `1 + 수렁 합계` — **원작 RRG 1.8**: 수렁 아이콘 1개마다 **플레이어 한 명**에게 +1장, 선 플레이어부터 순환(v3.8.4) | 기본 1장씩 + 수렁을 순서대로 (2인·수렁 1 → 선 2장·다음 1장) |
| H8 | Encounter.cs:461~469 | `[per_hero] 위협 1 — 인당 위협 1` (코드 하드코딩) | **v1.9.14 완료** — 01128·01151 제외, 08027 추가, `+ PlayerCount` |
| H9 | Wave1.cs:1294, 1726 | `02045 전기 충격 요법` — `for (int i = 0; i < PlayerCount; i++)` | **v1.9.14 완료** (1인 값 동일) |
| H10 | Wave2Cards.cs `OnWave2SideSchemeEnter` | `04071 몰린 직원들` | **v1.9.14 완료** — 부가 음모 처리기로 이동, `PlayerCount` 장, 이 카드 자신에 위협 |
| H11 | Wave1.cs (위험한 사업) | `env.Counters = 2` (악명 `[per_hero] 2`) | **v1.9.14 완료** — `2 * PlayerCount` (셋업·뒤집기·2단계 복귀 3곳) |
| H12 | Game.cs:1052~1092 `InitEntryCounters` | 인쇄 카운터로 시작(04064 탄약 2 = `[per_hero] 2`) | `[per_hero]` 카운터는 `× PlayerCount` |
| H13 | VillainPhase.cs:36~107 | 빌런 활성화 **1회**, 조우 배분 1회, 선 플레이어 없음 | 3.3~3.5 |

### 2.5 이미 존재하는 "플레이어 스냅샷" — 설계의 지름길

`PlayerActions.cs:28~38`의 `PlayTxn`은 **카드 사용 취소 시 되돌리기용**으로 다음을 이미 복사한다.

```
Hand, Discard, Deck, Play, Minions, SideSchemes, EncounterDeck, EncounterDiscard,
Threat, Round, MainStageIndex, VillainStage, MainAccel, HelicarrierBonus,
VillainExtraBoostCards, Phase, Villain, MainScheme, Identity, IdentityDamage,
ScientistUsed, HeroAbilityUsed, FuturistUsed, ObjectUsed, AerialTemp, LeadFromTheFront,
EventDamageBonus, EventThreatBonus, BonusSource, LogCount
```

**이 목록은 "지금 게임에서 변하는 플레이어 상태"의 사실상의 정의다.** 즉 `PlayerState`에 들어갈 필드는 이 스냅샷 + 표 A-3의 나머지로 확정할 수 있고, 역으로 `PlayerState`를 도입하면 `PlayTxn`은 "플레이어 목록 전체 스냅샷"으로 자연스럽게 확장된다(3.12 참고). **롤백 대상 누락 = 상태 분리 누락**이므로, `PlayTxn`을 체크리스트로 쓰면 빠뜨림을 막을 수 있다.

---

## 3. 엔진 구조 변경 범위

### 3.1 설계 원칙

- **P1. 상태는 `PlayerState`, 규칙은 `Game`.** 플레이어별로 달라지는 것만 `PlayerState`로 보낸다. 조우 덱·빌런·음모처럼 모두가 함께 쓰는 것은 `Game`에 남긴다.
- **P2. 현재 플레이어는 주변 컨텍스트(`Active`)로 흐른다.** 메서드마다 `PlayerState p`를 넘기지 않는다. 넘기는 것은 **플레이어 경계를 넘는 루프**(빌런 페이즈, 조우 배분, "각 플레이어" 효과)뿐이다. 이렇게 해야 1,378곳이 그대로 살아남고, 기존 테스트가 회귀하지 않는다.
- **P3. 1인 동작은 비트 단위로 동일해야 한다.** `PlayerCount == 1`일 때 모든 계산이 지금과 같은 값을 내야 한다. 이건 "기존 테스트 통과"만으로는 부족하므로 **시드 고정 골든 테스트**(6.6)를 따로 둔다.

### 3.2 `PlayerState` / `Active` / 호환 프로퍼티

**새 파일**: `MarvelChampionsPC.Engine/Players.cs`

```csharp
public sealed class PlayerState
{
    public Game G;                  // 역참조 (Set/Get 편의)
    public int Index;               // 0-based
    public string Label;            // "플레이어 1" / "플레이어 2"

    // ── 카드 구역 (표 A-1)
    public readonly List<Card> Deck   = new List<Card>();
    public readonly List<Card> Hand   = new List<Card>();
    public readonly List<Card> Discard= new List<Card>();
    public readonly List<Card> Play   = new List<Card>();

    // ── 신원 (표 A-2)
    public Card Identity;
    public CardDef HeroDef, AlterDef;
    public Form Form = Form.AlterEgo;
    public bool FormChangedThisRound;
    public HeroSize Size = HeroSize.Normal;      // V192
    public CardDef TinyHeroDef, GiantHeroDef;    // V192

    // ── 라운드/페이즈 1회 플래그 (표 A-3) …
    public bool ScientistUsed, HeroAbilityUsed, FuturistUsed, ObjectUsed;
    public bool AerialTemp, LeadFromTheFront; public int HelicarrierBonus;
    public bool AllyDiscountUsed, AvengersAssembleUsed, DesperateDefenseUsed;
    public bool OdinsonUsed, BannerResearchUsed, MissionPrepUsed, Wave1BPhaseUsed;
    public bool V192PhaseUsed, V192RoundUsed, V193SpeedReadyUsed, V193LastStandUsed, Wave2PhaseUsed;
    public int V192HandBonus, V192RoundAtk, V192RoundThw, V192RoundDef, V192TurnAtk, V192TurnThw;
    public int EventDamageBonus, EventThreatBonus, EventCostPenalty;
    public readonly HashSet<string> Wave2AspectUsedThisRound = new HashSet<string>();
    public readonly List<Card> InvocationDeck = new List<Card>(), InvocationDiscard = new List<Card>();
    public Card InvocationTop; public string InvocationSummary;
    public Card GoliathBoosted;

    // ── 상태
    public bool Defeated;           // 탈락
    public bool TurnDoneThisRound;  // 이번 라운드 턴 종료

    // ── 파생 속성 (지금 Game의 것을 그대로 옮긴다)
    public int MaxHandSize { get { … } }
    public int HeroAtk { get { … } }  public int HeroThw { get { … } }
    public int HeroDefense { get { … } }  public int HeroRec { get { … } }
    public int AllyLimit { get { … } }  public int AllyCount { get { … } }
    public string IdentityName { get { … } }
}
```

**`Game` 쪽 (호환 프로퍼티)**

```csharp
public int PlayerCount = 1;
public readonly List<PlayerState> Players = new List<PlayerState>();
public int ActiveIndex, FirstPlayerIndex;

public PlayerState Active { get { return Players[ActiveIndex]; } }

// ↓ 기존 필드와 같은 이름·같은 모양. 1인에서는 Players[0]을 가리킨다.
public List<Card> Hand   { get { return Active.Hand; } }
public List<Card> Play   { get { return Active.Play; } }
public List<Card> Deck   { get { return Active.Deck; } }
public List<Card> Discard{ get { return Active.Discard; } }
public Card Identity     { get { return Active.Identity; } set { Active.Identity = value; } }
public CardDef HeroDef   { get { return Active.HeroDef; } set { Active.HeroDef = value; } }
public CardDef AlterDef  { get { return Active.AlterDef; } set { Active.AlterDef = value; } }
public Form Form         { get { return Active.Form; } set { Active.Form = value; } }
```

**왜 이게 안전한가 (실측 근거)**
- 기존 코드에서 필드에 **대입**하는 곳은 사실상 `Form` 하나다(테스트 `g.Form = Form.Hero` 100여 곳, 엔진 내부 다수). `List` 필드에 새 리스트를 대입하는 곳은 **0곳**(모두 `Add/Remove/Clear` 사용) → 읽기 전용 프로퍼티로 충분하다. `Identity`, `HeroDef`, `AlterDef`는 대입이 있으므로 setter를 둔다.
- 테스트가 쓰는 `g.Play.Add(...)`, `g.Hand`, `g.Deck`, `g.Threat`, `g.MainScheme` 등은 전부 그대로 동작한다.

**주의**: `Active`는 `EndOfVillainPhase`에서 `ActiveIndex = FirstPlayerIndex`로 복원하고, 빌런 활성화·조우 해결·방어 창에서는 **반드시 그 플레이어로 설정한 뒤 호출**한다. 중첩(효과 안에서 다른 플레이어의 카드가 등장)을 위해 스코프 헬퍼를 둔다.

```csharp
private int _activeSave;
public IDisposable As(PlayerState p) { … }        // using (As(p2)) { … }
public void RunFor(PlayerState p, Action a) { var s = ActiveIndex; ActiveIndex = p.Index; try { a(); } finally { ActiveIndex = s; } }
```

### 3.3 턴 구조 — 플레이어 페이즈

**현재**: `Phase.Player`가 곧 "내 차례". `EndPlayerPhase()`(VillainPhase.cs:10)가 곧 빌런 페이즈 진입.

**2인**: 플레이어 페이즈 = 플레이어별 턴의 합.

```
Round N 시작
 ├ Phase = Player, ActiveIndex = FirstPlayerIndex, TurnDone[] = false
 ├ 플레이어 1 턴  : 행동(카드·기본능력·능력·변신) → [턴 종료]
 ├ 플레이어 2 턴  : 위와 같음
 ├ 두 명 모두 TurnDone == true → EndOfPlayerPhase()
 │    · (플레이어별) 아이덴티티·동료·업그레이드 준비, 손패 상한까지 드로우
 │    · (공유) 빌런·하수인 준비
 └ RunVillainPhase()
```

| 메서드 | 변경 |
|---|---|
| `EndPlayerPhase()` (VillainPhase.cs:10) | **의미 유지**: "지금 플레이어의 턴 종료". `Active.TurnDone = true` 후, 남은 플레이어가 있으면 `ActiveIndex = 다음 플레이어`로 넘기고 **종료**. 모두 끝났으면 `EndOfPlayerPhase()` → `RunVillainPhase()` 호출. **1인에서는 지금과 완전히 동일한 경로**를 탄다(이게 기존 테스트 보존의 핵심) |
| `EndOfPlayerPhase()` (19) | 플레이어별 준비·드로우 루프 + 공유 카드 준비 |
| UI "턴 종료" 버튼 | 라벨을 `턴 종료 (P1)` 처럼 표시. 마지막 플레이어면 `턴 종료 → 적군 턴` |
| 턴 종료 후 | 자동으로 다음 플레이어 매트로 전환(5.2). 매트를 수동으로 돌려 볼 수는 언제나 가능 |

> **주의**: 현재 `EndOfPlayerPhase`가 `foreach (Card c in Play.ToList()) c.Exhausted = false;`로 **모든 동료를 준비**시킨다. 이건 그대로 두되 `Play`가 `Active`를 가리키므로 **플레이어별 루프**로 바꿔야 한다.

### 3.4 빌런 페이즈 — 단계별 변경

`RunVillainPhase()`(VillainPhase.cs:36) / `RunWreckingCrewVillainPhase()`(WreckingCrew.cs:245)를 다음 구조로 바꾼다.

| 단계 | 현재 | 2인 설계 |
|---|---|---|
| **1. 위협** | `esc(1) + accel` 1회 | `esc × PlayerCount + accel` **1회** (음모는 공유) |
| **1b. 시나리오 강제 반응** | 1회 | 그대로 1회 (`02001b` "각 히어로" → 플레이어 루프) |
| **2. 빌런 활성화** | 1회 | **플레이어 순서로 `PlayerCount`회**. 각 회차마다 ① `Active = p` ② `ClearBoostState()` ③ p가 히어로면 공격/일상이면 암약 ④ **교전 하수인 중 p와 교전한 것들** 활성화 ⑤ 부스트 효과 해결 후 부스트 비우기 |
| **3. 조우 카드** | `1 + hazard` 총 1회 | ① 플레이어 순서로 **각자 `1 + hazard`장 배분**(`EncounterQueue`) ② 플레이어 순서로 한 장씩 공개·해결(`Active = p`) |
| **4. 정리** | `EndOfVillainPhase` | ① 페이즈 보정 초기화(플레이어별 루프) ② `Round++` ③ **선 플레이어 토큰 이동** ④ `Active = FirstPlayerIndex`, `TurnDone[] = false` |

**부스트 상태 누수 방지(중요)**: 지금은 `BoostCards`를 `EndOfVillainPhase`에서만 비운다. 2인에서는 P1 공격의 부스트가 P2 방어 창의 "공격 + 부스트 = 최종" 표시에 섞인다. `VillainActivation`·`MinionAttack` 시작 시 `ClearBoostState()`를 **반드시** 부른다(하수인 경로에는 이미 있음 — VillainPhase.cs:1021).

**렉킹 크루**: 활성 빌런 1명이 **플레이어 수만큼** 활성화하고, 각 회차의 대상 플레이어 형태에 따라 공격/암약, 암약 시 위협은 **그 빌런의 부가 음모**에 놓는다(현재 구조 유지 + 루프).

### 3.5 조우 카드 배분·공개

`RevealEncounterCard(label)`(Encounter.cs:30)를 `RevealEncounterCard(string label, PlayerState target)`로 확장한다. 이 `target`은 다음 체인 전체로 흘러야 한다.

```
RevealEncounterCard(label, target)
  → ResolveEncounter(c, target)
      ├ Minion       → PutMinion(c, engagedWith: target)
      ├ SideScheme   → PutSideScheme(c, src)          // 대상 플레이어 없음(공유)
      ├ Attachment   → AttachEncounter(c, target)     // "Attach to your identity" 계열
      ├ Treachery    → ResolveTreachery(c, target)    // "you" = target
      ├ Obligation   → ResolveObligation(c, target)   // 그 영웅의 의무 카드
      └ Environment  → PutEnvironment(c)
```

**핵심 변경**: 지금은 "you"가 곧 유일한 플레이어였기 때문에 `Hand`, `Identity`, `Form`, `Play` 참조가 전부 암묵적으로 그 플레이어였다. `Active = target`으로 두면 **코드를 고치지 않아도 "you"가 그 플레이어가 된다.** 이것이 이 설계의 최대 이점이다.

### 3.6 공격 · 방어 · 보복

| 규칙 | 현재 구현 | 2인 변경 |
|---|---|---|
| 공격 대상 | `AttackPlayer(...)` → 곧 나 | `AttackPlayer(..., PlayerState defender)`; `Active = defender` |
| 방어 선택 창 | `heroCanDefend = Form==Hero && !Identity.Exhausted` | 그 플레이어 기준 (Active이므로 자동) |
| 동료 대리 방어 | `defenders = Play.Where(Ally && !Exhausted)` | 그 플레이어 동료만 (Active이므로 자동) |
| 압살 초과 피해 | `DealDamage(Identity, excess)` | 그 플레이어 영웅 (Active) |
| 보복 | `LastDefender`/`HeroRetaliate` | 그대로 (Active) + **다른 플레이어 동료로는 방어 불가** |
| 교차 방어 | 없음 | **훅만** 둔다. 데이터에 "다른 플레이어가 방어" 카드 **0장**(`defends? another/other player/hero` 검색 결과 0) → v2.0에서 미구현, 주석으로 남김 |
| 간접 피해 | `AssignDamage(total, src)` → `Identity` + 내 `Play` | `AssignDamage(total, src, PlayerState p)`; 그 플레이어 캐릭터에만 배분 (**호출 14곳**: Encounter.cs:826, Game.cs:2048, V192Kang.cs:329, VillainPhase.cs:660·1072, Wave1.cs:1290·1622, Wave2.cs:549·565, Wave2Cards.cs:647·707·710·739·774) |
| "각 히어로에게 피해" | `HitIdentity` 1회 | 플레이어 루프 (01096·01103·01130·13027) |
| 하수인 교전 | `Minions` 단일 목록, 소유자 없음 | `Card.EngagedWith`(PlayerState) 신설. `PutMinion`에서 지정, `MinionActivation`은 교전 플레이어 기준 |

**`Card`에 추가할 필드**: `public PlayerState Owner { get; set; }`(플레이어 소유 카드: 아이덴티티·동료·업그레이드·서포트·의무), `public PlayerState EngagedWith { get; set; }`(하수인). 둘 다 `null` = 공유/조우 카드. `ResetCard`에서 `EngagedWith`는 유지(필드를 떠날 때만 정리).

### 3.7 스케일링 표 (v2.0 규칙 확정안)

| 대상 | 공식 | 근거/위치 |
|---|---|---|
| 빌런 히트 포인트 | `Def.Hp × PlayerCount` | H1~H4 |
| 메인 음모 임계치 | `Stage.Threat × PlayerCount` | H5 (표시도 `7 / 14` 형태로) |
| 에스컬레이션(1단계 위협) | `Stage.Esc × PlayerCount` + 가속 아이콘·토큰(각 +1, **비례 없음**) | H6 |
| `[per_hero]` 수치 | `아이콘값 × PlayerCount` | H8~H12 |
| 조우 카드 수 | 기본 1장씩 + 수렁 아이콘 1개마다 플레이어 한 명에게 1장(선 플레이어부터 순환) | H7 |
| 손패 상한 | 플레이어별 (히어로 5 / 일상 6 + 보정) | 자동 |
| 동료 한도 | 플레이어별 3(+보정) | 자동 |
| 플레이 영역 제한 카드 | 플레이어별 2 | 자동 |
| 덱 구성 | 각자 40~50장 | 자동 |
| 고유(Unique) | **두 플레이어 합쳐 1장** | `DuplicateUniqueInPlay`가 `AllPlay` 스캔 필요(3.9) |
| "플레이어당 최대 1장" | **플레이어별 1장** | 자동(Active) |

### 3.8 탈락 · 승패

`Lose(...)` 호출은 엔진 전체에 **5곳**뿐이다(Game.cs:395, 930, 1604, 1618, 1380). 이 중 **플레이어 사망 2곳**(Game.cs:930 `RecalcIdentity`, Game.cs:1380 `DealDamage`)만 분기하면 된다.

```
플레이어 아이덴티티 피해 >= 최대 체력
  → (캡틴 아메리카 헬멧 등 기존 예외 처리 유지)
  → DefeatPlayer(p)
       · p.Defeated = true
       · p의 필드 카드(동료·업그레이드·서포트) 정리, 손패는 덱과 함께 게임에서 제거
       · p와 교전 중인 하수인 → 다른 플레이어와 교전(플레이어 순서, 남은 사람)
       · 부착물/의무 정리
       · 남은 플레이어가 있으면 계속, 없으면 Lose()
메인 음모 임계치 도달 / 마지막 빌런 격파 → 지금처럼 공동 패배·승리
```

- **탈락한 플레이어**는 빌런 활성화·조우 배분 대상에서 제외한다(루프에서 `if (p.Defeated) continue;`).
- 2핸드 솔로이므로 "탈락 후 남은 한 명으로 계속" 이 UX상 의미 있는지 8장의 결정 항목(D-2)으로 올린다.

### 3.9 카드 소유권 · 고유 · 1장 제한

| 함수 | 현재 | 변경 |
|---|---|---|
| `InPlayByCode(code)` (PlayerActions.cs:195) | `Play`만 | **플레이어별 판정용**(Active 기준) 유지 + 전체 판정용 `InPlayByCodeAnyPlayer` 추가 |
| `PlayBlockReason` — `MaxOnePerPlayer` | 전역 1장 | Active 기준 1장 (자동) |
| `PlayBlockReason` — `Unique` | `DuplicateUniqueInPlay`가 `Play` 스캔 | **`AllPlay`(모든 플레이어) 스캔**으로 수정 |
| `RestrictedInPlayCount` | `Play` + `Identity.Attachments` | Active 기준 (자동) |
| `AllyCount` / `AllyLimit` | `Play` | Active 기준 (자동) |
| `IsRemovableAttachment`, `AttachmentRequirement` | `Play`/`Identity` | Active 기준 (자동) |

`AllPlay` = `Players.SelectMany(p => p.Play)` + 각 `Identity`. "모든 캐릭터", "각 플레이어의 동료", "고유" 판정에 쓴다.

### 3.10 조우 덱 구성 (영웅 2명)

`CardDatabase.BuildEncounter`(Core.cs:581)는 **영웅 1명의 의무 카드**만 넣는다. 2인은:

- `BuildEncounter(scenario, module, IList<HeroDeckInfo> heroes, difficulty)` 오버로드 추가 → **두 영웅의 의무 카드 2장** 포함.
- 네메시스 세트: `NemesisSet(heroKey)`(Core.cs:529)를 **영웅별로 두 벌** `SetAside`에 넣는다. `01190 과거의 그림자`("Reveal your set-aside nemesis")가 "자기 것"을 찾도록 `ResolveTreachery`에서 `Active.HeroDef`의 네메시스를 고르게 한다.
- 캠페인 카드(레드 스컬)는 영웅별 진행도에 묶여 있으므로 3.11 참조.

### 3.11 시나리오별 판정표

| 시나리오 | 2인 판정 | 근거 / 필요한 작업 |
|---|---|---|
| 라이노 · 클로 · 울트론 · 모듈러 | **지원** | 스케일링만. 울트론의 "각 플레이어가 드론" 계열은 플레이어 루프(01137b·01138a·01139a·01144·01148) |
| 그린 고블린(위험한 사업 / 뮤타젠) | **지원** | 악명 `[per_hero]2 ×2`(H11), "각 플레이어에게 피해/조우 카드"(02001b~02003b, 02015·02016), `02017` "player order" |
| 렉킹 크루 | **지원** | 활성 빌런이 플레이어 수만큼 활성화. 메인 음모 임계치는 다른 시나리오와 같이 ×2(원작 1B = 플레이어당 6). 부가 음모 4장의 "위협 10 이상" 강타자 임계와 3만 남기는 규칙은 **고정값**(비례 없음). `인질`(07005 등)은 활성 빌런 음모에 붙으므로 그대로 |
| 레드 스컬의 부상 (캠페인 5종) | **조건부 — 8장 D-1** | 시나리오 자체는 지원 가능. **캠페인 저장**이 `CampaignSave`(Progress.cs:101) 하나에 `Hp`·`Upgrades`·`Obligations`·`Allies`·`Snapshots`를 담고 `HeroKey`로 찾는다 → 2인은 영웅별 저장 구조가 필요 |
| 과거와 미래의 캉 | **조건부 — 8장 D-3 (가장 큰 예외)** | 현재 구현이 코드 주석에 **"캉 (솔로 규칙)"**이라고 명시되어 있다(V192Kang.cs:9). 원작 2인은 **플레이어마다 다른 시간대(지역)** 에서 각자의 캉 (II)와 싸운다. 지역 2개 동시 진행(지역별 음모·빌런·조우 덱)은 v2.0 범위에서 큰 작업 → **제외 또는 "지역 1개 공유" 단순화** 결정 필요 |
| 표준/전문가 조우 세트 | 지원 | `_expert` 세트 포함 규칙 동일 |

### 3.13 캠페인 팩 동봉 영웅 자동 해금 (사용자 확정 규칙 · 2026-12-03)

> **"캠페인 팩에 같이 들어있는 영웅들은 캠페인팩 열릴 때 같이 열리는 게 룰이야 앞으로도 반영해줘"** — 사용자 확정.

| 항목 | 규칙 |
|---|---|
| 트리거 | 캠페인의 **첫 시나리오가 해금되는 순간**(레드 스컬의 부상 = `crossbones`) |
| 함께 열리는 영웅 | 레드 스컬의 부상 → **호크아이(`hawkeye`) · 스파이더우먼(`spider-woman`)** |
| 저장 정합성 | 세이브를 불러올 때 `crossbones` 가 해금되어 있는데 두 영웅이 잠겨 있으면 **자동으로 해금**하고 다시 저장한다(`ReconciledOnLoad`) |
| 보상 로직과의 관계 | 동봉 영웅은 자동 해금되므로 `LockedWave2Heroes()` 에서 빠진다 → 레드 스컬 익스 클리어 택1 보상은 **별도 영웅 팩 4종(앤트맨·와스프·퀵실버·스칼렛 위치)** 에서 고른다. `Wave2ChoicePacks` 는 그대로 두고 `LockedWave2Heroes()` 가 잠긴 영웅만 돌려주는 성질로 자연히 정리된다 |
| 앞으로의 캠페인 팩 | `Progress.CampaignBundledHeroes`(키 = 캠페인의 첫 시나리오, 값 = 동봉 영웅 배열)에 **한 줄만 추가**하면 해금·로드 정합성·보상 풀이 모두 따라온다 |

**구현 위치**: `Progress.cs` `CampaignBundledHeroes` · `UnlockCampaignBundledHeroes()` · `ApplyVictory`(해금 루프 뒤) · `UnlockEligibleScenarios()` · `ProgressStore.Load()`.
**테스트**: `DuoCardTests.cs` `CampaignBundledHeroTests()` — ① 캠페인 해금 → 두 영웅 자동 해금 ② 캠페인이 잠겨 있으면 잠김 ③ 세이브 로드 정합성(+`ReconciledOnLoad`) ④ 택1 보상 후보가 4종만 남는다.

### 3.12 파일별 변경 목록 (엔진)

| 파일 | 줄 수 | 변경 성격 | 플레이어 경계를 넘는 지점(사람이 판단) |
|---|---|---|---|
| **Players.cs** (신규) | ~400 | `PlayerState` 전체 | — |
| `Game.cs` | 2,266 | 필드→프로퍼티, `NewGame(setup)` 2인 셋업, `MainSchemeMax×2`, `VillainDefeated/AdvanceVillain` HP×2, `DefeatPlayer`, `AllPlay`, `RecalcIdentity` | `NewGame`, `RunScenarioSetup`, `DrawToHand/DiscardFromHand`(Active 확인), `DealDamage`(피해자→플레이어 판정), `AdvanceMainScheme`, `Win/Lose` |
| `PlayerActions.cs` | 2,910 | `PlayTxn`→플레이어 전체 스냅샷, `PlayCard`(소유자 확인), `FlipForm`, `Recover`, `HeroBasicAttack/Thwart`, `AllyAttack/Thwart`, `ActivateCard` | `SnapshotPlay/RestorePlay`, `DuplicateUniqueInPlay`, `BuildPaymentOptions`(그 플레이어 손패만) |
| `VillainPhase.cs` | 1,206 | **빌런 활성화 루프**, 조우 배분 루프, `EndOfVillainPhase` 플레이어별 초기화, `ClearBoostState` 위치 | `RunVillainPhase`, `VillainActivation`, `AttackPlayer/Core`, `MinionActivation/Attack`, `EndOfPlayerPhase` |
| `Encounter.cs` | 1,407 | `RevealEncounterCard/ResolveEncounter/PutMinion/AttachEncounter/ResolveTreachery/ResolveObligation/AssignDamage`에 대상 플레이어 | `PutMinion`(교전 상대), `AttachEncounter`(부착 대상), `AssignDamage`(13 호출) |
| `Wave1.cs` | 2,107 | 그린 고블린 계열 `각 플레이어`, `02045`(H9), `02010`, 위험한 사업 H3·H11 | `OnWave1SideSchemeEnter`, `DealDamage` 인근 |
| `Wave1B.cs` | 2,178 | 토르·닥터 스트레인지·블랙 위도우·헐크의 "페이즈 1회" 플래그, 01130 휠윈드 "각 히어로" | `Wave1BEndOfPlayerPhase`, `OfferWave1B*` 반응 목록 |
| `Wave2.cs` / `Wave2Cards.cs` | 939 / 1,250 | 레드 스컬 "각 플레이어에게 조우 카드", `04071`(H10), `04055`, 캠페인 | `Wave2OnVillainRevealed`, `OnWave2SideSchemeEnter` |
| `WreckingCrew.cs` | 873 | 크루 빌런 페이즈 루프, HP×2, 조우 배분 | `RunWreckingCrewVillainPhase`, `CrewVillainActivation`, `AddCrewThreat` |
| `V192.cs`, `V192Cards.cs`, `V192Extra.cs`, `V192Kang.cs` | 506·1,104·218·564 | 3면 변신 상태를 `PlayerState`로, 캉은 3.11 결정에 따름 | `ChangeHeroForm*`, `SetupKangStages` |
| `V193.cs`, `V194.cs`, `Progress.cs`, `Deck.cs`, `Core.cs`, `Ui.cs` | — | `GameSetup`에 `HeroKey2`·`CustomDeck2`·`PlayerCount`, `IUi` 확장, 캠페인 저장(조건부) | `GameSetup`, `BuildEncounter`, `IUi` |
| `Reactions.cs` | 195 | 반응 창은 Active 기준으로 자동 동작. 창에 **어느 플레이어의 카드인지**만 표시 | `RunReactions` |

---

## 4. `cards.json` 918장 전수 조사

### 4.1 조사 방법 (재현 가능)

`text`·`textEn`·`boostText` 세 필드를 **모두** 대상으로 정규식 검색하고, **영문 원문과 한국어 번역의 합집합**을 쓴다(한쪽만 번역이 빠진 카드가 있어 단일 언어 검색은 누락된다 — 실제로 `04112b`·`04113b`는 한국어에만 `각 플레이어`, `04096b`는 영문에만 `each player`가 있다).

```
python3 - <<'PY'
import json,re
cards=json.load(open('MarvelChampionsPC.Engine/Data/cards.json',encoding='utf-8'))['cards']
t=lambda c:(c.get('textEn') or '')+' '+(c.get('text') or '')+' '+(c.get('boostText') or '')
# 각 분류는 (영문 정규식 | 한국어 문자열)의 합집합
PY
```

### 4.2 총계

| 측정 | 값 |
|---|---|
| 전체 카드 | 918 |
| 본문에 "플레이어"가 나오는 카드(상위 집합) | **188장** (20.5%) |
| **다인 관련 8분류에 걸리는 카드(중복 제거)** | **136장** (14.8%) |
| 카테고리 언급 합계(중복 포함) | **165건** (1개 분류 107장 + 2개 분류 29장) |
| `[per_hero]` 아이콘 | 16장 (영문 본문 16 + 한국어 본문 4 = 표기 20회: 04045·04055·04064·04071) |
| 엔진에 카드 코드가 등장(구현 흔적 있음) | 116장 |
| 엔진에 코드 참조 없음 | **20장**(메인 음모 19 + 부가 음모 1: `08027`) |

### 4.3 분류 정의와 장수

| # | 분류 | 판정 규칙 | 장수 | 2인에서 필요한 처리 |
|---|---|---|---|---|
| **A** | 각 플레이어 (each player) | `each player` \| `각 플레이어` | **59** | 플레이어 순서 루프. 대상은 각자 |
| **B** | 각 히어로 (each hero) | `each hero` \| `각 히어로` | **4** | 플레이어(히어로 형태) 루프 |
| **C** | 다른 히어로 (each other hero) | `each other hero` | **1** (`01130`) | "나를 제외한 다른 히어로" — 2인에서 정확히 1명 |
| **D** | 아무 플레이어 (any player) | `any player` \| `아무 플레이어` | **21** | "지정한 플레이어의 조종으로" — 원하는 플레이어 선택 UI |
| **E** | 플레이어당 최대 1장 | `Max 1 per player` \| `플레이어당 최대 1장` | **36** | 플레이어별 1장(자동) |
| **F** | 선 플레이어 (first player) | `first player` \| `첫 번째 플레이어` | **15** | `FirstPlayerIndex` 신규 |
| **G** | 플레이어 선택 (choose a player / that player) | `choose a player` \| `that player …` | **13** | 선택 대상 UI + 그 플레이어 Active |
| **H** | 인원 비례 수치 (`[per_hero]`) | `[per_hero]` | **16** | `× PlayerCount` |
| 참고1 | "플레이어들이 패배" | `players lose` | 21 | **변경 없음**(공동 패배) |
| 참고2 | 교전 상대 지정 | `engaged with (first player\|that player\|them\|each player\|you)` | 68 | 하수인 교전 상대 필요(3.6) |
| 참고3 | 동료 한도 변경 | `ally limit` \| `동료 제한` | 4 | 플레이어별 한도에 가산 (`01073` +1, `03024`·`04021` 조건부 +1, `12014` 한도 미포함) |
| 참고4 | "당신이 조종하는" | `you control` \| `당신이 조종하는` | 49 | Active 기준(자동) |

**교집합**: A~H 중 2개에 걸리는 카드 29장(대부분 `E`+`D`, `H`+`A`). 부록 A에 전체 목록과 카드별 소속을 적었다.

### 4.4 `[per_hero]` 16장 — 현재 구현 상태

이 16장은 **1인에서도 값이 틀리면 바로 보이는** 카드라서 우선순위가 가장 높다.

| 코드 | 이름 | 인쇄값 | 현재 엔진 | 2인 필요 |
|---|---|---|---|---|
| 01107 | 부수고 털고 | 위협 +1 | `Encounter.cs:461` 하드코딩 목록 → +1 | ×2 |
| 01109 | 폭탄 소동 | 위협 +1 | 〃 | ×2 |
| 01125 | 방어 네트워크 | 위협 +1 | 〃 | ×2 |
| 01126 | 불법 무기 공장 | 위협 +1 | 〃 | ×2 |
| 01161 | 개인적 도전 | 위협 +1 | 〃 | ×2 |
| 01171 | 임박한 과부하 | 위협 +1 | 〃 | ×2 |
| 01176 | 프시케-마그니트론 | 위협 +1 | 〃 | ×2 |
| 02010 | 오스코프 제조 공장 | 위협 +1 | `Wave1.cs` `+ PlayerCount` (노먼 면) — v1.9.14 | ×2 |
| 04055 | 바이퍼의 야망 | 위협 +1 | `Wave2Cards.cs` `+ PlayerCount` — v1.9.14 | ×2 |
| 04045 | 스파이더맨(동료) | 위협 -3 | `Wave2Cards.cs:408` -3 | -6 |
| 02045 | 전기 충격 요법 | 카드 1장 버리기 | `Wave1.cs` `i < PlayerCount` — v1.9.14 | `i < 2` |
| 04071 | 몰린 직원들 | 카드 1장 + 아이콘당 위협 1 | **v1.9.14 완료** — `OnWave2SideSchemeEnter` · 이 카드에 위협 | 1×N + 대상 음모 수정 |
| 08027 | 고용된 살인자 | 위협 +1 | **v1.9.14 구현** — `+ PlayerCount` | 신규 + ×2 |
| 02004 | 적대적 인수 | 악명 1 | `OnRiskyBusinessStageCompleted` — `AddInfamy(PlayerCount)` (v1.9.14) | ×2 |
| 02006a | 범죄 조직 | 악명 2 (셋업) | `2 * PlayerCount` — v1.9.14 | 4 |
| 04064 | 크로스본즈의 기관총 | 탄약 2 | `defaultCounters=2` → `InitEntryCounters` | 4 |

### 4.5 조사 중 발견한 **기존 결함 후보** (단일 플레이 동작에 영향 — 8장 결정)

| # | 카드/코드 | 증상 | 근거 | 제안 |
|---|---|---|---|---|
| **B1** | `01128 악의 지배자들`, `01151 습격` | `[per_hero]`가 **없는** 카드인데 `Encounter.cs:462~464` 목록에 들어 있어 **1인에서 위협 +1이 더 붙는다** | 두 카드의 `textEn`에 `[per_hero]` 없음, `baseThreat` 3 | 목록에서 제거(단일 동작 변경 → 사용자 확인 필요) |
| **B2** | `04071 몰린 직원들` | 인쇄값은 `[per_hero] 1`인데 **2장**을 버리고, 위협을 **메인 음모**에 놓는다(카드는 부가 음모) | `Wave2Cards.cs:675~690` | 1장으로 고치고 위협 대상 수정 |
| **B3** | `08027 고용된 살인자` | 공개 효과(위협 +1)가 **아예 구현되지 않음** | 엔진에 `08027` 문자열 0회 | v2.0에서 신규 구현 |
| **B4** | `02004 적대적 인수` / `02006a 범죄 조직` | `[per_hero]` 미적용 여부 확인 필요(스테이지 완료 시 악명 1) | `Wave1.cs` 위험한 사업 구간 | 1인 값이 맞는지 테스트로 고정 |

> **v1.9.14 에서 B1~B4 모두 수정 완료(2026-12-03).** 1인 값이 바뀐 것은 B1(01128 위협 3 · 01151 위협 5)과 B2·B3 이고, B4 는 1인 값이 이미 인쇄값과 같아 동작 변화 없이 `PlayerCount` 로 명시만 했다. 테스트 2,029 → 2,059. 이 상태가 **1인용 회귀 기준선**(8.1 D-5)이다.
> 수정 내용: B1 `Encounter.cs` `PutSideScheme` 목록 정리 · B2 `Wave2Cards.cs` `OnWave2SideSchemeEnter` 로 이동(1장 · 이 카드에 위협) · B3 08027 목록 추가 · B4 `AddInfamy(PlayerCount)` · `2 * PlayerCount`. 덤으로 02010·02045 도 `PlayerCount` 로 정렬.

### 4.6 카드별 테스트 대상 확정

v2.0 Phase 3에서 **136장 각각에 1개 이상의 타겟 테스트**를 요구한다. "1개 이상"을 사람이 세지 않도록, 테스트 코드가 **카드 데이터를 훑어 목록을 스스로 만들고**(4.1의 규칙을 C#으로 이식) 커버리지를 강제한다(6.5).

---

## 5. UI 변경 범위 (`Ui/` 전수 확인)

### 5.1 화면 구조 (권장안)

지금 레이아웃은 **상단 바 / 본문(좌: 영웅 패널, 우: 보드 패널) / 손패 행 / 하단 바**의 4행이다(`MainWindow.BuildLayout`, MainWindow.cs:195).

```
┌───────────────────────────────────────────────────────────────┐
│ 라운드 3   플레이어 페이즈   [◀ P1 ●  P2 ○ ▶]   [🧪][로그][메뉴] │  ← 상단 바 가운데에 전환 탭
├───────────────┬───────────────────────────────────────────────┤
│ 영웅 패널      │ 보드 패널 (공유)                               │
│ (전환 대상)    │  빌런 · 메인 음모 · 부가 음모 · 하수인          │  ← 항상 공유. 매트 전환과 무관
│ 아이덴티티     │ ─────────────────────────────                 │
│ 능력 버튼      │ 플레이 영역 (전환 대상 플레이어의 동료/업그레이드)│
├───────────────┴───────────────────────────────────────────────┤
│ 손패 (전환 대상 플레이어의 손패)                                 │
└───────────────────────────────────────────────────────────────┘
```

- **공유**: 빌런·메인 음모·부가 음모·하수인 줄(`RefreshBoard`의 상단부), 라운드/페이즈 표시, 로그.
- **전환 대상**: 영웅 패널(`RefreshHero`), 능력 버튼(`AbilityButtons`), 플레이 영역(`BuildPlayZones`/`BuildZoneRow`), 손패(`RefreshHand`), 덱/버린 더미 버튼(`RefreshPileButtons`).
- **요약 바 없음**(확정 사항). 대신 탭 라벨에 **숫자만** 병기하는 안을 제안한다 → `P1 12♥ 5장 │ P2 9♥ 4장`. (8장 D-4)

### 5.2 전환 UX

| 요소 | 설계 |
|---|---|
| 화살표 | 상단 바 가운데에 `◀` / `▶` 버튼. 현재 매트 번호와 활성 표시(`●` = 지금 행동 중) |
| 키보드 | `←` / `→` (현재 `OnKey`는 `F9`·`Esc`만 쓰므로 충돌 없음, MainWindow.cs:4200) |
| 전환 연출 | 기존 `_screenShift`(TranslateTransform) + `AnimateShift`(MainWindow.cs:2018) 재사용 — 좌우로 밀리는 150ms |
| **자동 전환** | 아래 표의 이벤트가 **다른 플레이어**를 가리키면 자동으로 그 매트로 이동. 단, 방어·반응 창이 떠 있는 동안에는 **사용자가 화살표로 자유롭게 오갈 수 있다**(자동 전환이 잠금이 되면 안 됨) |
| 자동 복귀 | 이벤트가 끝나면 **직전에 보던 매트로 되돌리지 않는다**(마지막으로 본 매트 유지). 단, 턴 종료 시에는 다음 플레이어 매트로 넘어간다 |

**자동 전환 트리거 표**

| 엔진 이벤트 | 전환 대상 | 근거 |
|---|---|---|
| 빌런/하수인 활성화 시작 | 활성화 대상 플레이어 | VillainPhase.cs:380, 980 |
| 방어 선택 창 | 피격 플레이어 | VillainPhase.cs:644 |
| 난입/반응 창 | 그 카드를 가진 플레이어 | Reactions.cs |
| 결제 창 | 결제하는 플레이어 | `PaymentRequest` |
| 조우 카드 공개·해결 | 그 카드를 받은 플레이어 | Encounter.cs:30 |
| 손패에서 선택/버리기 | 그 플레이어 | `ChoicePrompt.Mode == TargetHand` |
| 턴 종료 | 다음 플레이어 | 3.3 |
| 조우 단계 "각 플레이어 1장" 배분 | 배분 순서대로 | 3.5 |

### 5.3 파일 · 함수별 변경 목록

> **2026-12-04 실제 구현 메모(P4 완료)** — 아래 표는 설계 단계의 계획이다. 실제 구현은 `_viewed` 객체를 따로 두지 않고,
> **그리는 동안에만 `ActiveIndex` 를 보고 있는 플레이어로 잠시 옮겼다 되돌리는 방식**을 썼다(기존 `RefreshHero`·`RefreshBoard`·
> `RefreshHand` 가 쓰는 `Game` 의 호환 프로퍼티를 그대로 살리기 위해). 전환 탭은 상단 바가 아니라 **히어로 패널 맨 위**에 뒀다.
> 실제 변경 목록과 근거는 **9.8** 참고.
| 파일 | 함수/지점 | 변경 |
|---|---|---|
| `MainWindow.cs` (5,466줄) | `BuildLayout`(195) | 상단 바 가운데 `mid` 스택에 전환 탭 추가(`◀ P1 P2 ▶`). `_content`는 그대로 |
| 〃 | `Refresh`(585) | `_game.ViewerIndex` 기준으로 그리도록. `RefreshHero`·`BuildPlayZones`·`RefreshHand` 호출부는 그대로(내부가 Viewer를 읽음) |
| 〃 | `RefreshHero`(879) | `_game.HeroDef` → `_viewed.HeroDef` (Active와 무관하게 **보고 있는** 플레이어) |
| 〃 | `AbilityButtons`(1082), `OnScientistClick`(1141) | 능력 버튼의 `Used` 표시를 **각 플레이어의 플래그**에서 읽기 |
| 〃 | `RefreshBoard`(1167) | 빌런·음모·하수인은 공유(그대로). 하수인 카드에 **교전 플레이어 표식**(P1/P2 작은 배지) |
| 〃 | `BuildPlayZones`(1549), `BuildZoneRow`(1663) | `_game.Play` → `_viewed.Play` |
| 〃 | `RefreshHand`(1912) | `_game.Hand` → `_viewed.Hand` |
| 〃 | `RefreshPileButtons`(3530), `BuildPayBar`(380), `BuildChoiceBar`(414) | 라벨에 플레이어 표시(`P2 덱 (34)`) |
| 〃 | `ShowMulligan`(512) | **멀리건을 두 번** 받는다(P1 → P2). 각 6장 |
| 〃 | `_btnEnd`(1020) | `턴 종료` → 마지막 플레이어면 `적군 턴!` |
| 〃 | `OnKey`(4200) | `←`/`→` 매트 전환 추가 |
| 〃 | `Choose`(2492), `Pay`(2540) | `prompt.PlayerIndex`/`request.PlayerIndex`가 있으면 자동 전환 후 창 표시 |
| `Menu.cs` (1,603줄) | `ShowGameSetup`(448) | **영웅 1 · 영웅 2 선택**(같은 영웅 중복 불가), **덱 1 · 덱 2 선택** |
| 〃 | `EnsureSetupValid`(669) | `HeroKey2` 유효성(해금·캠페인) 별도 검사 |
| 〃 | `HeroPickCard`(721) | 카드에 "P1 / P2 / 둘 다 아님" 3-상태 |
| 〃 | `GoDeckSetup`(1017), `SelectTopDeckByDefault`(1034) | 덱 편성 진입 시 **어느 플레이어의 덱인지** 전달 |
| `DeckBuilder.cs` (1,691줄) | `_deck.HeroKey` 기반 | 구조 변경 불필요(덱은 이미 영웅별). 진입점에 플레이어 라벨만 |
| `Dialogs2.cs` (935줄) | `ShowCardPile`(766) | `_game.Deck`/`Discard` → `_viewed`의 더미. 두 플레이어 더미를 탭으로 |
| `CardHover.cs` (327줄) | `LiveGame`(42), 263행 | **보고 있는 플레이어** 기준으로 수치 계산(`HeroAtk` 등). 카드 상세의 "지금 값"이 P2 매트에서 P2 기준이어야 함 |
| `TestMode.cs` (378줄) | 상태 부여 버튼(85~88) | P1/P2 선택해서 상태·체력·위협 조작 |
| `Chrome.cs`/`Theme.cs`/`Widgets.cs`/`CardView.cs`/`RichText.cs`/`Audio.cs` | — | 변경 없음(단, `CardView`가 교전 플레이어 배지를 그릴 수 있게 옵션 1개) |
| `StubUi.cs` (테스트) | `IUi` 구현 | `FocusPlayer` 추가(빈 구현) |

### 5.4 엔진 ↔ UI 계약 확장

```csharp
// Ui.cs
public interface IUi
{
    … 기존 …
    /// <summary>화면에 보여 줄 플레이어 매트(0-based). 1인에서는 항상 0.</summary>
    void FocusPlayer(int index);
}

public sealed class ChoicePrompt
{
    … 기존 …
    /// <summary>이 창의 주인 — 이 플레이어의 매트로 자동 전환한다.</summary>
    public int PlayerIndex { get; set; } = 0;
    public string PlayerLabel { get; set; } = "";
}

public sealed class PaymentRequest
{
    … 기존 …
    public int PlayerIndex { get; set; } = 0;
}
```

- `FocusPlayer`는 **`StubUi`에서 빈 구현**이므로 기존 테스트에 영향이 없다.
- 엔진은 `Choose(p)`/`Pay(r)` 직전에 `p.PlayerIndex`를 채우고, UI가 스스로 전환한다(엔진은 화면을 모른다).

### 5.5 메뉴 · 셋업 화면

**타이틀 진입 — `START GAME` 옆에 `SOLO` / `DUO` 두 줄 (8.1 D-9, 확정)**

````
    ┌───────────────┐
    │  START GAME   │   ← 지금 타이틀의 그 버튼
    └───────────────┘
        SOLO        ← 누르면 이 버튼 오른쪽에 세로 두 줄로 펼쳐진다
        DUO
````

- `Menu.cs` 의 타이틀 화면(`ShowTitle`)에서 `START GAME` 클릭 시 **같은 자리 옆에 두 줄**을 펼치고
  `SOLO` → `PlayerCount = 1`, `DUO` → `PlayerCount = 2` 로 셋업 화면에 넘긴다.
- 시나리오 선택창(`ShowGameSetup`)에는 **1인/2인 토글을 두지 않는다** — 타이틀에서 이미 골랐으므로
  셋업 화면은 "영웅 1·2와 덱 1·2"만 다르게 보여 준다(듀오일 때만 P2 줄이 나타남).
- `DUO` 를 골랐을 때는 진행도 저장/캠페인 표시에 **1P(먼저 고른 영웅) 기준**이라는 안내를 한 줄 둔다(D-1).
- 키보드: `↑`/`↓` 로 SOLO/DUO 를 오가고 `Enter` 로 결정, `Esc` 로 접기.

- `GameSetup`에 `int PlayerCount = 1`, `string HeroKey2`, `List<string> CustomDeck2`, `string CustomDeckName2` 추가.
- 2인일 때 영웅 카드가 두 줄(P1 / P2)로 나뉘고, 같은 영웅은 두 번 선택 불가.
- **캠페인 시나리오**는 2인에서도 지원한다(8.1 D-1 확정) — 진행도는 1P 기준.
- `Progress.IsHeroUnlocked`·`IsCampaignScenarioOpen`를 **두 영웅 모두** 검사.

### 5.6 카드 상세 · 툴팁

`CardHover`는 `LiveGame`을 통해 "지금 값"을 계산한다(아이언맨 손패 수, 방어력 보정 등). 2인에서는 **보고 있는 플레이어** 기준이어야 하므로 `CardHover.ViewerIndex`를 추가하고 `LiveGame.Players[viewer]`의 값을 읽는다. 잘못 두면 P2 매트에서 P1의 공격력이 표시된다.

### 5.7 테스트 모드(F9)

- 패널 상단에 `P1 / P2` 토글 → 상태이상·피해·위협·카드 꺼내기를 그 플레이어에 적용.
- "빌런 페이즈 즉시 실행", "조우 카드 1장 공개(대상 P1/P2)" 버튼을 추가하면 카드 검증이 빨라진다.

### 5.8 실기 확인 체크리스트 (사람이 눈으로 볼 것)

1. 셋업: 2인 선택 → 영웅 2명·덱 2개 → 시작 손패가 **각 6장**
2. 빌런 HP·메인 음모 임계치가 **2배**로 표시(`14 / 28` 형태)
3. `◀ ▶`로 매트가 밀리며 전환되고, 상단 탭의 `●`가 활성 플레이어를 가리킴
4. P1 턴 종료 → **자동으로 P2 매트**로 이동, P1 카드가 클릭 불가
5. 빌런이 P2를 공격할 때 **자동으로 P2 매트**로 이동하고, 방어 창에 P2 손패만 보임
6. 조우 카드가 P2에게 배분되면 P2 매트로 이동, 하수인이 **P2와 교전**으로 표시
7. P2 손패 카드가 P1 매트에서는 보이지 않음(전환해야 보임)
8. 조우 단계에서 **두 장**(각 1장)이 배분되고, P1 → P2 순서로 공개
9. 라운드가 끝나면 선 플레이어 토큰이 **P2로 이동**, 다음 라운드는 P2부터
10. 로그에 "플레이어 2"가 구분되어 남음

---

## 6. 검증 프로세스 & 테스트 게이트

### 6.1 원칙 — 왜 풀게임 봇 자동 완주를 쓰지 않는가

- **실행 시간**: 지금 테스트 2,059개가 수 초에 끝난다(StubUi의 `Pause`가 즉시 통과). 봇 완주는 60라운드×시나리오 12종×영웅 17명으로 폭발한다.
- **실패 원인 분해 불가**: 완주 실패는 "어느 규칙이 틀렸는지"를 알려주지 않는다. 카드 1장 타겟 테스트는 실패 지점이 곧 원인이다.
- **대신**: ① **회귀**(기존 2,059) ② **룰 단위**(2인 기본 68개) ③ **카드 단위**(136장)의 3층으로 나눈다. 각 층은 "왜 실패했는지"가 이름에 들어 있다.

### 6.2 게이트 구조

| 게이트 | 내용 | 통과 기준 |
|---|---|---|
| **G0** | 빌드 | `sh build_check.sh` 컴파일 오류 0 (엔진 + WPF) |
| **G1** | 기존 회귀 | **2,059 통과 / 0 실패** (테스트 이름·개수 변경 금지) |
| **G2** | 1인 동일성 | 같은 시드로 1인 게임 12시나리오 스모크 → **로그·최종 상태·라운드별 해시 동일** (`golden_solo_check.sh`) |
| **G3** | 2인 기본 룰 | 6.4의 **68개 전부 통과** |
| **G4** | 다인 카드 커버리지 | 4.3의 8분류 카드 **136/136**에 타겟 테스트 존재 + 각 테스트 통과 |
| **G5** | UI 정적 검사 | `verify_ui_v2000.py` — 전환 탭·자동 전환·2인 셋업·셋업 배선 존재 확인 + **모든 ScrollViewer 스크롤바 0건** + P5(캉 시간대 줄·캠페인 1P 저장) (2026-12-04 P5에서 확장·통과) |

### 6.3 구현 로드맵 (Phase별 — 2026-12-03 사용자 확정 순서로 개정)

| Phase | 작업 | 산출물 | 게이트 | 상태 |
|---|---|---|---|---|
| **P0. 안전망** | 기준선 고정: 2,059 실행 기록, 1인 골든 해시 12종 생성 | `build/golden_solo.json` · `golden_solo_check.sh` · `compare_golden_solo.py` | G0·G1·G2 | **완료** (2026-12-03) |
| **P1. 구조 분리** | `Players.cs` 신설, 호환 프로퍼티, `PlayTxn` 플레이어별 확장, `PlayerCount = 1` 고정. **기능 변화 0** | 엔진 리팩터 | G0·G1·G2 | **완료** (2026-12-03 · 2,059/2,059 · 12/12) |
| **P2. 엔진 2인 기본 룰 (UI 없음)** | `PlayerCount = 2` 허용, 턴 구조·빌런 활성화 루프·조우 배분·스케일링·선 플레이어·탈락. **화면(`Ui/*.cs`)은 1인용 그대로** | 엔진 규칙 | G1·G2·G3(68개) | **완료** (2026-12-03 · 2,140/2,140 · 골든 12/12 · 듀오 68 ID/81 검사 · 2인 스모크 12/12) |
| **P3. 다인 카드 136장 이식** | 4.3의 136장을 분류 순서(A→H)로. 카드마다 테스트 1개. **여기까지 1인플 무손상 확인**(골든 기준선은 01057 수정·`최대 1장` 플래그 보정 2건만 재생성) | 엔진 규칙 + 카드 테스트 | G4 (136/136) | **완료** (2026-12-04 · 2,317/2,317 · 136/136 커버리지+통과 · 골든 12/12 · 2인 스모크 12/12) |
| **P4. 화살표 전환 UI** | 매트 1↔2 화살표·비활성 핸드 어둡게·빌런 페이즈 전환 제한·자동 전환·교차 방어 화살표 하이라이트·타이틀 SOLO/DUO | v2.0-alpha | G5 + 실기 체크 1~10 | **완료** (2026-12-04 · 2,345/2,345 · 골든 12/12 · 2인 60라운드 스모크 3시드 0예외 · G5 통과) |
| **P5. 캠페인 · 캉 · 크루** | 레드 스컬 2인 캠페인(1P 기준 저장), 캉 시간대 분리(원작 룰), 렉킹 크루 2인 루프 | v2.0 | 전 게이트 + 시나리오 12종 2인 스모크 | **완료** (2026-12-04 · 2,417/2,417 · 골든 12/12 · 12시나리오 × 9시드 0예외(캉 시간대 분리 구간 포함) · G5 확장 통과 · v2.0.0 배포 zip) |

> **순서를 바꾼 이유(사용자 확정)**: 엔진을 2인으로 고치면서 화면까지 같이 건드리면, 1인플이 깨졌을 때
> *"엔진 문제인지 화면 문제인지"* 구분이 안 된다. 그래서 **화면은 마지막에 얹기로** 했고,
> P2·P3 가 끝나는 시점에 **1인플 2,059 + 골든 해시가 그대로 통과하는지**를 먼저 확인한다.
> 카드 136장의 "각 플레이어 / 다른 플레이어" 효과를 짜려면 `Players`·선 플레이어 같은 2인 뼈대가 먼저 있어야 하므로
> 2인 기본 룰 → 카드 이식 → UI 순서가 자연스럽다.

**Phase별 정량 게이트 요약**

- P1 완료 조건: 동작 변경이 없다는 증명 → 1인 골든 해시 12/12 동일 + 2,059/2,059 통과. **달성**
- P2 완료 조건: 68/68 + 2인 엔진 테스트 + **1인 2,059 / 골든 12/12 재확인**
- P3 완료 조건: 136/136 카버리지 + 136/136 통과 + `CardRulesValidationTests`(기존 카드 규칙) 그대로 통과 + **1인 무손상 재확인**
- P4 완료 조건: G5 정적 검사 + 실기 체크 10/10 + **2인에서 60라운드 스모크 3시드**(예외 0건, 승패는 묻지 않음)
- P5 완료 조건: 전 게이트 + 시나리오 12종 × 2인 스모크(1시드씩) → **달성**(9시드까지 확인, 캉은 시간대 분리부터 시작)

### 6.4 2인 기본 룰 테스트 목록 (68개)

새 파일 `DuoBaseRuleTests.cs` — 기존 `Program.cs`의 `Check(bool, string)` 하네스를 그대로 쓴다. 새 헬퍼: `NewDuo(ui, scenario, diff, module, hero1, hero2, seed)`.

**A. 셋업 · 스케일링 (T01~T12)**
| ID | 이름 | 검증 내용 |
|---|---|---|
| T01 | 빌런 HP 2배 | 라이노 I: 14 → 28 |
| T02 | 빌런 단계 전환 HP 2배 | `AdvanceVillain` 후 30 |
| T03 | 메인 음모 임계치 2배 | `01097b`: 7 → 14 |
| T04 | 음모 단계 전환 새 임계치 | 2단계도 ×2 |
| T05 | 에스컬레이션 2배 | 1단계 위협 = `Esc×2` |
| T06 | 가속 아이콘은 비례 없음 | `Esc×2 + 1` |
| T07 | per_hero 부가 음모 위협 | `01125`: 2 + 2 = 4 |
| T08 | per_hero 대상이 음모뿐 | 하수인·빌런 체력에는 영향 없음 |
| T09 | 손패·덱 독립 | 각 6장 / 각 40장 |
| T10 | 멀리건 각자 | 두 번, 섞임 없음 |
| T11 | 의무 카드 2장 | 조우 덱에 두 영웅 의무 포함 |
| T12 | 네메시스 두 벌 | `SetAside`에 두 영웅 네메시스 |

**B. 턴 순서 · 선 플레이어 (T13~T20)**
| T13 | 라운드 시작은 선 플레이어 | `ActiveIndex == FirstPlayerIndex` |
| T14 | P1 턴 종료 → P2 턴 | Active가 P2 |
| T15 | P2 턴에 P1 카드 사용 불가 | `PlayCard`가 거부 |
| T16 | 전원 턴 종료 전 빌런 페이즈 없음 | `Phase`가 Player 유지 |
| T17 | 라운드 종료 시 선 플레이어 이동 | 0 → 1 |
| T18 | 2라운드 시작 Active = 새 선 플레이어 | |
| T19 | 페이즈 종료 시 전원 준비 · 손패 충전 | 각자 상한까지 |
| T20 | 손패 상한은 형태별 각자 | P1 히어로 5 / P2 일상 6 |

**C. 빌런 활성화 (T21~T32)**
| T21 | 활성화 횟수 = 플레이어 수 | 2회 |
| T22 | 활성화마다 부스트 1장 | `DrawBoostCards` 2회 |
| T23 | 형태별 공격/암약 | P1 히어로→공격, P2 일상→암약 |
| T24 | 공격 대상은 활성화 중인 플레이어 | P2 피해만 증가 |
| T25 | 방어 창에 그 플레이어 손패만 | `Hand.Any(01003)`가 P2 기준 |
| T26 | P1 동료로 P2 공격 방어 불가 | defenders 비어 있음 |
| T27 | 하수인은 교전 플레이어만 | P1 교전 하수인은 P2를 때리지 않음 |
| T28 | 교전 플레이어가 일상이면 암약 | 위협 증가 |
| T29 | 기절/혼란은 활성화별 1회 | P1 공격에서 소모 → P2 공격은 정상 |
| T30 | 하수인 활성화도 플레이어 순서 | P1 하수인 → P2 하수인 |
| T31 | 렉킹 크루 활성 빌런 루프 | 2회 활성화 |
| T32 | 캉 — 8장 D-3 결정 반영 | (제외 시 테스트 삭제) |

**D. 조우 카드 (T33~T40)**
| T33 | 각 1장 배분 | 총 2장 |
| T34 | 해저드 1개 → 선 2장·다음 1장(원작 RRG 1.8) | 총 3장 |
| T35 | 배분 순서 = 플레이어 순서 | 선 플레이어부터 |
| T36 | 공개·해결 순서 | P1 먼저 한 장씩 |
| T37 | 하수인은 공개한 플레이어와 교전 | `EngagedWith` |
| T38 | "Attach to your identity"는 그 플레이어 | `02048` 등 |
| T39 | per_hero 위협 2배 | 조우 카드 경유 |
| T40 | "각 플레이어" 카드가 두 번 해결 | `01103` 쇼커 → 각 1 피해 |

**E. 방어 · 공격 (T41~T48)**
| T41 | 영웅 방어 | 소진 + 방어력 감소 |
| T42 | 동료 대리 방어 | 자기 동료만, 압살 초과는 자기 영웅 |
| T43 | 압살 초과 피해 대상 | 그 플레이어 |
| T44 | 보복 발동 대상 | 방어한 캐릭터만 |
| T45 | 교차 방어 카드 0장 확인 | 데이터 검사(회귀 방지) |
| T46 | 난입은 그 플레이어 손패에서만 | `01003` |
| T47 | 간접 피해 배분 범위 | 대상 플레이어 캐릭터만 |
| T48 | 피해 방지 카드는 대상 플레이어 것만 | `01017` |

**F. 플레이 제한 · 소유권 (T49~T56)**
| T49 | 카드 소유자만 사용 | |
| T50 | "플레이어당 1장" 각자 1장 | `01057` 두 장 |
| T51 | 고유 카드는 합쳐 1장 | `DuplicateUniqueInPlay`가 AllPlay |
| T52 | 동료 한도 각자 3 | |
| T53 | 헬리캐리어 할인은 그 플레이어만 | |
| T54 | "아무 플레이어" 카드(01057) 지정 | |
| T55 | `01071 메이크 더 콜` 다른 플레이어 버린 더미 | |
| T56 | 제한 카드 각자 2장 | |

**G. 탈락 · 승패 (T57~T62)**
| T57 | 한 명 쓰러지면 탈락 | `Defeated`, 필드 정리 |
| T58 | 남은 한 명으로 계속 | 게임 미종료 |
| T59 | 전원 탈락 → 패배 | |
| T60 | 메인 음모 임계치 → 공동 패배 | |
| T61 | 최종 빌런 격파 → 공동 승리 | |
| T62 | 탈락 플레이어는 배분 대상 제외 | |

**H. 시나리오 특수 (T63~T68)**
| T63 | 울트론: 각 플레이어 드론 | |
| T64 | 위험한 사업: 악명 4로 시작 | `[per_hero]2 ×2` |
| T65 | 뮤타젠: 고블린 교전 각자 | |
| T66 | 졸라: 첫 플레이어 교전 | |
| T67 | 렉킹 크루: 활성 카운터 이동 | |
| T68 | 캠페인 게이트(미지원 시 차단) | |

### 6.5 다인 카드 타겟 테스트 하네스

**구조** — 카드 1장 = 케이스 1개. `CardRulesValidationTests.cs`의 "데이터를 훑어 전수 검사" 방식을 그대로 쓴다.

```csharp
// DuoCardTests.cs
public static partial class Program
{
    private sealed class DuoCase
    {
        public string Code;                 // 카드 코드
        public string Title;                // "A-01103 쇼커: 각 히어로에게 피해 1"
        public Action<Game, StubUi> Arrange;// 2인 게임 준비 + 카드 배치
        public Action<Game, StubUi> Act;    // 효과 실행
        public Func<Game, string> Expect;   // null = 통과, 문자열 = 실패 사유
    }

    private static readonly List<DuoCase> DuoCases = new List<DuoCase>
    {
        new DuoCase {
            Code = "01103", Title = "A-01103 쇼커: 각 히어로에게 피해 1",
            Arrange = (g, ui) => { var d = NewDuo(ui, "klaw", Difficulty.Normal, "under_attack", "spider-man", "captain-marvel");
                                   d.Players[0].Form = Form.Hero; d.Players[1].Form = Form.Hero;
                                   ui.Chooser = p => 0; },
            Act     = (g, ui) => g.PutMinion(g.NewCard("01103")),
            Expect  = g => g.Players[0].Identity.Damage == 1 && g.Players[1].Identity.Damage == 1 ? null
                           : $"P1 {g.Players[0].Identity.Damage} / P2 {g.Players[1].Identity.Damage}"
        },
        // … 136개
    };

    private static void RunDuoCards()
    {
        Section("다인 카드 — 136장 타겟");
        foreach (DuoCase c in DuoCases)
        {
            var ui = new StubUi(); var g = new Game(ui, 4242);
            c.Arrange(g, ui); c.Act(g, ui);
            Check(c.Expect(g) == null, c.Title, c.Expect(g) ?? "");
        }

        // ★ 커버리지 강제 — 카드 데이터에서 목록을 다시 만들어 누락을 잡는다
        var need = MultiplayerAffectedCodes();      // 4.3의 8분류 규칙을 C#으로
        var have = new HashSet<string>(DuoCases.Select(x => x.Code));
        Check(need.Count == 136, "다인 카드 목록 = 136장", need.Count.ToString());
        var missing = need.Where(x => !have.Contains(x)).ToList();
        Check(missing.Count == 0, "다인 카드 전수 커버리지", string.Join(",", missing));
    }
}
```

**`MultiplayerAffectedCodes()`** — 4.1의 정규식을 C#으로 옮긴 것. 카드팩을 추가해 `each player` 카드가 생기면 **자동으로 목록이 늘고 커버리지 테스트가 실패**한다 → 새 카드 등록 시 테스트를 반드시 쓰게 만든다.

**분류 순서(A→H)로 작업하는 이유**: 앞 분류가 뒤 분류의 토대다. A(각 플레이어 루프)가 없으면 G(플레이어 선택) 카드를 검증할 수 없다.

### 6.6 회귀 방지 장치

| 장치 | 내용 |
|---|---|
| **1인 골든 해시** | `build/golden_solo.json`에 12개 (시나리오×영웅×시드)의 **최종 상태 전체**(카드 구역 순서·수치·플래그) + **라운드별 상태 해시** + **로그 해시**와 **전체 로그**를 `/workspace/build/golden_solo.json` · `/workspace/build/golden_solo_logs/*.log` 에 저장. `sh golden_solo_check.sh` 가 재실행→대조하고, 하나라도 다르면 **어느 실행의 몇 라운드에서 갈라졌는지** 출력한다 |
| **테스트 이름 불변** | 기존 `Check(...)` 문구를 절대 고치지 않는다. 실패하면 "어느 규칙이 바뀌었는지"가 이름에 남는다 |
| **프로퍼티 호환** | `Game.Hand` 등이 필드→프로퍼티로 바뀌어도 테스트 코드는 무수정 |
| **`PlayerCount=1` 기본값** | `GameSetup.PlayerCount = 1`, `Players`는 1개로 초기화. 2인은 명시적으로만 |
| **정적 검사** | `verify_ui_v2000.py`: `FocusPlayer` 구현, 상단 탭, `GameSetup.HeroKey2`, `DefiningPlayer` 배지, `Menu`의 2인 토글 등 **소스에 존재하는지** grep 검사(기존 `verify_ui_v1913.py` 91항목 방식) |

### 6.7 실행 명령

```bash
# G0·G1 — 소스에서 전체 컴파일 + 테스트(2,059)
cd /workspace/work/MarvelChampionsPC && sh build_check.sh --run-tests

# G2 — 1인 골든 해시 (12개 재실행 + 대조, 12/12 가 아니면 종료 코드 1)
cd /workspace/work/MarvelChampionsPC && sh golden_solo_check.sh

# G2 — 저장된 두 결과 파일만 비교
python3 /workspace/work/MarvelChampionsPC/compare_golden_solo.py \
  /workspace/build/golden_solo.json /workspace/build/out/golden_solo_fresh.json

# 기준선만 다시 보기(빌드된 테스트 바이너리 실행)
DOTNET_ROOT=/workspace/.dotnet DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 \
  /workspace/.dotnet/dotnet /workspace/build/out/MarvelChampionsPC.Engine.Tests.dll | tail -3

# G2 기준 파일을 **새로 만드는** 명령 — 구조를 바꾸기 전에만 쓴다
DOTNET_ROOT=/workspace/.dotnet DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 \
  /workspace/.dotnet/dotnet /workspace/build/out/MarvelChampionsPC.Engine.Tests.dll \
  --golden-solo /workspace/build/golden_solo.json

# G5 — UI 정적 검사 (P4 에서 작성)
python3 verify_ui_v2000.py
```

## 7. 작업 규모 추정 (근거 포함)

| 작업 | 근거 | 예상 |
|---|---|---|
| `PlayerState` + 호환 프로퍼티 | 필드 58 · 참조 1,378(대부분 자동) | 신규 ~400줄, 수정 ~120곳 |
| 플레이어 경계를 넘는 코드 | 2.4의 13곳 + 3.12 표의 판단 지점 | **수정 60~80곳** |
| 빌런 페이즈 · 조우 배분 · 턴 구조 | VillainPhase/Encounter/WreckingCrew | 신규·수정 ~500줄 |
| 다인 카드 136장 | 116장은 기존 코드 수정, 20장은 신규 | 카드당 10~40줄 → **~2,500줄** |
| UI | 매트 전환·셋업·다이얼로그·테스트모드 | **~1,000줄** |
| 테스트 | 68 기본 룰 + 136 카드 + 하네스 | **~2,200줄** |
| 합계 | | **~6,500~7,000줄 규모** |

> 단일 세션에서 끝낼 규모가 아니다. **P1(구조 분리)과 P2(기본 룰)** 를 먼저 끝내고 사용자 실기 확인을 받은 뒤 P3(카드 136장)로 넘어가는 것이 안전하다. P1~P2만으로도 "2인으로 굴러가는 화면"이 나온다.

---

## 8. 결정이 필요한 사항 (사용자 확인)

| # | 항목 | 선택지 | 권장 | 이유 |
|---|---|---|---|---|
| **D-1** | 레드 스컬 캠페인 2인 | ①미지원(2인 셋업에서 캠페인 잠금) ②영웅별 저장 구조 추가 | **①** | `CampaignSave`가 `Hp/Upgrades/Obligations/Allies/Snapshots`를 영웅 1명 기준으로 담고 `HeroKey`로 찾는다(Progress.cs:101). 2인은 구조 변경 + 마이그레이션이 필요하고, 진행도·해금과 얽혀 회귀 위험이 가장 크다 |
| **D-2** | 한 명 탈락 후 | ①남은 한 명으로 계속 ②즉시 패배 | **①(원작 룰)** | 원작은 계속. 다만 2핸드 솔로에서 "한 명 잃은 채 계속"이 재미없으면 ②도 가능 → 사용자 취향 |
| **D-3** | 과거와 미래의 캉 2인 | ①미지원 ②지역 1개 공유(단순화) ③지역 2개 동시(원작) | **① 또는 ②** | 현재 구현이 **명시적 "캉 (솔로 규칙)"**(V192Kang.cs:9). ③은 지역별 음모·빌런·조우 덱을 동시에 굴리는 큰 작업 |
| **D-4** | 매트 탭 라벨 | ①번호만(`◀ P1 ● P2 ▶`) ②번호+HP/손패 수(`P1 12♥ 5장`) | **②** | "요약 바 없음"은 유지하면서, 다른 플레이어 상태를 잊는 실수를 막는다. 원치 않으면 ① |
| **D-5** | 4.5의 기존 결함 4건 | ①2인 작업과 함께 수정 ②별도 패치 ③그대로 | **②별도 패치** | 1인 동작이 바뀌므로 2,029 회귀와 섞이면 원인 분리가 어려워진다. 단 **B1(01128·01151)** 은 `[per_hero]` 스케일링 코드를 고치는 김에 정리하는 게 자연스러움 |
| **D-6** | 플레이 영역 표시 | ①보고 있는 플레이어 것만 ②두 플레이어 모두 동시 | **①** | 확정 사항(요약 바 없음)과 일관. ②는 보드가 좁아진다 |
| **D-7** | 턴 종료 후 매트 | ①자동 다음 플레이어 ②그대로 두기 | **①** | 2핸드 솔로에서 "누구 차례인지" 잊는 것이 가장 흔한 실수 |
| **D-8** | 교차 방어 | ①훅만 두고 미구현 ②구현 | **①** | 데이터에 해당 카드 0장(조사 결과) → 지금 구현하면 검증할 카드가 없다 |

### 8.1 확정된 결정 (2026-12-03, 사용자 확인 — 위 표의 '권장'보다 이 절이 우선)

| # | 확정 | 내용 |
|---|---|---|
| **D-1** | **레드 스컬 캠페인 2인 지원** | 원작 룰 기반. 캠페인 진행은 **1P(먼저 고른 영웅) 기준으로 저장**한다. 세부: 1P 가 솔로로 그 캠페인을 진행 중이면 2인 캠페인 불가, **2P 만** 진행 중이면 가능. 한 명이 죽으면 **남은 영웅 1명으로 계속**하되 저장은 **1P 의 듀오 캠페인**으로 남긴다. 예: 듀오에서 1P 스파이더맨 · 2P 쉬헐크 → 쉬헐크가 죽으면 스파이더맨으로 계속, 스파이더맨이 죽으면 쉬헐크로 계속하지만 진행은 **스파이더맨 듀오 캠페인**에 이어진다. |
| **D-2** | **한 명 탈락 후 남은 영웅으로 계속** | 원작 룰 그대로(즉시 패배 아님). |
| **D-3** | **과거와 미래의 캉 — 원작 룰 그대로** | 시간대 영역 분리 → 합류 → 캉 III 구조를 그대로 구현한다(현재의 '캉 (솔로 규칙)' 명시 구현을 2인용으로 넓힘). |
| **D-4** | **매트 전환 탭에 체력·손패 라벨 없음** | `◀ P1 P2 ▶` 번호와 활성 표시만. 다른 플레이어 상태는 **화살표를 직접 눌러 확인**한다. 빌런 페이즈 중에는 플레이어가 임의로 화면을 전환할 수 **없다**(플레이 매트 보기 창이 열린 상태에서만 전환 허용 — 진행을 재개하면 현재 대상 플레이어의 매트로 자동 복귀). 플레이어 단계에 들어와야 자유 전환. |
| **D-5** | **v1.9.14 패치 완료 시점 = 1인용 회귀 기준선** | B1~B4 를 별도 패치로 먼저 끝내고(2,029 → 2,059 테스트), 이 상태를 1인 회귀 기준으로 삼는다. |
| **D-6** | **지금 보고 있는 영웅 기준으로 표시** | 하수인·동료·업그레이드·서포트·핸드를 보고 있는 영웅 기준으로 보여 준다. 다른 영웅 매트로 넘어가면 그 영웅 것으로 바뀌고, **핸드는 어둡게 처리**해 사용 불가임을 나타낸다. |
| **D-7** | **턴 종료 후 다음 플레이어 매트로 자동 전환** | 2핸드 솔로에서 차례를 잊는 실수를 막는다. |
| **D-8** | **교차 방어 구현** | 반응·방어 가능한 카드가 있는 매트를 **화살표 하이라이트**로 알려 주고, 화살표로 넘겨 그 매트에서 선택하게 한다(두 매트를 동시에 띄우지 않음). |
| **D-9** | **타이틀 `START GAME` 옆에 `SOLO` / `DUO` 두 줄** | 타이틀에서 `START GAME` 을 누르면 그 옆에 **세로 두 줄**로 `SOLO` / `DUO` 가 펼쳐진다. 셋업 화면에는 1인/2인 토글을 두지 않는다(5.5). |

### 8.2 확정된 진행 순서 (2026-12-03, 사용자 확인)

| 순서 | 내용 | 확인 시점 |
|---|---|---|
| **①** | **P0 안전망 + P1 엔진 `PlayerState` 구조 분리** — 1인용 2,059개 + 골든 해시 12/12 로 "구조를 나눠도 1인플은 그대로"를 못박는다 | **완료 (2026-12-03)** |
| **②** | **UI 는 그대로 두고** 엔진만 2인 기본 룰 + 다인 카드 136장 이식 → **1인플 2,059 + 골든 해시가 그대로 통과하는지** 먼저 확인하고 2인 엔진 테스트까지 통과 | 다음 단계 |
| **③** | **화살표 전환 UI + 캠페인/캉** — 마지막에 화면을 얹고 실기 확인 | 그 다음 |

> 화면을 먼저 건드리면 1인플이 깨졌을 때 엔진 문제인지 화면 문제인지 구분할 수 없어서, **화면은 마지막**으로 미뤘다.


---

## 9. Phase 0 + 1 + 2 실행 기록 (2026-12-03 완료)

### 9.1 한 일

| 단계 | 내용 | 결과 |
|---|---|---|
| **P0 안전망** | 구조 분리를 시작하기 **전**(v1.9.14) 상태로 12개 (시나리오 × 영웅 × 시드) 1인 게임을 시드 고정 그리디 봇으로 굴려 로그·최종 상태·라운드별 상태 해시를 `/workspace/build/golden_solo.json` 에, 원문 로그를 `golden_solo_logs/*.log` 에 저장 | 12 runs / 0 errors · 로그 2,443줄 |
| **P1 구조 분리** | `MarvelChampionsPC.Engine/Players.cs` 신설. 플레이어별 필드 58개(+보조)를 `PlayerState` 로 옮기고 `Game` 에 같은 이름의 **호환 프로퍼티**(Active 경유)를 남김. `PlayTxn` 을 플레이어별 `PlayerSnap` 으로 확장 | 컴파일 오류 0 |
| **P1 검증** | 엔진 + WPF 컴파일, 테스트 2,059, 골든 해시 12/12 | **2,059 통과 / 0 실패 · 12/12 일치** |

### 9.2 바뀐 파일

| 파일 | 변경 |
|---|---|
| `MarvelChampionsPC.Engine/Players.cs` **(신규)** | `PlayerState`(카드 구역·신원·1회 플래그·1회성 보정·파생 속성) + `Game.Players/ActiveIndex/FirstPlayerIndex/Active/PlayerCount/As()/RunFor()` + 호환 프로퍼티 전체 |
| `MarvelChampionsPC.Engine/Game.cs` | 필드 선언 → 호환 프로퍼티로 이동, 파생 속성 본문을 `PlayerState` 로 이동, 생성자·`NewGame` 에서 `EnsurePlayers()` |
| `MarvelChampionsPC.Engine/PlayerActions.cs` | `PlayTxn` → 공유 상태 + `PlayerSnap`(플레이어별 카드 구역·1회 플래그·Identity 피해) 구조. `SnapshotPlay`/`RestorePlay` 가 모든 플레이어를 되돌린다 |
| `Wave1.cs` · `Wave1B.cs` · `V192.cs` · `V192Cards.cs` · `V192Extra.cs` · `V193.cs` · `Wave2.cs` · `Wave2Cards.cs` · `WreckingCrew.cs` | 플레이어별 필드 선언 삭제(값은 `Players.cs`), `V192*Bonus` 4개 헬퍼를 `internal` 로 |
| `MarvelChampionsPC.Engine.Tests/GoldenSolo.cs` **(신규)** | 골든 실행기 — `--golden-solo [--compare 기준] [출력]`. 게임 규칙·테스트 개수에는 영향 없음 |
| `MarvelChampionsPC.Engine.Tests/Program.cs` | `Main` 첫 줄에 `--golden-solo` 분기 1줄 추가 (기존 테스트 코드 무수정) |
| `golden_solo_check.sh` **(신규)** | 12개 재실행 + 대조 — G2 게이트 |
| `compare_golden_solo.py` **(신규)** | 저장된 두 결과 파일의 JSON 대조(다른 실행·라운드 지목) |
| `/workspace/build/golden_solo.json` **(신규)** | 1인 회귀 기준선(12 runs × 최종/라운드별/로그 해시) |
| `/workspace/build/golden_solo_logs/*.log` **(신규)** | 12판 원문 로그(2,443줄) — 해시가 갈라졌을 때 어느 문장인지 대조용 |

### 9.3 설계 메모 (P2~P5 에서 지킬 것)

- **`Game` 의 호환 프로퍼티는 Active 를 가리킨다.** 카드 효과 코드가 "you" 라고 말하는 것은 언제나 **Active** 다.
  P2 에서 플레이어 경계를 넘을 때는 `RunFor(p, ...)` / `using (As(p))` 로 Active 를 맞춘 뒤 호출한다.
- **`PlayerState` 의 파생 속성은 자기 필드로만 계산**하고, Game 쪽 보정 헬퍼(`Wave1BHeroAtkBonus` 등)를 부를 때는
  `using (G.As(this))` 로 감쌌다. 그래서 P4 의 `CardHover` 처럼 **다른 플레이어 기준 값**을 물어도 올바른 값이 나온다.
- **`PlayerCount` 는 `Players.Count`** 다. P2 에서 `Players` 에 하나 더 넣고 `ActiveIndex` 를 다루면 2인이 된다.
- **1회성(스택 스코프) 값**은 `PlayerState` 에 있으므로, P2 에서 빌런 활성화·조우 해결이 끝날 때 **그 플레이어의 것만** 비우면 된다.
- `NewGame` 은 기존 `PlayerState` 를 **재사용**한다(필드를 새로 만들지 않는다) — v1.9.14 의 리셋 범위를 그대로 유지하기 위해서다.

### 9.4 골든 12종의 성격 (한계까지)

- 봇은 **그리디**다(손패를 다 쓰고, 동료로 저지/공격, 형태를 오가며 회복, 방어 창에서 영웅·동료 방어). 그래서 12판 모두
  **2~11라운드에서 패배**한다(로그 41~374줄). 즉 이 안전망이 덮는 구간은 **셋업 → 플레이어 단계 → 빌런 단계 → 조우 해결 → 라운드 넘김**이고,
  20라운드 이후의 후반부·캠페인 업그레이드 누적은 덮지 않는다.
- 그래도 판마다 **덱·조우 덱 순서, 손패, 카드 구역, 수치, 1회 플래그, 로그 문장**을 전부 해시에 넣었기 때문에
  필드 하나가 프로퍼티로 바뀌며 값이 어긋나는 종류의 변화는 즉시 잡힌다(실제로 P1 후 12/12 그대로).
- 20라운드 이상 가는 판이 필요해지면(P3 카드 이식 뒤) **영웅·시드를 바꿔 한 세트 더** 넣는다(`GoldenSolo.Specs` 한 줄 추가 + 기준 재생성).
- **P3 재생성(2026-12-04)**: 01057 공격 +1 수정과 "최대 1장" 문구 유도 두 건으로 2개 시드가 달라져, 로그 전수 diff 로 원인을 확인한 뒤 기준을 다시 만들었다. 상세는 **9.7.3**.

### 9.5 구조가 실제로 2인을 담는지 (수동 프로브 결과)

P1 직후, 테스트 바이너리 밖에서 임시 프로브로 확인한 값(런타임 실측):

| 확인 | 결과 |
|---|---|
| 기본 `PlayerCount` | `1` (Players 1개) |
| `Players` 에 두 번째 `PlayerState` 를 넣은 뒤 `PlayerCount` | `2` |
| `ActiveIndex = 0` | `Hand` 6장 · `IdentityName` 피터 파커 |
| `using (As(p2))` 안 | `Hand` 1장 · `IdentityName` 아이언맨 · `MaxHandSize` 1 (아이언맨 히어로 면 인쇄값) |
| `As` 블록을 나온 뒤 | `Hand` 6장 · 피터 파커로 **자동 복귀** |
| `ActiveIndex = 1` 직접 지정 | `Hand` 1장 · 아이언맨 |

즉 `Game.Hand`·`HeroAtk`·`IdentityName` 같은 호환 프로퍼티는 **Active 를 그대로 따라가고**, `As()` 로 감싸면
다른 플레이어 기준 값이 나온다. P2 에서 필요한 뼈대(`Players`·`ActiveIndex`·`FirstPlayerIndex`·`As`/`RunFor`)는 이미 동작한다.

---

### 9.6 Phase 2 실행 기록 (엔진 2인 기본 룰 — 2026-12-03 완료)

### 결과 요약

| 게이트 | 결과 |
|---|---|
| G0 컴파일 | 엔진 + 테스트 + WPF **오류 0** |
| G1 기존 회귀 | **2,059 통과 / 0 실패** (테스트 이름·개수 무변경) |
| G2 1인 동일성 | **골든 해시 12/12 일치** — 1인 동작 변화 0 |
| G3 듀오 기본 룰 | **68개 ID(T01~T68) = 81개 검사 전부 통과** → 총 **2,140 통과 / 0 실패** |
| 추가: 2인 스모크 | 12개 시나리오 × 2영웅, 4~26라운드, **예외 0건** (`--duo-smoke`) |

`Ui/*.cs` 와 `cards.json` 은 **한 줄도 수정하지 않았다**(IUi 계약도 그대로 — 교차 방어는 기존 방어 선택 창의 선택지로만 표현된다).

### 구현 내역

| 영역 | 내용 |
|---|---|
| 셋업 | `GameSetup` 에 `PlayerCount`(기본 1) · `HeroKey2` · `CustomDeck2` · `IsDuo` · `HeroKeyFor(i)` 추가. `Game.NewGame` 이 1인이면 `NewGameSolo`(기존 본문 그대로), 2인이면 `NewGameDuo` 로 분기. `EnsurePlayerCount(n)` 이 `PlayerState` 를 재사용해 1↔2인을 오간다 |
| 2인 셋업 | 플레이어별 영웅·덱·손패 6장·멀리건·`SetupV192Identity`·인보케이션 덱. 조우 덱은 `BuildEncounter(…, IList<HeroDeckInfo>, …)` 로 **두 영웅의 의무 카드 2장** 포함. 네메시스는 **두 벌** `SetAside` |
| 턴 구조 | `EndPlayerPhase` = "지금 플레이어의 턴 종료"(2인). `Active.TurnDoneThisRound` → 다음 미완료 플레이어로 `ActiveIndex` 이동, 전원 완료면 `EndOfPlayerPhase` → `RunVillainPhase`. 1인은 예전과 같은 경로(분기 없음) |
| 페이즈 정리 | `EndOfPlayerPhase`·`EndOfVillainPhase` 를 **플레이어 루프**로: 준비·손패 충전·페이즈/라운드 플래그 초기화·퀸젯 카운터·`Wave1BEndOfRound` 가 각자 것만 건드린다. 라운드 종료 시 **선 플레이어 토큰**이 다음 생존 플레이어로 이동하고 `TurnDone[]` 초기화 |
| 빌런 페이즈 | ① 위협 `Esc × PlayerCount + 가속/토큰`(1회) ② 빌런 활성화 **플레이어 순서로 1인당 1회**, 활성화마다 `ClearBoostState()` ③ 하수인은 **교전 플레이어(`Card.EngagedWith`)** 기준으로 활성화 ④ 조우 카드 **기본 1장씩 + 수렁 1개마다 플레이어 한 명에게 1장(선 플레이어부터 순환)** 배분 후 플레이어 순서로 공개·해결 ⑤ 정리 |
| 스케일링 | H1~H7·H12: 빌런 HP ×PC(`NewGame`·`AdvanceVillain`·H3`FlipGoblinForm`·H4 크루)·메인 음모 임계치 ×PC·에스컬레이션 ×PC(가속은 비례 없음)·부가 음모 `[per_hero]`(기존 v1.9.14 작업 재사용)·`04064` 탄약 카운터 ×PC |
| 교차 방어 (D-8) | 방어 선택 창에 **다른 플레이어의 준비된 영웅/동료**를 선택지로 추가(`crosshero:i`·`crossally:i`). 고르면 그 플레이어를 `Active` 로 바꿔 해결하고 **공격 대상·압살 초과·보복·동료 소진이 모두 방어자 쪽**으로 간다(원작 1.3). 1인에서는 선택지가 생기지 않는다 |
| 조우 해결 | `RevealEncounterCard(label, target)` / `RevealDealtEncounterCard` 추가 — 대상 플레이어를 `Active` 로 두고 해결하므로 카드 본문의 "you" 가 자동으로 그 플레이어가 된다. 하수인은 `EngagedWith = Active`. **의무 카드는 그 영웅의 플레이어에게** 준다(`HeroDeck.Obligation` 대조). `02048` 부착물은 공개한 플레이어의 플레이 영역 |
| 탈락 (D-2) | `DefeatPlayer`: 필드·부착물·덱·손패·버린 더미 정리(`RemovedFromGame`), 교전 하수인은 남은 플레이어로, 선 플레이어 토큰 이동. 남은 사람이 있으면 계속, 전원 탈락이면 패배. 빌런 활성화·조우 배분 대상에서 제외 |
| 소유권·제한 | `AllPlay` 로 고유 카드 판정(두 플레이어 합쳐 1장). `InPlayByCode` 가 **아이덴티티 장착 카드까지** 본다(01057 중복 방지). `InPlayByCodeAnyPlayer` 추가. `01071 메이크 더 콜` 은 어느 플레이어의 버린 더미든 고른다 |
| 시나리오 선이식 | 울트론 셋업 드론 각자 · 뮤타젠 고블린 노예 각자 · 졸라 궁극의 생체종 각자 · 쇼커(01103) "각 히어로" · 위험한 사업 악명 4 · 크루 활성 빌런 2회 활성화 |

### 설계 판단(기록)

- **T26 은 8.1 D-8 확정에 맞춰 교차 방어 검사로 바꿨다.** 3.6·6.4 의 원안("P1 동료로 P2 공격 방어 불가")은 *권장안*이었고, 사용자가 확정한 D-8("교차 방어 구현")이 우선한다. 데이터에 해당 카드가 0장인 것은 T45 가 회귀 검사로 지킨다.
- **캉 2인은 막지 않고 기존 구현으로 돌린다.** 시간대 영역 분리(D-3)는 P5 작업이므로, 지금은 "예외 없이 돈다"까지만 보장하고 T32 가 그 사실을 고정한다.
- **레드 스컬 캠페인 시나리오는 돌되 진행 저장만 잠근다**(`DuoCampaignLocked`). 영웅별 캠페인 저장 구조가 필요한 것은 *진행 기록*이므로, 시나리오 플레이는 허용하고 `RecordCampaignVictory` 만 건너뛴다(T68). P5 에서 D-1 대로 1P 기준 저장을 연다.
- **조우 카드 배분 대기열은 지역 리스트**로 처리했다(표 A-6 의 `EncounterQueue` 필드를 만들지 않음). 배분→공개가 한 단계 안에서 끝나므로 상태로 남길 이유가 없고, 대신 각 카드에 "받은 플레이어"를 붙여 공개한다.
- **`EndOfVillainPhase` 의 `Wave1BEndOfRound()` 를 플레이어 루프 안으로 옮겼다.** 이 함수가 `Play` 를 스캔하므로 2인에서는 각자 것만 정리해야 한다(1인 호출 순서는 원본과 동일).

### P3 로 넘기는 것 (P2 에서 손대지 않은 것)

- 다인 카드 136장 중 **"각 플레이어 / 각 히어로 / 아무 플레이어 / 선 플레이어"** 효과 본문(01103·02024·04114 등 소수만 선이식).
- **01057 격투 훈련의 공격 +1 이 적용되지 않는 기존 결함**: 이 카드는 `PickHostForCard` 가 `Identity` 를 돌려줘 아이덴티티에 장착되는데, `HeroAtk` 는 `Play` 만 스캔한다(1인에서도 동일). P2 는 중복 방지(`InPlayByCode`)만 고쳤고, 보정 적용은 1인 동작을 바꾸므로 P3 에서 카드 규칙으로 처리한다.
- 캉 시간대 분리(D-3) · 캠페인 진행 저장(D-1) · 크루 고유 규칙의 2인 세부.

### 9.7 Phase 3 실행 기록 (다인 카드 136장 — 2026-12-04 완료)

#### 결과 요약

| 게이트 | 결과 |
|---|---|
| G0 컴파일 | 엔진 + 테스트 + WPF **오류 0** |
| G1 회귀 | **2,317 통과 / 0 실패** (P2 2,140 + P3 신규 177). 기존 2,140 중 **V190Tests 의 레드 스컬 보상 3건만 새 규칙에 맞춰 갱신**했다(3.13 — 보상 후보 6→4) |
| G2 1인 동일성 | 골든 **12/12 일치** — 단, **기준선을 재생성**했다(예외 2건은 아래 9.7.4에 전수 diff로 명시) |
| G4 다인 카드 | **136/136 커버리지 + 136/136 통과**. 커버리지 목록은 4.1 규칙을 C#으로 옮겨 카드 데이터에서 자동 생성(`MultiplayerAffectedCodes()`) |
| 추가: 2인 스모크 | 12 시나리오 × 2영웅, **예외 0건** (`--duo-smoke 40`) |

`Ui/*.cs` 와 `cards.json` 은 **한 줄도 수정하지 않았다**(해시 `38cc8d495ed9334922db06c06b42c6b9` 그대로). 패치 zip 은 만들지 않았다(엔진/테스트 단계).

#### 9.7.1 다인 카드 136장 처리 방식

| 분류 | 처리 |
|---|---|
| **A 각 플레이어(59)** | 새 파일 `DuoCards.cs` 의 `DuoEachPlayerTreachery` · `DuoEachPlayerSideScheme(Defeated)` · `DuoEachPlayerVillainReveal` · `DuoEachPlayerMainScheme(Revealed/Completed)` · `DuoVillainPhaseStepOne` · `DuoEachHeroMinionEnter` 가 플레이어 순서로 `ForEachPlayer` 루프. 배반 · 부가 음모 · 하수인 · 빌런 · 메인 음모 · 빌런 페이즈 1단계의 기존 단일 처리기 앞에 **한 줄 훅**을 두고, 2인에서 처리되면 기존 경로를 건 너뛴다 |
| **B 각 히어로(4)** | 01096 라이노 III 기절 · 01103 쇼커 · 01130 휠윈드의 "다른 각 히어로"(추가 공격) · 13027 어머니의 명령(Active 기준이라 자동) |
| **C 다른 히어로(1)** | 01130 — `DuoWhirlwindExtraAttack` (다른 플레이어에게도 공격 처리), 부스트 ★는 `DuoHitEachHero` |
| **D 아무 플레이어(21)** | "Play under any player's control" 19장은 2인에서 **조종할 플레이어 선택 창** → 그 플레이어의 플레이 영역(&`Owner`)에 놓는다. 수치 보정은 `PlayerState` 스캔이라 자동으로 그 플레이어만 적용된다. 01071·03016 메이크 더 콜은 어느 플레이어의 버린 더미든 고른다 |
| **E 플레이어당 최대 1장(36)** | `InPlayByCode` 가 Active 기준이라 플레이어별로 따로 센다. **데이터에 `maxOne` 플래그가 빠진 19장**은 인쇄 문구에서 유도(`CardDef.MaxOneFromText` — `cards.json` 무수정) |
| **F 선 플레이어(15)** | `PutMinionForFirstPlayer` · 04123/04135 · 07001 위기 탈출 · 10028 타이탄들의 충돌(공격력 최고 히어로, 동률은 첫 번째 플레이어) |
| **G 플레이어 선택(13)** | `ChooseOnePlayer()` — 1인에서는 프롬프트 없이 지금 플레이어(기존 동작). 사령관 · 스타크 타워 · 에너지 단검 · 선두 지휘(2종) · 맨션(5종) · 헬리캐리어(2종) · 폭발 화살 |
| **H [per_hero](16)** | `PlayerCount` 곱. 04045 스파이더맨 동료의 위협 제거가 `3` 하드코딩이어서 `3 × PlayerCount` 로 바로잡았다 |

#### 9.7.2 `01057 격투 훈련` 공격 +1 결함 수정

- **원인**: `PickHostForCard` 가 `Identity` 를 돌려주어 카드가 아이덴티티에 장착되고, `HeroAtk` 는 `Play` 만 스캔해 +1 이 빠졌다(1인에서도 동일).
- **수정 2겹**: ① 01057 을 아이덴티티 장착이 아니라 **플레이 영역 업그레이드**로 바꿨다(01065·01081 과 같은 규칙). ② 그래도 어떤 경로로든 아이덴티티에 붙은 같은 카드를 빠뜨리지 않도록 `HeroAtk/HeroThw/HeroDef_/HeroRec` 가 `BonusCards`(플레이 영역 + 아이덴티티 장착)를 스캔하게 보강.
- **검증**: 1인 아이언맨으로 01057 플레이 → 기본 공격 1 → 2. 아이덴티티 부착 상태에서도 +1. 2인에서는 P2 가 플레이하고 P1 을 고르면 P1 공격만 +1.

#### 9.7.3 골든 기준선 재생성 (근거)

P3 후 `golden_solo_check.sh` 가 **10/12** 였고, 차이는 **두 시드뿐**이었다. 두 곳 모두 로그 전수 diff 로 원인을 확인한 뒤 기준선을 재생성했다(구 기준선·로그는 `build/phase3_notes/golden_solo_v1914_baseline.json` · `golden_solo_logs_v1914/`).

| 시드 | 갈라진 라운드 | diff | 원인 |
|---|---|---|---|
| `ultron/iron-man/1003` | 2 | **4줄**: `격투 훈련을(를) 아이언맨에게 장착` → `격투 훈련 플레이 (업그레이드)` / `기본 공격 (공격력 1) → 피해 1` → `(공격력 2) → 피해 2` | 9.7.2 의 **의도한 +1 공격 수정**만. 그 외 로그·진행 동일 |
| `red_skull/spider-woman/1011` | 5 | 시작점 1곳: `노련한 수사관 플레이 (업그레이드)` → `노련한 수사관은(는) 플레이어마다 최대 1장입니다` + 이후 봇 선택 분기 | 9.7.1-E 의 **max 1 per player 적용**. 스파이더우먼 덱에 2장이 들어 있어 두 번째 장이 이제 정확히 막힌다(이후 드로우·공격·방어가 그 판단에 따라 달라짐) |

이 두 가지 외의 시드·라운드 변화는 없다.

#### 9.7.4 P4/P5 로 넘기는 특이사항

1. **시나리오 셋업 배선** — 01137b·01138a·01139a 같은 메인 음모 '공개될 때'는 **카드 층(2인 처리기)은 완성**했지만, 울트론 셋업에서 1B 를 공개하는 배선은 **1인 경로에도 원래 없다**(P2 이 셋업 드론을 따로 놓는다). → **P4 에서 완료**(9.8-3).
2. **캉 시간대 분리(D-3)** — 11008a 는 "각 플레이어가 3A 공개"까지 2인 처리하고, **지역 2개 동시 진행은 P5**.
3. **11029 과거의 음모** — "서로 다른 의무 카드"를 찾아 공개하는 수준으로 구현했다(의무 카드를 각자 자기 것으로 정하는 세부는 P5 캠페인).
4. **UI 계약** — `ChooseOnePlayer` 는 `ChoicePrompt` 로만 물어보므로 `Ui/*.cs` 변경이 필요 없다. P4 에서 매트 자동 전환을 붙일 때 이 프롬프트의 `PlayerIndex` 를 채우면 된다. → **P4 에서 완료**(`ChoicePrompt.PlayerIndex` · `Choice.PlayerIndex`).
5. **카드 데이터 메모** — `cards.json` 의 `maxOne` 누락 19장은 이제 코드가 문구에서 유도한다. 나중에 cards.json 을 직접 손볼 수 있으면 데이터에 명시하는 편이 더 좋다.

---

### 9.8 Phase 4 실행 기록 (화살표 매트 전환 UI — v2.0-alpha, 2026-12-04 완료)

#### 결과 요약

| 게이트 | 결과 |
|---|---|
| G0 컴파일 | 엔진 + 테스트 + WPF **오류 0** |
| G1 회귀 | **2,345 통과 / 0 실패** (P3 2,317 + P4 신규 28) |
| G2 1인 동일성 | 골든 **12/12 일치** — 기준선 재생성 없이 그대로 통과 |
| G3·G4 | 2인 기본 룰 68 ID · 다인 카드 136/136 모두 그대로 통과 |
| G5 UI 정적 검사 | `verify_ui_v2000.py` **전 항목 통과**(44검사) |
| 추가: 2인 스모크 | **60라운드 × 시드 1·2·3**, 12시나리오 × 3 = 36 runs, **예외 0건** |

`cards.json` 은 **한 줄도 수정하지 않았다**(해시 `38cc8d495ed9334922db06c06b42c6b9`).

#### 9.8.1 타이틀 — START GAME 옆 SOLO / DUO (8.1 D-9)

- `START GAME` 을 누르면 **바로 오른쪽에 `SOLO` / `DUO` 두 줄**이 세로로 펼쳐진다(다시 누르면 접힌다).
- 펼침이 다른 메뉴 줄을 밀지 않도록 START GAME 줄을 **Canvas** 로 두고 모드 열을 겹쳐 놓았다 — `START GAME` 의 자리는 움직이지 않는다.
- `SOLO` → 기존 1인 셋업(`PlayerCount = 1`), `DUO` → 2인 셋업(`PlayerCount = 2`, `HeroKey2` 준비). 셋업 화면에는 1인/2인 토글을 두지 않는다(확정 사항).

#### 9.8.2 2인 셋업 — 1P / 2P 영웅·덱

| 화면 | 내용 |
|---|---|
| SCENARIO (1단계) | 영웅 목록 위에 **`1P` · `2P` 탭**(각자 지금 고른 영웅 이름 표시). 탭이 고르는 대상을 정하고, 목록에서 영웅을 누르면 **그 플레이어의 영웅**이 된다. 다른 플레이어가 고른 영웅은 카드 위에 `P1`/`P2` 번호표만 붙고, 누르면 **둘이 맞바뀐다**(같은 영웅이 될 수 없다). 시나리오·난이도·모듈러는 두 플레이어가 공유한다 |
| 덱 선택 (2단계) | **`1P` · `2P` 두 구역** — 각자 자기 영웅의 저장 덱 · 추천 기본 덱 · 덱 빌딩 타일. 선택 상태는 플레이어별로 따로. `게임 시작` 이 2인 `GameSetup`(`HeroKey2`·`CustomDeck2`)을 만든다 |
| 멀리건 | 플레이어마다 자기 손패로 한 번씩(제목 옆 `P1`/`P2`), 끝나면 선 플레이어(P1) 매트로 시작 |

#### 9.8.3 P3 이관 — 시나리오 셋업 배선

- `RunScenarioSetup` **첫 줄**에서 `DuoEachPlayerMainSchemeRevealed(MainScheme)` 를 부른다 → 시작 메인 음모(1B)의 "각 플레이어" 효과가 셋업에서 실제로 돌아간다(1인에서는 no-op).
- `SetupUltron` 의 드론 배치는 **1인 전용**으로 정리(2인은 01137b 처리기가 플레이어당 1장) → **울트론 1B 드론 = 2장**(T63 기대값 그대로 2, 중복 없음).
- `AdvanceMainScheme` 의 울트론 추가 드론(`PutDroneIntoPlay`)도 **1인 전용** — 2인은 카드 문구대로(01138b·01139b 는 '공개될 때' 드론 없음) 처리한다. 1인 동작은 바뀌지 않았다(골든 12/12).
- 01138a·01139a는 현재 시나리오 데이터에서 셋업에 걸리지 않지만, 카드 층 처리기(`DuoEachPlayerMainSchemeRevealed`)는 두 장 모두 테스트로 고정했다.

#### 9.8.4 매트 전환 UI (`Ui/DuoUi.cs` 신설)

| 항목 | 구현 |
|---|---|
| **D-4 전환 줄** | 히어로 패널 맨 위 `◀ P1 P2 ▶`. 화살표 라벨에는 **번호·차례 점만**(HP·손패 수 없음). 보고 있는 플레이어 = 금색 채움+테두리, 차례인 플레이어 = 초록 점 |
| **D-4 전환 잠금** | **플레이어 단계**에만 자유 전환. 빌런 단계에서는 잠그되 **확인·선택 창이 떠 있는 동안**과 **플레이매트 보기(□)로 창을 접은 동안**에는 넘겨 볼 수 있고, 창을 다시 펴면 대상 플레이어로 복귀. 잠긴 화살표는 흐려지고 눌러도 거절음만 |
| **D-6 표시** | 화면은 **보고 있는 플레이어** 기준(아이덴티티·플레이 영역·덱/버린 더미·핸드). 그리는 동안에만 `ActiveIndex` 를 그 플레이어로 옮겼다가 `finally` 에서 반드시 되돌린다 — 엔진 상태에는 영향이 없다. 보고 있는 플레이어가 차례가 아니면 **핸드 묶음 투명도 0.42** 로 흐리게, 카드 클릭·변신/능력 버튼·턴 종료도 막는다 |
| **D-7 자동 전환** | 턴 종료 뒤 `EndPlayerPhase` 가 Active 를 넘기면 `Do()` 마무리에서 그 플레이어 매트로 자동 전환. 빌런 단계도 대상 플레이어를 따라간다. 턴 종료 라벨은 `턴 종료 (P1)` / 마지막이면 `턴 종료 (P2) → 적군 턴` |
| **D-8 화살표 하이라이트** | 지금 떠 있는 창의 선택지·카드 소유자를 훑어 **반대편 매트에 고를 수 있는 것**이 있으면 그쪽 화살표를 금색 글로우로 밝힌다. 넘어가면 그 매트의 영웅·동료를 직접 눌러 **교차 방어**(`crosshero:`/`crossally:`)로 고를 수 있고, 방어 대상 표시도 그 매트 기준으로 다시 그린다 |
| 매트 자동 전환 | `ChoicePrompt.PlayerIndex`(방어 창 = 공격받는 플레이어 · 조우 카드 공개 창 = 받는 플레이어)로 창을 띄우기 전에 그 매트로 전환. `Choice.PlayerIndex`(플레이어 선택지)로 고른 뒤에도 그 매트로 따라간다 |
| 카드 상세 | `CardHover.LiveViewIndex` — 인게임 카드 상세의 보드 수치(아이언맨 손패 등)도 보고 있는 플레이어 기준 |

#### 9.8.5 P4 테스트 (28개 · `DuoP4Tests.cs`)

| 묶음 | 검사 |
|---|---|
| 셋업 배선 | 울트론 1B 드론 2장(플레이어당 1) · 각자 덱 33장 · 1인 울트론 드론 1장 · 01138a/01139a 카드 층 2장 · 01138b 진행에 드론 없음 |
| 매트 자동 전환 | 방어 창 `PlayerIndex`/`PlayerLabel` · 조우 공개 창 · 플레이어 선택 창(−1 + 선택지별 index) · 교차 방어 선택지 index와 공격 대상 이동 |
| 플레이어별 멀리건 | 1P만 멀리건 → 2P 손패·덱 불변 |
| 매트 독립 | 두 영웅 다름 · `As(2P)` 블록 안/밖의 `Identity`·`Hand`·`ActiveIndex` 복귀 |

#### 9.8.6 함께 고친 기존 결함

- **팔콘(03011) 조우 덱 3장 보기** — `for (i < 3 && EncounterDeck.Count > 0) peek.Add(EncounterDeck[i])` 가 덱이 1~2장일 때 **IndexOutOfRange** 로 터졌다(1인에서도 재현). 60라운드 스모크 시드 3(클로)에서 발견 → `i < EncounterDeck.Count` 로 고쳤다.

#### 9.8.7 P5 로 넘기는 것

- 캉 시간대 2개 동시 진행(D-3) · 레드 스컬 2인 캠페인 진행 저장(D-1) · 11029 의무 카드 세부 · 렉킹 크루 고유 규칙의 2인 세부.
- `cards.json` 의 `maxOne` 누락 19장(코드가 문구에서 유도 중).
- 실기 확인 10항목(9.8.8) 결과에 따라 화살표 크기·잠금 표시를 다듬는다.

#### 9.8.8 실기 확인 체크 포인트 (리눅스 환경이라 확인 불가)

1. 타이틀에서 `START GAME` → 옆에 `SOLO`/`DUO` 두 줄이 뜨고 START GAME 이 움직이지 않는지.
2. `DUO` → 영웅 화면 위 `1P`/`2P` 탭, 영웅을 고르면 그 탭의 이름이 바뀌는지. 같은 영웅을 고르면 둘이 맞바뀌는지.
3. 덱 화면에서 `1P`·`2P` 두 구역이 각자 따로 선택되는지, 시작하면 2인 게임이 뜨는지.
4. 멀리건이 `P1` → `P2` 순서로 두 번 뜨는지.
5. 히어로 패널 맨 위 `◀ P1 P2 ▶` — P1/P2 를 눌러도 전환되는지, 지금 보는 쪽이 금색인지, 차례인 쪽에 초록 점이 있는지.
6. `▶` 로 P2 매트를 보면 영웅·동료·덱·손패가 P2 것이고 **손패가 흐린지**, 그 상태로 카드를 눌러도 아무 일이 없는지.
7. P1 턴을 끝내면 **자동으로 P2 매트**로 넘어가는지(라벨 `턴 종료 (P2) → 적군 턴`).
8. 빌런 단계에서 화살표가 흐려지고 눌러도 안 넘어가는지. 선택·확인 창이 뜬 동안에는 넘어가고, 창을 펴면 대상 플레이어로 돌아오는지. □ 로 창을 접어도 넘어가는지.
9. 빌런이 P2를 공격할 때 자동으로 P2 매트가 뜨고, 다른 플레이어의 방어 수단이 있으면 **화살표가 금색으로 빛나는지** → 넘겨서 그 영웅/동료를 눌러 교차 방어가 되는지.
10. 2인으로 한 판을 끝까지(빌런 단계·조우 배분·탈락 포함) 플레이했을 때 화면이 어긋나지 않는지.

## 9.9 Phase 5 실행 기록 (캠페인 · 캉 · 크루 — v2.0.0, 2026-12-04 완료)

#### 결과 요약

| 게이트 | 결과 |
|---|---|
| G0 컴파일 | 엔진 + 테스트 + WPF **오류 0** |
| G1 회귀 | **2,417 통과 / 0 실패** (P4 2,345 + P5 신규 72). 기존 T68(캠페인 잠금) 1건만 새 계약(진행 저장 열림)으로 갱신 |
| G2 1인 동일성 | 골든 **12/12 일치** — 기준선 재생성 없음 |
| G3·G4 | 2인 기본 룰 68 ID · 다인 카드 136/136 그대로 통과 |
| G5 UI 정적 검사 | `verify_ui_v2000.py` **전 항목 통과** — P5(캉 시간대 줄·캠페인 1P 저장) + **모든 스크롤바 0건** 검사 추가 |
| 추가: 2인 스모크 | **12시나리오 × 시드 0~8** (최대 60라운드), 108 runs, **예외 0건**. **캉은 시간대 분리 구간부터** 돌린다 |
| 배포 | `MarvelChampionsPC_patch_v200.zip`(패치) · `MarvelChampionsPC.zip`(v2.0.0 전체본) · `verify_zip.sh` 통과 |

`cards.json` 은 **한 줄도 수정하지 않았다**(해시 `38cc8d495ed9334922db06c06b42c6b9`).

#### 9.9.1 레드 스컬 2인 캠페인 (D-1 — 1P 기준 저장)

확정안 그대로 **1P(먼저 고른 영웅)의 캠페인 슬롯 하나**에 듀오 진행을 담는다.

| 항목 | 구현 |
|---|---|
| 저장 단위 | `CampaignSave` 하나(1P 영웅 키). 단계·스냅샷·남은 체력·지연 카운터·캠페인 카드·의무·구출 동료·부분 초기화가 모두 그 슬롯 |
| 듀오 표시 | `CampaignSave.Duo` — 이 슬롯이 듀오로 진행되었는가 |
| 플레이어별 체력 | `CampaignSave.PartyHp`(1P, 2P 순서). 익스퍼트 이월은 이 값으로 **플레이어마다** 적용. 1인은 예전처럼 `Hp` |
| 시작 잠금 | ⑴ 1P 가 **솔로로 그 캠페인을 진행 중**(Stage>0 · Duo=false)이면 2인 캠페인 시작 불가(안내 창). ⑵ 2P 만 진행 중이면 시작 가능(1P 슬롯을 새 듀오로 연다). ⑶ 캠페인 시나리오 순서는 1P 기준 |
| 셋업 적용 | `SetupCampaignScenario` 가 **1P 플레이 영역·덱**에 캠페인 카드·구출 동료를 넣고, 익스퍼트 의무 카드 1장을 조우 덱에 섞는다. P2 는 자기 덱 그대로(1P 카드가 새지 않는다) |
| 승리 기록 | `ApplyCampaignVictory` → 1P 슬롯. 1P 가 쓰러졌으면 체력 0 · `PartyHp[0]=0` 으로 남고 저장은 그대로 1P 듀오 슬롯. 보상(기술/기본 업그레이드·구출 동료)도 1P 슬롯에 기록 |
| 부분 초기화 | `RollbackCampaign` 이 단계 스냅샷과 함께 `PartyHp` 도 복원 |
| 2P 기록 | 해금·보상은 1P 승리에서 한 번만 지급하되, **2P 영웅의 클리어 기록(`스탠/익스 N턴`)** 도 `RecordClearOnly` 로 남긴다(이중 지급 없음) |

#### 9.9.2 과거와 미래의 캉 — 시간대 분리 (D-3, 원작 룰)

docstring 이 "캉 (솔로 규칙)"이던 구현을 2인 원작 룰로 넓혔다(새 파일 `MarvelChampionsPC.Engine/KangDuo.cs`).

| 단계 | 구현 |
|---|---|
| 셋업 | 2인은 플레이어마다 **서로 다른 시간대(지역)** 를 뽑는다(`KangZoneRegion[2]`). 캉 (I)는 ×2 체력 |
| 캉 (I) 격파 | 2B(시간의 지배자) 연출 → 부가 음모 버리기 → **시간대 분리**(`KangStartTimeSplit`). 각 시간대는 자기 **캉 (II) 카드 + 지역 음모(3B) + 위협** 을 갖는다 |
| 시간대 스케일 | 시간대에는 플레이어가 1명이므로 **1인 스케일**(캉 (II) 인쇄 체력 · 3B 임계치 9 · 에스컬레이션 인쇄값). 합류해도 유지되고, 캉 (III)에서 ×2로 돌아온다 |
| 엔진 연결 | `Villain` · `MainScheme` · `Threat` 를 **프로퍼티**로 바꿔, 지금 처리 중인 플레이어(Active)가 있는 시간대의 값을 돌려준다. 기존 규칙 코드(공격·암약·격파·위협)는 한 줄도 바꾸지 않고 자기 시간대에서 돈다 |
| 상호작용 차단 | `KangCrossZoneBlocked` — ⑴ 교차 방어 선택지 미제공 ⑵ `ChooseOnePlayer` 후보 제외 ⑶ `OtherPlayer` 가 자기 자신 반환 ⑷ 빌런 페이즈 위협은 **시간대마다** 따로 |
| 합류 | 한 시간대의 캉 (II)를 먼저 격파(또는 그 시간대 3B 완료)한 플레이어는 **남은 시간대로 합류**(`KangPlayerZone`). 그 뒤로는 같은 시간대라 교차 방어·지원이 다시 열린다 |
| 탈락 | 분리 중 한 명이 쓰러지면 그 시간대도 정리한다(`KangOnPlayerDefeated`) — 아무도 상대할 수 없는 캉 (II)가 남아 게임이 끝나지 않는 것을 막는다 |
| 캉 (III) | 모든 시간대가 무너지면 4A(캉의 분노) → '캉의 지배' 부착 → **캉 (III)** ×2 체력 최종 결전 |
| UI | 빌런 칸 맨 위 한 줄 — `시간대 P1 — 크로노폴리스` / 합류 시 `· 합류`(부가 설명 없음). 매트를 넘기면 그 플레이어 시간대의 빌런·음모·위협이 보인다 |

**한계(기록)**: 하수인·부가 음모·조우 덱은 시간대별로 나누지 않고 공유한다(원작은 시간대별 조우 덱). 이번 범위에서는 빌런·메인 음모·위협만 분리했고, 그 사실을 로그·테스트에 남겼다.

#### 9.9.3 렉킹 크루 2인 세부 · 11029

| 항목 | 구현 |
|---|---|
| 07004 심판의 날 · 07019 천둥벼락 | "each friendly character" 를 **각 플레이어의 보드 전체**로 처리(전에는 Active 한 명만) |
| 07034 쌓아 올려라! · 07048 길을 치워라 | P3 에서 각자 처리로 완료된 상태 유지(회귀 테스트) |
| 크루 빌런 페이즈 | 활성 빌런이 **플레이어 수만큼** 활성화(P2에서 추가) · 조우 배분은 기본 1장씩 + 수렁 순환(v3.8.4) |
| 11029 과거의 음모 | 각자 **자기 영웅의 의무 카드**(`HeroDeck.Obligation`)를 조우 덱·버린 더미에서 찾아 공개. 없으면 같은 종류의 의무로 대체 |

#### 9.9.4 신규 고정 UI 원칙 — 모든 화면 스크롤바 제거

`Ui/*.cs` 의 `ScrollViewer` **전수**(18곳 Hidden · 15곳 Disabled, `Auto`/`Visible` 0건) 스크롤바를 숨겼다. 휠·드래그 스크롤은 그대로 된다. `verify_ui_v2000.py` 에 **스크롤바 0건 검사**를 추가해 앞으로 새 화면도 자동으로 잡는다.

#### 9.9.5 함께 고친 기존 결함

- **렉킹 크루 `찰나`(07010·07025·07039·07054) 무한 재귀** — "위협이 가장 적은 빌런이 조우 카드를 공개"가 짝패를 다시 뽑으면 끝없이 재귀해 **스택 오버플로**로 게임이 죽었다(1인에서도 재현 가능). 재귀 깊이 상한(4)을 두어 멈춘다.

#### 9.9.6 배포 · 실기 확인 포인트 (리눅스 환경이라 확인 불가)

1. `DUO` 로 `크로스본즈` 캠페인을 시작해 1P 의 캠페인 카드가 **1P 플레이 영역에만** 보이고, P2 매트에는 없는지.
2. 듀오 캠페인 승리 뒤 시나리오 목록에서 **1P 영웅**의 진행이 다음 시나리오로 열려 있고, 2P 영웅에게도 `스탠 N턴` 배지가 붙는지.
3. 1P 가 솔로로 진행 중인 캠페인을 1P 로 골라 DUO 를 누르면 **시작이 막히고 안내**가 뜨는지.
4. 익스퍼트 듀오 캠페인에서 두 플레이어가 각자 다른 남은 체력으로 시작하는지.
5. 캉 2인 — 캉 (I)를 잡으면 **`시간대 분리!`** 이 뜨고 빌런 칸 위에 `시간대 P1 — 지역` 이 보이는지, `▶` 로 넘기면 P2 시간대의 다른 캉 (II)·음모가 보이는지.
6. 분리 중 다른 플레이어가 공격받을 때 **화살표가 빛나지 않고** 교차 방어 선택지가 없는지.
7. P1 이 캉 (II)를 먼저 잡으면 `합류` 표시가 붙고, 그 뒤 P2 의 캉 (II)를 함께 칠 수 있는지 → 모두 잡으면 캉 (III)로 넘어가는지.
8. 모든 화면(덱 빌더·시나리오·카드 목록·로그·히어로 칸)에서 **스크롤바가 하나도 안 보이**고 휠 스크롤은 되는지.

## 부록 A. 다인 관련 카드 전체 목록 (136장)

분류 코드: **A** 각 플레이어 · **B** 각 히어로 · **C** 다른 히어로 · **D** 아무 플레이어 · **E** 플레이어당 최대 1장 · **F** 선 플레이어 · **G** 플레이어 선택 · **H** `[per_hero]`

| 분류 | 장수 |
|---|---|
| A | **59** |
| B | **4** |
| C | **1** |
| D | **21** |
| E | **36** |
| F | **15** |
| G | **13** |
| H | **16** |
| **중복 제거 합계** | **136** |
| 카테고리 언급 합계 | 165 |

**두 분류에 걸린 카드 29장**: `01057` 격투 훈련, `01065` 히어로의 직감, `01081` 방탄조끼, `01091` 어벤져스 맨션, `01092` 헬리캐리어, `01130` 휠윈드, `02004` 적대적 인수 (1B), `04016` 팀 훈련, `04041` 전투 훈련, `04046` 히어로의 직감, `04047` 노련한 수사관, `04112b` 졸라 박사의 섬 (1A), `04113b` 미친 박사 (2A), `05022` 어벤져스 맨션, `05023` 인내력, `05033` 휴식 시간, `06018` 전투의 분노, `06025` 어벤져스 맨션, `09020` 침착함, `09025` 어벤져스 맨션, `10018` 무술의 기예, `10023` 어벤져스 맨션, `10024` 헬리캐리어, `10031` 정전기 갑옷, `13016` 신병 훈련소, `14016` 방탄조끼, `14017` 강철 신경, `14030` 정의감, `15017` 히어로의 직감

### A-A. 각 플레이어 (each player) — 59장

| # | 코드 | 종류 | 이름 | 영문 |
|---|---|---|---|---|
| 1 | `01067` | Ally | 마리아 힐 | Maria Hill |
| 2 | `01137b` | MainScheme | 진홍색 두건 (1B) | The Crimson Cowl |
| 3 | `01138a` | MainScheme | NORAD 공격 (2A) | Assault on NORAD |
| 4 | `01138b` | MainScheme | NORAD 공격 (2B) | Assault on NORAD |
| 5 | `01139a` | MainScheme | 종말의 카운트다운 (3A) | Countdown to Oblivion |
| 6 | `01144` | Treachery | 안드로이드의 효율성 | Android Efficiency |
| 7 | `01144a` | Treachery | 안드로이드의 효율성 | Android Efficiency |
| 8 | `01144b` | Treachery | 안드로이드의 효율성 | Android Efficiency |
| 9 | `01144c` | Treachery | 안드로이드의 효율성 | Android Efficiency |
| 10 | `01148` | SideScheme | 드론 공장 | Drone Factory |
| 11 | `01149` | SideScheme | 침투형 AI | Invasive AI |
| 12 | `01151` | SideScheme | 습격 | Under Attack |
| 13 | `01166` | SideScheme | 고속도로 강도 | Highway Robbery |
| 14 | `01169` | Treachery | 벌처의 계획 | The Vulture's Plans |
| 15 | `01174` | Treachery | 전자기 반동 | Electromagnetic Backlash |
| 16 | `02001b` | Villain | 그린 고블린 (I) | Green Goblin |
| 17 | `02002b` | Villain | 그린 고블린 (II) | Green Goblin |
| 18 | `02003b` | Villain | 그린 고블린 (III) | Green Goblin |
| 19 | `02004` | MainScheme | 적대적 인수 (1B) | Hostile Takeover |
| 20 | `02004b` | MainScheme | 적대적 인수 (1B) | Hostile Takeover |
| 21 | `02015` | Villain | 그린 고블린 (II) | Green Goblin |
| 22 | `02016` | Villain | 그린 고블린 (III) | Green Goblin |
| 23 | `02017` | MainScheme | 뮤타젠 방출 (1B) | Unleashing the Mutagen |
| 24 | `02017a` | MainScheme | 뮤타젠 방출 (1A) | Unleashing the Mutagen |
| 25 | `02017b` | MainScheme | 뮤타젠 방출 (1B) | Unleashing the Mutagen |
| 26 | `02028` | SideScheme | 압도 | Overrun |
| 27 | `02041` | SideScheme | 전력 흡수 | Power Drain |
| 28 | `02046` | SideScheme | 길을 막다 | Running Interference |
| 29 | `03027` | SideScheme | 암살조 | Hit Squad |
| 30 | `03030` | Treachery | 하이드라 만세! | Hail Hydra! |
| 31 | `04057` | Treachery | 하이드라 만세! | Hail Hydra! |
| 32 | `04077` | Villain | 앱소빙 맨 (II) | Absorbing Man |
| 33 | `04091` | SideScheme | 눈사태! | Avalanche! |
| 34 | `04094` | Villain | 태스크마스터 (II) | Taskmaster |
| 35 | `04095` | Villain | 태스크마스터 (III) | Taskmaster |
| 36 | `04096` | MainScheme | 히어로 사냥 (1B) | Hunting Down Heroes |
| 37 | `04096b` | MainScheme | 히어로 사냥 (1A) | Hunting Down Heroes |
| 38 | `04106` | Treachery | 하이드라에게 쫓기다 | Hunted by Hydra |
| 39 | `04111` | Villain | 졸라 (III) | Zola |
| 40 | `04112b` | MainScheme | 졸라 박사의 섬 (1A) | The Island of Dr. Zola |
| 41 | `04113b` | MainScheme | 미친 박사 (2A) | The Mad Doctor |
| 42 | `04122` | SideScheme | 하이드라 감옥 | Hydra Prison |
| 43 | `04126` | Villain | 레드 스컬 (II) | Red Skull |
| 44 | `04127` | Villain | 레드 스컬 (III) | Red Skull |
| 45 | `04142` | SideScheme | 과거 말살 | Censor the Past |
| 46 | `04144` | SideScheme | 대혼란 | Mass Chaos |
| 47 | `04147` | Treachery | 하이드라 만세! | Hail Hydra! |
| 48 | `04154` | SideScheme | 하이드라 순찰 | Hydra Patrol |
| 49 | `05026` | SideScheme | 제너레이션 와이? | Generation Why? |
| 50 | `07034` | SideScheme | 쌓아 올려라! | Pile It On! |
| 51 | `07048` | SideScheme | 길을 치워라 | Clear the Road |
| 52 | `11007` | MainScheme | 캉의 도래 (1B) | Kang's Arrival |
| 53 | `11007a` | MainScheme | 캉의 도래 (1A) | Kang's Arrival |
| 54 | `11008a` | MainScheme | 시간의 지배자 (2A) | The Master of Time |
| 55 | `11013` | MainScheme | 캉의 분노 (4B) | Kang's Wrath |
| 56 | `11022` | SideScheme | 오염된 시간의 흐름 | Corrupted Timestream |
| 57 | `11028` | Treachery | 시간 여행 전술 | Time-Travel Tactics |
| 58 | `11029` | Treachery | 과거의 음모 | Past Machinations |
| 59 | `14026` | Minion | 어벨런치 | Avalanche |

### A-B. 각 히어로 (each hero) — 4장

| # | 코드 | 종류 | 이름 | 영문 |
|---|---|---|---|---|
| 1 | `01096` | Villain | 라이노 (III) | Rhino |
| 2 | `01103` | Minion | 쇼커 | Shocker |
| 3 | `01130` | Minion | 휠윈드 | Whirlwind |
| 4 | `13027` | SideScheme | 어머니의 명령 | Mother's Orders |

### A-C. 다른 히어로 (each other hero) — 1장

| # | 코드 | 종류 | 이름 | 영문 |
|---|---|---|---|---|
| 1 | `01130` | Minion | 휠윈드 | Whirlwind |

### A-D. 아무 플레이어 (any player) — 21장

| # | 코드 | 종류 | 이름 | 영문 |
|---|---|---|---|---|
| 1 | `01057` | Upgrade | 격투 훈련 | Combat Training |
| 2 | `01065` | Upgrade | 히어로의 직감 | Heroic Intuition |
| 3 | `01071` | Event | 메이크 더 콜 | Make the Call |
| 4 | `01081` | Upgrade | 방탄조끼 | Armored Vest |
| 5 | `03016` | Event | 메이크 더 콜 | Make the Call |
| 6 | `04016` | Support | 팀 훈련 | Team Training |
| 7 | `04041` | Upgrade | 전투 훈련 | Combat Training |
| 8 | `04046` | Upgrade | 히어로의 직감 | Heroic Intuition |
| 9 | `04047` | Upgrade | 노련한 수사관 | Skilled Investigator |
| 10 | `05023` | Upgrade | 인내력 | Endurance |
| 11 | `05033` | Upgrade | 휴식 시간 | Down Time |
| 12 | `06018` | Upgrade | 전투의 분노 | Battle Fury |
| 13 | `09010` | Upgrade | 마법 강화 | Magical Enhancements |
| 14 | `09020` | Upgrade | 침착함 | Unflappable |
| 15 | `10018` | Upgrade | 무술의 기예 | Martial Prowess |
| 16 | `10031` | Upgrade | 정전기 갑옷 | Electrostatic Armor |
| 17 | `13016` | Support | 신병 훈련소 | Boot Camp |
| 18 | `14016` | Upgrade | 방탄조끼 | Armored Vest |
| 19 | `14017` | Upgrade | 강철 신경 | Nerves of Steel |
| 20 | `14030` | Upgrade | 정의감 | Sense of Justice |
| 21 | `15017` | Upgrade | 히어로의 직감 | Heroic Intuition |

### A-E. 플레이어당 최대 1장 (Max 1 per player) — 36장

| # | 코드 | 종류 | 이름 | 영문 |
|---|---|---|---|---|
| 1 | `01018` | Upgrade | 에너지 채널 | Energy Channel |
| 2 | `01057` | Upgrade | 격투 훈련 | Combat Training |
| 3 | `01063` | Support | 심문실 | Interrogation Room |
| 4 | `01065` | Upgrade | 히어로의 직감 | Heroic Intuition |
| 5 | `01081` | Upgrade | 방탄조끼 | Armored Vest |
| 6 | `01091` | Support | 어벤져스 맨션 | Avengers Mansion |
| 7 | `01092` | Support | 헬리캐리어 | Helicarrier |
| 8 | `04016` | Support | 팀 훈련 | Team Training |
| 9 | `04041` | Upgrade | 전투 훈련 | Combat Training |
| 10 | `04046` | Upgrade | 히어로의 직감 | Heroic Intuition |
| 11 | `04047` | Upgrade | 노련한 수사관 | Skilled Investigator |
| 12 | `04048` | Support | 심문실 | Interrogation Room |
| 13 | `05022` | Support | 어벤져스 맨션 | Avengers Mansion |
| 14 | `05023` | Upgrade | 인내력 | Endurance |
| 15 | `05033` | Upgrade | 휴식 시간 | Down Time |
| 16 | `06018` | Upgrade | 전투의 분노 | Battle Fury |
| 17 | `06025` | Support | 어벤져스 맨션 | Avengers Mansion |
| 18 | `08015` | Support | 심문실 | Interrogation Room |
| 19 | `08017` | Upgrade | 방첩 | Counterintelligence |
| 20 | `08018` | Upgrade | 첩보술 | Spycraft |
| 21 | `08024` | Upgrade | 목표 확보 | Target Acquired |
| 22 | `08030` | Upgrade | 반격 | Counterattack |
| 23 | `08031` | Upgrade | 신속 대응 | Rapid Response |
| 24 | `08032` | Upgrade | 방어 태세 | Defensive Stance |
| 25 | `09020` | Upgrade | 침착함 | Unflappable |
| 26 | `09025` | Support | 어벤져스 맨션 | Avengers Mansion |
| 27 | `10018` | Upgrade | 무술의 기예 | Martial Prowess |
| 28 | `10023` | Support | 어벤져스 맨션 | Avengers Mansion |
| 29 | `10024` | Support | 헬리캐리어 | Helicarrier |
| 30 | `10031` | Upgrade | 정전기 갑옷 | Electrostatic Armor |
| 31 | `13016` | Support | 신병 훈련소 | Boot Camp |
| 32 | `13017` | Upgrade | 매복 | Lie in Wait |
| 33 | `14016` | Upgrade | 방탄조끼 | Armored Vest |
| 34 | `14017` | Upgrade | 강철 신경 | Nerves of Steel |
| 35 | `14030` | Upgrade | 정의감 | Sense of Justice |
| 36 | `15017` | Upgrade | 히어로의 직감 | Heroic Intuition |

### A-F. 선 플레이어 (first player) — 15장

| # | 코드 | 종류 | 이름 | 영문 |
|---|---|---|---|---|
| 1 | `01116b` | MainScheme | 지하 거래 (1B) | Underground Distribution |
| 2 | `01117a` | MainScheme | 비밀 회동 (2A) | Secret Rendezvous |
| 3 | `01128` | SideScheme | 악의 지배자들 | The Masters of Evil |
| 4 | `01150` | SideScheme | 울트론의 명령 | Ultron's Imperative |
| 5 | `04112` | MainScheme | 졸라 박사의 섬 (1B) | The Island of Dr. Zola |
| 6 | `04112b` | MainScheme | 졸라 박사의 섬 (1A) | The Island of Dr. Zola |
| 7 | `04113` | MainScheme | 미친 박사 (2B) | The Mad Doctor |
| 8 | `04113b` | MainScheme | 미친 박사 (2A) | The Mad Doctor |
| 9 | `04123` | SideScheme | 실험체 | Test Subjects |
| 10 | `04130` | Minion | 잠자는 자 | The Sleeper |
| 11 | `04135` | Attachment | 뒤틀린 현실 | Twisted Reality |
| 12 | `04140` | SideScheme | 깨어난 잠자는 자 | The Sleeper Awakened |
| 13 | `07001` | MainScheme | 위기 탈출 (1B) | Breakout |
| 14 | `07001b` | MainScheme | 위기 탈출 (1B) | Breakout |
| 15 | `10028` | Treachery | 타이탄들의 충돌 | Clash Of The Titans |

### A-G. 플레이어 선택 (choose a player) — 13장

| # | 코드 | 종류 | 이름 | 영문 |
|---|---|---|---|---|
| 1 | `01010b` | AlterEgo | 캐럴 댄버스 | Carol Danvers |
| 2 | `01034` | Support | 스타크 타워 | Stark Tower |
| 3 | `01046` | Upgrade | 에너지 단검 | Energy Daggers |
| 4 | `01070` | Event | 선두 지휘 | Lead from the Front |
| 5 | `01091` | Support | 어벤져스 맨션 | Avengers Mansion |
| 6 | `01092` | Support | 헬리캐리어 | Helicarrier |
| 7 | `04006` | Event | 폭발 화살 | Explosive Arrow |
| 8 | `04018` | Event | 선두에서 지휘 | Lead from the Front |
| 9 | `05022` | Support | 어벤져스 맨션 | Avengers Mansion |
| 10 | `06025` | Support | 어벤져스 맨션 | Avengers Mansion |
| 11 | `09025` | Support | 어벤져스 맨션 | Avengers Mansion |
| 12 | `10023` | Support | 어벤져스 맨션 | Avengers Mansion |
| 13 | `10024` | Support | 헬리캐리어 | Helicarrier |

### A-H. 인원 비례 수치 ([per_hero]) — 16장

| # | 코드 | 종류 | 이름 | 영문 |
|---|---|---|---|---|
| 1 | `01107` | SideScheme | 부수고 털고 | Breakin' & Takin' |
| 2 | `01109` | SideScheme | 폭탄 소동 | Bomb Scare |
| 3 | `01125` | SideScheme | 방어 네트워크 | Defense Network |
| 4 | `01126` | SideScheme | 불법 무기 공장 | Illegal Arms Factory |
| 5 | `01161` | SideScheme | 개인적 도전 | Personal Challenge |
| 6 | `01171` | SideScheme | 임박한 과부하 | Imminent Overload |
| 7 | `01176` | SideScheme | 프시케-마그니트론 | The Psyche-Magnitron |
| 8 | `02004` | MainScheme | 적대적 인수 (1B) | Hostile Takeover |
| 9 | `02006a` | Environment | 범죄 조직 | Criminal Enterprise |
| 10 | `02010` | SideScheme | 오스코프 제조 공장 | Oscorp Manufacturing |
| 11 | `02045` | Treachery | 전기 충격 요법 | Shock Therapy |
| 12 | `04045` | Ally | 스파이더맨 | Spider-Man |
| 13 | `04055` | SideScheme | 바이퍼의 야망 | The Viper's Ambition |
| 14 | `04064` | Attachment | 크로스본즈의 기관총 | Crossbones' Machine Gun |
| 15 | `04071` | SideScheme | 몰린 직원들 | Cornered Staff |
| 16 | `08027` | SideScheme | 고용된 살인자 | Killer for Hire |

> **집계 규칙**: 본문(`textEn`)·한국어 본문(`text`)·부스트 문단(`boostText`) 세 필드의 합집합. 영문만 있는 카드(예: `04096b`)와 한국어만 있는 카드(예: `04112b`)가 모두 포함된다. "다른 히어로"는 안트맨·와스프의 *"다른 히어로 형태로 전환"*(12005·12020·13020)을 플레이어 개념으로 오인하지 않도록 `each other hero` 영문 표현만 잡았다.


---

## 부록 B. 분리 대상 필드 전체표 (엔진 실측)

### B-1. `PlayerState`로 이동 — 필드 58개

| # | 필드 | 파일:줄 | 분류 |
|---|---|---|---|
| 1~4 | `Deck` `Hand` `Discard` `Play` | Game.cs:13~16 | 카드 구역 |
| 5~9 | `Identity` `HeroDef` `AlterDef` `Form` `FormChangedThisRound` | Game.cs:33~43 | 신원 |
| 10~13 | `ScientistUsed` `HeroAbilityUsed` `FuturistUsed` `ObjectUsed` | Game.cs:44~48 | 1회 플래그 |
| 14~16 | `AerialTemp` `LeadFromTheFront` `HelicarrierBonus` | Game.cs:52~54 | 보정 |
| 17~19 | `AllyDiscountUsed` `AvengerAllyDiscount` `AvengersAssembleUsed` | Wave1.cs:16~20 | 보정 |
| 20~22 | `EventDamageBonus` `EventThreatBonus` `_bonusSource` | Wave1.cs:22~24 | 보정 |
| 23 | `Wave1BPhaseUsed` | Wave1B.cs:20 | 1회 플래그 |
| 24~29 | `DesperateDefenseUsed` `OdinsonUsed` `BannerResearchUsed` `MissionPrepUsed` `AttackBoost` `AttackBoostOverkill` | Wave1B.cs:23~32 | 1회/1회성 |
| 30 | `EnemyAttackDamage` | Wave1B.cs:36 | 1회성 |
| 31~33 | `InvocationTop` `InvocationSummary` `InvocationDiscard` | Wave1B.cs:44~47 | 영웅 전용 덱 |
| 34 | `CancelBoostAbility` | Wave1B.cs:1743 | 1회성 |
| 35 | `EventCostPenalty` | Wave1B.cs:1978 | 보정 |
| 36~38 | `Size` `TinyHeroDef` `GiantHeroDef` | V192.cs:22~28 | 3면 변신 |
| 39~44 | `V192PhaseUsed` `V192RoundUsed` `V192HandBonus` `V192RoundAtk/Thw/Def` | V192.cs:45~54 | 1회 플래그 |
| 45~46 | `V192TurnAtk` `V192TurnThw` | V192.cs:57 | 보정 |
| 47 | `PlayingPayment` | V192Cards.cs:972 | 1회성 |
| 48 | `V192NoDamageStun` | V192Extra.cs:13 | 1회성 |
| 49~50 | `V193LastStandUsed` `V193SpeedReadyUsed` | V193.cs:275, 385 | 1회 플래그 |
| 51 | `Wave2PhaseUsed` | Wave2Cards.cs:57 | 1회 플래그 |
| 52 | `GoliathBoosted` | Wave2Cards.cs:280 | 보정 |
| 53 | `VillainTempAtkBonus` | WreckingCrew.cs:871 | 1회성 |
| 54~56 | `_teamworkAlly` `_wakandaTarget` `_wakandaRetaliate` | Wave1B.cs:34, PlayerActions.cs:1442~1443 | 1회성 |
| 57 | `_playTxn` (PlayTxn) | PlayerActions.cs:41 | 롤백 |
| 58 | `Wave2AspectUsedThisRound` | Wave2.cs | 1회 플래그 |

> 58개 중 **1회성(스택 스코프) 13개** — `_bonusSource` `AttackBoost` `AttackBoostOverkill` `EnemyAttackDamage` `CancelBoostAbility` `EventCostPenalty` `_teamworkAlly` `PlayingPayment` `V192NoDamageStun` `_wakandaTarget` `_wakandaRetaliate` `_playTxn` `InvocationSummary` — 는 `PlayerState`에 두되 **턴/활성화가 끝날 때 확실히 비운다**(지금은 `EndOfVillainPhase`에서만 비우는 것들이 있어 2인에서 누수).

### B-2. 새로 추가 — 플레이어 관련

| 필드 | 위치 | 의미 |
|---|---|---|
| `PlayerState.Index` `Label` `Defeated` `TurnDoneThisRound` | Players.cs | |
| `Card.Owner` `Card.EngagedWith` | Core.cs `Card` | 소유/교전 플레이어 |
| `Game.PlayerCount` `Players` `ActiveIndex` `FirstPlayerIndex` `ViewerIndex` `TurnDoneThisRound` `EncounterQueue` | Game.cs | |
| `ChoicePrompt.PlayerIndex/PlayerLabel`, `PaymentRequest.PlayerIndex` | Ui.cs | UI 자동 전환 |

---

## 부록 C. 1인 하드코딩 위치 전체 (grep 재현)

```bash
cd work/MarvelChampionsPC/MarvelChampionsPC.Engine
grep -n "MaxHp = .*Def.Hp" *.cs                       # H1~H4
grep -n "int esc = CurrentMainStage" *.cs             # H6
grep -n "int cards = 1 + SideSchemes" *.cs            # H7
sed -n '455,470p' Encounter.cs                        # H8 (per_hero 목록)
grep -n "for (int i = 0; i < 1" *.cs                  # H9
grep -n "02045\|04071\|08027\|02006a" *.cs            # H10~H11
grep -n "MaxOnePerPlayer\|InPlayByCode\|DuplicateUniqueInPlay" *.cs   # 3.9
```

| ID | 파일:줄 | 내용 |
|---|---|---|
| H1 | Game.cs:777 | 빌런 셋업 HP |
| H2 | Game.cs:1950 | 빌런 단계 전환 HP |
| H3 | Wave1.cs:1446 | 위험한 사업 단계 전환 HP |
| H4 | WreckingCrew.cs:107 | 크루 빌런 HP |
| H5 | Game.cs:107~118 | `MainSchemeMaxBase` |
| H6 | VillainPhase.cs:50, WreckingCrew.cs:257 | 에스컬레이션 |
| H7 | VillainPhase.cs:95, WreckingCrew.cs:285 | 조우 카드 수 |
| H8 | Encounter.cs | `[per_hero]` 위협 목록 — **v1.9.14 정리**(01128·01151 제외, 08027 추가) |
| H9 | Wave1.cs | `02045` — **v1.9.14 `PlayerCount`** |
| H10 | Wave2Cards.cs `OnWave2SideSchemeEnter` | `04071` — **v1.9.14 이동·수정** |
| H11 | Wave1.cs | 악명 카운터 — **v1.9.14 `2 * PlayerCount`** |
| H12 | Game.cs:1052~1092 | 인쇄 카운터 초기화(`04064` 탄약 2 등) |
| H13 | VillainPhase.cs:36~107 | 빌런 페이즈 구조(활성화 1회·배분 1회·선 플레이어 없음) |
