import {$,el,t,button,modal,close,primary} from './ui.js?desk=3'

const pages=[
  ['deck',t('Getting started','Pierwsze kroki'),[
    [t('Demo kit','Zestaw demo'),t('Click a sample in Library to hear it. Play pattern starts the sequencer. Try editing hits in the grid.','Kliknij sampel w Bibliotece, aby go odsłuchać. Przycisk Graj pattern uruchamia sekwencer. Klikaj pola siatki, aby zmienić rytm.')],
    ['Ctrl + O',t('Open a .vlcspllib from disk. For an empty library, click the library name below the player and choose New empty library.','Otwórz plik .vlcspllib z dysku. Aby zacząć od zera, kliknij nazwę biblioteki pod odtwarzaczem i wybierz Nowa pusta biblioteka.')],
    ['Ctrl + S',t('Save the library, including samples and patterns, as a file on your computer.','Zapisz bibliotekę z samplami i patternami w pliku na komputerze.')],
    [t('* Changes','* Zmiany'),t('A star by the library name means you have not saved a local copy. Stars by slot, pattern and track numbers mark edits since opening or reading the library. Undoing the edit or verifying that item on the Volca clears its star. Check the send dialog for the full list of items to write.','Gwiazdka przy nazwie biblioteki oznacza brak lokalnego zapisu. Gwiazdki przy numerach slotów, patternów i tracków pokazują zmiany od otwarcia lub pobrania biblioteki. Znikają po cofnięciu zmiany lub potwierdzeniu pozycji na Volce. Pełną listę pozycji do wysłania znajdziesz w oknie wysyłki.')],
    [t('Visitor counter','Licznik odwiedzin'),t('Move the windows to see the number of unique public IPs, your visitor number and all visits including reloads. The totals refresh every 30 seconds in the active tab. Turn off Visitor counter in View to hide it and stop requests.','Odsuń okna, żeby zobaczyć liczbę różnych publicznych IP, swój numer i wszystkie wizyty wraz z przeładowaniami strony. W aktywnej karcie sumy odświeżają się co 30 sekund. Odznacz „Licznik odwiedzin” w menu Widok, aby ukryć licznik i wyłączyć zapytania.')],
    [t('Open recent','Ostatnio otwierane'),t('The arrow menu lists up to five libraries saved in this browser profile. With Remember session enabled, reopening the app restores your library, edits, selection and tempo. Each tab works separately. Disable the option to clear local sessions. Save a file for a lasting backup.','Menu ze strzałką zawiera do pięciu bibliotek z tego profilu przeglądarki. Gdy włączysz „Zapamiętaj sesję”, po ponownym uruchomieniu wrócą biblioteka, edycje, wybór i tempo. Każda karta pracuje oddzielnie. Wyłączenie opcji czyści lokalne sesje. Zachowaj też kopię w pliku.')]]],
  ['library',t('Library and selection','Biblioteka i zaznaczanie'),[
    [t('Show empty slots','Pokaż puste sloty'),t('Use the checkbox below the list to show all 200 slots or only the ones with recordings. Clear the search field to see the entire list.','Pole pod listą przełącza między wszystkimi 200 slotami a tymi z nagraniami. Wyczyść wyszukiwanie, aby zobaczyć pełną listę.')],
    ['Ctrl / Shift',t('Click a row first. Ctrl+click toggles a row. Shift+click selects a range. Ctrl+A selects all visible recordings, skipping empty slots. The search box filters the list.','Kliknij wiersz. Ctrl+klik dodaje lub odznacza pozycję. Shift+klik wybiera zakres. Ctrl+A wybiera widoczne nagrania z pominięciem pustych slotów. Lupa filtruje listę.')],
    ['Shift + ↑ / ↓',t('Use the arrows, Home or End with Shift to extend the range. Hold Ctrl as well to add a range to the selection.','Shift ze strzałkami, Home lub End zmienia zakres. Przytrzymaj dodatkowo Ctrl, aby zachować wcześniejsze zaznaczenie.')],
    ['Ctrl + ↑ / ↓',t('Move the group by one slot, keeping pattern assignments. You can also drag it to a slot. Delete clears selected slots after confirmation. Ctrl+Z undoes the operation.','Przenieś grupę o jeden slot razem z przypisaniami w patternach. Możesz też przeciągnąć ją na slot. Delete czyści sloty po potwierdzeniu. Ctrl+Z cofa operację.')]]],
  ['explorer',t('Explorer and import','Eksplorator i import'),[
    [t('Folder…','Folder…'),t('Open a local folder for reading or choose individual files. Nothing is sent to GitHub. Click a file to hear it and edit it in Waveform. Use Ctrl and Shift to select more.','Wybierz folder do odczytu lub pojedyncze pliki. Nagrania pozostają na komputerze. Kliknięcie pliku uruchamia odsłuch i otwiera Waveform. Ctrl i Shift zaznaczają więcej plików.')],
    ['Insert',t('Import selected sounds or drag them to Library. Free slots are found from the drop point, wrapping to 000. Non-native audio that the browser can decode prompts for conversion to mono 16-bit PCM at 31,250 Hz.','Przeciągnij nagrania do Biblioteki lub użyj Insert. Wyszukiwanie wolnego miejsca startuje od wskazanego slotu i wraca do 000. Jeśli potrzebna jest konwersja, potwierdź zmianę na mono, 16 bitów PCM i 31 250 Hz.')],
    ['Delete',t('Remove audio from this list only. Ctrl+↑/↓ changes the order in this folder view. Ctrl+Z in Explorer undoes a list operation. Original files on disk stay intact.','Usuń nagrania tylko z tej listy. Ctrl+↑/↓ zmienia kolejność w widoku folderu. Ctrl+Z w Eksploratorze cofa operację na liście. Pliki na dysku pozostają bez zmian.')]]],
  ['sequence',t('Patterns and tracks','Patterny i tracki'),[
    ['SMP / PTN',t('Library selects sample playback. Patterns and tracks or Pattern Editor select pattern playback. Press Space outside a list to play or stop the selected mode.','Biblioteka wybiera odsłuch sampli. Patterny i tracki oraz Pattern Editor przełączają na odsłuch patternów. Spacja poza listami uruchamia lub zatrzymuje odtwarzanie w wybranym trybie.')],
    ['F4 / F8',t('Click a pattern or a track name to show Pattern Editor. Change the track settings directly in the editor.','Kliknij pattern lub nazwę tracku, aby pokazać Pattern Editor. Parametry tracku zmieniasz wprost w edytorze.')],
    ['SLOT',t('Select one sample in Library, then click the track’s slot number or the SLOT field in Pattern Editor. The arrow opens the full list. You can also drag a sample onto a track. Ctrl+Z undoes the assignment.','Wybierz jeden sampel w Bibliotece i kliknij numer slotu na liście tracków lub pole SLOT w edytorze. Strzałka rozwija pełną listę. Możesz też przeciągnąć sampel na track. Ctrl+Z cofa przypisanie.')],
    [t('Rename','Zmień nazwę'),t('Right-click a pattern or click Rename in Pattern Editor. Edit the name in the list. Enter accepts and Esc cancels. Use Copy to below the list to choose and replace a destination. Ctrl+Z undoes a change.','Kliknij prawym przyciskiem pattern lub wybierz Zmień nazwę w edytorze. Wpisz nazwę na liście. Enter zatwierdza, Esc anuluje. Przez Kopiuj do pod listą wybierz pattern do zastąpienia. Ctrl+Z cofa zmianę.')],
    ['01 – 16',t('Left-click toggles a hit. Drag along a row to paint. Right-click a hit or click its step number to skip or restore that step on every track.','Lewy klik zmienia uderzenie. Przeciągnij po wierszu, aby zmienić kilka pól. Prawy klik lub klik w numer kroku pomija lub przywraca krok na wszystkich trackach.')],
    ['Motion',t('Enables recorded parameter changes across steps for this track. The browser mix and tempo are previews.','Włącza zapisane zmiany parametrów dla kolejnych kroków tracku. Miks i tempo w przeglądarce służą do odsłuchu.')]]],
  ['waveform',t('Waveform and audio','Waveform i dźwięk'),[
    ['F6',t('Click to listen from the cursor. Drag to scrub. Zoom with the wheel and pan with Shift + wheel. Selecting a pattern shows a mix of one cycle.','Kliknij, aby odsłuchać od kursora. Przeciągnij, żeby słuchać w obu kierunkach. Kółko przybliża, Shift z kółkiem przesuwa widok. Wybór patternu pokazuje miks jednego cyklu.')],
    ['A / B',t('Drag handles to trim. Drag or scroll on a value for start, end, speed or level. Hold Shift for finer control. Double-click to reset a value. Ctrl+Z undoes an edit.','Przesuń uchwyty, aby przyciąć nagranie. Przeciągaj wartości lub użyj kółka. Shift zwiększa precyzję. Dwuklik przywraca wartość. Ctrl+Z cofa edycję.')],
    ['WAV',t('Save a library sample with its library. Save WAV creates an edited copy of an Explorer file. Right-click a sample name to rename or export it.','Zapisz zachowuje sampel wraz z biblioteką. Zapisz WAV tworzy edytowaną kopię pliku z Eksploratora. Prawy klik na nazwie sampla otwiera zmianę nazwy i eksport.')]]],
  ['windows',t('Windows and shortcuts','Okna i skróty'),[
    [t('View · F10','Widok · F10'),t('Open the arrow menu on the player to restore windows or reset the layout. Close the player last. To bring windows back, use View or F10. Double-click a title to roll up. Drag a shared border to resize attached panels.','Menu ze strzałką na odtwarzaczu przywraca okna i układ. Odtwarzacz zamkniesz jako ostatni. Okna przywrócisz przez Widok lub F10. Dwuklik w tytuł zwija do paska. Przeciągnięcie wspólnej granicy zmienia rozmiary sąsiednich okien.')],
    ['Shift / Alt',t('Drag a title to move its window. Hold Shift to move attached windows together. Alt disables snapping.','Przeciągnij tytuł, aby przesunąć okno. Shift przesuwa całą połączoną grupę. Alt wyłącza przyciąganie.')],
    ['F1 – F8',t('F1 Help, F2 Library, F4 Patterns, F6 Waveform, F7 Explorer, F8 Pattern Editor. Use View if the browser reserves a shortcut.','F1 Pomoc, F2 Biblioteka, F4 Patterny, F6 Waveform, F7 Eksplorator, F8 Pattern Editor. Gdy przeglądarka przejmuje skrót, użyj menu Widok.')]]],
  ['usb',t('USB and MIDI','USB i MIDI'),[
    ['Ctrl + D',t('Use Chrome or Edge. Stop the sequencer. Use Ctrl+D, Read library in the menu or Read from Volca in Library and allow MIDI and SysEx. The player shows progress for 200 slots and 16 patterns. Esc cancels the read.','W Chrome lub Edge zatrzymaj sekwencer, użyj Ctrl+D, polecenia Pobierz bibliotekę w menu lub przycisku Pobierz z Volki w Bibliotece i zezwól na MIDI i SysEx. Ekran pokazuje postęp dla 200 slotów i 16 patternów. Esc anuluje pobieranie.')],
    [t('Send to Volca','Wyślij do Volki'),t('Back up the Volca. Review the positions, then confirm samples, patterns or both. Local libraries can overwrite the listed positions. Each write is checked by reading it back. Esc stops after the current item.','Zrób kopię Volki. Sprawdź numery pozycji i potwierdź wysłanie sampli, patternów lub obu. Lokalna biblioteka może nadpisać wymienione pozycje. Każdy zapis jest sprawdzany przez ponowny odczyt. Esc zatrzyma po bieżącej pozycji.')],
    ['Web MIDI',t('Reconnect manually after a disconnect. The web app cannot restart USB or manage Windows MIDI drivers.','Po rozłączeniu połącz się ręcznie. Wersja webowa nie restartuje USB ani nie zarządza sterownikami MIDI Windows.')]]]
]

export function guide(id){
  const select=el('select'),page=el('div','guidePage'),bar=el('div','guideBar')
  select.setAttribute('aria-label',t('Help topic','Temat pomocy'))
  pages.forEach(([key,title])=>select.add(new Option(title,key)))
  select.value=id==='editor'?'sequence':id
  if(select.selectedIndex<0)select.selectedIndex=0
  function render(){
    page.replaceChildren(...pages[select.selectedIndex][2].map(([key,text])=>{
      const row=el('div')
      row.append(el('strong','',key),el('p','',text))
      return row
    }))
  }
  function step(delta){select.selectedIndex=(select.selectedIndex+delta+pages.length)%pages.length;render()}
  select.onchange=render
  bar.append(select,button('◀',()=>step(-1)),button('▶',()=>step(1)))
  const win=el('a',null,t('Download VolcaDesk for Windows ↗','Pobierz VolcaDesk na Windows ↗'))
  win.href='https://github.com/SimonArrowhead/VolcaDesk/releases';win.target='_blank';win.rel='noopener noreferrer'
  render()
  modal(t('Help','Pomoc')+'  •  VolcaDesk Web',[bar,page],[win,primary(t('Close','Zamknij'),close)])
  select.focus()
}
