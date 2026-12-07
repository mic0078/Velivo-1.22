# 🧰 Wszystko naraz: programy Windows i pakiet 1.24 (wspólny .NET), ta sama wersja z wbudowanym .NET (1.24-NET) oraz aplikacje Android; na końcu każda wersja w swoim folderze (build\wydanie\1.24, 1.24-NET, android) i kopia we wspólnym folderze Velivo Schowek.
# Użycie: PowerShell w folderze repozytorium ->  .\zbuduj-komplet.ps1            (Windows 1.24 + Android)
#                                              .\zbuduj-komplet.ps1 -BezAndroida
#                                              .\zbuduj-komplet.ps1 -BezNet   (bez wersji z wbudowanym .NET)
param([switch]$BezAndroida, [switch]$BezNet, [string]$Wydania = 'D:\! Wspólny folder Velivo-wymiana\Velivo-wydania')   # -Wydania: gotowe wydania także tutaj (folder Velivo Schowek - od razu na drugim komputerze)
$ErrorActionPreference = 'Stop'
$repo = $PSScriptRoot
Set-Location $repo
$galaz = (git rev-parse --abbrev-ref HEAD).Trim()
git pull origin $galaz
function Krok($opis, $blok) {
    Write-Host ""; Write-Host "=== $opis ===" -ForegroundColor Cyan
    & $blok
    if ($LASTEXITCODE -ne 0) { Write-Host "$opis - nie powiodlo sie. Reszta nie zostala zbudowana." -ForegroundColor Red; exit 1 }
}
# od 2026-12-01 podstawowa wersja to 1.24 (właściciel); 1.24-NET = ta sama z wbudowanym .NET (jak dawna 1.22)
Krok "Wersja 1.24 (wspolny .NET): programy i pakiet" { & (Join-Path $repo 'zbuduj-pakiet.ps1') -WspolnyNet -Wszystko }
if (-not $BezNet) { Krok "Wersja 1.24-NET (wbudowany .NET): programy i pakiet" { & (Join-Path $repo 'zbuduj-pakiet.ps1') -Wszystko } }
if (-not $BezAndroida) { Krok "Aplikacje Android (przegladarka, odtwarzacz, klawiatura, komunikator)" { & (Join-Path $repo 'zbuduj-wszystko.ps1') -TylkoAndroid -Wszystko } }
# 📁 każda wersja w swoim folderze: moduły na .NET z Windows (Monitor, Kursory, Centrum, Procesor, Firewall, Kopia, Schowek, Echo Sync) są te same w obu
$ins = Join-Path $repo 'build\instalator'; $wyd = Join-Path $repo 'build\wydanie'
Remove-Item -Recurse -Force $wyd -ErrorAction SilentlyContinue
Remove-Item (Join-Path $ins 'Velivo-TV-Setup-*.exe'), (Join-Path $ins 'Velivo-Privacy-Setup-*.exe') -Force -ErrorAction SilentlyContinue   # Velivo TV wycofane, Velivo Privacy - osobna aplikacja (zbuduj-privacy.ps1, build\privacy-instalator): stare instalatory z dawnych budów nie trafiają do wydań 1.24
foreach ($v in @('1.24') + $(if (-not $BezNet) { @('1.24-NET') } else { @() })) {
    $d = Join-Path $wyd $v; New-Item -ItemType Directory -Force $d | Out-Null
    Get-ChildItem $ins -Filter "*-Setup-$v.exe" | Copy-Item -Destination $d
    if ($v -eq '1.24-NET') { Get-ChildItem $ins -Filter '*-Setup-1.24.exe' | Where-Object { $_.Name -match '^Velivo-(Monitor|Kursory|Centrum|Procesor|Firewall|Kopia|Schowek|EchoSync)-' } | Copy-Item -Destination $d }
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
Write-Host ""; Write-Host "Gotowe - build\wydanie (każda wersja w swoim folderze):" -ForegroundColor Green
Get-ChildItem $wyd -Directory | ForEach-Object { Write-Host ("  " + $_.Name + ": " + (Get-ChildItem $_.FullName -File).Count + " plików") }
Write-Host ""
Write-Host "Gotowe - build\instalator:" -ForegroundColor Green
Get-ChildItem (Join-Path $repo 'build\instalator') -Filter *.exe | Sort-Object Name | ForEach-Object { Write-Host ("  " + $_.Name) }
if (-not $BezAndroida) { Write-Host "Gotowe - build\android:" -ForegroundColor Green; Get-ChildItem (Join-Path $repo 'build\android') -Filter *.apk | ForEach-Object { Write-Host ("  " + $_.Name) } }
