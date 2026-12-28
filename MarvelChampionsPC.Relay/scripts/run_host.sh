#!/usr/bin/env bash
# 릴레이 호스트 실행 (기본 http://127.0.0.1:5088)
# 예: RELAY_URL=http://0.0.0.0:5088 RELAY_HOST_GRACE_SECONDS=300 scripts/run_host.sh
set -euo pipefail
HERE="$(cd "$(dirname "$0")/.." && pwd)"
export RELAY_URL="${RELAY_URL:-http://127.0.0.1:5088}"
exec dotnet run --project "$HERE/RelayHost" -c Release
