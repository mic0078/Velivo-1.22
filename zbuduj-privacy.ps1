# 🛡 Velivo Privacy - całkowicie osobna aplikacja: własny program i instalator, poza pakietem, Centrum i budową całości.
# Użycie: PowerShell w folderze repozytorium ->  .\zbuduj-privacy.ps1
# Wynik: build\privacy-instalator\Velivo-Privacy-Setup-1.24.exe + kopia w ...\Velivo-wydania\Privacy (osobny folder, nie 1.24 / 1.24-NET).
$ErrorActionPreference = 'Stop'
trap { Write-Host "Blad: $_" -ForegroundColor Red; Read-Host 'Nacisnij Enter, aby zamknac'; exit 1 }
$repo = $PSScriptRoot
Set-Location $repo
Write-Host "1/3 Kompilacja Velivo Privacy..." -ForegroundColor Cyan
Remove-Item -Recurse -Force build\privacy -ErrorAction SilentlyContinue
dotnet publish velivo-privacy\VelivoPrivacy.csproj -c Release -r win-x64 --self-contained true -o build\privacy
if ($LASTEXITCODE -ne 0) { Write-Host "Kompilacja Velivo Privacy nie powiodla sie." -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
Write-Host "2/3 Instalator..." -ForegroundColor Cyan
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { Write-Host "Brak Inno Setup: winget install JRSoftware.InnoSetup" -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
$outDir = Join-Path $repo 'build\privacy-instalator'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
for ($i = 1; $i -le 6; $i++) { & $iscc "/O$outDir" velivo-privacy\installer-privacy.iss; if ($LASTEXITCODE -eq 0) { break }; if ($i -lt 6) { Write-Host "Antywirus sprawdza plik - ponawiam ($i/6)..." -ForegroundColor Yellow; Start-Sleep ($i * 3) } }
if ($LASTEXITCODE -ne 0) { Write-Host "Budowa instalatora Velivo Privacy nie powiodla sie." -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
$plik = Join-Path $outDir 'Velivo-Privacy-Setup-1.24.exe'
Write-Host "3/3 Kopia do wydan (osobny folder Privacy)..." -ForegroundColor Cyan
$wyd = 'D:\! Wspólny folder Velivo-wymiana\Velivo-wydania'
if (Test-Path (Split-Path $wyd -Parent)) { $t = Join-Path $wyd 'Privacy'; New-Item -ItemType Directory -Force $t | Out-Null; Copy-Item $plik $t -Force; Write-Host "Wydania\Privacy: Velivo-Privacy-Setup-1.24.exe" -ForegroundColor Green }
Write-Host "Gotowe: $plik" -ForegroundColor Green
Start-Process $outDir
