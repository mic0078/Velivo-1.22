# Velivo Privacy - budowa osobno (własny program, własny instalator).
# Użycie: PowerShell w folderze repozytorium ->  .\zbuduj-privacy.ps1
param([switch]$Instaluj)   # -Instaluj: od razu instalacja po cichu
$ErrorActionPreference = 'Stop'
trap { Write-Host "Blad: $_" -ForegroundColor Red; Read-Host 'Nacisnij Enter, aby zamknac'; exit 1 }
$repo = $PSScriptRoot
Set-Location $repo
Write-Host "1/3 Najnowsze zmiany (git pull)..." -ForegroundColor Cyan
$galaz = (git rev-parse --abbrev-ref HEAD).Trim()
git pull origin $galaz
Write-Host "2/3 Kompilacja Velivo Privacy..." -ForegroundColor Cyan
Remove-Item -Recurse -Force build\privacy -ErrorAction SilentlyContinue
dotnet publish velivo-privacy\VelivoPrivacy.csproj -c Release -r win-x64 --self-contained true -o build\privacy
if ($LASTEXITCODE -ne 0) { Write-Host "Kompilacja Velivo Privacy nie powiodla sie." -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
Write-Host "3/3 Instalator..." -ForegroundColor Cyan
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { Write-Host "Brak Inno Setup: winget install JRSoftware.InnoSetup" -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
$outDir = Join-Path $repo 'build\instalator'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
for ($i = 1; $i -le 6; $i++) { & $iscc "/O$outDir" velivo-privacy\installer-privacy.iss; if ($LASTEXITCODE -eq 0) { break }; if ($i -lt 6) { Write-Host "Antywirus sprawdza plik - ponawiam ($i/6)..." -ForegroundColor Yellow; Start-Sleep ($i * 3) } }
if ($LASTEXITCODE -ne 0) { Write-Host "Budowa instalatora Velivo Privacy nie powiodla sie." -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
Write-Host "Gotowe: build\instalator\Velivo-Privacy-Setup-1.24.exe" -ForegroundColor Green
if ($Instaluj) { Write-Host "Instaluje Velivo Privacy..." -ForegroundColor Cyan; (Start-Process (Join-Path $outDir 'Velivo-Privacy-Setup-1.24.exe') '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -PassThru).WaitForExit(); Write-Host "Zainstalowane." -ForegroundColor Green } else { Start-Process $outDir }
