# 📦 Velivo – pakiet: jeden instalator z wyborem programów (Pełny / Typowy / Własny).
# Użycie: PowerShell w folderze repozytorium ->  .\zbuduj-pakiet.ps1          (brakujące instalatory programów buduje sam)
#                                              .\zbuduj-pakiet.ps1 -Wszystko (wszystkie programy od nowa, potem pakiet)
param([switch]$Wszystko, [switch]$WspolnyNet)   # -WspolnyNet: pakiet 1.24 - programy na wspolnym .NET 10 (male); bez niego 1.24-NET (wbudowany .NET)
$wer = if ($WspolnyNet) { '1.24' } else { '1.24-NET' }
$ErrorActionPreference = 'Stop'
$wydOd = Get-Date   # 📤 początek budowy - do wydań idą tylko pliki z niej (zbuduj-do-wydan.ps1)
$VelivoWPakiecie = $true   # 📦 programy budowane przez pakiet nie przebudowują pakietu same (zbuduj-do-wydan.ps1 widzi tę zmienną) - znika z końcem tego skryptu
$repo = $PSScriptRoot
Set-Location $repo
$out = Join-Path $repo 'build\instalator'
function Jest($n, $v = $wer) { return Test-Path (Join-Path $out "$n-Setup-$v.exe") }
$velivo = @('Velivo', 'Velivo-Odtwarzacz', 'Velivo-Przegladarka', 'Velivo-Klawiatura', 'Velivo-Serwer', 'Velivo-Komunikator')
if ($Wszystko -or ($velivo | Where-Object { -not (Jest $_) })) {
    Write-Host "Programy Velivo (Velivo, Odtwarzacz, Przegladarka, Klawiatura, Serwer, Komunikator)..." -ForegroundColor Cyan
    & (Join-Path $repo 'zbuduj.ps1') -WspolnyNet:$WspolnyNet
    if ($LASTEXITCODE -ne 0) { Write-Host "Budowa programow Velivo nie powiodla sie - pakiet nie powstal." -ForegroundColor Red; exit 1 }
}
if ($Wszystko -or -not (Jest 'Velivo-AudioBalance-for-Windows')) {
    Write-Host "Buduje Audio Balance..." -ForegroundColor Cyan
    $start = Get-Date
    & (Join-Path $repo 'zbuduj-audiobalance.ps1') -WspolnyNet:$WspolnyNet
    if (-not (Jest 'Velivo-AudioBalance-for-Windows')) { Write-Host "Brak instalatora Audio Balance - pakiet nie powstal." -ForegroundColor Red; exit 1 }
    if ((Get-Item (Join-Path $out "Velivo-AudioBalance-for-Windows-Setup-$wer.exe")).LastWriteTime -lt $start) { Write-Host "Audio Balance: instalator sie nie przebudowal (zostal stary plik) - komunikat budowy powyzej; pakiet nie powstal." -ForegroundColor Red; exit 1 }   # stary plik nie moze trafic do pakietu po cichu
}
foreach ($p in @(@('Velivo-Monitor', 'zbuduj-monitor.ps1'), @('Velivo-Kursory', 'zbuduj-kursory.ps1'), @('Velivo-Centrum', 'zbuduj-centrum.ps1'), @('Velivo-Procesor', 'zbuduj-procesor.ps1'), @('Velivo-Firewall', 'zbuduj-firewall.ps1'), @('Velivo-Privacy', 'zbuduj-privacy.ps1'), @('Velivo-Kopia', 'zbuduj-kopia.ps1'), @('Velivo-Schowek', 'zbuduj-schowek.ps1'), @('Velivo-EchoSync', 'zbuduj-echosync.ps1'))) {   # .NET Framework z Windows - wersja 1.24 w obu pakietach (Monitor, Kursory, Centrum, Procesor, Firewall, Kopia, Schowek, Echo Sync)
    if ($Wszystko -or -not (Jest $p[0] '1.24')) {
        Write-Host ("Buduje " + $p[0] + "...") -ForegroundColor Cyan
        $start = Get-Date
        & (Join-Path $repo $p[1])
        if (-not (Jest $p[0] '1.24')) { Write-Host ("Brak " + $p[0] + "-Setup-1.24.exe - pakiet nie powstal.") -ForegroundColor Red; exit 1 }
        if ((Get-Item (Join-Path $out ($p[0] + '-Setup-1.24.exe'))).LastWriteTime -lt $start) { Write-Host ($p[0] + ": instalator sie nie przebudowal (zostal stary plik) - komunikat budowy powyzej; pakiet nie powstal.") -ForegroundColor Red; exit 1 }   # stary plik nie moze trafic do pakietu po cichu
    }
}
# 🎞 FFmpeg do pakietu (raz): ten sam plik co pobierany przez Velivo, sprawdzony sumą SHA-256 z listy wydawcy
$ffDir = Join-Path $repo 'build\dodatki'; $ff = Join-Path $ffDir 'ffmpeg.exe'
if (-not (Test-Path $ff)) {
    Write-Host "Pobieram FFmpeg (kodery i dekodery, ok. 140 MB)..." -ForegroundColor Cyan
    New-Item -ItemType Directory -Force -Path $ffDir | Out-Null
    $zip = Join-Path $ffDir 'ffmpeg.zip'
    Invoke-WebRequest 'https://github.com/yt-dlp/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl.zip' -OutFile $zip -UseBasicParsing
    $sumF = Join-Path $ffDir 'checksums.sha256'
    Invoke-WebRequest 'https://github.com/yt-dlp/FFmpeg-Builds/releases/download/latest/checksums.sha256' -OutFile $sumF -UseBasicParsing   # do pliku: Windows PowerShell 5.1 daje .Content jako bajty (porównanie zawsze „nie zgadza się”)
    $line = Get-Content $sumF | Where-Object { $_ -match '[\s\*]ffmpeg-master-latest-win64-gpl\.zip\s*$' } | Select-Object -First 1
    Remove-Item $sumF -Force
    $want = if ($line) { ($line.Trim() -split '\s+')[0] } else { $null }
    $have = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower()
    if (-not $want -or $have -ne $want.ToLower()) { Remove-Item $zip -Force; Write-Host ("FFmpeg: suma kontrolna sie nie zgadza (oczekiwana: " + $want + ", pobrany plik: " + $have + ") - pakiet nie powstal. Uruchom ponownie (wydawca mogl wlasnie podmienic plik).") -ForegroundColor Red; exit 1 }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $a = [System.IO.Compression.ZipFile]::OpenRead($zip)
    try { $e = $a.Entries | Where-Object { $_.FullName -like '*/bin/ffmpeg.exe' } | Select-Object -First 1; [System.IO.Compression.ZipFileExtensions]::ExtractToFile($e, $ff, $true) } finally { $a.Dispose() }
    Remove-Item $zip -Force
}
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { Write-Host "Brak Inno Setup: winget install JRSoftware.InnoSetup" -ForegroundColor Red; exit 1 }
Write-Host "Pakiet..." -ForegroundColor Cyan
for ($i = 1; $i -le 6; $i++) { & $iscc "/DAppVer=$wer" "/O$out" pakiet\installer-pakiet.iss; if ($LASTEXITCODE -eq 0) { break }; if ($i -lt 6) { Write-Host "Antywirus sprawdza plik - ponawiam ($i/6)..." -ForegroundColor Yellow; Start-Sleep (5 * $i) } }
if ($LASTEXITCODE -ne 0) { Write-Host "Budowa pakietu nie powiodla sie." -ForegroundColor Red; exit 1 }
Write-Host "Gotowe: build\instalator\Velivo-Pakiet-Setup-$wer.exe (Pelny / Typowy / Wlasny)" -ForegroundColor Green
& (Join-Path $PSScriptRoot 'zbuduj-do-wydan.ps1') -Od $wydOd   # 📤 od razu w Velivo-wydania (1.24 / 1.24-NET)
Start-Process $out
