# VolcaDesk 0.2.75 beta | volca sample 2

VolcaDesk to edytor sampli i patternów dla Windows. Przez USB odczytuje 200 slotów i 16 zapisanych patternów z volca sample 2. Bibliotekę możesz zapisać na komputerze w pliku .vlcspllib. Zmienione sample i patterny wyślesz do Volki razem lub osobno.

**[Pobierz instalator](https://github.com/SimonArrowhead/VolcaDesk/releases/download/v0.2.75/VolcaDesk-0.2.75-beta-win-x64-Setup.exe)** · **[Pobierz ZIP](https://github.com/SimonArrowhead/VolcaDesk/releases/download/v0.2.75/VolcaDesk-0.2.75-beta-win-x64-Portable.zip)** · [Opis wydania i sumy kontrolne](https://github.com/SimonArrowhead/VolcaDesk/releases/tag/v0.2.75)

## Co się zmieniło od publicznej wersji 0.2.70

- Przy starcie program otwiera ostatni plik biblioteki. Dwuklik w plik w Windows ma pierwszeństwo. Pod strzałką odtwarzacza wybierz **Ostatnio otwierane**, aby wrócić do jednej z pięciu bibliotek albo wyczyścić listę. Pliki pozostaną na dysku.
- Kliknięcie sampla uruchamia odsłuch. Zaznaczanie grupy, przeciąganie i wybór patternu pozostają ciche. W Waveform wybierzesz poprzednią lub następną pozycję, włączysz odtwarzanie i pauzę.
- W Bibliotece możesz ukryć puste sloty z zachowaniem numeracji i wybrać **Pobierz z Volki** obok **Wyślij do Volki**.
- F1 otwiera pomoc dla aktywnego okna. Ctrl+Shift ze strzałkami, Home lub End rozszerza zaznaczenie w Bibliotece i Eksploratorze. Poprawiono też czytelność pól wyboru, obsługę klawiatury po wczytaniu pliku i dopasowanie okien na monitorach z różną skalą.

## [VolcaDesk Web beta](https://simonarrowhead.github.io/VolcaDesk/?lang=pl)

Kliknięcie Biblioteki wybiera **SMP**, a okna patternów wybierają **PTN**. Ekranik przypomina o skrócie **Ctrl+D**. Opcja **Zapamiętaj sesję** przywraca pracę po ponownym uruchomieniu w tym samym profilu. **Ostatnio otwierane** pokazuje do pięciu projektów. Pliki pozostają lokalnie. Przed wyczyszczeniem danych witryny zapisz kopię przez **Ctrl+S**.

Do USB użyj Chrome lub Edge i zezwól na MIDI oraz SysEx. Po rozłączeniu w przeglądarce trzeba ponownie nawiązać połączenie. Automatyczne przywracanie połączenia i wskazówki dotyczące sterowników są dostępne w wersji Windows.

Główne okno możesz zwinąć w dowolnej chwili. Zamkniesz je jako ostatnie, gdy zamkniesz też pozostałe zwinięte okna. Żeby przywrócić okna, wybierz **Widok** lub naciśnij **F10**.

Odsuń okna, aby zobaczyć [licznik](../counter/). Duże cyfry pokazują wszystkim tę samą liczbę różnych publicznych adresów IP. Mniejsze cyfry z kropek pokazują Twój numer i **All visits**, czyli wszystkie wejścia wraz z przeładowaniami strony. Osoby ze wspólnym IP mają ten sam numer, a po zmianie adresu możesz dostać inny. Numeracja kończy się na 9999. Liczba wszystkich wizyt rośnie dalej. Na starcie uwzględnia po jednym wejściu z każdego znanego adresu, ponieważ wcześniejszych powrotów nie rejestrowaliśmy.

Gdy licznik jest włączony, przeglądarka zgłasza otwarcie strony do [usługi licznika](https://volcadesk-visitors.hillybrine128.chatgpt.site/). W widocznej karcie odświeża obie sumy co 30 sekund bez doliczania wizyt. Baza przechowuje skrót adresu wyliczony z tajnym kluczem, przypisany numer i jeden wspólny licznik wejść. Zapytania nie zawierają plików, bibliotek ani ciasteczek. Odznacz **Widok → Licznik odwiedzin**, żeby ukryć licznik i wstrzymać zapytania. Przeglądarka zapamięta wybór.

## Wcześniejsze zmiany w 0.2.70

- W **Patternach i trackach** klikaj bezpośrednio na siatce. Lewy przycisk zmienia uderzenie, prawy wyłącza lub przywraca krok dla całego patternu. Ctrl+Z cofa całe przeciągnięcie.
- Wybranie pustego patternu lub nieużywanego tracku zachowuje zaznaczenie i pozycję listy sampli.
- Bibliotekę otworzysz z menu, przez Ctrl+O w oknie głównym, z Eksploratora lub dwuklikiem w Windows. Przed zmianą pliku możesz zapisać pracę.
- Po opóźnionym restarcie USB można ponowić wysyłkę z otwartego pliku. Przy braku odpowiedzi program raz ponawia identyfikację. Zapis zawsze wymaga potwierdzenia.
- Instalator wykrywa problematyczny sterownik KORG w Windows 11 od 24H2. Okna potwierdzeń pasują do skórki. Sprawdzanie aktualizacji działa przy starcie i w **O programie**.

## Instalacja na Windows x64

1. Zapisz pracę i zamknij poprzednią wersję VolcaDesk. Uruchom `VolcaDesk-0.2.75-beta-win-x64-Setup.exe`. To wersja beta bez podpisu cyfrowego.
2. Instalator podpowiada język interfejsu Windows. Możesz wybrać inny język przed rozpoczęciem instalacji. Przy braku dopasowania domyślny jest angielski.
3. Potwierdź folder i wybierz, czy chcesz skrót na pulpicie. Aplikację znajdziesz też w menu Start.
4. Na ostatnim ekranie domyślnie zaznaczone są **Uruchom aplikację VolcaDesk** oraz **Ustaw VolcaDesk jako domyślną aplikację dla .vlcspllib**. Każdą opcję możesz odznaczyć. Aby otwierać biblioteki dwuklikiem, po kliknięciu **Zakończ** potwierdź wybór VolcaDesk w ustawieniach Windows. Jeżeli widzisz ogólną listę, wyszukaj rozszerzenie `.vlcspllib`.

Instalacja dotyczy bieżącego użytkownika i zawiera środowisko .NET 10. Sterowniki MIDI i opcjonalne narzędzia FFmpeg pozostają poza instalatorem. W ustawieniach aplikacji Windows można odinstalować VolcaDesk. Deinstalator zostawia własne pliki użytkownika i jego ustawienia.

Przy pierwszym uruchomieniu program używa języka wybranego w instalatorze. Wersja przenośna domyślnie startuje po angielsku. Jeżeli masz już zapisane ustawienia VolcaDesk, Twój język i układ okien mają pierwszeństwo.

### Sterownik USB MIDI w Windows 11

Od wersji [24H2, kompilacja 26100](https://learn.microsoft.com/windows/release-health/supported-versions-windows-client), instalator sprawdza przypisanie sterownika do Volki i obecność pakietu KORG USB-MIDI Driver Tools. Przy wykryciu takiej konfiguracji pokaże wersję Windows, wykrytą wersję sterownika lub narzędzi i instrukcję. Możesz kontynuować instalację. VolcaDesk nie odinstalowuje sterowników, nie uruchamia aktualizacji i nie restartuje komputera.

[KORG zaleca przejście na systemowy sterownik Microsoft](https://www.korg.com/us/news/2026/0312/). [Microsoft opisuje problem z rozpoznawaniem urządzeń i długim oczekiwaniem na listę portów MIDI](https://devblogs.microsoft.com/windows-music-dev/windows-midi-services-rollout-known-issues-and-workarounds/).

1. Zapisz pracę w programach muzycznych. W **Ustawienia → Aplikacje → Zainstalowane aplikacje** odinstaluj **KORG USB-MIDI Driver Tools for Windows**, jeśli jest na liście.
2. Odłącz od USB instrumenty KORG. W **Menedżerze urządzeń** włącz **Widok → Pokaż ukryte urządzenia**.
3. Rozwiń **Kontrolery dźwięku, wideo i gier**. Odinstaluj urządzenia używające sterownika KORG USB-MIDI. Jeśli Windows zaproponuje usunięcie sterownika, zaznacz tę opcję.
4. Uruchom komputer ponownie i podłącz instrument. Windows automatycznie dobierze sterownik Microsoft. Sprawdź nazwy portów w programach muzycznych. Pomiń propozycję ponownej instalacji sterownika KORG.

Przycisk **Windows Update** otwiera ustawienia systemu. Wybierz **Sprawdź aktualizacje**. [Windows dobiera zgodne sterowniki](https://support.microsoft.com/en-gb/windows/hardware/drivers/automatically-get-recommended-and-updated-hardware-drivers) dla sprzętu i wersji systemu. Instalator nie wymaga konkretnego numeru sterownika Microsoft.

### Jak sprawdzić pobrany plik

Przed uruchomieniem instalatora lub rozpakowaniem ZIP-a porównaj jego sumę z wierszem o tej samej nazwie w `SHA256SUMS.txt` z zaufanego wydania. W PowerShell w folderze pobranych plików wykonaj polecenie dla wybranej paczki.

```powershell
Get-FileHash .\VolcaDesk-0.2.75-beta-win-x64-Setup.exe -Algorithm SHA256
Get-FileHash .\VolcaDesk-0.2.75-beta-win-x64-Portable.zip -Algorithm SHA256
```

Wielkość liter w wyniku nie ma znaczenia. Jeśli wartości są różne, wstrzymaj uruchomienie i sprawdź wersję oraz źródło pliku. Dla zgodności ze starszymi narzędziami dołączamy też `MD5SUMS.txt`. W poleceniu można wtedy zastąpić `SHA256` przez `MD5`. Samo porównanie sum nie potwierdza tożsamości autora ani bezpieczeństwa kodu. [Dokumentacja Get-FileHash](https://learn.microsoft.com/powershell/module/microsoft.powershell.utility/get-filehash).

## Otwieranie biblioteki z dysku

Wybierz **▼ → Otwórz bibliotekę…** lub naciśnij **Ctrl+O** w oknie głównym. Możesz też kliknąć pogrubiony plik **LIB** w Eksploratorze VolcaDesk lub wskazać go strzałkami i nacisnąć **Enter**. W samym Eksploratorze Ctrl+O nadal wybiera folder. Ctrl+A, zaznaczenie grupowe, import, odsłuch i Delete dotyczą tylko nagrań.

Program zapyta o otwarcie wskazanego pliku. Przy niezapisanych zmianach wybierz **Zapisz i otwórz**, **Otwórz bez zapisu** lub **Anuluj**. Po sprawdzeniu 200 slotów i 16 patternów plik staje się bieżącą biblioteką. Ctrl+S zapisze do tego pliku. Uszkodzone archiwum pozostawia dotychczasową bibliotekę w programie. Limit odczytu danych audio z lokalnego pliku wynosi 256 MiB.

Dwuklik w Windows przekazuje plik do już uruchomionego VolcaDesk. Trwające pobieranie lub otwarte okno potwierdzenia ma pierwszeństwo. Samo otwarcie biblioteki nie zapisuje nic w instrumencie. Jeśli w tej sesji pobrano bibliotekę, gwiazdki pokazują różnice względem ostatniego potwierdzonego stanu Volki. Bez takiego odczytu aplikacja traktuje plik jako lokalny i zaznacza jego nagrania oraz użyte patterny jako niewysłane.

## Ustawienia, kontakt i wersja

Przy uruchomieniu aplikacja pyta publiczne GitHub Releases o wersje, w tym wydania beta. Zapytanie odbywa się w tle i nie zawiera danych biblioteki, ścieżek lokalnych ani logów. Monit pojawi się tylko przy nowszej wersji. **▼ → O programie… → Sprawdź aktualizacje** pozwala powtórzyć sprawdzenie i zobaczyć listę zmian. Bez połączenia z internetem dostępny jest [opis zainstalowanej wersji](../RELEASES.md). Przycisk **Wydania na GitHubie** otwiera stronę pobierania w przeglądarce. Aktualizację instalujesz samodzielnie.

W menu **▼ → Ustawienia** wybierzesz język (Polski, English, Deutsch, Español, 简体中文), kolorystykę, zapętlanie patternów i automatyczne otwieranie Pattern Editora po wyborze patternu lub tracku. Kliknij **Zastosuj**. Program zapamięta wybór w lokalnych ustawieniach układu okien. **Anuluj** pozostawia poprzedni wybór. Przy wyłączonym automatycznym otwieraniu edytor nadal jest dostępny pod F8. Niektóre szczegółowe komunikaty diagnostyczne pozostają po polsku lub w języku systemu.

**▼ → Zgłoś błąd** otwiera okno z polem na opis. Wpisz, co się stało i jak powtórzyć błąd. **Otwórz pocztę** lub kliknięcie adresu wywołuje domyślną aplikację pocztową Windows przez `mailto:`. Sprawdź szkic i wyślij go w swojej poczcie. Program dołącza wersję i opis, bez automatycznego zbierania danych, załączników ani logów. Przy długim opisie kliknij **Kopiuj opis**, a następnie wklej tekst do szkicu w poczcie. Jeśli nie masz skonfigurowanej aplikacji pocztowej, użyj **Kopiuj adres** i **Kopiuj opis**. Adres autora to [szymon.groth@gmail.com](mailto:szymon.groth@gmail.com).

**▼ → O programie** pokazuje numer wersji beta, adres autora i informację o powstaniu całego kodu VolcaDesk metodą vibe coding z pomocą AI.

## Cofanie i zapisywanie

- **Ctrl+Z w Bibliotece** cofa ostatnie przeniesienie, usunięcie, zmianę nazwy lub import sampli. Cała grupa z jednego przeciągnięcia stanowi jedną operację. Powrót sampli na wcześniejsze miejsca aktualizuje przypisania w patternach. Biblioteka pamięta do 64 operacji, mniej przy dużych nagraniach.
- **Ctrl+Z na liście Patternów** cofa ostatnią zmianę na całej liście, nawet po zmianie nazwy innego wiersza. W **Pattern Editorze** dotyczy tylko otwartego patternu. W **Waveform** dotyczy obróbki wybranego dźwięku.
- Cofanie edycji biblioteki zmienia tylko zawartość w pamięci. Zapisany plik biblioteki i zawartość instrumentu pozostają bez zmian. Udane pobranie kolejnej biblioteki i zamknięcie programu czyszczą historię biblioteki.
- **Ctrl+Z w Eksploratorze** cofa ostatnie przesunięcie lub usunięcie grupy w aktualnym folderze. Po Delete przywraca oryginalne pliki z Kosza Windows, o ile nadal tam są. Jeśli nazwa jest już zajęta, program wstrzyma przywracanie. Zwolnij nazwę i ponów Ctrl+Z. Eksplorator pamięta łącznie do 64 operacji w bieżącej sesji.
- **Ctrl+S** zapisuje bibliotekę na komputerze. **Ctrl+Shift+S** tworzy osobny plik. W Bibliotece, Patternach i Pattern Editorze oba skróty zawsze dotyczą biblioteki. W pozostałych oknach podczas edycji pliku z dysku Ctrl+S pyta o nadpisanie, a Ctrl+Shift+S tworzy osobny WAV dla Volki.

## Zmiana nazw sampli i patternów

Kliknij prawym przyciskiem zajęty slot w **Bibliotece** lub wiersz po lewej stronie okna **Patterny i tracki**. Wybierz **Zmień nazwę…**, wpisz nazwę i zatwierdź Enterem. Esc anuluje zmianę. Możesz dalej słuchać innego sampla lub patternu.

Nazwa sampla mieści do 24 znaków, a patternu do 32. Używaj drukowalnych znaków ASCII, bez polskich liter. **Ctrl+S** zapisuje zmianę w bibliotece. Nazwa pliku źródłowego na dysku pozostaje bez zmian. Gwiazdka oznacza różnicę względem Volki. Zmienione sample lub patterny wysyłasz przyciskiem **Wyślij do Volki** w Bibliotece.

## Import patternu z MIDI (beta)

Kliknij prawym przyciskiem docelowy pattern i wybierz **Importuj pattern… (beta)**. Możesz też otworzyć **F8 → ▼** w lewym górnym rogu edytora. To drugie wejście działa również bez pobranej biblioteki. Nowa biblioteka powstanie dopiero po zatwierdzeniu.

**Szybka próba bez DAW**. Kliknij **Wczytaj przykład MIDI**. Zobaczysz 16 kroków z partiami Kick, Snare, Closed hat i Clap. Przypisz do nich własne dźwięki. Możesz zamknąć okno przyciskiem **Anuluj**, pozostawiając bibliotekę bez zmian. Przykład [VDESK-Beat.mid](../examples/VDESK-Beat.mid) jest dołączony do programu.

1. Przygotuj plik **.mid** lub **.midi** w [standardzie MIDI typu 0 lub 1](https://midi.org/about-midi-part-4midi-files) z podziałem muzycznym PPQN. W [FL Studio](https://www.image-line.com/fl-studio-learning/fl-studio-online-manual/html/pianoroll_menu.htm) w menu Piano roll wybierz **File → Export as MIDI file…** (Ctrl+Shift+M). Pliki projektu, np. .flp, wymagają wcześniejszego eksportu.
2. Kliknij **Wybierz MIDI…**. W polu **Kroki** wybierz fragment zawierający uderzenia. Jeden blok to 16 szesnastek, czyli cztery ćwierćnuty. Krótszy fragment dopełniają pauzy. Wszystkie kroki pozostają aktywne. Dokładną długość pętli możesz zmienić później w edytorze.
3. Po lewej przypisz partie MIDI do maksymalnie 10 tracków Volki. Każda kombinacja ścieżki, kanału i numeru nuty tworzy oddzielną partię. Wybór zajętej partii zamienia przypisania między wierszami. Znak **—** wyłącza wiersz. Pośrodku widać wynik dla każdego tracku. Przed importem sprawdź liczbę pominiętych uderzeń i nut przesuniętych na siatkę. Kilka uderzeń tej samej partii na jednym kroku daje jedno uderzenie. Zmiany wymagające uproszczenia rytmu trzeba potwierdzić.
4. Po prawej sprawdź proponowane sample z docelowego patternu. MIDI nie zawiera nagrań. Wybierz zajęty slot albo **+ Plik…**. Jeśli nagranie wymaga konwersji, potwierdź przygotowanie kopii mono PCM 16 bit, 31 250 Hz. Konwersja korzysta z FFmpeg i ffprobe. Plik na dysku pozostaje bez zmian.
5. Sprawdź wielkość całej biblioteki po konwersji. Ten sam plik przypisany kilka razy zajmuje jeden slot. Na nowe nagrania program przeznacza wyłącznie puste sloty bez uderzeń w zapisanych patternach. Nadmiar ponad 8,125 MB lub brak dostępnych slotów blokuje zatwierdzenie. Możesz skrócić plik w Waveform albo wskazać sampel z biblioteki.
6. **Zastąp pattern** zastępuje wszystkie 10 tracków wraz z ich ustawieniami w wybranym patternie i zachowuje jego nazwę. **Ctrl+Z** w edytorze przywraca poprzedni pattern. Dodane sample pozostają w Bibliotece. **Ctrl+S** zapisuje bibliotekę lokalnie. Jeśli po imporcie masz zmiany w obu grupach, w Bibliotece wybierz **Wyślij do Volki → Wyślij wszystko**.

Funkcja beta przenosi rytm. Pomija tempo, dynamikę, długości nut, automatykę, wtyczki oraz brzmienia instrumentów z projektu. Do pierwszych prób najlepiej użyć krótkiej partii perkusyjnej. Czytnik przyjmuje do 8 MB danych MIDI, 512 ścieżek pliku, 100 000 uderzeń, 4096 niepustych fragmentów i 512 partii na fragment. Te ograniczenia dotyczą odczytu pliku na komputerze.

## Pattern Editor

Wybór pustego patternu lub tracku bez nagrania zachowuje pozycję i zaznaczenie w Bibliotece. Używany track ze slotem 000 nadal wskazuje nagranie na początku listy.

**Przeciąganie sampli z Biblioteki**

- Upuść nagranie na wiersz tracku w oknie **Patterny i tracki** albo na pole **SLOT** lub numer tracku w edytorze. Zmienisz przypisanie sampla, zachowując rytm, ustawienia i automatykę. Jeśli zaznaczono kilka pozycji, do tracku trafi tylko sampel złapany myszą.
- Upuść sampel na nazwę patternu na liście lub w edytorze, aby zajął pierwsze wolne miejsce od 01 do 10. Wolny jest track bez nagrania albo nieużywany domyślny track bez uderzeń. Jeśli track miał już rytm, zagra go nowym samplem. W pustym tracku włącz uderzenia samodzielnie.
- Ramka wskazuje miejsce upuszczenia, a pod listą zobaczysz docelowy pattern, track i slot. Przy komunikacie **Brak wolnych miejsc w patternie** możesz upuścić sampel bezpośrednio na wybrany track. **Ctrl+Z** na liście lub w edytorze cofa przypisanie.
- Jeśli wybierzesz ten sam numer, który pusty track ma domyślnie, program pamięta wybór w bieżącej sesji. Po ponownym pobraniu urządzenie nie odróżnia takiego przypisania od domyślnego, dopóki track nie ma uderzeń ani innych zmian.

**Zaznaczanie patternów i tracków**

Kliknij w lewą lub prawą kolumnę w oknie **Patterny i tracki**. Możesz też zaznaczać tracki bezpośrednio na przyciskach 01–10 w **Pattern Editorze**. W stopce zobaczysz rodzaj i liczbę wybranych pozycji. Zwykłe kliknięcie wybiera jedną pozycję.

| Skrót | Działanie |
| --- | --- |
| Ctrl+klik | Dodaj lub odznacz wiersz. |
| Shift+klik | Wybierz zakres od początku zaznaczenia. |
| Ctrl+Shift+klik | Dodaj kolejny zakres. |
| Shift+↑/↓, Shift+Home/End | Zmień koniec zakresu. |
| Ctrl+A | Zaznacz wszystkie 16 patternów lub 10 tracków w aktywnej kolumnie. W edytorze wybierzesz tracki. |
| Ctrl+↑/↓ | Przesuń grupę o jedną pozycję, zachowując kolejność. Przy krawędzi cała grupa zostaje na miejscu. |
| Delete | Po potwierdzeniu wyczyść wybrane pozycje. Zawartość slotów z samplami pozostaje bez zmian. |
| Ctrl+Z | Cofnij operację na całej grupie. |

Przy wielu trackach edytujesz wspólnie uderzenia, przypisania sampla, przełączniki i parametry. Przy wielu patternach te same gesty zmieniają bieżący numer tracku w każdym z nich. Głośność, panorama i prędkość zmieniają się o tę samą wartość w granicach skali danego tracku. Prawy przycisk na kroku zmienia jego aktywność w całym wybranym patternie lub grupie patternów. Przeciągnięcie sampla na konkretny track wciąż zmienia tylko wskazany cel.

**Edycja patternu**

1. W **Patterny i tracki** (F4) możesz zmieniać rytm od razu na siatce obok nazw sampli. Kliknięcie pola pozostawia zamknięty edytor. Kliknij nazwę patternu, numer slotu lub nazwę sampla, żeby otworzyć **Pattern Editor**. Przywrócisz go również z **Widok** lub klawiszem **F8**. W edytorze strzałki ← → zmieniają pattern, a ↑ ↓ zmieniają track. **Zmień nazwę** przyjmuje do 32 znaków ASCII.
2. Na liście i w rzędzie **KROKI** edytora lewy przycisk dodaje lub usuwa uderzenie na tracku. Prawy pomija lub przywraca krok w całym patternie. Znak **×** oznacza pominięty krok. Przygaszone uderzenie wróci po włączeniu kroku. Przeciągnij wzdłuż wiersza, żeby zmienić kilka pól. Pierwsze pole wyznacza działanie dla całego gestu. **Ctrl+Z** cofa cały gest, również dla zaznaczonej grupy. Podczas odtwarzania kliknięcie pola nadal edytuje rytm. Pozycję odtwarzania zmienisz nad siatką, na osi z numerami kroków.
3. Kliknij **SLOT** i wybierz numer oraz nazwę sampla. Nowe przypisanie obejmuje zaznaczone tracki. Aby zobaczyć przypisane nagranie, rozwiń menu **▼** w lewym górnym rogu edytora i wybierz **Otwórz sampel 005 w Waveform**. Numer odpowiada wybranemu slotowi. Dla pustego slotu polecenie jest wyłączone. Zmiany samego nagrania słychać we wszystkich partiach korzystających z tego slotu.
4. Przeciągaj wartości głośności, panoramy i prędkości albo użyj kółka. Shift zwiększa precyzję. W trybie chromatycznym zobaczysz półtony. Mute wycisza, Loop zapętla sampel, Reverse odwraca kierunek odtwarzania. Motion włącza już zapisaną automatykę, która może zastąpić parametry tracku. Reverb zapisuje ustawienie pogłosu Volki. Odsłuch komputerowy pomija pogłos.
5. **Graj PTN** lub spacja w edytorze uruchamia i zatrzymuje odsłuch. **Ctrl+Z** cofa ostatnią zmianę bieżącego patternu. Każdy pattern ma historię do 64 zmian. Historia uwzględnia zamiany miejsc sampli.
6. Naciśnij **Ctrl+S**, aby zapisać wszystkie sample i patterny w jednym pliku na komputerze. Gwiazdka oznacza zmianę lub brak potwierdzenia zgodności z Volką. Aby wysłać zmienione patterny, kliknij **Wyślij do Volki** w Bibliotece. Możesz też kliknąć prawym przyciskiem nazwę patternu i wybrać **Wyślij zmienione patterny do Volki…**.

## Pliki na dysku i import do Biblioteki

Eksplorator pokazuje typ i rozmiar pliku na dysku w MB. Na wąskiej liście oba pola widać pod nazwą. Po imporcie kolumna **Rozmiar** w Bibliotece pokazuje, ile miejsca zajmuje przekonwertowany sampel. Po zmianie pliku w innym programie odśwież folder przyciskiem **↻**.

1. **F7** otwiera Eksplorator. Po lewej wybierz folder lub użyj **Folder…** (Ctrl+O). **↑** i Backspace przenoszą poziom wyżej. Przeciągnij pionową przegrodę, aby dać więcej miejsca folderom lub nazwom plików. Kliknięcie zwija lub przywraca drzewo. Program zapamiętuje folder, szerokość drzewa i jego zwinięcie. Powiększenie okna daje więcej miejsca na nazwy i kolejne wiersze przy stałym rozmiarze liter.
2. Kliknij plik, aby otworzyć go w Waveform. Dwuklik odtwarza. Oznaczenie **DYSK** wskazuje źródło, a gwiazdka oznacza niezapisane zmiany. Odsłuch jest monofoniczny, taki jak przy imporcie. Przesuń A i B, ustaw poziom i prędkość.
3. **Zapisz** lub **Ctrl+S** podczas edycji pliku pyta o nadpisanie oryginału. Nadpisanie zachowuje liczbę kanałów i częstotliwość źródła, ale usuwa dźwięk spoza A–B. Ponowna kompresja może pogorszyć jakość i usunąć dodatkowe metadane. Jeśli oryginał zmienił się na dysku, program zatrzyma zapis.
4. **WAV dla Volki…** lub **Ctrl+Shift+S** tworzy nowy plik WAV mono, PCM 16 bitów, 31 250 Hz. Zawiera przycięcie, prędkość i poziom. Edytor przełącza się na zapisaną kopię. Jeśli format źródła wymaga konwersji, zobaczysz ostrzeżenie nad falą.
5. W obu oknach **Ctrl+klik** dodaje lub odznacza pozycję. Aby wybrać zakres, kliknij pierwszy wiersz, a potem ostatni z **Shift**. **Shift+↑/↓** zmienia koniec zakresu, **Ctrl+Shift+klik** dodaje kolejny zakres. **Ctrl+A** wybiera wszystkie nagrania na liście, pomijając puste sloty.
6. Złap zaznaczoną grupę w Eksploratorze i upuść na slot Biblioteki. Pierwszy plik w kolejności listy trafi we wskazane miejsce. **Do biblioteki** lub **Insert** wypełnia wolne sloty od 000. Import automatycznie konwertuje dźwięk i uwzględnia bieżącą edycję. Przeciąganie z Eksploratora Windows korzysta z wersji na dysku. Bez otwartej biblioteki powstaje nowy zestaw z 16 pustymi patternami.
7. Przy zajętych slotach wybierasz raz dla całej grupy. **Pierwszy wolny slot** szuka kolejnych wolnych miejsc od wskazanego slotu. **Nadpisz sloty** zastępuje zajęte nagrania. **Pomiń** pomija pliki, które trafiłyby na zajęte pozycje. Po 199 każda opcja szuka wyłącznie wolnych miejsc od 000. Jeśli miejsc zabraknie, możesz zaakceptować mniejszą liczbę plików lub anulować import. **Esc** podczas konwersji przerywa import. Błąd jednego z plików pozostawia bibliotekę bez zmian.
8. Aby wyeksportować zaznaczenie do WAV, przeciągnij je z Biblioteki na listę plików lub na folder w drzewie Eksploratora VolcaDesk. Każdy sampel otrzyma osobny plik z numerem slotu i nazwą. Eksport uwzględnia przycięcie, prędkość i poziom. Gdy nazwa jest zajęta, program dopisuje **(2)**, **(3)** itd.
9. **Ctrl+↑/↓** przesuwa zaznaczone nagrania o jeden wiersz, zachowując odstępy. Przy krawędzi cała grupa zostaje na miejscu. W Bibliotece tracki podążają za samplami. W Eksploratorze zmieniasz kolejność odsłuchu i importu w danym folderze do końca sesji. Nazwy i położenie plików na dysku zostają bez zmian.
10. **Delete** wymaga potwierdzenia. W Bibliotece czyści zaznaczone sloty i pokazuje wcześniej, które patterny z nich korzystają. W Eksploratorze przenosi zaznaczone pliki z dysku do Kosza Windows. Sprawdź folder i nazwy plików. Cofnięcie wymaga dostępności plików w Koszu i przywraca wersję zapisaną na dysku. Zaimportowane sample zostają w Bibliotece.
11. Kliknij slot, żeby wrócić do edycji biblioteki. **Ctrl+S** w Bibliotece i **▼ → Zapisz bibliotekę** zapisują całą bibliotekę na komputerze. Edycja pliku na dysku pozostaje osobna. Wrócisz do niej, klikając ponownie plik w Eksploratorze. Program osobno pyta o niezapisane nagranie przy zmianie pliku i przy zamykaniu.

WAV mono PCM 16 bitów przy 31 250 Hz działa bez dodatkowych narzędzi. Inne pliki WAV oraz FLAC, MP3, AIFF, M4A, AAC, OGG, Opus i WMA wymagają narzędzi `ffmpeg.exe` i `ffprobe.exe` w PATH. Program korzysta z lokalnej instalacji FFmpeg. Otwiera pojedynczą ścieżkę audio o długości do 20 minut.

Rozmiar biblioteki jest liczony w MB z danych po konwersji. Możesz wstawić nagranie ponad limit i skrócić je w Waveform. Przekroczenie widać na dole obu list i na ekraniku. W tym stanie wysyłanie sampli i patternów jest zablokowane.

## Pierwsze pobranie

1. Zostaw pliki programu razem, w tym `VolcaDesk.exe` i `VolcaPort.exe`. Instalator i przenośny ZIP dla Windows x64 zawierają środowisko .NET 10. Moduł MIDI korzysta z systemowego .NET Framework 4.x z obsługą x86.
2. Podłącz włączoną volca sample 2 kablem USB z transmisją danych. Pozostałe urządzenia MIDI mogą zostać podłączone.
3. Uruchom `VolcaDesk.exe` i sprawdź, czy na środku paska ekranika widzisz szare logo **VDESK**. Na dole **VOLCA PODŁĄCZONA** oznacza wykrycie urządzenia przez USB. Kliknij **Pobierz bibliotekę** w pustym oknie **Patterny i tracki** albo **Biblioteka**. Możesz również nacisnąć Enter w jednym z tych okien, wybrać **▼ → Pobierz bibliotekę** lub użyć Ctrl+D. Program sam wybiera parę portów volca sample. Przez OUT pyta o dane, przez IN odbiera odpowiedź.
4. Poczekaj na 100%. Oba okna pokazują stan wspólnego pobierania. W każdym możesz anulować odbiór lub ponowić próbę po błędzie połączenia. Procent pokazuje liczbę zakończonych slotów i patternów. Duże sample trwają dłużej. Domyślnie program pobiera każdy sampel raz, od pierwszej próbki dźwięku.
5. Po odbiorze zobaczysz patterny z trackami i bibliotekę sampli. **▼ → Zapisz bibliotekę**, **Zapisz** w Waveform dla slotu oraz **Ctrl+S** w Bibliotece zapisują całą bibliotekę. Jeśli nie ma jeszcze powiązanego pliku, wybierz nową nazwę. Przy kolejnych zapisach program aktualizuje bieżący plik. **Zapisz jako…** (Ctrl+Shift+S) tworzy osobny plik i ustawia go jako cel kolejnych zapisów.

Przed aktualizacją program sprawdza poprzednią zawartość biblioteki. Zmienia dane sampli w tymczasowej kopii archiwum, zachowuje autorów i komentarze, weryfikuje wynik i podmienia plik. Jedna poprzednia wersja pozostaje obok z końcówką `.vdesk.bak`. Aby ją otworzyć w Librarianie, skopiuj ją pod nową nazwą z rozszerzeniem `.vlcspllib`. Po konflikcie, braku miejsca albo błędzie dysku użyj **Zapisz jako…**. Biblioteka pozostaje w pamięci.

## Stan biblioteki

Przy starcie bez instrumentu na dolnym pasku widać **BRAK WYKRYTEJ VOLKI**. Po wykryciu przez USB pojawi się **VOLCA PODŁĄCZONA**. Jeśli odłączysz instrument, zobaczysz **UTRACONO POŁĄCZENIE**. Możesz wrócić do tego samego gniazda lub wybrać inne. Po wykryciu Volki kliknij **Pobierz bibliotekę**, gdy chcesz odczytać ją ponownie. Samo podłączenie nie zmienia lokalnej biblioteki. Po załadowaniu biblioteki po prawej pojawi się informacja o jej zapisie na komputerze. Najedź na nią, aby sprawdzić, czy zmiany wysłano do Volki.

| Plik na komputerze | Stan względem Volki | Co to znaczy |
| --- | --- | --- |
| Niezapisany | Zgodne z Volką | Po pobraniu brak potwierdzonego pliku albo cofnięto zmiany już zapisane na dysku. |
| Zapisany | Zgodne z Volką | Plik odpowiada ostatniemu odczytowi instrumentu z uwzględnieniem późniejszych potwierdzonych zapisów. |
| Niezapisany | * Niewysłane do Volki | W pamięci programu są lokalne zmiany. Zapisz je przez Ctrl+S. |
| Zapisany | * Niewysłane do Volki | Plik jest zapisany. Program nie potwierdził zgodności wszystkich oznaczonych pozycji z Volką. |
| Zapisany lub niezapisany | Biblioteka lokalna | Program nie ma pełnego odczytu Volki ani potwierdzonych zmian z tej sesji. |
| Zapisany lub niezapisany | Wysłano zmiany | Program potwierdził wysłane pozycje. Pozostałe sloty i patterny mogą różnić się od pliku. |

Gwiazdka przy slocie lub patternie oznacza różnicę względem ostatniego potwierdzonego stanu albo brak potwierdzenia. Po otwarciu pliku bez wcześniejszego pobrania program może jeszcze nie znać zawartości Volki. Jeśli po wysyłce zabrakło odpowiedzi, instrument mógł zapisać daną pozycję. Aby to sprawdzić, zapisz lokalne zmiany w osobnym pliku i pobierz bibliotekę ponownie.

## Wysyłanie zmian do Volki

**Przed wysyłką zapisz osobną kopię biblioteki.** Zapis zmienia pamięć instrumentu. Jeśli otwierasz plik z dysku bez wcześniejszego pobrania biblioteki, sprawdź numery slotów. Wysłany sampel może zastąpić inne nagranie w tym samym slocie.

Okno potwierdzenia korzysta z wybranej skórki. **Anuluj** jest po lewej i ma początkowy fokus. Dopóki go nie zmienisz, Enter anuluje wysyłkę. Esc i krzyżyk zamykają pytanie bez wysłania danych. Przy braku instrumentu pojawi się „Podłącz Volkę”. Jeśli program wykryje kilka urządzeń Volca, odłącz pozostałe przed ponowną próbą.

1. Zatrzymaj sekwencer. Kliknij **Wyślij do Volki** w Bibliotece. Przycisk działa także po zmianie samego patternu. Pozostaje szary, gdy nie ma zmian względem Volki, trwa inna operacja lub biblioteka przekracza limit.
2. Przeczytaj numery pozycji w oknie potwierdzenia. Wysyłka obejmuje wszystkie zmienione pozycje z wybranej listy. Osobno zaznaczone są te, które zostaną wyczyszczone. **Delete** w lewej kolumnie czyści wybrane patterny, a w prawej wyłącznie zaznaczone tracki. Zmienia bibliotekę w pamięci komputera. Dopiero wysłanie patternów zmienia zawartość instrumentu.
3. Jeśli zmieniły się zarówno sample, jak i patterny, wybierz **Wyślij wszystko**, żeby zatwierdzić obie listy razem. VolcaDesk najpierw sprawdzi wszystkie wymienione pozycje, potem zapisze sample, a na końcu patterny. Pozostałe pozycje w pamięci Volki pozostaną bez zmian. Możesz też wybrać **Wyślij sample** lub **Wyślij patterny**. Do czasu wysłania sampli patterny mogą brzmieć inaczej.
4. Nie wyłączaj zasilania ani USB w trakcie zapisu. Esc zatrzymuje wysyłkę po bieżącej pozycji. Program sprawdza odpowiedź Volki i ponownie odczytuje każdą zapisaną pozycję. Przy błędzie zatrzymuje się i zachowuje lokalną bibliotekę. Wcześniejsze zapisy pozostają w Volce. Jeśli po pobraniu wskazana pozycja zmieniła się na instrumencie, zapisz zmiany lokalnie i pobierz bibliotekę ponownie.

### Gdy Windows nadal restartuje USB

Spójrz na stopkę Biblioteki obok przycisku wysyłki. **TRWA RESTART USB** oznacza, że Windows jeszcze nie zakończył polecenia. **WINDOWS ZWALNIA MIDI** oznacza oczekiwanie na poprzedni moduł MIDI. Po ponownym otwarciu pliku VolcaDesk też sprawdza, czy stary moduł jeszcze działa.

Kliknij **Ponów wysyłkę**. Podczas oczekiwania zobaczysz odliczanie do 30 sekund. **Anuluj czekanie** lub **Esc** przerywa oczekiwanie w aplikacji. System nadal może kończyć zlecony restart. Gdy port się zwolni, a Volca wróci, ponownie sprawdź i potwierdź listę zmian. Jeśli czas upłynie, możesz spróbować jeszcze raz. Program zachowa gwiazdki przy niepotwierdzonych pozycjach. Sam powrót USB nie wysyła danych.

### Gdy port się otwiera, ale Volca milczy

Po 2,2 s bez żadnego bajtu odpowiedzi VolcaDesk raz ponawia pytanie o model na tej samej parze portów. Jeśli połączenie nadal nie działa, komunikat wysyłki wskazuje etap, kod SysEx i liczbę bajtów. **Identyfikacja Volki • SysEx 50 • Odebrano 0 B** oznacza, że instrument nie potwierdził modelu. Żaden zapis jeszcze się nie rozpoczął. Jeśli brakuje potwierdzenia po rozpoczęciu zapisu, zachowaj kopię na dysku i sprawdź wskazany slot przed ponowieniem. Program nie powtarza samoczynnie zapisu.

## Paski zajętości

- **VOLCA** pokazuje rozmiar nagrań z ostatniego odczytu w MB. Procent i wypełnienie paska wynikają z liczników sektorów przesłanych przez instrument. Pamięć fizyczna zależy także od rozmieszczenia danych w sektorach, więc procent może różnić się od proporcji MB. Przy braku liczników **VOLCA AUDIO** pokazuje zajętość obliczoną z samych nagrań. Bez danych z urządzenia pojawia się „brak odczytu”.
- **BIBLIOTEKA** pokazuje rozmiar nagrań po konwersji i edycji na komputerze. Limit programu wynosi **8,125 MB** (8 125 000 bajtów). Wynika z [nominalnej pojemności KORG](https://www.korg.com/meen/products/dj/volca_sample2/specifications.php) dla mono PCM 16 bitów przy 31 250 Hz. Zmiana prędkości odsłuchu slotu nie zmniejsza liczby przechowywanych próbek. Przytnij nagranie lub ponownie zaimportuj je z ustawioną prędkością.
- Po przekroczeniu limitu pasek zmienia kolor. Ekranik i obie listy podają nadmiar w MB. Program sprawdza dokładną liczbę bajtów, nawet gdy zaokrąglone wartości na ekranie wyglądają tak samo. Dla różnicy poniżej 0,001 MB pokazuje dodatkowe cyfry.
- Duży procent po lewej dotyczy postępu bieżącego transferu.

## Jak rozpoznać zapisaną kopię

Po zapisie VolcaDesk pamięta ostatni plik osobno dla każdej biblioteki. Przy następnym pobraniu tej samej biblioteki otwiera plik i sprawdza jego zawartość. Gdy wyświetli **BIBLIOTEKA ZAPISANA LOKALNIE**, możesz zamknąć program bez ponownego zapisywania. Ścieżkę pliku zobaczysz po najechaniu na **Zapisz bibliotekę**.

Jeśli pod zapamiętaną ścieżką jest poprawny plik z inną zawartością, pojawi się porównanie. Wartości przed strzałką odnoszą się do pliku na komputerze, a po strzałce do Volki. Sprawdź zwłaszcza pozycje **Tylko w pliku**. Po nadpisaniu pozostaną w kopii zapasowej.

- **Zapisz kopię** tworzy nowy plik z pobranej wersji. Oryginał pozostaje na miejscu.
- **Nadpisz oryginał** zastępuje pokazany plik wersją z Volki. Poprzedni plik trafia do jednej rotacyjnej kopii `.vdesk.bak`. Jeśli plik zmienił się podczas porównania, program przerwie zapis.
- **Nic nie rób**, Esc lub zamknięcie monitu pozostawia pobraną bibliotekę w pamięci jako niezapisaną lokalnie. Późniejsze Ctrl+S zapyta o nowy plik.

Żadna z tych opcji nie zapisuje danych na instrumencie. Porównanie korzysta z historii konkretnej zawartości biblioteki. Po pobraniu nowej, nierozpoznanej wersji program nie zgaduje, który lokalny plik mógłby jej odpowiadać. Przy pliku uszkodzonym lub niedostępnym nie proponuje nadpisania.

Porównanie obejmuje 200 slotów i 16 patternów. Dla zajętych slotów sprawdzane są dźwięk, nazwa do 24 bajtów ASCII, poziom i szybkość. Komentarze, autorzy i dłuższe końcówki nazw z Librariana pozostają w oryginalnym pliku. Zmiana biblioteki, brak pliku, błąd odczytu lub niezgodność oznaczają **BIBLIOTEKA NIEZAPISANA LOKALNIE**, dopóki nie zapiszesz nowej kopii.

Ścieżki są przechowywane w profilu Windows w `%LOCALAPPDATA%\VolcaDesk\banks`. Nazwa wpisu pochodzi z zawartości biblioteki. VolcaDesk nie zapisuje ścieżki w instrumencie ani w samplu 000.

## Odsłuch sampli i patternów

Wybierz wiersz i naciśnij **Play** albo kliknij go dwukrotnie. **SMP** wybiera sampel z Biblioteki. **PTN** przełącza na wszystkie partie wybranego patternu. Podczas grania kliknięcie innego wiersza przełącza odsłuch. Kliknięcie nazwy sampla lub numeru slotu na tracku otwiera Pattern Editor. Podczas gry patternu możesz zmienić wybrany track bez przerywania rytmu.

- Pod ekranikiem są kolejno poprzednia pozycja, odtwarzanie od początku lub wznowienie pauzy, pauza, stop i następna pozycja. Skróty to **Z, X, C, V, B**. **Spacja** uruchamia lub wstrzymuje odsłuch. **Enter** w oknie listy uruchamia wybraną pozycję.
- Przeciągnij pasek pod wyświetlaczem, żeby przewinąć. **VOL** reguluje tylko odsłuch w VolcaDesk. Program korzysta z domyślnego wyjścia audio Windows. **Esc** na ekraniku zatrzymuje odsłuch i przywraca status biblioteki.
- W trybie **SMP** kliknij przycisk pod SMP i PTN. Puste sloty są pomijane.

| Tryb Biblioteki | Co usłyszysz |
| --- | --- |
| Jeden sampel | Wybrany sampel raz. To ustawienie początkowe. |
| Do końca listy | Kolejne zajęte sloty od wybranego do ostatniego. |
| Pętla sampla | Powtarzanie wybranego sampla. |
| Pętla listy | Po ostatnim slocie powrót do pierwszego zajętego. |
| Shuffle | Wybrany sampel, potem pozostałe w losowej kolejności. Każdy zajęty slot zagra raz. |
| Shuffle Repeat | Po każdej rundzie nowa kolejność. Przy co najmniej dwóch samplach ostatni z poprzedniej rundy nie otworzy następnej. |

W trybie **PTN** przycisk **Pętla PTN** przełącza między powtarzaniem a jednym przebiegiem. Obróć pokrętło **TEMPO** przeciągając w pionie lub poziomie albo kręcąc kółkiem myszy. Zakres to 40–240 BPM. Podwójne kliknięcie przywraca 120 BPM. Czerwona dioda pulsuje co ćwierćnutę, a ramka na siatce wskazuje bieżący krok. Najedź na **TEMPO**, aby sprawdzić wartość na głównym ekranie bez zmiany tempa. Podczas regulacji widzisz aktualne BPM. Po 1,5 sekundy wraca zwykły odczyt. W trakcie transferu procenty zostają na ekranie, a wartość BPM pojawia się pod nimi.

Patterny grają z pamięci komputera. Podgląd obejmuje dziesięć partii, aktywne kroki, wyciszenia, poziom, panoramę, kierunek, pętlę i przybliżone ustawienia próbki. Różnice względem instrumentu mogą wynikać z krzywych szybkości i obwiedni. Odsłuch uwzględnia wybrane parametry Motion na początku kroku. Pomija pogłos, Hi Cut, obwiednię wysokości i płynne przejścia Motion. Tempo dotyczy odsłuchu i nie jest wysyłane do Volki.

## Waveform i diagnostyka nagrania

Naciśnij **F6** lub wybierz **▼ → Widok → Waveform**. Panel startuje zamknięty. Później wraca w ostatnim zapisanym układzie.

1. Wybierz zajęty slot w Bibliotece albo w menu **▼** edytora patternów wybierz **Otwórz sampel … w Waveform**. Wykres przedstawia cały oryginalny sygnał PCM z pobrania lub importu. Poziom szczytowy dotyczy całego nagrania przed zmianą głośności. Oś czasu pokazuje czas przy oryginalnej szybkości.
2. Przeciągnij kursor po fali. Im szybciej przesuwasz mysz, tym szybciej słyszysz ten fragment. Przeciąganie w lewo gra od tyłu. Puszczenie przywraca wcześniejszy stan odtwarzania w wybranym miejscu. Kółko zmienia powiększenie przy wskaźniku. Na powiększonej fali **Shift + kółko** przewija wykres w lewo i w prawo. Po najechaniu na wykres zobaczysz podpowiedź. Przycisk **−** oddala wykres, **+** go przybliża.
3. Aby zapisać osobny plik, kliknij prawym przyciskiem myszy zajęty slot w **Bibliotece** i wybierz **Eksportuj do WAV…**. Działa to również przy zamkniętym Waveform. Domyślnie otrzymasz fragment A–B jako 16-bitowy PCM mono 31 250 Hz z ustawioną prędkością i poziomem. Do diagnostyki w polu typu pliku wybierz **WAV źródłowy A–B** bez zmian głośności i prędkości.

### Edycja sampla

- Przeciągnij uchwyty **A** i **B**. Ciemniejsze fragmenty poza nimi są pomijane podczas odsłuchu i zapisu biblioteki. Na polach **Start** i **Koniec** możesz też użyć kółka. Przytrzymanie Shift spowalnia przeciąganie pól i uchwytów oraz regulację kółkiem na polach czterokrotnie. Dla dokładniejszych cięć najpierw powiększ wykres.
- Przeciągaj pola **Prędkość** i **Poziom** lub użyj kółka. Szybkość zmienia też wysokość dźwięku. Poziom dotyczy danego sampla, a suwak **VOL** reguluje tylko odsłuch całej aplikacji.
- Dwuklik pola przywraca jego wartość z pobrania lub importu. **Cofnij** lub **Ctrl+Z** w Waveform cofa ostatnią zmianę wybranego sampla. **Reset** przywraca ten sampel w całości. Oryginał i historia cofania są dostępne do zastąpienia lub usunięcia sampla, kolejnego udanego pobrania albo zamknięcia programu.
- Zmiany słychać także w patternach używających tego slotu. **Zapisz** uwzględnia wszystkie zmienione sample, ich przycięcie, prędkość i poziom.
- Trzymaj **Shift** przy przeciąganiu pól prędkości i poziomu, TEMPO, VOL, kursora i pasków list, żeby dziesięciokrotnie spowolnić ruch. Możesz wcisnąć i puścić Shift w trakcie gestu. Kółko przy pokrętle zmienia tempo o 5 BPM, z Shiftem o 1 BPM. Na VOL zmiana wynosi odpowiednio 3 i 1 punkt procentowy.

### Kursor patternu

**CYKL** pokazuje czas jednego pełnego przejścia przez aktywne kroki w aktualnym tempie. Dla 16 kroków przy 120 BPM są to 2 sekundy, a przy 60 BPM są to 4 sekundy. Każdy pominięty krok skraca cykl o czas jednej szesnastki. Zmiana prędkości pojedynczego sampla wpływa na czas jego brzmienia, a rytm kroków nadal zależy od pokrętła **TEMPO**.

Wybierz pattern, żeby zobaczyć miks jednego przebiegu przy bieżącym BPM. Przeciągnij kursor po fali, po pasku postępu albo po numerach kroków nad siatką. Na siatce możesz też złapać samą linię. Pominięte kroki nie wydłużają odsłuchu. Aby zmienić dźwięk pojedynczej partii, kliknij jej nazwę lub numer slotu.

Aby zapisać jeden cykl patternu, kliknij jego nazwę prawym przyciskiem i wybierz **Eksportuj do WAV…**. Możesz to zrobić na liście patternów, w Pattern Editorze lub nad wykresem w Waveform. W obu edytorach ta opcja jest także w menu **▼**. Na liście możesz wyeksportować inny pattern niż ten, którego słuchasz, również przy zamkniętym Waveform. Plik zawiera miks stereo 48 kHz, PCM 16 bitów w aktualnym tempie. Do eksportu potrzebny jest co najmniej jeden aktywny krok.

## Okna i menu Widok

W menu **▼ → Widok** znak **✓** wskazuje każdy widoczny panel, także zwinięty do paska. Wybierz zaznaczoną nazwę, żeby zamknąć panel tak jak krzyżykiem. Ponowny wybór przywraca rozwinięte okno. Skróty F2, F4, F5, F6, F7 i F8 nadal otwierają lub przywołują odpowiedni panel.

Przy pierwszym uruchomieniu **Eksplorator** jest po lewej. **Biblioteka** jest otwarta tuż pod odtwarzaczem i ma jego szerokość. **Patterny i tracki** są otwarte po prawej. Pod Eksploratorem i Biblioteką jest miejsce na **Waveform**. Panel otworzy się po wybraniu nagrania z dysku lub zajętego slotu w Bibliotece. Pusty slot i samo pobranie biblioteki pozostawiają go zamkniętym. Wybór patternu otwiera **Pattern Editor** pod prawą kolumną. Strzałki nadal zmieniają wybór na liście.

**Widok → Układ początkowy** przywraca ten układ i chowa oba edytory oraz Konsolę. Zachowuje bieżącą bibliotekę i skórkę. Na wąskim ekranie okna mogą utworzyć dwie kolumny. Konsola jest początkowo ukryta. Wybierz **Widok → Konsola** albo naciśnij **F5**, by zobaczyć także wcześniejsze wpisy. Przy zamykaniu program zapisuje w `%LOCALAPPDATA%\VolcaDesk\layout.json` skórkę, położenie, wielkość, widoczność i zwinięcie paneli, tempo oraz głośność. Biblioteka nie trafia do ustawień.

Po aktualizacji z wersji sprzed 0.2.23 program raz pokaże obie listy. Poprzedni domyślny układ zmieni się na nowy. Okna ustawione ręcznie zachowają swoje położenie. Przy kolejnych uruchomieniach wróci ostatnio zapisany układ, również jeśli zamkniesz któryś z paneli.

W **Alt+Tab** i na pasku zadań cały zestaw reprezentuje główne okno z logo **VDESK**. Po zwinięciu panelu lub przesunięciu jego paska aktywne jest ponownie okno z ekranikiem. Kliknięcie ikony VDESK na pasku zadań przywraca otwarte panele razem z ekranikiem, również przy pierwszym przełączeniu po starcie programu. Minimalizacja w Windows obejmuje cały zestaw. Zamknięte panele pozostają ukryte, a zwinięte zachowują postać paska.

Złap pasek tytułu, żeby przesunąć okno. Przeciągnij je blisko krawędzi sąsiedniego okna z dowolnej strony. Gdy krawędzie się połączą, przesunięcie głównego ekranika zabierze cały zestaw. Eksplorator, Konsolę, Patterny i tracki, Bibliotekę oraz Waveform można w każdej chwili odczepić, przenieść osobno i przypiąć gdzie indziej. Shift podczas przeciągania wyłącza przyciąganie.

- Przeciągnij wspólną pionową granicę, żeby poszerzyć jedną kolumnę kosztem drugiej. Na przykład gdy rozszerzasz Eksplorator w prawo, ekranik i Biblioteka zwężają się razem. Tak samo działa granica z Patternami i Waveform. Shift pozwala zmienić rozmiar tylko jednego okna.
- Złap górny, dolny, lewy lub prawy zewnętrzny brzeg zestawu. Wszystkie okna stykające się wzdłuż tej linii zmienią rozmiar razem, nawet jeśli mają różne wymiary. Na przykład dół Waveform i Pattern Editora przesuniesz jednym ruchem. Róg steruje obiema krawędziami. Gdy ekranik osiągnie limit wysokości, dalszy ruch wspólnego brzegu przejmie przypięte do niego od góry lub dołu okno tej samej szerokości.
- Złap dół ekranika albo górę przypiętej pod nim Biblioteki. Przeciągnięcie w górę daje więcej miejsca Bibliotece, a w dół powiększa ekranik do wysokości wynikającej z jego szerokości. Przy maksymalnej wysokości możesz zacząć od ruchu w górę. Ta sama zasada działa przy każdej poziomej granicy. Jeśli pod kilkoma oknami jest szeroki Waveform, jego górna krawędź zmienia wysokość wszystkich okien, których dotyka.
- Przeciągnij krawędź lub róg, aby zmienić rozmiar. Ctrl z plusem lub minusem skaluje aktywne okno. Przy obu sposobach przyciąganie wyrównuje krawędzie do pobliskich okien oraz brzegu pulpitu. Przytrzymaj Shift, aby je wyłączyć.
- Ekranik możesz poszerzyć bez zwiększania wysokości. Przy rozciąganiu w pionie okno zatrzyma się, zanim powstaną puste pasy. Przy zwężaniu bokiem automatycznie obniży się, jeśli będzie zbyt wysokie.
- **Dolna kreska** w głównym oknie minimalizuje cały program do paska zadań. **Górna kreska** w Konsoli, Patternach i Bibliotece zwija tylko ten panel do paska tytułu. Przycisk **+** przywraca poprzedni rozmiar. Pasek nadal można przesuwać i przypinać.
- Kliknij **▼** w lewym górnym rogu ekranika lub użyj **Alt+B**. W menu znajdziesz pobieranie, zapis, **Widok** i **Kolorystykę**. **Alt+W** rozwija od razu **Widok**. Możesz tu otwierać i zamykać panele **Konsola** (F5), **Patterny i tracki** (F4), **Biblioteka** (F2), **Waveform** (F6), **Eksplorator** (F7) i **Pattern Editor** (F8). **Ułóż okna** (Ctrl+0) układa pięć podstawowych okien i uwzględnia otwarte okna Waveform i Pattern Editor. Biblioteka trafia pod odtwarzacz, a Konsola pod Patterny.
- **×** na ekraniku zamyka program. Jeśli biblioteka jest niezapisana, możesz wybrać **Zapisz**, **Nie zapisuj** albo **Anuluj**. Przy pierwszym zapisie wskaż nowy plik. Program zamknie się dopiero po sprawdzeniu kopii. Anulowanie wyboru pliku lub błąd zapisu pozostawia bibliotekę w pamięci.
- Bez biblioteki lub po potwierdzeniu zgodnej kopii program zamyka się bez pytania. Działa to również po ponownym uruchomieniu programu i pobraniu tej samej biblioteki. **×** w panelu pomocniczym ukrywa tylko ten panel.

W **▼ → Kolorystyka** porównasz skórki **Klasyczna**, **A · Jasna Volca**, **B · Studio** i **Winamp**. Winamp ma granatową obudowę, złote paski i zielony wyświetlacz. Pierwszy start korzysta z wersji klasycznej. Wybór skórki obejmuje wszystkie okna i kolejne uruchomienia.

Wybierz jeden z 16 zapisanych patternów kliknięciem, strzałkami lub kółkiem myszy. Po prawej zobaczysz 10 tracków, numery slotów i siatkę 16 kroków. Klikaj pola lewym przyciskiem, żeby zmieniać uderzenia. Prawym pomijasz lub przywracasz krok dla całego patternu. Znak × w nagłówku wskazuje pominięty krok. Kliknięcie nazwy sampla lub numeru slotu otwiera Pattern Editor i wskazuje przypisane nagranie w Bibliotece. Dopiero wysyłka zmienia dane w instrumencie.

Biblioteka pokazuje 200 slotów od 000 do 199. Kliknij zajęty wiersz, żeby wybrać sampel. Listy Biblioteki i Konsoli przewiniesz kółkiem, suwakiem lub klawiszami Home, End, PgUp i PgDn.

## Kolejne pobranie i zwalnianie MIDI

Po udanym pobraniu program pozostawia porty MIDI otwarte. Możesz ponownie wybrać **Pobierz bibliotekę** bez przepinania przewodu. VolcaDesk sprawdzi model i kanał, po czym odczyta bibliotekę od początku na tej samej parze portów. Jeżeli chcesz zachować pierwszą bibliotekę na dysku, zapisz ją przed ponowieniem.

Aby oddać porty innemu programowi, np. REAPER-owi, zapisz potrzebną kopię i zamknij VolcaDesk. Zamknięcie samej Konsoli, Biblioteki lub okna patternów zachowuje połączenie. Program zwalnia porty również po wykryciu odłączenia USB, przerwaniu lub błędzie transferu. W czasie zwalniania widać **ZWALNIANIE MIDI**.

Jeśli po ponownym otwarciu MIDI Windows nadal nie widzi instrumentu, może być potrzebne przepięcie kabla USB.

Jeśli nie ma biblioteki ani nagrania z dysku, Enter na ekraniku uruchamia odbiór. Gdy biblioteka jest w pamięci, do ponownego pobrania służy Ctrl+D. Wybierz **▼ → Anuluj pobieranie** lub naciśnij Esc, aby przerwać odbiór. Przy szybkim ponowieniu możesz zobaczyć **ZWALNIANIE MIDI**. Pobieranie ruszy po zamknięciu poprzedniej sesji. Esc przerywa także oczekiwanie. W razie niepowodzenia kolejnego pobrania poprzednia kompletna biblioteka pozostaje w pamięci.

Przed otwarciem portu program sprawdza, czy Windows rozpoznaje Volkę na USB. Podczas łączenia limit braku postępu wynosi około 5,5 s. Zablokowana lista MIDI dostaje dodatkowe 2,5 s. Na starszy proces VolcaPort program czeka około 2,5 s. Przy zablokowanym starcie MIDI program nie resetuje USB samoczynnie. Limit braku postępu w trakcie samego odbioru danych wynosi 90 s.

## Gdy połączenie znika

Jeżeli wysyłka zatrzyma się przed zapisem, sprawdź stopkę ekranika. **USB OK • BŁĄD MIDI** oznacza, że Windows wykrył urządzenie USB, ale MIDI nie jest gotowe. Samo przekroczenie czasu otwierania portów nie uruchamia automatycznego restartu USB. Gdy program rozpozna wspólny hub, może zapytać o jego restart i pokazać wykryte urządzenia oraz aplikacje. **Spróbuj ponownie** pozostawia USB podłączone. Gdy poprzedni moduł MIDI nadal się zamyka, poczekaj na zwolnienie portu.

Po naprawie ponownie potwierdź zakres wysyłki. Lokalna biblioteka pozostaje otwarta. Jeśli program rozpoczął zapis, pokaże stan potwierdzonych pozycji i zatrzyma wysyłkę przy błędzie. Nie ponowi takiego zapisu samodzielnie.

Odzyskiwanie połączenia uruchamia się po błędzie komunikacji przy pobieraniu. Samo wykrycie błędu USB w tle aktualizuje stan na ekraniku. Podczas odbioru możesz wybrać **Anuluj**. Błąd danych lub odpowiedź zajętego sekwencera nie uruchamia restartu USB.

**Pierwsze pobranie i zablokowana lista MIDI.** Gdy Windows nie kończy otwierania MIDI, a Volka korzysta ze wspólnego huba, po pierwszym przekroczeniu czasu możesz od razu zobaczyć listę urządzeń i aplikacji. Nie trzeba czekać na błąd USB 43. Restart huba wymaga decyzji **Restartuj cały hub**. **Spróbuj ponownie** nie odłącza USB. Jeśli Windows nadal trzyma proces, kolejna sesja MIDI może się rozpocząć dopiero po jego zwolnieniu. W przypadku innych błędów komunikacji obowiązują poniższe kroki.

1. **Porty MIDI Volki.** Program zamyka własną sesję MIDI i otwiera ponownie wejście i wyjście Volki. Po przerwaniu odczytu zaczyna od początku. Biblioteka w pamięci zmieni się dopiero po odebraniu całości.
2. **Urządzenie Volki.** Jeśli to nie wystarczy, VolcaDesk prosi Windows o [restart tylko urządzenia USB Volki](https://learn.microsoft.com/en-us/windows-hardware/drivers/devtest/pnputil-command-syntax#restart-device) i ponawia pobieranie. Na ekraniku i w Konsoli pojawi się informacja o przerwie w MIDI Volki oraz nazwy programów, jeśli Windows je wskaże. [USB volca sample 2](https://www.korg.com/us/products/dj/volca_sample2/index.php) obsługuje również sterowanie i synchronizację z DAW.
3. **Hub USB.** Jeśli połączenie nadal nie działa i uda się ustalić właściwy zewnętrzny hub, program sprawdzi wszystkie jego urządzenia. Gdy jest na nim tylko Volka, zleci restart huba automatycznie. Jeśli są też inne urządzenia, przed restartem zobaczysz jedno pytanie.

VolcaDesk pozostawia inne programy otwarte. Po restarcie USB może być potrzebny ponowny wybór portu MIDI w DAW. Windows może niezależnie poprosić o zgodę administratora. Odmowa kończy próbę. Każdy restart jest zlecany najwyżej raz w ramach jednego pobierania. Podczas naprawy kliknij **Przerwij naprawę** w pustym panelu lub w menu albo naciśnij **Esc**. Windows może nadal kończyć zlecony restart. Po 5 s oczekiwania na restart możesz ponowić sam odczyt MIDI. Program nie zleci kolejnego restartu, dopóki trwa poprzedni. Etap naprawy USB ma limit 12 s, z osobnym czasem na odpowiedź na pytanie o wspólny hub. Wynik znajdziesz w Konsoli (F5).

### Gdy na hubie są też inne urządzenia

W ostrzeżeniu zobaczysz urządzenia według gniazd, także za kolejnym hubem. Przy każdym znajdziesz potwierdzone połączenia MIDI i aktywne sesje audio. Windows MIDI Services i systemowe sesje dźwięku mogą nie pokazać wszystkich programów, zwłaszcza korzystających ze starszego sterownika lub bezpośrednio z USB. Brak nazwy programu nie daje pewności, że urządzenie jest wolne.

- **Spróbuj ponownie** to domyślny wybór. Powtarza pobieranie bez kolejnego resetu USB.
- **Restartuj cały hub** na chwilę rozłączy także pozostałe urządzenia. Zapisz pracę i bezpiecznie odłącz dyski. VolcaDesk sprawdzi listę ponownie. Jeśli w międzyczasie coś podłączono lub odłączono, przerwie próbę. Pobieranie uruchomisz ponownie przez Ctrl+D.
- **Anuluj** kończy próbę i zachowuje ostatnią kompletną bibliotekę.

VolcaDesk pamięta gniazdo rozpoznanej Volki do zamknięcia programu. Jeśli Windows zamiast Volki zgłosi w tym samym gnieździe błąd deskryptora z kodem 43, program może przejść do sprawdzenia huba. Nie wysyła polecenia restartu do nieznanego urządzenia. Błąd innego gniazda sam nie uruchamia naprawy. Przy kilku Volkach, niepewnej identyfikacji celu lub niepełnej liście gniazd program pomija odpowiedni restart.

Sekcja **Zasilanie huba** w ostrzeżeniu wyjaśnia, czy hub steruje zasilaniem wszystkich gniazd wspólnie. W takim przypadku fizyczne odcięcie zasilania portu przez hub wymaga wyłączenia zasilania całego huba. Restart w Windows może nie odciąć zasilania. Aby ograniczyć przerwę do Volki, możesz przepiąć tylko jej przewód.

### Pozostałe wskazówki

- Brak USB. Sprawdź zasilanie i kabel. Po podłączeniu poczekaj na napis **VOLCA PODŁĄCZONA**.
- Brak portu MIDI. Uruchom program w zwykłej sesji pulpitu Windows. System może pokazywać USB, zanim udostępni porty. Przy kolejnej próbie program od nowa wyszukuje urządzenie.
- Port zajęty. Zwolnij port Volki w innych aplikacjach. Nie zmieniaj innych instrumentów ani ustawień audio.
- **Windows nie zwrócił listy wejść MIDI** oznacza zatrzymanie przed otwarciem portu i zapytaniem o model. **USB OK • BŁĄD MIDI** oznacza, że Windows wykrył Volkę na USB, ale ostatnia próba przekroczyła limit czasu lub port był zajęty. W Windows 11 od wersji 24H2 warto sprawdzić [komunikat KORG o zgodności sterownika z Windows MIDI Services](https://www.korg.com/us/news/2026/0312/).
- Przy **WINDOWS ZWALNIA MIDI** możesz nadal korzystać z lokalnej biblioteki. Program po 8,5 s bez odpowiedzi przy otwieraniu portu żąda zakończenia własnego modułu. Jeśli Windows nadal trzyma proces, kolejne kliknięcia nie uruchamiają następnego. Przy długim oczekiwaniu pojawi się **MIDI ZABLOKOWANE** ze wskazówką. Po komunikacie **MOŻNA PONOWIĆ** wybierz **Spróbuj ponownie**. Nowy odczyt sprawdzi, czy instrument odpowiada.
- Timeout. Odczekaj kilka sekund i ponów ręcznie. VolcaDesk próbuje otworzyć sesję maksymalnie trzy razy przed identyfikacją. Po zerwaniu połączenia kolejny odczyt zawsze zaczyna się od początku.
- Jeżeli mimo wykrycia USB wraca **TIMEOUT MIDI** lub **ZWALNIANIE MIDI**, zaczekaj na zakończenie próby. Zostaw Volkę włączoną, odłącz i podłącz sam kabel USB. Po powrocie **VOLCA PODŁĄCZONA** kliknij pobieranie jeden raz i pozwól programowi ponowić identyfikację. W teście 0.2.4 pomogło nawet krótkie przepięcie. Problem może wrócić przy kolejnym pobraniu.
- Przy błędzie procent wskazuje, ile udało się odebrać w bieżącej próbie. Jeżeli odbiór nie ruszył, pozostaje 0%. Polecenie **Zapisz poprzednią bibliotekę** pozwala zapisać ostatnią kompletną bibliotekę zachowaną w pamięci.
- Po błędzie zobaczysz dziennik z czasem kolejnych etapów MIDI w milisekundach od uruchomienia danego modułu. W razie potrzeby przywróć Konsolę przez **Widok** lub **F5**.

## Diagnostyka

Obie opcje w `VolcaDesk.config.json` są domyślnie wyłączone. Aby ręcznie zwolnić porty bez zamykania programu, ustaw `debug.enableMidiReleaseShortcut` na `true` i po pobraniu naciśnij **F3** w głównym oknie. Biblioteka pozostanie dostępna w pamięci. Przy wartości `false` F3 nie rozłącza sesji.

W pliku `VolcaDesk.config.json` obok programu zmień `debug.verifySampleReads` z `false` na `true`, jeśli chcesz porównać dwa odczyty każdego zajętego slotu. Zmiana działa od kolejnego pobrania. W tym trybie widać etap **KONTROLA**. Przy rozbieżności program przerwie odbiór i poda numer slotu. Dwa identyczne odczyty nie wykryją błędu powtarzalnego w obu kopiach.

Wartość `false` lub brak pliku przywraca jeden odczyt. W obu trybach program sprawdza poprawność odpowiedzi MIDI i zawartość zapisywanego archiwum.

## Zakres kopii

Pobieranie obejmuje zapisane sample i patterny. Plik może nie zawierać komentarzy, danych autora ani innych informacji z projektu na komputerze. Aplikacja nie pobiera niezapisanych zmian bufora edycji ani fizycznych pozycji pokręteł. Zachowaj pierwotny plik.

Żeby przenieść brzmienia z kopii na Volkę, otwórz plik i sprawdź listę zmian przed wysyłką. **Wyślij wszystko** zapisuje tylko wymienione pozycje. Pozostałe sloty i patterny zostają na instrumencie bez zmian.

## Projekt

Do zbudowania instalatora potrzebny jest Windows x64, .NET 10 SDK i Inno Setup 6.5 lub nowszy z serii 6 wraz z językami polskim, niemieckim i hiszpańskim. Z katalogu projektu uruchom w PowerShell `.\installer\Build.ps1 -Portable`. Parametr `-Compiler` pozwala wskazać plik `ISCC.exe`. Pierwsza kompilacja pobiera [chińskie tłumaczenie instalatora](https://github.com/jrsoftware/issrc/blob/6ef32198ef1f7b7b375cd4b6b90896c2a58eb4c2/Files/Languages/ChineseSimplified.isl) i sprawdza jego sumę SHA-256. Instalator i ZIP trafią do `build\<wersja>`.

Skrypt tworzy też `SHA256SUMS.txt` i `MD5SUMS.txt` dla gotowych paczek. Bez `-Portable` listy obejmują tylko instalator. Do audytu zachowaj sumy z wydania w osobnym folderze i porównaj je z wynikami własnej kompilacji. Użyj dokładnie tych samych źródeł i wersji narzędzi. [Jak odtworzyć kompilację i porównać wyniki (EN)](../installer/README.md).

Polecenie `.\installer\Test-Setup.ps1` buduje osobne paczki testowe w katalogu roboczym i sprawdza obie listy sum, wybór języka, ponowną instalację oraz odinstalowanie. Test omija tworzenie skrótów, rejestrację aplikacji w systemie i uruchamianie programu.

Kod jest w src, testy w tests. Za wyjście audio odpowiada [NAudio.WinMM 2.2.1](https://www.nuget.org/packages/NAudio.WinMM/2.2.1) na licencji MIT. Do odczytu aktywnych sesji audio służy [NAudio.Wasapi 2.2.1](https://www.nuget.org/packages/NAudio.Wasapi/2.2.1) na tej samej licencji. [Kompilacja i licencje](BUILD.md) · [Testy i ograniczenia](TESTING.md).
