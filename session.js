import {check,validatePattern} from './bank.js'
import {DeviceChanges} from './midi.js?desk=8'
import {$,t,ask,notify} from './ui.js?desk=3'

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
export async function sessions(snapshot,restore){
  const menu=$('sessionCommand')
  let db,enabled=true,id,timeout,changed=false,failed=false
  const label=()=>menu.setAttribute('aria-checked',String(enabled))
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
    db.onversionchange=()=>db.close()
    if(enabled){
      const store=db.transaction('sessions').objectStore('sessions')
      const recent=await request(store.index('updated').getAllKeys())
      const previous=sessionStorage.getItem(tab)
      const key=recent.includes(previous)?previous:recent.at(-1)
      if(key){
        const data=await request(db.transaction('sessions').objectStore('sessions').get(key))
        if(data){
          const changes=new DeviceChanges()
          changes.previous=unarchive(data.previous)
          changes.known=data.known;changes.uncertain=data.uncertain
          restore({...data,bank:unarchive(data.bank),changes})
          sessionStorage.setItem(tab,key)
        }
      }
    }
  }catch{problem()}
  async function flush(){
    clearTimeout(timeout)
    if(!enabled||!changed||!db)return
    try{
      if(localStorage.getItem(pref)==='off')return
      if(!id)id=crypto.randomUUID()
      const {bank,changes,...meta}=snapshot()
      const record={...meta,updated:Date.now(),bank:archive(bank),previous:archive(changes.previous),
        known:changes.known,uncertain:changes.uncertain}
      const tx=db.transaction('sessions','readwrite')
      const store=tx.objectStore('sessions')
      store.put(record,id)
      const recent=store.index('updated').getAllKeys()
      recent.onsuccess=()=>{
        for(const key of recent.result.slice(0,-4))store.delete(key)
      }
      sessionStorage.setItem(tab,id)
      changed=false
      await finished(tx)
      failed=false
    }catch{changed=true;problem()}
  }
  function schedule(){
    if(!enabled)return
    changed=true
    clearTimeout(timeout);timeout=setTimeout(flush,250)
  }
  function set(value){
    enabled=value;label();changed=false;clearTimeout(timeout)
    if(!value)sessionStorage.removeItem(tab)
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
  return schedule
}
