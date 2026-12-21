// Row ids refer to slots or to the current folder. A filtered view is the
// complete domain for range selection, select-all and subsequent operations.
export class MultiSelect {
  constructor(node,actions){
    this.list=node
    this.actions=actions
    this.ids=[]
    this.reset([])
    node.setAttribute('role','listbox')
    node.setAttribute('aria-multiselectable','true')
    node.tabIndex=0
    node.onkeydown=e=>this.key(e)
    node.onmousedown=e=>{if(e.target===node)node.focus({preventScroll:true})}
  }
  reset(ids,focus=ids[0],anchor=focus){
    this.marked=new Set(ids)
    this.current=focus
    this.anchor=anchor
  }
  get selection(){return this.ids.filter(id=>this.marked.has(id))}
  snapshot(){return [this.selection,this.current,this.anchor]}
  bind(ids){
    this.ids=ids
    const visible=new Set(ids)
    for(const i of this.marked)if(!visible.has(i))this.marked.delete(i)
    if(!visible.has(this.current))this.current=this.selection[0]
    if(!visible.has(this.anchor))this.anchor=this.current
    for(const [index,id] of ids.entries()){
      const b=this.list.children[index]
      b.tabIndex=-1
      b.id=this.list.id+'-row-'+id
      b.setAttribute('role','option')
      b.onclick=e=>{
        this.list.focus({preventScroll:true})
        this.choose(id,e,true)
      }
    }
    this.paint()
  }
  paint(scroll=false){
    this.list.removeAttribute('aria-activedescendant')
    this.ids.forEach((id,index)=>{
      const b=this.list.children[index]
      const selected=this.marked.has(id)
      b.classList.toggle('selected',selected)
      b.classList.toggle('lead',this.current===id)
      b.setAttribute('aria-selected',selected)
      if(this.current===id){
        this.list.setAttribute('aria-activedescendant',b.id)
        if(scroll){
          const y=b.offsetTop
          if(y<this.list.scrollTop)this.list.scrollTop=y
          else if(y+b.offsetHeight>this.list.scrollTop+this.list.clientHeight)this.list.scrollTop=y+b.offsetHeight-this.list.clientHeight
        }
      }
    })
    this.actions.changed?.(this.selection)
  }
  choose(id,e,click=false){
    const multi=e.ctrlKey||e.metaKey
    const valid=this.actions.selectable
    if(e.shiftKey){
      if(this.anchor===undefined)this.anchor=this.ids[0]
      if(!multi)this.marked.clear()
      const a=this.ids.indexOf(this.anchor),b=this.ids.indexOf(id)
      for(let j=Math.min(a,b);j<=Math.max(a,b);j++){
        const i=this.ids[j]
        if(valid(i))this.marked.add(i)
      }
      this.current=id
    }else if(multi&&valid(id)){
      if(!this.selection.every(valid))this.marked.clear()
      this.current=this.anchor=id
      if(this.marked.has(id))this.marked.delete(id)
      else this.marked.add(id)
    }else{
      this.reset([id])
      this.actions.single(id,click)
    }
    this.paint(!click)
  }
  key(e){
    if(e.altKey||e.isComposing)return
    const ctrl=e.ctrlKey||e.metaKey, k=e.key.toLowerCase(), n=this.ids.length
    const delta=k==='arrowdown'?1:k==='arrowup'?-1:0
    const handle=()=>{
      if(ctrl&&k==='a'){
        const all=this.ids.filter(this.actions.selectable)
        this.reset(all,all.includes(this.current)?this.current:all[0]);this.paint()
      }else if(ctrl&&delta&&!e.shiftKey)this.actions.move(delta)
      else if(ctrl&&k==='z'&&this.actions.undo)this.actions.undo()
      else if(ctrl&&!e.shiftKey)return false
      else if(delta||k==='home'||k==='end'){
        if(!n)return true
        const current=this.ids.indexOf(this.current)
        const i=k==='home'?0:k==='end'?n-1:current<0?0:Math.min(n-1,Math.max(0,current+delta))
        this.choose(this.ids[i],e)
      }else if(k==='delete'&&!e.repeat)this.actions.remove()
      else if(k==='insert'&&this.actions.add)this.actions.add()
      else if(k==='enter'||k===' '){
        if(!e.repeat&&this.current!==undefined)this.actions.play(this.current,k)
      }else return false
      return true
    }
    if(handle()){e.preventDefault();e.stopPropagation()}
  }
}

// Walk from the leading edge so each selected row advances once.
export function shiftOrder(count,ids,direction){
  if(!ids.length||ids[0]+direction<0||ids.at(-1)+direction>=count)return null
  const order=Array.from({length:count},(_,i)=>i)
  const rows=direction<0?ids:[...ids].reverse()
  for(const i of rows){
    const j=i+direction
    ;[order[i],order[j]]=[order[j],order[i]]
  }
  return order
}
