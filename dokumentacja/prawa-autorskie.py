# Prawa autorskie wszędzie z jednego źródła: LICENSE -> materiały do sklepu (sklep/*/do-wklejenia.txt) i aplikacje na telefon.
# Programy Windows i instalatory biorą LICENSE same przy budowie (Directory.Build.targets). Po każdej zmianie LICENSE: python3 dokumentacja/prawa-autorskie.py
import re, glob, os
os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
PL = '© 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone. Bez pisemnej zgody autora nie wolno kopiować ani zmieniać programu i jego kodu, ani powielać jego wyglądu i autorskich rozwiązań chronionych prawem.'
EN = "© 2026 Velivo Labs - MichAel. All rights reserved. Without the author's written permission you may not copy or change the program or its code, or reproduce its design and the author's own solutions protected by law."
POLE = '© 2026 Velivo Labs - MichAel. All rights reserved. Copying or changing the app, its code or design without written permission is prohibited.'
NAG = '==== PRAWA AUTORSKIE / COPYRIGHT ===='
assert len(POLE) <= 200   # tyle przyjmuje Partner Center
caly = open('LICENSE', encoding='utf-8').read()
def czesc(od, do): t = caly[caly.index(od) + len(od):caly.index(do) if do else None].strip(); return re.sub(r'\n {3,}(?![a-f]\))', ' ', t)
pl, en = czesc('\nPOLSKI\n', '\nENGLISH\n'), czesc('\nENGLISH\n', None)
assert len(pl) <= 10000 and len(en) <= 10000
for f in sorted(glob.glob('sklep/*/do-wklejenia.txt')):
    b = open(f, 'rb').read(); bom, crlf = b.startswith(b'\xef\xbb\xbf'), b'\r\n' in b; t = b.decode('utf-8-sig').replace('\r\n', '\n').split(NAG)[0].rstrip()
    cz = re.split(r'(\[Description\]\n)', t)
    for i in range(2, len(cz), 2):
        tekst = PL if i == 2 else EN; m = re.search(r'\n\[', cz[i]); k = m.start() if m else len(cz[i]); opis, dalej = cz[i][:k], cz[i][k:]
        nowy, ile = re.subn(r'© 2026 Velivo Labs - MichAel\.?( Wszelkie prawa .*| All rights .*)?$', lambda _: tekst, opis, count=1, flags=re.M)
        if not ile: nowy = opis.rstrip() + '\n\n' + tekst + '\n'
        assert len(nowy) <= 10000, f; cz[i] = nowy + dalej
    t = ''.join(cz) + f'\n\n\n{NAG}\n\n[Copyright and trademark info]\n{POLE}\n\n[Additional license terms – Polish (Poland)]\n{pl}\n\n[Additional license terms – English (United States)]\n{en}\n'
    open(f, 'wb').write((b'\xef\xbb\xbf' if bom else b'') + (t.replace('\n', '\r\n') if crlf else t).encode('utf-8'))
# src/Rozmowa trafia do Przeglądarki, Odtwarzacza, Klawiatury i Komunikatora na Androida
for f in ('src/Rozmowa/prawa-autorskie.txt', 'android/schowek/src/main/assets/prawa-autorskie.txt', 'android/straznik/src/main/assets/prawa-autorskie.txt'): os.makedirs(os.path.dirname(f), exist_ok=True); open(f, 'w', encoding='utf-8', newline='\n').write(caly)
