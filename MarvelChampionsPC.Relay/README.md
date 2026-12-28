# MarvelChampionsPC.Relay — 마딱 멀티모드 2단계 릴레이 (독립 구현)

> 기준 코드: `v3.17.20` (버전 번호 변경 없음) · 작성 2026-12-27
> **엔진 참조 0개 · 기존 솔루션/csproj/파일 수정 0건.** 이 폴더 하나만 통째로 받아 쓰면 된다.
> 설계 근거: 뮤쟈 `피클 다음 작업 지시서`(2026-12-27) §2단계 + `마딱_멀티모드_사용자결정확정서_20261227-2.md`(M-1·M-6·M-8·M-12·M-14·M-21·M-7).

## 구성

```
MarvelChampionsPC.Relay/
├─ RelayCore/                순수 C# (.NET 8) 라이브러리 — 방·좌석·중계·로그·시간 만료. 외부 패키지 0
│   ├─ RelayConfig.cs        상수·옵션 (HostGraceSeconds=300, IdleCloseSeconds=600, PingIntervalSeconds=20, ...)
│   ├─ RelayProtocol.cs      메시지 종류·오류 코드·close code 상수
│   ├─ RelayEnvelope.cs      봉투 { type, roomId, seq, ts, payload } 직렬화·파싱
│   ├─ RelayRoom.cs          방·좌석·입력 로그·연결·싱크 인터페이스(IRelaySink)
│   ├─ RoomCodeGenerator.cs  방 코드 생성(혼동 문자 제외 31자) + 난수 원천(IRelayRandom)
│   └─ RelayServer.cs        릴레이 본체 (Create/Join/중계/재접속/Tick 만료)
├─ RelayHost/                ASP.NET Core Kestrel WebSocketHost 어댑터 (최소 API)
│   └─ Program.cs            GET /health · POST /room · DELETE /room/{code} · GET /ws
├─ RelayCore.Tests/          릴레이 코어 자체 테스트 (콘솔, 외부 패키지 0) — 31건
├─ RelayHost.Tests/          실제 Kestrel + ClientWebSocket 종단 테스트 — 13건
└─ scripts/
    ├─ run_core_tests.sh     dotnet run 으로 코어 테스트
    ├─ run_host.sh           dotnet run 으로 릴레이 호스트 실행
    └─ build_csc_offline.sh  dotnet build가 막힌 환경용: Roslyn csc.dll 직접 컴파일 + 실행
```

## 실행

```bash
# 코어 자체 테스트 (31건 — PASS/FAIL, 실패 시 종료 코드 1)
dotnet run --project MarvelChampionsPC.Relay/RelayCore.Tests

# 릴레이 호스트 (기본 http://127.0.0.1:5088)
RELAY_URL=http://127.0.0.1:5088 dotnet run --project MarvelChampionsPC.Relay/RelayHost

# 다른 터미널에서 종단 테스트 (호스트가 떠 있는 상태)
RELAY_TEST_HTTP=http://127.0.0.1:5088 RELAY_TEST_WS=ws://127.0.0.1:5088/ws \
  dotnet run --project MarvelChampionsPC.Relay/RelayHost.Tests

# dotnet build CLI가 NuGet-Migrations 뮤텍스 오류로 막히는 환경(이 작업 환경)에서 검증한 방법
DOTNET_BIN=/workspace/.dotnet/dotnet scripts/build_csc_offline.sh /tmp/relay-out
```

## 환경 변수 (RelayHost)

| 변수 | 기본값 | 뜻 |
|---|---:|---|
| `RELAY_URL` | `http://127.0.0.1:5088` | Kestrel 바인딩 주소 |
| `RELAY_HOST_GRACE_SECONDS` | `300` | 호스트 오프라인 유예 |
| `RELAY_IDLE_CLOSE_SECONDS` | `600` | 소켓 유휴 close (`> HOST_GRACE` 강제) |
| `RELAY_PING_INTERVAL_SECONDS` | `20` | 클라이언트 ping 권장 주기(안내값) |
| `RELAY_AUTH_TIMEOUT_SECONDS` | `10` | 첫 프레임 인증 제한 |
| `RELAY_HOST_FIRST_CONNECT_GRACE_SECONDS` | `180` | REST 생성 뒤 호스트 첫 연결 유예 |
| `RELAY_ROOM_TTL_SECONDS` | `43200` | 방 수명 12시간 |
| `RELAY_MAX_LOG_ENTRIES` | `100000` | 입력 로그 상한 |
| `RELAY_TOMBSTONE_SECONDS` | `3600` | 만료 방 코드 기억(ROOM_EXPIRED 구분) |

*모든 초 수는 `제안값`이다 — 사용자 확정 전(프로토콜 명세 §7 미결). 코드에서 `RelayConfig`로 조정한다.*

## 절대 하지 않은 것

- `MarvelChampionsPC.Engine/*`, `BoardSnapshot.cs`, `app.js`, `menu.js`, `MainWindow.cs`, 기존 `.sln`/`.csproj` 수정 **0건** (이 폴더는 새 독립 폴더)
- 버전 번호 변경 없음 (`v3.17.20` 유지)
- 게임 규칙 로직 없음 — 릴레이는 방·좌석·메시지 전달·로그 보관만 한다. `help`(M-7)는 프로토콜 자리(전달·로그)만 지원한다.

프로토콜 상세는 `downloads/마딱_멀티모드_2단계_프로토콜명세_20261227.md`, 검증 결과는 `downloads/마딱_멀티모드_2단계_릴레이_구현보고서_20261227.md`.
