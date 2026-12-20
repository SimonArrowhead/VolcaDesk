# VolcaDesk release notes

## 0.2.70

### Changes

- Edit hits directly in the Patterns and Tracks grid. Left-click to toggle a hit. Right-click to skip or restore a step across the pattern. Drag along a row to change several steps and use Ctrl+Z to undo the whole gesture.
- On Windows 11 24H2 and later, setup checks for the KORG USB-MIDI driver or tools and explains how to switch to the Microsoft driver. You can open KORG's guide or Windows Update. Setup leaves drivers unchanged.
- When the Volca sends no identification bytes before a transfer, VolcaDesk asks for the model once more on the same MIDI ports. It stops on a partial reply and never repeats a write automatically.
- A timeout now shows which request failed and how many bytes arrived. You can retry from the open library without downloading it again.

### Zmiany

- W oknie Patterny i tracki kliknij pole siatki lewym przyciskiem, żeby dodać lub usunąć uderzenie. Prawy przycisk pomija lub przywraca krok w całym patternie. Przeciągnij wzdłuż wiersza, żeby zmienić kilka kroków. Ctrl+Z cofa cały gest.
- W Windows 11 od 24H2 instalator wykrywa sterownik Volki lub narzędzia KORG USB-MIDI. Wyjaśnia, jak przejść na sterownik Microsoft, i udostępnia instrukcję KORG oraz Windows Update. Sam nie zmienia sterowników.
- Jeśli przed transferem Volca nie odeśle ani jednego bajtu, VolcaDesk ponowi pytanie o model na tych samych portach MIDI. Przy urwanej odpowiedzi zatrzyma próbę. Program nie powtarza automatycznie zapisu.
- Komunikat podaje etap, kod zapytania i liczbę odebranych bajtów. Możesz ponowić próbę z otwartej biblioteki bez ponownego pobierania.

## 0.2.69

### Changes

- The Library shows when Windows is restarting USB or releasing MIDI. Retry send waits up to 30 seconds for the port. You can stop waiting at any time. Review the changes again before anything is written.
- Both options on the last setup page start checked. You can uncheck either one. Confirm the default app for .vlcspllib in Windows Settings.

### Zmiany

- Biblioteka pokazuje, kiedy Windows restartuje USB lub zwalnia MIDI. „Ponów wysyłkę” czeka na port do 30 sekund. Możesz przerwać czekanie. Przed zapisem ponownie potwierdzasz listę zmian.
- Obie opcje na końcu instalacji są domyślnie zaznaczone. Każdą możesz odznaczyć. Wybór aplikacji domyślnej dla .vlcspllib potwierdzasz w ustawieniach Windows.

## 0.2.68

### Changes

- When Windows stalls while opening MIDI before a send, VolcaDesk distinguishes USB detection from MIDI readiness.
- If other devices share the hub, you can review them before deciding whether to restart it. Retry returns to send confirmation and keeps your local library. A write that already started is never retried automatically.

### Zmiany

- Gdy Windows zawiesi otwieranie MIDI przed wysyłką, VolcaDesk odróżnia wykrycie USB od gotowości MIDI.
- Jeśli hub jest współdzielony, przed decyzją o jego restarcie zobaczysz listę urządzeń. Ponowienie wraca do potwierdzenia wysyłki i zachowuje lokalną bibliotekę. Program nie ponawia automatycznie rozpoczętego zapisu.

## 0.2.67

### Changes

- Open a saved .vlcspllib from the main menu, Explorer or Windows. Confirm the file before replacing your library. You can save pending edits first.
- Double-clicking another library brings it to the running app. Setup can take you to Windows to set VolcaDesk as the default editor.
- Empty patterns and unused tracks keep the library selection and scroll position.
- Confirmation windows follow your skin. Cancel sits apart from the actions that change data.
- VolcaDesk checks GitHub Releases at startup. About → Check for updates shows what changed, even offline.

### Zmiany

- Otwórz plik .vlcspllib z menu głównego, Eksploratora lub Windows. Przed zmianą biblioteki możesz zapisać dotychczasową pracę.
- Dwuklik przekazuje bibliotekę do otwartego programu. Na końcu instalacji możesz wybrać VolcaDesk jako domyślny edytor w Windows.
- Puste patterny i nieużywane tracki zachowują zaznaczenie i pozycję listy sampli.
- Okna potwierdzeń pasują do skórki. Przycisk Anuluj jest oddzielony od przycisków zmieniających dane.
- Przy starcie VolcaDesk sprawdza wydania na GitHubie. Wybierz O programie → Sprawdź aktualizacje, aby zobaczyć listę zmian także bez internetu.

## Release checklist

Every release must have a list of changes. Before building, add a section with the exact three-part version above the previous release. Include “### Changes” in English and “### Zmiany” in Polish. Describe user-visible changes since the last public build, limitations and any changes affecting saved files or the instrument. Use short plain-text bullets. Never include local paths, private data or internal logs.

Publish the same sections in the GitHub release description for the corresponding vX.Y.Z tag. Keep download links outside these sections. The app reads the version from the tag and displays these notes as text. It never runs commands or follows links from release descriptions.
