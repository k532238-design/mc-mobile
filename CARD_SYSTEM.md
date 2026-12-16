# 카드 등록 시스템 (CARD_SYSTEM.md)

> v2.5 — 마블 챔피언스 PC판의 **카드 효과 등록 아키텍처**.
> 앞으로 새 카드를 추가하거나 기존 `switch` 카드를 옮길 때 이 문서만 보고 하면 된다.
> 이 문서의 규칙은 `CardRegistrationValidator`(자동 검증기)와 `CardSystemTests`(테스트)가 강제한다.
>
> v2.2(3단계-①)에서 코어 잔여 카드와 Wave 1 플레이어·조우 카드 전체를 이관했다 — 81장 추가,
> 트리거 9종 추가(배반·부스트·하수인 등장/격파·부가 음모 등장/격파·장착·의무·난입).
>
> v2.3(3단계-②)에서 **Wave 1B · Wave 2**를 이관했다 — 145장 등록(새 파일 4개),
> **팩 한정 디스패치(`Pack`)** 와 **자원 트리거(`Resource`)** 를 추가했다. 옛 `case` 158줄 삭제.
>
> **v2.4(3단계-③-ⓐ)** 에서 **빌런 공개 · 메인 음모 공개 · 환경 강제 반응** 트리거 3종을 추가하고,
> **코어 · Wave 1 조우 카드 전체와 플레이어 잔여분**을 이관했다 — 87장 추가(누적 371장).
>
> **v2.5(3단계-③-ⓑ)** 에서 v1.9.2 팩(**앤트맨·와스프·퀵실버·스칼렛 위치**) · **렉킹 크루** · **캉**
> 카드를 이관했다 — **136 case · 120장 추가(누적 491장, 918장 중 53%)**, 새 파일 3개.
> **강타자 트리거(`HardHitter`)** 와 **`exceptPack`**(일반 등장·격파 디스패치에서 특정 팩만 제외)을 추가했고,
> `Game.cs` 의 카드 코드 `switch` 2개(인쇄 카운터 폴백 8장 · 손패 난입 3장)도 표/데이터로 정리했다.
> 옛 `case` **179줄 삭제**(V192Cards 1102→316 · WreckingCrew 945→543 · V192Kang 574→383줄).
> 호출부가 없던 죽은 코드 3묶음(캉 ★부스트 10 · 크루 장착 11 · 캉 의무 5)은 **일부러 옮기지 않았다** — §8 참조.

---

## 1. 왜 바꿨나

예전에는 카드 효과가 `Wave1.cs`·`Wave1B.cs`·`Wave2.cs`·`PlayerActions.cs`·`Encounter.cs`·`DuoCards.cs` 등
7개 파일에 흩어진 `switch (card.Def.Code)` 안에만 있었다. 카드 한 장의 플레이·발동·등장 효과가
서로 다른 메서드에 나뉘어 있었고, 카드를 추가할 때마다 3,000줄짜리 파일을 열어 `case` 를 끼워 넣어야 했다.

새 시스템은 두 갈래로 카드를 등록한다.

| 방식 | 무엇을 맡나 | 어디에 쓰나 |
|---|---|---|
| **정형 효과 (JSON)** | 피해·위협 제거·회복·드로우·상태이상·스탯·카운터·비용·준비 등 반복되는 효과 | 대부분의 카드(현재 55장) |
| **특수 핸들러 (C#)** | 반복·분기·대상 제외처럼 "흐름"이 있는 규칙 | 정형 효과로 지저분해지는 카드(현재 436장 · 등록 476개) |

---

## 2. 동작 구조 (스트랭글러 공존)

```
PlayCard → ExecuteCard → ResolveEvent
                             ├─ ⓪ '신체적 피로' 페널티 해제(v2.4 — v2.0.0 순서로 복구)
                             ├─ ① CardSystem.TryResolveEvent(pack=null)   ← 새 시스템(등록 카드 — v192 포함 전부)
                             └─ ② switch (기존 코어 카드)

ActivateCard → ActivateCardCore
                             ├─ ① CardSystem.TryActivate(pack=null)      ← v192 포함
                             └─ ② ActivateWave2 / Wave1B / Wave1(소진 관문) / switch

OnAllyEnter
                             ├─ ① CardSystem.TryAllyEnter(pack=null)     ← v192 포함
                             └─ ② OnWave1BAllyEnter / OnWave2AllyEnter

ResolveTreachery (배반 공개)
                             ├─ ① DuoEachPlayerTreachery (2인 각 플레이어 변형)
                             ├─ ② ~ ⑤ Wave2 / Wave1B / 크루(pack="crew") / Wave1
                             └─ ⑥ CardSystem.TryTreachery(pack="", exceptPack="kang") → 옛 switch(코어)

ResolveEncounter (조우 카드 공개 — 캉)
                             트래저리: TryTreachery(pack="kang") 성공하면 ResolveTreachery 를 건너뛴다
                             하수인·부가 음모: 필드에 놓인 **뒤** ResolveV192Encounter
                                               → TryMinionEnter / TrySideSchemeEnter(pack="kang")

PutMinion / PutSideScheme / AttachEncounter
                             └─ OnWave1MinionEnter(팩 구분 없음 · 캉만 제외) · OnWave2SideSchemeEnter(팩 한정)
                                · CardSystem.TrySideSchemeEnter(pack="") · TryAttach

부가 음모 격파(CompleteSideScheme)
                             ├─ ① OnWave1SideSchemeDefeated → TrySideSchemeDefeat(exceptPack="kang")
                             └─ ② CardSystem.TrySideSchemeDefeat(pack="kang")   ← 캉 4장

렉킹 크루 강타자(부가 음모 위협 ≥ 10)
                             └─ CardSystem.TryHardHitter(pack="crew") → 07004·07019·07034·07048

OnVillainRevealed (빌런 단계 공개)
                             └─ CardSystem.TryVillainReveal → 핸들러가 extras(함께 공개된 카드) 반환

Wave2OnMainSchemeRevealed (메인 음모 공개)
                             └─ CardSystem.TryMainSchemeReveal

Wave2AfterUndefendedAttack (방어되지 않은 빌런 공격 뒤)
                             └─ CardSystem.TryEnvironmentResponse (환경 카드 4장)

BuildPaymentOptions
                             └─ AddWave1BResourceOptions → CardSystem.TryResourceOption (자원 카드)

RevealDrawnEncounterCard (배반 공개 직전)
                             └─ CardSystem.TryTreacheryCancel (손패의 난입 카드)

PlayBlockReason
                             ├─ ① CardSystem.PlayBlock
                             └─ ② 기존 조건 검사
```

* 새 시스템에 **등록된 카드만** 새 시스템이 처리하고 `true` 를 돌려준다. 등록되지 않은 카드는
  `false` 가 되어 지금까지처럼 기존 `switch` 가 처리한다. 그래서 미이관 카드의 동작은
  시스템을 도입해도 1비트도 바뀌지 않는다.
* 새 시스템이 처리한 카드의 옛 `case` 는 **반드시 지운다**. 남겨 두면 죽은 코드가 되고,
  검증기가 `이관했는데 옛 switch case 가 남아 있습니다` 오류로 잡는다.

### 팩 한정 디스패치 (`Pack`)

한 코드는 여러 팩 파일의 디스패처를 지나칠 수 있다(배반은 Wave2 → Wave1B → 크루 → Wave1 순).
그래서 `[CardHandler(..., Pack = "wave1b")]` 로 팩을 적고, 팩 메서드는
`CardSystem.TryTreachery(this, c, "wave1b")` 처럼 **자기 팩만** 디스패치한다.

* `Pack` 이 없으면(3단계-① 카드) 어느 디스패처든 처리할 수 있다 — 기존 순서가 그대로 유지된다.
* 이 규칙이 없으면 팩 메서드끼리 서로의 카드를 가로채 **실행 순서가 한 칸씩 앞당겨진다**
  (v2.3 작업 중 실제로 의무 카드 03026·05025 의 로그가 앞당겨져 조우 골든이 갈라졌다).
* 같은 코드가 **다른 시점**에 여러 번 등록되는 것은 정상이다 — 09029 는 `SideSchemeEnter`,
  04028 은 `SideSchemeEnter` + `SideSchemeDefeat`, 자원 카드 8장은 `Activate` + `Resource`,
  07010 은 `Treachery` + `Boost`, 11050 은 `SideSchemeEnter` + `SideSchemeDefeat`.
* 한 시점을 **두 팩 메서드가 모두 처리하면** 두 번 실행된다. 새 팩을 옮길 때는
  “그 코드가 지나치는 디스패처 중 **정확히 하나**만 디스패치하게” 맞춘다(예: Wave 2 하수인 등장은
  앞선 `OnWave1MinionEnter` 가 이미 처리하므로 `OnWave2MinionEnter` 는 switch 만 지웠다).

### `exceptPack` — 일반 디스패치에서 특정 팩만 빼기

`TryTreachery` · `TryMinionEnter` · `TrySideSchemeDefeat` 는 `exceptPack` 을 받는다.
일반(팩 구분 없음) 디스패처가 여러 개 있는 자리에서, **자기 전용 자리**를 가진 팩을 빼는 장치다.

| 팩 | 자기 자리 | 빠지는 일반 자리 |
|---|---|---|
| `kang` (배반) | `ResolveEncounter` — 공개 즉시(카드를 버리기 **전에** 해결하는 기존 순서) | `ResolveWave1Treachery`(마지막 catch-all) |
| `kang` (하수인) | `ResolveEncounter` — **필드에 놓인 뒤** | `OnWave1MinionEnter`(PutMinion 안) |
| `kang` (부가 음모 격파) | `CompleteSideScheme` 의 캉 자리 | `OnWave1SideSchemeDefeated` |

* `Pack` 만으로는 "여기서는 처리하지 마라"를 표현할 수 없다(`pack=null` 은 전부와 매칭된다).
* 빠뜨리면 그 카드는 **한 번의 공개에 두 번 실행**된다(로그·상태가 둘 다 갈라진다).

### 코어 디스패치 = `CoreOnly`(`pack = ""`)

코어 카드의 옛 `switch` **자리**에는 `CardSystem.TryXxx(this, c, CardSystem.CoreOnly)` 를 둔다.
`CoreOnly`(`""`)는 **`Pack` 이 적히지 않은 핸들러만** 디스패치한다.

* `pack == null` 은 “팩 구분 없이 전부”라서, 팩 메서드가 이미 처리한 카드를 한 번 더 실행한다.
  (v2.4 작업 중 `PutSideScheme` 에서 이 실수로 04055·02010 이 두 번 해결돼 테스트 12건이 갈라졌다.)
* 하수인 등장처럼 팩 메서드가 **팩 구분 없이**(`OnWave1MinionEnter`) 디스패치하는 자리는
  코어 자리에서 따로 부르지 않는다 — 부르면 두 번 실행된다.

### 파일 지도

| 파일 | 역할 |
|---|---|
| `MarvelChampionsPC.Engine/Cards/CardSystem.cs` | 진입점·디스패치·데이터 로딩·핸들러 레지스트리·통계 |
| `Cards/CardEffectSchema.cs` | 효과 데이터 모델(EffectNode·ValueSpec·Condition) |
| `Cards/CardEffectParser.cs` | `card_effects.json` 파서 |
| `Cards/CardEffectInterpreter.cs` | 정형 효과 op 실행기 |
| `Cards/CardRuntime.cs` | 카드 코드가 게임 상태에 접근하는 유일한 파사드 |
| `Cards/CardHandler.cs` | `[CardHandler]`·`ICardHandler`·기능 인터페이스 |
| `Cards/CardRegistrationValidator.cs` | 자동 검증기(오류/경고) |
| `Cards/Handlers/SpecialCardHandlers.cs` | 특수 카드 핸들러 모음(파일당 팩 하나) |
| `Cards/Handlers/Wave1Handlers.cs` | Wave 1 플레이어 카드(이벤트·발동·동료 등장) |
| `Cards/Handlers/Wave1EncounterHandlers.cs` | Wave 1 조우 카드(배반·부스트·하수인·부가 음모·장착·의무) |
| `Cards/Handlers/CoreHeroHandlers.cs` | 코어 영웅 전용 카드 + 블랙 팬서 '특별' + 스파이더센스 난입 |
| `Cards/Handlers/Wave1BHandlers.cs` | Wave 1B 플레이어 카드(이벤트·발동·동료 등장·의무·배반) |
| `Cards/Handlers/Wave1BEncounterHandlers.cs` | Wave 1B 조우 카드(부가 음모 등장 2장) + 남긴 것의 이유 |
| `Cards/Handlers/Wave1BResourceHandlers.cs` | Wave 1B 자원 카드 8장(`Resource` 트리거) |
| `Cards/Handlers/Wave2Handlers.cs` | Wave 2 전체(이벤트·발동·동료·의무·배반·하수인·부가 음모·장착) |
| `Cards/Handlers/Wave2VillainHandlers.cs` | Wave 2 빌런 공개 9 · 메인 음모 5 · 환경 반응 4 |
| `Cards/Handlers/Wave3GmwHandlers.cs` | **v2.7** 갤럭시의 수배자들 89개 등록 — 그루트·로켓 이벤트/발동, 캠페인 마켓 28장, 시나리오·모듈러 배반/하수인/부가 음모/장착 (v2.8: 16135·16137 추가) |
| `Cards/Handlers/Wave3StarLordHandlers.cs` | **v2.8** 스타로드 17개 등록 — 이벤트·발동·동료·장착·자원·의무 |
| `Cards/Handlers/Wave3GamoraHandlers.cs` | **v2.8** 가모라 17개 등록 — 이벤트·발동·동료·장착·배반·의무 |
| `Cards/Handlers/Wave3DraxHandlers.cs` | **v2.8** 드랙스 12개 등록 — 이벤트·발동·자원·장착·배반·의무 |
| `Cards/Handlers/Wave3VenomHandlers.cs` | **v2.8** 베놈 16개 등록 — 이벤트·발동·동료·부스트·의무 |
| `Wave3Hero.cs` | **v2.8** 영웅 4종 카드 밖 규칙 — 뒷면 조우·복수 카운터·공생체 유대·기교/정밀함·난입 창 |
| `Gmw.cs` | **v2.7** GMW 공통 엔진 훅 — 성장 카운터·초과 피해·밀라노·수집품·파워 스톤·기법·컬렉션/승리 영역 |
| `GmwScenarios.cs` | **v2.7** 시나리오 5종 준비와 진행(바둔 함선·컬렉션·도서관 미궁·네뷸라 함선·크리 지휘함) |
| `GmwCampaign.cs` | **v2.7** 갤럭시 캠페인 저장 슬롯 — 유닛·마켓·스냅샷·익스퍼트 체력 이월 |
| `Cards/Handlers/CoreVillainHandlers.cs` | 코어·Wave 1 빌런 공개 12장 |
| `Cards/Handlers/CoreEncounterHandlers.cs` | 코어·Wave 1 배반 35장 |
| `Cards/Handlers/CoreEncounterEnterHandlers.cs` | 코어·Wave 1 하수인 등장 4 · 부가 음모 등장 8 · 장착 3 |
| `Cards/Handlers/CorePlayerHandlers.cs` | 코어 플레이어 잔여 7장(이벤트 4·동료 1·발동 2) |
| `Cards/Handlers/V192Handlers.cs` | v1.9.2 팩(앤트맨·와스프·퀵실버·스칼렛 위치) 69개 등록 — 이벤트·발동·동료 등장 |
| `Cards/Handlers/WreckingCrewHandlers.cs` | 렉킹 크루 51개 등록 — 배반·부스트 ★·강타자 |
| `Cards/Handlers/KangHandlers.cs` | 과거와 미래의 캉 16개 등록 — 배반·하수인 공개·부가 음모 등장/격파 |
| `Cards/CardLookupTables.cs` | 효과가 아닌 카드별 데이터(플레이 조건·장착 대상·해제 요구) 표 |
| `Data/card_effects.json` | 정형 효과 선언(카드 코드 → 트리거별 op 목록) |

---

## 3. 새 카드 추가 절차 (정형 효과)

### 3-1. cards.json 에 카드 정의를 넣는다

기존 방식 그대로다. 코드·이름·종류·비용·스탯·효과문·`defaultCounters`·`unique`·`maxOnePerPlayer` 등을 채운다.

### 3-2. `Data/card_effects.json` 에 효과를 선언한다

```json
"01054": {
  "note": "어퍼컷 — 적 하나에게 피해 5 (공격)",
  "event": [
    { "op": "attack", "title": "공격 대상", "amount": 5, "heavy": true, "animate": "5", "pause": 280,
      "noTarget": "say:대상이 없어 효과가 사라집니다." }
  ]
}
```

* 최상위 키는 **카드 코드**, 그 아래 트리거 키는 `event`(이벤트 사용) · `allyEnter`(동료 등장) · `activate`(발동)이고,
  조우·영웅 카드는 `treachery`(공개될 때) · `boost`(★) · `minionEnter` · `minionDefeat` · `sideSchemeEnter` ·
  `sideSchemeDefeat` · `attach` · `obligation` · `interrupt`(난입)도 쓴다.
* 효과는 **배열 순서대로** 실행된다. 카드가 "피해 → 드로우" 순이면 그 순서로 적는다(로그 순서까지 같아야 한다).
* `note` 는 사람이 읽는 메모다(검증 대상 아님).

### 3-3. 빌드·검증

```sh
cd /workspace/work/MarvelChampionsPC
sh build_check.sh --run-tests        # 컴파일 + 테스트(검증기 포함) — 2,649 통과 기준
sh golden_solo_check.sh              # 1인 골든 12/12

D="env DOTNET_ROOT=/workspace/.dotnet DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 \
      /workspace/.dotnet/dotnet /workspace/build/out/MarvelChampionsPC.Engine.Tests.dll"
$D --card-golden build/out/card_golden_fresh.json
python3 compare_card_golden.py /workspace/build/card_golden_v200.json build/out/card_golden_fresh.json          # 765/765
$D --card-golden --hero build/out/card_golden_hero_fresh.json
python3 compare_card_golden.py /workspace/build/card_golden_hero_v200.json build/out/card_golden_hero_fresh.json # 1,236/1,236
$D --encounter-golden build/out/encounter_fresh.json
python3 compare_card_golden.py /workspace/build/encounter_golden_v200.json build/out/encounter_fresh.json        # 715/715
$D --duo-smoke 60 0                  # 2인 스모크 — 예외 0건 (시드 0~5 로 돌려 본다)
```

`CardSystemTests` 의 `등록 검증 오류 0건` 이 실패하면 콘솔에 어떤 카드의 어떤 필드가 문제인지 찍힌다.

### 3-4. 이관이면 옛 case 를 지운다

기존 `switch` 의 해당 `case "코드":` 블록을 삭제한다. 지우지 않으면 검증기가 오류로 잡는다
(중복 처리 위험). 삭제 후 `--card-golden` 으로 그 카드의 로그·상태 해시가 이관 전과 같은지 확인한다.

### 3-5. 실전 체크리스트 (새 카드 / 이관 — 이 순서로)

1. **데이터 먼저** — `cards.json` 에 카드 정의(`defaultCounters`·`counterName`·`maxOnePerPlayer` 포함).
   `cards.json` 은 손대지 말라는 지시가 있으면 여기서 멈추고 보고한다.
2. **어느 방식인가** — 피해·위협·회복·드로우·상태·스탯·카운터·비용만이면 **정형 효과(JSON)**(§3-2).
   반복 선택·대상 제외·자원 지불·카드 밖 상태가 끼면 **핸들러(C#)**(§5).
3. **핸들러를 쓴다면** — 파일은 **팩 하나에 하나**(`Cards/Handlers/<팩>Handlers.cs`), `[CardHandler(코드, Trigger = …, Pack = "<팩>")]`.
   본문은 옛 `case` 를 **글자 그대로**(로그 문구·`Say` 호출 순서·`Ui.Animate`/`Pause` 순서까지) 옮긴다.
   `Game` 의 `private` 멤버를 만졌다면 `internal`/`public` 으로 넓히고 그 사실을 커밋 설명에 남긴다.
4. **디스패치 자리를 정한다** — 이 카드가 지나치는 디스패처를 **전부** 적어 보고, **정확히 한 곳**에서만 처리되게 한다.
   * 일반(팩 구분 없음) 자리가 여럿이면 `exceptPack` 으로 자기 자리만 남긴다(§「`exceptPack`」).
   * 같은 코드가 두 시점(예: 배반+부스트)에 걸치는 것은 정상 — 시점마다 따로 등록한다.
5. **옛 case 삭제** — 안 지우면 검증기가 오류로 잡는다.
6. **검증** — `sh build_check.sh --run-tests`(검증기 포함) → 골든 3종 → `--duo-smoke`.
   조우 카드면 `--encounter-golden`, 플레이어 카드면 `--card-golden`(+`--hero`).
7. **테스트 추가** — 새 트리거·새 장치를 만들었으면 `MigrationVxxTests` 에 **등록 확인 + 실제 발동 1건 + 부정 1건**을 넣는다.
   죽은 코드를 일부러 남겼다면 "미등록"도 테스트로 고정한다(누가 나중에 등록해 동작이 바뀌는 것을 막는다).
8. **문서** — 이 문서 §8 통계표와 남긴 것 표를 갱신한다.
9. **대상 범위 확인(필수)** — 카드 원문이 **"당신/자신"(그 플레이어만)** 인지 **"플레이어 1명을 정해"(다른 플레이어도)** 인지 적는다.
   * 1인(솔로)에서는 선택 창 없이 자기 자신에게 적용되어야 한다 — `rt.PlayerCount > 1` 가드.
   * 2인에서만 `choosePlayer: true`(정형) / `ChooseOnePlayer(...)`(핸들러)로 플레이어를 고른다.
   * 원문이 "당신"인데 타인을 고를 수 있으면 **버그**다. `textEn` 의 `choose a player` / `you` 를 대조한다.
   * 예) 어벤져스 맨션(01091·05022…) · 헬리캐리어(01092·10024) · 스타크 타워(01034) · 에너지 단검(01046)은
     원문이 "플레이어 1명"이라 2인에서 고르는 것이 맞다. 반대로 "당신의 히어로" 류는 고를 수 없다.
10. **난입 UI 기준(필수)** — 난입은 **모두 '손패에서 난입 가능' 방식**으로 낸다(카드가 빨갛게 빛나고,
    클릭하면 곧바로 발동, 아래에 [넘어간다]). 새 난입 카드도 예외 없다.
    * 엔진은 `ChoicePrompt { Mode = ChoiceMode.Interrupt }` 에 **선택지 Tag = Card** 로 넣는다
      (`RunReactions` 가 ReactionOffer 를 `Choice.Data` 에 담는 방식을 따른다).
    * 플레이 영역에 이미 깔려 있는 업그레이드·서포트의 난입도 같은 방식으로 그 카드를 눌러 발동한다
      (별도 확인 창을 띄우지 않는다 — 같은 뜻의 창이 두 번 뜨면 안 된다).
    * 카드가 아닌 선택지(예/아니오)가 섞이는 난입만 목록 창을 쓴다.

**실제 체감 속도(2026-12-04, v2.5 작업 기준)** — 카드 한 장은 대개 **표에 한 줄 또는 핸들러 한 클래스**다.
이번처럼 136 case 를 한 번에 옮길 때는 ① 옛 switch 본문을 기계적으로 뽑아 핸들러 클래스로 만들고
(`g.` 접두어만 붙이는 변환) ② 컴파일 오류로 빠진 접두어를 잡고 ③ 골든으로 확인하는 순서가 가장 빠르다.
카드 몇 장을 손으로 더할 때는 파일 하나에 클래스 하나를 붙이는 것으로 끝난다(3,000줄 파일을 열지 않는다).

---

## 4. 정형 효과 op 레퍼런스

### 4-1. 공통 필드

| 필드 | 뜻 |
|---|---|
| `op` | 효과 종류(필수) |
| `amount` | 수치. 숫자 또는 수치식 `{ "base": 3, "bonus": [ { "when": "paid:mental", "add": 1 } ] }` |
| `target` | 대상 종류: `enemy` `minion` `villain` `identity` `source` `scheme` `ally` `character` `enemies` `none` |
| `title` | 대상 선택 창 제목(기본: 카드 이름) |
| `noTarget` | 대상이 없을 때: `"수행 안 함"`(기본) · `"say:문구"` · `"silent"` |
| `useContextTarget` | 앞 op 가 고른 대상을 그대로 쓴다(`pick` 과 함께) |
| `when` | 조건(`require`·`if`·`say`) |
| `say` | 로그 문구(`{name}` `{target}` `{amount}` `{hero}` `{counters}` 치환) |

### 4-2. op 표

| op | 주요 필드 | 하는 일 |
|---|---|---|
| `attack` | amount, heavy, piercing, strike, animate, pause, silent, banner, allowVillain/Minions, ignoreGuard, captureStatus, drawIfTargetHadStatus | 적을 골라 **공격**(`StrikeAndRetaliate`) |
| `damage` | target, amount, heavy, animate, pause, animateBanner | 공격이 아닌 **피해**(`DealDamage`). `target:"enemies"` 면 각 적 |
| `thwart` | amount, source, asThwart, optional, drawIfLastThreat | 음모를 골라 **위협 제거**(`RemoveThreat`) |
| `heal` | target, amount, ready, hurtOnly, allyHurtOnly, forceChoose | **회복** |
| `draw` | amount, eachPlayerIfMulti, choosePlayer, say, sayMulti, sayChosen, sayAfter | **드로우** |
| `status` | target, status(stunned/confused/tough) | **상태이상** 부여 |
| `stat` | target, atk/thw/def, say, animate | **스탯 보너스**(페이즈/라운드) |
| `lead` | say, sayMulti | 선두 지휘(`LeadFromTheFront`) |
| `pick` | target, amount, … | **대상만 미리 고르기**(ctx.Target) |
| `require` | when, say, sound | 조건을 만족하지 않으면 문구·소리 후 **중단** |
| `counter` | delta, require, exhaust, say, discardWhenEmpty, sayEmpty | 카드 **카운터** 증감(+소진·버림) |
| `setCounter` | value, onlyIfZero | 카운터 **초기화** |
| `discardIfEmpty` | reason | 카운터가 0이면 카드 버리기 |
| `costBonus` | value, assign, choosePlayer | 다음 카드 **비용 감소** |
| `avengerDiscount` | value | 다음 [[어벤져]] 동료 비용 감소 |
| `ready` | target | **준비**(소진 해제) |
| `exhaust` | — | 카드 소진 |
| `aerial` | — | 이번 페이즈 [[비행]] |
| `choose` | title, message, options[{label,effects}] | **선택지** 분기 |
| `if` | when, then[], else[] | **조건 분기** |
| `capture` | what, status, as | 상태를 **미리 기억**(공격 전 판정) |
| `say` / `banner` / `sound` / `discardSource` | text / kind / reason | 로그·연출·소리 |

### 4-3. 조건 문법 (`when`)

| 예 | 뜻 |
|---|---|
| `form:hero` / `form:alter` | 형태 |
| `paid:mental` `paid:physical` `paid:energy` `paid:any` | 결제한 자원 종류 |
| `aerial` | 비행 중 |
| `counter>0` `heroDamage>0` `hurtAllies>0` `playerCount>1` `villainStage>=2` | 수 비교 |
| `trait:Avenger` | 아이덴티티 특성 |
| `status:stunned` `status:confused` | (기억한) 대상 상태 |
| `enemyAlive` | 대상이 아직 적으로 필드에 있음 |
| `exhausted` / `!exhausted` | 카드 소진 여부 |
| `A and B` / `A or B` | 논리연산 |

> **주의** — 로그 문구가 원본과 한 글자라도 다르면 카드 골든 해시가 갈라진다.
> 기존 `case` 를 옮길 때는 `Say(...)` 문자열을 그대로 복사하고, `Say` 의 **호출 순서**까지 맞춘다.

---

## 5. 특수 카드 핸들러 (C#)

정형 효과로 표현하면 오히려 읽기 어려운 카드(반복 선택, 대상 제외, 자원 지불 요구 등)는 핸들러로 쓴다.

```csharp
[CardHandler("10005", Trigger = CardTrigger.Event)]
public sealed class ThunderclapHandler : IEventCardHandler
{
    public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
    {
        var chosen = new List<Card>();
        for (int n = 0; n < 3 && !rt.GameEnded; n++)
        {
            Card t = rt.PickEnemy("썬더클랩 (" + (n + 1) + "/3) — 피해 3", true, true, false, chosen);
            if (t == null) break;
            chosen.Add(t);
            rt.Animate(AnimKind.HeroStrike, t.Uid, "3");
            rt.Pause(180);
            rt.StrikeAndRetaliate(rt.Identity, t, 3, "썬더클랩", true);
        }
    }
}
```

| 인터페이스 | 트리거 |
|---|---|
| `IEventCardHandler.ResolveEvent` | 이벤트 카드 사용 |
| `IAllyEnterHandler.OnEnterPlay` | 동료 등장 |
| `IActivateHandler.Activate` | 업그레이드·서포트·동료 발동 |
| `IPlayBlockHandler.BlockReason` | 플레이 제한(불가 사유 문자열) |
| `ITreacheryHandler.ResolveWhenRevealed` | 배반 카드 '공개될 때' |
| `IBoostHandler.ResolveBoost` | 부스트 카드 ★ 효과(공격이 피해를 입혔는지 전달) |
| `IMinionEnterHandler.OnMinionEnter` | 하수인 등장 |
| `IMinionDefeatHandler.OnMinionDefeated` | 하수인 격파 |
| `ISideSchemeEnterHandler.OnSideSchemeEnter` | 부가 음모 등장 |
| `ISideSchemeDefeatHandler.OnSideSchemeDefeated` | 부가 음모 격파 |
| `IAttachHandler.Attach` | 장착 카드 부착 대상 — **bool**: 붙였으면 true, 못 붙였으면 false(기본 경로로) |
| `IObligationHandler.ResolveSecondOption` | 의무 카드 두 번째 선택지 |
| `IInterruptHandler.TryCancel` | 손패의 카드로 조우 공개 취소(취소했으면 true) |
| `IResourceHandler.AddResourceOption` | 결제할 때 그 카드를 자원으로 쓰는 선택지(쓸 수 있으면 opts 에 추가하고 true) |
| `IVillainRevealHandler.OnVillainRevealed` | 빌런 단계가 새로 공개될 때 — 함께 공개되는 카드 코드를 `extras` 에 넣는다 |
| `IMainSchemeRevealHandler.OnMainSchemeRevealed` | 메인 음모가 다음 단계로 공개될 때 |
| `IEnvironmentResponseHandler.OnUndefendedAttack` | 방어되지 않은 빌런 공격 뒤 환경 카드의 강제 반응(앱소빙 맨) |
| `IHardHitterHandler.OnHardHitter` | 렉킹 크루 부가 음모의 위협이 10 이상일 때의 강타자 계열(07004·07019·07034·07048). `index` = 그 음모가 달린 빌런의 순서(0~3) |

> `IAttachHandler` 가 `void` 가 아니라 `bool` 인 이유 — 04117~04119·04135 처럼 "붙일 대상이 없으면"
> 기존 코드가 `return false` 로 **빌런에게 붙이는 기본 경로**로 넘겼다. 핸들러가 삼키면 카드가
> 영영 붙지 않으므로, 못 붙였을 때는 false 를 돌려 기본 경로를 살린다.
>
> `Resource` 트리거는 카드 자체의 효과가 아니라 **결제 순간**에 불린다. `BuildPaymentOptions` 가
> 플레이 영역을 훑는 그 루프 안에서 카드마다 디스패치하므로 선택지 순서가 예전과 같다.

규칙:

1. **게임 상태는 `CardRuntime` 과 그 `Game` 공개 API로만** 접근한다. `Game` 의 private 필드를 직접 만지지 않는다
   (조우 카드처럼 기존 `Game` 메서드를 그대로 불러야 하는 경우는 `rt.Game.X()` 공개 메서드를 쓴다).
   기존 switch 본문이 쓰던 `private` 멤버는 옮길 때 `internal`/`public` 으로 **넓혔다**(v2.5: `V192DiscardTopBoost`
   · `V192RemoveDivided` · `V192DealDivided` · `SharesTraitWithHero` · `V192PayNeed` · `VillainSchemeAct`, 그리고
   `_crewRevealDepth` 는 `CrewRevealDepth` 프로퍼티로 열었다). 동작은 그대로다.
2. 한 카드의 규칙은 **한 클래스**에 모은다. 여러 코드를 맡기려면 `[CardHandler]` 를 여러 번 붙인다.
3. 같은 카드·같은 트리거를 **정형 효과와 핸들러가 동시에 맡을 수 없다**(검증기 오류).
4. 로그·연출 순서는 옛 `case` 와 똑같이 유지한다(카드 골든으로 확인).
5. **하수인·부가 음모 핸들러의 `When Revealed` 는 `rt.IsRevealed` 로 가른다 (v3.15.8)** —
   원작 RRG: 카드의 '공개될 때'(When Revealed) 능력과 '공개될 때' 키워드(쇄도·선동)는 그 카드가 **공개**될 때만
   실행하고, 다른 카드의 효과로 **플레이에 놓인**(put into play — 찾아서 놓기·★부스트·셋업) 경우에는 실행하지 않는다.
   `Encounter.PutMinion(c, isRevealed)` · `PutSideScheme(c, source, isRevealed)` 가 `CardEventContext.IsRevealed` 로
   그 시점을 넘기고, 핸들러는 `CardRuntime.IsRevealed`(디스패치 문맥이 없으면 true) 로 읽는다.
   · '공개될 때' **만** 있는 핸들러는 본문 맨 앞에 `if (!rt.IsRevealed) return;`
   · 진입 동작(교전·신속·강인함·경호·"교전한 뒤" 강제 반응)과 정적 능력은 게이트하지 **않는다**.
   · `card_effects.json` 은 조건식 `revealed` / `putIntoPlay` 로 같은 판단을 쓸 수 있다.
6. **Hinder(방해) X 는 `PutSideScheme` 한 곳에서 '시작 위협 + X×인원'으로 더한다 (v3.15.9)** —
   원작 RRG 1.6: "When a card with the hinder X keyword **enters play**, place X threat on that card."
   (1.4의 'is revealed' 문구가 1.6에서 'enters play'로 개정 — 공개·놓기(put into play)·셋업을 가리지 않는다.)
   · `SideSchemeHinderThreat(c)` = `SideSchemeHinderPerHero(code)` × `PlayerCount`
   · `SideSchemeHinderPerHero` 는 본문 파서 `CardDef.HinderPerHero` → GMW·MTS 표 순서로 읽는다(표의 0 은 'Hinder 없음').
   · 팩별 표가 시작 위협을 **덮어쓰던** v2.7~v3.10 방식은 폐기. 새 팩은 데이터 본문만 있으면 자동으로 붙는다.

---

## 6. 자동 검증기 (`CardRegistrationValidator`)

`CardSystemTests` 가 매 빌드마다 호출하고, 아래를 검사한다.

| 검사 | 오류/경고 |
|---|---|
| cards.json 에 없는 코드 | 오류 |
| 알 수 없는 op·필드·대상·상태이상·조건식 | 오류 |
| 카드 종류와 트리거 불일치(등장은 동료, 배반은 배반 카드, 하수인은 하수인 …) | 오류 |
| 정형 효과와 핸들러의 중복 등록 | 오류 |
| 핸들러가 해당 트리거 인터페이스 미구현 | 오류 |
| 인쇄 문구 "플레이어당 최대 1장" ↔ `maxOnePerPlayer` 불일치 | 오류 |
| 이관했는데 같은 시점의 옛 `switch case` 가 남음(메서드→시점 표로 판정 — `TriggerHardHitter` → `HardHitter` 도 포함) | 오류 |
| 카운터 op 인데 `defaultCounters` 0 | 경고 |
| `[per_hero]` 인쇄인데 효과 미등록 | 경고 |
| "각 플레이어"·"플레이어를 정해" 인쇄인데 2인 분기 op 없음 | 경고 |
| 고유 문구인데 `unique` 없음 | 경고 |

> **팩 한정 디스패치의 정합성(`Pack`·`exceptPack` 이 실제로 어느 디스패처에서 처리되는지)은 검증기 범위 밖**이다.
> 팩을 새로 옮길 때는 “이 코드가 지나치는 디스패처 중 정확히 하나만 디스패치하는가”를 사람이 맞추고,
> 골든 3종으로 확인한다(두 곳이 처리하면 효과가 두 번 실행된다).
>
> 같은 코드가 **두 시점**에 걸치는 것은 정상이다(예: 02035 는 배반이면서 부스트).
> 검증기는 `case` 가 들어 있는 메서드가 어느 시점의 디스패처인지 알아보고 **같은 시점만** 중복으로 잡는다.
> 2인 전용 `DuoEachPlayer*` 메서드는 별도 층이라 판정에서 제외한다(아래 9장).

---

## 7. 회귀 안전망 — 카드 골든 · 조우 골든 · 영웅 골든

### 7-1. 카드 골든 (기본 카드 255장)

카드 한 장씩 정해진 상태에서 플레이(+발동)하고 상태·로그 SHA-256 을 남긴다.
플레이어 카드 255장 × (히어로 형태 · 일상 형태 · 2인) = **765회**.

```sh
# 지금 엔진으로 실행
dotnet build/out/MarvelChampionsPC.Engine.Tests.dll --card-golden build/out/card_golden_fresh.json
# 이관 전(v2.0.0) 기준과 대조
python3 compare_card_golden.py build/card_golden_v200.json build/out/card_golden_fresh.json
```

### 7-2. 영웅 골든 (`--hero`) — 영웅 전용 카드 포함

기본 카드 골든은 `faction: hero` 카드를 뺐다. `--hero` 를 붙이면 영웅 시그니처 카드까지 포함해 **1,236회**(412장 × 3)를 돌린다.
기준 파일은 `build/card_golden_hero_v200.json`(이관 전 v2.0.0 엔진으로 생성).

```sh
dotnet build/out/MarvelChampionsPC.Engine.Tests.dll --card-golden --hero build/out/card_golden_hero_fresh.json
python3 compare_card_golden.py build/card_golden_hero_v200.json build/out/card_golden_hero_fresh.json
```

### 7-3. 조우 골든 (`--encounter-golden`) — 배반·하수인·부가 음모·장착·의무

조우 카드가 든 상태를 만들고 **그 시점의 효과만** 해결한 뒤 상태·로그 해시를 남긴다.
종류별로 변형을 돌린다 — 배반(`reveal`·`boost`), 하수인(`enter`·`defeat`·`boost`), 부가 음모(`enter`·`defeat`),
장착(`attach`·`boost`), 의무(`obligation`). 현재 **715회**. 기준 `build/encounter_golden_v200.json`.

```sh
dotnet build/out/MarvelChampionsPC.Engine.Tests.dll --encounter-golden build/out/encounter_fresh.json
python3 compare_card_golden.py build/encounter_golden_v200.json build/out/encounter_fresh.json
```

### 7-4. 기준 파일 원칙

기준 파일 `build/card_golden_v200.json` 은 **이관 전 v2.0.0 소스**(`build/baseline_v200_src/`)로 만들었다.
카드 등록 시스템을 손본 뒤 이 대조가 맞지 않으면, 그 카드는 동작이 바뀐 것이다.

**기준은 다시 만들지 않는다.** 3단계 이후 모든 이관도 이 v2.0.0 기준과 대조한다(같은 앵커).
의도적으로 동작을 바꾸는 버그 수정을 할 때만, 그 카드의 기준 항목을 근거와 함께 갱신한다.

기준을 새로 만들어야 할 때(예: 새 카드 팩을 추가해 대상 카드가 늘었을 때):

```sh
# 1) 이관 전 소스로 엔진 + 하니스 빌드
CSC=/workspace/.dotnet/sdk/8.0.428/Roslyn/bincore/csc.dll
B=/workspace/build/baseline_v200_src
/workspace/.dotnet/dotnet exec $CSC -nologo -noconfig -nostdlib -target:library -langversion:12 -nullable:disable \
  -out:/workspace/build/baseline_out/MarvelChampionsPC.Engine.dll @/workspace/build/out/core.rsp $B/MarvelChampionsPC.Engine/*.cs
/workspace/.dotnet/dotnet exec $CSC -nologo -noconfig -nostdlib -target:exe -langversion:12 -nullable:disable \
  -out:/workspace/build/baseline_out/CardGolden.dll @/workspace/build/out/core.rsp \
  -r:/workspace/build/baseline_out/MarvelChampionsPC.Engine.dll \
  $B/MarvelChampionsPC.Engine.Tests/StubUi.cs MarvelChampionsPC.Engine.Tests/CardGolden.cs /workspace/build/tools/CardGoldenMain.cs
# 2) 기준 생성 (baseline_out/Data/cards.json 과 CardGolden.runtimeconfig.json 이 있어야 한다)
/workspace/.dotnet/dotnet /workspace/build/baseline_out/CardGolden.dll --card-golden /workspace/build/card_golden_v200.json
```

---

## 8. 현재 이관 현황 (v2.5 · v2.7 · v2.8 추가)

### v2.8 — 영웅 팩 4종(스타로드·가모라·드랙스·베놈) 신규 등록

* **팩 미지정(`Pack = null`) 등록 62개(61장)** — 코어 디스패처가 그대로 부른다(코어에 같은 코드의 처리가 없다). 18027은 장착·발동 두 시점을 한 클래스가 맡는다.
  `Wave3StarLordHandlers.cs` 17 · `Wave3GamoraHandlers.cs` 17 · `Wave3DraxHandlers.cs` 12 · `Wave3VenomHandlers.cs` 16.
* **정형 효과(JSON) 15장** — 단순 피해·위협 이벤트 5장(18003·18005·18014·18015·18020) + 난입 전용 `playBlock` 10장(18004·19005·19006·19007·19014·19015·19017·19018·20003·20013).
* **핸들러를 쓰지 않는 카드** — 능력치·자원 아이콘은 데이터, 아래는 `Wave3Hero.cs` 의 엔진 훅이 맡는다.
  * 스타로드: 동료 가디언 부여 · 헬멧 손패 +1 · 제트 부츠 비행 · 무모한 계획/뒷면 조우 카드
  * 가모라: 기교·정밀함 · 가모라의 검 · 이번 라운드 첫 카드 · 덱 빌딩 예외(`DeckRules`)
  * 드랙스: 복수 카운터(공격 +1·일상 전환 치료) · 단검/다른 단검 · 격투 훈련 · 죽기엔 너무 고집스러워
  * 베놈: 공생체 유대(자원) · 제한 +1 · 권총 +1 · 스파이더센스 · 가디언 피해 반응(털어내기)
  * 공용 난입 창: 배드 보이·제트 부츠·반격의 반격·받아넘기기·튕겨내기·휘감는 촉수 · 카운터 펀치·진정한 투지·불굴의 정신 · 선제타·제압
* **같은 카드가 두 시점을 맡는 경우** — 18027(Attach + Activate), 17005(Event + PlayBlock)처럼 한 클래스에 `[CardHandler]`를 두 번 붙였다.

### v2.7 — 갤럭시의 수배자들(Wave 3 2/3) 신규 등록

* **핸들러 89코드** — 이벤트 30 · 발동 20 · 동료 2 · 자원 2 · 배반 6 · 하수인 등장 6 · 부가 음모 등장 5 · 부가 음모 격파 7 · 장착 7 · 환경 1 (대략).
* **팩 이름은 `gmw`.** 전용 디스패치 자리 3곳 — `PutSideScheme` 의 `TrySideSchemeEnter(this, c, "gmw")` · `ResolveTreachery` 의 `TryTreachery(this, c, "gmw")` · `CompleteSideScheme` 의 `TrySideSchemeDefeat(this, scheme, "gmw")`. 하수인 등장·장착은 팩 구분 없이 도는 기존 디스패처가 처리한다.
* **핸들러를 쓰지 않는 카드** — 능력치·위협·부스트 아이콘은 데이터가 처리하고, 아래는 `Gmw.cs`/`GmwScenarios.cs` 의 엔진 훅이 맡는다.
  * 그루트 성장 카운터 방지 · `휘감는 덩굴`/`채찍 덩굴`/`덩굴 가시`/`덩굴 방패`(기본 능력 난입) · `불굴`(보복) · `16035`/`16039`(스탯) · `후속타`(초과 피해 +1) · `부스터 부츠`/`장갑판`(피해 방지)
  * 밀라노(자원·첫 번째 플레이어 행동·2인 조종권 이동) · 파워 스톤(스탯·이동·15107b 잠금) · 수집품 · 승리 영역 · 바둔 함선 · 네뷸라 기법/회피 카운터 · 컬렉터 A/B 뒤집기 · 로난 강인함/광신


| 구분 | 수 |
|---|---|
| 정형 효과 카드(JSON) | 55 |
| 특수 핸들러 카드(C#) | **436장** (등록 476개 — 한 카드가 여러 시점을 맡는다) |
| 합계 | **491장** (918장 중 53%) |
| 기존 switch `case` | `Encounter.cs` 47→**0** · `PlayerActions.cs` 78→**13** · `Wave2.cs` 22→**9** · `Wave1.cs` 8→**6** · `Game.cs` 카드 코드 switch 2→**0** · `V192Cards.cs` 85→**15** · `WreckingCrew.cs` 62→**11** · `V192Kang.cs` 31→**10** · `DuoCards.cs` 68→**67**(2인 층 — 아래 §9) |

### v2.5(3단계-③-ⓑ)에서 추가한 **120장 / 136 case**

| 팩·묶음 | 등록(카드) | case | 파일 (`Pack`) |
|---|---|---|---|
| v1.9.2 이벤트(12003·12004·12005+12020·12015·12019·12030·12032·12033·13003·13004·13006·13013·13031~13034·14003~14006·14014·14015·14018+15018·14031·14032·15003~15006·15012~15015·15019·15028~15031) | 40 | 41 | `V192Handlers.cs` (`v192`) |
| v1.9.2 발동(12007·12010·12024·13025·14007·15002·15007·15009·14009·14013·14017·14030·14022·14023 + 캉 의무 11018~11021) | 18 | 18 | `V192Handlers.cs` (`v192`) |
| v1.9.2 동료 등장(12002·12011·13012·12012·12013·13011·13018·13019·14012·13002·12014) | 11 | 11 | `V192Handlers.cs` (`v192`) |
| 렉킹 크루 배반(짝패4·감옥의 혼란3·다 박살내 줄게!4·기다리고 있었어!3·신비한 연결·넌 죽은 목숨이야!·에너지 발사체·번개 폭발·전술적 기량·거대한 주먹·탈출 계획·강타·불가사의한 회복력·황소 돌진·박치기·선봉에 서다) | 27 | 27 | `WreckingCrewHandlers.cs` (`crew`) |
| 렉킹 크루 부스트 ★(탈옥수4·짝패4·감옥의 혼란3·기다리고 있었어!3·신비한 연결·에너지 발사체·도발·탈출 계획·불가사의한 회복력·거대한 주먹) | 20 | 20 | `WreckingCrewHandlers.cs` (`crew`) |
| 렉킹 크루 강타자(07004 심판의 날·07019 천둥벼락·07034 쌓아 올려라!·07048 길을 치워라) | 4 | 4 | `WreckingCrewHandlers.cs` (`crew`, `HardHitter`) |
| 캉 배반(11026·11027·11028·11029·11046·11051) | 6 | 6 | `KangHandlers.cs` (`kang`) |
| 캉 하수인 공개(11031·11040·11044 — 필드에 놓인 뒤) | 3 | 3 | `KangHandlers.cs` (`kang`) |
| 캉 부가 음모 등장(11022·11024·11050) | 3 | 3 | `KangHandlers.cs` (`kang`) |
| 캉 부가 음모 격파(11023·11025·11045·11050) | 4 | 4 | `KangHandlers.cs` (`kang`) |

### v2.5 에서 옮기지 않고 남긴 것 (이유 포함)

| 카드 | 시점 | 이유 |
|---|---|---|
| 캉 ★부스트 10장(11016·11017·11022·11028·11030·11040·11041·11042·11044·11048) | `Boost` | **`ResolveV192Boost` 를 부르는 곳이 엔진에 없다**(죽은 코드 — 1인·2인 모두 이 효과가 발동하지 않는다). 등록하면 지금까지 발동하지 않던 ★ 효과가 갈라져 나온다(조우 골든 715건 중 10건이 바뀐다). 살릴지는 별도 판단 — 별도 패치로 배선부터 한다. |
| 렉킹 크루 장착 11장(07005·07021·07036·07050 인질 · 07006·07007·07020·07022·07035·07049·07051) | `Attach` | **`AttachWreckingCrew` 를 부르는 곳이 엔진에 없다**(죽은 코드). 지금은 `AttachToVillain` 기본 경로로 **빌런에게** 붙는다 — 인질이 부가 음모에 붙지 않는 기존 결함. 고치면 동작이 바뀌므로 이관만 하지 않고 그대로 두었다(테스트가 미등록을 고정). |
| 캉 의무 11018~11021 · 11049 의 `ResolveV192Encounter` case 5개 | 공개 | 의무 카드는 `ResolveObligation` 이 먼저 전부 처리해 이 자리에 오지 않는다(11019·11021 은 본문이 중복). 옛 case 만 지웠다. |
| 13017 매복 | `Event` | 카드 종류가 **업그레이드**라 `ResolveEvent` 로 오지 않는다(안내 문구만 있던 죽은 case). 옛 case 만 지웠다. |
| `V192Cards.cs` 의 남은 `case` 15개 | 능력치 보정 | `V192HeroAtkBonus`·`V192HeroThwBonus`·`V192HeroDefBonus`·`V192AllyAtkBonus`·`V192AllyThwBonus` — 트리거가 아니라 **상시 스탯 스캔**이다(플레이 영역을 훑어 보정). 카드 효과 등록 대상이 아니다. |
| `V192Extra.cs` 의 `case` 4개 | 장착 | 15026·11016·12028·14027 — v1.9.2 때부터 이 자리에 있던 장착 대상 분기(3단계 범위 밖). |
| `VillainPhase.cs` 의 `case` 16개 | `Boost` | 코어·Wave 1 부스트 ★ — `ResolveBoostEffects` 두 번째 바퀴의 옛 switch(다음 단계 후보). |
| `DuoCards.cs`(67) | 2인 층 | 아래 §9 「2인 "각 플레이어" 층」 참조 — 1인 경로와 디스패치 지점·버리기 시점이 달라 이번에는 통합하지 않았다(중복 1건만 정리). |
| `Wave2.cs` 9 · `PlayerActions.cs` 13 · `Game.cs` 83 | 시나리오·자원·특성 | 카드 코드가 아니다(`Scenario.Setup` 문자열 · 자원 종류 · 특성 한글명 표). |

---

## 9. 3단계(고유·복잡 카드 팩별 이관) 권장 순서

복잡한 카드는 "한 카드가 여러 시점에 걸치는가"로 묶어서 팩 단위로 옮긴다. 한 번에 한 팩만.

1. ~~**코어 세트 잔여**~~ — **완료(v2.2)**. 와칸다 포에버!(01043a~d) + 블랙 팬더 '특별'(01046~01049),
   영웅 전용 이벤트 8종, 동료 2종, 서포트/업그레이드 10종, 향상된 스파이더센스(01004, Interrupt 트리거).
   한 카드가 `activate` 와 `attach` 를 같이 쓰는 사례(꽁꽁 묶인 02048 · 언론 보도 02049)도 여기서 처리했다.
2. ~~**Wave 1 잔여(캡틴 아메리카·미즈 마블·그린 고블린)**~~ — **완료(v2.2)**. 플레이어 이벤트/발동/동료 +
   조우 카드 전체(배반·부스트·하수인·부가 음모·장착·의무). `CardTrigger` 에 `Treachery`·`Boost`·
   `MinionEnter`·`MinionDefeat`·`SideSchemeEnter`·`SideSchemeDefeat`·`Attach`·`Obligation`·`Interrupt` 9종을 추가했다.
3. ~~**Wave 1B(토르·닥터 스트레인지·블랙 위도우·헐크)**~~ — **완료(v2.3)**. 플레이어 60 +
   부가 음모 등장 2 + 자원 카드 8. 난입 카드(09037·10003·06015 등)는 본문이 안내 문구뿐이므로
   그대로 옮겼고, 실제 난입 처리는 `OfferWave1BAttackInterrupts` 등 기존 창이 맡는다.
   부스트 ★ 2장은 두 바퀴 문제로 보류(8장 표 참조).
4. ~~**Wave 2(호크아이·스파이더우먼·성향)**~~ — **완료(v2.3)**. 83장. `ConsumeHawkeyeBow` 처럼
   카드 밖 상태를 건드리는 것은 `Game` 의 공개 메서드를 `rt.Game` 으로 불러 그대로 썼다
   (`SearchTopFor`·`ActivateQuiver`·`RemoveCampaignUpgrade`·`OfferAllyResourceResponse` 는 `internal` 로 넓혔다).
5. ~~**조우·빌런 카드(코어·Wave 1)**~~ — **완료(v2.4, 3단계-③-ⓐ)**. 배반 35 · 하수인 등장 4 · 부가 음모 등장 8 ·
   장착 3 · 빌런 공개 21 · 메인 음모 공개 5 · 환경 반응 4 · 플레이어 잔여 7 = **87장**.
   새 트리거 `VillainReveal`·`MainSchemeReveal`·`EnvironmentResponse`, 코어 자리는 `CoreOnly`(`pack = ""`) 디스패치.
   `EventCostPenalty` 해제 순서를 v2.0.0 으로 되돌렸다(이관 카드에서 페널티가 남던 회귀).
6. ~~**v1.9.2 팩(앤트맨·와스프·퀵실버·스칼렛 위치) · 렉킹 크루 · 캉**~~ — **완료(v2.5, 3단계-③-ⓑ)**.
   이벤트 41 · 발동 18 · 동료 등장 11 · 크루 배반 27 · 크루 부스트 20 · 강타자 4 · 캉 배반 6 · 캉 하수인 3 ·
   캉 부가 음모 등장 3 · 격파 4 = **136 case · 120장**. 새 트리거 `HardHitter`, 새 장치 `exceptPack`.
   죽은 코드 3묶음은 일부러 남겼다(§8 표).

각 단계마다 지킬 것:

* `--card-golden` 765/765 · `--card-golden --hero` 1,236/1,236 · `--encounter-golden` 715/715 유지.
* `golden_solo_check.sh` 12/12 · 2인 스모크 12시나리오 × 시드 0~3 예외 0.
* 이관한 `case` 는 그 커밋에서 바로 삭제(검증기가 잡는다).

### 2인 "각 플레이어" 변형은 별도 층 (v2.5 검토 결과: 통합하지 않는다)

`DuoCards.cs` 는 **2인 전용 본문**(4.3 A~H)이라 `PlayerCount > 1` 일 때만 불리고, 1인 경로보다 **먼저** 실행된다.
v2.5 에서 "핸들러 안 `PlayerCount` 분기 + `DuoCards` 집합에서 제거"하는 통합이 가능한지 **68 case 전수 검토**했고,
결론은 **중복 1건만 정리하고 나머지는 그대로 두는 것**이다. 이유는 세 가지다.

1. **디스패치 지점이 다르다.** 2인 층은 `ResolveTreachery` 의 **맨 앞**(카드를 버리기 전)에서,
   1인 캉 배반은 `ResolveEncounter` 안(**`ResolveTreachery` 를 아예 부르지 않는 자리**)에서 돈다.
   합치면 `ToEncounterDiscard` 가 새로 불려 **카드가 버린 더미에 들어가는 시점**이 바뀐다.
2. **본문이 다르다.** 예: 11029 과거의 음모는 1인이 "조우 덱·버린 더미에서 아무 의무", 2인이 "각자 자기 영웅의 의무".
   11028 시간 여행 전술은 2인만 아이덴티티 장착 의무까지 센다. 한 핸들러에 넣으면 두 본문이 한 클래스에 겹친다.
3. **회귀 그물이 얕다.** 2인 층은 카드 골든(해시 대조) 밖이고 스모크(예외 0)와 듀오 테스트로만 지킨다.
   지금 바꾸면 "1비트도 안 바뀐다"를 증명할 수단이 없다.

| `DuoCards` 메서드 | case | 1인 대응 | 통합하지 않는 이유 |
|---|---|---|---|
| `DuoEachPlayerTreachery` | 12 | 코어·Wave1·Wave2·캉 핸들러 | 위 1·2 (버리기 시점·본문 상이) |
| `DuoEachPlayerSideScheme` | 12 | 코어·Wave1·Wave2·캉 핸들러 | `duoEach` 로 **뒤 디스패치를 통째로 건너뛰는** 구조라 합치면 순서가 한 칸 밀린다 |
| `DuoEachPlayerSideSchemeDefeated` | 4 | Wave1·Wave2 핸들러 | 위 1 (격파 자리에서 `duoDefeated` 로 분기) |
| `DuoEachPlayerVillainReveal` | 11 | Wave2·코어 빌런 핸들러 | `OnVillainRevealed` 가 2인일 때 **1인 핸들러를 아예 부르지 않는** 조기 반환 구조 |
| `DuoEachPlayerMainSchemeRevealed` | 13 | Wave2 메인 음모 핸들러 | 위와 같은 조기 반환 구조 |
| `DuoEachPlayerMainSchemeCompleted` | 4 | `AdvanceMainScheme` 의 완료 처리 | 완료 처리는 핸들러 트리거가 아니다(카드 코드가 아니라 진행 로직) |
| `DuoVillainPhaseStepOne` | 9 | 없음(2인 전용 페이즈 반응) | 1인 대응이 없다 — 빌런 페이즈 1단계 뒤의 2인 전용 강제 반응 |
| `DuoEachHeroMinionEnter` | 2 | 없음(2인 전용 조정) | 04130 은 교전 상대만 바꾸고 `false` 를 돌려 기존 경로를 계속 태운다(핸들러로는 표현 불가) |

정리한 중복 1건: **11013 캉의 분노(4B)** 은 메인 음모 카드라 `DuoEachPlayerVillainReveal` 로는 올 수 없는데
같은 본문이 그쪽에도 있었다 → 죽은 쪽을 지우고 `DuoEachPlayerVillainCodes` 에서 뺐다(동작 불변).


## v3.0 (Wave 4 2/3) — 매드 타이탄의 그림자 등록 내역

- **핸들러 105코드** — `Cards/Handlers/Wave4MtsPlayerHandlers.cs`(플레이어 33) · `Wave4MtsEncounterHandlers.cs`(조우 55) · `Wave4MtsNemesisHandlers.cs`(네메시스·의무·장착물 17). 모두 `Pack` 을 비워 두어 코어 경로(`CoreOnly`)·조우 디스패처가 그대로 집는다.
- **정형 효과(JSON) 4건** — `[[신비]]` 전용 4장(21043·21050·21055·21061)의 `playBlock` 문구.
- **카드 밖 규칙 파일** — `Mts.cs`(영웅·키워드·스톤·반응) · `MtsScenarios.cs`(시나리오 5종) · `MtsCampaign.cs`(캠페인). 빌런·메인 음모·환경·스톤처럼 핸들러 대신 시나리오 규칙이 맡는 카드는 등록하지 않는다(검증기 대상 아님).
- **디스패치 추가 지점** — `Encounter.ResolveEncounter` 의 `default`(코스믹 존재) · `ResolveTreachery` 맨 앞(코스믹 워드) · `ResolveObligation` 맨 앞(MTS 의무) · `Game.cs` 의 부가 음모 격파에 `CoreOnly` 한 줄.

## v3.1 (Wave 4 3/3) — 더 후드 · 영웅 팩 4종 등록 내역

- **핸들러 72코드** — `Cards/Handlers/Wave4HoodHandlers.cs`(더 후드·모듈러 9종·표준 II/전문가 II 45) · `Wave4HeroHandlers.cs`(네뷸라·워 머신·발키리·비전 27). 모두 `Pack` 을 비워 조우 디스패처·코어 경로가 그대로 집는다.
- **새 트리거 없음** — 이번에는 기존 트리거(Attach·Activate·MinionEnter/Defeat·SideSchemeEnter·Treachery)만 썼다.
- **플레이 제한(`IPlayBlockHandler`)** — `IPlayBlockHandler` 는 `Trigger = Event` 로 등록해야 검증기를 통과한다(인터페이스 검사). 그래서 23008~23011 · 26009~26011 은 ①효과 핸들러와 ②제한 핸들러를 같은 시점에 **두 클래스로** 두고, 제한 클래스가 `IEventCardHandler` 도 함께 구현한다(효과 본문은 비어 있다).
- **카드 밖 규칙 파일** — `Hood.cs`(모듈러 선택·반칙·시나리오 공개·조우 공통 훅) · `Wave4Heroes.cs`(기법 특수·전투 프로토콜·탄약·사망의 빛·밀도 형태·수치/피해 훅). 빌런·메인 음모·환경·밀도 형태 업그레이드처럼 규칙이 맡는 카드는 등록하지 않는다.
- **디스패치·훅 추가 지점** — `Game.NewGameSolo/NewGameDuo`(후드 모듈러 선택) · `RunScenarioSetup`(후드 셋업·표준 II 셋업) · `AdvanceVillain`/`AdvanceMainScheme`(후드 공개) · `RunVillainPhase`(야망·3B) · `VillainActivation`/`MinionActivation`(장착 반응·그림 형제) · `StrikeTarget`/`DealDamage`(투과·넓은 자세·야수 모드·자가 실험) · `EndOfVillainPhase`(플레이어 턴 시작).
- **회귀 확인** — 골든 3종은 v2.0.0 기준 그대로(765/765 · 1,236/1,236 · 715/715). 후드 셋업이 `EncounterDeck` 을 불필요하게 섞지 않도록 **표준 II 셋업은 카드를 옮겼을 때만 섞는다**.

## v3.4 (Wave 5 3/3) — 영웅 팩 4종·모듈러 4종

- **핸들러 6파일 약 110개 등록** — `Wave5NovaHandlers.cs`(노바+팩 동봉) · `Wave5IronheartHandlers.cs` · `Wave5SpiderHamHandlers.cs` · `Wave5SpdrHandlers.cs` · `Wave5FinalEncounterHandlers.cs`(모듈러 4종). 모두 `Pack` 을 적어 자기 팩 자리에서만 처리된다.
- **카드 밖 규칙 파일** — `Wave5Final.cs`: 노바(슈퍼노바 헬멧·샘 알렉산더·월드마인드·노바 포스) · 아이언하트(진척·3버전 레벨 업·어린 천재·최고 효율) · 스파이더햄(카툰 카운터·넌센스·카툰 파워) · SP//dr(4면 전환·동기화율·정비) · 모듈러 4종 키워드 부여·환경/부가 음모 처리.
- **새 디스패치·훅** — `BuildPaymentOptions`(슈퍼노바 헬멧·카툰 카운터·동기화율·성향의 힘 2배) · `ApplyPayment`(동기화율·카툰·브론·목적의 명확성·M.O.R.B.I.U.S.) · `HeroAttackTarget`/`HeroThwartTarget`(거대 나무 망치·웹 유체 압축기·정신 연결·화려한 등장·거대 괴수 습격) · `OfferAttackInterrupts`(역장 투사·카툰 물리학·에너지 배리어·역장 발생기) · `OfferDefenseBoosts`(스피드 메탈 합금) · `RevealDrawnEncounterCard`("그렇게는 안 돼!"·거미 예정) · `PlaceThreat`(큰 힘에는 큰 책임) · `RemoveThreat`(감시·대규모 절도·노바 포스) · `CompleteSideScheme`(미행) · `PutMinion`/`MinionActivation`/`MinionAttack`(아르마딜로·일렉트로·폭탄녀·홉고블린·샌드맨·카른) · `RunVillainPhase`/`EndOfVillainPhase`(거미 토템 사냥·공중 정전기·루시아) · `DealEncounterCards`(무력 통치 수렁) · `RecalcIdentity`/`RefreshGrantedTraits`(광자 블래스터·추진 제트·VEN#m·스노가드) · `DrawToMaxHand`(월드마인드) · `AddStatus`(침착·완강 부여) · `CanActivate`/`ComputeCost`/`PlayBlockReason`.
- **`Wave5Keywords` 확장** — 인쇄 키워드 파싱 범위를 접두 27에서 **28~31**까지 늘렸다(영웅 팩·동봉 모듈러). 기존 카드는 범위 밖이라 동작 불변.
- **`cards.json`** — 31018 에너지 배리어 `defaultCounters 3/반사`, 31003 심 카운터 이름, 29023 변화 카운터 이름만 추가.
- **회귀** — 카드 765/765 · 영웅 1,236/1,236 · 조우 715/715(다름 0) · 1인 골든 12/12 · 2인 스모크 32×6 0예외 · 테스트 3,714.

## v3.3 (Wave 5 2/3) — 사악한 동기 박스·시나리오 5종·캠페인

- **핸들러 125개 등록(약 105코드)** — `Cards/Handlers/Wave5SmPlayerHandlers.cs`(플레이어 30) · `Wave5SmEncounterHandlers.cs`(조우 80) · `Wave5SmCampaignHandlers.cs`(캠페인 15). 모두 `Pack` 을 비워 코어·조우 디스패처가 그대로 집는다.
- **카드 밖 규칙 파일** — `Sm.cs`(인쇄 키워드·샌드맨 모래·베놈 종탑·미스테리오 환영·시니스터 식스 활성 카운터·베놈 고블린 글라이더) · `SmScenarios.cs`(5시나리오 셋업·진행) · `SmCampaign.cs`(평판 트랙·악명·사회봉사·S.H.I.E.L.D. 기술·체력 이월) · `Wave5Heroes.cs`(고스트 스파이더·마일즈·동료 반응·S.H.I.E.L.D. 기술 상시 효과).
- **`CardDef` 키워드 플래그** — `Steady` · `StalwartKeyword` · `PatrolKeyword` · `Villainous` · `ToughOnEntry` · `HinderPerHero` · `VictoryValue`. `Wave5Keywords.Apply` 가 **Wave 5 카드(접두 27)만** 본문 첫 줄에서 파싱한다(기존 카드 동작 불변 — 골든 765/765·1,236/1,236·715/715 유지).
- **새 디스패치·훅** — `RunScenarioSetup` 의 `RunSmScenarioSetup()` · `PlaceThreat`/`RemoveThreat`/`CheckMainSchemeThreshold`(글라이더 음모·끝의 빛) · `DealDamage`(울림·네오카본·교묘한 신기루·모래 형태) · `StrikeAndRetaliate`(종탑 난입·복수·폭력적 성향) · `VillainActivation`/`MinionActivation`(거미줄 결박·샌드맨 간접 피해·활성 카운터·도시 감염) · `AttackPlayerCore`(종탑 방지·충격 흡수 슈트) · `AddStatus`(침착·완강) · `ConsequentialDamage`(현장 요원) · `DefeatAlly`/`DiscardFromPlay`(웹 워리어 퇴장) · `PutMinion`/`PutSideScheme`(강인함·손목 항법 장치) · `OfferAttackInterrupts`(공중제비) · `ComputeCost`/`PlayBlockReason`/`CanActivate`(웹 워리어·스파이더우먼·S.H.I.E.L.D. 기술).
- **카드 종류 제약 우회** — 환경(27065)·장착물(27089·27120·27136·27147~52·27164·27170·27171·27181)·의무(27025·27056·27132)의 행동은 검증기상 `Activate` 트리거를 쓸 수 없어 `PlayerActions.ActivateCardCore` → `SmAttachmentHeroAction` 이 맡는다.
- **회귀** — 카드 765/765 · 영웅 1,236/1,236 · 조우 715/715(다름 0) · 1인 골든 12/12 · 2인 스모크 32×6 0예외.

## v3.2 (Wave 5 1/3) — 사악한 동기 데이터 단계

- **새 핸들러·정형 효과 없음** — 이번 단계는 `cards.json` 데이터(361장)와 이미지, `Progress.cs` 해금 규칙만 넣었다.
  `CardSystem` 디스패치 자리·트리거는 하나도 늘리지 않았으므로 기존 카드의 실행 순서는 그대로다.
- **카드 밖 규칙 파일 없음** — 아이언하트 3버전·SP//dr 4면·시니스터 식스 다중 빌런·베놈 고블린 3메인 음모는
  2/3에서 `Wave5Heroes.cs` · `SmScenarios.cs` · `SmCampaign.cs` 로 넣는다(예정).
- **해금** — `Progress.cs` 에 Wave 5 블록을 추가했다: `Wave5Pack`·`Wave5ChoicePacks`·`Wave5ScenarioKeys`,
  `CampaignBundledHeroes["sandman"] = { ghost-spider, miles-morales }`, `GrantWave5Rewards`·`ChooseWave5Hero`,
  `progress.json` 의 `wave5Choices`. `Menu.cs` 의 택1 팝업과 `Core.PackOwner` 접두 번호(27~31)도 연결했다.
- **테스트** — `V32Wave5Tests.cs`(데이터·해금 사슬·택1 보상·저장/불러오기)를 추가했고,
  기존 상시 검사의 고정 수치(카드 2,050장 · 영웅 35 · 시나리오 28 · 모듈 52)와 'each enemy' 목록을 갱신했다.
- **회귀** — 카드 골든 765/765 · 영웅 골든 1,236/1,236 · 조우 골든 715/715 (다름 0) · 1인 골든 12/12 · 2인 스모크 32런 예외 0.

## v3.15.10 (Wave 2 남은 5팩) — 조우 디스패치·장착 체력·폼 게이트

- **`v192` 조우 디스패치(새 자리)** — 지금까지 12~15(앤트맨·와스프·퀵실버·스칼렛 위치)의 조우 카드는
  배반·의무 디스패처 목록에 팩이 없어 공용 문구로 떨어졌다. 이제
  `Encounter.ResolveTreachery` 에 `CardSystem.TryTreachery(this, c, "v192")`,
  `ResolveObligation` 에 `V192ResolveObligation(c)` 가 들어간다.
  배반 4장(`12029`·`13030`·`14028`·`15027`)은 `Cards/Handlers/V192Handlers.cs` 에 `Pack = "v192"` 로 등록했고,
  의무 4장(`12025`·`13026`·`14024`·`15023`)은 카드별 두 번째 선택지가 `V192Extra.cs` 에 있다.
  14028 의 **★부스트**는 핸들러가 아니라 `V192Kang.ResolveV192Boost` 의 `switch` 에 있다(캉 카드와 같은 자리).
- **아이덴티티 장착물의 `Activate`** — 15026 마법적 정지는 인쇄가 `<b>히어로 행동</b>` 이라 `Pack = "v192"` Activate 핸들러로 등록했다.
  `CanActivate` 는 `CardSystem.IsRegistered(code, Activate)` 를 보므로 표(`RemovableAttachments`)에 넣지 않아도 클릭으로 발동한다.
- **장착물의 인쇄 체력(`hp`)** — `Card.MaxHp` 는 이제 **게터**다: 기저값(`MaxHpBase`) + 장착된 `Attachment` 카드의 `Def.Hp` 합.
  체력 보정 장착물은 데이터에 `"hp": N` 만 넣으면 붙는 순간 늘고 떨어지면 저절로 사라진다(예: 13029 비틀 아머 +4).
  스냅샷/되돌리기(`SnapshotPlay`·`RestorePlay`)는 반드시 **`MaxHpBase`** 를 쓴다(게터 값을 다시 쓰면 두 번 더해진다).
- **폼(크기) 플레이 조건** — `CardLookup.PlaySizeRequired`(12003=Giant · 12004=Tiny) + `PlayBlockReason`.
  `RequiresHero`(히어로/일상)와는 별개 표다.
- **관련 규칙 자리** — 14027 공격 피해 -1 은 `StrikeAndRetaliate`(피해 계산 앞), 12030 격파 반응은
  같은 함수의 '격파' 지점(`V192OfferVictoriousMoment`), 11031 강제 난입은 `VillainPhase.MinionAttack`,
  캉 강제 난입은 `VillainActivation`·`Encounter.VillainAttacks` 두 공격 경로, 인쇄 강인함 승계는 `Game.AdvanceVillain` 순서.

## v3.15.11 (Wave 3 전체 — 은하의 수배자들 · 영웅 4팩) — ★부스트 갈래·순찰 통합·해제 표

- **`gmw` ★부스트 디스패치(새 자리)** — `VillainPhase.ResolveBoostEffects` 가 팩별 함수를 손으로 나열하는 구조라
  `gmw` 자리가 없어 16 코드대 ★부스트 30장이 아이콘만 더하고 문장은 실행되지 않았다.
  이제 `Game.ResolveGmwBoost` → `CardSystem.TryBoost(…, "gmw")` 로
  `Cards/Handlers/Wave3GmwBoostHandlers.cs`(16장 처리기)가 불린다.
  · **아이콘 합계 전에 끝나야 하는 4장**(16119·16120·16121·16133 — 이번 활성화 부스트 아이콘 +N)은 `DrawBoostCards`
    가 직접 처리하고 `_boostPreResolved` 로 표시한다.
  · **부스트 카드 1장 추가 5장**(16116·16138·16139·16184·16185)은 `ExtraBoostCount` 표에 있다.
  · **이번 활성화 공격 한정 키워드 3장**(16117 압살·관통·원거리 / 16132 관통 / 16134 압살)은 공격 시점 판정
    (`AttackHasPiercing`·`AttackHasRanged`·`AttackPlayerCore`)이 `BoostCards` 를 직접 본다.
- **순찰(Patrol) 통합** — GMW·SM 시나리오 함수에 갇혀 있던 판정을 `Game.PatrolBlocksMainAgainstActive()`
  (인쇄 키워드 + 부여물) 한 곳으로 모으고 `HeroThwartTarget` 이 그것만 본다.
- **장착물 해제 표 확장** — 은하계 유물 5장(16122~16126)과 크리 전투 갑옷(16131)을 `CardLookupTables.RemovableAttachments`
  ·`ReleaseRequirementText`·`ReleaseCostMix` 에 넣었다. 특수 비용 3종(**같은 종류 3** · **아무 자원 2+위협 2** ·
  **피해 1+정신 2**)은 `PlayerActions.ActivateAttachment` 가 처리한다.
- **환경 카드 교체** — `PutEnvironment` 의 "다른 환경 버리기"는 **모조매니아 전용**으로 좁혔다(GMW 박물관 함선 보존).
- **라운드·단계 1회 이벤트** — v3.15.11 `PlayerState.Wave3OnceUsed` + `PlayerActions.Wave3OncePerPeriod`(17015·20027·19030)에서
  v3.15.16 공용 Limit 게이트로 이관했다(`Cards/LimitTracker.cs` — 67장·68개 능력 표, RRG p.26-27 Limit).
  `CardSystem.DispatchCore` 가 개시 시점에 차감하고(취소돼도 소진), `CardSystem.PlayBlock` 이 결제 전에 막으며,
  페이즈 한도는 `EndOfPlayerPhase` 에서 비운다. `Wave3OnceUsed` 는 더 이상 채워지지 않는다(필드·라운드 끝 Clear 만 남음).
- **반응 전용 카드** — 16030·16041·18031 을 `InterruptOnly` 에 넣고, 16041 은 코어 01052 와 같은
  `OfferChaseThemDown` 창, 16030 은 기본 저지 뒤 `Game.GmwOfferPlanInPlace`, 18031 은
  `VillainPhase.AfterHeroDefended` 의 기존 반응 목록(`Wave3AfterHeroDefendedOffers` 가 목록을 돌려준다)에서만 열린다.
- **피해 방지 창** — "당신이 피해를 받으려 할 때"인 18004·19006 을 `Wave3AnyDamageInterruptOffers` 로 묶어
  공격 피해 창과 `OfferIndirectDamagePrevention`(공격 아닌 피해) 양쪽에 올린다.

## v3.15.12 (Wave 4 전체 — 매드 타이탄의 그림자 · 네뷸라~비전 · 더 후드) — ★부스트 2갈래·뒷면 부스트 소비·강제 낙인 훅

- **`mts` ★부스트 디스패치(새 자리)** — `VillainPhase.ResolveBoostEffects` 의 팩별 나열에 `mts` 가 없어
  21 코드대 ★부스트 25장이 아이콘만 더하고 문장은 실행되지 않았다. 이제 `Game.ResolveMtsBoost` →
  `CardSystem.TryBoost(…, "mts")` → `Cards/Handlers/Wave4MtsBoostHandlers.cs`(26코드)가 불린다.
  · 아이콘 합계 전에 끝나야 하는 3장(21151 승리 영역 부가 음모 수 / 21122·21175 인피니티 스톤 덱 맨 위를
    부스트처럼)은 `DrawBoostCards` 가, 부스트 1장 추가(21127·21176)는 `ExtraBoostCount` 가 처리한다.
- **`hood`·`war-machine` ★부스트 디스패치(새 자리)** — `Game.ResolveWave4BBoost` 가 두 팩을 차례로 본다
  (`Cards/Handlers/Wave4BBoostHandlers.cs` 20장). 24069(정예 하수인 수만큼 아이콘)는 `DrawBoostCards`,
  24032·24050·24052(부스트 1장 추가)는 `ExtraBoostCount`, 24054(공격이면 압살)는 공격 판정이 본다.
  24012(활성화 뒤 반칙)·24018(활성화 뒤 그림 형제 등장)은 `Game.Wave4BPendingAfterActivation` 으로
  `ResolveBoostEffects` 끝에서 처리한다.
- **뒷면 부스트 카드 소비(C3)** — `Card.FacedownBoosts` 는 지금까지 쓰기만 하고 읽는 곳이 없었다.
  `DrawBoostCards` 가 시작할 때 `MtsTakeFacedownBoosts` 로 부스트 더미에 옮겨 아이콘·★해결·버리기를
  모두 정상 경로로 태운다. 쌓는 쪽은 `MtsGiveFacedownBoost`(타노스 스톤 덱 바닥 · 소울 스톤 · 헬라의 왕관 · 21122).
- **강제 낙인 훅(새 자리)** — `HoodAfterMinionDefeated`(24015·24034)는 정의만 있고 호출부가 없었다.
  `Game.DefeatMinion` 이 부른다. 25016 영광 카운터는 `06017` 하드코딩 옆에 같이 센다.
- **환경 카드 교체** — `PutEnvironment` 는 MTS `[[Spell]]` 환경에서 '다른 환경 버리기'를 건너뛴다(에보니 모).
- **위협 경로** — 타워 디펜스 빌런 **암약**은 그 빌런의 음모에만(`PlaceThreat`), 부가 음모 시작 위협은
  `SideSchemeBaseThreat`(인당 표기 9장 × 인원)로 계산한다(`PutSideScheme`·`Mts.Utils_InitThreat`).
- **플레이어 카드 등록** — 22~26 코드대 플레이어 카드 46장을 `Cards/Handlers/Wave4BPlayerHandlers.cs` 에 등록했다
  (이벤트 16 · 동료/업그레이드/서포트/자원 30). 동료 장착 3장은 `HostPicks` 에 `GuardianAlly`(22032)·
  `Ally`(23035)·`Character`(22035) 로 넣었다. 26028 의무는 `ResolveObligation` 에서 아이덴티티에 장착되고
  `VisionDensityBlanked` 가 26002/26002b 의 본문(공격·방어 불가 · +2/+2 · 피해 -2 · 반응 드로우)을 끈다.
- **수치 훅** — `AllyLimit`(Mts 어벤져스 타워 · 22021), `AllyCount`(21180b·21139b 제외), `HeroThw/Atk/Def`
  (22019 · 25017 · 21187a/b · 22029), `AllyAtkBonus`(22032 +2 · 23035 +1 · 22029 가모라), `MaxHp`(22035 +1),
  `HasTrait`(22035 → [[가디언]]), `RetaliateOf`(24016 혼란 캐릭터 수), `AttackHasPiercing/Ranged`
  (21126 · 21164 · 23029 · 22032 · 23035).
- **판정 게이트** — `TryReady` 가 `MtsBlocksPlayerReady`(21159)를 보고, 순찰·위기 게이트가
  `Wave4IgnoresPatrol/Crisis`(22005)를 OR 한다. `DiscardFromPlay` 는 25030(아군 장착물 버리기 금지)을 막는다.

## v3.16.0 (Wave 7-1 — 넥스트 에볼루션: 케이블 · 도미노 · 플레이어 부가 음모)

- **새 카드 유형** — `CardType.PlayerSideScheme`(`TypeName` = `플레이어 부가 음모`). 카드 종류에 따라
  `ExecuteCard` 의 PSS 갈래가 `W71PlayPlayerSideScheme` 를 부르고, 격파는 `CompleteSideScheme` 맨 앞의
  PSS 갈래가 `W71CompletePlayerSideScheme` 로 처리한다(조우 흐름·조우 버린 더미를 타지 않는다).
  한도(`W71PssLimit`) 초과는 **격파가 아니라** `W71DiscardPss`(소유자 버린 더미)이며, 승리 X 가 있으면
  `VictoryDisplay` 로 간다. "음모/부가 음모" 판정은 `SideSchemes` 목록에 함께 있어 기존 저지·위기·감시
  경로가 그대로 적용된다.
- **새 성향** — `Faction.Pool`(`FactionName` = `Pool`). 카드 등록은 Wave 7-4(데드풀 팩).
- **특성 한글명** — `뮤턴트 해방 전선`·`패거리`·`데드풀 군단`·`내스티 보이즈`·`전문화`·`메타게임`·
  `사이 에너지`·`자신만만`·`절박`·`엑스칼리버`·`좀비`.
- **등록 파일** — `MarvelChampionsPC.Engine/Wave71.cs`(PSS 규칙 · 부가 음모 격파 반응 · 도미노 교환 ·
  자원 아이콘 세기 · 셋업 · 의무), `Wave71Cards.cs`(카드별 효과), `Cards/Handlers/Wave71Handlers.cs`
  (36코드). 데이터는 `tools/gen_wave71.py` + `tools/ko_wave71.py`(72면 · 영웅 덱 2종).
- **엔진 훅 자리** — `RemoveThreat`(제거 제한 · 감시 40055), `DealDamage`(과거로 되돌리기 · 염동 역장),
  `TopDiscardCandidate`(덱 맨 위 버리기 반응), `AfterHeroDefended`(아스카니의 아들), `CheckMainSchemeThreshold`
  (시간 도약), `DrawBoostCards`(운도 실력), `DefeatAlly`/`ConsequentialDamage`(데드풀), `HeroThw/Atk/Def`
  (테크노바이러스 정화), `HasTrait`(정화 → [[사이오닉]]), `BuildPaymentOptions`(정신의 힘 40028),
  `AllyAtkBonus`/`AllyThwBonus`(보조 무기 · 언캐니 엑스포스 · 아웃로).
- **해금** — `OwnerOfPrefix("40") = next_evol`. `Progress.Wave7BundledHeroes`(케이블·도미노)와
  `Wave7BoxScenariosMissing` 로, 박스 시나리오가 아직 없는 Wave 7-1 단계에서 동봉 영웅과 성향/공용 카드를 연다.
- **테스트** — `MarvelChampionsPC.Engine.Tests/V316Wave71Tests.cs`(단언만 추가, 실행은 사용자 몫).

## v3.16.1 (Wave 7-2 — 넥스트 에볼루션: 시나리오 5종 · 모듈러 · 캠페인)

- **등록 파일** — `Wave72Scenarios.cs`(시나리오 5종의 카드 밖 규칙 · 셋업 · 빌런 덱 · 뒤집기),
  `Wave72Cards.cs`(카드별 효과 도우미 · 장착 대상 · 약탈자 강제 난입), `Wave72Campaign.cs`(캠페인 슬롯 ·
  부가 음모 ↔ 환경 · 로그 · 저장), `Cards/Handlers/Wave72Handlers.cs`(장착 23 · 빌런 공개 3 · 하수인 등장 8 ·
  하수인 격파 2 · 부가 음모 등장 8 · 부가 음모 격파 3 · 배반 18 · 의무 2 · ★부스트 8 · 동료 진입 1).
- **시나리오 판정** — `IsW72Box`/`IsMorlockSiege`/`IsOnTheRun`/`IsJuggernautScenario`/`IsSinisterScenario`/
  `IsStryfeScenario`. 셋업은 `RunW72ScenarioSetup()` 하나로 모으고 `RunScenarioSetup` 끝에서 부른다.
- **엔진 훅 자리** — `VillainDefeated`(모록 빌런 덱 · 호프를 붙잡은 자 · 살아 있는 폭탄 무적),
  `AdvanceMainScheme`(저거너트 1B 강제 난입 · 시니스터 2B 분기 · 모록 2A — 인스턴스 가드보다 **앞**),
  `CompleteSideScheme`(캠페인 부가 음모 → 환경 · 스트라이프의 손아귀 → 폭탄),
  `VillainActivation`(호프를 붙잡은 자 → 공격 대신 암약), `VillainAttacksCore`(약탈자 강제 난입 · 3B 호프 공격),
  `MinionAttack`(약탈자 하수인 강제 난입), `AttackPlayer`(몰록 동료가 방어되지 않은 공격을 대신 받음),
  `AddStatus`(시니스터 강제 반응), `VillainAtk`(모멘텀), `RetaliateOf`(추진력 · 방어 준비 완료),
  `AttackHasPiercing`/`EnemyAttackHasOverkill`(애용 무기 · 투구 · 비행), `ComputeCost`(기동 훈련 완료),
  `HeroDef_`(방어 준비 완료), `DefeatAlly`(호프 패배 · 몰록 승리 영역), `RecordVictory`(캠페인 로그),
  `AllyCount`(몰록·호프 한도 제외), `W71PlayerSideSchemes`(캠페인 부가 음모 한도 제외).
- **해금** — `unlockAfter` 사슬(매그니토 → 모록 공성전 → … → 스트라이프)과
  `Progress.CampaignBundledHeroes["morlock_siege"]`(케이블·도미노).
- **캠페인 저장** — `progress.json`의 `neCampaigns`(영웅 키 → `stage`·`completed`·`failed`·`expertCampaign`·
  `morlocksSaved`·`chosen`·`hopeDamage`·`earned`·`encounterCards`·`marauders`·`partyHp`).
- **테스트** — `MarvelChampionsPC.Engine.Tests/V3161Wave72Tests.cs`(단언만 추가, 실행은 사용자 몫).

## v3.16.2 (Wave 7-3 — 사일록 · 엔젤 영웅 팩)

- **등록 파일** — `Wave73.cs`(신원 판정 · 사이 에너지 뒤집기/자원 · 엔젤 3면 전환 · 비행 도우미 ·
  기본 능력 뒤 반응 · 조우 공개 취소 · 간접 피해 반응 · PSS 격파 보상), `Wave73Cards.cs`(카드별 효과),
  `Cards/Handlers/Wave73Handlers.cs`(이벤트 15 · 동료 진입 1 · 발동 8 · 하수인/음모/장착 4 · 배반 2 ·
  ★부스트 2 · 플레이 제한 3). 데이터는 `tools/gen_wave73.py` + `tools/ko_wave73.py`(69면 · 영웅 덱 2종).
- **사일록(41001a/b · 41002a/b)** — [[사이 에너지]] 업그레이드 2장은 **영속**이라 덱에 넣지 않고
  `W73HeroSetup` 셋업으로 플레이 영역에 놓는다(피닉스 포스 34002a 와 같은 처리). 양면은 **같은 카드의 Def 만 바꿔**
  뒤집는다(`W73FlipPsi`) — 소진·카운터 상태는 그대로 남고, `ResetCard` 가 되돌리지 않는다(OriginalDef 미사용).
  - `Psi-Energy Control`: 기본 저지·공격·방어를 사용할 때 1장을 뒤집는다(강제). 저지력·공격력 계산 **전**에 부른다.
  - 나이프 = 저지 +1 · [mental] 자원 / 카타나(제한) = 공격 +1 · 기본 공격 관통 · [physical] 자원.
    자원 생성은 "소진 → 자원, 이 카드를 뒤집을 수 있다"이고, 결제 옵션은 **카드당 1개**로 두고
    뒤집기 여부는 결제가 끝난 뒤 `W73PsiResourceUsed` 가 묻는다(결제 화면이 카드 클릭 시 그 카드의
    모든 옵션을 함께 고르므로 옵션을 나누면 같은 카드로 자원 2개를 내게 된다).
  - 스탯 보정은 `PlayerState.HeroThw/HeroAtk/HeroDef_/HeroRetaliate` 의 코드 루프에 넣었다
    (41002a · 41002b · 41009 · 41011). 관통은 `W73BasicAttackPiercing` → 기본 공격의 `wave3Piercing`.
- **엔젤(42001a/b/c)** — 접이식 3면 아이덴티티. `PlayerState.ArchangelDef`(42001c)를 두고 `ChangeAngelForm`/
  `ChangeAngelFormByEffect` 가 `HeroDef`·`Identity.Def`를 바꾼다. **턴당 1회 전환**은 표준 규칙 그대로이며
  히어로 면끼리(엔젤 ↔ 아크엔젤)도 형태 전환이다(`FormChangedThisRound`). 카드 효과 전환은 한도를 쓰지 않는다.
  - 면 조건은 **엔젤 = 42001a 히어로 면만**이다(아크엔젤·일상 불가 — FFG 2025-07-25 재정).
  - `W73AfterEventPlayed` 가 생명의 천사(1장) · 죽음의 천사(이벤트 기본 비용만큼 피해) · 조류 해부학(42008)을 처리한다.
  - 42005 탈바꿈은 "형태 전환 → 지금 면에 따른 효과"라 전환 뒤 면을 다시 읽는다.
- **엔진 훅 자리** — `StrikeAndRetaliate`(41019 집중된 힘 · 41017 나비처럼 떠서 · 41028 사이오닉 환영),
  `OfferAttackInterrupts`/`OfferIndirectDamagePrevention`(41006 · 42004 · 42014), `AfterHeroDefended`(41009 · 42019),
  `HeroAttackTarget`/`HeroThwartTarget`(사이 에너지 제어 · 곡예 비행 · 41011/41010), `AllyAttack`/`AllyThwart`
  (사이퍼 · 시린 · 사일록 · 엘릭서 · 도미노 · 워패스), `ConsequentialDamage`(캡틴 브리튼 · 캐논볼),
  `MinionAttack`(키메라 · 하푼), `ApplyIndirectDamage`(낚싯바늘까지 삼키기), `ResolveObligation`(육체 교환 · 묵시록의 영향),
  `RevealEncounterCore`(텔레파시 암시 · 하늘의 눈), `PSS 격파 보상 default`(함정 설치 · 의료 지원),
  `RetaliateOf`(공중 민첩성 아크엔젤), `ComputeCost`/`BuildPaymentOptions`(테크노 오가닉 날개 할인 · 정신의 힘 · 비행의 힘).
- **해금** — `OwnerOfPrefix("41") = psylocke` · `OwnerOfPrefix("42") = angel`. 영웅 팩이라
  `IsCardAvailable` 은 영웅 해금(`herodecks` 등록)만 본다. `HeroDeckOfCard("42001c") = angel`(3면 상세 표시).
- **UI** — 팩 이름 `사일록` · `엔젤`. 엔젤은 `IsAngelThreeForm` 이면 현재 면을 뺀 두 버튼(`엔젤`/`아크엔젤`/`일상`)만 그린다.
  일상 버튼은 `사이오닉 현현`(41001b) · `재생`(42001b).
- **테스트** — `MarvelChampionsPC.Engine.Tests/V3162Wave73Tests.cs`(단언만 추가, 실행은 사용자 몫).

---

## v3.16.3 — X-23 · 데드풀 · 'Pool 성향 · 드레드풀 (Wave 7-4)

- **새 성향 `Faction.Pool`** — 다섯 번째 성향. 덱 빌딩 탭·카드 테두리(분홍 `Theme.Pool`)에 나타나고, 어떤 영웅이든
  그 성향을 골라 덱을 짤 수 있다(MC44 인서트). 성향 키는 `pool`(`AspectKeyOf`/`AspectFromKey`), 표기는 `Pool`.
- **'Pool 셋업** — `Game.W74PoolAspectInUse()` 가 참이면(영웅 덱 성향이 pool 이거나 덱에 'Pool 카드가 있으면)
  `W74ShuffleDreadpoolSeed()` 가 **무한 데드풀들의 위기(44037) 1장을 조우 덱에 섞고**,
  `W74SetAsideDreadpoolRest()` 가 드레드풀 세트(44038~44042)를 따로 빼 둔다. 44037 이 공개되면
  `W74CrisisOfInfiniteDeadpools()` 가 드레드풀·무서운 짓을 공개하고 나머지를 조우 덱에 섞는다.
  한 게임에서 한 번만(`W74DreadpoolSeeded`).
- **아이콘 세기** — `W74IconCount = 위기 + 가속 + 증폭 + 수렁` 아이콘 수. 위기는 카드당 1개(`W74CrisisIconCount`),
  가속·증폭·수렁은 기존 `AccelIconsInPlay()`·`AmplifyIconsInPlay()`·`HazardIconsInPlay()` 를 그대로 쓴다.
  **가속 토큰은 아이콘이 아니다**(MC44 FAQ) — 토큰은 `MainAccel`(`W74AccelTokens`)로 따로 센다.
- **'Pool 동료** — `W74NoConsequentialDamage` 가 참이면 공격·저지 결과 피해가 0(44041 Pool화가 붙은 동료도 같다).
- **돌격(Assault)** — `W74SchemeHasAssault(scheme)`(43018 인쇄 · 43020 장착)이면 기본 저지가 THW 대신 ATK 를 쓰고,
  동료는 `AtkConseq` 를 결과 피해로 받는다.
- **연결(Linked)** — `CardDef.Linked` 카드(43034~43037)는 `DeckRules.IsBuildable` 에서 빠지고,
  `W74SetAsideLinked` 가 셋업에 따로 빼 두며, 특수 훈련(43021) 격파 시 `W74SpecializedTrainingDefeat` 가 나눠 준다.
- **엔진 훅 자리** — `DealDamage`(X-23 준비·허니 배저·최전선 전문가·비자발적 시술 / 패배 대신 `W74TrySurviveDefeat`),
  `HeroAttackTarget`(관통·압살·관통 상처 기록), `HeroThwartTarget`(돌격·동물적 본능), 동료 공격·저지(섹터스타·자매의 유대·릭터·헤드풀),
  `AllyAtkBonus`/`AllyThwBonus`/`PlayerState.Hero*`(케이블·전문화·이제 화났어·레이저 소드), `MaxHandSize`(위험하게 살아라),
  `ComputeCost`(Git Gud 할인·플레이어당 비용), `BuildPaymentOptions`/`ApplyPayment`(굳은 결의·Self 자원·몽타주),
  `MainSchemeMax`(44011), `PlaceThreat`(44022), `MinionActivation`(주의 분산), `MinionScheme`(버틀러),
  `ResolveObligation`(자기 고립·말 많은 용병), `RevealEncounterCore`(메타 지식·뻔한 계획·내 앞에 서!·네가소닉),
  `ResolveBoostEffects`(자기 고립·말 많은 용병·버틀러·타불라 라사 ★부스트), `RetaliateOf`(복수의 이름으로),
  `PSS 격파 보상`(붙잡아 두기·특수 훈련·병력 결집·위험하게 살아라).
- **해금** — `OwnerOfPrefix("43") = x23` · `OwnerOfPrefix("44") = deadpool`. Wave 7 영웅 팩 보상(`Progress.Wave7Pack`)으로
  사일록·엔젤·X-23·데드풀을 넥스트 에볼루션 익스 클리어 수만큼(최대 4) 연다.
- **테스트** — `MarvelChampionsPC.Engine.Tests/V3163Wave74Tests.cs`(단언만 추가, 실행은 사용자 몫).
