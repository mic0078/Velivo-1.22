# Velivo Labs - MichAel: filmy na moim kanale YouTube -> "Publiczny" (YouTube Data API v3, logowanie kontem Google w przeglądarce)
# Użycie (PowerShell 7):  .\narzedzia\youtube-publiczne.ps1 -Klient "D:\...\client_secret_XXX.json"
#   najpierw pokazuje listę i nic nie zmienia - zmiana dopiero po wpisaniu TAK; dziennik CSV obok skryptu (do przywrócenia)
#   limit Google: ok. 190 zmian na dobę - po przekroczeniu skrypt kończy, następnego dnia uruchom go ponownie (bierze tylko to, co zostało)
param([Parameter(Mandatory)][string]$Klient)
$ErrorActionPreference = 'Stop'

$k = (Get-Content $Klient -Raw | ConvertFrom-Json).installed
if (-not $k) { throw "To nie jest klucz typu 'Aplikacja komputerowa' (brak sekcji installed) - utwórz identyfikator klienta OAuth: Aplikacja komputerowa." }
$tokenPlik = Join-Path $PSScriptRoot 'youtube-token.dat'   # odświeżający token, zaszyfrowany kontem Windows (DPAPI)

function Base64Url([byte[]]$b) { [Convert]::ToBase64String($b).TrimEnd('=').Replace('+', '-').Replace('/', '_') }

function Token {
    if (Test-Path $tokenPlik) {
        try {
            $rt = [Net.NetworkCredential]::new('', (Get-Content $tokenPlik | ConvertTo-SecureString)).Password
            return (Invoke-RestMethod -Method Post -Uri $k.token_uri -Body @{ client_id = $k.client_id; client_secret = $k.client_secret; refresh_token = $rt; grant_type = 'refresh_token' }).access_token
        } catch { Remove-Item $tokenPlik -ErrorAction SilentlyContinue }   # wygasł / odwołany - logowanie od nowa
    }
    # logowanie w przeglądarce: odpowiedź Google wraca na ten komputer (127.0.0.1, wolny port), PKCE
    $l = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0); $l.Start(); $port = $l.LocalEndpoint.Port; $l.Stop()
    $redir = "http://127.0.0.1:$port/"
    $ver = Base64Url ([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
    $chal = Base64Url ([Security.Cryptography.SHA256]::HashData([Text.Encoding]::ASCII.GetBytes($ver)))
    $url = $k.auth_uri + '?client_id=' + [uri]::EscapeDataString($k.client_id) + '&redirect_uri=' + [uri]::EscapeDataString($redir) +
        '&response_type=code&access_type=offline&prompt=consent&scope=' + [uri]::EscapeDataString('https://www.googleapis.com/auth/youtube') +
        '&code_challenge=' + $chal + '&code_challenge_method=S256'
    $h = [Net.HttpListener]::new(); $h.Prefixes.Add($redir); $h.Start()
    Write-Host "Otwieram przeglądarkę - zaloguj się kontem Google z Twoim kanałem YouTube..." -ForegroundColor Cyan
    Start-Process $url
    $c = $h.GetContext(); $code = $c.Request.QueryString['code']; $err = $c.Request.QueryString['error']
    $odp = [Text.Encoding]::UTF8.GetBytes('<html><body style="font-family:Segoe UI;background:#1E3A5F;color:#fff;padding:40px"><h2>Velivo: gotowe - możesz zamknąć tę kartę i wrócić do PowerShell.</h2></body></html>')
    $c.Response.ContentType = 'text/html; charset=utf-8'; $c.Response.OutputStream.Write($odp, 0, $odp.Length); $c.Response.Close(); $h.Stop()
    if (-not $code) { throw "Google nie zgodził się na dostęp: $err" }
    $t = Invoke-RestMethod -Method Post -Uri $k.token_uri -Body @{ code = $code; client_id = $k.client_id; client_secret = $k.client_secret; redirect_uri = $redir; grant_type = 'authorization_code'; code_verifier = $ver }
    if ($t.refresh_token) { $t.refresh_token | ConvertTo-SecureString -AsPlainText -Force | ConvertFrom-SecureString | Set-Content $tokenPlik }
    return $t.access_token
}

$naglowek = @{ Authorization = 'Bearer ' + (Token) }
$api = 'https://www.googleapis.com/youtube/v3'

# 1. wszystkie filmy kanału (lista „Przesłane”) z ich widocznością
$kanal = (Invoke-RestMethod -Headers $naglowek -Uri "$api/channels?part=snippet,contentDetails&mine=true").items | Select-Object -First 1
if (-not $kanal) { throw "To konto Google nie ma kanału YouTube." }
Write-Host ("Kanał: " + $kanal.snippet.title) -ForegroundColor Green
$ids = [Collections.Generic.List[string]]::new(); $strona = ''
do {
    $r = Invoke-RestMethod -Headers $naglowek -Uri ("$api/playlistItems?part=contentDetails&maxResults=50&playlistId=" + $kanal.contentDetails.relatedPlaylists.uploads + $(if ($strona) { "&pageToken=$strona" }))
    $r.items | ForEach-Object { $ids.Add($_.contentDetails.videoId) }; $strona = $r.nextPageToken
} while ($strona)
$filmy = for ($i = 0; $i -lt $ids.Count; $i += 50) { (Invoke-RestMethod -Headers $naglowek -Uri ("$api/videos?part=snippet,status&id=" + (($ids[$i..([Math]::Min($i + 49, $ids.Count - 1))]) -join ','))).items }

$prywatne = @($filmy | Where-Object { $_.status.privacyStatus -eq 'private' -and -not $_.status.publishAt })
$niepubl = @($filmy | Where-Object { $_.status.privacyStatus -eq 'unlisted' })
$zaplan = @($filmy | Where-Object { $_.status.publishAt })
Write-Host ("Filmów na kanale: {0} · publiczne: {1} · prywatne: {2} · niepubliczne: {3} · zaplanowane (pomijane): {4}" -f $filmy.Count, @($filmy | Where-Object { $_.status.privacyStatus -eq 'public' }).Count, $prywatne.Count, $niepubl.Count, $zaplan.Count)
$w = Read-Host "Które zmienić na Publiczny? 1 = prywatne, 2 = niepubliczne, 3 = oba (Enter = nic)"
$doZmiany = switch ($w) { '1' { $prywatne } '2' { $niepubl } '3' { $prywatne + $niepubl } default { @() } }
if ($doZmiany.Count -eq 0) { Write-Host "Nic nie zmieniono."; return }
$doZmiany | ForEach-Object { "  " + $_.status.privacyStatus.PadRight(9) + " " + $_.snippet.title } | Write-Host
if ((Read-Host ("Zmienić te {0} filmów na PUBLICZNY? Wpisz TAK" -f $doZmiany.Count)) -cne 'TAK') { Write-Host "Nic nie zmieniono."; return }

# 2. zmiana: cała sekcja status musi wrócić do YouTube (inaczej YouTube wyzeruje pozostałe pola) - zmieniamy tylko widoczność
$dziennik = Join-Path $PSScriptRoot ('youtube-publiczne-' + (Get-Date -Format 'yyyy-MM-dd_HH-mm') + '.csv')
$ok = 0
foreach ($f in $doZmiany) {
    $s = [ordered]@{ privacyStatus = 'public'; embeddable = $f.status.embeddable; license = $f.status.license; publicStatsViewable = $f.status.publicStatsViewable }
    $s.selfDeclaredMadeForKids = if ($null -ne $f.status.selfDeclaredMadeForKids) { $f.status.selfDeclaredMadeForKids } else { [bool]$f.status.madeForKids }
    if ($null -ne $f.status.containsSyntheticMedia) { $s.containsSyntheticMedia = $f.status.containsSyntheticMedia }
    try {
        Invoke-RestMethod -Method Put -Headers $naglowek -ContentType 'application/json; charset=utf-8' -Uri "$api/videos?part=status" -Body ([Text.Encoding]::UTF8.GetBytes((@{ id = $f.id; status = $s } | ConvertTo-Json -Depth 4))) | Out-Null
        [pscustomobject]@{ Czas = Get-Date -Format s; Id = $f.id; Tytul = $f.snippet.title; Bylo = $f.status.privacyStatus; Jest = 'public' } | Export-Csv $dziennik -Append -NoTypeInformation -Encoding utf8
        $ok++; Write-Host ("  ✓ " + $f.snippet.title) -ForegroundColor Green
    } catch {
        $m = $_.ErrorDetails.Message
        if ($m -match 'quotaExceeded') { Write-Host "Dzisiejszy limit Google wyczerpany - uruchom skrypt jutro, zrobi resztę." -ForegroundColor Yellow; break }
        Write-Host ("  ✗ " + $f.snippet.title + " - " + $(if ($m) { $m } else { $_.Exception.Message })) -ForegroundColor Red
    }
}
Write-Host ("Zmienione na publiczne: {0} z {1}. Dziennik: {2}" -f $ok, $doZmiany.Count, $dziennik) -ForegroundColor Cyan
