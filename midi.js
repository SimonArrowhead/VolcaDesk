import {limit, size, check, emptyBank, sample, nameAt, bits, pad, validatePattern} from './bank.js'

export const pause = ms => new Promise(resolve => setTimeout(resolve, ms))
function deadline(promise, ms, reason) {
  let timer
  const stop = new Promise((_, reject) => {
    timer = setTimeout(() => reject(new Error(reason)), ms)
  })
  return Promise.race([promise,stop]).finally(() => clearTimeout(timer))
}
export function unpack(req, reply, size, index) {
  const offset = req[6] === 0x1d ? 8 : 9
  check(reply.at(-1) === 247 && req.slice(0,6).every((b,i) => reply[i] === b), 'badReply')
  check(reply[6] !== 0x24,'busy')
  check(reply[6] === req[6] + 0x30 && reply.length === offset + size + Math.ceil(size/7) + 1,'badReply')
  check(reply[7] === (index & 127) && (offset === 8 || reply[8] === index >> 7),'badReply')
  const raw = new Uint8Array(size)
  let i = 0, pos = offset
  while (i < size) {
    const mask = reply[pos++]
    check(mask < 128, 'badReply')
    for (let bit = 0; bit < 7 && i < size; bit++) {
      const value = reply[pos++]
      check(value < 128,'badReply')
      raw[i++] = value | (((mask >> bit) & 1) << 7)
    }
  }
  return raw
}
const sameBytes=(a,b)=>a===b||a.length===b.length&&a.every((v,i)=>v===b[i])
const sameSample=(a,b)=>a===b||!!(a&&b&&a.name===b.name&&a.level===b.level&&a.speed===b.speed&&sameBytes(a.pcm,b.pcm))
const rawPcm=s=>new Uint8Array(s.pcm.buffer,s.pcm.byteOffset,s.pcm.byteLength)
function sampleHeader(s){
  const bytes=new Uint8Array(32)
  if(s===null)return bytes
  check(s?.pcm instanceof Int16Array&&s.pcm.length>0&&s.pcm.byteLength<=limit&&
    typeof s.name==='string'&&/^[\x20-\x7e]{0,24}$/.test(s.name)&&
    [s.speed,s.level].every(x=>Number.isInteger(x)&&x>=0&&x<=65535),'sampleFormat')
  bytes.set(new TextEncoder().encode(s.name))
  const v=new DataView(bytes.buffer)
  v.setUint32(24,s.pcm.length,true)
  v.setUint16(28,s.level,true)
  v.setUint16(30,s.speed,true)
  return bytes
}
function packet(channel,cmd,index,bytes){
  const start=cmd===0x4d?8:9
  const p=new Uint8Array(start+bytes.length+Math.ceil(bytes.length/7)+1)
  p.set([240,66,48+channel,0,1,45,cmd,index&127])
  if(start===9)p[8]=index>>7
  let k=start
  for(let i=0;i<bytes.length;){
    const mask=k++
    for(let j=0;j<7&&i<bytes.length;j++){
      const b=bytes[i++]
      p[mask]|=(b>>7)<<j
      p[k++]=b&127
    }
  }
  p[k]=247
  return p
}
// Keep a separate device checkpoint. Saving the local archive must never acknowledge a MIDI write.
export class DeviceChanges {
  constructor(bank){
    this.previous=emptyBank()
    this.known=new Set()
    this.uncertain=new Set()
    if(bank){
      bank.slots.forEach((s,i)=>this.accept(false,i,s))
      bank.patterns.forEach((p,i)=>this.accept(true,i,p))
    }
  }
  accept(pattern,i,data){
    if(pattern)this.previous.patterns[i]=data.slice()
    else this.previous.slots[i]=data
    const id=pattern?200+i:i
    this.known.add(id)
    this.uncertain.delete(id)
  }
  // An opened file is a reference for edit markers only. It never confirms device contents.
  reference(id,opened){
    return opened&&!this.known.has(id)?opened:this.previous
  }
  diff(bank,opened=null){
    const slots=[],patterns=[]
    bank.slots.forEach((s,i)=>{
      if(this.uncertain.has(i)||!sameSample(s,this.reference(i,opened).slots[i]))slots.push(i)
    })
    bank.patterns.forEach((p,i)=>{
      if(this.uncertain.has(200+i)||!sameBytes(p,this.reference(200+i,opened).patterns[i]))patterns.push(i)
    })
    return {slots,patterns}
  }
}
function validatePlan(bank,plan){
  check(bank.slots.length===200&&bank.patterns.length===16&&size(bank)<=limit,'capacity')
  check(plan.slots.length+plan.patterns.length>0,'badRequest')
  for(const [list,max] of [[plan.slots,200],[plan.patterns,16]]){
    check(new Set(list).size===list.length&&list.every(i=>Number.isInteger(i)&&i>=0&&i<max),'badRequest')
  }
  for(const i of plan.slots)sampleHeader(bank.slots[i])
  for(const i of plan.patterns)validatePattern(bank.patterns[i])
}
export class Volca {
  constructor(onDisconnect = () => {}) {
    this.onDisconnect = onDisconnect
  }
  async open(access) {
    check(access.sysexEnabled, 'permission')
    function find(ports) {
      const choices = [...ports.values()].filter(p => p.state === 'connected' && /volca/i.test(p.name) && /sample/i.test(p.name))
      check(choices.length === 1, choices.length ? 'multiple' : 'noDevice')
      return choices[0]
    }
    const input = this.input = find(access.inputs)
    const output = this.output = find(access.outputs)
    this.lost = () => {
      if (!this.closed && (input.state === 'disconnected' || output.state === 'disconnected')) {
        this.close('lost')
        this.onDisconnect()
      }
    }
    input.onstatechange = output.onstatechange = this.lost
    try {
      await deadline(Promise.all([input.open(),output.open()]), 6000, 'portTimeout')
      check(!this.closed, 'lost')
      await pause(150)
      this.channel = await this.identify()
    } catch (e) { this.close(); throw e }
    return this
  }
  close(reason = 'cancel') {
    this.closed = true
    this.abort?.(reason)
    for (const port of [this.input, this.output]) {
      if (!port) continue
      port.onstatechange = null
      port.close().catch(() => {})
    }
  }
  async #query(req, timeout, write=false) {
    check(!this.closed && !this.abort, 'lost')
    const identify = req.length === 6 && req[2] === 0x50 && req[3] === 0
    const allowed=write?[0x4d,0x4e,0x4f].includes(req[6]):identify||([0x1d,0x1e,0x1f].includes(req[6])&&req.length<=10)
    check(allowed,'badRequest')
    return new Promise((resolve,reject) => {
      const finish = (error, data) => {
        clearTimeout(timer)
        this.input.onmidimessage = null
        this.abort = null
        if (error) reject(new Error(error))
        else resolve(data)
      }
      const timer = setTimeout(() => finish('timeout'), timeout)
      this.abort = reason => finish(reason)
      this.input.onmidimessage = ({data}) => {
        if (data[0] !== 240 || data[1] !== 66) return
        if (identify && data[2] !== 0x50) return
        if (identify && data.length === 15 && data[5] !== req[4]) return
        finish(null, data)
      }
      try { this.output.send(req) } catch { finish('lost') }
    })
  }
  async identify(signal) {
    let echo = 1 + Math.floor(Math.random()*126)
    for (let attempt = 0; attempt < 2; attempt++) {
      if (signal?.aborted) throw new Error('cancel')
      try {
        const r = await this.#query([240,66,80,0,echo,247], 2200)
        check(r.length === 15 && r[3] === 1 && r[4] < 16 && r[5] === echo &&
          r[6] === 45 && r[7] === 1 && r[8] === 8 && r[9] === 0 && r[14] === 247,'model')
        return r[4]
      } catch (e) {
        if (attempt || e.message !== 'timeout') throw e
        echo = echo % 126 + 1
        await pause(350)
      }
    }
  }
  async #read(channel,cmd,i,n){
    const req=[240,66,48+channel,0,1,45,cmd,i&127]
    if(cmd!==0x1d)req.push(i>>7)
    req.push(247)
    return unpack(req,await this.#query(req,4500+n/12),n,i)
  }
  async #write(channel,cmd,i,bytes){
    const req=packet(channel,cmd,i,bytes)
    const ack=await this.#query(req,10000+req.length/15,true)
    check(ack.length===8&&ack[7]===247&&req.subarray(0,6).every((b,j)=>b===ack[j]),'badReply')
    check(ack[6]===0x23,({36:'busy',37:'capacity',38:'rejected'})[ack[6]]||'badReply')
  }
  async upload(bank,changes,plan,signal,report){
    validatePlan(bank,plan)
    const channel=await this.identify(signal)
    const queue=[],targets=new Set(plan.slots)
    const total=plan.slots.length+plan.patterns.length
    const checking=(step,label)=>{
      if(signal.aborted)throw Error('cancel')
      report(step,label,'check')
    }
    const headerSize=h=>{
      const bytes=new DataView(h.buffer).getUint32(24,true)*2
      check(bytes<=8388608,'badReply')
      return bytes
    }
    const readSample=async(i,h)=>{
      const n=headerSize(h)
      if(!n)return null
      const data=await this.#read(channel,0x1f,i,n)
      return sample(nameAt(h,0,24),new Int16Array(data.buffer),bits(h,28),bits(h,30))
    }
    const compare=(pattern,i,actual,delta)=>{
      const key=pattern?'patterns':'slots',id=pattern?i+200:i
      const same=pattern?sameBytes:sameSample,target=bank[key][i]
      if(same(target,actual)){changes.accept(pattern,i,target);return}
      check(!changes.known.has(id)||same(actual,changes.previous[key][i]),'conflict')
      queue.push({pattern,i,delta,target,id})
    }
    // Complete every check before modifying the first sample, even for a combined send.
    let projected=0
    if(targets.size)for(let i=0;i<200;i++){
      checking(Math.floor(i/5),'SMP '+pad(i))
      const h=await this.#read(channel,0x1e,i,32)
      const n=headerSize(h)
      if(!targets.has(i)){projected+=n;continue}
      const desired=bank.slots[i]?.pcm.byteLength||0
      projected+=desired
      if(signal.aborted)throw Error('cancel')
      compare(false,i,await readSample(i,h),desired-n)
    }
    if(projected>limit)throw Object.assign(Error('capacity'),{excess:projected-limit})
    queue.sort((a,b)=>a.delta-b.delta)
    for(const i of plan.patterns){
      checking(40,'PTN '+pad(i+1,2))
      const actual=await this.#read(channel,0x1d,i,7936)
      validatePattern(actual)
      compare(true,i,actual,0)
    }
    let done=total-queue.length
    for(const {pattern,i,target,id} of queue){
      if(signal.aborted)throw Error('cancel')
      const label=pattern?'PTN '+pad(i+1,2):'SMP '+pad(i)
      report(40+Math.floor(60*done/total),label,'write',done)
      changes.uncertain.add(id)
      // Acknowledge header and audio as one operation. Honour Esc between positions.
      if(pattern)await this.#write(channel,0x4d,i,target)
      else{
        await this.#write(channel,0x4e,i,sampleHeader(target))
        if(target)await this.#write(channel,0x4f,i,rawPcm(target))
      }
      report(40+Math.floor(60*done/total),label,'verify',done)
      if(pattern)check(sameBytes(target,await this.#read(channel,0x1d,i,7936)),'verify')
      else check(sameSample(target,await readSample(i,await this.#read(channel,0x1e,i,32))),'verify')
      changes.accept(pattern,i,target)
      done++
    }
    if(signal.aborted&&done<total)throw Error('cancel')
    report(100,'OK','complete',done)
  }
  async download(signal, report, verify = false) {
    const cancel = () => this.abort?.('cancel')
    signal.addEventListener('abort',cancel)
    const bank = emptyBank()
    let bytes = 0
    try {
      const channel = await this.identify(signal)
      const read = async (command,index,n) => {
        if (signal.aborted) throw new Error('cancel')
        return this.#read(channel,command,index,n)
      }
      for (let i=0; i<200; i++) {
        report(i, 'SMP '+pad(i))
        const header = await read(0x1e,i,32)
        const n = new DataView(header.buffer).getUint32(24,true) * 2
        bytes += n
        check(bytes <= 8388608,'badReply')
        if (!n) continue
        const data = await read(0x1f,i,n)
        if (verify) {
          report(i, 'SMP '+pad(i)+' ×2')
          const secondHeader = await read(0x1e,i,32)
          check(header.every((b,j) => b === secondHeader[j]), 'mismatch')
          const second = await read(0x1f,i,n)
          check(data.every((b,j) => b === second[j]), 'mismatch')
        }
        bank.slots[i] = sample(nameAt(header,0,24), new Int16Array(data.buffer),bits(header,28),bits(header,30))
      }
      for (let i=0; i<16; i++) {
        report(i+200, 'PTN '+pad(i+1,2))
        const data = await read(0x1d,i,7936)
        validatePattern(data)
        bank.patterns[i] = data
      }
      if (signal.aborted) throw new Error('cancel')
      report(216,'OK')
      return bank
    } finally { signal.removeEventListener('abort',cancel) }
  }
}
