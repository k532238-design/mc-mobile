<#
.SYNOPSIS
  MarvelChampionsPC PC판 Release 단일 EXE publish (Obfuscar 난독화 포함).

.DESCRIPTION
  - dotnet publish -c Release -r win-x64 --self-contained true
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
    -p:IncludeAllContentForSelfExtract=true -p:DebugType=none -p:DebugSymbols=false
  - 난독화는 MarvelChampionsPC.csproj 의 ObfuscateForPublish 타깃이 publish 중에
    MarvelChampionsPC.dll + MarvelChampionsPC.Engine.dll 을 함께 처리해
    단일 EXE 번들에 넣는다(설정: 루트 obfuscar.xml).
    도구(Obfuscar.GlobalTool 2.2.38)는 .config/dotnet-tools.json 에 고정돼 있고
    이 스크립트가 dotnet tool restore 로 준비한다.
  - publish 후 산출 폴더에 PDB 가 하나라도 있으면 실패로 처리한다.

  주의 1) Assets\Cards\*.png 원본이 없으면 카드 이미지가 빈칸으로 나온다.
          (합본에는 Cards_Mobile\*.webp 만 있고 PC 코드가 읽는 Assets\Cards\*.png 가 없음.
           스크립트는 경고만 하고 계속 진행하므로, 배포 전 개수를 꼭 확인할 것.)
  주의 2) IncludeAllContentForSelfExtract=true 에서는 실행 시 번들이 임시 추출 폴더에
          풀리고 AppContext.BaseDirectory 가 그 추출 폴더를 가리킨다.
          Assets(카드/폰트/사운드)는 번들 안에서 찾아지고, progress.json 과 decks\ 폴더는
          Environment.ProcessPath 기준이라 EXE 를 어디에 두든 EXE 옆 폴더를 읽고 쓴다.

.EXAMPLE
  .\publish_pc.ps1
  .\publish_pc.ps1 -OutputDir publish\win-x64
  .\publish_pc.ps1 -NoObfuscate   # 난독화 없이 publish (문제 분리용)
#>
[CmdletBinding()]
param(
    [string]$OutputDir = "publish\win-x64",
    [switch]$NoObfuscate
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
if (-not $root) { $root = (Get-Location).Path }
Set-Location $root

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw ".NET SDK(dotnet)를 찾을 수 없습니다. .NET 8 SDK 설치 후 다시 실행하세요."
}

# --- 에셋 확인 (없어도 진행하되 크게 경고) ---
$cardPng = @(Get-ChildItem -Path "MarvelChampionsPC\Assets\Cards" -Filter *.png -ErrorAction SilentlyContinue)
if ($cardPng.Count -eq 0) {
    Write-Warning "MarvelChampionsPC\Assets\Cards\*.png 가 없습니다. 이대로 publish 하면 카드 이미지가 표시되지 않습니다(Cards_Mobile webp 는 PC 코드가 읽지 않음)."
} else {
    Write-Host "카드 이미지 PNG: $($cardPng.Count)장"
}
foreach ($dir in @("Fonts", "Ui", "Sounds")) {
    $n = @(Get-ChildItem -Path "MarvelChampionsPC\Assets\$dir" -Recurse -File -ErrorAction SilentlyContinue).Count
    if ($n -eq 0) { Write-Warning "MarvelChampionsPC\Assets\$dir 가 비어 있습니다." }
}

# --- Obfuscar 도구 준비 (로컬 도구 매니페스트) ---
if (-not $NoObfuscate) {
    Write-Host "dotnet tool restore (Obfuscar)..."
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw "dotnet tool restore 실패 (exit $LASTEXITCODE)" }
}

# --- clean (이전 패치 캐시 방지) ---
dotnet clean MarvelChampionsPC\MarvelChampionsPC.csproj -c Release -r win-x64

# --- publish ---
$publishArgs = @(
    "publish", "MarvelChampionsPC\MarvelChampionsPC.csproj",
    "-c", "Release",
    "-r", "win-x64",
    "--self-contained", "true",
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-p:IncludeAllContentForSelfExtract=true",
    "-p:DebugType=none",
    "-p:DebugSymbols=false",
    "-o", $OutputDir
)
if ($NoObfuscate) { $publishArgs += "-p:Obfuscate=false" }

Write-Host "dotnet $($publishArgs -join ' ')"
dotnet @publishArgs
if ($LASTEXITCODE -ne 0) { throw "dotnet publish 실패 (exit $LASTEXITCODE)" }

# --- PDB 제거 확인 ---
$pdb = @(Get-ChildItem -Path $OutputDir -Recurse -Filter *.pdb -ErrorAction SilentlyContinue)
if ($pdb.Count -gt 0) {
    $pdb | ForEach-Object { Write-Warning "PDB 발견: $($_.FullName)" }
    throw "publish 산출물에 PDB 가 $($pdb.Count)개 남아 있습니다."
}
Write-Host "PDB 확인: 없음"

# --- 결과 요약 ---
$exe = Join-Path $OutputDir "MarvelChampionsPC.exe"
if (-not (Test-Path $exe)) { throw "산출 EXE 를 찾을 수 없습니다: $exe" }
$sizeMb = [math]::Round((Get-Item $exe).Length / 1MB, 1)
Write-Host ""
Write-Host "완료: $exe ($sizeMb MB)"
Get-ChildItem -Path $OutputDir -Recurse -File | ForEach-Object {
    Write-Host ("  {0} ({1:N0} bytes)" -f $_.FullName.Substring((Resolve-Path $OutputDir).Path.Length + 1), $_.Length)
}
Write-Host "progress.json/decks 는 EXE 옆 폴더를 읽고 씁니다."
