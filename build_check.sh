#!/bin/sh
# ─────────────────────────────────────────────────────────────
# 오프라인(Linux) 검증 스크립트 — .NET 8 SDK + Roslyn(csc) 으로 직접 컴파일
#  1) 엔진 라이브러리 (net8.0)
#  2) 규칙 테스트 콘솔 → 실제 실행
#  3) WPF 앱 (net8.0-windows, WindowsDesktop 참조 어셈블리) 문법/타입 검사
# 사용: sh build_check.sh [--run-tests]
# ─────────────────────────────────────────────────────────────
set -e
ROOT=/workspace
DOTNET=$ROOT/.dotnet
CSC=$DOTNET/sdk/8.0.428/Roslyn/bincore/csc.dll
REFCORE=$DOTNET/packs/Microsoft.NETCore.App.Ref/8.0.34/ref/net8.0
REFWD=$ROOT/refs/wd/ref/net8.0
PROJ=$ROOT/work/MarvelChampionsPC
OUT=$ROOT/build/out
mkdir -p "$OUT"

export DOTNET_ROOT=$DOTNET
export DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1
export DOTNET_CLI_TELEMETRY_OPTOUT=1
DN="$DOTNET/dotnet"

# 참조 목록(.rsp) 생성
if [ ! -f "$OUT/core.rsp" ]; then
  : > "$OUT/core.rsp"
  for f in "$REFCORE"/*.dll; do
    case "$(basename "$f")" in
      WindowsBase.dll) continue ;;   # WindowsDesktop 판을 쓴다(중복 참조 방지)
    esac
    echo "-r:$f" >> "$OUT/core.rsp"
  done
fi
if [ ! -f "$OUT/wd.rsp" ]; then
  : > "$OUT/wd.rsp"
  for f in "$REFWD"/*.dll; do echo "-r:$f" >> "$OUT/wd.rsp"; done
fi

echo "=== 1) 엔진 ==="
$DN exec "$CSC" -nologo -noconfig -nostdlib -target:library -langversion:12 -nullable:disable \
  -out:"$OUT/MarvelChampionsPC.Engine.dll" \
  @"$OUT/core.rsp" \
  "$PROJ"/MarvelChampionsPC.Engine/*.cs "$PROJ"/MarvelChampionsPC.Engine/Cards/*.cs "$PROJ"/MarvelChampionsPC.Engine/Cards/Handlers/*.cs
echo "engine OK"

echo "=== 2) 테스트 ==="
$DN exec "$CSC" -nologo -noconfig -nostdlib -target:exe -langversion:12 -nullable:disable \
  -out:"$OUT/MarvelChampionsPC.Engine.Tests.dll" \
  @"$OUT/core.rsp" \
  -r:"$OUT/MarvelChampionsPC.Engine.dll" \
  "$PROJ"/MarvelChampionsPC.Engine.Tests/*.cs
echo "tests build OK"

# 실행용 카드 데이터
mkdir -p "$OUT/Data"
cp "$PROJ/MarvelChampionsPC.Engine/Data/cards.json" "$OUT/Data/cards.json"
cp "$PROJ/MarvelChampionsPC.Engine/Data/card_effects.json" "$OUT/Data/card_effects.json"
cat > "$OUT/MarvelChampionsPC.Engine.Tests.runtimeconfig.json" <<'JSON'
{
  "runtimeOptions": {
    "tfm": "net8.0",
    "framework": { "name": "Microsoft.NETCore.App", "version": "8.0.0" },
    "configProperties": { "System.Globalization.Invariant": true }
  }
}
JSON
cat > "$OUT/MarvelChampionsPC.Engine.runtimeconfig.json" <<'JSON'
{
  "runtimeOptions": {
    "tfm": "net8.0",
    "framework": { "name": "Microsoft.NETCore.App", "version": "8.0.0" },
    "configProperties": { "System.Globalization.Invariant": true }
  }
}
JSON

if [ "$1" = "--run-tests" ]; then
  echo "=== 2a) 카드 규칙 감사 (textEn ↔ 데이터·코드) ==="
  if command -v python3 >/dev/null 2>&1; then
    python3 "$PROJ/tools/audit_card_rules.py"
  else
    echo "(python3 없음 — 감사 생략)"
  fi
  echo "=== 2b) 테스트 실행 ==="
  $DN exec "$OUT/MarvelChampionsPC.Engine.Tests.dll"
fi

echo "=== 3) WPF 앱 (컴파일 검사) ==="
$DN exec "$CSC" -nologo -noconfig -nostdlib -target:winexe -langversion:12 -nullable:disable \
  -out:"$OUT/MarvelChampionsPC.dll" \
  @"$OUT/core.rsp" @"$OUT/wd.rsp" \
  -r:"$OUT/MarvelChampionsPC.Engine.dll" \
  "$PROJ"/MarvelChampionsPC/*.cs "$PROJ"/MarvelChampionsPC/Ui/*.cs "$PROJ"/MarvelChampionsPC/Multi/*.cs
echo "wpf OK  →  $OUT/MarvelChampionsPC.dll"
