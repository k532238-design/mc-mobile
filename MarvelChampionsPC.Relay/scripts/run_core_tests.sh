#!/usr/bin/env bash
# RelayCore 자체 테스트 31건 실행 (일반 dotnet SDK 환경)
set -euo pipefail
HERE="$(cd "$(dirname "$0")/.." && pwd)"
exec dotnet run --project "$HERE/RelayCore.Tests" -c Release
