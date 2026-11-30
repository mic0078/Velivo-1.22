# 🧪 PRÓBA (gałąź audio-apo): własny filtr dźwięku Velivo (APO) zamiast VB-CABLE - budowa filtra (C++) i instalatora próbnego.
# Użycie: PowerShell w folderze repozytorium ->  .\zbuduj-apo.ps1      Wynik: build\apo\VelivoApoInstalator.exe + VelivoApo.dll
$ErrorActionPreference = 'Stop'
trap { Write-Host "Blad: $_" -ForegroundColor Red; Read-Host 'Nacisnij Enter, aby zamknac'; exit 1 }
$repo = $PSScriptRoot
Set-Location $repo
$galaz = (git rev-parse --abbrev-ref HEAD).Trim()
git pull origin $galaz
$out = Join-Path $repo 'build\apo'
Remove-Item -Recurse -Force $out -ErrorAction SilentlyContinue; New-Item -ItemType Directory -Force -Path $out | Out-Null
Write-Host "1/2 Filtr dzwieku (C++)..." -ForegroundColor Cyan
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs = if (Test-Path $vswhere) { & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath } else { $null }
if (-not $vs) {
    Write-Host "Brak narzedzi Microsoft do C++ (darmowe). Zainstaluj raz (PowerShell, potem uruchom ten skrypt jeszcze raz):" -ForegroundColor Yellow
    Write-Host '  winget install Microsoft.VisualStudio.2022.BuildTools --override "--quiet --wait --add Microsoft.VisualStudio.Workload.VCTools --includeRecommended"' -ForegroundColor Yellow
    Read-Host 'Enter'; exit 1
}
$vcvars = Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
$src = Join-Path $repo 'audio-apo\Filtr'
cmd /c "call `"$vcvars`" >nul && cd /d `"$src`" && cl /nologo /O2 /EHsc /LD /MT /W3 /DUNICODE /D_UNICODE VelivoApo.cpp /link /DEF:VelivoApo.def ole32.lib advapi32.lib /OUT:`"$out\VelivoApo.dll`""
if ($LASTEXITCODE -ne 0) { Write-Host "Kompilacja filtra nie powiodla sie - wklej Claude'owi bledy powyzej." -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
Remove-Item (Join-Path $src '*.obj'), (Join-Path $out '*.exp'), (Join-Path $out '*.lib') -ErrorAction SilentlyContinue
Write-Host "2/2 Instalator proby..." -ForegroundColor Cyan
dotnet build audio-apo\Instalator\VelivoApoInstalator.csproj -c Release -o $out
if ($LASTEXITCODE -ne 0) { Write-Host "Kompilacja instalatora nie powiodla sie." -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
Write-Host ""
Write-Host "Gotowe: $out\VelivoApoInstalator.exe (uruchom - zapyta o administratora)" -ForegroundColor Green
