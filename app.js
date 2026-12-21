import {rate, limit, pad, part, bits, setBit, patternName, rename, emptyBank, size, duration, ratio, pcm16, sample, openBank, saveBank} from './bank.js'
import {kit, Player} from './sound.js?desk=4'
import {waveform,renderedWav} from './waveform.js?desk=8'
import {Volca,DeviceChanges} from './midi.js?desk=8'
import {$,el,t,pl,icon,button,hint,notify,modal,close,cancelButton,primary,ask,field,slider} from './ui.js?desk=3'
import {desktop} from './desktop.js?desk=12'
import {explorer} from './explorer.js?desk=7'

import {guide} from './guide.js?desk=12'
import {MultiSelect,shiftOrder} from './selection.js'
import {sessions} from './session.js?desk=9'

const demoName=t('Demo library','Biblioteka demo')
const state={bank:kit(),pattern:0,slot:0,bpm:120,loop:false,name:demoName,source:'demo',track:0,patternMode:false}
const player=new Player(state, displayTransport)
const history=[]
let changes=new DeviceChanges()
function editOrigin(bank,source){
  if(source!=='disk'&&source!=='demo')return null
  // Audio buffers are immutable, while pattern bytes are edited in place.
  return {slots:bank.slots.map(s=>s&&({name:s.name,level:s.level,speed:s.speed,pcm:s.pcm})),
    patterns:bank.patterns.map(p=>p.slice())}
}
let opened=editOrigin(state.bank,state.source),stars
const slotNumber=i=>pad(i)+(stars.slots.includes(i)?'*':'')
const patternNumber=i=>pad(i+1,2)+(stars.patterns.includes(i)?'*':'')
let rememberSession=()=>{}
let current=0, saved=0, revision=0, device=null, stepNow=-1, painting=null
const sound=()=>state.bank.slots[state.slot]
const sequence=()=>state.bank.patterns[state.pattern]
const dirty=()=>current!==saved
const caption=s=>s?(s.name||t('Untitled','Bez nazwy')):t('Empty','Pusty')
const cleanName=s=>s.replace(/[<>:"/\\|?*\x00-\x1f]/g,'-').trim().slice(0,100)||'VolcaDesk'
const midiErrors={
  noDevice:t('No volca sample MIDI pair found. Check the USB cable and close other MIDI apps.','Brak pary portów MIDI volca sample. Sprawdź USB i zamknij inne aplikacje MIDI.'),
  multiple:t('Connect just one volca sample 2.','Podłącz tylko jedną volca sample 2.'),
  busy:t('The instrument is busy. Stop the sequencer.','Instrument jest zajęty. Zatrzymaj sekwencer.'),
  permission:t('Allow MIDI and SysEx in the site settings, then try again.','Zezwól na MIDI i SysEx w ustawieniach strony i ponów próbę.'),
  model:t('The device did not identify as a volca sample 2.','Urządzenie nie potwierdziło modelu volca sample 2.'),
  portTimeout:t('The MIDI ports did not open.','Porty MIDI nie zostały otwarte.'),
  timeout:t('Timed out waiting for the Volca. Check USB and try again.','Brak odpowiedzi Volki. Sprawdź USB i ponów próbę.'),
  badReply:t('Incorrect or incomplete MIDI reply.','Nieprawidłowa lub niepełna odpowiedź MIDI.'),
  mismatch:t('The two reads differ. Check the cable and try again.','Dwa odczyty różnią się. Sprawdź przewód i ponów próbę.'),
  lost:t('MIDI connection lost.','Utracono połączenie MIDI.'),
  sampleFormat:t('Invalid sample name or PCM data. Use up to 24 printable ASCII characters.','Nieprawidłowa nazwa lub dane PCM sampla. Użyj do 24 drukowalnych znaków ASCII.'),
  capacity:t('Not enough memory on the Volca.','Brak miejsca w pamięci Volki.'),
  conflict:t('The Volca changed since the last read. Save locally and read the library again.','Dane w Volce zmieniły się od odczytu. Zapisz kopię i pobierz bibliotekę ponownie.'),
  rejected:t('The Volca rejected the data format.','Volca odrzuciła format danych.'),
  verify:t('The data read back from the Volca does not match.','Dane po zapisie różnią się od wysłanych.'),
  cancel:t('Cancelled','Anulowano')
}
function problem(e,context='') {
  const err=['SecurityError','NotAllowedError'].includes(e.name)?'permission':e.message
  modal(t('Could not finish','Nie udało się zakończyć'),[context,midiErrors[err]||String(err)],[primary('OK',close)])
}
function renderHeader() {
  if(!transfer)rememberSession()
  $('bankName').textContent=state.name+(dirty()?' *':'')
  $('bankName').title=state.name+(dirty()?t(' · Not saved locally',' · Biblioteka niezapisana lokalnie'):'')
  $('switchBank').classList.toggle('dirty',dirty())
  $('undo').disabled=!history.length
  const n=size(state.bank)
  $('count').textContent=state.bank.slots.filter(Boolean).length+' / 200'
  $('storage').textContent=(n/1e6).toFixed(3)+' / 8.125 MB'
  $('memory').classList.toggle('over',n>limit)
  $('memory').title=n>limit?t('Above device capacity by ','Przekroczenie pojemności o ')+((n-limit)/1e6).toFixed(6)+' MB':t('Sample memory','Pamięć sampli')
  $('meter').replaceChildren(...Array.from({length:22},(_,i)=>el('span',i<Math.ceil(n*22/limit)?'used':'')))
  const delta=changes.diff(state.bank)
  stars=opened?changes.diff(state.bank,opened):delta
  $('sendVolca').disabled=!!transfer||n>limit||!(delta.slots.length+delta.patterns.length)
  $('sendVolca').title=n>limit?$('memory').title:$('sendVolca').disabled?t('No changes to send','Brak zmian do wysłania'):'SMP '+delta.slots.length+'  ·  PTN '+delta.patterns.length
  $('connectState').textContent=device?t('Volca connected','Volca podłączona'):t('MIDI disconnected','MIDI rozłączone')
  $('connectState').classList.toggle('connected',!!device)
}
function remember(undo,bytes=0) {
  history.push({undo,previous:current,bytes})
  let total=history.reduce((s,e)=>s+e.bytes,0)
  while(history.length>1&&(history.length>64||total>64*1024*1024)) total-=history.shift().bytes
  current=++revision
  renderHeader()
}
function undo() {
  const last=history.pop()
  if(!last)return
  player.stop();disk=null;last.undo();current=last.previous
  renderAll(true)
}
function reload(bank,name,source,project) {
  sessionStore.begin(project??(source==='demo'?'demo':null))
  player.stop()
  pickedSample=false
  history.length=0
  changes=new DeviceChanges(source==='usb'?bank:null)
  opened=editOrigin(bank,source)
  disk=null;state.bank=bank;state.name=name;state.source=source
  state.pattern=0;state.track=0;state.patternMode=false
  state.slot=Math.max(0,bank.slots.findIndex(Boolean))
  marks.reset([state.slot])
  if(!size(bank))$('empty').checked=true
  $('find').value=''
  current=++revision
  saved=source==='usb'?-1:current
  renderAll(true)
}
function beforeReplacing(fn) {
  if(!dirty()) return fn()
  ask(t('Replace this library?','Zastąpić bibliotekę?'),
    t('Unsaved changes will be lost. Cancel and save a copy first to keep them.','Utracisz niezapisane zmiany. Aby je zachować, anuluj i zapisz kopię.'),
    t('Replace','Zastąp'),fn)
}
function selectSlot(index,play=false,scroll=false) {
  pickedSample=false
  disk=null
  if(play||!player.playing)setMode(false)
  if(play&&state.bank.slots[index])reveal('waveform')
  player.endPreview()
  state.slot=index;marks.reset([index])
  if(scroll) $('find').value=''
  renderList(scroll); renderSound()
  if(play && sound())player.preview(sound(),0,state.loop)
}
const displayMasks=[63,6,91,79,102,109,125,7,127,111]
function ledDigit(d){
  const n=el('span','digit'),mask=d==='-'?64:d===' '?0:displayMasks[+d]
  for(let j=0;j<7;j++)n.append(el('i',mask&(1<<j)?'lit':''))
  return n
}
function drawDots(svg,number){
  // Five columns per digit, one bit per dot. Leave two columns between digits.
  const rows=[
    [14,17,17,17,17,17,14],[4,12,4,4,4,4,14],[14,17,1,2,4,8,31],
    [30,1,1,14,1,1,30],[2,6,10,18,31,2,2],[31,16,16,30,1,1,30],
    [14,16,16,30,17,17,14],[31,1,2,4,8,8,8],[14,17,17,14,17,17,14],
    [14,17,17,15,1,1,14]
  ]
  const digits=String(number).padStart(4,'0')
  svg.setAttribute('viewBox','0 0 '+(digits.length*7-2)+' 7')
  const dots=document.createDocumentFragment()
  Array.from(digits).forEach((digit,i)=>rows[digit].forEach((mask,y)=>{
    for(let x=0;x<5;x++)if(mask&(16>>x)){
      const dot=document.createElementNS(svg.namespaceURI,'circle')
      dot.setAttribute('cx',i*7+x+.5)
      dot.setAttribute('cy',y+.5)
      dot.setAttribute('r','.38')
      dots.append(dot)
    }
  }))
  svg.replaceChildren(dots)
  svg.parentElement.hidden=false
  $('visitDetails').hidden=false
}
function showVisits(){
  if(location.origin!=='https://simonarrowhead.github.io'||!/^\/VolcaDesk\/(?:index\.html)?$/.test(location.pathname))return
  const counter=$('visits'),menu=$('visitsCommand'),key='VolcaDesk.web.visits.visible'
  const totalLabel=t('Unique visitors','Unikalni odwiedzający')
  let total=0,ordinal=null,all=0,posted=false,request=null,refreshTimer
  function draw(value,title){
    $('visitDigits').replaceChildren(...Array.from(value,ledDigit))
    hint(counter,title)
  }
  async function load(){
    const controller=request=new AbortController()
    const timer=setTimeout(()=>controller.abort(),6000)
    // At most one registration per document, even if a response was lost.
    const method=posted?'GET':'POST'
    posted=true
    if(!total)draw('----',t('Loading visitor counter…','Pobieranie licznika odwiedzin…'))
    try{
      const response=await fetch('https://volcadesk-visitors.hillybrine128.chatgpt.site/visit',{
        method,credentials:'omit',referrerPolicy:'no-referrer',cache:'no-store',redirect:'error',signal:controller.signal
      })
      if(!response.ok)throw Error()
      const {value,number,visits}=await response.json()
      if(!Number.isSafeInteger(value)||value<1||value>9999)throw Error()
      if(request!==controller||value<total)return
      if(!total&&Number.isSafeInteger(number)&&number>0&&number<=value){
        ordinal=number
        drawDots($('visitorDots'),ordinal)
      }
      if(Number.isSafeInteger(visits)&&visits>=value&&visits>all){
        all=visits
        drawDots($('allVisitDots'),all)
      }
      const personal=ordinal?' · '+t('Your number','Twój numer')+' '+ordinal:''
      const loads=all?' · '+t('All visits','Wszystkie wizyty')+' '+all:''
      const title=totalLabel+' '+value+personal+loads
      if(value!==total)draw(String(value).padStart(4,'0'),title)
      else if(counter.title!==title)hint(counter,title)
      total=value
    }catch{
      if(request===controller&&!total)draw('----',t('Visitor counter unavailable','Licznik odwiedzin niedostępny'))
    }finally{
      clearTimeout(timer)
      if(request===controller){
        request=null
        if(!counter.hidden&&!document.hidden)refreshTimer=setTimeout(sync,30000)
      }
    }
  }
  function sync(){
    clearTimeout(refreshTimer)
    if(counter.hidden||document.hidden){
      // Let an initial registration finish so a quick tab switch keeps the ordinal.
      if(total){request?.abort();request=null}
    }else if(!request)load()
  }
  document.addEventListener('visibilitychange',sync)
  function display(visible){
    counter.hidden=!visible
    menu.setAttribute('aria-checked',String(visible))
    sync()
  }
  menu.hidden=false
  menu.onclick=()=>{
    const visible=counter.hidden
    try{localStorage.setItem(key,visible?'on':'off')}catch{}
    display(visible)
  }
  window.addEventListener('storage',e=>{if(e.key===key)display(e.newValue!=='off')})
  let visible=true
  try{visible=localStorage.getItem(key)!=='off'}catch{}
  display(visible)
}
const leds=Array.from({length:48},()=>el('span'))
$('progress').replaceChildren(...leds)
let progress=-1
function displayPosition(value){
  const n=Math.floor(value*leds.length)
  if(n===progress)return
  progress=n;leds.forEach((s,i)=>s.classList.toggle('used',i<n))
}
function displayDeck(){
  const pat=state.patternMode,job=transfer||receipt
  const digits=job?('  '+job.pct).slice(-3):pat?' '+pad(state.pattern+1,2):disk?'   ':pad(state.slot)
  if($('digits').dataset.value!==digits){
    $('digits').dataset.value=digits
    $('digits').setAttribute('aria-label',digits.trim())
    $('digits').replaceChildren(...Array.from(digits,ledDigit))
  }
  $('mode').textContent=job?'%':pat?'PATTERN':disk?t('FILE','PLIK'):'SAMPLE'
  $('playingName').textContent=job?(job.message||t('Reading library','Pobieranie biblioteki')):pat?(patternName(sequence())||'—'):disk?.file.name||caption(sound())
  const playing=pat?player.playing:!!player.previewVoice
  $('playingState').textContent=playing?'▶ PLAY':''
  $('playingState').hidden=!playing||!!job
  $('readHint').hidden=playing||!!job
  $('midi').hidden=!transfer
  const steps=bits(sequence(),8).toString(2).replaceAll('0','').length
  $('playingTime').textContent=job?(job.label||''):pat?t('Cycle ','Cykl ')+(steps*15/state.bpm).toFixed(3)+' s':monitor()?duration(monitor()).toFixed(3)+' s':'—'
  $('playingTime').title=$('playingTime').textContent
  $('patternMode').setAttribute('aria-pressed',pat)
  $('sampleMode').setAttribute('aria-pressed',!pat)
  $('preview').disabled=pat?!bits(sequence(),8):!monitor()
  $('preview').classList.toggle('on',pat?player.playing:!!player.previewVoice)
  $('repeat').disabled=pat
  $('repeat').classList.toggle('on',pat||state.loop)
  $('repeat').setAttribute('aria-pressed',pat||state.loop)
  $('repeat').textContent=pat?t('Ptn loop','Pętla PTN'):t('Loop','Pętla')
}
function setMode(pat){
  if(state.patternMode!==pat||disk)player.stop()
  disk=null
  state.patternMode=pat;renderSound()
}
function selectPane(id){
  if(transfer||$('dialog').open)return
  if(id==='library'){
    if(state.patternMode||disk)setMode(false)
  }else if((id==='sequence'||id==='editor')&&!state.patternMode)setMode(true)
}
function followSlot(index){
  if(!state.bank.slots[index])return
  state.slot=index;marks.reset([index]);$('find').value=''
  renderList(true)
  rememberSession()
}
function choosePattern(index){
  const play=player.playing
  player.stop();disk=null;state.patternMode=true;receipt=null
  state.pattern=(index+16)%16;renderGrid()
  if(play)togglePlay()
}
function chooseTrack(i,follow=true){
  state.track=i
  grid.querySelectorAll('[data-row]').forEach(n=>n.classList.toggle('chosen',+n.dataset.row===i))
  const slot=sequence()[part(i)]
  if(follow&&!pickedSample)followSlot(slot)
  renderEditor()
  rememberSession()
}
const assignHint=t('Click to assign the selected Library sample','Kliknij, aby przypisać zaznaczony sampel z Biblioteki')
function assignSample(track,slot){
  if(transfer||painting||!state.bank.slots[slot])return
  state.track=track
  changePattern(p=>p[part(track)]=slot)
  chooseTrack(track,false)
  reveal('editor')
}
function assignSelected(track){
  const ids=marks.selection
  if(ids.length!==1||!state.bank.slots[ids[0]]){
    reveal('library')
    notify(t('Select one recording in Library first.','Najpierw zaznacz jedno nagranie w Bibliotece.'))
    return
  }
  assignSample(track,ids[0])
}
function renderEditor(){
  const p=sequence(),k=part(state.track)
  $('trackTabs').replaceChildren(...Array.from({length:10},(_,i)=>{
    const b=button(pad(i+1,2),()=>chooseTrack(i))
    b.setAttribute('aria-pressed',i===state.track)
    return b
  }))
  const options=state.bank.slots.map((s,i)=>new Option('SLOT '+pad(i)+'   '+caption(s),i))
  $('assignSlot').textContent=options[p[k]].text
  $('hearTrack').disabled=!state.bank.slots[p[k]]
  $('slotChoice').replaceChildren(...options);$('slotChoice').value=p[k]
  $('slotChoice').onchange=e=>{
    const index=+e.target.value
    pickedSample=false
    changePattern(d=>{d[k]=index})
    followSlot(index)
  }
  $('editorSteps').replaceChildren(...Array.from({length:16},(_,i)=>{
    const b=button(pad(i+1,2),()=>toggleBit(k+2,i),'editorPad')
    b.dataset.step=i;b.dataset.track=state.track
    b.oncontextmenu=e=>{e.preventDefault();toggleBit(8,i)}
    hint(b,t('Click for a hit. Right-click for active step.','Klik zmienia uderzenie. Prawy klik zmienia aktywny krok.'))
    return b
  }))
  const controls=[[t('Volume','Głośność'),0],[t('Pan','Panorama'),64],[t('Speed','Prędkość'),0]]
  $('params').replaceChildren(...controls.map(([label,offset],j)=>{
    const pos=k+10+j
    const a=slider(label,-offset,127-offset,(p[pos]&127)-offset)
    const fill=()=>a.r.style.setProperty('--fill',100*(a.value()+offset)/127+'%')
    fill();a.r.addEventListener('input',fill)
    a.r.onchange=()=>changePattern(d=>{d[pos]=(d[pos]&128)|(a.value()+offset)})
    return a.label
  }))
  const flags=[['Mute',16],['Loop',2],['Reverse',8],['Motion',1]]
  $('flags').replaceChildren(...flags.map(([name,flag])=>{
    const b=button(name,()=>changePattern(d=>{d[k+9]^=flag}))
    b.setAttribute('aria-pressed',!!(p[k+9]&flag)!==(flag===16))
    return b
  }))
  paintView()
  markTracks()
}
function markTracks(){
  const old=changes.reference(200+state.pattern,opened).patterns[state.pattern]
  const p=sequence()
  grid.querySelectorAll('.trackNo').forEach((number,i)=>{
    const start=part(i)
    const changed=stars.patterns.includes(state.pattern)&&
      p.subarray(start,part(i+1)).some((byte,j)=>old[start+j]!==byte)
    const tab=$('trackTabs').children[i]
    number.classList.toggle('changed',changed)
    tab.textContent=pad(i+1,2)+(changed?'*':'')
    const label='Track '+tab.textContent+(changed?t(' · Edited',' · Zmieniony'):'')
    hint(number,label+' · Slot '+number.textContent+' · '+assignHint)
    hint(tab,label)
  })
}
function toggleBit(at,i){changePattern(p=>setBit(p,at,i,!(bits(p,at)&(1<<i))))}

const list=$('sampleList')
let pickedSample=false
const marks=new MultiSelect(list,{
  selectable:i=>!!state.bank.slots[i],
  single:(id,click)=>{
    selectSlot(id,click)
    pickedSample=!!state.bank.slots[id]
  },
  play:id=>{
    if(!state.bank.slots[id])return
    disk=null;state.slot=id;setMode(false);renderSound()
    player.preview(sound(),0,state.loop)
  },
  move:direction=>{
    const ids=filledSelection()
    const order=shiftOrder(200,ids,direction)
    if(order)reorder(order,ids)
  },
  remove:deleteSelection,
  undo,
  changed:ids=>{
    const n=ids.filter(i=>state.bank.slots[i]).length
    if(n!==1)pickedSample=false
    $('selectedCount').textContent=n>1?'✓ '+n:''
    $('selectedCount').title=t('Selected samples','Zaznaczone sample')
    $('count').hidden=n>1
  }
})
marks.reset([state.slot])
const filledSelection=()=>marks.selection.filter(i=>state.bank.slots[i])
function restoreSelection(){
  const selection=marks.snapshot(),slot=state.slot
  return ()=>{state.slot=slot;marks.reset(...selection)}
}
function deleteSelection(){
  const ids=filledSelection()
  if(!ids.length)return
  ask(t('Remove samples','Usuń sample')+' ('+ids.length+')?',
    t('This clears the selected slots. Tracks using them will fall silent. Ctrl+Z restores the group.','Zaznaczone sloty zostaną wyczyszczone. Korzystające z nich tracki zamilkną. Ctrl+Z przywróci całą grupę.'),
    t('Remove','Usuń'),()=>{
      player.stop()
      const restore=restoreSelection(),old=ids.map(i=>state.bank.slots[i])
      remember(()=>{ids.forEach((i,j)=>state.bank.slots[i]=old[j]);restore()},old.reduce((n,s)=>n+s.pcm.byteLength,0))
      ids.forEach(i=>state.bank.slots[i]=null)
      const next=state.bank.slots.findIndex((s,i)=>s&&i>=ids[0])
      state.slot=next<0?Math.max(0,state.bank.slots.findLastIndex(Boolean)):next
      marks.reset([state.slot]);renderAll(true)
      list.focus({preventScroll:true})
    })
}
// A sample and its track assignments move together, including on undo.
function reorder(order,ids){
  const bank=state.bank,old=bank.slots,restore=restoreSelection(),positions=[]
  order.forEach((from,to)=>positions[from]=to)
  if(order.every((from,to)=>from===to))return
  const remap=map=>{
    for(const pattern of bank.patterns)for(let track=0;track<10;track++){
      const index=part(track)
      pattern[index]=map[pattern[index]]
    }
  }
  player.stop()
  bank.slots=order.map(i=>old[i])
  remap(positions)
  const moved=ids.map(i=>positions[i])
  disk=null;state.slot=positions[ids.includes(marks.current)?marks.current:ids[0]]
  marks.reset(moved,state.slot)
  remember(()=>{bank.slots=old;remap(order);restore()})
  renderAll(true);list.focus({preventScroll:true})
}
list.addEventListener('drop',e=>{
  const data=e.dataTransfer.getData('application/x-volcadesk-index')
  const target=e.target.closest('.row')
  if(!target||data===''||!marks.marked.has(+data)||+target.dataset.slot===+data)return
  const ids=filledSelection(),order=Array.from({length:200},(_,i)=>i)
  ids.forEach((id,j)=>{
    const from=order.indexOf(id),to=(+target.dataset.slot+j)%200
    ;[order[to],order[from]]=[order[from],order[to]]
  })
  reorder(order,ids)
})

function renderList(scroll=false) {
  const q=$('find').value.toLowerCase().trim(), rows=[]
  const ids=[]
  state.bank.slots.forEach((s,i)=>{
    const label=caption(s)
    if(!s&&!$('empty').checked) return
    if(q&&!(pad(i)+' '+label.toLowerCase()).includes(q)) return
    const row=el('button','row')
    row.dataset.slot=i
    ids.push(i)
    row.title=slotNumber(i)+'  '+label
    row.append(el('span','rowNumber',slotNumber(i)),el('span','ellipsis',label),
      el('span','seconds',s?duration(s).toFixed(3)+' s':''),
      el('span','size',s?(s.pcm.byteLength/1e6).toFixed(3)+' MB':''))
    if(!s) row.classList.add('empty')
    row.draggable=!!s
    row.ondragstart=e=>{
      if(!marks.marked.has(i)){marks.reset([i]);marks.paint()}
      e.dataTransfer.setData('application/x-volcadesk-index',String(i))
    }
    row.oncontextmenu=e=>{e.preventDefault();selectSlot(i);editSample()}
    rows.push(row)
  })
  const y=list.scrollTop
  list.replaceChildren(...(rows.length?rows:[el('p','noResults',t('No matching samples','Brak pasujących sampli'))]))
  list.scrollTop=y
  marks.bind(ids)
  if(scroll)marks.paint(true)
}
const fileEdits=new WeakMap()
let disk=null
const monitor=()=>disk?.data||sound()
const scopeView=waveform({player,commit:applyWave,save,exportWav,rename:editSample,
  slotNumber,patternNumber,
  preview:(s,offset,type)=>player.preview(s,offset,type!=='mix'&&state.loop,type==='file')})
function showFile(file,data){
  if(transfer||$('dialog').open)return
  player.stop();state.patternMode=false
  disk={file,data}
  reveal('waveform');renderSound()
  player.preview(data,0,false,true)
}
function applyWave(previous,next,localUndo){
  if(transfer||state.patternMode||monitor()!==previous)return
  player.stop()
  if(disk){
    disk.data=next
    fileEdits.set(disk.file,next)
    renderSound()
    return
  }
  if(localUndo&&history.at(-1)?.wave===previous){undo();return}
  const index=state.slot
  state.bank.slots[index]=next
  remember(()=>{
    disk=null;state.patternMode=false;state.slot=index
    marks.reset([index]);state.bank.slots[index]=previous
  },next.pcm===previous.pcm?0:previous.pcm.byteLength)
  history.at(-1).wave=next
  renderList();renderSound()
}
function renderSound(){
  if(!transfer)rememberSession()
  const s=monitor()
  if(state.patternMode){
    const mask=bits(sequence(),8)
    const steps=Array.from({length:16},(_,i)=>i).filter(i=>mask&(1<<i))
    scopeView.pattern(state,[revision,current,patternNumber(state.pattern),state.bpm,mask].join('/'),steps,patternName(sequence())||'—')
  }else if(disk)scopeView.show(s,{type:'file',name:disk.file.name})
  else scopeView.show(s,{type:'slot',index:state.slot,name:caption(s)})
  displayTransport()
}
async function exportWav(s,name){
  try{
    const file=await renderedWav(s)
    download(file,cleanName(name.replace(/\.[^.]+$/,''))+'-Volca.wav')
    notify(t('Downloaded WAV copy. Original file unchanged.','Pobrano kopię WAV. Oryginał pozostał bez zmian.'))
  }catch(e){problem(e,t('WAV export','Eksport WAV'))}
}
function displayTransport() {
  displayDeck()
  $('run').classList.toggle('on',player.playing)
  $('run').replaceChildren(icon(player.playing?'stop':'play'),el('span',null,player.playing?t('Stop pattern','Zatrzymaj'):t('Play pattern','Graj pattern')))
  $('run').disabled=!bits(sequence(),8)
}
function animate() {
  const step=player.position()
  if(step!==stepNow) {
    document.querySelectorAll('#grid .current').forEach(n=>n.classList.remove('current'))
    if(step>=0) document.querySelectorAll('#grid [data-step="'+step+'"]').forEach(n=>n.classList.add('current'))
    $('knob').classList.toggle('beat',step>=0 && step%4===0)
    stepNow=step
  }
  const pos=player.previewVoice ? Math.max(0,player.ctx.currentTime-player.previewStart)/player.previewDuration%1 : 0
  const point=state.patternMode&&player.playing?player.cyclePosition():player.previewVoice?pos:null
  scopeView.cursor(point)
  displayPosition(transfer?transfer.pct/100:receipt?receipt.pct/100:point||0)
  requestAnimationFrame(animate)
}
function changePattern(fn) {
  const i=state.pattern, old=sequence().slice()
  fn(sequence())
  if(sequence().every((n,k)=>n===old[k]))return
  remember(()=>{state.pattern=i; state.bank.patterns[i]=old})
  renderGrid()
}
const renameHint=t('Right-click to rename','Prawy klik zmienia nazwę')
const patternTitle=i=>patternNumber(i)+'  '+(patternName(state.bank.patterns[i])||'Pattern '+pad(i+1,2))
function updatePatternLabel(i){
  const row=$('patterns').children[i],title=patternTitle(i)
  row.firstElementChild.textContent=patternNumber(i)
  row.title=title+' · '+renameHint
  $('pattern').options[i].text=title
}
function renderGrid(){
  closeCopy()
  const p=sequence(), options=state.bank.patterns.map((pattern,i)=>new Option(patternTitle(i),i))
  $('pattern').replaceChildren(...options)
  $('pattern').value=state.pattern
  const patternList=$('patterns'),offset=patternList.scrollTop
  patternList.replaceChildren(...state.bank.patterns.map((pattern,i)=>{
    const name=patternName(pattern)
    const b=button('',()=>{choosePattern(i);reveal('editor')},'patternName'+(i===state.pattern?' selected':'')+(name?'':' empty'))
    b.append(el('b','',patternNumber(i)),el('span','ellipsis',name||'—'))
    b.title=options[i].text+' · '+renameHint
    b.oncontextmenu=e=>{e.preventDefault();if(state.pattern!==i)choosePattern(i);renamePattern()}
    return b
  }))
  patternList.scrollTop=offset
  const frag=document.createDocumentFragment()
  for(let i=-1;i<10;i++) {
    const pos=part(i), index=p[pos], s=state.bank.slots[index]
    if(i<0) frag.append(el('div','gridHeader',t('Slot  Sample','Slot  Sampel')))
    else {
      const row=el('div','track'+(p[pos+9]&16?'':' muted'))
      row.dataset.row=i;row.classList.toggle('alt',i%2===1);row.classList.toggle('chosen',i===state.track)
      const number=button(pad(index),()=>assignSelected(i),'trackNo')
      const name=button('',()=>{chooseTrack(i);reveal('editor')},'trackName')
      name.append(el('span','ellipsis',s?caption(s):'—'))
      hint(name,t('Edit track ','Edytuj track ')+(i+1)+' · '+pad(index)+' '+caption(s))
      const mute=button('',()=>changePattern(d=>{d[pos+9]^=16}),'mute')
      mute.append(icon(p[pos+9]&16?'speaker':'muted'))
      hint(mute,(p[pos+9]&16?t('Mute','Wycisz'):t('Unmute','Włącz'))+' '+pad(i+1,2))
      mute.setAttribute('aria-pressed',!(p[pos+9]&16))
      row.append(number,name,mute);frag.append(row)
    }
    for(let g=0;g<4;g++) {
      const group=el('div','group')
      group.dataset.row=i;group.classList.toggle('alt',i%2===1);group.classList.toggle('chosen',i===state.track)
      for(let j=0;j<4;j++) {
        const step=g*4+j
        const b=el('button',i===-1?'stepNo':'pad')
        b.classList.toggle('down',j===0)
        b.dataset.step=step
        b.dataset.track=i
        if(i<0) {
          b.textContent=String(step+1)
          hint(b,t('Active step ','Aktywny krok ')+(step+1))
        }else hint(b,caption(s)+' · '+t('Step ','Krok ')+(step+1))
        group.append(b)
      }
      frag.append(group)
    }
  }
  $('grid').replaceChildren(frag)
  stepNow=-2
  renderEditor()
  renderSound()
}
function paintView(){
  const p=sequence()
  for(const b of document.querySelectorAll('#grid [data-step], #editorSteps [data-step]')){
    const i=+b.dataset.track, step=+b.dataset.step
    const active=!!(bits(p,8)&(1<<step)), hit=i>=0&&!!(bits(p,part(i)+2)&(1<<step))
    b.classList.toggle('skip',!active)
    b.classList.toggle('hit',hit)
    if(i<0) b.textContent=active?String(step+1):'×'
    b.setAttribute('aria-pressed',i<0?active:hit)
  }
}
function renderAll(scroll=false){renderHeader();renderList(scroll);renderSound();renderGrid()}

function applyPaint(step){
  const g=painting,p=sequence()
  if(!g||g.last===step)return
  for(let i=Math.min(g.last,step);i<=Math.max(g.last,step);i++)setBit(p,g.at,i,g.on)
  g.last=step
  paintView()
}
function finishPaint(abort=false){
  if(!painting)return
  const {p,old,i}=painting
  painting=null
  if(abort)p.set(old)
  else if(!old.every((n,j)=>n===p[j])){
    remember(()=>{state.pattern=i;state.bank.patterns[i]=old})
    updatePatternLabel(i)
    markTracks()
  }
  paintView();renderSound()
}
const grid=$('grid')
grid.oncontextmenu=e=>{if(e.target.closest('[data-step]'))e.preventDefault()}
grid.onpointerdown=e=>{
  const b=e.target.closest('[data-step]')
  if(!b||painting||![0,2].includes(e.button))return
  if(e.pointerType==='touch' && innerWidth<=780)return
  e.preventDefault()
  const step=+b.dataset.step, row=+b.dataset.track, p=sequence()
  if(row>=0&&row!==state.track)chooseTrack(row)
  const at=row<0||e.button===2?8:part(row)+2
  painting={p,old:p.slice(),i:state.pattern,at,on:!(bits(p,at)&(1<<step)),last:step,id:e.pointerId}
  setBit(p,at,step,painting.on)
  grid.setPointerCapture(e.pointerId)
  paintView()
}
grid.onpointermove=e=>{
  if(painting?.id!==e.pointerId)return
  const b=document.elementFromPoint(e.clientX,e.clientY)?.closest('[data-step]')
  if(b)applyPaint(+b.dataset.step)
}
grid.onpointerup=e=>{if(painting?.id===e.pointerId)finishPaint()}
grid.onpointercancel=grid.onlostpointercapture=()=>finishPaint(true)
grid.onclick=e=>{
  if((e.detail!==0 && !(e.pointerType==='touch' && innerWidth<=780))||!e.target.matches('[data-step]'))return
  const row=+e.target.dataset.track,step=+e.target.dataset.step, at=row<0?8:part(row)+2
  changePattern(p=>setBit(p,at,step,!(bits(p,at)&(1<<step))))
}
function dropTrack(target){
  const pad=target.closest('.pad')
  return pad?grid.querySelector('.track[data-row="'+pad.dataset.track+'"]'):target.closest('.track')
}
grid.ondrop=e=>{
  e.preventDefault()
  const data=e.dataTransfer.getData('application/x-volcadesk-index')
  const target=dropTrack(e.target)
  if(target&&data!=='')assignSample(+target.dataset.row,+data)
}
$('assignSlot').ondrop=e=>{
  e.preventDefault()
  const slot=e.dataTransfer.getData('application/x-volcadesk-index')
  if(slot!=='')assignSample(state.track,+slot)
}
function renamePattern(){
  if(transfer||painting)return
  reveal('sequence')
  closeCopy()
  const i=state.pattern,row=$('patterns').children[i]
  if($('patternNameInput'))return $('patternNameInput').focus()
  const field=el('label','patternName selected editing')
  const input=el('input')
  input.id='patternNameInput'
  input.maxLength=32;input.spellcheck=false;input.autocomplete='off'
  input.value=patternName(sequence())
  hint(input,t('Pattern name · Enter to save, Esc to cancel','Nazwa patternu · Enter zatwierdza, Esc anuluje'))
  field.append(el('b','',patternNumber(i)),input)
  row.replaceWith(field)
  function finish(commit,focus){
    if(!field.isConnected)return
    input.onblur=null
    field.replaceWith(row)
    if(commit&&state.pattern===i&&!transfer){
      const name=input.value.trim().replace(/[^\x20-\x7e]/g,'?')
      if(name!==patternName(sequence())){
        const old=sequence().slice()
        rename(sequence(),name)
        remember(()=>{state.pattern=i;state.bank.patterns[i]=old})
        // Keep the grid mounted when a click on another control commits the name.
        updatePatternLabel(i)
        row.lastElementChild.textContent=name||'—'
        row.classList.toggle('empty',!name)
        renderSound()
      }
    }
    if(focus)row.focus({preventScroll:true})
  }
  input.onblur=()=>finish(true,false)
  input.onkeydown=e=>{
    if(e.isComposing)return
    if(e.key==='Escape'||e.key==='Enter'||((e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==='s')){
      e.preventDefault();e.stopPropagation()
      finish(e.key!=='Escape',true)
      if(e.key.toLowerCase()==='s')save()
    }
  }
  field.scrollIntoView({block:'nearest',inline:'nearest'})
  input.focus({preventScroll:true});input.select()
}
function closeCopy(){
  $('copyBar').hidden=true
  $('patternActions').hidden=false
}
function copyPattern(){
  const target=$('copyTarget'),source=state.pattern
  $('patternActions').hidden=true
  $('copyBar').hidden=false
  $('copySource').textContent='PTN '+pad(source+1,2)+' →'
  const placeholder=new Option(t('Choose a destination','Wybierz cel'),'')
  placeholder.disabled=true
  target.replaceChildren(placeholder)
  for(const entry of $('pattern').options)if(+entry.value!==source)target.add(new Option(entry.text,entry.value))
  target.value=''
  target.onchange=()=>{
    $('applyCopy').disabled=!target.value
    $('applyCopy').textContent=target.value?t('Replace ','Zastąp ')+pad(+target.value+1,2):t('Copy','Kopiuj')
  }
  target.onchange()
  target.focus()
}
$('copyBar').onkeydown=e=>{
  if(e.key!=='Escape')return
  e.preventDefault();e.stopPropagation()
  closeCopy();$('copyPattern').focus()
}
function applyCopy(){
  const value=$('copyTarget').value,i=+value,source=state.pattern
  if(transfer||!value||source===i||!state.bank.patterns[i])return
  const old=state.bank.patterns[i],next=sequence().slice()
  if(!old.every((b,j)=>b===next[j])){
    state.bank.patterns[i]=next
    remember(()=>{state.pattern=i;state.bank.patterns[i]=old})
  }
  choosePattern(i)
  $('patterns').children[i].focus({preventScroll:true})
  $('patterns').children[i].scrollIntoView({block:'nearest'})
}
function editSample(){
  const s=sound(),i=state.slot
  if(!s){reveal('explorer');return}
  const name=el('input')
  name.value=s.name;name.maxLength=24
  const rename=()=>{
    const label=name.value.replace(/[^\x20-\x7e]/g,'?').trim()
    close()
    if(s.name===label)return
    state.bank.slots[i]={...s,name:label}
    remember(()=>{state.bank.slots[i]=s;state.slot=i;marks.reset([i])})
    renderAll(true)
  }
  const wav=button(t('Export WAV…','Eksportuj WAV…'),()=>{close();exportWav(s,caption(s))})
  wav.id='wav'
  modal(t('Sample','Sampel')+' '+pad(i),[field(t('Name','Nazwa'),name)],[
    cancelButton(),button(t('Remove','Usuń'),()=>{close();deleteSelection()}),wav,
    primary(t('Rename','Zmień nazwę'),rename)
  ])
  name.onkeydown=e=>{if(e.key==='Enter')rename()}
  name.select()
}
function download(file,name){
  const link=el('a')
  link.download=name
  link.href=URL.createObjectURL(file)
  document.body.append(link);link.click();link.remove()
  setTimeout(()=>URL.revokeObjectURL(link.href),60000)
}
function save(){
  try{
    download(saveBank(state.bank),cleanName(state.name)+'.vlcspllib')
    saved=current;renderHeader()
    notify(t('Library download started','Rozpoczęto pobieranie pliku biblioteki'))
  }catch(e){problem(e,t('Could not export library','Nie można wyeksportować biblioteki'))}
}
async function loadFile(file){
  modal(t('Opening library…','Otwieranie biblioteki…'),[file.name],[],()=>{})
  try{
    const b=await openBank(file)
    reload(b,file.name.replace(/\.vlcspllib$/i,''),'disk',JSON.stringify([file.name,file.size,file.lastModified]))
    close();list.focus({preventScroll:true})
  }catch(e){problem(e,t('Invalid or unsupported library.','Nieprawidłowa lub nieobsługiwana biblioteka.'))}
}
// Preserve native PCM byte for byte. Compressed or non-native audio goes through the decoder.
function nativePcm(buffer){
  const v=new DataView(buffer)
  if(buffer.byteLength<44||v.getUint32(0)!==0x52494646||v.getUint32(8)!==0x57415645)return
  const end=v.getUint32(4,true)+8
  if(end>buffer.byteLength)throw Error('WAV')
  let native=false
  for(let p=12;p+8<=end;){
    const type=v.getUint32(p),n=v.getUint32(p+4,true)
    p+=8
    if(p+n>end)throw Error('WAV')
    if(type===0x666d7420&&n>=16)native=v.getUint16(p,true)===1&&v.getUint16(p+2,true)===1&&
      v.getUint32(p+4,true)===rate&&v.getUint16(p+12,true)===2&&v.getUint16(p+14,true)===16
    if(native&&type===0x64617461){
      if(!n||n%2)throw Error('WAV')
      return new Int16Array(buffer.slice(p,p+n))
    }
    p+=n+(n&1)
  }
}
async function decodeFile(f,check=()=>{}){
  const cached=fileEdits.get(f)
  if(cached){check(cached.pcm.length);return cached}
  if(f.size>64*1024*1024)throw Error('64 MB')
  const name=f.name.replace(/\.[^.]+$/,'').replace(/[^\x20-\x7e]/g,'?').slice(0,24).trimEnd()
  const buffer=await f.arrayBuffer()
  const pcm=nativePcm(buffer)
  if(pcm){check(pcm.length);return sample(name,pcm)}
  const audio=await new OfflineAudioContext(1,1,rate).decodeAudioData(buffer)
  const length=audio.length
  if(!length||length*2>32*1024*1024)throw Error('32 MB PCM')
  check(length)
  const offline=new OfflineAudioContext(1,length,rate)
  const source=offline.createBufferSource()
  source.buffer=audio;source.connect(offline.destination);source.start()
  const mono=await offline.startRendering()
  return {...sample(name,pcm16(mono.getChannelData(0))),converted:true}
}
async function importFiles(files,start=state.slot) {
  const empty=state.bank.slots.map((s,i)=>s?-1:i).filter(i=>i>=0)
  if(files.length>empty.length){notify(t('Not enough empty slots','Za mało pustych slotów'));return}
  if(!files.length)return
  const pos=empty.findIndex(i=>i>=start)
  if(pos>0)empty.push(...empty.splice(0,pos))
  const imported=[]
  let total=size(state.bank)
  const msg=el('p')
  let cancelled=false
  const cancel=()=>{cancelled=true;close()}
  modal(t('Import audio','Import audio'),[msg],[cancelButton(cancel)],cancel)
  player.stop()
  try {
    for(const f of files){
      msg.textContent=f.name
      const data=await decodeFile(f,length=>{
        total+=length*2
        if(total>32*1024*1024)throw Error('32 MB PCM')
      })
      if(cancelled)return
      imported.push(data)
    }
    const apply=()=>{
      if(cancelled)return
      const restore=restoreSelection()
      imported.forEach((s,j)=>state.bank.slots[empty[j]]=s)
      remember(()=>{
        imported.forEach((_,j)=>state.bank.slots[empty[j]]=null)
        restore()
      })
      disk=null;state.patternMode=false;state.slot=empty[0];$('find').value=''
      marks.reset(empty.slice(0,imported.length))
      close();renderAll(true)
      list.focus({preventScroll:true})
      if(total>limit)notify($('memory').title)
    }
    const converted=files.filter((f,i)=>imported[i].converted)
    if(!converted.length)return apply()
    const lines=[
      t('Convert to 16-bit mono PCM at 31,250 Hz? Originals stay on your computer.','Przekonwertować do mono, 16 bitów PCM i 31 250 Hz? Oryginały pozostaną bez zmian na komputerze.'),
      converted.slice(0,6).map(f=>f.name).join(', ')+(converted.length>6?' … +'+(converted.length-6):''),
      t('Library after import   ','Biblioteka po imporcie   ')+(total/1e6).toFixed(4)+' / 8.125 MB'
    ]
    if(total>limit)lines.push(t('Sending disabled until you free ','Wysyłka będzie zablokowana. Zwolnij ')+((total-limit)/1e6).toFixed(6)+' MB.')
    modal(t('Audio conversion','Konwersja audio')+'  ·  '+converted.length,lines,
      [cancelButton(cancel),primary(t('Convert and add','Konwertuj i dodaj'),apply)],cancel)
  } catch(e) {
    if(cancelled)return
    const name=files[imported.length]?.name||''
    const reason=['32 MB PCM','64 MB'].includes(e.message)?t('Import limit','Limit importu')+' '+e.message:t('Unsupported format or damaged audio.','Nieobsługiwany format lub uszkodzone nagranie.')
    modal(t('Import stopped','Import zatrzymany'),[name,reason,t('No changes were made to the library.','Biblioteka pozostała bez zmian.')],[primary('OK',close)])
  }
}
function switchLibrary() {
  const reset=(fn,name,source)=>()=>{close();beforeReplacing(()=>reload(fn(),name,source))}
  modal(t('Library','Biblioteka'),[
    button(t('New empty library','Nowa pusta biblioteka'),reset(emptyBank,t('New library','Nowa biblioteka'),'empty')),
    button(t('Load demo kit','Wczytaj zestaw demo'),reset(kit,demoName,'demo')),
    button(t('Open .vlcspllib…','Otwórz .vlcspllib…'),()=>{close();$('libraryFile').click()})
  ],[cancelButton()])
}
let transfer=null,receipt=null
function reveal(id){$('desktop').dispatchEvent(new CustomEvent('reveal',{detail:id}))}
function releaseMidi(){
  device?.close()
  device=null
  renderHeader()
}
function receive(){
  if(transfer){cancelTransfer();return}
  beforeReplacing(()=>runTransfer())
}
function ranges(ids,pattern=false){
  const fmt=i=>pattern?pad(i+1,2):pad(i)
  const items=[]
  for(let n=0;n<ids.length;n++){
    const start=ids[n]
    while(ids[n+1]===ids[n]+1)n++
    items.push(fmt(start)+(start===ids[n]?'':'–'+fmt(ids[n])))
  }
  return items.join(', ')
}
function confirmSend(){
  if(transfer||painting||size(state.bank)>limit)return
  const {slots,patterns}=changes.diff(state.bank)
  if(!slots.length&&!patterns.length)return
  const removed=slots.filter(i=>!state.bank.slots[i])
  const content=[el('strong','',state.name)]
  if(slots.length)content.push(t('Sample slots','Sloty sampli')+' ('+slots.length+')   '+ranges(slots))
  if(removed.length)content.push(el('strong','danger',t('Clear on the Volca   ','Wyczyść na Volce   ')+ranges(removed)))
  if(patterns.length)content.push(t('Patterns','Patterny')+' ('+patterns.length+')   '+ranges(patterns,true))
  if(state.source!=='usb')content.push(t('Local library. The listed positions can overwrite recordings and patterns on the Volca. Other slots stay intact.','Biblioteka lokalna. Wymienione pozycje mogą nadpisać nagrania i patterny na Volce. Pozostałe sloty zostaną zachowane.'))
  const actions=[cancelButton()]
  const send=(slots,patterns)=>()=>{close();runTransfer({slots,patterns})}
  if(slots.length&&patterns.length){
    content.push(t('Send all writes samples first, then patterns. Sending only patterns keeps the sounds already on the Volca.','„Wyślij wszystko” zapisze najpierw sample, potem patterny. Przy wysyłce samych patternów pozostaną dźwięki z Volki.'))
    actions.push(button(t('Samples','Wyślij sample'),send(slots,[])),button(t('Patterns','Wyślij patterny'),send([],patterns)))
  }
  content.push(t('Back up the Volca and stop its sequencer before writing. Leave USB connected. Esc stops after the current item.','Przed zapisem zrób kopię zawartości Volki i zatrzymaj sekwencer. Nie odłączaj USB. Esc zatrzyma wysyłkę po bieżącej pozycji.'))
  actions.push(primary(actions.length>1?t('Send all','Wyślij wszystko'):t('Send to Volca','Wyślij do Volki'),send(slots,patterns)))
  modal(t('Write to the Volca?','Co zapisać w Volce?'),content,actions)
  actions[0].focus()
}
function lockTransfer(locked){
  for(const node of document.querySelectorAll('section:not(#deck) .content,#deck .controls,#deck .tempo,#deck .deckBottom')){
    node.inert=locked
  }
  if(locked)$('windowMenu').dispatchEvent(new Event('dismiss'))
  $('windowMenu').inert=locked
  for(const id of ['open','save','language','help','view','readVolca'])$(id).disabled=locked
  for(const b of document.querySelectorAll('#deck .titlebar button'))b.inert=locked
  if(locked)$('midi').dataset.busy='1'
  else delete $('midi').dataset.busy
  $('midi').hidden=!locked
  $('midi').querySelector('span').textContent=locked?(transfer.plan?t('Stop sending','Zatrzymaj wysyłkę'):t('Cancel download','Anuluj pobieranie')):''
  $('deck').setAttribute('aria-busy',locked)
}
function endTransfer(message,pct=0){
  const transferPlan=transfer?.plan
  transfer=null
  lockTransfer(false)
  const result=receipt={message,pct}
  if(transferPlan)renderAll()
  else renderHeader()
  displayDeck()
  setTimeout(()=>{if(result===receipt){receipt=null;displayDeck()}},3000)
}
function cancelTransfer(){
  const job=transfer
  if(!job)return
  job.controller.abort()
  if(job.writing){
    job.message=t('Stopping after this item','Kończę bieżącą pozycję')
    displayDeck()
    return
  }
  job.port?.close()
  device=null
  endTransfer(t('Cancelled','Anulowano'))
}
const stages={
  check:t('Checking Volca','Sprawdzam Volkę'),write:t('Sending','Wysyłanie'),
  verify:t('Verifying','Weryfikacja'),complete:t('Sent','Wysłano')
}
async function runTransfer(plan=null){
  if(transfer||painting)return
  const bank=state.bank,version=current
  const start=()=>{if(bank===state.bank&&version===current&&!transfer&&!$('dialog').open)return transferMidi(plan)}
  if(!navigator.locks)return start()
  await navigator.locks.request('VolcaDesk.volca-sample-2.midi',{ifAvailable:true},lock=>{
    if(lock)return start()
    notify(t('A different tab is using MIDI. Try again when it finishes.','Inna karta korzysta z MIDI. Spróbuj ponownie, gdy skończy.'))
  })
}
async function transferMidi(plan){
  if(!navigator.requestMIDIAccess){
    modal('Web MIDI',[t('Use Chrome or Edge over HTTPS and allow MIDI and SysEx.','Otwórz stronę przez HTTPS w Chrome lub Edge i zezwól na MIDI i SysEx.')],[primary('OK',close)])
    return
  }
  const job=transfer={controller:new AbortController(),port:device,pct:0,label:'MIDI',plan,done:0}
  receipt=null;scopeView.cancel();player.stop()
  reveal('deck');lockTransfer(true);$('midi').focus()
  const progress=(step,label,stage='check',done=0)=>{
    if(job!==transfer)return
    job.label=label
    job.done=done
    job.pct=plan?step:Math.floor(step/216*100)
    job.writing=stage==='write'||stage==='verify'
    if(plan&&!job.controller.signal.aborted)job.message=stages[stage]
    displayDeck()
  }
  try{
    if(!device){
      progress(0,t('Allow MIDI / SysEx','Zezwól na MIDI / SysEx'))
      const access=await navigator.requestMIDIAccess({sysex:true})
      if(job!==transfer)return
      progress(0,t('Checking MIDI','Sprawdzam MIDI'))
      const port=job.port=new Volca(()=>{
        if(device!==port)return
        device=null;renderHeader()
        if(!transfer)notify(midiErrors.lost)
      })
      await port.open(access)
      if(job!==transfer){port.close();return}
      device=port;renderHeader()
    }
    progress(0,'MIDI')
    if(plan){
      await device.upload(state.bank,changes,plan,job.controller.signal,progress)
      if(job!==transfer)return
      endTransfer(t('Sent and verified','Wysłano i sprawdzono'),100)
      notify(t('Confirmed positions   ','Potwierdzone pozycje   ')+job.done)
    }else{
      const bank=await device.download(job.controller.signal,progress,true)
      if(job!==transfer)return
      const name='Volca-'+new Date().toISOString().slice(0,19).replace(/[:T]/g,'-')
      reload(bank,name,'usb')
      endTransfer(t('Read complete','Pobrano'),100)
      reveal('library');list.focus({preventScroll:true})
      notify(t('Read complete. Save a copy to keep it.','Pobrano. Zapisz kopię, żeby zachować bibliotekę.'))
    }
  }catch(e){
    if(job!==transfer)return
    job.port?.close();device=null
    if(e.message==='cancel'){endTransfer(t('Cancelled','Anulowano'));return}
    endTransfer(plan?t('Send error','Błąd wysyłki'):t('Read error','Błąd odbioru'))
    const extra=e.excess?'  +'+(e.excess/1e6).toFixed(6)+' MB':''
    const detail=plan&&job.writing?t('The Volca may have saved some positions. The local library is intact.','Volca mogła zapisać część pozycji. Lokalna biblioteka pozostała bez zmian.'):t('The open library is unchanged.','Bieżąca biblioteka pozostała bez zmian.')
    problem(e,job.label+extra+'  ·  '+detail)
  }
}
function help(){guide('deck')}
function tempo(n) {
  state.bpm=Math.max(40,Math.min(240,Math.round(n)))
  $('bpm').value=state.bpm
  renderSound()
  $('knob').style.setProperty('--angle',((state.bpm-140)*1.4)+'deg')
  $('knob').setAttribute('aria-valuenow',state.bpm)
}
let dragTempo
$('knob').onpointerdown=e=>{
  dragTempo={y:e.clientY,x:e.clientX,tempo:state.bpm}
  $('knob').setPointerCapture(e.pointerId)
}
$('knob').onpointermove=e=>{if(dragTempo)tempo(dragTempo.tempo+((dragTempo.y-e.clientY)+(e.clientX-dragTempo.x))*(e.shiftKey?.1:1))}
$('knob').onlostpointercapture=()=>dragTempo=null
$('knob').ondblclick=()=>tempo(120)
$('knob').onwheel=e=>{e.preventDefault();tempo(state.bpm-Math.sign(e.deltaY))}
$('knob').onkeydown=e=>{if(e.key.startsWith('Arrow')){e.preventDefault();tempo(state.bpm+(['ArrowUp','ArrowRight'].includes(e.key)?1:-1))}}
$('bpm').onchange=()=>tempo(+$('bpm').value||120)
$('vol').oninput=e=>{player.setVolume(e.target.value/100);$('volRead').textContent=e.target.value+'%';rememberSession()}
function advance(delta){
  if(state.patternMode)return choosePattern(state.pattern+delta)
  let j=state.slot
  for(let n=0;n<200;n++) {
    j=(j+200+delta)%200
    if(state.bank.slots[j])return selectSlot(j,true,true)
  }
}
function togglePlay(){
  disk=null;state.patternMode=true;renderSound()
  if(bits(sequence(),8))player.play()
}
const controls={
  open:()=>$('libraryFile').click(),save,midi:cancelTransfer,readCommand:receive,readVolca:receive,disconnect:releaseMidi,
  sendVolca:confirmSend,help,switchBank:switchLibrary,
  sampleMode:()=>setMode(false),patternMode:()=>setMode(true),
  prevPattern:()=>choosePattern(state.pattern-1),nextPattern:()=>choosePattern(state.pattern+1),
  preview:()=>state.patternMode?togglePlay():player.preview(monitor(),0,state.loop,!!disk),stop:()=>{player.stop();scopeView.resetPosition()},next:()=>advance(1),prev:()=>advance(-1),
  repeat:()=>{state.loop=!state.loop;if(player.previewVoice)player.preview(monitor(),0,state.loop,!!disk);displayTransport()},
  run:togglePlay,renamePattern,copyPattern,applyCopy,cancelCopy:closeCopy,undo,
  assignSlot:()=>assignSelected(state.track),
  hearTrack:()=>player.preview(state.bank.slots[sequence()[part(state.track)]]),
  clear:()=>ask(t('Clear hits?','Usunąć uderzenia?'),t('Clear all 10 tracks in this pattern. Sample assignments and track settings stay in place.','Usuniesz uderzenia ze wszystkich 10 tracków bieżącego patternu. Przypisania i ustawienia pozostaną bez zmian.'),t('Clear','Wyczyść'),()=>changePattern(p=>{
    for(let i=0;i<10;i++)p.fill(0,part(i)+2,part(i)+4)
  })),
  language:()=>{const u=new URL(location.href);u.searchParams.set('lang',pl?'en':'pl');location.assign(u)}
}
for(const [id,action] of Object.entries(controls))$(id).onclick=action
for(const [id,title] of Object.entries({
  prev:t('Previous','Poprzedni'),next:t('Next','Następny'),preview:t('Play','Odtwórz'),
  stop:'Stop',repeat:t('Loop sample','Zapętl sampel'),renamePattern:t('Rename in the pattern list','Zmień nazwę na liście patternów'),
  hearTrack:t('Preview the assigned sample','Odsłuchaj przypisany sampel'),
  assignSlot:assignHint,
  knob:t('Drag or scroll to adjust tempo','Przeciągnij lub użyj kółka, aby zmienić tempo'),undo:'Ctrl+Z',
}))hint($(id),title)
$('language').querySelector('.shortcut').textContent=t('Polski','English')
$('find').placeholder=t('Sample','Sampel')
$('find').title=t('Search samples','Szukaj sampli')
$('find').oninput=()=>renderList()
$('empty').onchange=()=>{
  renderList(true);rememberSession()
  list.focus({preventScroll:true})
}
$('desktop').addEventListener('pointerdown',e=>{
  if(receipt){receipt=null;displayDeck()}
  if(!e.target.closest('.edge,.titlebar button'))selectPane(e.target.closest('section')?.id)
},true)
$('pattern').onchange=e=>choosePattern(+e.target.value)
function incoming(files,slot){
  if(transfer||!files.length||$('dialog').open)return
  if(files.some(f=>/\.vlcspllib$/i.test(f.name))) {
    if(files.length===1)beforeReplacing(()=>loadFile(files[0]))
    else notify(t('Open one library at a time','Otwórz jedną bibliotekę naraz'))
  } else importFiles(files,slot)
}
$('libraryFile').onchange=e=>{incoming([...e.target.files]);e.target.value=''}
let dropTarget=null
function markDropTarget(node){
  if(node===dropTarget)return
  dropTarget?.classList.remove('dropTarget')
  dropTarget=node
  node?.classList.add('dropTarget')
}
function previewDrop(e){
  if(transfer||$('dialog').open)return markDropTarget(null)
  const types=e.dataTransfer.types
  const sample=types.includes('application/x-volcadesk-index')
  const file=types.includes('Files')||types.includes('application/x-volcadesk-file')
  let node=(sample||file)?e.target.closest('#sampleList .row'):null
  if(!node&&file&&$('library').contains(e.target))node=list
  if(!node&&sample&&!painting)node=grid.contains(e.target)?dropTrack(e.target):e.target.closest('#assignSlot')
  markDropTarget(node)
}
window.ondragenter=previewDrop
window.ondragover=e=>{e.preventDefault();previewDrop(e)}
window.ondragleave=e=>{if(!e.relatedTarget)markDropTarget(null)}
for(const event of ['dragend','drop','blur'])window.addEventListener(event,()=>markDropTarget(null),true)
window.ondrop=e=>{e.preventDefault();incoming([...e.dataTransfer.files],e.target.closest('#sampleList .row')?.dataset.slot)}
window.addEventListener('keydown',e=>{
  if(e.key==='Escape')markDropTarget(null)
  if($('dialog').open)return
  if((e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==='d'&&!e.altKey&&!e.shiftKey){
    e.preventDefault();e.stopImmediatePropagation()
    $('patternNameInput')?.blur()
    if(!e.repeat&&!transfer&&!painting)receive()
  }else if(transfer){
    if(e.key==='Escape')cancelTransfer()
    if(e.key!=='Tab')e.preventDefault()
    e.stopImmediatePropagation()
  }
},true)
window.addEventListener('keydown',e=>{
  if($('dialog').open||painting||['INPUT','SELECT','TEXTAREA'].includes(e.target.tagName))return
  const key=e.key.toLowerCase()
  if((e.target.closest('#windowMenu')||e.target.id==='view')&&!e.ctrlKey&&!e.metaKey)return
  if(e.ctrlKey||e.metaKey){
    const action={o:controls.open,s:save,z:undo}[key]
    if(action){e.preventDefault();action()}
  }else if(key===' '&&!e.repeat){
    e.preventDefault()
    if(player.playing||player.previewVoice)controls.stop()
    else controls.preview()
  }
  else if(key==='escape')player.stop()
  else if(key==='arrowup'||key==='arrowdown'){e.preventDefault();advance(key==='arrowup'?-1:1)}
})
window.addEventListener('beforeunload',e=>{if(dirty()||transfer){e.preventDefault();e.returnValue=true}})
window.addEventListener('pagehide',()=>{
  cancelTransfer();player.stop();device?.close();device=null
})
window.addEventListener('pageshow',e=>{if(e.persisted)renderHeader()})
desktop(guide,scopeView.redraw,selectPane)
explorer(state.bank,player,incoming,decodeFile,showFile)
$('desktop').inert=$('windowMenu').inert=true
const sessionStore=await sessions(()=>({...state,changes,opened,dirty:dirty(),volume:$('vol').value,empty:$('empty').checked}),(data,interactive)=>{
  if(interactive){
    player.stop();history.length=0;current=++revision
    disk=null;pickedSample=false;receipt=null
    $('find').value=''
  }
  for(const key of Object.keys(state))state[key]=data[key]
  changes=data.changes
  opened=data.opened??editOrigin(state.source==='demo'?kit():state.bank,state.source)
  saved=data.dirty?-1:current
  marks.reset([state.slot])
  $('empty').checked=data.empty
  $('vol').value=data.volume
  $('vol').dispatchEvent(new Event('input'))
  if(interactive){renderAll(true);tempo(state.bpm);reveal('library')}
},beforeReplacing)
$('desktop').inert=$('windowMenu').inert=false
renderAll(true)
tempo(state.bpm)
rememberSession=sessionStore.schedule
animate()
showVisits()
