import {$,el,t,hint,button} from './ui.js?desk=3'

const barHeight=30, tolerance=11
const minima={deck:[338,186],library:[300,170],explorer:[245,180],sequence:[380,305],waveform:[300,188],editor:[360,213]}
const labels={
  collapse:t('Roll up','Zwiń do paska'),expand:t('Restore','Rozwiń'),close:t('Close','Zamknij'),
  view:t('View','Widok')
}
const clamp=(v,lo,hi)=>Math.max(lo,Math.min(v,hi))
const overlaps=(l,r,a,b)=>Math.min(r,b)>Math.max(l,a)
const edges={x:['l','r','t','b'],y:['t','b','l','r']}
const area=$('desktop'), menu=$('windowMenu')
const panes=[...area.querySelectorAll('section')].map(node=>({
  node,id:node.id,label:t(node.dataset.en,node.dataset.title),min:minima[node.id]
}))
let z=1, mode, width,height, drag,custom=false

function defaults(){
  const m=width<700?4:Math.min(26,Math.round(width*.012))
  const r=width-m,b=height-m
  const boxes={}
  function box(id,l,t,r,b){boxes[id]={l,t,r,b,rolled:false,hidden:false}}
  if(mode==='wide'){
    const c=clamp(Math.round(width*.29),350,540)
    const x=Math.max(245+m,Math.min(Math.round(width*.30),r-c-380))
    const y=x+c
    const seam=b-clamp(Math.round(height*.273),218,330)
    const mid=m+clamp(Math.round(c*.41),188,235)
    box('explorer',m,m,x,seam)
    box('deck',x,m,y,mid)
    box('library',x,mid,y,seam)
    box('sequence',y,m,r,seam)
    box('waveform',m,seam,y,b)
    box('editor',y,seam,r,b)
  }else if(mode==='compact'){
    const split=clamp(Math.round(width*.43),m+338,r-380)
    const y=b-225
    box('deck',m,m,split,m+190)
    box('library',m,m+190,split,m+515)
    box('explorer',m,m+515,split,b)
    box('sequence',split,m,r,y-216)
    box('editor',split,y-216,r,y)
    box('waveform',split,y,r,b)
  }else{
    let y=m
    for(const [id,h] of Object.entries({deck:195,library:345,waveform:194,sequence:455,editor:222,explorer:360})){
      box(id,m,y,r,y+h);y+=h
    }
  }
  return boxes
}

function fit(p){
  const a=p.box
  const w=clamp(a.r-a.l,Math.min(width,p.min[0]),width)
  const h=clamp(a.b-a.t,p.min[1],height)
  a.l=clamp(a.l,0,width-w);a.r=a.l+w
  a.t=clamp(a.t,0,height-(a.rolled?barHeight:h));a.b=a.t+h
}
function draw(p){
  const a=p.box
  const style=p.node.style
  style.left=a.l+'px';style.top=a.t+'px'
  style.width=(a.r-a.l)+'px';style.height=(a.rolled?barHeight:a.b-a.t)+'px'
}
function refresh(p){
  fit(p);draw(p)
  p.node.hidden=p.box.hidden
  p.node.classList.toggle('rolled',p.box.rolled)
  hint(p.roll,p.box.rolled?labels.expand:labels.collapse)
  p.roll.setAttribute('aria-expanded',!p.box.rolled)
  p.check.setAttribute('aria-checked',!p.box.hidden)
}
const player=panes.find(p=>p.id==='deck')
const otherWindowsOpen=()=>panes.some(p=>p!==player&&!p.box.hidden)
function syncPlayer(){
  const blocked=otherWindowsOpen()
  // Also repair saved layouts from before the player had to close last.
  if(blocked&&player.box.hidden){
    player.box.hidden=false
    player.box.rolled=false
    refresh(player)
  }
  const reason=t('Close the other windows first','Najpierw zamknij pozostałe okna')
  player.close.disabled=blocked
  hint(player.close,blocked?reason:labels.close)
  player.check.disabled=blocked&&!player.box.rolled
  player.check.title=player.check.disabled?reason:''
  const host=player.box.hidden?area:player.node.querySelector('.titlebar')
  if($('view').parentNode!==host)host.prepend($('view'))
}
const key=()=>'VolcaDesk.web.layout.2.'+mode
function save(){
  const boxes=Object.fromEntries(panes.map(p=>[p.id,{...p.box,z:+p.node.style.zIndex}]))
  try {localStorage.setItem(key(),JSON.stringify({width,height,boxes,custom}))}catch{}
}
function layout(reset=false){
  if(drag)end(true)
  width=area.clientWidth;height=area.clientHeight
  mode=width>=1000?'wide':width>=745?'compact':'stack'
  const boxes=defaults()
  let last
  if(!reset)try{last=JSON.parse(localStorage.getItem(key()))}catch{}
  custom=!!last?.custom
  for(const p of panes){
    const s=last?.boxes?.[p.id], a=p.box=boxes[p.id]
    if(s){
      if(custom&&last.width>0&&last.height>0){
        for(const e of ['l','t','r','b'])if(Number.isFinite(s[e]))
          a[e]=Math.round(s[e]*('lr'.includes(e)?width/last.width:height/last.height))
      }
      a.hidden=!!s.hidden;a.rolled=!!s.rolled
    }
    refresh(p)
  }
  syncPlayer()
  const order=[...panes].sort((a,b)=>(last?.boxes?.[a.id]?.z||0)-(last?.boxes?.[b.id]?.z||0))
  z=1
  for(const p of order)p.node.style.zIndex=++z
  if(reset){area.parentElement.scrollTo(0,0);window.scrollTo(0,0);save()}
}
function focus(p){p.node.style.zIndex=++z}
function change(p,action){
  if(p===player&&action==='close'&&(otherWindowsOpen()||menu.inert))return
  if(action==='roll')p.box.rolled=!p.box.rolled
  else{
    p.box.hidden=action==='close'
    if(!p.box.hidden)p.box.rolled=false
  }
  refresh(p)
  syncPlayer()
  if(!p.box.hidden){
    focus(p)
    if(action==='show')p.node.scrollIntoView({block:'nearest',inline:'nearest'})
  }
  save()
}
function rect(p){return {...p.box,b:p.box.rolled?p.box.t+barHeight:p.box.b}}
function connected(a,b){
  return ((a.l===b.r||a.r===b.l)&&overlaps(a.t,a.b,b.t,b.b))||
    ((a.t===b.b||a.b===b.t)&&overlaps(a.l,a.r,b.l,b.r))
}
// Fold in every edge sharing this continuous seam, including a T-junction.
function seam(origin,axis,side){
  if(!side)return []
  const [lo,hi,start,end]=edges[axis]
  const at=origin.a[side], group=[{...origin,side}]
  if(drag.free)return group
  for(const g of group)for(const item of drag.items){
    if(item.p.box.rolled||group.some(k=>k.p===item.p))continue
    const a=item.a, edge=a[lo]===at?lo:a[hi]===at?hi:null
    if(edge && a[start]<=g.a[end] && a[end]>=g.a[start])group.push({...item,side:edge})
  }
  return group
}
function begin(e,p,handle=''){
  if(e.button!==0||drag||(!handle&&e.target.closest('button')))return
  e.preventDefault()
  const items=panes.filter(k=>!k.box.hidden).map(k=>({p:k,a:rect(k),before:{...k.box}}))
  const origin=items.find(k=>k.p===p)
  const capture=e.currentTarget
  capture.setPointerCapture(e.pointerId)
  drag={id:e.pointerId,x:e.pageX,y:e.pageY,items,origin,handle,capture,free:e.altKey,moving:[origin]}
  if(handle){
    drag.xs=seam(origin,'x',handle.match(/[lr]/)?.[0])
    drag.ys=seam(origin,'y',handle.match(/[tb]/)?.[0])
  }else if(e.shiftKey){
    for(const g of drag.moving)for(const item of items)
      if(!drag.moving.includes(item)&&connected(g.a,item.a))drag.moving.push(item)
  }
  drag.fixed=items.filter(k=>!drag.moving.includes(k))
  capture.classList.add('dragging')
}
function snap(axis,group,delta,other,resizing){
  const [lo,hi,start,end]=edges[axis]
  const max=axis==='x'?width:height
  let lower=-Infinity,upper=Infinity,best=tolerance+1,correction=0
  for(const {a,p,side} of group){
    const min=Math.min(max,p.min[axis==='x'?0:1])
    lower=Math.max(lower,side===hi?min-(a[hi]-a[lo]):-a[lo])
    upper=Math.min(upper,side===lo?(a[hi]-a[lo])-min:max-a[hi])
  }
  const adjust=d=>{
    if(Math.abs(d)<best&&delta+d>=lower&&delta+d<=upper){best=Math.abs(d);correction=d}
  }
  if(!drag.free)for(const item of group){
    const {a,side}=item
    for(const edge of resizing?[side]:[lo,hi]){
      const v=a[edge]+delta
      adjust(-v);adjust(max-v)
      for(const k of (resizing?drag.items:drag.fixed)){
        if(group.some(g=>g.p===k.p))continue
        if(a[start]+other>k.a[end]+tolerance||a[end]+other<k.a[start]-tolerance)continue
        adjust(k.a[lo]-v);adjust(k.a[hi]-v)
      }
    }
  }
  return clamp(delta+correction,lower,upper)
}
function move(e){
  if(drag?.id!==e.pointerId)return
  const d=drag,dx=Math.round(e.pageX-d.x),dy=Math.round(e.pageY-d.y)
  if(!d.changed&&Math.max(Math.abs(dx),Math.abs(dy))<3)return
  d.changed=true
  if(d.handle){
    for(const [axis,group,delta] of [['x',d.xs,dx],['y',d.ys,dy]]){
      if(!group.length)continue
      const diff=snap(axis,group,delta,0,true)
      for(const {p,a,side} of group){
        p.box[side]=a[side]+diff;draw(p)
      }
    }
  }else{
    const x=snap('x',d.moving,dx,dy,false),y=snap('y',d.moving,dy,x,false)
    for(const {p,before} of d.moving){
      p.box.l=before.l+x;p.box.r=before.r+x;p.box.t=before.t+y;p.box.b=before.b+y;draw(p)
    }
  }
}
function end(cancel){
  if(!drag)return
  const d=drag;drag=null
  d.capture.classList.remove('dragging')
  if(d.capture.hasPointerCapture(d.id))d.capture.releasePointerCapture(d.id)
  if(cancel)for(const {p,before} of d.items){p.box=before;draw(p)}
  else if(d.changed){custom=true;save()}
}
let anchor
function hideMenu(){
  menu.hidden=true;anchor?.setAttribute('aria-expanded','false');anchor=null
}
function showMenu(target){
  if(anchor===target)return hideMenu()
  hideMenu()
  anchor=target;menu.hidden=false;anchor.setAttribute('aria-expanded','true')
  $('disconnect').hidden=!$('connectState').classList.contains('connected')||!!$('midi').dataset.busy
  menu.scrollTop=0
  const box=anchor.getBoundingClientRect()
  menu.style.left=clamp(box.left,0,innerWidth-menu.offsetWidth)+'px'
  menu.style.top=clamp(box.bottom+menu.offsetHeight<=innerHeight?box.bottom:box.top-menu.offsetHeight,0,innerHeight-menu.offsetHeight)+'px'
  menu.querySelector('button').focus({preventScroll:true})
}
function appearance(redraw){
  const label=el('label','themeChoice',t('Colors','Kolorystyka'))
  const select=el('select')
  select.id='theme'
  const names={classic:t('Classic','Klasyczna'),volca:t('Light Volca','Jasna Volca'),studio:'Studio',winamp:'Winamp'}
  for(const [id,title] of Object.entries(names))select.add(new Option(title,id))
  const key='VolcaDesk.web.theme'
  function apply(){
    document.documentElement.dataset.theme=select.value
    redraw()
  }
  try{
    const saved=localStorage.getItem(key)
    if(Object.hasOwn(names,saved))select.value=saved
  }catch{}
  select.onchange=()=>{
    apply()
    try{localStorage.setItem(key,select.value)}catch{}
  }
  apply()
  label.append(select);$('sessionCommand').before(label)
}
export function desktop(guide,redraw,selectPane){
  let active='deck'
  const shortcuts={F2:'library',F4:'sequence',F6:'waveform',F7:'explorer',F8:'editor'}
  area.addEventListener('reveal',e=>{
    const pane=panes.find(p=>p.id===e.detail)
    if(!pane)return
    if(pane.box.hidden||pane.box.rolled)change(pane,'show')
    if(pane.id==='deck')focus(pane)
  })
  function reveal(id){
    const p=panes.find(n=>n.id===id)
    change(p,'show')
    selectPane(id)
    const list=p.node.querySelector('[role=listbox]')
    ;(list||p.node).focus({preventScroll:true})
  }
  const dropdown=el('button','dropdown')
  dropdown.id='view'
  dropdown.append(el('span','',labels.view))
  hint(dropdown,labels.view+' (F10)')
  dropdown.setAttribute('aria-controls','windowMenu')
  dropdown.setAttribute('aria-expanded','false')
  dropdown.onclick=()=>showMenu(dropdown)
  $('bankCommand').onclick=()=>$('switchBank').click()
  $('resetLayout').onclick=()=>layout(true)
  menu.addEventListener('dismiss',hideMenu)
  menu.addEventListener('click',e=>{if(e.target.closest('button,a'))hideMenu()},true)
  menu.addEventListener('keydown',e=>{
    if(e.ctrlKey||e.metaKey||e.altKey||e.target.matches('select'))return
    const keys=['ArrowDown','ArrowUp','Home','End']
    if(!keys.includes(e.key))return
    e.preventDefault();e.stopPropagation()
    const items=[...menu.querySelectorAll('button:enabled,select,a')].filter(n=>!n.hidden)
    const i=items.indexOf(e.target)
    const j=e.key==='Home'?0:e.key==='End'?items.length-1:i+(e.key==='ArrowDown'?1:-1)
    items[(j+items.length)%items.length].focus()
  })
  for(const p of panes){
    const header=el('div','titlebar')
    const name=el('h2','',p.label)
    if(p.id==='deck'){
      const help=button('?',()=>guide('deck'),'guideButton')
      hint(help,t('Help','Pomoc')+' (F1)')
      header.append(dropdown,help)
      const logo=el('img')
      logo.src='./mark.svg?desk=2';logo.alt='VDESK';logo.draggable=false
      name.replaceChildren(logo)
    }
    header.title=t('Drag to move · Shift moves a group · Alt ignores snapping · Double-click to roll up','Przeciągnij, aby przesunąć • Shift przesuwa grupę • Alt wyłącza przyciąganie • Dwuklik zwija')
    header.onpointerdown=e=>begin(e,p)
    header.ondblclick=e=>{if(!e.target.closest('button'))change(p,'roll')}
    p.roll=button('',()=>change(p,'roll'),'roll')
    p.close=button('',()=>change(p,'close'),'close')
    hint(p.close,labels.close)
    header.append(el('div','ribs'),name,el('div','ribs'),p.roll,p.close)
    p.node.prepend(header);p.node.setAttribute('aria-label',p.label)
    p.node.tabIndex=-1
    p.node.addEventListener('pointerdown',()=>{active=p.id;focus(p)},true)
    p.node.addEventListener('focusin',()=>{active=p.id;focus(p)})
    header.addEventListener('click',e=>{
      if(!e.target.closest('button')&&!p.box.rolled)
        p.node.querySelector('[role=listbox]')?.focus({preventScroll:true})
    })
    for(const edge of ['l','r','t','b','tl','tr','bl','br']){
      const handle=el('div','edge '+edge)
      handle.onpointerdown=e=>begin(e,p,edge)
      p.node.append(handle)
    }
    p.check=button(p.label,()=>p.box.hidden||p.box.rolled?reveal(p.id):change(p,'close'))
    $('panelOptions').append(p.check)
    const key=Object.keys(shortcuts).find(k=>shortcuts[k]===p.id)
    if(key)p.check.append(el('span','shortcut',key))
    p.check.dataset.pane=p.id
    p.check.setAttribute('role','menuitemcheckbox')
  }
  appearance(redraw)
  window.addEventListener('pointerdown',e=>{if(!menu.contains(e.target)&&!anchor?.contains(e.target))hideMenu()},true)
  window.addEventListener('keydown',e=>{
    if(!$('dialog').open&&e.key==='F10'&&!e.shiftKey&&!e.ctrlKey&&!e.altKey&&!e.metaKey){
      e.preventDefault();e.stopImmediatePropagation()
      if(!dropdown.disabled)showMenu(dropdown)
      return
    }
    if(!$('dialog').open&&!e.ctrlKey&&!e.metaKey&&!e.altKey&&!e.shiftKey&&(e.key==='F1'||shortcuts[e.key])){
      e.preventDefault();e.stopImmediatePropagation();hideMenu()
      if(e.key==='F1')guide(active)
      else reveal(shortcuts[e.key])
      return
    }
    if(e.key==='Escape'&&(drag||anchor)){e.preventDefault();e.stopImmediatePropagation();end(true);anchor?.focus({preventScroll:true});hideMenu()}
  },true)
  window.addEventListener('pointermove',move)
  for(const type of ['pointerup','pointercancel','lostpointercapture'])
    window.addEventListener(type,e=>{if(e.pointerId===drag?.id)end(type!=='pointerup')})
  window.addEventListener('blur',()=>{hideMenu();end(true)})
  layout()
  new ResizeObserver(()=>{if(width!==area.clientWidth||height!==area.clientHeight){hideMenu();layout()}}).observe(area)
}
