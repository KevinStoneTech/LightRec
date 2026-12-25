$ErrorActionPreference = "Stop"

$rootDir    = $PSScriptRoot
$csprojPath = Join-Path $rootDir "LightRec.csproj"
$iconPath   = Join-Path $rootDir "app.ico"
$iconScript = Join-Path $rootDir "generate_icon.ps1"
$distDir    = Join-Path $rootDir "dist"
$toolsDir   = Join-Path $rootDir "tools"
$ffmpegSrc  = Join-Path $toolsDir "ffmpeg.exe"
$issPath    = Join-Path $rootDir "installer.iss"
$setupOut   = Join-Path $rootDir "setup_out"

Write-Host "====================================================" -ForegroundColor Cyan
Write-Host "  LightRec - Gerador de Instalador Windows" -ForegroundColor Cyan
Write-Host "====================================================" -ForegroundColor Cyan

if (-not (Test-Path $csprojPath)) { throw "LightRec.csproj nao encontrado em: $rootDir" }
if (-not (Test-Path $issPath))    { throw "installer.iss nao encontrado em: $rootDir" }

# 0. Gera app.ico automaticamente caso ainda nao exista
if (-not (Test-Path $iconPath)) {
    if (Test-Path $iconScript) {
        Write-Host "[0/4] Gerando icone multi-resolucao app.ico..." -ForegroundColor Yellow
        & powershell -NoProfile -ExecutionPolicy Bypass -File $iconScript
    } else {
        throw "app.ico nao encontrado e generate_icon.ps1 ausente."
    }
}

# 1. Leitura do TargetFramework e Version direto do LightRec.csproj
[xml]$csproj = Get-Content -Path $csprojPath -Raw
$propGroup = $csproj.Project.PropertyGroup | Where-Object { $_.TargetFramework } | Select-Object -First 1

$targetFramework = $propGroup.TargetFramework.Trim()
$appVersion = if ($propGroup.Version) { $propGroup.Version.Trim() } else { "2.1.0" }
$isNet48 = ($targetFramework -ieq "net48")
$requireNet48 = if ($isNet48) { "1" } else { "0" }

Write-Host "[1/4] Projeto detectado: LightRec v$appVersion ($targetFramework)" -ForegroundColor Yellow

# 2. Limpeza da pasta dist e publicacao Release
Write-Host "[2/4] Limpando pasta dist e compilando em Release..." -ForegroundColor Yellow

if (Test-Path $distDir) { Remove-Item -Path $distDir -Recurse -Force }
New-Item -ItemType Directory -Path $distDir | Out-Null

if ($isNet48) {
    & dotnet publish $csprojPath -c Release -o $distDir
} else {
    & dotnet publish $csprojPath -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o $distDir
}

if ($LASTEXITCODE -ne 0) { throw "Falha ao compilar o projeto." }

Get-ChildItem -Path $distDir -Filter "*.pdb" -Recurse -ErrorAction SilentlyContinue | Remove-Item -Force

# 3. Validacao e copia do ffmpeg.exe
Write-Host "[3/4] Verificando motor FFmpeg..." -ForegroundColor Yellow

if (-not (Test-Path $ffmpegSrc)) {
    $setupFfmpeg = Join-Path $rootDir "setup_ffmpeg.ps1"
    if (Test-Path $setupFfmpeg) {
        & powershell -NoProfile -ExecutionPolicy Bypass -File $setupFfmpeg
    }
}

if (-not (Test-Path $ffmpegSrc)) { throw "ffmpeg.exe nao encontrado em: $ffmpegSrc" }
Copy-Item -Path $ffmpegSrc -Destination (Join-Path $distDir "ffmpeg.exe") -Force

# 4. Compilacao no Inno Setup
Write-Host "[4/4] Gerando instalador com Inno Setup..." -ForegroundColor Yellow

$isccCandidates = @(
    (Get-Command "ISCC.exe" -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -ErrorAction SilentlyContinue),
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles}\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) }

$isccPath = $isccCandidates | Select-Object -First 1
if (-not $isccPath) {
    Write-Host "Inno Setup 6 nao encontrado. Instale via: winget install --id JRSoftware.InnoSetup -e" -ForegroundColor Red
    exit 1
}

& $isccPath "/DMyAppVersion=$appVersion" "/DRequireNet48=$requireNet48" $issPath
if ($LASTEXITCODE -ne 0) { throw "Erro ao compilar o instalador." }

$installerFile = Join-Path $setupOut "LightRec_Setup_v$appVersion.exe"
if (Test-Path $installerFile) {
    $sizeMB = [Math]::Round((Get-Item $installerFile).Length / 1MB, 2)
    Write-Host ""
    Write-Host "====================================================" -ForegroundColor Green
    Write-Host "  Instalador v$appVersion gerado com sucesso!" -ForegroundColor Green
    Write-Host "  Arquivo: $installerFile" -ForegroundColor White
    Write-Host "  Tamanho: $sizeMB MB" -ForegroundColor White
    Write-Host "====================================================" -ForegroundColor Green
}