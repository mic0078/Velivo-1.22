# 🧰 Wszystko naraz: programy Windows i pakiet 1.24 (wspólny .NET), ta sama wersja z wbudowanym .NET (1.24-NET) oraz aplikacje Android; na końcu każda wersja w swoim folderze (build\wydanie\1.24, 1.24-NET, android) i kopia we wspólnym folderze Velivo Schowek.
# Użycie: PowerShell w folderze repozytorium ->  .\zbuduj-komplet.ps1            (Windows 1.24 + Android)
#                                              .\zbuduj-komplet.ps1 -BezAndroida
#                                              .\zbuduj-komplet.ps1 -BezNet   (bez wersji z wbudowanym .NET)
#                                              .\zbuduj-komplet.ps1 -Sklep    (także Velivo Sonic i wszystkie paczki do Microsoft Store)
param([switch]$BezAndroida, [switch]$BezNet, [switch]$Sklep, [string]$Wydania = 'D:\! Wspólny folder Velivo-wymiana\Velivo-wydania')   # -Wydania: gotowe wydania także tutaj (folder Velivo Schowek - od razu na drugim komputerze)
$ErrorActionPreference = 'Stop'
$repo = $PSScriptRoot
Set-Location $repo
$start = Get-Date   # do wydań trafia tylko to, co powstało w tej budowie (właściciel 2026-12-22: „wszystko ma mieć dzisiejszą datę”)
$galaz = (git rev-parse --abbrev-ref HEAD).Trim()
git pull origin $galaz
function Krok($opis, $blok) {
    Write-Host ""; Write-Host "=== $opis ===" -ForegroundColor Cyan
    & $blok
    if ($LASTEXITCODE -ne 0) { Write-Host "$opis - nie powiodlo sie. Reszta nie zostala zbudowana." -ForegroundColor Red; exit 1 }
}
# Android najpierw: pyta o hasło klucza - potem budowa idzie już sama do końca
if (-not $BezAndroida) { Krok "Aplikacje Android (przegladarka, odtwarzacz, klawiatura, komunikator, schowek, straznik)" { & (Join-Path $repo 'zbuduj-wszystko.ps1') -TylkoAndroid -Wszystko } }
Krok "Glucose Monitor (poza pakietem)" { & (Join-Path $repo 'zbuduj-glukoza.ps1') }
Krok "Asystent (poza pakietem)" { & (Join-Path $repo 'zbuduj-asystent.ps1') }
Krok "Save Vault (poza pakietem)" { & (Join-Path $repo 'zbuduj-savevault.ps1') }
Krok "Game Cache (poza pakietem)" { & (Join-Path $repo 'zbuduj-gamecache.ps1') }
Krok "Gaming Machine (poza pakietem)" { & (Join-Path $repo 'zbuduj-gamingmachine.ps1') }
Krok "Orbit (poza pakietem)" { & (Join-Path $repo 'zbuduj-orbit.ps1') }
# od 2026-12-01 podstawowa wersja to 1.24 (właściciel); 1.24-NET = ta sama z wbudowanym .NET (jak dawna 1.22)
Krok "Wersja 1.24 (wspolny .NET): programy i pakiet" { & (Join-Path $repo 'zbuduj-pakiet.ps1') -WspolnyNet -Wszystko }
if (-not $BezNet) { Krok "Wersja 1.24-NET (wbudowany .NET): programy i pakiet" { & (Join-Path $repo 'zbuduj-pakiet.ps1') -Wszystko } }
# 🔧 jeden plik naprawczy na każdy komputer - z instalatorów 1.24 zbudowanych przed chwilą
Krok "Napraw Velivo (jeden plik na kazdy komputer)" {
    $iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
    & $iscc "/O$(Join-Path $repo 'build\instalator')" (Join-Path $repo 'pakiet\installer-napraw.iss')
}
# 📁 każda wersja w swoim folderze: moduły na .NET z Windows (Monitor, Kursory, Centrum, Procesor, Firewall, Kopia, Schowek, Echo Sync) są te same w obu
$ins = Join-Path $repo 'build\instalator'; $wyd = Join-Path $repo 'build\wydanie'
Remove-Item -Recurse -Force $wyd -ErrorAction SilentlyContinue
Remove-Item (Join-Path $ins 'Velivo-TV-Setup-*.exe') -Force -ErrorAction SilentlyContinue   # Velivo TV wycofane - stare instalatory z dawnych budów nie trafiają do wydań
foreach ($v in @('1.24') + $(if (-not $BezNet) { @('1.24-NET') } else { @() })) {
    $d = Join-Path $wyd $v; New-Item -ItemType Directory -Force $d | Out-Null
    Get-ChildItem $ins -Filter "*-Setup-$v.exe" | Where-Object { $_.LastWriteTime -ge $start } | Copy-Item -Destination $d
    Get-ChildItem $ins -Filter 'Velivo-Napraw*-1.24.exe' | Where-Object { $_.LastWriteTime -ge $start } | Copy-Item -Destination $d   # 🔧 naprawa - w obu wydaniach
    if ($v -eq '1.24-NET') { Get-ChildItem $ins -Filter '*-Setup-1.24.exe' | Where-Object { $_.LastWriteTime -ge $start -and $_.Name -match '^Velivo-(Monitor|Kursory|Centrum|Procesor|Firewall|Kopia|SaveVault|GameCache|GamingMachine|Orbit|Schowek|EchoSync|GlucoseMonitor|Privacy|Asystent)-' } | Copy-Item -Destination $d }
}
if (-not $BezAndroida) { $da = Join-Path $wyd 'android'; New-Item -ItemType Directory -Force $da | Out-Null; Copy-Item (Join-Path $repo 'build\android\*.apk') $da -ErrorAction SilentlyContinue }   # aplikacje na telefon - osobny folder (jak we wspólnym folderze właściciela)
# 📤 kopia wydań do wspólnego folderu Velivo Schowek (gdy istnieje) - każda wersja w swoim podfolderze, stare pliki tej wersji zastąpione
if ($Wydania -and (Test-Path (Split-Path $Wydania -Parent))) {
    foreach ($d in Get-ChildItem $wyd -Directory) {   # nadpisanie w miejscu (bez kasowania folderu - Velivo Schowek nie rozsyła wtedy „usunięte” na drugi komputer); znika tylko to, czego nie ma w nowym wydaniu
        $t = Join-Path $Wydania $d.Name; New-Item -ItemType Directory -Force $t | Out-Null
        $nowe = Get-ChildItem $d.FullName -File; Copy-Item $nowe.FullName $t -Force
        Get-ChildItem $t -File | Where-Object { $nowe.Name -notcontains $_.Name } | Remove-Item -Force
    }
    Write-Host ("Skopiowano też do: " + $Wydania) -ForegroundColor Green
}
# 🛍 Velivo Sonic i paczki do Microsoft Store; błąd jednej nie zatrzymuje pozostałych - lista na końcu
$bledy = @()
if ($Sklep) {
    foreach ($z in @(,@('Velivo Sonic', 'zbuduj-sonic.ps1', @{})) + @('AudioBalance', 'EchoSync', 'GamingMachine', 'GlucoseMonitor', 'MediaPlayer', 'Messenger', 'Orbit', 'Procesor', 'Schowek' | ForEach-Object { ,@("Sklep: $_", 'zbuduj-sklep.ps1', @{ Program = $_ }) })) {
        Write-Host ""; Write-Host ("=== " + $z[0] + " ===") -ForegroundColor Cyan
        $p = $z[2]
        try { & (Join-Path $repo $z[1]) @p; if (-not $?) { throw "komunikat powyżej" } } catch { $bledy += ($z[0] + ': ' + $_.Exception.Message); Write-Host $_.Exception.Message -ForegroundColor Red }
    }
}
Write-Host ""; Write-Host "Gotowe - build\wydanie (każda wersja w swoim folderze):" -ForegroundColor Green
Get-ChildItem $wyd -Directory | ForEach-Object { Write-Host ("  " + $_.Name + ": " + (Get-ChildItem $_.FullName -File).Count + " plików") }
Write-Host ""
Write-Host "Gotowe - build\instalator:" -ForegroundColor Green
Get-ChildItem (Join-Path $repo 'build\instalator') -Filter *.exe | Sort-Object Name | ForEach-Object { Write-Host ("  " + $_.Name) }
if (-not $BezAndroida) { Write-Host "Gotowe - build\android:" -ForegroundColor Green; Get-ChildItem (Join-Path $repo 'build\android') -Filter *.apk | ForEach-Object { Write-Host ("  " + $_.Name) } }
# 📅 sprawdzenie dat: wszystko, co zbudowane, ma być z tej budowy
if ($Wydania -and (Test-Path $Wydania)) {
    $gdzie = @('1.24') + $(if (-not $BezNet) { '1.24-NET' }) + $(if (-not $BezAndroida) { 'android' }) + $(if ($Sklep) { 'Velivo Sonic', 'Sklep' }) | ForEach-Object { Join-Path $Wydania $_ } | Where-Object { Test-Path $_ }
    $wsz = @(Get-ChildItem $gdzie -Recurse -File | Where-Object { $_.Extension -in '.exe', '.apk', '.msix' })
    $stare = @($wsz | Where-Object { $_.LastWriteTime -lt $start })
    Write-Host ""
    if ($stare.Count -eq 0) { Write-Host ("Daty: wszystkie pliki ($($wsz.Count)) są z tej budowy.") -ForegroundColor Green }
    else { Write-Host "Starsze pliki (nie z tej budowy):" -ForegroundColor Yellow; $stare | ForEach-Object { Write-Host ("  " + $_.LastWriteTime.ToString('dd.MM.yyyy HH:mm') + "  " + $_.FullName) -ForegroundColor Yellow } }
}
if ($bledy.Count -gt 0) { Write-Host "NIE zbudowane:" -ForegroundColor Red; $bledy | ForEach-Object { Write-Host ("  " + $_) -ForegroundColor Red } }
Write-Host ("Czas budowy: " + [int]((Get-Date) - $start).TotalMinutes + " min") -ForegroundColor Green
