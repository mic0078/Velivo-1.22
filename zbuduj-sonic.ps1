# 🎚 Velivo Sonic - osobny instalator samego silnika dźwięku (dla Audio Balance z Microsoft Store, który nie może instalować składników systemu).
# Użycie: PowerShell w folderze repozytorium ->  .\zbuduj-sonic.ps1
# Wynik: build\Velivo Sonic\Velivo-Sonic-Setup-1.24.exe (na tym komputerze) i kopia w Velivo-wydania\Velivo Sonic (folder wspólny).
param([string]$Wydania = 'D:\! Wspólny folder Velivo-wymiana\Velivo-wydania')
$ErrorActionPreference = 'Stop'
trap { Write-Host "Blad: $_" -ForegroundColor Red; Read-Host 'Nacisnij Enter, aby zamknac'; exit 1 }
$repo = $PSScriptRoot
Set-Location $repo
& (Join-Path $repo 'zbuduj-apo.ps1')
if (-not (Test-Path (Join-Path $repo 'build\apo\VelivoApo.dll'))) { throw "Brak filtra Velivo Sonic (zbuduj-apo.ps1 nie powiodl sie)." }
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Brak Inno Setup 6 (ISCC.exe)." }
$out = Join-Path $repo 'build\Velivo Sonic'
New-Item -ItemType Directory -Force -Path $out | Out-Null
& $iscc "/O$out" (Join-Path $repo 'audio-apo\installer-sonic.iss')
if ($LASTEXITCODE -ne 0) { throw "Budowa instalatora Velivo Sonic nie powiodla sie." }
# obok: Audio Balance bez silnika w środku (jak w Microsoft Store) - do próby Velivo Sonic osobno; .NET wbudowany, jak paczka ze sklepu
$ab = Join-Path $repo 'build\audiobalance-bez-sonic'
Remove-Item -Recurse -Force $ab -ErrorAction SilentlyContinue
dotnet publish audio-balance-windows\VelivoAudioBalance.csproj -c Release -r win-x64 --self-contained true -o $ab
if ($LASTEXITCODE -ne 0) { throw "Budowa Audio Balance bez Velivo Sonic nie powiodla sie." }
& $iscc "/DBezSonic" "/DAppVer=1.24" "/DSrcDir=$ab" "/O$out" (Join-Path $repo 'audio-balance-windows\installer-audiobalance.iss')
if ($LASTEXITCODE -ne 0) { throw "Budowa instalatora Audio Balance bez Velivo Sonic nie powiodla sie." }
$pliki = @('Velivo-Sonic-Setup-1.24.exe', 'Velivo-AudioBalance-Store-Edition-Setup-1.24.exe') | ForEach-Object { Join-Path $out $_ }
Write-Host ("Gotowe (ten komputer): " + $out) -ForegroundColor Green
if (Test-Path (Split-Path $Wydania -Parent)) {
    $t = Join-Path $Wydania 'Velivo Sonic'; New-Item -ItemType Directory -Force -Path $t | Out-Null
    Copy-Item $pliki $t -Force
    Write-Host ("Skopiowano do: " + $t) -ForegroundColor Green
}
