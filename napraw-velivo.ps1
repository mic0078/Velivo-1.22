# Napraw Velivo - jedno polecenie, bez klikania: zamyka to, co blokuje, buduje, instaluje po cichu (Centrum, Przegladarka, Klawiatura, Odtwarzacz; Serwer filmow, gdy jest zainstalowany) i sprzata resztki.
# Uzycie: PowerShell w folderze repozytorium ->  .\napraw-velivo.ps1      Dane i nauczone slowa zostaja.
$ErrorActionPreference = 'Stop'
trap { Write-Host "Blad: $_" -ForegroundColor Red; exit 1 }
Set-Location $PSScriptRoot
$od = Get-Date
$prog = @('Przegladarka', 'Klawiatura', 'Odtwarzacz')
if (Get-ChildItem "$env:LOCALAPPDATA\Programs" -Directory -Filter 'Velivo Serwer*' -ErrorAction SilentlyContinue) { $prog += 'Serwer' }
$kopia = Test-Path "$env:LOCALAPPDATA\Programs\Velivo Kopia"   # Velivo Kopia tylko, gdy jest zainstalowana (stara sama robila kopie co tydzien)
$VelivoWPakiecie = $true   # bez przebudowy calego Pakietu (231 MB) po kazdym programie - naprawa go nie potrzebuje
Write-Host "1/3 Zamykam programy, ktore blokuja..." -ForegroundColor Cyan
Get-Process VelivoKlawiatura, VelivoPrzegladarka -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Write-Host "2/3 Buduje (kilka minut)..." -ForegroundColor Cyan
& (Join-Path $PSScriptRoot 'zbuduj-centrum.ps1')
if ($kopia) { & (Join-Path $PSScriptRoot 'zbuduj-kopia.ps1') }
& (Join-Path $PSScriptRoot 'zbuduj.ps1') -Tylko $prog -WspolnyNet
$pliki = @('Centrum') + $(if ($kopia) { 'Kopia' }) + $prog | ForEach-Object { Join-Path $PSScriptRoot "build\instalator\Velivo-$_-Setup-1.24.exe" }
foreach ($p in $pliki) { if (-not (Test-Path $p) -or (Get-Item $p).LastWriteTime -lt $od) { throw "Nie powstal nowy instalator: $p - nic nie zostalo zainstalowane." } }
Write-Host "3/3 Instaluje po cichu i naprawiam..." -ForegroundColor Cyan
# przez Eksplorator: programy startuja jako zwykly uzytkownik takze wtedy, gdy to okno PowerShell jest administratorem (inaczej nie daloby sie ich potem zamknac)
$cmd = Join-Path $env:TEMP 'napraw-velivo.cmd'
$linie = @('@echo off', 'echo Instaluje programy Velivo - prosze czekac, okno zamknie sie samo...')
$linie += $pliki | ForEach-Object { 'start "" /wait "' + $_ + '" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART' }
$linie += 'start "" "%LOCALAPPDATA%\Programs\Velivo Centrum\VelivoCentrum.exe" --napraw'
Set-Content -Path $cmd -Value $linie -Encoding Default
Start-Process explorer.exe -ArgumentList "`"$cmd`""
Write-Host "Gotowe z tej strony. Za chwile otworzy sie okno Napraw Velivo - na koncu pokaze: Gotowe." -ForegroundColor Green
