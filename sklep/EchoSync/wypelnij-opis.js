// Velivo Echo Sync – wypełnia opis w Partner Center (Store listings → wybrany język).
// Użycie: otwórz stronę języka (Polish albo English), F12 → Console, wklej CAŁY plik, Enter.
// (Chrome/Edge może poprosić: wpisz „allow pasting”, Enter, i wklej jeszcze raz.)
// Tylko wpisuje tekst – nic nie zapisuje i nie wysyła; sprawdź pola i kliknij Save sam.
(() => {
  const D = { pl: {"desc": "Velivo Echo Sync utrzymuje Twoje foldery w zgodzie – na tym komputerze, na dysku zewnętrznym, na pendrivie i na dyskach sieciowych w domu.\n\nUstawiasz zadanie raz: folder źródłowy, folder docelowy i kierunek. Dalej program pracuje sam – po każdej zmianie w źródle albo co wybraną liczbę minut.\n\nBezpieczeństwo przede wszystkim:\n• Nic nie znika bez Twojej zgody. Gdy po drugiej stronie ktoś skasuje plik, program pyta: przywrócić czy usunąć także u Ciebie.\n• Usunięte i nadpisane pliki trafiają najpierw do archiwum (_SyncArchive) – pomyłkę da się cofnąć.\n• Przycisk „Analizuj” pokazuje, co zostanie skopiowane i usunięte, zanim cokolwiek się zmieni.\n\nMożliwości:\n• Synchronizacja w jedną stronę, w drugą albo dwukierunkowa.\n• Kopia lustrzana – folder docelowy staje się dokładną kopią źródła.\n• Kilka folderów docelowych w jednym zadaniu.\n• Wykluczenia i filtr „tylko pliki zawierające w nazwie…”.\n• Automatyka: po wykryciu zmian albo co N minut.\n• Podgląd zmian w drzewie folderów, szukanie, sortowanie, dziennik.\n• Kopiuj / Przenieś – kopiowanie dużych folderów z postępem.\n• Wykresy pracy procesora, dysku i sieci.\n• Działa przy zegarze i startuje z Windows.\n\nPrywatność: wszystko zostaje na Twoich dyskach. Program nie wysyła danych do internetu i nie wymaga konta.", "news": "Pierwsze wydanie w Microsoft Store.", "short": "Synchronizacja i kopie lustrzane folderów na dyskach lokalnych, zewnętrznych i sieciowych. Działa w tle i nigdy nie kasuje niczego bez Twojej decyzji.", "feat": ["Synchronizacja jednokierunkowa i dwukierunkowa", "Kopia lustrzana folderu", "Kilka folderów docelowych w jednym zadaniu", "Dyski lokalne, zewnętrzne i sieciowe", "Archiwum usuniętych i nadpisanych plików", "Podgląd zmian przed synchronizacją", "Bez konta, bez wysyłania danych do internetu"], "terms": ["synchronizacja", "kopia lustrzana", "backup", "sync", "robocopy"]}, en: {"desc": "Velivo Echo Sync keeps your folders in sync – on this PC, on an external drive, a USB stick and on network drives at home.\n\nSet up a task once: source folder, target folder and direction. From then on the app works by itself – after every change in the source or every chosen number of minutes.\n\nSafety first:\n• Nothing disappears without your consent. When a file is deleted on the other side, the app asks: restore it or delete it here too.\n• Deleted and overwritten files go to an archive first (_SyncArchive) – mistakes can be undone.\n• \"Analyze\" shows what will be copied and deleted before anything changes.\n\nFeatures:\n• One-way (either direction) or two-way synchronization.\n• Mirror copy – the target becomes an exact copy of the source.\n• Several target folders in one task.\n• Exclusions and an \"only files whose name contains…\" filter.\n• Automation: after changes are detected or every N minutes.\n• Change preview as a folder tree, search, sorting, log.\n• Copy / Move – copying large folders with progress.\n• CPU, disk and network activity charts.\n• Lives in the notification area and starts with Windows.\n\nPrivacy: everything stays on your drives. The app sends no data to the internet and needs no account.", "news": "First Microsoft Store release.", "short": "Folder sync and mirror copies on local, external and network drives. Works in the background and never deletes anything without your decision.", "feat": ["One-way and two-way synchronization", "Folder mirror copy", "Several target folders in one task", "Local, external and network drives", "Archive of deleted and overwritten files", "Change preview before syncing", "No account, no data sent to the internet"], "terms": ["folder sync", "mirror copy", "backup", "sync", "robocopy"]} };
  const lang = /pl-pl|polish/i.test(location.href + document.title + (document.querySelector('h1,h2')?.textContent || '')) ? 'pl' : 'en';
  const d = D[lang];
  const set = (el, v) => {
    const p = el.tagName === 'TEXTAREA' ? HTMLTextAreaElement.prototype : HTMLInputElement.prototype;
    Object.getOwnPropertyDescriptor(p, 'value').set.call(el, v);
    el.dispatchEvent(new Event('input', { bubbles: true })); el.dispatchEvent(new Event('change', { bubbles: true })); el.dispatchEvent(new Event('blur', { bubbles: true }));
  };
  // pola pod nagłówkiem/etykietą o danej treści (do następnej takiej etykiety)
  const fieldsAfter = (re) => {
    const all = [...document.querySelectorAll('label,h2,h3,h4,legend,span,div,p')].filter(e => e.children.length === 0 && re.test(e.textContent.trim()) && e.textContent.trim().length < 60);
    if (!all.length) return [];
    const start = all[0]; const inputs = [...document.querySelectorAll('textarea,input[type=text],input:not([type])')];
    return inputs.filter(i => start.compareDocumentPosition(i) & Node.DOCUMENT_POSITION_FOLLOWING);
  };
  const raport = [];
  const one = (re, v, name) => { const f = fieldsAfter(re)[0]; if (f) { set(f, v); raport.push('✓ ' + name); } else raport.push('✗ ' + name + ' – nie znaleziono pola'); };
  const many = (re, arr, name) => { const f = fieldsAfter(re); let n = 0; arr.forEach((v, i) => { if (f[i]) { set(f[i], v); n++; } }); raport.push((n ? '✓ ' : '✗ ') + name + ': ' + n + '/' + arr.length + (n < arr.length ? ' (dodaj pola „Add more” i uruchom ponownie)' : '')); };
  one(/^Description\*?$/i, d.desc, 'Description');
  one(/^What's new in this version/i, d.news, "What's new");
  many(/^Product features/i, d.feat, 'Product features');
  one(/^Short description/i, d.short, 'Short description');
  many(/^Search terms/i, d.terms, 'Search terms');
  console.log('Velivo (' + lang + '):\n' + raport.join('\n'));
  alert('Velivo (' + lang + '):\n' + raport.join('\n') + '\n\nSprawdź pola, dodaj zrzut ekranu i kliknij Save.');
})();
