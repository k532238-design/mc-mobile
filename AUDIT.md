# 자동 검증기 2종 (v3.8)

새 웨이브/카드를 추가할 때 손으로 하던 **전수 확인**을 기계가 대신한다.
이번 작업에서는 **엔진·카드 로직을 고치지 않았다.** 발견한 것은 리포트로만 남긴다.
`Ui/`와 `Assets/Cards/`는 건드리지 않았다.

```
sh build_check.sh --run-tests
```

한 번에 아래 두 검증기가 돌고, 실패가 있으면 테스트 결과가 빨간불이 된다.

---

## 1) 실제 유저 경로 전수 감사

- 파일: `MarvelChampionsPC.Engine.Tests/FullUserPathAuditTests.cs`
- 리포트: `build/FULL_USER_PATH_AUDIT.md`

UI가 누르는 것과 **같은 엔진 진입점**만 쓴다:
`PlayCard` · `ActivateCard` · `HeroBasicAttack/Thwart` · `HeroAttackTarget` · `FlipForm` · `Recover` ·
`HeroSpecial`/`AlterEgoSpecial`(버튼 목록 그대로) · `EndPlayerPhase`.

돌리는 것:

| 구간 | 내용 |
|---|---|
| 영웅 실게임 | 영웅 35명 × 코어 빌런 3종(라이노·클로·울트론) = 105판(각 최대 40턴). 변신·회복·능력 버튼·손패 클릭·보드 클릭·기본 행동 |
| 덱 카드 전수 | 영웅 35명 × 자기 기본 덱 카드 전부를 **한 장씩 새 판에서** 일상/히어로 두 형태로 실제 플레이 + 발동 2회 |
| 플레이어 카드 풀 | 덱 빌딩 풀(성향·공용 동료/이벤트/업그레이드/서포트) 전체. 특성 조건 카드는 그 특성 영웅으로 재시도 |
| 고유 제한 | ◆ 고유·플레이어당 1장 카드를 두 번 내려고 할 때 막히는지 |
| 시나리오 전수 | 28종 × 1인·2인 = 56조합 × 4경로: 실게임 / 격파·승리 / 메인 음모 완료(lose 단계·단계 전환) / 패배 |

감시하는 것:

- 예외 · NullRef · 무한 루프(같은 선택창 120회 반복 또는 한 판 6,000회 선택 시 중단)
- 불변식: 위협 음수/임계치 초과, HP 초과, MaxHp 0
- 선택창: 빈 창(취소 불가), 취소 버튼과 같은 문구의 선택지, 같은 문구 선택지 2개(참고)
- 커버리지: 실제로 낸 카드 수 / 대상 카드 수, 못 낸 카드와 **못 낸 이유**

실패는 `어느 영웅/시나리오 → 어느 경로(손패클릭·발동·격파…) → 어느 카드 코드`로 출력되고,
같은 내용이 `build/FULL_USER_PATH_AUDIT.md`에 남는다.

### 알려진(수용한) 항목

`tools/user_path_audit_baseline.json` 에 있는 항목은 '알려진 문제'로 낮춰 새 회귀만 빨갛게 만든다.

- 현재 1건: 더 후드 2인에서 `24041 무장 경비원`이 '뒷면 조우 카드'로 이동했다 재등장할 때
  이전 피해(6)를 들고 나와 HP 3에 6피해 상태가 된다(이미 격파된 하수인이 보드에 남음).
  v3.8에서는 보고만 한다(엔진 `ResetCard` 미호출 경로).

### 참고로 남는 것(오류 아님)

- **난입 전용 이벤트 57종**: 통상 플레이가 불가능한 카드라 '못 냄'으로 남는다(실게임의 난입 창에서만 쓰인다).
- **특수 격파 시나리오**(수집가2·헬라·캉·시니스터 식스 등): 격파가 곧 승리가 아니라 단계 교체라
  '경로 미완료'를 참고로 기록한다.
- 같은 이름의 카드 2장(예: 자원 카드 '천재' 2장)이 한 선택창에 뜨면 '선택지 이름 중복(참고)'로 남는다.

---

## 2) 영문 원문 ↔ 데이터·코드 자동 감사

- 파일: `tools/audit_card_rules.py`
- 리포트: `build/RULE_AUDIT_REPORT.md` · 기계용: `build/rule_audit.json`

```bash
python3 tools/audit_card_rules.py                # 리포트만 (항상 exit 0)
python3 tools/audit_card_rules.py --strict       # 새 오류가 있으면 exit 1
python3 tools/audit_card_rules.py --update-baseline   # 지금 항목을 '기존 적발'로 굳힘
```

`textEn`의 인쇄 키워드를 **문장/줄 맨 앞**에서만 읽고(효과 문장 속 'gains tough' 같은 단어 제외,
`<i>규칙 설명</i>` 제외), `cards.json` 플래그·한글 본문·`Cards/Handlers/*.cs`·엔진 코드 참조와 대조한다.

| 규칙 | 검사 |
|---|---|
| R001 | 원문 인쇄 키워드가 한글 본문·데이터에 없음 / 첫 줄이 아니어서 엔진이 못 읽음 / 데이터 플래그 누락 |
| R002 | 키워드 표기·태그 때문에 엔진 파서(`Wave5Keywords`)가 못 읽음 |
| R003 | `Uses (N 카운터)` ↔ `defaultCounters`/`counterName` |
| R004 | `Hinder X`·`Victory X` 수치 불일치/누락 |
| R005 | 시나리오 `main[].lose` ↔ 원문 "lose the game" |
| R006 | 한글/영문 본문 누락 |
| R007 | 금지 표기(페이즈·(삽입 참조)·(규칙 삽입물 참조)·None) |
| R008 | 능력 문구가 있는데 `card_effects`·`[CardHandler]`·엔진 참조가 전혀 없음 |
| R009 | 영문 트리거(`Hero Action` 등)가 한글 본문에 없음(형태 제한 판정이 한글을 읽는다) |
| R010 | ★ 부스트 능력 ↔ `boostText` 누락(효과는 코드가 처리해도 UI 문구가 빈다) |
| R011 | `Peril`(위험)·`Max 1 per player` 한글 표기 누락 |
| R012 | 메인 음모 한글/영문 면 불일치 의심(A면 구성 ↔ B면 능력) |
| R013 | 인쇄 아이콘(수렁·위기·가속·증폭) ↔ `cards.json` (`hazard`·`crisis`·`accel`·`amplify`) — 기준표 `tools/scheme_icons_reference.json` |

### 인쇄 아이콘 기준표 (R013, v3.8.2)

- 기준: `tools/scheme_icons_reference.json` — MarvelCDB 전체 덤프(`build/marvelcdb_cards_all.json`)의
  `scheme_hazard` · `scheme_crisis` · `scheme_acceleration` · `scheme_amplify` 를 카드 코드별로 옮긴 표.
- 다시 만들기: `python3 tools/fix_v382_data.py --reference` (또는 `python3 tools/fix_v382_data.py` 가 cards.json 도 함께 맞춘다).
- 규칙: 기준표에 있는데 `cards.json` 값이 다르면 **높음** — 아이콘 누락(그려지지 않음)과 값 과다(엉뚱한 아이콘)를 둘 다 잡는다.
- 카드 종류로 거르지 않는다: `27190` 베놈 동료 · `27191` 심비오트 슈트는 **플레이어 카드인데도 수렁 아이콘이 인쇄**되어 있다
  (실물 카드 확인, 사악한 동기의 심비오트 카드). 기준표가 정답이고 종류는 판단에 쓰지 않는다.

### 아이콘 판정 위치 (v3.8.3 → 판정 세부 v3.8.4)

R013 이 보는 것은 **데이터(인쇄 아이콘)**이고, 그 값을 게임 판정에 쓰는 곳은 아래 네 곳뿐이다.
어느 것이든 `VillainPhase.cs` 의 `CardsInPlay()` 를 거친다(플레이 영역의 앞면 카드 — 뒷면 조우 카드 제외).

| 아이콘 | 판정 메서드 | 쓰이는 곳 |
|---|---|---|
| 수렁 Hazard | `HazardIconsInPlay()` → `HazardTotal()` → `DealEncounterCards()` | 빌런 페이즈 3단계 — 기본 1장씩 준 뒤, 수렁 1개마다 **플레이어 한 명**에게 1장 더(선 플레이어부터 순환). 1인은 1 + 수렁. (v3.8.3 까지는 모든 플레이어에게 각자 더했다 — 원작 RRG 1.8 로 수정) |
| 가속 Accel | `AccelIconsInPlay()` → `AccelTotal()` → `VillainPhaseStepOneAmount()` | 빌런 페이즈 1단계 메인 음모 위협(에스컬레이션 × 인원 + 가속 + 가속 토큰), 타워 디펜스 1단계, 사악한 동기 평판 조건 |
| 위기 Crisis | `HasCrisisInPlay()` → `Game.CrisisInPlay` | **플레이어 카드**의 메인 음모 저지·위협 제거 차단. 조우 카드·빌런·시나리오 효과는 통과한다(`ThreatRemovalSource.Encounter` · `InEncounterEffect`). 포톤 스피드·망막 디스플레이 같은 '무시' 경로는 그대로 |
| 증폭 Amplify | `AmplifyIconsInPlay()` | 부스트 카드 아이콘 +N |

시나리오 보정(`HoodExtraAccel`·`SmExtraAccel`·`W5FExtraAccel`·`SmExtraHazard`·`W5FExtraHazard`)과
가속 토큰(`MainAccel`)은 아이콘 수에 **더해** 쓴다(아이콘 데이터와 별개).

### 베이스라인

`tools/rule_audit_baseline.json` 에 있는 `(규칙, 카드코드)`는 '기존 적발'로 분리되고 테스트를 빨갛게 하지 않는다.
**v3.8 최초 감사에서 확인한 39건이 여기 들어 있다.** 카드를 고치면 `--update-baseline`으로 다시 굳힌다.
새 웨이브를 넣은 뒤에는 반드시 `--strict`로 신규 오류 0을 확인한다.

### 정확도 메모

- 코드가 예외로 처리하는 카드(`IsStalwart` 목록, 등장 시 `Status.Tough`)는 '참고'로 낮춘다.
- 효과 구현 여부는 코드/이름 참조로 판정하므로, 텍스트만 보고 처리하는 옛 카드는 '확인 필요'(R008)로 남을 수 있다.
- 조우 카드의 A/B면 원문 혼재는 R009에서 제외하고 R005·번역 검토에서 따로 본다.

---

## v3.8 최초 감사 결과 (요약)

- 실제 유저 경로: 3,566판 · 797턴 · 선택 4,807회 · 765종 중 **756종 실제 플레이(98.8%)** · 오류 0건
- 원문 감사: 2,050장 · **기존 적발 39건**(높음 3 / 중간 36) · 신규 0건 · 확인 필요 27건
- 대표 사례
  - `27045 감시팀` — `Uses (3 잠복 카운터)` 인데 `defaultCounters=0` (카운터 없이 등장)
  - `19008/19009 드랙스의 단검` — 한글엔 '제한'인데 `restricted` 플래그 없음
  - `01121 무기 상인` — `<b>쇄도.</b>` 태그 때문에 엔진이 쇄도로 읽지 못함
  - `16133 크리 중위` — '확고'(=완강) 표기라 엔진이 못 읽고, GMW 코드는 대신 강인함을 준다
  - `01076 루크 케이지`·`25013 토르` — 동료의 인쇄 '강인함'을 플레이어 카드 파서가 읽지 않음
  - `01096 라이노 (III)`, `27074/27075 베놈 (II·III)` — 원문 키워드(강인함/침착)가 한글 본문에 없음
  - `06013 추격전` 등 23장 — 능력 문구가 있는데 효과·핸들러·엔진 참조가 없음(확인 필요)
