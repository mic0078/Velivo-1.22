# 📤 gotowe instalatory z tej budowy od razu we wspólnym folderze wydań (Velivo Schowek - od razu na drugim komputerze), każdy w swoim folderze:
#    *-1.24-NET.exe -> 1.24-NET, *-1.24.exe -> 1.24 (moduły na .NET z Windows - te same w obu, więc też 1.24-NET); APK kopiuje zbuduj-wszystko.ps1 (android).
#    Stare wersje (1.22, 1.23) znikają z wydań. Wołane na końcu każdego skryptu budowy (-Od: początek tej budowy - kopiowane tylko pliki z niej).
#    📦 Program zbudowany osobno trafia od razu do pakietu swojej wersji (pakiet przebudowany); w trakcie budowy pakietu ($VelivoWPakiecie) - bez powtórki.
param([datetime]$Od = [datetime]::MinValue, [string]$Wydania = 'D:\! Wspólny folder Velivo-wymiana\Velivo-wydania')
$ins = Join-Path $PSScriptRoot 'build\instalator'
$zWydaniami = Test-Path (Split-Path $Wydania -Parent)   # komputer bez wspólnego folderu - tylko pakiet
$pakiety = @{}
foreach ($f in Get-ChildItem $ins -Filter '*-Setup-1.24*.exe' -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -ge $Od }) {
    $cele = if ($f.Name -like '*-1.24-NET.exe') { @('1.24-NET') } elseif ($f.Name -match '^Velivo-(Monitor|Kursory|Centrum|Procesor|Firewall|Kopia|Schowek|EchoSync|GlucoseMonitor|Privacy)-') { @('1.24', '1.24-NET') } else { @('1.24') }
    foreach ($c in $cele) {
        if ($f.Name -notlike 'Velivo-Pakiet-*' -and $f.Name -notlike 'Velivo-GlucoseMonitor-*') { $pakiety[$c] = $true }   # Glucose Monitor - osobny program, poza pakietem (bez przebudowy pakietu)
        if (-not $zWydaniami) { continue }
        $t = Join-Path $Wydania $c; New-Item -ItemType Directory -Force $t | Out-Null
        try { Copy-Item $f.FullName $t -Force -ErrorAction Stop; Write-Host ("Wydania\" + $c + ": " + $f.Name) -ForegroundColor Green } catch { Write-Host ("Nie skopiowano do wydań (plik zajęty?): " + $f.Name + " - " + $_.Exception.Message) -ForegroundColor Yellow }
    }
}
if ($zWydaniami) { foreach ($v in '1.22', '1.23') { $s = Join-Path $Wydania $v; if (Test-Path $s) { Remove-Item -Recurse -Force $s -ErrorAction SilentlyContinue; Write-Host ("Usunięto stare wydanie: " + $s) -ForegroundColor DarkGray } } }
if (-not $VelivoWPakiecie) {
    foreach ($v in $pakiety.Keys) {
        Write-Host ("Pakiet " + $v + " z nową wersją programu...") -ForegroundColor Cyan
        & (Join-Path $PSScriptRoot 'zbuduj-pakiet.ps1') -WspolnyNet:($v -eq '1.24')
        if ($LASTEXITCODE -ne 0) { Write-Host ("Pakiet " + $v + " nie został przebudowany - komunikat powyżej.") -ForegroundColor Yellow }
    }
}
