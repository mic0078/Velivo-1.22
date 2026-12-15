# 🛡 Velivo Privacy - osobny program (dane osobno: %LOCALAPPDATA%\Velivo Privacy), w pakiecie i w wydaniach 1.24 / 1.24-NET (właściciel 2026-12-15).
# Użycie: PowerShell w folderze repozytorium ->  .\zbuduj-privacy.ps1
# Wynik: build\instalator\Velivo-Privacy-Setup-1.24.exe + kopia w ...\Velivo-wydania\1.24 i 1.24-NET (zbuduj-do-wydan.ps1).
$ErrorActionPreference = 'Stop'
trap { Write-Host "Blad: $_" -ForegroundColor Red; Read-Host 'Nacisnij Enter, aby zamknac'; exit 1 }
$repo = $PSScriptRoot
$wydOd = Get-Date   # 📤 do wydań idą tylko pliki z tej budowy
Set-Location $repo
Write-Host "1/3 Kompilacja Velivo Privacy..." -ForegroundColor Cyan
Remove-Item -Recurse -Force build\privacy -ErrorAction SilentlyContinue
dotnet publish velivo-privacy\VelivoPrivacy.csproj -c Release -r win-x64 --self-contained true -o build\privacy
if ($LASTEXITCODE -ne 0) { Write-Host "Kompilacja Velivo Privacy nie powiodla sie." -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
Write-Host "2/3 Instalator..." -ForegroundColor Cyan
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { Write-Host "Brak Inno Setup: winget install JRSoftware.InnoSetup" -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
$outDir = Join-Path $repo 'build\instalator'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
for ($i = 1; $i -le 6; $i++) { & $iscc "/O$outDir" velivo-privacy\installer-privacy.iss; if ($LASTEXITCODE -eq 0) { break }; if ($i -lt 6) { Write-Host "Antywirus sprawdza plik - ponawiam ($i/6)..." -ForegroundColor Yellow; Start-Sleep ($i * 3) } }
if ($LASTEXITCODE -ne 0) { Write-Host "Budowa instalatora Velivo Privacy nie powiodla sie." -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
$plik = Join-Path $outDir 'Velivo-Privacy-Setup-1.24.exe'
Write-Host "Gotowe: $plik" -ForegroundColor Green
Write-Host "3/3 Kopia do wydan (1.24 i 1.24-NET)..." -ForegroundColor Cyan
& (Join-Path $PSScriptRoot 'zbuduj-do-wydan.ps1') -Od $wydOd   # 📤 od razu w Velivo-wydania; poza budową pakietu - pakiet przebudowany z nową wersją
