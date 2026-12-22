# Velivo Centrum - budowa osobno (własny program, własny instalator).
# Użycie: PowerShell w folderze repozytorium ->  .\zbuduj-centrum.ps1
$ErrorActionPreference = 'Stop'
$wydOd = Get-Date   # 📤 początek budowy - do wydań idą tylko pliki z niej (zbuduj-do-wydan.ps1)
trap { Write-Host "Blad: $_" -ForegroundColor Red; Read-Host 'Nacisnij Enter, aby zamknac'; exit 1 }
$repo = $PSScriptRoot
Set-Location $repo
Write-Host "1/3 Najnowsze zmiany (git pull)..." -ForegroundColor Cyan
$galaz = (git rev-parse --abbrev-ref HEAD).Trim()
git pull origin $galaz
Write-Host "2/3 Kompilacja Velivo Centrum..." -ForegroundColor Cyan
Remove-Item -Recurse -Force build\centrum -ErrorAction SilentlyContinue
dotnet build velivo-centrum\VelivoCentrum.csproj -c Release -o build\centrum   # .NET Framework 4.8 (jest w Windows) - bez dołączania .NET, program ma kilkadziesiąt KB
if ($LASTEXITCODE -ne 0) { Write-Host "Kompilacja Velivo Centrum nie powiodla sie." -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
Write-Host "3/3 Instalator..." -ForegroundColor Cyan
# otwarty instalator z poprzedniej próby trzyma plik - budowa nie może go nadpisać (to nie antywirus)
while (Get-Process -Name "Velivo-Centrum-Setup-1.24", "Velivo-Centrum-Setup-1.24.tmp" -ErrorAction SilentlyContinue) { Write-Host "Otwarte jest okno instalatora Velivo-Centrum-Setup-1.24 z poprzedniej proby - zamknij je (Anuluj / Przerwij instalacje), potem nacisnij Enter." -ForegroundColor Yellow; Read-Host | Out-Null }
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { Write-Host "Brak Inno Setup: winget install JRSoftware.InnoSetup" -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
$outDir = Join-Path $repo 'build\instalator'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
for ($i = 1; $i -le 6; $i++) { & $iscc "/O$outDir" velivo-centrum\installer-centrum.iss; if ($LASTEXITCODE -eq 0) { break }; if ($i -lt 6) { Write-Host "Antywirus sprawdza plik - ponawiam ($i/6)..." -ForegroundColor Yellow; Start-Sleep ($i * 3) } }
if ($LASTEXITCODE -ne 0) { Write-Host "Budowa instalatora Velivo Centrum nie powiodla sie." -ForegroundColor Red; Read-Host 'Enter'; exit 1 }
Write-Host "Gotowe: build\instalator\Velivo-Centrum-Setup-1.24.exe" -ForegroundColor Green
# 🔧 Napraw Velivo jako jeden plik (bez instalowania) - obok instalatorow w Velivo-wydania, jak kazdy program
dotnet build velivo-centrum\VelivoCentrum.csproj -c Release -p:Naprawa=true -o build\napraw
if ($LASTEXITCODE -ne 0) { Write-Host "Kompilacja Napraw Velivo nie powiodla sie." -ForegroundColor Red } else {
    foreach ($t in @($outDir, 'D:\! Wspólny folder Velivo-wymiana\Velivo-wydania\1.24', 'D:\! Wspólny folder Velivo-wymiana\Velivo-wydania\1.24-NET') | Where-Object { Test-Path $_ }) { Copy-Item build\napraw\Velivo-Napraw-1.24.exe $t -Force }
}
& (Join-Path $PSScriptRoot 'zbuduj-do-wydan.ps1') -Od $wydOd   # 📤 od razu w Velivo-wydania (1.24 / 1.24-NET)
Start-Process $outDir
