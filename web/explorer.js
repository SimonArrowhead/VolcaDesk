import {$,el,t,button,notify} from './ui.js?desk=2'
import {wav} from './bank.js'

export function explorer(demo,player,incoming,decode){
  const list=$('files'),tree=$('folders'),divider=$('split'),view=$('browser')
  const kit=demo.slots.filter(Boolean).map(s=>new File([wav(s)],s.name+'.wav',{type:'audio/wav'}))
  const demoName=t('Demo kit','Zestaw demo')
  const isLibrary=f=>/\.vlcspllib$/i.test(f.name)
  const supported=f=>isLibrary(f)||f.type.startsWith('audio/')||/\.(wav|mp3|ogg|flac|m4a|aif|aiff|aac|opus|webm)$/i.test(f.name)
  const local=t('Local files','Pliki lokalne')
  let folders=new Map(),current='',selected=null
  function select(file,element){
    selected=file
    list.querySelector('.selected')?.classList.remove('selected')
    element.classList.add('selected')
    $('addFile').disabled=false
    $('addFile').textContent=isLibrary(file)?t('Open library','Otwórz bibliotekę'):t('Add to library  →','Do biblioteki  →')
  }
  async function audition(file){
    player.endPreview()
    const token=player.request
    try{
      const data=await decode(file)
      if(token===player.request&&file===selected)player.preview(data,0,false,true)
    }catch{if(token===player.request)notify(t('Cannot preview this audio file','Nie można odtworzyć tego pliku'))}
  }
  function show(path){
    current=path;selected=null
    $('folderPath').textContent=path||demoName
    $('folderPath').title=path||demoName
    $('upDir').disabled=!path.includes('/')
    $('addFile').disabled=true
    const dirs=[]
    for(const dir of ['',...Array.from(folders.keys()).sort((a,b)=>a.localeCompare(b))]){
      const parts=dir.split('/')
      const b=button('',()=>show(dir),dir===path?'selected':'')
      b.append(el('span','ellipsis',(dir===path?'▾  ':'▸  ')+(dir?parts.at(-1):demoName)))
      b.style.paddingLeft=(5+Math.min(5,parts.length-1)*10)+'px'
      b.title=dir||demoName;dirs.push(b)
    }
    const y=tree.scrollTop
    tree.replaceChildren(...dirs);tree.scrollTop=y
    const files=path?folders.get(path):kit
    const entries=files.map(file=>{
      const ext=file.name.split('.').at(-1).toUpperCase()
      const b=button('',()=>{
        select(file,b)
        if(!isLibrary(file))audition(file)
      },'fileRow')
      b.append(el('span','',file.name.replace(/\.[^.]+$/,'')),el('span','',isLibrary(file)?'LIB':ext),el('span','',(file.size/1e6).toFixed(3)+' MB'))
      b.title=file.name;b.draggable=true
      b.ondblclick=()=>incoming([file])
      b.ondragstart=e=>{
        select(file,b)
        e.dataTransfer.effectAllowed='copy'
        e.dataTransfer.setData('application/x-volcadesk-file','selected')
      }
      return b
    })
    list.replaceChildren(...entries);list.scrollTop=0
    $('fileCount').textContent=t('Files  ','Pliki  ')+entries.length
  }
  function load(files){
    const valid=files.filter(supported)
    if(!valid.length)return notify(t('No supported files','Brak obsługiwanych plików'))
    folders=new Map()
    for(const f of valid){
      const parts=f.webkitRelativePath?f.webkitRelativePath.split('/').slice(0,-1):[local]
      let dir=''
      for(const folder of parts){
        dir=dir?dir+'/'+folder:folder
        if(!folders.has(dir))folders.set(dir,[])
      }
      folders.get(dir).push(f)
    }
    for(const fs of folders.values())fs.sort((a,b)=>a.name.localeCompare(b.name,undefined,{numeric:true}))
    show([...folders.keys()].find(k=>folders.get(k).length))
  }
  $('directory').onclick=()=>$('dirPicker').click()
  $('upDir').onclick=()=>show(current.slice(0,current.lastIndexOf('/')))
  $('browse').onclick=()=>$('filePicker').click()
  for(const id of ['dirPicker','filePicker'])$(id).onchange=e=>{load([...e.target.files]);e.target.value=''}
  $('addFile').onclick=()=>{if(selected)incoming([selected])}
  $('library').addEventListener('dragover',e=>{
    if(e.dataTransfer.types.includes('application/x-volcadesk-file')){
      e.preventDefault();$('library').classList.add('dropping')
    }
  })
  $('library').addEventListener('dragleave',e=>{
    if(!$('library').contains(e.relatedTarget))$('library').classList.remove('dropping')
  })
  $('library').addEventListener('drop',e=>{
    if(!selected||!e.dataTransfer.types.includes('application/x-volcadesk-file'))return
    e.preventDefault()
    const slot=e.target.closest('.row')?.dataset.slot
    incoming([selected],slot===undefined?undefined:Number(slot))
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
