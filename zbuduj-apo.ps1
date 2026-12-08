# 🎚 silnik dźwięku Velivo: filtr (APO, C++) i jego instalator - budowa do build\apo.
# Użycie: PowerShell w folderze repozytorium ->  .\zbuduj-apo.ps1      Wynik: build\apo\VelivoApoInstalator.exe + VelivoApo.dll
$ErrorActionPreference = 'Stop'
trap { Write-Host "Blad: $_" -ForegroundColor Red; Read-Host 'Nacisnij Enter, aby zamknac'; exit 1 }
$repo = $PSScriptRoot
Set-Location $repo
$galaz = (git rev-parse --abbrev-ref HEAD).Trim()
git pull origin $galaz
$out = Join-Path $repo 'build\apo'
# ⚡ bez zmian w filtrze i instalatorze od ostatniej budowy - gotowe pliki zostają (pakiet buduje Audio Balance dwa razy: 1.24 i 1.24-NET)
$gotowe = @('VelivoApo.dll', 'VelivoApoInstalator.exe') | ForEach-Object { Join-Path $out $_ }
if (-not ($gotowe | Where-Object { -not (Test-Path $_) })) {
    $zrodla = @(Get-ChildItem (Join-Path $repo 'audio-apo') -Recurse -File | Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' }) + @(Get-Item (Join-Path $repo 'src\VelivoTlo.cs'), (Join-Path $repo 'zbuduj-apo.ps1'))
    $najnowsze = ($zrodla | Sort-Object LastWriteTime | Select-Object -Last 1).LastWriteTime
    $zbudowane = ($gotowe | ForEach-Object { (Get-Item $_).LastWriteTime } | Sort-Object | Select-Object -First 1)
    if ($zbudowane -gt $najnowsze) { Write-Host "Velivo Sonic bez zmian - gotowy filtr z poprzedniej budowy ($out)." -ForegroundColor Green; return }
}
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
cmd /c "call `"$vcvars`" >nul && cd /d `"$src`" && rc /nologo VelivoApo.rc && cl /nologo /utf-8 /O2 /EHsc /LD /MT /W3 /DUNICODE /D_UNICODE VelivoApo.cpp VelivoApo.res /link /DEF:VelivoApo.def ole32.lib advapi32.lib /OUT:`"$out\VelivoApo.dll`""
if ($LASTEXITCODE -ne 0) { Write-Host "Kompilacja filtra nie powiodla sie - wklej Claude'owi bledy powyzej." -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
Remove-Item (Join-Path $src '*.obj'), (Join-Path $src '*.res'), (Join-Path $out '*.exp'), (Join-Path $out '*.lib') -ErrorAction SilentlyContinue
Write-Host "2/2 Instalator proby..." -ForegroundColor Cyan
dotnet build audio-apo\Instalator\VelivoApoInstalator.csproj -c Release -o $out
if ($LASTEXITCODE -ne 0) { Write-Host "Kompilacja instalatora nie powiodla sie." -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
Write-Host ""
Write-Host "Gotowe: $out\VelivoApoInstalator.exe (uruchom - zapyta o administratora)" -ForegroundColor Green
