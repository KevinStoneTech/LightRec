$ErrorActionPreference = "Stop"

$destDir = Join-Path $PSScriptRoot "tools"
$ffmpegExe = Join-Path $destDir "ffmpeg.exe"

if (Test-Path $ffmpegExe) {
    Write-Host "ffmpeg.exe ja existe em: $ffmpegExe" -ForegroundColor Green
    exit 0
}

New-Item -ItemType Directory -Force -Path $destDir | Out-Null

$zipUrl = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip"
$tempZip = Join-Path $env:TEMP "ffmpeg-release-essentials.zip"
$tempExtract = Join-Path $env:TEMP "ffmpeg_extract_$(Get-Random)"

Write-Host "Baixando FFmpeg Essentials..." -ForegroundColor Cyan
Invoke-WebRequest -Uri $zipUrl -OutFile $tempZip -UseBasicParsing

Write-Host "Extraindo apenas ffmpeg.exe..." -ForegroundColor Cyan
Expand-Archive -Path $tempZip -DestinationPath $tempExtract -Force

$found = Get-ChildItem -Path $tempExtract -Filter "ffmpeg.exe" -Recurse | Select-Object -First 1
if (-not $found) {
    throw "ffmpeg.exe nao foi encontrado no pacote baixado."
}

Copy-Item -Path $found.FullName -Destination $ffmpegExe -Force

Remove-Item -Path $tempZip -Force -ErrorAction SilentlyContinue
Remove-Item -Path $tempExtract -Recurse -Force -ErrorAction SilentlyContinue

Write-Host "Concluido! ffmpeg.exe pronto em: $ffmpegExe" -ForegroundColor Green