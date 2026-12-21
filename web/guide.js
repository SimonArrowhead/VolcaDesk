import {$,el,t,button,modal,close,primary} from './ui.js?desk=3'

const pages=[
  ['deck',t('Getting started','Pierwsze kroki'),[
    [t('Demo kit','Zestaw demo'),t('Click a sample in Library to hear it. Play pattern starts the sequencer. Try editing hits in the grid.','Kliknij sampel w Bibliotece, aby go odsłuchać. Przycisk Graj pattern uruchamia sekwencer. Klikaj pola siatki, aby zmienić rytm.')],
    ['Ctrl + O',t('Open a .vlcspllib from disk. For an empty library, click the library name below the player and choose New empty library.','Otwórz plik .vlcspllib z dysku. Aby zacząć od zera, kliknij nazwę biblioteki pod odtwarzaczem i wybierz Nowa pusta biblioteka.')],
    ['Ctrl + S',t('Download the library with its samples and patterns. Save your changes before leaving or switching languages. Only layout and appearance persist between sessions.','Pobierz bibliotekę z samplami i patternami. Zapisz zmiany przed wyjściem lub zmianą języka. Przeglądarka zapamiętuje układ i wygląd okien.')]]],
  ['library',t('Library and selection','Biblioteka i zaznaczanie'),[
    ['Ctrl / Shift',t('Click a row first. Ctrl+click toggles a row. Shift+click selects a range. Ctrl+A selects all visible recordings, skipping empty slots. The search box filters the list.','Kliknij wiersz. Ctrl+klik dodaje lub odznacza pozycję. Shift+klik wybiera zakres. Ctrl+A wybiera widoczne nagrania z pominięciem pustych slotów. Lupa filtruje listę.')],
    ['Shift + ↑ / ↓',t('Use the arrows, Home or End with Shift to extend the range. Hold Ctrl as well to add a range to the selection.','Shift ze strzałkami, Home lub End zmienia zakres. Przytrzymaj dodatkowo Ctrl, aby zachować wcześniejsze zaznaczenie.')],
    ['Ctrl + ↑ / ↓',t('Move the group by one slot, keeping pattern assignments. You can also drag it to a slot. Delete clears selected slots after confirmation. Ctrl+Z undoes the operation.','Przenieś grupę o jeden slot razem z przypisaniami w patternach. Możesz też przeciągnąć ją na slot. Delete czyści sloty po potwierdzeniu. Ctrl+Z cofa operację.')]]],
  ['explorer',t('Explorer and import','Eksplorator i import'),[
    [t('Folder…','Folder…'),t('Choose a local folder or individual files. Click to audition a sound. Use Ctrl, Shift and Ctrl+A as in Library. Ctrl+A skips .vlcspllib files.','Wybierz folder lub pojedyncze pliki z dysku. Kliknij nagranie, żeby je odsłuchać. Ctrl, Shift i Ctrl+A działają jak w Bibliotece. Ctrl+A pomija pliki .vlcspllib.')],
    ['Insert',t('Import selected sounds or drag them to Library. The first free slot search starts at the drop point and wraps to 000. Audio is converted to 31,250 Hz mono.','Dodaj zaznaczone pliki lub przeciągnij je do Biblioteki. Szukanie wolnych slotów zaczyna się w miejscu upuszczenia i wraca po 199 do 000. Dźwięk jest konwertowany do mono 31 250 Hz.')],
    ['Delete',t('Remove audio from this list only. Ctrl+↑/↓ changes the order in this folder view. Ctrl+Z in Explorer undoes a list operation. Original files on disk stay intact.','Usuń nagrania tylko z tej listy. Ctrl+↑/↓ zmienia kolejność w widoku folderu. Ctrl+Z w Eksploratorze cofa operację na liście. Pliki na dysku pozostają bez zmian.')]]],
  ['sequence',t('Patterns and tracks','Patterny i tracki'),[
    ['F4 / F8',t('Select a pattern. Drag a sample onto a track or use the slot selector in Pattern Editor. Click a track name for detailed settings.','Wybierz pattern. Przeciągnij sampel na track lub wybierz slot w Pattern Editorze. Kliknij nazwę tracku, aby otworzyć szczegółowe ustawienia.')],
    ['01 – 16',t('Left-click toggles a hit. Drag along a row to paint. Right-click a hit or click its step number to skip or restore that step on every track.','Lewy klik zmienia uderzenie. Przeciągnij po wierszu, aby zmienić kilka pól. Prawy klik lub klik w numer kroku pomija lub przywraca krok na wszystkich trackach.')],
    ['Motion',t('Enables recorded parameter changes across steps for this track. Use Space outside the lists to start or stop the pattern. The browser mix and tempo are previews.','Włącza zapisane zmiany parametrów dla kolejnych kroków tracku. Spacja poza listami uruchamia lub zatrzymuje pattern. Miks i tempo w przeglądarce służą do odsłuchu.')]]],
  ['waveform',t('Waveform and audio','Waveform i dźwięk'),[
    ['F6',t('Select a sample from Library. Click its waveform to play from that point. The VOL slider controls preview volume only.','Wybierz sampel z Biblioteki. Kliknij falę, żeby odsłuchać go od tego miejsca. Suwak VOL zmienia tylko głośność odsłuchu.')],
    [t('Edit','Edytuj'),t('Set start, end, speed and level. Preview, then apply. Ctrl+Z undoes an edit. Save the library to keep the settings.','Ustaw początek, koniec, prędkość i poziom. Odsłuchaj i zatwierdź. Ctrl+Z cofa edycję. Zapisz bibliotekę, aby zachować ustawienia.')],
    ['WAV',t('Download the trimmed source at 31,250 Hz. Speed and level stay in the library file.','Pobierz przycięte nagranie w 31 250 Hz. Ustawienia prędkości i poziomu pozostają w pliku biblioteki.')]]],
  ['windows',t('Windows and shortcuts','Okna i skróty'),[
    [t('View','Widok'),t('Restore closed panels or reset the layout. Double-click a title to roll a window up. Drag a shared border to resize attached panels.','Przywróć zamknięte okna lub zresetuj układ. Dwuklik w tytuł zwija do paska. Przeciągnięcie wspólnej granicy zmienia rozmiary sąsiednich okien.')],
    ['Shift / Alt',t('Drag a title to move its window. Hold Shift to move attached windows together. Alt disables snapping.','Przeciągnij tytuł, aby przesunąć okno. Shift przesuwa całą połączoną grupę. Alt wyłącza przyciąganie.')],
    ['F1 – F8',t('F1 Help, F2 Library, F4 Patterns, F6 Waveform, F7 Explorer, F8 Pattern Editor. Use View if the browser reserves a shortcut.','F1 Pomoc, F2 Biblioteka, F4 Patterny, F6 Waveform, F7 Eksplorator, F8 Pattern Editor. Gdy przeglądarka przejmuje skrót, użyj menu Widok.')]]],
  ['usb',t('USB and MIDI','USB i MIDI'),[
    [t('Connect MIDI','Połącz MIDI'),t('Use Chrome or Edge. Connect the volca sample 2 over USB and allow MIDI and SysEx. Stop the hardware sequencer.','Użyj Chrome lub Edge. Podłącz volca sample 2 przez USB i zezwól na MIDI i SysEx. Zatrzymaj sekwencer na instrumencie.')],
    [t('Read library','Pobierz bibliotekę'),t('Read 200 slots and 16 patterns. A successful read replaces the library in this tab. Save a copy first. If disconnected, connect again manually.','Odczytaj 200 slotów i 16 patternów. Udany odczyt zastąpi bibliotekę w karcie. Najpierw zapisz kopię. Po rozłączeniu połącz się ręcznie.')],
    ['Windows',t('To send edits to the Volca, save a .vlcspllib and open it in the Windows app. Web MIDI here only reads the Volca. Your audio files stay on this device.','Aby wysłać zmiany do Volki, zapisz plik .vlcspllib i otwórz go w aplikacji Windows. Przeglądarka tylko odczytuje Volkę. Nagrania pozostają na Twoim urządzeniu.')]]]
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
