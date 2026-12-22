# Próba własnego silnika RAM-dysku: buduje mały program i od razu go uruchamia (Windows raz zapyta o zgodę administratora).
# Użycie: PowerShell w folderze repozytorium ->  .\zbuduj-ramsilnik.ps1
$ErrorActionPreference = 'Stop'
trap { Write-Host "Blad: $_" -ForegroundColor Red; Read-Host 'Nacisnij Enter, aby zamknac'; exit 1 }
Set-Location $PSScriptRoot
Write-Host "Kompilacja..." -ForegroundColor Cyan
dotnet build velivo-ramsilnik\VelivoRamSilnik.csproj -c Release -o build\ramsilnik
if ($LASTEXITCODE -ne 0) { throw 'Kompilacja nie powiodla sie.' }
$exe = Join-Path $PSScriptRoot 'build\ramsilnik\Velivo-RamSilnik-Proba-1.24.exe'
Write-Host "Gotowe: $exe" -ForegroundColor Green
Start-Process $exe
