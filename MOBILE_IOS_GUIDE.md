# 📱 마블 챔피언스 — 아이폰 앱(.ipa) 만들고 넣는 방법 (v3)

가로 시안(`가로 시안.html`)의 배치·조작을 그대로 두고, 기존 PC판 엔진(`MarvelChampionsPC.Engine`)을
그대로 붙인 **iOS 하이브리드 앱**입니다. 이 문서는 윈도우 PC에서 `.ipa`를 뽑아 아이폰에 넣고,
**7일마다 재서명**하는 데까지 필요한 순서만 담았습니다.

---

## 0. 구조 — 기존 PC판과 어떻게 분리되나

```
work/MarvelChampionsPC/
├─ MarvelChampionsPC/              ← 기존 PC판(WPF 화면)   ★ 한 줄도 안 건드림
├─ MarvelChampionsPC.Engine/       ← 게임 규칙·카드 4,644장  ★ 한 줄도 안 건드림(공유만)
├─ MarvelChampionsPC.Engine.Tests/ ← 기존 테스트·BotSim      ★ 그대로
├─ MarvelChampionsPC.sln           ← 기존 PC판 솔루션        ★ 그대로
│
├─ MarvelChampionsPC.Mobile/       ← ★ 새로 추가: 아이폰 앱
│   ├─ MarvelChampionsPC.Mobile.csproj   (net8.0-ios · 가로 고정)
│   ├─ Info.plist                        (가로 방향·앱 이름·번들 ID)
│   ├─ Program.cs / AppDelegate.cs       (앱 시작, 가로 고정)
│   ├─ MainViewController.cs             (WKWebView + JS↔C# 통로)
│   ├─ Bridge/
│   │   ├─ EngineBridge.cs               (C# 엔진 ↔ 화면 다리, IUi 구현 · 메뉴 명령)
│   │   ├─ MenuState.cs                  (진행도·덱 빌딩 JSON · 캠페인 상세(마켓·평판·역할) · 저장 위치)
│   │   ├─ DeckImport.cs                 (★ v3: MarvelCDB 주소/ID 내려받기 · 덱 텍스트 파싱)
│   │   ├─ BoardSnapshot.cs              (게임 상태 → 화면용 JSON — v3: 버린 더미·내 덱·멀리건 두 사람·심볼)
│   │   └─ IWebPresenter.cs
│   └─ Resources/web/                    (화면: 가로 시안 + PC판 테마 + 배경)
│       ├─ index.html
│       ├─ css/theme.css   (시안 CSS + PC판 색·8각 모따기·screen_bg)
│       ├─ css/menu.css    (★ v2: 메뉴·새 게임·덱 빌더·옵션 화면)
│       ├─ js/app.js       (렌더·조작·엔진 연동)
│       ├─ js/menu.js      (★ v2: PC판과 같은 메뉴 흐름)
│       ├─ js/menu_preview.js (브라우저 미리보기용 실제 덤프)
│       ├─ cards/ · portraits/ · ui/    (★ v3: PC판 Assets 를 .csproj 에서 **링크** — 복사본 없음)
│       ├─ js/bridge.js    (C# 메시지 통로)
│       ├─ js/preview.js   (브라우저 미리보기용 예시 상태)
│       ├─ img/screen_bg.jpg             (PC판 Assets/Ui/bg/screen_bg.png 최적화)
│       ├─ img/title_bg.jpg · img/mc_logo.png (★ v2: PC판 타이틀 배경·로고)
│       └─ fonts/Pretendard-*.woff2      (PC판과 같은 폰트)
│
├─ MarvelChampionsPC.Mobile.sln    ← ★ 새 솔루션(엔진 + 모바일만)
├─ .github/workflows/ios-ipa.yml   ← ★ 무료 macOS Actions로 .ipa 빌드
├─ mobile_check.sh                 ← ★ 리눅스/CI에서 브릿지 검증(아래 8번)
├─ tools/mobile_bridge/Program.cs  ← ★ 브릿지 스모크 하네스(메뉴·덱·이어하기 경로까지)
├─ tools/mobile_shots.py           ← ★ 852×393 Chromium 스크린샷·오류·넘침 검사
├─ tools/mobile_live_check.py      ← ★ 앱 모드(WKWebView 다리) 메뉴 흐름 검사
├─ tools/make_menu_preview.py      ← ★ 미리보기 덤프 생성
└─ MOBILE_IOS_GUIDE.md             ← 이 문서
```

- **PC판은 그대로**: `MarvelChampionsPC.sln`을 열어 쓰던 방식이 바뀌지 않습니다.
- **모바일은 따로**: `MarvelChampionsPC.Mobile.sln`만 열면 iOS 프로젝트만 보입니다(윈도우 VS에서 PC판 열 때 걸리적거리지 않음).
- **규칙은 하나**: 둘 다 같은 `MarvelChampionsPC.Engine`을 참조하므로, 룰을 고치면 두 판에 동시에 반영됩니다.
- **카드 데이터는 번들 복사 없음**: `cards.json`·`card_effects.json`은 엔진 어셈블리에 포함 리소스로 들어 있어
  앱에도 자동으로 따라갑니다(중복 사본을 두지 않아 갱신이 어긋나지 않습니다).

---

## 1. 지금 되는 것 / 아직 아닌 것 (v3)

**v3에서 새로 붙은 것 — 그림·PC판 기능·보드 디테일**
- **모든 그림**: 영웅·빌런 원형 초상화(`portraits/` 411장), 하수인·동료·음모·업그레이드·서포트·장착·손패·확대 창·버린 더미 목록은
  실제 카드 앞면(`cards/` 4,654장 — `01137a~01139b` 교정분 포함), 상태 토큰 5종·음모 심볼 4종·자원 4종은 `ui/` PNG.
  그림이 없는 카드는 카드 색 타일+이름으로 대신합니다.
- **인게임 보드(사용자 지정 디테일)**: 빌런 → 하수인 → 동료 → 히어로 **세로 4단**. 빌런은 그 단(段)의 **위쪽에 붙고** 바로 옆에 **메인 음모**.
  체력바(히어로는 방어막 바까지)를 **초상화 바로 밑에 밀착**, 빌런 **암약=파랑/보라 · 공격=빨강** 색 글자, **일상 형태는 회복만**,
  아이콘 없는 **텍스트+숫자** 스탯. 왼쪽 위 **조우덱**, 오른쪽 위 **로그·메뉴**, **라운드 표시 없음**.
- **손패**: '펼치기' 버튼 없이 화면 아래로 **카드 윗부분만 걸쳐 있다가**, 그 카드를 탭하면 올라오고 **바깥을 탭하면 다시 내려갑니다**.
  올라온 카드는 양옆이 잘리지 않게 폭·겹침을 계산해서 배치합니다(132px 카드 기준).
- **덱 · 버린 더미 분리**: 왼쪽 아래 두 더미를 따로 두고, **누르면 안의 카드 목록**(그림+이름)이 열립니다.
- **다중 모듈러 직접 선택**: 더 후드(9종 중 7/9), 모조매니아·썬더볼츠(1+인원) — 순서 배지·무작위·최소/최대 지키기.
- **캠페인 상세 창**: 단계·모드에 더해 **갤럭시 수배자들 마켓(유닛·구매)**, **사악한 동기 평판·기술**, **뮤턴트 제네시스 역할 선택**.
- **덱 빌더**: **MarvelCDB 불러오기**(주소/덱 ID 또는 덱 텍스트 붙여넣기 — 텍스트는 첫 줄에 영웅 이름, 그 아래 `2x 카드이름` 줄),
  **마나커브(0~5+)**, **자원 분포(에너지·정신·육체·만능)**,
  카드 그림 썸네일 + 탭하면 확대 미리보기, **Wave 필터(전체/Wave1~3)**, `'Pool` 성향(데드풀 팩) — **해금 전엔 0장, 해금 후 34장**(PC판과 같은 규칙).
- **듀오 멀리건**: 1P/2P 손패를 따로 보고 각자 교체.
- **타이틀 정리**: 좌하단 `영웅 5/71 …` 요약 제거. **새 게임 화면**: 하단 요약·우상단 1P 표시 제거, 모듈러 수에서 '종' 제거,
  **DUO 영웅 선택은 탭 없이 누를 때마다 1P(금색)→2P(파랑) 로 번갈아**(같은 영웅 중복 방지).

**그대로 되는 것 (v2부터)**
- **타이틀**: `START GAME`(옆으로 `SOLO` / `DUO` 펼침) · `DECK BUILDER` · `OPTIONS` · `END GAME`
- **진행도(해금) 연동**: PC판 `progress.json` 과 같은 형식 — 해금 영웅·시나리오, 영웅별 클리어 기록, 캠페인 단계·잠금,
  익스 클리어 보상의 **영웅 해금 택1 팝업**
- **덱 빌더 검증**: 엔진 `DeckRules` 그대로(40~50장·비고유 3장·고유 1장·성향 규칙)
- **이어하기**: `progress.json` / `decks/*.json` 으로 남고, 진행 중인 캠페인은 그 영웅의 **다음 단계가 기본 선택**
- 게임 중 → 메인 메뉴 · 다시 시작 · 엔진의 모든 선택 창/비용 지불 창 · 연출(배너·피해 숫자·큰 카드 공개) · 로그 · 승리 영역

**아직 아닌 것**
- **중간 저장(판 도중 세이브)**: 엔진에 판 상태 직렬화 API가 없습니다(PC판도 없음). 나가면 그 판은 버려집니다.
- **소리**: 엔진은 소리 종류를 보내지만 화면은 아직 무음(옵션 토글은 상태만 저장).
- **2인 동시 화면**: 듀오 진행은 되지만 화면은 지금 플레이어(1P) 기준입니다.
- **iOS 빌드는 맥/Actions 필요**: 이 리눅스 환경에서는 화면(Chromium)과 브릿지만 검증합니다.

---

## 2. 먼저 브라우저에서 화면만 확인하기

`MarvelChampionsPC.Mobile/Resources/web/index.html`을 더블클릭하면 됩니다.
**메뉴부터 그대로 열립니다** — 타이틀 → START GAME → 영웅·시나리오·모듈러 → 덱 선택 → 덱 빌더 → 옵션까지
진짜 데이터(`js/menu_preview.js` = 엔진에서 뽑은 덤프)로 그려지고, 시작을 누르면 뒤에 `js/preview.js` 의
**예시 보드**가 나옵니다(탭·겹친 더미·손패 부채꼴·대상 선택 조작 확인용).

> 미리보기용 덤프는 **'전체 해금' 상태**입니다(영웅 71·시나리오 65). 앱에서는 실제 진행도를 따르므로 처음엔 코어만 열려 있습니다.
> 덤프를 새로 만들 때: 아래 8번의 `mobile_check.sh --unlock-all ...` → `tools/make_menu_preview.py`.
>
> 폰에서 보고 싶으면: 이 폴더를 그대로 웹 서버에 올리지 말고, **아래 4~5번으로 앱을 설치**하세요.
> (사파리 홈 화면 추가는 앱과 별개로 동작하지 않습니다.)

---

## 3. GitHub 비공개 저장소에 올리기

1. GitHub에서 **New repository** → 이름 예: `marvel-champions-pc` → **Private** → Create.
2. `work/MarvelChampionsPC/` **폴더 안의 내용 전체**를 저장소 루트에 올립니다(폴더 자체가 아니라 안의 파일들).
   - 꼭 필요한 것: `MarvelChampionsPC.Engine/`, `MarvelChampionsPC.Mobile/`, `MarvelChampionsPC.Mobile.sln`,
     `.github/workflows/ios-ipa.yml`
   - PC판(`MarvelChampionsPC/`)·테스트·이미지 폴더를 올려도 되지만, **이미지·`bin`·`obj`는 올리지 않는 편이 빠릅니다**.
   - `.github` 폴더가 숨김이라 빠지기 쉽습니다. GitHub 웹에서 **Add file → Upload files**로 `.github/workflows/ios-ipa.yml`을
     직접 만드는 방법이 가장 확실합니다(파일 이름에 `/`를 치면 폴더가 만들어집니다).
3. 업로드가 끝나면 **Actions** 탭 → `iOS IPA (unsigned)` 워크플로가 보입니다.

> 저장소가 공개(Public)면 누구나 코드를 볼 수 있습니다. **Private**로 두세요.

---

## 4. Actions로 `.ipa` 받기 (무료, 맥 없이)

1. **Actions** → 왼쪽에서 `iOS IPA (unsigned)` 선택 → **Run workflow** → `Run workflow`.
2. 6~12분쯤 걸립니다(첫 실행은 iOS 워크로드 설치로 조금 더).
3. 초록 체크가 뜨면 그 실행을 눌러 아래 **Artifacts**에서 `MarvelChampionsPC-Mobile-ipa`를 내려받습니다(ZIP).
4. ZIP 안의 **`MarvelChampionsPC.Mobile.ipa`** 가 아이폰에 넣을 파일입니다.

**자주 나는 오류**
| 메시지 | 뜻 / 해결 |
|---|---|
| `dotnet workload install ios` 실패 | 무료 한도/일시 오류. 몇 분 뒤 다시 Run. |
| `.app 을 찾지 못했습니다` | 빌드 로그에서 컴파일 오류를 먼저 확인(대개 C# 오류). |
| `NETSDK1147` | `dotnet workload install ios` 단계가 빠졌거나 실패한 경우. |
| 실행 시간 초과 | 첫 실행은 오래 걸립니다. 한 번 더 Run 하면 캐시로 빨라집니다. |

---

## 5. 아이폰에 설치 (AltStore / SideStore)

무료 Apple ID로는 **7일마다 재서명**이 필요합니다. 두 가지 중 하나를 쓰면 됩니다.

### 5-A. SideStore (추천 · 같은 와이파이에서 자동 갱신)
1. PC에 **AltServer**(altstore.io) 설치 후 실행.
2. 아이폰에 **SideStore**를 설치(AltStore 경유 또는 공식 안내), PC와 **같은 와이파이**에서 페어링.
3. SideStore → **My Apps** → `+` → 다운로드한 `MarvelChampionsPC.Mobile.ipa` 선택.
4. SideStore 설정에서 **Background Refresh**(자동 재서명)를 켭니다. → 7일마다 자동으로 연장.

### 5-B. AltStore (수동 갱신)
1. PC에 **AltServer** 설치·실행 → 아이폰 연결.
2. AltServer 트레이 → **Install AltStore** → 본인 Apple ID 입력(2단계 인증이면 앱 전용 암호).
3. 아이폰 **AltStore** → **My Apps** → `+` → `.ipa` 선택.
4. **7일마다** `AltStore → My Apps → Refresh All`(PC의 AltServer가 켜져 있어야 함).

> 무료 Apple ID 제한: 동시에 **3개 앱**, 앱당 **7일**. 만료되면 아이콘이 회색이 되고, Refresh All로 되살아납니다.
> 번들 ID(`com.kwonosang.marvelchampions`)는 `MarvelChampionsPC.Mobile/Info.plist`에서 바꿀 수 있습니다.
> (다른 앱과 겹치면 설치가 실패합니다.)

---

## 6. 아이폰에서의 조작 (가로 시안 그대로)

**메뉴**(PC판과 같습니다)
- 타이틀: `START GAME` 을 누르면 옆으로 `SOLO` / `DUO` 가 펼쳐집니다 → 하나를 골라 새 게임 설정으로
- 새 게임: 왼쪽에서 영웅 → 가운데 위에서 `STANDARD`/`EXPERT`, 아래 목록에서 시나리오(잠긴 것은 🔒 와 사유) →
  오른쪽에서 모듈러 → 오른쪽 아래 `다음 →`
  - **DUO**: 영웅을 누를 때마다 **1P(금색) → 2P(파랑) → 1P …** 로 번갈아 들어갑니다. 이미 고른 영웅은 막힙니다.
  - **다중 모듈러**(더 후드 등): 오른쪽에 9종이 뜨고 고른 순서대로 번호가 붙습니다. `무작위` 로 7종을 다시 뽑습니다.
  - **캠페인**: 모듈러 칸 위 `캠페인` → 단계·마켓·평판·역할 창.
- 덱 선택: `내 덱` / `추천 기본 덱` / `+ 덱 빌딩` → `게임 시작`
- `BACK` 은 한 단계 뒤로, 팝업은 바깥을 누르면 닫힙니다.

**게임 중** (세로 4단: 빌런 → 하수인 → 동료 → 히어로)
- **영웅 탭** → 적/음모가 금색으로 빛납니다 → **적 탭 = 공격**, **음모 탭 = 저지**, 다시 영웅 탭 = 취소
- **일상 형태에서 영웅 탭 = 회복**, 옆 파란 원 = **형태 전환**, 금색 원 = **영웅/일상 능력**
- **손패**: 화면 아래에 카드 윗부분만 걸쳐 있습니다 → **카드를 탭하면 손패가 올라옵니다** → 카드 탭 → 확대 + `사용하기` →
  **카드 바깥(화면 위쪽)을 탭하면 다시 내려갑니다**
- **왼쪽 위 = 업그레이드 겹침 더미**(카드가 없으면 띠도 사라짐) 탭 → 부채꼴 펼침 → 카드 탭 → `능력 사용`
- **오른쪽 위 = 서포트 겹침 더미** (같은 방식)
- **빌런 왼쪽 = 장착 카드**, **빌런 오른쪽 = 메인 음모**, 그 옆 = **부가 음모(겹침)** 탭 → 펼침
- **왼쪽 아래 = 내 덱 / 버린 더미**(따로) → **누르면 안의 카드 목록**, **오른쪽 아래 = 턴 종료**
- **왼쪽 위 조우덱 · 승리 영역**, **오른쪽 위 로그 · 메뉴**. 라운드 숫자는 표시하지 않고 단계 이름만 가운데에 보여 줍니다.
- 엔진이 물어볼 때는 화면 위에 **선택 창**이 뜹니다(대상은 보드에서 직접 탭, 나머지는 목록에서 탭).

---

## 7. 앱 안의 화면 구조 (고칠 때)

```
JS(화면)  ──postMessage(JSON)──▶  MainViewController.DidReceiveScriptMessage
                                        │
                                        ▼
                                  EngineBridge.SendCommand
                                        │  (게임 스레드 큐에서 하나씩 실행)
                                        ▼
                                  Game (MarvelChampionsPC.Engine)
                                        │  IUi.Choose / Pay  →  답이 올 때까지 대기
                                        ▼
                                  BoardSnapshot / prompt / pay  (JSON)
                                        │
JS(화면)  ◀── MC.recv(json) ────────────┘   (메인 스레드에서 EvaluateJavaScript)
```

- 엔진은 **스레드 안전하지 않아서** 세션마다 전용 스레드에서만 만집니다. 화면은 절대 엔진을 직접 부르지 않습니다.
- 엔진이 `Choose`/`Pay`로 물으면 그 스레드는 답이 올 때까지 기다리고, 화면(메인 스레드)이 `answer`/`pay` 명령을 보내 깨웁니다.
- 새 판을 시작하면 이전 판은 `Abandoned`로 빠져나가고, 새 세션이 새 스레드에서 돕니다.

### 자주 고칠 곳
| 바꾸고 싶은 것 | 파일 |
|---|---|
| 색·모따기·배경·폰트 | `Resources/web/css/theme.css` |
| 메뉴 화면 모양(타이틀·새 게임·덱 빌더·옵션) | `Resources/web/css/menu.css` |
| 메뉴 흐름·선택 규칙(영웅/시나리오/모듈러/덱) | `Resources/web/js/menu.js` |
| 카드 타일·더미·시트 모양 | `Resources/web/css/theme.css` (아래쪽 `PC 테마 레이어`) |
| 화면 그리기·탭 동작 | `Resources/web/js/app.js` (`renderAll`, `onCardTap`, `applyPrompt`) |
| 화면에 보낼 정보 추가 | `Bridge/BoardSnapshot.cs` (`Card`, `Build`) |
| 메뉴가 읽는 진행도·덱 JSON | `Bridge/MenuState.cs` (`Menu`, `DeckState`, `Pool`, `Campaign`) |
| 엔진 호출 추가 | `Bridge/EngineBridge.cs` (`SendCommand`의 `switch`) |
| 앱 이름·번들 ID·방향 | `Info.plist` |

**진행도·덱은 어디에 저장되나 (아이폰)**

PC판은 실행 파일 옆(`progress.json`, `decks/`)에 저장하지만, iOS 앱 번들은 읽기 전용이라
모바일은 같은 파일 형식 그대로 쓰기 가능한 앱 데이터 폴더에 둡니다 (`Bridge/MenuState.cs` → `MobileStore`).

```
<앱 데이터>/MarvelChampionsPC/progress.json      ← 해금·클리어 기록·캠페인 진행(PC판과 같은 형식)
<앱 데이터>/MarvelChampionsPC/decks/*.json       ← 내 덱(PC판 DeckStore 와 같은 형식)
```

그래서 PC판에서 만든 `decks/*.json` 을 그대로 넣어도 읽힙니다. `OPTIONS` 의
**전체 해금(연습)** / **진행도 초기화** 로 진행도를 직접 바꿀 수 있습니다(PC판에는 없는 모바일 설정).

---

## 8. 고친 뒤 확인 (리눅스/CI에서도 가능)

```bash
# ① 기존 PC판이 그대로 빌드되는지 (엔진·테스트·WPF 컴파일 0오류)
sh work/MarvelChampionsPC/build_check.sh

# ② 모바일 브릿지가 실제 엔진과 맞는지 (메뉴→덱→게임을 실제로 돌려 봄)
sh work/MarvelChampionsPC/mobile_check.sh --turns 3
#   → 메뉴 → 덱 빌딩(40장 검증·저장) → 내 덱으로 시작 → quit·진행도 저장 →
#     잠긴 시나리오/같은 영웅 듀오 거절 → 듀오 시작 → 멀리건 → 카드 → 공격 → 턴 종료
#   → 'Pool 성향 카드: 해금 전 0장 / 전체 해금 후 34장' 도 함께 확인합니다.
#   → MarvelCDB 가져오기도 확인합니다: 붙여넣은 덱 텍스트('스파이더맨 … 2x 웹슈터 …') 19장,
#     실제 주소(https://marvelcdb.com/decklist/view/100) → 아이언맨 40장.
#   → 화면 확인용 덤프(실제 엔진 스냅샷 + 메뉴/덱 JSON):
sh work/MarvelChampionsPC/mobile_check.sh --turns 3 --scenario klaw --hero captain-marvel --unlock-all \
  --dump-best --dump build/mobile/_dump/board.json \
  --menu-json build/mobile/_dump/menu_full.json --deck-json build/mobile/_dump/deck_full.json

# ③ 화면(852×393) 렌더 — 실제 엔진 스냅샷을 꽂아 콘솔 오류·넘침 확인 + 스크린샷(downloads/)
python3 work/MarvelChampionsPC/tools/mobile_web_prep.py     # build/mobile_web + 에셋 링크
python3 work/MarvelChampionsPC/tools/mobile_shots.py
#   → downloads/마블챔피언스_모바일_v3_인게임.png · _손패.png · _새게임.png · _덱빌더.png

# ④ 앱 모드(WKWebView 다리) 조작 검사 — 명령 이름·화면 반응이 브릿지와 맞는지
python3 work/MarvelChampionsPC/tools/mobile_live_check.py
#   → 타이틀 요약 제거 · DUO 교대 선택 · 다중 모듈러 · 캠페인(마켓) · 웨이브 필터 ·
#     썸네일 확대 · MarvelCDB · 버린 더미 목록 · 손패 올리기/내리기 · 듀오 멀리건까지 40여 항목
```

`mobile_check.sh`는 iOS 화면(WKWebView)만 빼고 나머지를 그대로 컴파일·실행합니다.
**브릿지가 쓰는 엔진 타입·메서드 시그니처가 틀리면 여기서 바로 오류가 납니다.**
(하네스는 `build/mobile/_smoke_data`에 진행도·덱을 만들어 쓰고 지우므로 실제 데이터는 건드리지 않습니다.)

> 이 리눅스 환경의 Chromium은 `libnspr4` 등이 없어 `tools/pw_env.py` 가 `tmp/pwlibs` 를 `LD_LIBRARY_PATH` 로 넘깁니다.
> 다른 PC에서 돌릴 때는 `playwright install chromium` 만 되어 있으면 그대로 됩니다(스크립트가 알아서 처리).

### 에셋은 어디에 있나 (앱 번들)
앱은 그림을 **복사해 두지 않고** PC판 Assets 를 번들 경로로 링크합니다(`MarvelChampionsPC.Mobile.csproj`).

| 원본 | 번들 경로 | 화면에서 쓰는 곳 |
|---|---|---|
| `MarvelChampionsPC/Assets/Portraits/*.webp` (411) | `Resources/web/portraits/` | 영웅·빌런 원형 초상화, 시나리오 타일 |
| `MarvelChampionsPC/Assets/Cards_Mobile/*.webp` (4,654) | `Resources/web/cards/` | 필드 카드·손패·확대·목록 썸네일 |
| `MarvelChampionsPC/Assets/Ui_Mobile/{tokens,symbols,res}/*.png` (13) | `Resources/web/ui/` | 상태 토큰·음모 심볼·자원 |

로컬 Chromium 렌더도 같은 상대 경로를 쓰도록 `tools/mobile_web_prep.py` 가 `build/mobile_web/` 에
`cards/`·`portraits/`·`ui/` 링크를 만듭니다(에셋 복사 없음).

---

## 9. 문제 해결

| 증상 | 확인 |
|---|---|
| 앱이 검은 화면 | `Resources/web/index.html`이 번들에 들어갔는지(`BundleResource`), `MainViewController` 로그 확인 |
| 시작 화면이 "엔진을 기다리는 중…"에서 멈춤 | 카드 데이터 로드 실패. `Console`에서 `ready` 메시지의 `cardCount` 확인 |
| 카드를 눌러도 반응 없음 | 지금 단계에서 낼 수 없는 카드(회색 안내가 뜸), 또는 선택 창이 떠 있는 상태 |
| 선택 창이 계속 뜸 | 엔진이 답을 기다리는 중. `취소`가 있으면 취소, 없으면 목록에서 하나를 골라야 진행됩니다 |
| 카드·초상화가 색 타일로만 보임 | 번들에 `Resources/web/cards/`·`portraits/`·`ui/` 가 들어갔는지 확인(`.csproj` 의 `BundleResource Link`) |
| 앱 크기가 커짐(약 60MB) | 정상입니다 — 카드 4,654장·초상화 411장이 번들에 링크됩니다 |
| 설치가 안 됨(서명 오류) | 무료 계정 3앱 제한, 번들 ID 중복, AltServer/와이파이 연결 확인 |
| 7일 뒤 아이콘이 회색 | AltStore/SideStore에서 Refresh(또는 Background Refresh 켜기) |

---

## 10. 다음에 붙이기 좋은 것

1. **소리** — 엔진 `sfx` 메시지 → WebAudio, 카드별 짧은 효과음(옵션의 효과음 토글에 연결)
2. **중간 저장(판 도중 세이브)** — 엔진에 `Game` 상태 직렬화를 먼저 넣어야 합니다(PC판도 아직 없음)
3. **2인 동시 화면** — 스냅샷에 `players` 배열(체력·손패 수·활성)이 이미 있습니다
4. **덱 빌더 세부** — 고유/숙적 보기, 카드 hover 대신 길게 눌러 미리보기, 덱 공유(텍스트 내보내기)
5. **아이패드/가로 폰 크기별 미세 조정** — `--u`(화면 폭 1/852) 기준이라 대부분 자동입니다

---

## 11. 이 ZIP 안에 무엇이 들어 있나 (v3)

`MarvelChampionsPC_Mobile_v3.zip` 은 `work/MarvelChampionsPC/` 위에 **그대로 덮어쓰면** 되는 구조입니다.

```
MarvelChampionsPC.Mobile/                 (앱 소스 + Resources/web — 코드·HTML·CSS·JS·폰트·배경)
MarvelChampionsPC.Mobile.sln
mobile_check.sh
MOBILE_IOS_GUIDE.md
.github/workflows/ios-ipa.yml
MarvelChampionsPC/Assets/Portraits/*.webp        (411장)
MarvelChampionsPC/Assets/Cards_Mobile/*.webp     (4,654장 — 01137a~01139b 교정분 포함)
MarvelChampionsPC/Assets/Ui_Mobile/{tokens,symbols,res}/*.png  (13개)
```

- **PC판 코드(`MarvelChampionsPC/*.cs`, `MarvelChampionsPC.Engine/*.cs`)는 들어 있지 않습니다** — 건드리지 않았습니다.
  (덮어써도 기존 PC판 소스는 그대로 남습니다.)
- 그림 에셋이 함께 들어 있어 **압축을 풀면 바로 `.ipa` 빌드**할 수 있습니다(따로 받을 파일 없음).
