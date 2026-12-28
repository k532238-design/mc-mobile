#!/usr/bin/env bash
# dotnet build CLI 가 NuGet-Migrations 뮤텍스 오류로 막히는 환경(리눅스 샌드박스)에서
# 같은 SDK 의 Roslyn csc.dll 을 직접 불러 컴파일·실행하는 대체 스크립트.
#
# 사용:
#   DOTNET_BIN=/workspace/.dotnet/dotnet scripts/build_csc_offline.sh <outdir> [--e2e]
#   (DOTNET_BIN 을 주지 않으면 PATH 의 dotnet 을 쓴다)
set -euo pipefail

HERE="$(cd "$(dirname "$0")/.." && pwd)"
DOTNET_BIN="${DOTNET_BIN:-dotnet}"
OUT="${1:-$HERE/.relay-out}"
E2E="${2:-}"

DOTNET_RESOLVED="$(readlink -f "$DOTNET_BIN")"
DOTNET_HOME="$(dirname "$DOTNET_RESOLVED")"
SDK_DIR="$(ls -d "$DOTNET_HOME"/sdk/* | sort -V | tail -1)"
CSC="$SDK_DIR/Roslyn/bincore/csc.dll"
NET_REF="$(ls -d "$DOTNET_HOME"/packs/Microsoft.NETCore.App.Ref/*/ref/net8.0 | head -1)"
ASP_REF="$(ls -d "$DOTNET_HOME"/packs/Microsoft.AspNetCore.App.Ref/*/ref/net8.0 | head -1)"
REFS="$(ls "$NET_REF"/*.dll | sed 's/^/-r:/' | tr '\n' ' ')"
WREFS="$(ls "$ASP_REF"/*.dll | sed 's/^/-r:/' | tr '\n' ' ')"

export DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1

mkdir -p "$OUT"
echo "[1/5] RelayCore"
"$DOTNET_BIN" "$CSC" -nologo -target:library -out:"$OUT/MarvelChampionsPC.Relay.Core.dll" \
  -nullable:enable -langversion:12 -nowarn:CS8618 $REFS "$HERE"/RelayCore/*.cs
echo "[2/5] RelayCore.Tests"
"$DOTNET_BIN" "$CSC" -nologo -target:exe -out:"$OUT/MarvelChampionsPC.Relay.Core.Tests.dll" \
  -nullable:enable -langversion:12 -nowarn:CS8618 $REFS -r:"$OUT/MarvelChampionsPC.Relay.Core.dll" "$HERE"/RelayCore.Tests/*.cs
echo "[3/5] RelayHost"
"$DOTNET_BIN" "$CSC" -nologo -target:exe -out:"$OUT/MarvelChampionsPC.Relay.Host.dll" \
  -nullable:enable -langversion:12 -nowarn:CS8618 $REFS $WREFS -r:"$OUT/MarvelChampionsPC.Relay.Core.dll" "$HERE"/RelayHost/*.cs
echo "[4/5] RelayHost.Tests"
"$DOTNET_BIN" "$CSC" -nologo -target:exe -out:"$OUT/RelayHost.Tests.dll" \
  -nullable:enable -langversion:12 -nowarn:CS8618 $REFS "$HERE"/RelayHost.Tests/*.cs

cat > "$OUT/MarvelChampionsPC.Relay.Core.Tests.runtimeconfig.json" <<'EOF'
{ "runtimeOptions": { "tfm": "net8.0", "framework": { "name": "Microsoft.NETCore.App", "version": "8.0.0" }, "rollForward": "LatestPatch", "configProperties": { "System.Globalization.Invariant": true } } }
EOF
cat > "$OUT/RelayHost.Tests.runtimeconfig.json" <<'EOF'
{ "runtimeOptions": { "tfm": "net8.0", "framework": { "name": "Microsoft.NETCore.App", "version": "8.0.0" }, "rollForward": "LatestPatch", "configProperties": { "System.Globalization.Invariant": true } } }
EOF
cat > "$OUT/MarvelChampionsPC.Relay.Host.runtimeconfig.json" <<'EOF'
{
  "runtimeOptions": {
    "tfm": "net8.0",
    "frameworks": [
      { "name": "Microsoft.AspNetCore.App", "version": "8.0.0" },
      { "name": "Microsoft.NETCore.App", "version": "8.0.0" }
    ],
    "rollForward": "LatestPatch",
    "configProperties": { "System.Globalization.Invariant": true }
  }
}
EOF

echo "[5/5] RelayCore.Tests 실행"
"$DOTNET_BIN" "$OUT/MarvelChampionsPC.Relay.Core.Tests.dll"

if [ "$E2E" = "--e2e" ]; then
  PORT="${RELAY_TEST_PORT:-5088}"
  echo "--- RelayHost 기동 (127.0.0.1:$PORT) + RelayHost.Tests ---"
  (cd "$OUT" && RELAY_URL="http://127.0.0.1:$PORT" "$DOTNET_BIN" MarvelChampionsPC.Relay.Host.dll > host.log 2> host.err) &
  HOST_PID=$!
  trap 'kill $HOST_PID 2>/dev/null || true' EXIT
  sleep 3
  (cd "$OUT" && RELAY_TEST_HTTP="http://127.0.0.1:$PORT" RELAY_TEST_WS="ws://127.0.0.1:$PORT/ws" "$DOTNET_BIN" RelayHost.Tests.dll)
fi
