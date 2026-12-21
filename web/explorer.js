import {$,el,t,button,notify} from './ui.js?desk=3'
import {MultiSelect,shiftOrder} from './selection.js'
import {wav} from './bank.js'

export function explorer(demo,player,incoming,decode,showFile){
  const list=$('files'),tree=$('folders'),divider=$('split'),view=$('browser')
  const kit=demo.slots.filter(Boolean).map(s=>new File([wav(s)],s.name+'.wav',{type:'audio/wav'}))
  const demoName=t('Demo kit','Zestaw demo')
  const isLibrary=f=>/\.vlcspllib$/i.test(f.name)
  const supported=f=>$('filePicker').accept.split(',').some(ext=>f.name.toLowerCase().endsWith(ext))
  const local=t('Local files','Pliki lokalne')
  let folders=new Map(),current='',files=kit
  const histories=new WeakMap()
  list.setAttribute('aria-label',t('Audio files','Pliki audio'))
  const marks=new MultiSelect(list,{
    selectable:i=>!isLibrary(files[i]),
    single:(i,click)=>{if(click&&!isLibrary(files[i]))audition(files[i])},
    play:(i,key)=>{
      if(!isLibrary(files[i]))audition(files[i])
      else if(key==='enter')incoming([files[i]])
    },
    changed:ids=>{
      $('addFile').disabled=!ids.length
      $('addFile').textContent=ids.length===1&&isLibrary(files[ids[0]])?t('Open library','Otwórz bibliotekę'):t('Add to library  →','Do biblioteki  →')
      $('fileCount').textContent=ids.length>1?ids.length+' / '+files.length:t('Files  ','Pliki  ')+files.length
    },
    add:()=>add(),
    move:direction=>{
      const ids=marks.selection
      if(ids.some(i=>isLibrary(files[i])))return
      const order=shiftOrder(files.length,ids,direction)
      if(!order)return
      const moved=ids.map(i=>i+direction)
      update(order.map(i=>files[i]),moved,ids.includes(marks.current)?marks.current+direction:moved[0])
    },
    remove:()=>{
      const ids=marks.selection.filter(i=>!isLibrary(files[i]))
      if(!ids.length)return
      const remove=new Set(ids)
      update(files.filter((_,i)=>!remove.has(i)),[])
      notify(t('Removed from this list only. Ctrl+Z restores the selection.','Usunięto tylko z listy. Ctrl+Z przywróci zaznaczenie.'))
    },
    undo:()=>{
      const before=histories.get(files)?.pop()
      if(!before)return
      replace(before.files,before.selection)
    }
  })
  function add(slot){
    const selected=marks.selection.map(i=>files[i])
    if(selected.length)incoming(selected,slot)
  }
  function update(next,ids,lead){
    if(!histories.has(files))histories.set(files,[])
    const history=histories.get(files)
    history.push({files:files.slice(),selection:marks.snapshot()})
    if(history.length>32)history.shift()
    replace(next,[ids,lead])
  }
  function replace(next,selection){
    files.length=0
    for(const f of next)files.push(f)
    marks.reset(...selection)
    showFiles();marks.paint(true)
    list.focus({preventScroll:true})
  }
  async function audition(file){
    player.endPreview()
    const token=player.request
    try{
      const data=await decode(file)
      if(token===player.request&&file===files[marks.current])showFile(file,data)
    }catch{if(token===player.request)notify(t('Cannot preview this audio file','Nie można odtworzyć tego pliku'))}
  }
  function show(path){
    current=path;marks.reset([])
    $('folderPath').textContent=path||demoName
    $('folderPath').title=path||demoName
    $('upDir').disabled=!path.includes('/')
    $('addFile').disabled=true
    const dirs=[]
    for(const dir of ['',...Array.from(folders.keys()).sort((a,b)=>a.localeCompare(b))]){
      const parts=dir.split('/')
      const b=button('',()=>{visit(dir);list.focus({preventScroll:true})},dir===path?'selected':'')
      b.append(el('span','ellipsis',(dir===path?'▾  ':'▸  ')+(dir?parts.at(-1):demoName)))
      b.style.paddingLeft=(5+Math.min(5,parts.length-1)*10)+'px'
      b.title=dir||demoName;dirs.push(b)
    }
    const y=tree.scrollTop
    tree.replaceChildren(...dirs);tree.scrollTop=y
    files=path?(folders.get(path)||[]):kit
    showFiles()
  }
  function showFiles(){
    const entries=files.map((file,i)=>{
      const ext=file.name.split('.').at(-1).toUpperCase()
      const b=el('button','fileRow')
      b.append(el('span','',file.name.replace(/\.[^.]+$/,'')),el('span','',isLibrary(file)?'LIB':ext),el('span','',(file.size/1e6).toFixed(3)+' MB'))
      b.title=file.name;b.draggable=true
      b.ondblclick=e=>{if(!e.shiftKey&&!e.ctrlKey&&!e.metaKey)incoming([file])}
      b.ondragstart=e=>{
        if(!marks.marked.has(i)){marks.reset([i]);marks.paint()}
        e.dataTransfer.effectAllowed='copy'
        e.dataTransfer.setData('application/x-volcadesk-file','selected')
      }
      return b
    })
    list.replaceChildren(...entries);list.scrollTop=0
    marks.bind(files.map((_,i)=>i))
  }
  function load(files){
    const valid=files.filter(supported)
    if(!valid.length)return notify(t('No supported files','Brak obsługiwanych plików'))
    generation++;handles.clear();folders=new Map()
    for(const f of valid){
      const parts=f.webkitRelativePath?f.webkitRelativePath.split('/').slice(0,-1):[local]
      let dir=''
      for(const folder of parts){
        dir=dir?dir+'/'+folder:folder
        if(!folders.has(dir))folders.set(dir,[])
      }
      folders.get(dir).push(f)
    }
    for(const fs of folders.values())fs.sort((a,b)=>compare(a.name,b.name))
    show([...folders.keys()].find(k=>folders.get(k).length))
    list.focus({preventScroll:true})
  }
  // Ask the browser for read-only access. Enumerate just the directory the user opens.
  // getFile() supplies metadata. decodeFile() reads bytes only for preview or import.
  const handles=new Map()
  let generation=0
  const compare=new Intl.Collator(undefined,{numeric:true}).compare
  async function visit(path){
    const handle=handles.get(path)
    const ticket=++generation
    if(!handle||folders.get(path))return show(path)
    const next=[],subfolders=[],batch=[]
    const collect=async()=>{
      const group=await Promise.all(batch.splice(0).map(h=>h.getFile()))
      next.push(...group)
    }
    $('folderPath').textContent=path+' …'
    try{
      for await(const entry of handle.values()){
        if(ticket!==generation)return
        if(entry.kind==='directory')subfolders.push(entry)
        else if(supported(entry))batch.push(entry)
        if(batch.length===24)await collect()
      }
      await collect()
      if(ticket!==generation)return
      for(const h of subfolders){
        const child=path+'/'+h.name
        handles.set(child,h)
        folders.set(child,null)
      }
      folders.set(path,next.sort((a,b)=>compare(a.name,b.name)))
      show(path)
    }catch{
      if(ticket!==generation)return
      $('folderPath').textContent=current||demoName
      notify(t('Cannot read this folder. Select it again or use Files.','Nie można odczytać folderu. Wybierz go ponownie lub użyj przycisku Pliki.'))
    }
  }
  $('directory').onclick=async()=>{
    if(!window.showDirectoryPicker){
      $('dirPicker').click()
      return
    }
    try{
      const handle=await window.showDirectoryPicker({mode:'read'})
      handles.clear();folders=new Map([[handle.name,null]])
      handles.set(handle.name,handle)
      await visit(handle.name)
    }catch(e){
      if(e.name!=='AbortError')notify(t('Folder access unavailable. Choose individual files.','Brak dostępu do folderu. Wybierz pojedyncze pliki.'))
    }
  }
  $('directory').title=t('Read local files. Audio stays on this device.','Odczyt lokalny. Nagrania pozostają na komputerze.')
  $('upDir').onclick=()=>visit(current.slice(0,current.lastIndexOf('/')))
  $('browse').onclick=()=>$('filePicker').click()
  for(const id of ['dirPicker','filePicker'])$(id).onchange=e=>{load([...e.target.files]);e.target.value=''}
  $('addFile').onclick=()=>add()
  $('library').addEventListener('dragover',e=>{
    if(e.dataTransfer.types.includes('application/x-volcadesk-file')){
      e.preventDefault();$('library').classList.add('dropping')
    }
  })
  $('library').addEventListener('dragleave',e=>{
    if(!$('library').contains(e.relatedTarget))$('library').classList.remove('dropping')
  })
  $('library').addEventListener('drop',e=>{
    if(!marks.marked.size||!e.dataTransfer.types.includes('application/x-volcadesk-file'))return
    e.preventDefault()
    const slot=e.target.closest('.row')?.dataset.slot
    add(slot===undefined?undefined:Number(slot))
  })
  $('explorer').ondrop=e=>{
    if(e.dataTransfer.files.length){e.preventDefault();e.stopPropagation();$('library').classList.remove('dropping');load([...e.dataTransfer.files])}
  }
  let moving
  divider.onpointerdown=e=>{
    if(e.button)return
    moving={x:e.clientX,w:$('dirColumn').offsetWidth,dragged:false}
    divider.setPointerCapture(e.pointerId)
  }
  divider.onpointermove=e=>{
    if(!moving||Math.abs(e.clientX-moving.x)<4)return
    moving.dragged=true;view.classList.remove('folded')
    view.style.setProperty('--split',Math.max(70,moving.w+e.clientX-moving.x)+'px')
  }
  divider.onclick=()=>{if(!moving?.dragged)view.classList.toggle('folded');moving=null}
  divider.onpointercancel=()=>{moving=null}
  divider.onpointerup=()=>setTimeout(()=>{moving=null},0)
  show('')
}
