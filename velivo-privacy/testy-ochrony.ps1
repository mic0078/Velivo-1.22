# Testy Kill Switcha Velivo Privacy - NA WINDOWS, PowerShell jako administrator, po instalacji i włączeniu "Blokuj internet, gdy VPN nie działa".
# Autor nie uruchomił tych testów (kod powstał bez Windows) - wynik każdego kroku wpisz sam.
$ErrorActionPreference = 'Continue'
function Krok($t) { Write-Host "`n== $t" -ForegroundColor Cyan }
function Ip4 { try { (Invoke-RestMethod https://api.ipify.org -TimeoutSec 8) } catch { 'BRAK (zablokowane)' } }
function Ip6 { try { (Invoke-RestMethod https://api6.ipify.org -TimeoutSec 8) } catch { 'BRAK' } }
$dom = Read-Host 'Adres IP domu bez VPN (np. ze strony api.ipify.org przy wylaczonym VPN)'   # jeśli któryś test go pokaże, to WYCIEK

Krok '1. Filtry założone (Kill Switch włączony w oknie)'
netsh wfp show filters file=$env:TEMP\wfp.xml | Out-Null
$n = (Select-String -Path $env:TEMP\wfp.xml -Pattern 'Velivo Privacy:' -SimpleMatch).Count; "filtrów Velivo w WFP: $n (oczekiwane: kilkadziesiąt)"
Get-Service VelivoPrivacyOchrona | Format-List Name,Status,StartType

Krok '2. VPN działa: IPv4/IPv6 nie mogą być Twoim adresem'
"IPv4: $(Ip4)"; "IPv6: $(Ip6)"

Krok '3. Utrata VPN (zatrzymanie tunelu) - internet ma STANĄĆ, a nie iść z domu'
sc.exe stop 'WireGuardTunnel$velivo' | Out-Null; Start-Sleep 5
"IPv4: $(Ip4)  (oczekiwane: BRAK; adres $dom = WYCIEK)"; "IPv6: $(Ip6)"
Resolve-DnsName example.com -Type A -DnsOnly -ErrorAction SilentlyContinue | Out-Null; "DNS po zerwaniu: $($?)  (oczekiwane: False)"
Resolve-DnsName example.com -Server 1.1.1.1 -DnsOnly -ErrorAction SilentlyContinue | Out-Null; "DNS wprost do 1.1.1.1: $($?)  (oczekiwane: False)"
Test-NetConnection 192.168.8.1 -Port 53 -WarningAction SilentlyContinue | Select-Object ComputerName,TcpTestSucceeded   # DNS routera zablokowany nawet w sieci domowej

Krok '4. Powrót tunelu - internet wraca sam'
sc.exe start 'WireGuardTunnel$velivo' | Out-Null; Start-Sleep 15
"IPv4: $(Ip4)  (oczekiwane: adres Cloudflare)"

Krok '5. Zatrzymanie usługi ochrony - blokada ZNIKA razem z nią (zasada: nic nie zostaje w Windows bez programu)'
sc.exe stop VelivoPrivacyOchrona | Out-Null; Start-Sleep 3
netsh wfp show filters file=$env:TEMP\wfp.xml | Out-Null
"filtrów Velivo po zatrzymaniu usługi: $((Select-String -Path $env:TEMP\wfp.xml -Pattern 'Velivo Privacy:' -SimpleMatch).Count)  (oczekiwane: 0)"
sc.exe start VelivoPrivacyOchrona | Out-Null; Start-Sleep 5
netsh wfp show filters file=$env:TEMP\wfp.xml | Out-Null
"filtrów Velivo po ponownym starcie: $((Select-String -Path $env:TEMP\wfp.xml -Pattern 'Velivo Privacy:' -SimpleMatch).Count)  (oczekiwane: jak w kroku 1)"

Krok '6. Sieć domowa wprost (jeśli zaznaczona) i IPTV'
Test-NetConnection 192.168.8.117 -Port 8097 -WarningAction SilentlyContinue | Select-Object ComputerName,TcpTestSucceeded   # Jellyfin w domu
"Teraz włącz kanał od dostawcy w Odtwarzaczu / Velivo TV i sprawdź obraz; inny program (np. przeglądarka) do adresu dostawcy ma być zablokowany."

Krok '7. Zmiana lokalizacji - bez chwilowego odblokowania'
"W oknie Velivo Privacy kliknij inną lokalizację, a w drugim oknie PowerShell uruchom: while(1){ Get-Date -f HH:mm:ss; Ip4; Start-Sleep 1 }  - w całym czasie ma być albo adres VPN, albo BRAK, nigdy $dom."

Krok '8. Restart Windows - blokada wraca sama kilka sekund po starcie (przez te sekundy ruch może iść bez VPN - wybór właściciela)'
"Po restarcie uruchom krok 1 jeszcze raz (oczekiwane: filtry są, usługa Running)."

Krok '9. Awaryjne odblokowanie - usuwa wyłącznie filtry Velivo'
"Menu Start -> „Velivo Privacy - odblokuj internet”; potem ponów krok 1 (oczekiwane: 0 filtrów Velivo) i sprawdź, że reguły Zapory Windows są nietknięte."

Krok '10. Odinstalowanie przy WŁĄCZONYM VPN i Kill Switchu - internet ma działać od razu'
"Ustawienia -> Aplikacje -> Velivo Privacy -> Odinstaluj. Potem: krok 1 (0 filtrów), Get-Service VelivoPrivacyOchrona, 'WireGuardTunnel`$velivo' (oba: brak), IPv4 = adres domu (internet działa). Przebieg: $env:TEMP\Velivo-Privacy-odinstalowanie.txt"
