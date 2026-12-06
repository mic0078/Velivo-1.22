# Deinstalator Velivo Privacy - jeden plik exe (z wbudowanym .NET), uruchamiany jako administrator: .\zbuduj-usun-privacy.ps1
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet publish velivo-privacy-usun\VelivoPrivacyUsun.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o build\narzedzia
if ($LASTEXITCODE -ne 0) { Write-Host "Budowa deinstalatora nie powiodla sie." -ForegroundColor Red; exit 1 }
Write-Host "Gotowe: build\narzedzia\Velivo-Privacy-Usun.exe (prawy przycisk - Uruchom jako administrator)" -ForegroundColor Green
