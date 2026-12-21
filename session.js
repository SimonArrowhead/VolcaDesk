import {check,validatePattern} from './bank.js'
import {DeviceChanges} from './midi.js?desk=8'
import {$,el,t,pl,ask,notify,button,modal,close,cancelButton} from './ui.js?desk=3'

// The only durable audio storage is IndexedDB on this browser profile.
// Every tab edits a private working copy. A reload prefers that tab's checkpoint.
const pref='VolcaDesk.web.remember',tab='VolcaDesk.web.session'
function archive(bank){
  const xml=new XMLSerializer(),seen=new Map()
  function copy(s){
    if(!s)return null
    if(seen.has(s))return seen.get(s)
    const {meta,original,...data}=s
    seen.set(s,data)
    if(meta)data.xml=xml.serializeToString(meta)
    if(original)data.original=copy(original)
    return data
  }
  return {slots:bank.slots.map(copy),patterns:bank.patterns,
    meta:Array.from(bank.meta||[],([k,v])=>[k,xml.serializeToString(v)])}
}
function unarchive(bank){
  const parse=text=>new DOMParser().parseFromString(text,'application/xml').documentElement
  check(bank.slots.length===200&&bank.patterns.length===16)
  bank.patterns.forEach(validatePattern)
  for(const s of bank.slots)if(s){
    check(s.pcm instanceof Int16Array&&s.pcm.length>0&&typeof s.name==='string')
    if(s.xml){s.meta=parse(s.xml);delete s.xml}
    if(s.original?.xml){s.original.meta=parse(s.original.xml);delete s.original.xml}
  }
  bank.meta=new Map(bank.meta.map(([k,text])=>[k,parse(text)]))
  return bank
}
function request(req){
  return new Promise((resolve,reject)=>{
    req.onsuccess=()=>resolve(req.result)
    req.onerror=()=>reject(req.error)
  })
}
function finished(tx){
  return new Promise((resolve,reject)=>{
    tx.oncomplete=resolve
    tx.onabort=()=>reject(tx.error)
  })
}
export async function sessions(snapshot,restore,beforeReplacing){
  const menu=$('sessionCommand'),recent=$('recentCommand'),owned=new Map()
  let db,enabled=true,id,project='demo',timeout,changed=false,failed=false,legacy
  const label=()=>{
    menu.setAttribute('aria-checked',String(enabled))
    recent.disabled=!enabled||!db
  }
  function begin(next){
    flush()
    project=next||crypto.randomUUID()
    id=owned.get(project)
  }
  const get=key=>request(db.transaction('sessions').objectStore('sessions').get(key))
  // The previous version had one current checkpoint and no catalogue.
  function withLegacy(entries=[]){
    return legacy&&!entries.some(row=>row.key===legacy.key)?[...entries,legacy]:entries
  }
  async function openProject(key,interactive){
    const data=await get(key)
    if(!data||!enabled)return false
    const changes=new DeviceChanges()
    changes.previous=unarchive(data.previous)
    changes.known=data.known;changes.uncertain=data.uncertain
    const bank=unarchive(data.bank)
    project=data.project||key
    if(!data.project)legacy={key,project,name:data.name,dirty:data.dirty,time:data.updated}
    id=key
    sessionStorage.setItem(tab,key)
    restore({...data,bank,changes},interactive)
    return true
  }
  function problem(){
    if(!failed)notify(t('Could not remember the session. Save a library file with Ctrl+S.','Nie udało się zapamiętać sesji. Zapisz plik biblioteki przez Ctrl+S.'))
    failed=true
  }
  try{
    enabled=localStorage.getItem(pref)!=='off'
    label()
    const open=indexedDB.open('VolcaDesk.Web',2)
    open.onupgradeneeded=()=>{
      const store=open.result.objectStoreNames.contains('sessions')?
        open.transaction.objectStore('sessions'):open.result.createObjectStore('sessions')
      store.createIndex('updated','updated')
    }
    db=await request(open)
    label()
    db.onversionchange=()=>db.close()
    if(enabled){
      const store=db.transaction('sessions').objectStore('sessions')
      const recent=await request(store.index('updated').getAllKeys())
      const previous=sessionStorage.getItem(tab)
      const key=recent.includes(previous)?previous:recent.at(-1)
      if(key)await openProject(key,false)
    }
  }catch{problem()}
  async function flush(){
    clearTimeout(timeout)
    if(!enabled||!changed||!db)return
    try{
      if(localStorage.getItem(pref)==='off')return
      // Never edit another tab's checkpoint, even after opening it from Recent.
      if(!owned.has(project))owned.set(project,crypto.randomUUID())
      const key=owned.get(project)
      id=key
      const {bank,changes,...meta}=snapshot()
      const record={...meta,project,updated:Date.now(),bank:archive(bank),previous:archive(changes.previous),
        known:changes.known,uncertain:changes.uncertain}
      const tx=db.transaction('sessions','readwrite')
      const store=tx.objectStore('sessions')
      store.put(record,key)
      // No 'updated' field on the catalogue, so older versions ignore it.
      // Listing five projects must not decode five libraries worth of audio.
      const catalog=store.get('@recent')
      catalog.onsuccess=()=>{
        const head={key,project:record.project,name:meta.name,dirty:meta.dirty,time:record.updated}
        const entries=[head,...withLegacy(catalog.result).filter(row=>row.key!==key)]
        const seen=new Set(),keep=new Set()
        for(const row of entries){
          if(!seen.has(row.project))keep.add(row.key)
          seen.add(row.project)
          if(seen.size===5)break
        }
        // Keep a few separate checkpoints for concurrent tabs as well.
        for(const row of entries)if(keep.size<8)keep.add(row.key)
        store.put(entries.filter(row=>keep.has(row.key)),'@recent')
        const keys=store.index('updated').getAllKeys()
        keys.onsuccess=()=>{
          for(const old of keys.result.slice(0,-3))if(!keep.has(old))store.delete(old)
        }
      }
      sessionStorage.setItem(tab,key)
      changed=false
      await finished(tx)
      legacy=null
      failed=false
    }catch{changed=true;problem()}
  }
  function schedule(){
    if(!enabled)return
    changed=true
    clearTimeout(timeout);timeout=setTimeout(flush,250)
  }
  recent.onclick=async()=>{
    const title=t('Open recent','Ostatnio otwierane')
    modal(title,['…'],[],()=>{})
    try{
      await flush()
      const entries=withLegacy(await get('@recent'))
      const rows=[],seen=new Set()
      for(const row of entries){
        if(seen.has(row.project))continue
        seen.add(row.project)
        const current=row.key===id
        const b=button('',()=>{
          close()
          beforeReplacing(async()=>{
            modal(title,[row.name],[],()=>{})
            try{
              if(!await openProject(row.key,true))throw Error()
            }catch{notify(t('Could not restore this library.','Nie udało się przywrócić tej biblioteki.'))}
            finally{close()}
          })
        },'recentLibrary')
        const when=new Date(row.time).toLocaleString(pl?'pl-PL':'en-GB',{dateStyle:'short',timeStyle:'short'})
        b.disabled=current
        b.title=row.name
        b.append(el('span',null,(current?'✓  ':'')+row.name+(row.dirty?' *':'')),el('time',null,when))
        rows.push(b)
        if(rows.length===5)break
      }
      modal(title,rows.length?rows:[t('No recent libraries yet.','Brak ostatnio otwieranych bibliotek.')],[cancelButton()])
    }catch{close();problem()}
  }
  function set(value){
    enabled=value;label();changed=false;clearTimeout(timeout)
    if(!value){sessionStorage.removeItem(tab);owned.clear();id=null;legacy=null}
  }
  menu.onclick=()=>{
    if(!db)return problem()
    if(!enabled){
      localStorage.setItem(pref,'on');set(true);schedule()
    }else ask(t('Remove remembered sessions?','Usunąć zapamiętane sesje?'),
      t('Turn off automatic restore and remove VolcaDesk sessions from this browser profile. Open libraries and files on disk stay intact.','Wyłącz przywracanie i usuń zapamiętane sesje z tego profilu przeglądarki. Otwarte biblioteki i pliki na dysku pozostaną bez zmian.'),
      t('Turn off and clear','Wyłącz i usuń'),async()=>{
        try{
          localStorage.setItem(pref,'off');set(false)
          const tx=db.transaction('sessions','readwrite')
          tx.objectStore('sessions').clear()
          await finished(tx)
        }catch{problem()}
      })
  }
  window.addEventListener('storage',e=>{if(e.key===pref)set(e.newValue!=='off')})
  window.addEventListener('pagehide',flush)
  document.addEventListener('visibilitychange',()=>{if(document.hidden)flush()})
  return {schedule,begin}
}
