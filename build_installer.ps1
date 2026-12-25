$ErrorActionPreference = "Stop"

$rootDir    = $PSScriptRoot
$csprojPath = Join-Path $rootDir "LightRec.csproj"
$distDir    = Join-Path $rootDir "dist"
$toolsDir   = Join-Path $rootDir "tools"
$ffmpegSrc  = Join-Path $toolsDir "ffmpeg.exe"
$issPath    = Join-Path $rootDir "installer.iss"
$setupOut   = Join-Path $rootDir "setup_out"

Write-Host "====================================================" -ForegroundColor Cyan
Write-Host "  LightRec - Gerador de Instalador Windows" -ForegroundColor Cyan
Write-Host "====================================================" -ForegroundColor Cyan

if (-not (Test-Path $csprojPath)) {
    throw "Arquivo LightRec.csproj nao encontrado em: $rootDir"
}

if (-not (Test-Path $issPath)) {
    throw "Arquivo installer.iss nao encontrado em: $rootDir"
}

# 1. Leitura do TargetFramework e Version direto do LightRec.csproj
[xml]$csproj = Get-Content -Path $csprojPath -Raw
$propGroup = $csproj.Project.PropertyGroup | Where-Object { $_.TargetFramework } | Select-Object -First 1

if (-not $propGroup -or -not $propGroup.TargetFramework) {
    throw "Nao foi possivel identificar <TargetFramework> no LightRec.csproj."
}

$targetFramework = $propGroup.TargetFramework.Trim()
$appVersion = if ($propGroup.Version) { $propGroup.Version.Trim() } else { "2.0.0" }
$isNet48 = ($targetFramework -ieq "net48")
$requireNet48 = if ($isNet48) { "1" } else { "0" }

Write-Host "[1/4] Projeto detectado: LightRec v$appVersion ($targetFramework)" -ForegroundColor Yellow

# 2. Limpeza da pasta dist e publicacao Release
Write-Host "[2/4] Limpando pasta dist e compilando em Release..." -ForegroundColor Yellow

if (Test-Path $distDir) {
    Remove-Item -Path $distDir -Recurse -Force
}
New-Item -ItemType Directory -Path $distDir | Out-Null

if ($isNet48) {
    & dotnet publish $csprojPath -c Release -o $distDir
} else {
    Write-Host "      Aviso: Target '$targetFramework' gera executavel self-contained maior que 'net48'." -ForegroundColor DarkYellow
    & dotnet publish $csprojPath -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o $distDir
}

if ($LASTEXITCODE -ne 0) {
    throw "Falha ao compilar o projeto com dotnet publish."
}

# Remove simbolos de debug (.pdb) da pasta de distribuicao
Get-ChildItem -Path $distDir -Filter "*.pdb" -Recurse -ErrorAction SilentlyContinue | Remove-Item -Force

# 3. Validacao e copia do ffmpeg.exe
Write-Host "[3/4] Verificando motor FFmpeg..." -ForegroundColor Yellow

if (-not (Test-Path $ffmpegSrc)) {
    $setupFfmpeg = Join-Path $rootDir "setup_ffmpeg.ps1"
    if (Test-Path $setupFfmpeg) {
        Write-Host "      ffmpeg.exe nao encontrado em tools\. Executando setup_ffmpeg.ps1..." -ForegroundColor Gray
        & powershell -NoProfile -ExecutionPolicy Bypass -File $setupFfmpeg
    }
}

if (-not (Test-Path $ffmpegSrc)) {
    throw "ffmpeg.exe nao encontrado em: $ffmpegSrc"
}

Copy-Item -Path $ffmpegSrc -Destination (Join-Path $distDir "ffmpeg.exe") -Force

# 4. Localizacao do Inno Setup Compiler (ISCC.exe) e geracao do instalador
Write-Host "[4/4] Gerando instalador com Inno Setup..." -ForegroundColor Yellow

$isccCandidates = @(
    (Get-Command "ISCC.exe" -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -ErrorAction SilentlyContinue),
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles}\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) }

$isccPath = $isccCandidates | Select-Object -First 1

if (-not $isccPath) {
    Write-Host ""
    Write-Host "Inno Setup 6 (ISCC.exe) nao esta instalado nesta maquina." -ForegroundColor Red
    Write-Host "Instale executando no terminal:" -ForegroundColor White
    Write-Host "  winget install --id JRSoftware.InnoSetup -e" -ForegroundColor Green
    Write-Host "Depois rode este script novamente." -ForegroundColor White
    exit 1
}

& $isccPath "/DMyAppVersion=$appVersion" "/DRequireNet48=$requireNet48" $issPath

if ($LASTEXITCODE -ne 0) {
    throw "Erro ao compilar o instalador no Inno Setup."
}

$installerFile = Join-Path $setupOut "LightRec_Setup_v$appVersion.exe"
if (Test-Path $installerFile) {
    $sizeMB = [Math]::Round((Get-Item $installerFile).Length / 1MB, 2)
    Write-Host ""
    Write-Host "====================================================" -ForegroundColor Green
    Write-Host "  Instalador gerado com sucesso!" -ForegroundColor Green
    Write-Host "  Arquivo: $installerFile" -ForegroundColor White
    Write-Host "  Tamanho: $sizeMB MB" -ForegroundColor White
    Write-Host "====================================================" -ForegroundColor Green
    Write-Host "  Deploy silencioso (TI):" -ForegroundColor Gray
    Write-Host "  LightRec_Setup_v$appVersion.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART" -ForegroundColor Gray
}