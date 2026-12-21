import {$,el,t,hint} from './ui.js?desk=3'
import {rate,pad,ratio,duration,pcm16,wav} from './bank.js'
import {renderCycle} from './sound.js?desk=4'

const clamp=(v,a,b)=>Math.max(a,Math.min(v,b))
const same=(a,b)=>a.start===b.start&&a.end===b.end&&a.speed===b.speed&&a.level===b.level
const base=s=>s.original||s
function settings(s){
  const start=s.trimStart||0
  return {start,end:start+s.pcm.length,speed:s.speed,level:s.level}
}
function edit(s,values,undo){
  const original=base(s),previous=settings(s)
  if(same(previous,values))return s
  const {start,end,speed,level}=values
  // Save a self-contained PCM array. The archive encoder hashes the entire buffer.
  const pcm=start===previous.start&&end===previous.end?s.pcm:original.pcm.slice(start,end)
  const past=undo?s.past.slice(0,-1):[...(s.past||[]).slice(-63),previous]
  return {...s,original,pcm,trimStart:start,speed,level,past}
}
export function edited(s){return !!s?.original&&!same(settings(s),settings(s.original))}

export async function renderedWav(s){
  if(ratio(s)===1&&s.level===65535)return wav(s)
  const length=Math.max(1,Math.round(duration(s)*rate))
  if(length>16*1024*1024)throw Error(t('WAV exceeds 32 MiB. Shorten A–B or increase speed.','WAV przekracza 32 MiB. Skróć A–B lub zwiększ prędkość.'))
  const offline=new OfflineAudioContext(1,length,rate)
  const buffer=offline.createBuffer(1,s.pcm.length,rate)
  const pcm=buffer.getChannelData(0)
  for(let i=0;i<pcm.length;i++)pcm[i]=s.pcm[i]/32768
  const src=offline.createBufferSource(),gain=offline.createGain()
  src.buffer=buffer;src.playbackRate.value=ratio(s);gain.gain.value=s.level/65535
  src.connect(gain).connect(offline.destination);src.start()
  const audio=await offline.startRendering()
  return wav({pcm:pcm16(audio.getChannelData(0))})
}

export function waveform({player,commit,save,exportWav,rename,preview,slotNumber,patternNumber}){
  const scope=$('scope'),canvas=$('wave'),panel=$('waveform')
  const fields=[...$('waveFields').querySelectorAll('[data-field]')]
  let s=null,source=null,first=0,span=0,draft=null,gesture=null,peak=0,playhead=0
  let mixKey=null,mixTimer=0,token=0,drawFrame=0
  const frames=()=>s?base(s).pcm.length:0
  const xAt=f=>(f-first)/span
  const command=t('Drag or scroll to adjust. Shift for fine adjustment. Double-click to reset.','Przeciągnij lub użyj kółka. Shift zwiększa precyzję. Dwuklik przywraca wartość.')
  const wheel=t('Wheel to zoom · Shift + wheel to pan · Drag to scrub','Kółko zmienia zoom · Shift + kółko przesuwa widok · Przeciągnij, aby odsłuchać')
  scope.title=wheel
  for(const [id,caption] of Object.entries({
    handleA:'A · '+command,handleB:'B · '+command,
    zoomIn:t('Zoom in','Powiększ'),zoomOut:t('Zoom out','Pomniejsz'),
    waveUndo:t('Undo this sample edit (Ctrl+Z)','Cofnij edycję sampla (Ctrl+Z)'),
    waveReset:t('Restore original audio and settings','Przywróć oryginalny dźwięk i parametry'),
    listen:t('Preview / stop','Odsłuch / stop')
  }))hint($(id),caption)
  function change(values,undo=false){
    if(!s||source.type==='mix')return
    const next=edit(s,values,undo)
    if(next!==s)commit(s,next,undo)
  }
  function revert(){if(s?.past?.length)change(s.past.at(-1),true)}
  function resetField(key){
    if(!s)return
    const v=settings(s)
    v[key]=settings(base(s))[key]
    change(v)
  }
  function zoom(x,direction){
    if(!s)return
    const next=clamp(direction>0?Math.ceil(span/2):span*2,Math.min(16,frames()),frames())
    first=clamp(first+Math.round(x*(span-next)),0,frames()-next)
    span=next;redraw()
  }
  function show(next,meta){
    const changed=!s||!next||base(s)!==base(next)||source?.type!==meta.type
    if(gesture&&(changed||s!==next))finish(true)
    source=meta;s=next
    if(changed){
      first=0;span=frames();playhead=0;peak=0
      if(s)for(const n of base(s).pcm)peak=Math.max(peak,Math.abs(n))
    }
    const pattern=meta.type==='mix',file=meta.type==='file'
    if(!pattern){mixKey=null;clearTimeout(mixTimer);++token}
    $('waveSource').textContent=file?t('FILE','PLIK')+(edited(s)?'*':''):
      pattern?'PTN '+patternNumber(meta.index):'SMP '+slotNumber(meta.index)
    $('soundName').textContent=meta.name
    $('soundName').title=meta.name
    const convert=file&&s?.converted
    $('sampleInfo').textContent=s?(pattern?meta.bpm+' BPM　MIX':convert?t('Conversion → 31 250 Hz','Konwersja → 31 250 Hz'):'PCM　31 250 Hz')+'　 PEAK '+(peak?(20*Math.log10(peak/32768)).toFixed(1):'−∞')+' dBFS':''
    $('sampleInfo').title=convert?t('Preview converted locally. Save WAV exports a compatible copy.','Podgląd po lokalnej konwersji. Zapisz WAV tworzy zgodną kopię.'):$('sampleInfo').textContent
    $('waveFields').hidden=pattern||!s
    $('saveWave').hidden=pattern||!s
    $('saveWave').textContent=file?t('Save WAV','Zapisz WAV'):t('Save','Zapisz')
    hint($('saveWave'),file?t('Download an edited WAV copy','Pobierz edytowaną kopię WAV'):t('Save library (Ctrl+S)','Zapisz bibliotekę (Ctrl+S)'))
    $('waveUndo').disabled=!s?.past?.length
    $('waveReset').disabled=!edited(s)
    $('waveMessage').textContent=s?'':meta.message||t('Select a sample','Wybierz sampel')
    $('listen').disabled=!s
    redraw()
  }
  function pattern(state,key,steps,name){
    if(mixKey===key)return
    mixKey=key;clearTimeout(mixTimer)
    const request=++token
    const meta={type:'mix',index:state.pattern,bpm:state.bpm,name,steps,
      message:steps.length?t('Rendering…','Przygotowuję miks…'):t('No active steps','Brak aktywnych kroków')}
    show(null,meta)
    if(!steps.length)return
    mixTimer=setTimeout(async()=>{
      try{
        const mix=await renderCycle({...state},steps)
        if(token===request)show(mix,meta)
      }catch{
        if(token===request)show(null,{...meta,message:t('Preview unavailable','Podgląd niedostępny')})
      }
    },75)
  }
  function controls(){
    const pattern=source?.type==='mix'
    $('zoomIn').disabled=!s||span<=16
    $('zoomOut').disabled=!s||span===frames()
    if(!s||pattern){
      for(const id of ['handleA','handleB','cutBefore','cutAfter'])$(id).hidden=true
      return
    }
    const v=draft||settings(s),ax=xAt(v.start),bx=xAt(v.end)
    const formats={start:(v.start/rate).toFixed(4)+' s',end:(v.end/rate).toFixed(4)+' s',
      speed:ratio(v).toFixed(3)+' ×',level:(v.level/655.35).toFixed(1)+' %'}
    for(const field of fields){
      const k=field.dataset.field
      field.querySelector('output').textContent=formats[k]
      field.setAttribute('aria-valuetext',formats[k])
      field.setAttribute('aria-valuenow',v[k])
      field.setAttribute('aria-valuemax',k==='start'?v.end-1:k==='end'?frames():65535)
      field.setAttribute('aria-valuemin',k==='end'?v.start+1:0)
    }
    for(const [id,x] of [['handleA',ax],['handleB',bx]]){
      const b=$(id)
      b.hidden=x<0||x>1
      b.style.left='clamp(0px, '+(100*x)+'% - '+(id==='handleA'?0:17)+'px, 100% - 17px)'
    }
    $('cutBefore').hidden=$('cutAfter').hidden=false
    $('cutBefore').style.width=100*clamp(ax,0,1)+'%'
    $('cutAfter').style.width=100*(1-clamp(bx,0,1))+'%'
  }
  function cursor(pos){
    if(!s){$('cursor').hidden=true;$('waveHint').textContent='';return}
    const v=draft||settings(s)
    if(gesture?.kind!=='scrub'&&pos!=null)playhead=pos
    const frame=v.start+playhead*(v.end-v.start),x=xAt(frame)
    $('cursor').hidden=x<0||x>1
    $('cursor').style.left=100*x+'%'
    const text=(frame/rate).toFixed(4)+' s　•　ZOOM '+(frames()/span).toFixed(span===frames()?0:1)+'×'
    const prefix=source.type==='mix'?t('Cycle ','Cykl ')+duration(s).toFixed(3)+' s　•　':''
    const msg=prefix+text
    if($('waveHint').textContent!==msg)$('waveHint').textContent=msg
    $('listen').classList.toggle('on',!!player.previewVoice||player.playing)
  }
  function redraw(){
    controls();cursor()
    const w=scope.clientWidth,h=scope.clientHeight
    if(!w||!h)return
    const n=clamp(Math.floor(w/105),3,12)
    $('timeAxis').replaceChildren(...Array.from({length:n+1},(_,i)=>{
      const sec=(first+span*i/n)/rate
      return el('span','',!s?'':span<rate/8?(sec*1000).toFixed(2)+' ms':sec.toFixed(3)+' s')
    }))
    $('stepsAxis').replaceChildren()
    const steps=source?.steps||[]
    steps.forEach((step,i)=>{
      const x=xAt(i*frames()/steps.length)
      if(!s||x<0||x>=1)return
      const mark=el('span','',pad(step+1,2))
      mark.style.left=x*100+'%'
      $('stepsAxis').append(mark)
    })
    cancelAnimationFrame(drawFrame)
    drawFrame=requestAnimationFrame(plot)
  }
  function plot(){
    const dpr=window.devicePixelRatio||1
    const w=canvas.width=Math.round(canvas.clientWidth*dpr),h=canvas.height=Math.round(canvas.clientHeight*dpr)
    if(!s||!w||!h)return
    const pcm=base(s).pcm,c=canvas.getContext('2d')
    const css=getComputedStyle(canvas),wave=css.getPropertyValue('--wave').trim()||'#e5e6e1'
    c.fillStyle=wave;c.globalAlpha=.35;c.fillRect(0,h/2,w,1);c.globalAlpha=1
    let previous
    const scale=Math.max(1,h-12*dpr)/65536
    for(let i=0;i<w;i++){
      const left=first+Math.floor(i*span/w),right=first+Math.floor((i+1)*span/w)
      let low=pcm[left],high=low
      for(let j=left+1;j<right;j++){const v=pcm[j];if(v<low)low=v;if(v>high)high=v}
      const top=h/2-high*scale,bottom=h/2-low*scale
      c.fillStyle=low===-32768||high===32767?'#ff785e':wave
      const start=Math.min(top,previous??top)
      c.fillRect(i,start,1,Math.max(1,Math.max(bottom,previous??bottom)-start))
      previous=clamp(previous??top,top,bottom)
    }
  }
  function adjust(v,k,delta){
    const value=(k==='speed'&&!v.speed?16384:v[k])+Math.round(delta)
    return {...v,[k]:k==='start'?clamp(value,0,v.end-1):k==='end'?clamp(value,v.start+1,frames()):clamp(value,k==='speed'?164:0,65535)}
  }
  function unit(k,fine){
    if(k==='speed')return fine?16:164
    if(k==='level')return fine?66:655
    return Math.max(1,span/Math.max(1,scope.clientWidth))*(fine?1:4)
  }
  const pointer=(e,kind)=>e.clientX-(kind==='field'?e.clientY:0)
  function point(e){
    const rect=scope.getBoundingClientRect()
    return clamp((e.clientX-rect.x)/rect.width,0,1)
  }
  function begin(e,kind,key){
    if(e.button!==0||gesture||!s)return
    e.preventDefault()
    const node=e.currentTarget
    node.focus({preventScroll:true})
    if(key&&e.detail===2){resetField(key);return}
    const initial=settings(s)
    gesture={node,key,kind,id:e.pointerId,x:pointer(e,kind),initial,total:0,time:e.timeStamp,moved:false}
    node.setPointerCapture(e.pointerId)
    if(kind==='scrub'){
      player.stop();player.ready()
      playhead=clamp((first+point(e)*span-initial.start)/(initial.end-initial.start),0,.999999)
      cursor()
    }else draft=initial
  }
  function move(e){
    if(e.pointerId!==gesture?.id)return
    const g=gesture,k=g.key,x=pointer(e,g.kind),dx=x-g.x
    if(!dx)return
    g.x=x;g.moved=true
    if(g.kind==='scrub'){
      const delta=dx*span/scope.clientWidth/(g.initial.end-g.initial.start)
      const next=clamp(playhead+delta*(e.shiftKey?.1:1),0,.999999)
      player.scrub(s,playhead,next,(e.timeStamp-g.time)/1000)
      g.time=e.timeStamp
      playhead=next;cursor()
    }else{
      const increment=g.kind==='marker'?span/scope.clientWidth*(e.shiftKey?.25:1):unit(k,e.shiftKey)
      g.total+=dx*increment
      draft=adjust(g.initial,k,g.total)
      controls();cursor()
    }
  }
  function finish(cancel){
    if(!gesture)return
    const g=gesture,values=draft
    gesture=null;draft=null
    if(g.node.hasPointerCapture(g.id))g.node.releasePointerCapture(g.id)
    if(!cancel&&g.kind==='scrub'&&!g.moved)preview(s,playhead,source.type)
    else if(!cancel&&values)change(values)
    controls();cursor()
  }
  function interactive(node,kind,key){
    node.onpointerdown=e=>begin(e,kind,key)
    node.onpointermove=move
    node.onpointerup=e=>{if(gesture?.id===e.pointerId)finish(false)}
    node.onlostpointercapture=node.onpointercancel=e=>{if(gesture?.id===e.pointerId)finish(true)}
    node.onwheel=e=>{
      if(!s||gesture)return
      e.preventDefault();e.stopPropagation()
      const sign=-Math.sign(e.deltaY)
      if(!sign)return
      if(kind==='field')change(adjust(settings(s),key,sign*unit(key,e.shiftKey)))
      else if(e.shiftKey){
        first=clamp(first-sign*Math.max(1,Math.floor(span/6)),0,frames()-span)
        redraw()
      }else zoom(point(e),sign)
    }
    node.onkeydown=e=>{
      if(!s||e.ctrlKey||e.metaKey||!key)return
      if(e.key==='Home')resetField(key)
      else if(e.key.startsWith('Arrow')){
        const sign=['ArrowUp','ArrowRight'].includes(e.key)?1:-1
        const n=key==='start'||key==='end'?1:unit(key,e.shiftKey)
        change(adjust(settings(s),key,n*sign))
      }else return
      e.preventDefault();e.stopPropagation()
    }
  }
  for(const field of fields){
    field.setAttribute('role','slider');field.title=command
    field.setAttribute('aria-label',field.firstElementChild.textContent)
    interactive(field,'field',field.dataset.field)
  }
  scope.tabIndex=0;interactive(scope,'scrub')
  for(const [id,key] of [['handleA','start'],['handleB','end']]){
    const b=$(id)
    interactive(b,'marker',key)
    for(const type of ['pointerdown','pointermove','pointerup'])b.addEventListener(type,e=>e.stopPropagation())
  }
  $('waveUndo').onclick=revert
  $('waveReset').onclick=()=>change(settings(base(s)))
  $('zoomIn').onclick=()=>zoom(.5,1)
  $('zoomOut').onclick=()=>zoom(.5,-1)
  $('listen').onclick=()=>{
    if(player.playing||player.previewVoice)player.stop()
    else if(s)preview(s,0,source.type)
  }
  $('saveWave').onclick=()=>source.type==='file'?exportWav(s,source.name):save()
  $('soundName').oncontextmenu=e=>{
    e.preventDefault()
    if(s&&source.type==='slot')rename()
    else if(s)exportWav(s,source.name)
  }
  panel.addEventListener('keydown',e=>{
    if((e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==='z'&&source.type!=='mix'){
      e.preventDefault();e.stopPropagation();revert()
    }else if((e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==='s'&&source.type==='file'){
      e.preventDefault();e.stopPropagation();$('saveWave').click()
    }else if(e.key===' '&&e.target===scope){
      e.preventDefault();e.stopPropagation();$('listen').click()
    }
  })
  window.addEventListener('keydown',e=>{
    if(e.key==='Escape'&&gesture){e.preventDefault();e.stopImmediatePropagation();finish(true)}
  },true)
  window.addEventListener('blur',()=>finish(true))
  new ResizeObserver(redraw).observe(scope)
  return {show,pattern,cursor,redraw,resetPosition:()=>{playhead=0;cursor()},cancel:()=>finish(true)}
}
