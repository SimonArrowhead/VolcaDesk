export const $ = id => document.getElementById(id)
export function el(tag, cls, text) {
  const node=document.createElement(tag)
  if (cls) node.className=cls
  if (text!==undefined) node.textContent=text
  return node
}
export const pl = (new URL(location.href).searchParams.get('lang') || navigator.language).startsWith('pl')
export const t=(en,polish)=>pl ? polish : en
const paths = {
  folder:'M3 19V5h7l2 3h9v3M3 19l3-8h16l-3 8Z',
  download:'M4 15v5h16v-5M12 3v12m-5-5 5 5 5-5',
  plug:'M6 9h12v3a6 6 0 0 1-12 0ZM4 9h16M9 9V3m6 6V3m-3 15v3',
  globe:'M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0M3 12h18M12 3Q4 12 12 21Q20 12 12 3',
  help:'M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0M9.3 9a2.75 2.75 0 1 1 4.5 2.4q-1.8 1.1-1.8 2.6m0 3v.1',
  down:'M6 9l6 6 6-6',
  plus:'M12 4v16M4 12h16',
  layers:'M3 12v1M7.5 7v10M12 3v18M16.5 6v12M21 10v4',
  search:'M17 10a7 7 0 1 1-14 0 7 7 0 1 1 14 0M15 15l6 6',
  prev:'M5 5h1v14H5zM18 5 8 12l10 7Z',
  play:'M6 4v16l13-8Z', stop:'M5 5h14v14H5Z',
  next:'M19 5h-1v14h1ZM6 5l10 7-10 7Z',
  repeat:'M20 10V8a2 2 0 0 0-2-2H4l3-3M4 6l3 3m-3 5v2a2 2 0 0 0 2 2h14l-3-3m3 3-3 3',
  speaker:'M3 9h4l5-4v14l-5-4H3ZM16 9q2 3 0 6m3-9q5 6 0 12',
  muted:'M3 9h4l5-4v14l-5-4H3ZM16 10l5 5m0-5-5 5',
  sliders:'M3 7h4m4 0h10M3 17h10m4 0h4M7 4h4v6H7ZM13 14h4v6h-4Z',
  grid:'M3 4h4v6H3ZM10 4h4v6h-4ZM17 4h4v6h-4ZM3 14h4v6H3ZM10 14h4v6h-4ZM17 14h4v6h-4Z',
  dots:'M5 12h.2m6.8 0h.2m6.8 0h.2',
  undo:'M9 5 3 11l6 6M3 11h12q6 0 6 8',
  erase:'M3 14 14 3l7 7-10 10H8ZM8 9l7 7m-5 4h11',
  lock:'M5 10h14v11H5ZM8 10V7a4 4 0 0 1 8 0v3M12 14v3',
  external:'M6 18 18 6M6 6h12v12',
  close:'M5 5l14 14M19 5 5 19',
  mouse:'M5 10V9a7 7 0 1 1 14 0v6a7 7 0 1 1-14 0ZM12 6v4'
}
export function icon(name) {
  const svg=document.createElementNS('http://www.w3.org/2000/svg','svg')
  const path=document.createElementNS(svg.namespaceURI,'path')
  svg.setAttribute('viewBox','0 0 24 24')
  svg.setAttribute('aria-hidden','true')
  path.setAttribute('d',paths[name])
  path.setAttribute('stroke','currentColor')
  path.setAttribute('stroke-width',name==='dots'?3.5:1.9)
  path.setAttribute('stroke-linejoin','round')
  path.setAttribute('stroke-linecap','round')
  path.setAttribute('fill',['prev','next','play','stop'].includes(name)?'currentColor':'none')
  svg.append(path)
  return svg
}
export function button(text, fn, cls) {
  const b=el('button',cls,text)
  b.onclick=fn
  return b
}
export function hint(node, title) {
  node.title=title
  node.setAttribute('aria-label',title)
}
let noticeTimer
export function notify(msg) {
  clearTimeout(noticeTimer)
  $('notice').textContent=msg
  $('notice').hidden=false
  noticeTimer=setTimeout(()=>$('notice').hidden=true,4000)
}
export function modal(title,nodes,actions,cancel) {
  const d=$('dialog')
  $('modalTitle').textContent=title
  $('modalBody').replaceChildren(...nodes.map(n=>typeof n==='string'?el('p',null,n):n))
  $('modalActions').replaceChildren(...actions)
  const dismiss=cancel || (()=>d.close())
  $('dismiss').onclick=dismiss
  d.oncancel=e=>{e.preventDefault(); dismiss()}
  if (!d.open) d.showModal()
  $('dismiss').focus()
}
export const close=()=>$('dialog').close()
export const cancelButton=(fn=close)=>button(t('Cancel','Anuluj'),fn)
export const primary=(caption,fn)=>button(caption,fn,'primary')
export function ask(title, msg, action, fn) {
  modal(title,[msg],[cancelButton(),primary(action,()=>{close();fn()})])
}
export function field(caption,node) {
  const l=el('label')
  l.append(el('span',null,caption),node)
  return l
}
export function toggle(caption,checked) {
  const control=el('input')
  control.type='checkbox'
  control.checked=checked
  const label=el('label')
  label.append(control,el('span',null,caption))
  return {control,label}
}
export function slider(caption,min,max,value,format=String) {
  const r=el('input'),out=el('output')
  r.type='range'
  r.min=min; r.max=max; r.value=value
  r.oninput=()=>out.textContent=format(+r.value)
  r.oninput()
  const label=field(caption,r)
  label.append(out)
  return {label,r,value:()=>+r.value}
}
export function draw(canvas,pcm,mini=false,selected=false) {
  const w=Math.round(canvas.clientWidth*devicePixelRatio),h=Math.round(canvas.clientHeight*devicePixelRatio)
  if(!w||!h) return
  canvas.width=w; canvas.height=h
  const c=canvas.getContext('2d')
  c.fillStyle=mini?(selected?'#fff':'#747672'):'#fb5237'
  c.fillRect(0,h/2,w,1)
  if(!pcm) return
  const stride=mini ? Math.max(2,Math.round(2*devicePixelRatio)) : Math.max(1,Math.round(devicePixelRatio))
  for(let x=0;x<w;x+=stride) {
    const start=Math.floor(x/w*pcm.length), end=Math.min(pcm.length,Math.ceil((x+stride)/w*pcm.length))
    let hi=0,lo=0
    for(let i=start;i<end;i++) {hi=Math.max(hi,pcm[i]);lo=Math.min(lo,pcm[i])}
    if(mini) {hi=Math.max(hi,-lo);lo=-hi}
    const scale=h/65536
    c.fillRect(x,h/2-hi*scale,mini?stride*.58:stride,Math.max(1,(hi-lo)*scale))
  }
}
document.documentElement.lang=t('en','pl')
if(pl) document.querySelectorAll('[data-pl]').forEach(n=>n.textContent=n.dataset.pl)
document.querySelectorAll('[data-icon]').forEach(n=>n.replaceWith(icon(n.dataset.icon)))
