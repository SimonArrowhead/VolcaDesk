import {rate, limit, pad, part, bits, setBit, patternName, rename, emptyBank, size, duration, ratio, pcm16, sample, openBank, saveBank, wav} from './bank.js'
import {kit, Player} from './sound.js?desk=3'
import {Volca} from './midi.js'
import {$,el,t,pl,icon,button,hint,notify,modal,close,cancelButton,primary,ask,field,toggle,slider,draw} from './ui.js?desk=3'
import {desktop} from './desktop.js?desk=3'
import {explorer} from './explorer.js?desk=3'

import {guide} from './guide.js'
import {MultiSelect,shiftOrder} from './selection.js'

const demoName=t('Demo library','Biblioteka demo')
const state={bank:kit(),pattern:0,slot:0,bpm:120,loop:false,name:demoName,source:'demo',track:0,patternMode:false}
const player=new Player(state, displayTransport)
const history=[]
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
  cancel:t('Cancelled','Anulowano')
}
function problem(e,context='') {
  const err=['SecurityError','NotAllowedError'].includes(e.name)?'permission':e.message
  modal(t('Could not finish','Nie udało się zakończyć'),[context,midiErrors[err]||String(err)],[primary('OK',close)])
}
function renderHeader() {
  $('bankName').textContent=state.name+(dirty()?' *':'')
  $('bankName').title=state.name
  $('switchBank').classList.toggle('dirty',dirty())
  $('undo').disabled=!history.length
  const n=size(state.bank)
  $('count').textContent=state.bank.slots.filter(Boolean).length+' / 200'
  $('storage').textContent=(n/1e6).toFixed(3)+' / 8.125 MB'
  $('memory').classList.toggle('over',n>limit)
  $('memory').title=n>limit?t('Above device capacity by ','Przekroczenie pojemności o ')+((n-limit)/1e6).toFixed(4)+' MB':t('Sample memory','Pamięć sampli')
  $('meter').replaceChildren(...Array.from({length:22},(_,i)=>el('span',i<Math.ceil(n*22/limit)?'used':'')))
  $('midi').querySelector('span').textContent=device?t('Read Volca','Pobierz z Volki'):t('Connect MIDI','Połącz MIDI')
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
  player.stop();last.undo();current=last.previous
  renderAll(true)
}
function reload(bank,name,source) {
  player.stop()
  history.length=0
  state.bank=bank;state.name=name;state.source=source
  state.pattern=0;state.track=0;state.patternMode=false
  state.slot=Math.max(0,bank.slots.findIndex(Boolean))
  marks.reset([state.slot])
  $('empty').checked=!size(bank)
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
  if(play)setMode(false)
  player.endPreview()
  state.slot=index;marks.reset([index])
  if(scroll) $('find').value=''
  renderList(scroll); renderSound()
  if(play && sound())player.preview(sound(),0,state.loop)
}
const displayMasks=[63,6,91,79,102,109,125,7,127,111]
const leds=Array.from({length:48},()=>el('span'))
$('progress').replaceChildren(...leds)
let progress=-1
function displayPosition(value){
  const n=Math.floor(value*leds.length)
  if(n===progress)return
  progress=n;leds.forEach((s,i)=>s.classList.toggle('used',i<n))
}
function displayDeck(){
  const pat=state.patternMode
  const digits=pat?' '+pad(state.pattern+1,2):pad(state.slot)
  if($('digits').dataset.value!==digits){
    $('digits').dataset.value=digits
    $('digits').setAttribute('aria-label',digits.trim())
    $('digits').replaceChildren(...[...digits].map(d=>{
      const n=el('span','digit'),mask=d===' '?0:displayMasks[+d]
      for(let j=0;j<7;j++)n.append(el('i',mask&(1<<j)?'lit':''))
      return n
    }))
  }
  $('mode').textContent=pat?'PATTERN':'SAMPLE'
  $('playingName').textContent=pat?(patternName(sequence())||'—'):caption(sound())
  $('playingState').textContent=(pat?player.playing:player.previewVoice)?'▶ PLAY':'STOP'
  const steps=bits(sequence(),8).toString(2).replaceAll('0','').length
  $('playingTime').textContent=pat?t('Cycle ','Cykl ')+(steps*15/state.bpm).toFixed(3)+' s':sound()?duration(sound()).toFixed(3)+' s':'—'
  $('patternMode').setAttribute('aria-pressed',pat)
  $('sampleMode').setAttribute('aria-pressed',!pat)
  $('preview').disabled=pat?!bits(sequence(),8):!sound()
  $('preview').classList.toggle('on',pat?player.playing:!!player.previewVoice)
  $('repeat').disabled=pat
  $('repeat').classList.toggle('on',pat||state.loop)
  $('repeat').setAttribute('aria-pressed',pat||state.loop)
  $('repeat').textContent=pat?t('Ptn loop','Pętla PTN'):t('Loop','Pętla')
}
function setMode(pat){
  if(state.patternMode!==pat)player.stop()
  state.patternMode=pat;displayDeck()
}
function choosePattern(index){
  const play=player.playing
  player.stop();state.patternMode=true
  state.pattern=(index+16)%16;renderGrid()
  if(play)togglePlay()
}
function chooseTrack(i){
  state.track=i
  grid.querySelectorAll('[data-row]').forEach(n=>n.classList.toggle('chosen',+n.dataset.row===i))
  const slot=sequence()[part(i)]
  if(state.bank.slots[slot])selectSlot(slot,false,true)
  renderEditor()
}
function renderEditor(){
  const p=sequence(),k=part(state.track)
  $('trackTabs').replaceChildren(...Array.from({length:10},(_,i)=>{
    const b=button(pad(i+1,2),()=>chooseTrack(i))
    b.setAttribute('aria-pressed',i===state.track)
    return b
  }))
  const options=state.bank.slots.map((s,i)=>new Option('SLOT '+pad(i)+'   '+caption(s),i))
  $('slotChoice').replaceChildren(...options);$('slotChoice').value=p[k]
  $('slotChoice').onchange=e=>{
    const index=+e.target.value
    changePattern(d=>{d[k]=index})
    if(state.bank.slots[index])selectSlot(index,false,true)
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
}
function toggleBit(at,i){changePattern(p=>setBit(p,at,i,!(bits(p,at)&(1<<i))))}

const list=$('sampleList')
const marks=new MultiSelect(list,{
  selectable:i=>!!state.bank.slots[i],
  single:(id,click)=>selectSlot(id,click),
  play:id=>{
    if(!state.bank.slots[id])return
    state.slot=id;setMode(false);renderSound()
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
  state.slot=positions[ids.includes(marks.current)?marks.current:ids[0]]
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
    row.title=pad(i)+'  '+label
    row.append(el('span','rowNumber',pad(i)),el('span','ellipsis',label),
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
function renderSound() {
  const s=sound()
  $('slot').textContent=pad(state.slot)
  $('soundName').textContent=caption(s)
  $('sampleInfo').textContent=s?'PCM   31 250 Hz    ·    '+(s.pcm.byteLength/1e6).toFixed(3)+' MB':''
  $('sampleTime').textContent=s?duration(s).toFixed(3)+' s':'—'
  $('sampleLevel').textContent=s?t('Speed  ','Prędkość  ')+ratio(s).toFixed(2)+'×    •    '+t('Level  ','Poziom  ')+Math.round(s.level/655.35)+'%':''
  $('timeAxis').replaceChildren(...Array.from({length:9},(_,i)=>el('span',null,s?(duration(s)*i/8).toFixed(duration(s)<1?3:2)+'s':'—')))
  $('preview').disabled=$('wav').disabled=!s
  $('editSample').querySelector('span').textContent=s?t('Edit','Edytuj'):t('Add','Dodaj')
  draw($('wave'),s?.pcm)
  displayTransport()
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
  const point=player.external?0:pos
  $('cursor').style.left=point*100+'%'
  displayPosition(state.patternMode?(step+1)/16:point)
  requestAnimationFrame(animate)
}
function changePattern(fn) {
  const i=state.pattern, old=sequence().slice()
  fn(sequence())
  if(sequence().every((n,k)=>n===old[k]))return
  remember(()=>{state.pattern=i; state.bank.patterns[i]=old})
  renderGrid()
}
function renderGrid(){
  const p=sequence(), options=state.bank.patterns.map((pattern,i)=>new Option(pad(i+1,2)+'  '+(patternName(pattern)||t('Pattern','Pattern')+' '+pad(i+1,2)),i))
  $('pattern').replaceChildren(...options)
  $('pattern').value=state.pattern
  const patternList=$('patterns'),offset=patternList.scrollTop
  patternList.replaceChildren(...state.bank.patterns.map((pattern,i)=>{
    const name=patternName(pattern)
    const b=button('',()=>choosePattern(i),'patternName'+(i===state.pattern?' selected':'')+(name?'':' empty'))
    b.append(el('b','',pad(i+1,2)),el('span','ellipsis',name||'—'))
    b.title=options[i].text
    b.oncontextmenu=e=>{e.preventDefault();choosePattern(i);patternOptions()}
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
      const name=button('',()=>{chooseTrack(i);editTrack(i)},'trackName')
      name.append(el('span','trackNo',pad(index)),el('span','ellipsis',s?caption(s):'—'))
      hint(name,t('Edit track ','Edytuj track ')+(i+1)+' · '+pad(index)+' '+caption(s))
      const mute=button('',()=>changePattern(d=>{d[pos+9]^=16}),'mute')
      mute.append(icon(p[pos+9]&16?'speaker':'muted'))
      hint(mute,(p[pos+9]&16?t('Mute','Wycisz'):t('Unmute','Włącz'))+' '+pad(i+1,2))
      mute.setAttribute('aria-pressed',!(p[pos+9]&16))
      row.append(name,mute);frag.append(row)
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
  displayTransport()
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
  else if(!old.every((n,j)=>n===p[j]))remember(()=>{state.pattern=i;state.bank.patterns[i]=old})
  paintView();displayTransport()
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
grid.ondragover=e=>{if(e.dataTransfer.types.includes('application/x-volcadesk-index'))e.preventDefault()}
grid.ondrop=e=>{
  e.preventDefault()
  const data=e.dataTransfer.getData('application/x-volcadesk-index')
  const target=e.target.closest('[data-track],.track')
  if(!target||!data||!state.bank.slots[+data])return
  const i=target.matches('.track')?[...grid.querySelectorAll('.track')].indexOf(target):+target.dataset.track
  if(i>=0){changePattern(p=>p[part(i)]=+data);chooseTrack(i)}
}
function editTrack(i){
  const k=part(i),p=sequence(),slots=el('select')
  state.bank.slots.forEach((s,j)=>slots.add(new Option(pad(j)+'  '+caption(s),j)))
  slots.value=p[k]
  const level=slider(t('Level','Poziom'),0,127,p[k+10]&127)
  const pan=slider(t('Pan','Panorama'),-64,63,(p[k+11]&127)-64)
  const speed=slider(t('Speed','Prędkość'),0,127,p[k+12]&127)
  const reverse=toggle(t('Reverse','Odwróć'),p[k+9]&8)
  const loop=toggle(t('Loop','Pętla'),p[k+9]&2)
  const play=button(t('Preview','Odsłuch'),()=>player.preview(state.bank.slots[+slots.value]))
  modal('Track '+pad(i+1,2),[field(t('Sample','Sampel'),slots),level.label,pan.label,speed.label,reverse.label,loop.label],
    [cancelButton(),play,primary(t('Apply','Zastosuj'),()=>{
      changePattern(p=>{
        p[k]=+slots.value
        p[k+9]=(p[k+9]&~10)|(reverse.control.checked?8:0)|(loop.control.checked?2:0)
        ;[level.value(),pan.value()+64,speed.value()].forEach((value,j)=>p[k+10+j]=(p[k+10+j]&128)|value)
      })
      close()
      if(state.bank.slots[+slots.value])selectSlot(+slots.value,false,true)
    })])
}
function patternOptions(){
  const name=el('input')
  name.maxLength=32;name.value=patternName(sequence())
  const target=el('select')
  for(let i=0;i<16;i++)if(i!==state.pattern)target.add(new Option(pad(i+1,2)+'  '+(patternName(state.bank.patterns[i])||'—'),i))
  modal(t('Pattern settings','Ustawienia patternu'),[field(t('Name','Nazwa'),name),field(t('Copy to','Kopiuj do'),target)],
    [cancelButton(),button(t('Copy…','Kopiuj…'),()=>{
      const i=+target.value
      ask(t('Replace pattern ','Zastąpić pattern ')+pad(i+1,2)+'?',target.selectedOptions[0].text,t('Copy','Kopiuj'),()=>{
        const old=state.bank.patterns[i]
        state.bank.patterns[i]=sequence().slice()
        rename(state.bank.patterns[i],name.value)
        remember(()=>{state.pattern=i;state.bank.patterns[i]=old})
        state.pattern=i;renderGrid()
      })
    }),primary(t('Rename','Zmień nazwę'),()=>{changePattern(p=>rename(p,name.value));close()})])
}
function editSample() {
  const s=sound(),i=state.slot
  if(!s){$('samplesFile').click();return}
  const name=el('input')
  name.value=s.name;name.maxLength=24
  const frames=s.pcm.length
  const seconds=n=>(n/rate).toFixed(3)+'s'
  const start=slider('Start',0,frames-1,0,seconds),end=slider(t('End','Koniec'),1,frames,frames,seconds)
  const level=slider(t('Level','Poziom'),0,65535,s.level,n=>Math.round(n/655.35)+'%')
  const speed=slider(t('Speed','Prędkość'),Math.min(4096,s.speed||16384),65535,s.speed||16384,n=>(n/16384).toFixed(2)+'×')
  const graph=el('canvas')
  graph.style.cssText='width:100%;height:90px;background:#232426;border-radius:4px'
  const cropped=()=>s.pcm.subarray(start.value(),end.value())
  const altered=()=>({...s, name:name.value===s.name?s.name:name.value.replace(/[^\x20-\x7e]/g,'?').trim(), pcm:cropped().slice(),
    level:level.value(),speed:s.speed===0&&speed.value()===16384?0:speed.value()})
  for(const a of [start,end])a.r.addEventListener('input',()=>{
    if(start.value()>=end.value()){
      if(a===start)end.r.value=start.value()+1
      else start.r.value=end.value()-1
      start.r.oninput();end.r.oninput()
    }
    draw(graph,cropped())
  })
  const replace=slot=>{
    player.endPreview();state.bank.slots[i]=slot;state.slot=i;marks.reset([i])
    remember(()=>{state.bank.slots[i]=s;state.slot=i;marks.reset([i])},s.pcm.byteLength)
    if(!slot)$('empty').checked=true
    close();renderAll(true)
  }
  modal(t('Edit sample','Edytuj sampel')+'  '+pad(i),[field(t('Name','Nazwa'),name),graph,start.label,end.label,level.label,speed.label],[
    button(t('Remove','Usuń'),()=>ask(t('Clear slot ','Wyczyścić slot ')+pad(i)+'?',t('Tracks using it will fall silent.','Tracki z tym samplem zamilkną.'),t('Remove','Usuń'),()=>replace(null))),
    button(t('Preview','Odsłuch'),()=>player.preview(altered())),primary(t('Apply','Zastosuj'),()=>replace(altered()))
  ])
  draw(graph,s.pcm)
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
    reload(b,file.name.replace(/\.vlcspllib$/i,''),'disk')
    close();list.focus({preventScroll:true})
  }catch(e){problem(e,t('Invalid or unsupported library.','Nieprawidłowa lub nieobsługiwana biblioteka.'))}
}
async function decodeFile(f,check=()=>{}){
  if(f.size>64*1024*1024)throw Error('64 MB')
  const audio=await player.ready().decodeAudioData(await f.arrayBuffer())
  const length=Math.max(1,Math.round(audio.duration*rate))
  if(length*2>32*1024*1024)throw Error('32 MB PCM')
  check(length)
  const offline=new OfflineAudioContext(1,length,rate)
  const source=offline.createBufferSource()
  source.buffer=audio;source.connect(offline.destination);source.start()
  const mono=await offline.startRendering()
  return sample(f.name.replace(/\.[^.]+$/,'').replace(/[^\x20-\x7e]/g,'?').slice(0,24),pcm16(mono.getChannelData(0)))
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
    imported.forEach((s,j)=>state.bank.slots[empty[j]]=s)
    const restore=restoreSelection()
    remember(()=>{
      imported.forEach((_,j)=>state.bank.slots[empty[j]]=null)
      restore()
    })
    state.patternMode=false;state.slot=empty[0];$('find').value=''
    marks.reset(empty.slice(0,imported.length))
    close();renderAll(true)
    list.focus({preventScroll:true})
    if(total>limit)notify($('memory').title)
  } catch(e) {if(!cancelled)problem(e,t('Could not decode or fit audio. No files imported.','Nie udało się dodać nagrań. Biblioteka pozostała bez zmian.'))}
}
function switchLibrary() {
  const reset=(fn,name,source)=>()=>{close();beforeReplacing(()=>reload(fn(),name,source))}
  modal(t('Library','Biblioteka'),[
    button(t('New empty library','Nowa pusta biblioteka'),reset(emptyBank,t('New library','Nowa biblioteka'),'empty')),
    button(t('Load demo kit','Wczytaj zestaw demo'),reset(kit,demoName,'demo')),
    button(t('Open .vlcspllib…','Otwórz .vlcspllib…'),()=>{close();$('libraryFile').click()})
  ],[cancelButton()])
}
function releaseMidi(){device?.close();device=null;renderHeader()}

let connecting=0,transfer=null
async function connect() {
  if(device){midiDialog();return}
  if(!navigator.requestMIDIAccess){
    modal('Web MIDI',[t('Open this page over HTTPS in Chrome or Edge to connect a volca sample 2. You can still open and edit a library here.','Połączenie z Volką wymaga Web MIDI. Otwórz stronę przez HTTPS w Chrome lub Edge. Nadal możesz edytować bibliotekę z dysku.')],[primary('OK',close)])
    return
  }
  const task=++connecting
  let port
  const cancel=()=>{connecting++;port?.close();close()}
  modal(t('Connecting to Volca','Łączenie z Volką'),[
    t('Allow MIDI and SysEx when the browser asks. Connect one volca sample 2 by USB.','Zezwól na MIDI i SysEx w przeglądarce. Podłącz jedną volca sample 2 przez USB.')
  ],[cancelButton(cancel)],cancel)
  try {
    const access=await navigator.requestMIDIAccess({sysex:true})
    if(connecting!==task)return
    port=new Volca(()=>{
      if(device!==port)return
      device=null;renderHeader()
      if(!transfer && $('dialog').open && $('readButton'))close()
      notify(midiErrors.lost)
    })
    await port.open(access)
    if(connecting!==task){port.close();return}
    device=port
    renderHeader()
    midiDialog()
  }catch(e){if(task===connecting)problem(e,t('MIDI connection','Połączenie MIDI'))}
}
function midiDialog(){
  const verify=toggle(t('Read each sample twice and compare','Odczytaj każdy sampel dwa razy i porównaj'),true)
  const read=primary(t('Read library','Pobierz bibliotekę'),()=>{
    close();beforeReplacing(()=>readMidi(verify.control.checked))
  })
  read.id='readButton'
  modal(t('Volca connected','Volca podłączona'),[
    device.input.name+'  ·  MIDI '+(device.channel+1),
    t('Stop the sequencer. Read all 200 sample slots and 16 patterns via USB. A complete read replaces the library in this tab. The web beta never writes to the instrument.','Zatrzymaj sekwencer. Pobierz 200 slotów i 16 patternów przez USB. Pełny odczyt zastąpi bibliotekę w tej karcie. Wersja webowa nie zapisuje danych na instrumencie.'),
    verify.label
  ],[button(t('Disconnect','Rozłącz'),()=>{releaseMidi();close()}),read])
}
async function readMidi(verify) {
  if(!device)return connect()
  const msg=el('p'),bar=el('progress')
  bar.max=216;bar.value=0
  player.stop()
  const ctrl=transfer=new AbortController()
  const cancel=()=>{ctrl.abort();releaseMidi()}
  modal(t('Reading library','Pobieranie biblioteki'),[msg,bar],[cancelButton(cancel)],cancel)
  let current='MIDI'
  const progress=(step,label)=>{bar.value=step;current=label;msg.textContent=label+'   ·   '+Math.floor(step/216*100)+'%'}
  progress(0,'MIDI')
  try {
    const bank=await device.download(ctrl.signal,progress,verify)
    const name='Volca-'+new Date().toISOString().slice(0,19).replace(/[:T]/g,'-')
    reload(bank,name,'usb')
    close();list.focus({preventScroll:true})
    notify(t('Read complete. Save a copy to keep it.','Pobrano. Zapisz kopię, żeby zachować bibliotekę.'))
  } catch(e) {
    releaseMidi()
    if(ctrl.signal.aborted){close();notify(midiErrors.cancel)}
    else problem(e,current+'  ·  '+t('The open library is unchanged.','Bieżąca biblioteka pozostała bez zmian.'))
  } finally {transfer=null}
}
function help(){guide('deck')}
function tempo(n) {
  state.bpm=Math.max(40,Math.min(240,Math.round(n)))
  $('bpm').value=state.bpm
  displayDeck()
  $('knob').style.transform='rotate('+((state.bpm-140)*1.4)+'deg)'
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
$('vol').oninput=e=>{player.setVolume(e.target.value/100);$('volRead').textContent=e.target.value+'%'}
function advance(delta){
  if(state.patternMode)return choosePattern(state.pattern+delta)
  let j=state.slot
  for(let n=0;n<200;n++) {
    j=(j+200+delta)%200
    if(state.bank.slots[j])return selectSlot(j,true,true)
  }
}
function togglePlay(){state.patternMode=true;if(bits(sequence(),8))player.play()}
const controls={
  open:()=>$('libraryFile').click(),save,midi:connect,help,switchBank:switchLibrary,import:()=>$('samplesFile').click(),
  sampleMode:()=>setMode(false),patternMode:()=>setMode(true),
  prevPattern:()=>choosePattern(state.pattern-1),nextPattern:()=>choosePattern(state.pattern+1),
  preview:()=>state.patternMode?togglePlay():player.preview(sound(),0,state.loop),stop:()=>player.stop(),next:()=>advance(1),prev:()=>advance(-1),
  repeat:()=>{state.loop=!state.loop;if(player.previewVoice)player.preview(sound(),0,state.loop);displayTransport()},
  editSample,wav:()=>download(wav(sound()),cleanName(caption(sound()))+'.wav'),run:togglePlay,patternOptions,undo,
  clear:()=>ask(t('Clear hits?','Usunąć uderzenia?'),t('Clear all 10 tracks in this pattern. Sample assignments and track settings stay in place.','Usuniesz uderzenia ze wszystkich 10 tracków bieżącego patternu. Przypisania i ustawienia pozostaną bez zmian.'),t('Clear','Wyczyść'),()=>changePattern(p=>{
    for(let i=0;i<10;i++)p.fill(0,part(i)+2,part(i)+4)
  })),
  language:()=>{const u=new URL(location.href);u.searchParams.set('lang',pl?'en':'pl');location.assign(u)}
}
for(const [id,action] of Object.entries(controls))$(id).onclick=action
for(const [id,title] of Object.entries({
  prev:t('Previous','Poprzedni'),next:t('Next','Następny'),preview:t('Play','Odtwórz'),
  stop:'Stop',repeat:t('Loop sample','Zapętl sampel'),patternOptions:t('Rename or copy pattern','Zmień nazwę lub kopiuj pattern'),
  knob:t('Drag or scroll to adjust tempo','Przeciągnij lub użyj kółka, aby zmienić tempo'),undo:'Ctrl+Z',
  editSample:t('Edit sample','Edytuj sampel'),wav:t('Export WAV','Eksportuj WAV')
}))hint($(id),title)
$('language').querySelector('span').textContent=t('EN','PL')
$('find').placeholder=t('Sample','Sampel')
$('find').title=t('Search samples','Szukaj sampli')
$('find').oninput=()=>renderList()
$('empty').onchange=()=>{renderList();list.focus({preventScroll:true})}
$('scope').onclick=e=>{
  const r=$('scope').getBoundingClientRect()
  setMode(false)
  if(sound())player.preview(sound(),Math.min(.999,Math.max(0,(e.clientX-r.left)/r.width)),state.loop)
}
$('pattern').onchange=e=>choosePattern(+e.target.value)
function incoming(files,slot){
  if(!files.length)return
  if(files.some(f=>/\.vlcspllib$/i.test(f.name))) {
    if(files.length===1)beforeReplacing(()=>loadFile(files[0]))
    else notify(t('Open one library at a time','Otwórz jedną bibliotekę naraz'))
  } else importFiles(files,slot)
}
for(const id of ['samplesFile','libraryFile'])$(id).onchange=e=>{incoming([...e.target.files]);e.target.value=''}
window.ondragover=e=>{e.preventDefault();if(e.dataTransfer.types.includes('Files')&&!$('dialog').open)$('library').classList.add('dropping')}
window.ondragleave=e=>{if(!e.relatedTarget)$('library').classList.remove('dropping')}
window.ondrop=e=>{e.preventDefault();$('library').classList.remove('dropping');if(!$('dialog').open)incoming([...e.dataTransfer.files],e.target.closest('.row')?.dataset.slot)}
window.addEventListener('keydown',e=>{
  if($('dialog').open||painting||['INPUT','SELECT','TEXTAREA'].includes(e.target.tagName))return
  const key=e.key.toLowerCase()
  if(e.ctrlKey||e.metaKey){
    const action={o:controls.open,s:save,z:undo}[key]
    if(action){e.preventDefault();action()}
  }else if(key===' '&&!e.repeat){e.preventDefault();togglePlay()}
  else if(key==='escape')player.stop()
  else if(key==='arrowup'||key==='arrowdown'){e.preventDefault();advance(key==='arrowup'?-1:1)}
})
window.addEventListener('beforeunload',e=>{if(dirty()||transfer){e.preventDefault();e.returnValue=true}})
window.addEventListener('pagehide',()=>{player.stop();releaseMidi()})
desktop(guide,()=>draw($('wave'),sound()?.pcm))
explorer(state.bank,player,incoming,decodeFile)
new ResizeObserver(()=>draw($('wave'),sound()?.pcm)).observe($('scope'))
tempo(state.bpm)
renderAll()
animate()
