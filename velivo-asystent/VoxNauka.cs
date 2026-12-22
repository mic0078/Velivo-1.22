namespace VelivoAsystent
{
    // 🧠 materiał do nauki własnej AI Velivo Vox (VoxAi.cs): zdania codzienne dla każdej czynności i zwykłe rozmowy („nic”), na które Asystent ma milczeć.
    // „_” = nazwa (przy nauce wstawiane są różne). Nowe rozumienie = nowe zdania tutaj; zdania użytkownika dochodzą same.
    static class VoxNauka
    {
        internal const string Pl = @"
kanal: rzuć mi kanał _|leć na kanał _|weź włącz kanał _|puśćmy _ w telewizji|przerzuć na _|ustaw kanał _|poproszę kanał _|skocz na kanał _|obejrzę kanał _|daj na _|zobaczmy co na _|daj mi _ w telewizji|przełączysz na _|przełącz mi na _|włączysz mi kanał _
film: obejrzałbym film _|obejrzałabym _|zobaczyłbym _|pooglądałbym _|puściłbyś mi _|rzuć mi film _|odpal film _|mam chęć obejrzeć _|poproszę film _|leć z filmem _|dawaj film _|puść odcinek _|zobaczyłabym film _|zobaczyłbym sobie _|chcę coś z _|włącz mi jakiś dobry film|puść jakiś ciekawy film|obejrzymy _
muzyka: puść coś do słuchania|pograj coś|zagraj coś spokojnego|włącz jakieś piosenki|posłuchałbym czegoś|chcę posłuchać czegoś ładnego|puść coś wesołego|daj muzykę|niech coś zagra|włącz radio|zapodaj muzykę
strona: muszę wejść na _|chcę wejść na stronę _|zajrzyj na stronę _|wrzuć stronę _|przejdź na stronę _|potrzebuję strony _|odwiedź stronę _
szukaj: sprawdź w sieci _|dowiedz się _|wygoogluj _|poszukaj mi _|gdzie znajdę _|zobacz w internecie _|jak zrobić _|gdzie kupię _|czy będzie padało|jaka pogoda jutro|czy będzie ciepło|ile jest stopni na dworze|jaki jest numer do _|gdzie jest najbliższy _|gdzie jest najbliższa _|jaka będzie jutro temperatura|jaka jest temperatura na dworze|jak daleko do _|ile kosztuje _|o której otwierają _|kto to jest _|co to jest _|kiedy są święta
przegladarka: chcę do internetu|wejdź do sieci|odpal internet|potrzebuję internetu|pokaż przeglądarkę|muszę coś sprawdzić w internecie|chcę poszperać w internecie|chcę poszukać czegoś w internecie|otworzysz internet|uruchom internet
otworz: odpal _|potrzebuję programu _|chcę otworzyć _|chcę uruchomić _|wystartuj _|weź odpal program _
folder: gdzie mam folder _|chcę zobaczyć folder _|gdzie są moje zdjęcia|pokaż moje pliki|gdzie zapisały się pobrane pliki|chcę obejrzeć zdjęcia|gdzie jest folder _|zajrzyj do folderu _
zamknij: nie potrzebuję już _|pozamykaj to|wyjdź z _|wyjdź z tego|zlikwiduj to okno|usuń to z ekranu|zabierz to okno|nie chcę już _|zabierz _|skończyłem z _|możesz to zamknąć|wyłącz to|wyłącz to okno|nie potrzebuję już tego|nie potrzebuję już _|wyjdź z tego programu|wyjdź z programu _|wyłącz ten program|zamkniesz _|zamkniesz to
ciszej: przycisz to|za głośno to gra|strasznie głośno|ale głośno|uszy bolą od tego|trochę ciszej|zrób trochę ciszej|przytnij dźwięk|zbyt głośno|nie tak głośno|ucisz trochę
glosniej: prawie nic nie słychać|ledwo słychać|ledwie słyszę|nie dosłyszę|trochę głośniej|daj głośniej|dodaj głosu|za cicho gra|zbyt cicho|słabo słychać|zrób trochę głośniej|podkręć głos|podkręć dźwięk
wycisz: całkiem ucisz|zupełnie bez dźwięku|wyłącz głos całkiem|ma być cicho|niech będzie cisza|bez dźwięku|ucisz to|wycisz komputer|wyłącz ten hałas|wycisz to całkiem|wycisz wszystko
pauza: poczekaj chwilę|zaczekaj muszę wyjść|przerwij na moment|stań na chwilę|zatrzymaj muszę odebrać telefon|wstrzymaj to|zrób przerwę|muszę do toalety zatrzymaj|przytrzymaj to|zatrzymaj telefon dzwoni|poczekaj idę do łazienki|zatrzymaj idę po herbatę|stop na chwilę
dalej: możesz grać dalej|już wróciłem graj|oglądamy dalej|leć dalej|wracamy do oglądania|puść to dalej|ruszaj dalej|kontynuujemy|już jestem włącz z powrotem|wróciłem puszczaj|jestem z powrotem|puszczaj dalej|no to graj|możemy oglądać dalej|wznów oglądanie
stop: starczy tego filmu|mam dość tego filmu|dość telewizji|koniec oglądania|nie chcę już tego oglądać|wyłącz to granie|już nie oglądam|koniec filmu wyłącz|nudny ten film wyłącz|nie chce mi się tego oglądać wyłącz|skończmy z telewizją|wyłącz ten film bo nudny|wyłączysz telewizor
nastepny: daj inny kanał dalej|leć na następny|jeden kanał dalej|przeskocz na następny|daj coś innego następny|kolejną piosenkę poproszę|pomiń to
poprzedni: wróć na tamten kanał|jeden kanał wstecz|cofnij na poprzedni|wróć do tamtego|poprzednią piosenkę|chcę wrócić na poprzedni kanał
co_leci: co my oglądamy|co to jest za kanał|jaki tytuł ma ten film|leci coś ciekawego|co ciekawego w telewizji|co dziś w telewizji|co oni nadają|jak się nazywa ten film|co to za piosenka
cukier: pokaż ile cukru|nie mam za niskiego cukru|czy cukier mi nie spadł|czy cukier jest dobry|jak tam mój cukier|jak stoję z cukrem|czy glukoza w normie|co z moim cukrem|ile pokazuje glukoza|zobacz jaki cukier|podaj wynik cukru|jaki wynik na sensorze|ile teraz mam na czujniku|co wskazuje sensor|jaki odczyt cukru|mam wysoki cukier|sprawdź mi glukozę bo dziwnie się czuję|podaj ostatni pomiar
przypomnienia: czy już brałem leki|czy brałam tabletkę|co ja miałem dzisiaj zrobić|co jest dziś w planie|mam dziś jakąś wizytę|mam dziś jakieś spotkanie|kiedy następna tabletka|o której biorę lek|co miałam załatwić|jakie mam plany na dziś|pamiętasz o moich lekach|kiedy idę do lekarza|o czym mam pamiętać|kiedy insulina|mam dziś coś zaplanowanego|coś ważnego mam dzisiaj|na którą mam lekarza|na którą godzinę mam wizytę|kiedy mam do doktora|jaką tabletkę teraz|pora na tabletkę|o której mam wziąć lekarstwo
poczta: przyszło coś do mnie na skrzynkę|ktoś przysłał maila|zobacz moją skrzynkę|mam coś w skrzynce|czy jest coś nowego w poczcie|chcę zobaczyć maile|zajrzyj do poczty|co w poczcie|napisał ktoś maila|sprawdź czy coś przyszło na pocztę|jest jakaś poczta elektroniczna|mam jakieś maile
ostatni_list: przeczytaj najnowszego maila|co jest w ostatnim liście|pokaż najnowszy list
zadzwon: chcę pogadać z _|chciałbym porozmawiać z _|wykręć do _|przedzwoń do _|połącz mnie szybko z _|wybierz numer _|telefon do _|muszę zadzwonić do _|zadzwońmy do _|przekręć do _|dryndnij do _|daj mi _ do telefonu|muszę pogadać z _|muszę porozmawiać z _|skontaktuj mnie z _|chcę usłyszeć _|weź zadzwoń do _
wiadomosci: odezwał się ktoś|ktoś się odzywał|jest coś od rodziny|czy jest jakaś wiadomość|chcę napisać wiadomość|pokaż czat|otwórz czat|co pisze rodzina|napisał ktoś coś do mnie|czy syn coś napisał|czy córka się odzywała|pisała do mnie córka|sprawdź wiadomości od syna
czytaj: odczytaj mi to|co jest na ekranie|powiedz co jest na ekranie|co tu mam napisane|nie dam rady tego przeczytać przeczytaj mi|przeczytaj co widać|co tam pisze|czytaj od początku|co to za tekst|jaki to napis|możesz mi to odczytać|odczytaj ten tekst|przeczytasz mi to|przeczytaj mi stronę
lupa: przybliż|przybliż ekran|nie widzę tych liter|takie małe te literki|za drobne litery|nic nie widzę powiększ|słabo widzę|trochę większe litery proszę|za małe to wszystko|zrób większy tekst
lupa_wieksza: jeszcze większe|bardziej powiększ|jeszcze bliżej|przybliż bardziej
lupa_mniejsza: oddal trochę|za duże zmniejsz|zmniejsz ekran|zmniejsz litery|trochę mniejsze|za bardzo powiększone
lupa_zamknij: nie potrzebuję już lupy|wyłącz powiększenie|bez powiększenia|normalny ekran
pulpit: chcę na pulpit|wróć na pulpit|posprzątaj okna|schowaj to wszystko|pozamykaj wszystkie okna|zwiń okna|zabierz wszystkie okna
panel: wejdź do panelu sterowania|gdzie jest panel sterowania
ustawienia: gdzie są ustawienia komputera|wejdź w ustawienia komputera
moje_ustawienia: chcę coś ustawić|zmień ustawienia|wejdź w ustawienia
godzina: którą mamy godzinę|powiedz która jest|ile jest na zegarze|jaki mamy czas|która to już godzina|późno już jest która godzina|powiedz mi która jest|powiedz mi godzinę|która jest teraz
data: co dziś za dzień|jaki mamy dzisiaj dzień|jaki jest dzień tygodnia|którego dziś mamy|jaki mamy miesiąc|co dzisiaj jest za data|czy dziś jest niedziela
wylacz: na dziś koniec wyłącz komputer|idę spać wyłącz komputer|niech komputer się wyłączy|wyłączaj komputer|wyłącz wszystko i komputer|zamykamy komputer
narrator: uruchom narratora|chcę narratora
powtorz: co mówiłeś|nie dosłyszałem powtórz|jeszcze raz|możesz powtórzyć|nie zrozumiałem powiedz jeszcze raz|co|słucham
wolniej: za szybko mówisz|nie nadążam|mów powoli|powoli|trochę wolniej
szybciej: za wolno mówisz|mów prędzej|trochę szybciej
schowaj: znikaj|zejdź z ekranu|schowaj to okno asystenta|możesz iść
odwolaj: nic już nie trzeba|zostaw to|daj sobie spokój|rozmyśliłem się|jednak nie|nie trzeba|odwołaj to|cofnij to
pomoc: potrzebuję pomocy|zawołaj kogoś|zawołaj córkę źle ze mną|kiepsko się czuję|niedobrze mi|bardzo mi niedobrze|leżę na podłodze|przewróciłem się i leżę|upadłam i nie wstanę|nie mogę się ruszyć|nie mogę się podnieść|serce mnie boli|coś mnie kłuje w sercu|kłuje mnie w piersi|brakuje mi powietrza|zaraz zemdleję|zasłabłem|robi mi się ciemno przed oczami|mam zawroty głowy|drętwieje mi ręka|leci mi krew
zle: nie to chciałem|nie tak miało być|nie to miałeś zrobić|źle mnie zrozumiałeś|nie o to prosiłem|co ty robisz nie to|to nie jest to|znowu źle|nie to otworzyłeś|zrobiłeś nie to co trzeba|zrobiłeś coś innego|nie to chciałam|pomyłka nie to
dziekuje: bardzo ci dziękuję|super dzięki|dzięki wielkie|dobra robota|świetnie dziękuję|jesteś kochany
nic: no i co ty na to|a co u ciebie słychać|byłam wczoraj u sąsiadki|on mówił że przyjdzie w piątek|kup chleb i masło|trzeba zrobić pranie|co robimy na obiad|zjesz coś|gdzie są moje okulary|gdzie położyłeś klucze|chodź tu na chwilę|poczekaj na mnie w samochodzie|zaraz przyjdę|muszę iść do sklepu|lekarz kazał mi odpoczywać|byłem dziś u lekarza|dali mi nowe leki w aptece|mama dzwoniła wieczorem|dzwonił do mnie kolega|rozmawiałem z nim przez telefon|w radiu mówili o wypadku|w telewizji pokazali fajny dom|oglądałem wczoraj mecz|film był nudny|ten film to straszna głupota|widziałaś ten serial wczoraj|kupiłem nowy telewizor|zepsuł mi się komputer w pracy|zamknąłem drzwi na klucz|zamknij te drzwi bo zimno|otwórz okno bo duszno|otwórz drzwi ktoś puka|zamknij okno w kuchni|zgaś światło w pokoju|zapal światło|włącz czajnik|wyłącz gaz|wstaw wodę na herbatę|zrób mi kawę|podaj mi sól|podaj mi pilota|przynieś mi szklankę wody|weź kurtkę bo zimno|ładna dziś pogoda|pada od rana|jutro ma być cieplej|ale dziś gorąco|głośno u tych sąsiadów|ale cicho dzisiaj na ulicy|dzieci głośno się bawią|pies szczeka od rana|zobacz jaki ładny kwiatek|ile kosztowały te buty|zapłaciłem rachunek za gaz|drogo teraz wszystko|premier mówił o podatkach|partia wygrała wybory|policja zatrzymała kierowcę|na drodze zdarzył się wypadek|wzrosły ceny paliwa|a teraz prognoza pogody|zapraszamy na wiadomości|dziękujemy że państwo są z nami|kupcie teraz w promocji|dobrze dobrze zaraz|no nie wiem|może tak może nie|jak chcesz|ja też tak myślę|no pewnie|to ja już pójdę|do zobaczenia jutro|dobranoc|dzień dobry pani|proszę wejść|siadaj|jedz bo wystygnie|umyj ręce|kiedy oni przyjadą|ona ma jutro urodziny|trzeba kupić prezent|nie słuchaj go|on zawsze tak gada|mówiłem ci o tym|zapomniałem ci powiedzieć|a wiesz co|naprawdę|no co ty|nie rozumiem o co ci chodzi|daj mi spokój|nie krzycz na mnie|śmieszne to było|pamiętasz jak byliśmy nad morzem|on kupił samochód|syn przyjedzie w sobotę|wnuczka zdała egzamin|boli go kolano od wczoraj|sąsiad trafił do szpitala|ona źle się wczoraj czuła|babcia upadła w zeszłym roku|zamknij furtkę jak będziesz wychodził|zamknij lodówkę|zamknij samochód|otwórz słoik|otwórz garaż|włącz pralkę|włącz lampę|wyłącz piekarnik|wyłącz żelazko|zupa jest za gorąca|ciasto jest za słodkie|kawa już zimna|chodź już na obiad|przyjdź do mnie na chwilę|przyjdź jutro|poczekaj na mnie|muszę jutro zadzwonić do lekarza|zadzwoniła wczoraj ciocia|wczoraj dzwonił do nas syn|on zadzwonił i powiedział że nie przyjedzie|widziałem go wczoraj w sklepie|byliśmy na cmentarzu|byliśmy u znajomych|piłkarze przegrali mecz|redaktor zapytał ministra|w filmie on ją zostawił|ona go kocha|zabili go w lesie|nie ma o czym mówić|ile on ma lat|jak ona ma na imię|skąd ja to znam|ten doktor był bardzo miły|leki są coraz droższe|cukier podrożał w sklepie|kup dwa kilo cukru|dodaj cukier do ciasta|posłódź mi herbatę|poczta jest dziś zamknięta|listonosz był rano|na poczcie była kolejka|komputery są teraz drogie|internet nam nie działał w domu|telefon mi się rozładował|telewizor stoi w pokoju|muzyka grała całą noc u sąsiadów|zdjęcia wyszły ładnie z wesela|pomogłem mu wczoraj w ogrodzie|pomóż mi obrać ziemniaki|godzinę czekałem na autobus|dzień był długi";
        internal const string Ang = @"
kanal: put on channel _|let's see channel _|go to channel _
film: i'd like to watch _|put on the movie _|let's watch _|start the film _
muzyka: play something nice|put on some music|i want to listen to something
szukaj: google _|look for _|where can i buy _|how do i make _|will it rain tomorrow
zamknij: i don't need _ anymore|get rid of this window|exit _|get out of this
ciszej: it's too loud|a bit quieter|lower the volume|my ears hurt
glosniej: i can barely hear|a bit louder|i can't hear anything|raise the volume
pauza: wait a moment|hold on|stop for a while i need to go
dalej: i'm back go on|keep going|go on with the movie
cukier: how is my sugar|is my sugar low|is my glucose ok|show me my sugar
przypomnienia: did i take my pills|what did i have to do today|do i have an appointment|when is my next pill
poczta: did i get any email|check my inbox|anything in my mail
zadzwon: i want to talk to _|dial _|get me _ on the phone|ring _
czytaj: what is on the screen|tell me what it says|i can't read this read it
lupa: i can't see it's too small|make it larger|zoom the screen
pomoc: i feel bad|i need help|i fell down|my chest hurts|i can't breathe well|i feel dizzy|call someone
zle: that's not what i wanted|not what i meant|wrong one
nic: i went to the shop yesterday|he said he will come on friday|what's for dinner|where are my glasses|close the door it's cold|open the window please it's hot|turn off the light|nice weather today|my son bought a car|it was a boring movie|i don't know|see you tomorrow|good night|the doctor told me to rest|prices are going up|they talked about it on tv|give me the salt|come here for a second|she called me yesterday|remember when we were at the sea";
    }
}
