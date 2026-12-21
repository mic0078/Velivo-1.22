# Velivo Audio Balance for Windows - budowa OSOBNO od Velivo (własny program, własny instalator).
# Użycie: PowerShell w folderze repozytorium ->  .\zbuduj-audiobalance.ps1
# Wymagane raz: winget install Git.Git Microsoft.DotNet.SDK.10 JRSoftware.InnoSetup
# Dźwięk Windows przez Audio Balance: silnik dźwięku Velivo (filtr APO) w instalatorze.
param([switch]$WspolnyNet)   # -WspolnyNet: wersja 1.24 bez wbudowanego .NET (wspolny .NET 10); bez niego 1.24-NET (wbudowany .NET)
$ErrorActionPreference = 'Stop'
$wydOd = Get-Date   # 📤 początek budowy - do wydań idą tylko pliki z niej (zbuduj-do-wydan.ps1)
$wer = if ($WspolnyNet) { '1.24' } else { '1.24-NET' }
trap { Write-Host "Blad: $_" -ForegroundColor Red; Read-Host 'Nacisnij Enter, aby zamknac'; exit 1 }
$repo = $PSScriptRoot
Set-Location $repo

Write-Host "1/4 Najnowsze zmiany (git pull)..." -ForegroundColor Cyan
$galaz = (git rev-parse --abbrev-ref HEAD).Trim()
git pull origin $galaz
Write-Host ("Budowana wersja: " + (git log --oneline -1)) -ForegroundColor Cyan

# działający Audio Balance ZOSTAJE włączony na czas budowy (muzyka gra dalej bez zmian) - budowa nie rusza zainstalowanego programu; zamyka go dopiero instalator.
# Wyjątek: program uruchomiony wprost z folderu budowy (build\audiobalance) - trzeba go zamknąć, bo folder jest budowany od nowa (dźwięk wraca wtedy do głośników).
$ab = Get-Process VelivoAudioBalance -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith((Join-Path $repo 'build\audiobalance'), [StringComparison]::OrdinalIgnoreCase) } | Select-Object -First 1
if ($ab) { try { Start-Process $ab.Path -ArgumentList '--aktualizacja' -Wait } catch {}; Stop-Process -Id $ab.Id -Force -ErrorAction SilentlyContinue; Write-Host "Audio Balance zamkniety, dzwiek wrocil do glosnikow (po instalacji wroci przez Audio Balance)" -ForegroundColor Yellow }

Write-Host "2/4 Kompilacja Velivo Audio Balance for Windows..." -ForegroundColor Cyan
Remove-Item -Recurse -Force build\audiobalance -ErrorAction SilentlyContinue
dotnet publish audio-balance-windows\VelivoAudioBalance.csproj -c Release -r win-x64 --self-contained $(if ($WspolnyNet) { 'false' } else { 'true' }) -o build\audiobalance
if ($LASTEXITCODE -ne 0) { Write-Host "Kompilacja Velivo Audio Balance for Windows nie powiodla sie." -ForegroundColor Red; Read-Host 'Enter'; exit 1 }

Write-Host "3/4 Filtr dzwieku Velivo..." -ForegroundColor Cyan
# 🎚 silnik dźwięku Velivo (filtr APO) w instalatorze Audio Balance
& (Join-Path $PSScriptRoot 'zbuduj-apo.ps1')   # zawsze świeży filtr (ta sama wersja co program)
if (-not (Test-Path (Join-Path $PSScriptRoot 'build\apo\VelivoApo.dll'))) { Write-Host "Brak filtra Velivo (zbuduj-apo.ps1 nie powiodl sie)." -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
Copy-Item (Join-Path $PSScriptRoot 'build\apo\VelivoApo.dll'), (Join-Path $PSScriptRoot 'build\apo\VelivoApoInstalator.exe') 'build\audiobalance' -Force
Write-Host "Filtr Velivo w instalatorze: tak" -ForegroundColor Green

Write-Host "4/4 Instalator..." -ForegroundColor Cyan
# otwarty instalator z poprzedniej próby trzyma plik - budowa nie może go nadpisać (to nie antywirus)
while (Get-Process -Name "Velivo-AudioBalance-for-Windows-Setup-$wer", "Velivo-AudioBalance-for-Windows-Setup-$wer.tmp" -ErrorAction SilentlyContinue) { Write-Host "Otwarte jest okno instalatora Velivo-AudioBalance-for-Windows-Setup-$wer z poprzedniej proby - zamknij je (Anuluj / Przerwij instalacje), potem nacisnij Enter." -ForegroundColor Yellow; Read-Host | Out-Null }
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { Write-Host "Brak Inno Setup: winget install JRSoftware.InnoSetup" -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
$outDir = Join-Path $repo 'build\instalator'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$old = Join-Path $outDir "Velivo-AudioBalance-for-Windows-Setup-$wer.exe"
for ($i = 0; $i -lt 10 -and (Test-Path $old); $i++) { try { Remove-Item $old -Force -ErrorAction Stop } catch { Start-Sleep 2 } }
for ($i = 1; $i -le 6; $i++) { & $iscc $(if ($WspolnyNet) { @("/DWspolnyNet", "/DAppVer=$wer") } else { "/DAppVer=$wer" }) "/O$outDir" audio-balance-windows\installer-audiobalance.iss; if ($LASTEXITCODE -eq 0) { break }; if ($i -lt 6) { Write-Host "Antywirus sprawdza plik - ponawiam ($i/6)..." -ForegroundColor Yellow; Start-Sleep ($i * 3) } }
if ($LASTEXITCODE -ne 0) { Write-Host "Budowa instalatora Velivo Audio Balance nie powiodla sie." -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
Write-Host "Gotowe: build\instalator\Velivo-AudioBalance-for-Windows-Setup-$wer.exe" -ForegroundColor Green
& (Join-Path $PSScriptRoot 'zbuduj-do-wydan.ps1') -Od $wydOd   # 📤 od razu w Velivo-wydania (1.24 / 1.24-NET)
Start-Process $outDir
