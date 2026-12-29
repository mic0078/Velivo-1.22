# Pakiet MSIX do Microsoft Store: .\zbuduj-sklep.ps1 -Program EchoSync   (albo AudioBalance, Schowek, GlucoseMonitor)
# Same opisy i obrazy (bez budowy): .\zbuduj-sklep.ps1 -Program Schowek -Materialy
# Wynik: build\sklep\<Program>\Velivo-<Program>-<wersja>.msix - ten plik wysyłasz w Partner Center (sklep sam go podpisuje).
# Tożsamość pakietu (Partner Center → Product management → Product identity) w sklep\<Program>\tozsamosc.txt:
#   Name=...            (Package/Identity/Name)
#   Publisher=CN=...    (Package/Identity/Publisher)
#   PublisherName=...   (Package/Properties/PublisherDisplayName)
param([Parameter(Mandatory = $true)][ValidateSet('EchoSync', 'AudioBalance', 'Schowek', 'GlucoseMonitor', 'Procesor', 'Browser', 'Firewall', 'MediaPlayer', 'Messenger', 'Monitor', 'Privacy', 'SaveVault', 'GamingMachine', 'Orbit')][string]$Program, [string]$Wydania = 'D:\! Wspólny folder Velivo-wymiana\Velivo-wydania', [switch]$Wyslij, [switch]$Materialy)   # -Wyslij: od razu do sklepu (Microsoft Store CLI), w tozsamosc.txt także ProduktId=   # kopia pakietu w Wydania\Sklep\<Program>
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

# opisy i obrazy do Store listings -> Velivo-wydania\Sklep\<Program> (przy -Materialy same one, bez budowy paczki)
function Materialy {
    if (-not $Wydania -or -not (Test-Path (Split-Path $Wydania -Qualifier))) { Write-Host "Brak dysku folderu wydań ($Wydania) – materiały nie skopiowane." -ForegroundColor Yellow; return }
    $dst = Join-Path $Wydania "Sklep\$Program"; New-Item -ItemType Directory $dst -Force | Out-Null
    Get-ChildItem "sklep\$Program\*" -Include *.md, do-wklejenia.txt, polityka-prywatnosci.txt | ForEach-Object { Copy-Item $_.FullName $dst -Force; (Get-Item (Join-Path $dst $_.Name)).LastWriteTime = Get-Date }
    if (Test-Path "sklep\$Program\obrazy-sklep") {   # logo, grafiki i zrzuty ekranu – zawartość do obrazy-sklep (Copy-Item samego folderu przy istniejącym celu zagnieżdża go: obrazy-sklep\obrazy-sklep)
        Get-ChildItem "sklep\$Program\obrazy-sklep" -Recurse -File | ForEach-Object { $cel = Join-Path "$dst\obrazy-sklep" $_.FullName.Substring((Resolve-Path "sklep\$Program\obrazy-sklep").Path.Length).TrimStart('\'); New-Item -ItemType Directory (Split-Path $cel) -Force | Out-Null; Copy-Item $_.FullName $cel -Force; (Get-Item $cel).LastWriteTime = Get-Date }   # data kopiowania - w folderze widać, że to świeże pliki
        if (Test-Path "$dst\obrazy-sklep\obrazy-sklep") { Remove-Item "$dst\obrazy-sklep\obrazy-sklep" -Recurse -Force }   # sprzątanie po dawnym zagnieżdżeniu
    }
    Write-Host "Opisy i obrazy: $dst" -ForegroundColor Green
    WersjaDoSklepu
}

# 📦 „Velivo wersje do sklepu\<Program>” (właściciel 2026-12-16: „zawsze jak powiem wersja do sklepu – tu aktualne”): po każdej budowie dla sklepu
#    ostatnia paczka .msix (starsze usunięte – tylko aktualna), instalator .exe programu z 1.24, opisy i obrazy
function WersjaDoSklepu {
    if ($Program -in 'Browser', 'Firewall', 'Monitor', 'Privacy') { return }   # same materiały wstępne (test) - to jeszcze nie wersja do sklepu
    $arch = Join-Path (Split-Path $Wydania -Parent) "Velivo wersje do sklepu\$Program"; New-Item -ItemType Directory "$arch\obrazy-sklep" -Force | Out-Null
    $src = Join-Path $Wydania "Sklep\$Program"
    $m = Get-ChildItem "$src\*.msix" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | Select-Object -Last 1
    if ($m) { Get-ChildItem "$arch\*.msix" -ErrorAction SilentlyContinue | Where-Object Name -ne $m.Name | Remove-Item -Force; Copy-Item $m.FullName $arch -Force }
    else { Write-Host "Brak paczki .msix w $src – zbuduj ją: .\zbuduj-sklep.ps1 -Program $Program" -ForegroundColor Yellow }
    $exe = Get-ChildItem (Join-Path $Wydania "1.24\Velivo-$(if ($Program -eq 'Messenger') { 'Komunikator' } elseif ($Program -eq 'MediaPlayer') { 'Odtwarzacz' } else { $Program })*Setup*.exe") -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | Select-Object -Last 1
    if ($Program -eq 'AudioBalance') {   # 🎚 w sklepie Store Edition (bez silnika) - obok niej osobny instalator Velivo Sonic (porządek: wszystko do sklepu w jednym folderze)
        $son = Join-Path $Wydania 'Velivo Sonic'
        Get-ChildItem (Join-Path $arch 'Velivo-AudioBalance*Setup*.exe') -ErrorAction SilentlyContinue | Remove-Item -Force
        foreach ($n in 'Velivo-AudioBalance-Store-Edition-Setup-1.24.exe', 'Velivo-Sonic-Setup-1.24.exe') { $p = Join-Path $son $n; if (Test-Path $p) { Copy-Item $p $arch -Force } else { Write-Host "Brak $n w $son – zbuduj: .\zbuduj-sonic.ps1" -ForegroundColor Yellow } }
    }
    elseif ($exe) { Copy-Item $exe.FullName $arch -Force } else { Write-Host "Brak instalatora Velivo-$Program-Setup w $Wydania\1.24 – zbuduj program, potem powtórz." -ForegroundColor Yellow }
    Get-ChildItem "sklep\$Program\*" -Include *.md, do-wklejenia.txt, polityka-prywatnosci.txt | ForEach-Object { Copy-Item $_.FullName $arch -Force }
    if (Test-Path "sklep\$Program\obrazy-sklep") { Get-ChildItem "sklep\$Program\obrazy-sklep" -Recurse -File | ForEach-Object { $c = Join-Path "$arch\obrazy-sklep" $_.FullName.Substring((Resolve-Path "sklep\$Program\obrazy-sklep").Path.Length).TrimStart('\'); New-Item -ItemType Directory (Split-Path $c) -Force | Out-Null; Copy-Item $_.FullName $c -Force } }
    Write-Host "Wersja do sklepu (aktualna): $arch" -ForegroundColor Green
    # sprawdzenie, co naprawdę leży w obu folderach - brak czegokolwiek ma być widać od razu, nie dopiero w Eksploratorze
    $brak = @(); $wzor = @(Get-ChildItem "sklep\$Program\*" -Include *.md, do-wklejenia.txt, polityka-prywatnosci.txt | ForEach-Object Name)
    if (Test-Path "sklep\$Program\obrazy-sklep") { $kr = (Resolve-Path "sklep\$Program").Path.Length; $wzor += @(Get-ChildItem "sklep\$Program\obrazy-sklep" -Recurse -File | ForEach-Object { $_.FullName.Substring($kr).TrimStart('\') }) }
    foreach ($f in $src, $arch) {
        foreach ($n in $wzor) { if (-not (Test-Path -LiteralPath (Join-Path $f $n))) { $brak += Join-Path $f $n } }
        if (-not (Test-Path "$f\*.msix")) { $brak += "$f\Velivo-$Program-....msix (paczka)" }
    }
    if ($Program -ne 'AudioBalance' -and -not $exe) { $brak += "$arch\Velivo-$Program-Setup-1.24.exe (instalator)" }
    if ($brak.Count -gt 0) { Write-Host "BRAKUJE:" -ForegroundColor Red; $brak | ForEach-Object { Write-Host "  $_" -ForegroundColor Red } }
    else { Write-Host "Komplet w obu folderach: paczka .msix i $($wzor.Count) plikow (opis, polityka, obrazy, zrzuty)" -ForegroundColor Green }
}
if ($Materialy) { Materialy; return }
$opisyGotowe = $false; trap { if (-not $opisyGotowe) { $script:opisyGotowe = $true; Materialy }; break }   # budowa paczki się nie udała: opisy i obrazy i tak trafiają do folderów, a brak paczki widać na liście
if ($Program -in 'Browser', 'Firewall', 'Monitor', 'Privacy') { throw "$Program ma na razie tylko materiały wstępne (test) – pakiet jeszcze nie jest przygotowany. Użyj -Materialy." }

$plik = "sklep\$Program\tozsamosc.txt"
if (-not (Test-Path $plik)) { throw "Brak $plik – wpisz trzy wartości z Partner Center (Product identity): Name=, Publisher=, PublisherName=" }
$t = @{}; Get-Content $plik -Encoding UTF8 | Where-Object { $_ -match '^\s*(\w+)\s*=\s*(.+?)\s*$' } | ForEach-Object { $t[$Matches[1]] = $Matches[2] }
foreach ($k in 'Name', 'Publisher', 'PublisherName') { if (-not $t[$k] -or $t[$k] -like 'TU_*') { throw "W $plik brakuje prawdziwej wartości $k= (przepisz ją z Partner Center → Product identity)" } }
if ($t['Name'] -notmatch '^[-.A-Za-z0-9]+$') { throw "Name=$($t['Name']) – to nie jest nazwa z Partner Center (tylko litery, cyfry, kropka i minus)" }
if ($t['Publisher'] -notlike 'CN=*') { throw "Publisher=$($t['Publisher']) – wartość z Partner Center zaczyna się od CN=" }

# wersja pakietu: 1.24.N.0 - N rośnie co 2 godziny (sklep wymaga wyższej wersji przy każdym zgłoszeniu; ostatnia liczba musi być 0)
$wersja = '1.24.{0}.0' -f [int][math]::Floor(((Get-Date) - [datetime]'2026-01-01').TotalHours / 2)

$cel = "build\sklep\$Program"; $pliki = "$cel\pliki"
if (Test-Path $pliki) { Remove-Item $pliki -Recurse -Force }
Write-Host "1/3 Budowa $Program..." -ForegroundColor Cyan
if ($Program -eq 'EchoSync') { dotnet build velivo-echosync\VelivoEchoSync.csproj -c Release -o $pliki }
elseif ($Program -eq 'GlucoseMonitor') { dotnet build velivo-glukoza\VelivoGlukoza.csproj -c Release -o $pliki }   # .NET Framework 4.8
elseif ($Program -eq 'Procesor') { dotnet build velivo-procesor\VelivoProcesor.csproj -c Release -o $pliki }   # .NET Framework 4.8
elseif ($Program -eq 'Schowek') { dotnet build velivo-schowek\VelivoSchowek.csproj -c Release -o $pliki }   # .NET Framework 4.8, jak Echo Sync   # .NET Framework 4.8 jest w każdym Windows 10/11
elseif ($Program -eq 'SaveVault') { dotnet build velivo-savevault\VelivoSaveVault.csproj -c Release -o $pliki }   # .NET Framework 4.8
elseif ($Program -eq 'GamingMachine') { dotnet build velivo-gamingmachine\VelivoGamingMachine.csproj -c Release -o $pliki }   # .NET Framework 4.8
elseif ($Program -eq 'Orbit') { dotnet build velivo-orbit\VelivoOrbit.csproj -c Release -o $pliki }   # .NET Framework 4.8
elseif ($Program -eq 'MediaPlayer') { dotnet publish src\Velivo.csproj -c Release -r win-x64 --self-contained true -o $pliki -p:Wariant=Odtwarzacz -p:Podstawowa=false -p:Sklep=true }   # Velivo Odtwarzacz; Sklep = start z Windows zadaniem pakietu
elseif ($Program -eq 'Messenger') { dotnet publish komunikator-windows\VelivoKomunikator.csproj -c Release -r win-x64 --self-contained true -o $pliki }   # .NET 10 dołączony, jak Audio Balance
else { dotnet publish audio-balance-windows\VelivoAudioBalance.csproj -c Release -r win-x64 --self-contained true -o $pliki }   # .NET dołączony - sklep nie doinstaluje go sam
if ($LASTEXITCODE -ne 0) { throw "Budowa $Program nie powiodła się." }
if ($Program -eq 'Procesor') {   # ⚡ PawnIO (podpisany sterownik: moc AMD, temperatura procesora) – program instaluje go dopiero po „Tak” administratora; bez niego działa plan zasilania i karta NVIDIA
    $pw = Join-Path $PSScriptRoot 'build\dodatki\PawnIO'
    if (-not (Test-Path (Join-Path $pw 'PawnIO_setup.exe'))) { Write-Host "Brak PawnIO w build\dodatki – uruchom najpierw .\zbuduj-procesor.ps1 (pobiera go); pakiet powstanie bez sterowania moca AMD" -ForegroundColor Yellow }
    else { Copy-Item -Recurse -Force $pw (Join-Path $pliki 'PawnIO') }
}
if ($Program -eq 'MediaPlayer') {   # 🎬 VLC w pakiecie (instalator .exe pobiera go przy instalacji; sklep - musi być w środku): ta sama oficjalna paczka VideoLAN i ta sama suma co src\installer.iss
    Remove-Item "$pliki\*.pdb", "$pliki\DirectML.Debug.*" -Force -ErrorAction SilentlyContinue
    $nup = Join-Path $env:TEMP 'velivo-libvlc-3.0.24.nupkg'
    if (-not (Test-Path $nup) -or (Get-FileHash $nup -Algorithm SHA256).Hash -ne '3DA3F37EE2B2B10E5C788D830A3B513658C36521EA1B0F966ED86EB69F41EF3C') {
        Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/videolan.libvlc.windows/3.0.24/videolan.libvlc.windows.3.0.24.nupkg' -OutFile $nup -UseBasicParsing
        if ((Get-FileHash $nup -Algorithm SHA256).Hash -ne '3DA3F37EE2B2B10E5C788D830A3B513658C36521EA1B0F966ED86EB69F41EF3C') { Remove-Item $nup -Force; throw "Paczka VLC ma złą sumę SHA-256 – odrzucona." }
    }
    $tmp = Join-Path $env:TEMP 'velivo-libvlc-rozpakowanie'; if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }; New-Item -ItemType Directory $tmp | Out-Null
    tar -xf $nup -C $tmp --exclude build/x64/plugins/stream_out --exclude build/x64/plugins/access_output --exclude build/x64/plugins/mux --exclude build/x64/plugins/visualization --exclude build/x64/plugins/services_discovery --exclude build/x64/plugins/lua --exclude build/x64/plugins/video_splitter --exclude build/x64/plugins/keystore build/x64/libvlc.dll build/x64/libvlccore.dll build/x64/plugins
    if (-not (Test-Path "$tmp\build\x64\libvlc.dll")) { throw "Nie udało się rozpakować VLC." }
    Move-Item "$tmp\build\x64" "$pliki\vlc"; Remove-Item $tmp -Recurse -Force
}
# 🎚 Audio Balance ze sklepu bez silnika Velivo Sonic w paczce (bez praw administratora) - silnik osobnym instalatorem: .\zbuduj-sonic.ps1

Write-Host "2/3 Manifest i ikony (wersja $wersja)..." -ForegroundColor Cyan
Copy-Item "sklep\$Program\Assets" "$pliki\Assets" -Recurse -Force
$m = [IO.File]::ReadAllText("$PSScriptRoot\sklep\$Program\AppxManifest.xml")
$m = $m.Replace('{NAZWA}', [Security.SecurityElement]::Escape($t['Name'])).Replace('{WYDAWCA}', [Security.SecurityElement]::Escape($t['Publisher'])).Replace('{NAZWA_WYDAWCY}', [Security.SecurityElement]::Escape($t['PublisherName'])).Replace('{WERSJA}', $wersja)
[IO.File]::WriteAllText("$PSScriptRoot\$pliki\AppxManifest.xml", $m, (New-Object Text.UTF8Encoding $false))

Write-Host "3/3 Pakiet MSIX..." -ForegroundColor Cyan
$makeappx = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\makeappx.exe" -ErrorAction SilentlyContinue | Sort-Object FullName | Select-Object -Last 1
if (-not $makeappx) { throw "Brak makeappx.exe (Windows SDK). Zainstaluj: winget install Microsoft.WindowsSDK.10.0.26100" }
$msix = "$cel\Velivo-$Program-$wersja.msix"
& $makeappx.FullName pack /d $pliki /p $msix /o
if ($LASTEXITCODE -ne 0) { throw "makeappx nie spakował pakietu – komunikat powyżej." }
Write-Host "Gotowe: $msix" -ForegroundColor Green
if ($Wydania -and (Test-Path (Split-Path $Wydania -Qualifier))) {   # osobny folder każdej aplikacji do sklepu: pakiet + opis
    $dst = Join-Path $Wydania "Sklep\$Program"; New-Item -ItemType Directory $dst -Force | Out-Null
    Get-ChildItem "$dst\*.msix" -ErrorAction SilentlyContinue | Where-Object Name -ne (Split-Path $msix -Leaf) | Remove-Item -Force   # tylko najnowsza paczka
    Copy-Item $msix $dst -Force
    Write-Host "Kopia: $dst" -ForegroundColor Green
}
$opisyGotowe = $true; Materialy
if (-not $Wyslij) { Write-Host "Wyślij go w Partner Center: Twoja aplikacja → Submission → Packages (albo uruchom z -Wyslij)." -ForegroundColor Green; return }

# wysyłka: oficjalne Microsoft Store CLI (msstore); logowanie raz: msstore reconfigure (dane z Partner Center → Account settings → User management → Azure AD applications)
$id = $t['ProduktId']
if (-not $id -or $id -like 'TU_*') { throw "W $plik brakuje ProduktId= (Partner Center → Twoja aplikacja → Product identity → Store ID, np. 9N...)" }
if (-not (Get-Command msstore -ErrorAction SilentlyContinue)) { throw "Brak Microsoft Store CLI. Zainstaluj: winget install --id 9P53PC5S0PHJ --source msstore, potem raz: msstore reconfigure" }
Write-Host "4/4 Wysyłam do Microsoft Store (Store ID $id)..." -ForegroundColor Cyan
& msstore publish $msix --appId $id
if ($LASTEXITCODE -ne 0) { throw "Wysyłka do sklepu nie powiodła się – komunikat msstore powyżej (najczęściej: brak logowania – uruchom msstore reconfigure)." }
& msstore submission status $id
Write-Host "Wysłane do Microsoft Store. Sklep sprawdza pakiet (certyfikacja zwykle do 3 dni) – wynik przyjdzie e-mailem z Partner Center; stan: msstore submission status $id" -ForegroundColor Green
