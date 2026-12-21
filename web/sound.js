import {rate, emptyBank, part, bits, setBit, rename, pcm16, sample, ratio, duration} from './bank.js'

// Original synthetic sounds. Deterministic generation keeps the demo reproducible.
export function kit() {
  const b = emptyBank()
  let seed = 41
  const noise = () => ((seed = Math.imul(1664525,seed) + 1013904223 >>> 0) / 2147483648) - 1
  const sin = cycles => Math.sin(2*Math.PI*cycles)
  const sounds = [
    ['Deep Kick', .64, t => sin(47*t + 1.94*(1-Math.exp(-77*t)) + 1.1*(1-Math.exp(-7*t))) * Math.exp(-5*t) + .25*noise()*Math.exp(-170*t)],
    ['Tape Snare', .36, t => (.5*sin(172*t)*Math.exp(-8*t) + noise()*.72)*Math.exp(-12*t)],
    ['Closed Hat', .12, t => (noise()*.7+.25*sin(6380*t))*Math.exp(-36*t)],
    ['Open Hat', .55, t => (.61*noise()+.14*sin(4382*t)+.13*sin(7626*t))*Math.exp(-8*t)],
    ['Hand Clap', .32, t => noise()*(t<.042 ? Math.exp(-130*(t%.014)) : Math.exp(-17*(t-.042)))],
    ['Rim Click', .18, t => (.5*sin(490*t)+.3*sin(861*t)+.2*noise())*Math.exp(-27*t)],
    ['Floor Tom', .48, t => sin(83*t+.57*(1-Math.exp(-54*t)))*Math.exp(-8*t)],
    ['Shaker', .16, t => noise()*Math.sin(Math.PI*t/.16)*Math.exp(-7*t)],
    ['Sub Bass', .43, t => (.66*sin(55*t)+.2*sin(110*t)+.08*sin(164*t))*Math.exp(-3.8*t)],
    ['Chord Stab', .74, t => [220,261.63,329.63,392].reduce((v,f)=>v+.2*(sin(f*t)+.28*sin(2.01*f*t)),0)*Math.exp(-5*t)],
    ['Woodblock', .19, t => (.6*sin(758*t)+.28*sin(1103*t))*Math.exp(-24*t)],
    ['Ride Bell', 1.25, t => (.23*sin(1011*t)+.2*sin(2201*t)+.25*sin(4516*t)+.25*noise())*Math.exp(-3*t)],
    ['Glass Pluck', .72, t => (.6*sin(440*t)+.22*sin(882*t)+.1*sin(1760*t))*Math.exp(-6*t)],
    ['Clave', .09, t => sin(1460*t)*Math.exp(-53*t)],
    ['Air Pad', 1.86, t => (.31*sin(220*t)+.31*sin(221*t)+.18*sin(330*t)+.11*sin(392*t))*Math.sin(t*Math.PI/1.86)],
    ['Vinyl Dust', .87, t => noise()*(.13+.73*Math.pow(Math.max(0,noise()),80))*Math.exp(-1.85*t)]
  ]
  sounds.forEach(([name, time, fn], i) => {
    const data = Float32Array.from({length:Math.round(time*rate)}, (_,j) =>
      fn(j/rate)*.91*Math.min(1,j/30,(time*rate-j)/290))
    b.slots[i] = sample(name,pcm16(data))
  })
  const rhythms = [
    [[1,5,9,13],[5,13],[1,3,5,7,9,11,13,15],[3,11,15],[5,13],[4,10,16],[8,14],[2,4,6,8,10,12,14,16],[1,7,9,12],[3,11]],
    [[1,4,7,11,15],[5,13,16],[1,3,7,9,11,15],[8,14],[5,13],[4,12],[2,10],[3,6,9,12,15],[1,7,11],[4,10]],
    [[1,9,12],[5,13],[2,3,7,9,10,11,15,16],[4,12],[13],[7,15],[6,14],[2,4,6,8,10,12,14,16],[1,4,7,12],[1,9]],
    [[1,7,9,14],[5,13],[1,4,7,10,13,16],[3,11],[5],[2,8,12,16],[14,15],[1,3,5,7,9,11,13,15],[1,8,11],[3,7,11,15]]
  ]
  rhythms.forEach((tracks,i) => {
    const p = b.patterns[i]
    rename(p, ['Night Drive','Broken Beat','Half Time','Off Grid'][i])
    tracks.forEach((hits,k) => {
      p[part(k)+10] = [120,86,40,44,63,38,77,51,100,77][k]
      hits.forEach(s => setBit(p,part(k)+2,s-1,true))
    })
  })
  return b
}

export class Player {
  constructor(state, changed) {
    this.state=state
    this.request=0
    this.changed=changed
    this.volume=.68
    this.playing=false
    this.sources=new Set()
    this.buffers=new WeakMap()
  }
  ready() {
    if (!this.ctx) {
      this.ctx = new AudioContext()
      this.master = this.ctx.createGain()
      this.master.connect(this.ctx.destination)
      this.setVolume(this.volume)
    }
    if(this.ctx.state !== 'running') this.ctx.resume().catch(()=>this.stop())
    return this.ctx
  }
  setVolume(n) {
    this.volume = n
    this.master?.gain.setTargetAtTime(n, this.ctx.currentTime,.015)
  }
  trigger(s, when, offset = 0, track = -1, step = -1, repeat = false) {
    if (!s?.pcm.length) return
    const c = this.offline || this.ready()
    let speed = ratio(s), level = s.level/65535, pan = 0, start=0, end=s.pcm.length/rate
    let reverse=false, loop=repeat, attack=0, decay=0
    if(track !== -1) {
      const p=this.state.bank.patterns[this.state.pattern], k=part(track), flags=p[k+9]
      if(!(flags&16)) return
      const param = n => ((flags & 1) && p[k+64*(n-9)+step*4]) || p[k+n]
      const unit = n => (param(n)&127)/127
      const pitch=param(12)
      speed *= 2 ** Math.max(-3,Math.min(3,((pitch&127)-64)/(pitch<128?12:32)))
      level *= unit(10)*.52
      pan=((param(11)&127)-64)/64
      start=Math.min(end-1/rate,unit(18)*end)
      end=start+Math.max(1/rate,unit(19)*(end-start))
      attack=unit(13)**2
      decay=unit(14)<1 ? 2*unit(14)**2 : 0
      loop=!!(flags&2)
      reverse=!!(flags&8)
      when+=(((flags&1 && p[k+48+step])||p[k+21])&127)/127*15/this.state.bpm
      this.voices[track]?.stop(when)
    }
    let cache=this.buffers.get(s.pcm)
    if(!cache) this.buffers.set(s.pcm,cache={})
    if(!cache[reverse]) {
      const buffer=c.createBuffer(1,s.pcm.length,rate), target=buffer.getChannelData(0)
      for(let j=0;j<s.pcm.length;j++) target[j]=s.pcm[reverse ? s.pcm.length-1-j : j]/32768
      cache[reverse]=buffer
    }
    const audio=c.createBufferSource(), gain=c.createGain(), stereo=c.createStereoPanner()
    audio.buffer=cache[reverse]
    audio.playbackRate.value=speed
    stereo.pan.value=pan
    gain.gain.value=attack ? 0 : level
    if(attack) {
      gain.gain.setValueAtTime(0,when)
      gain.gain.linearRampToValueAtTime(level,when+attack)
    }
    if(decay) {
      gain.gain.setValueAtTime(level,when+attack)
      gain.gain.linearRampToValueAtTime(0,when+attack+decay)
    }
    audio.connect(gain).connect(stereo).connect(this.master)
    audio.loop=loop
    const begin=reverse ? audio.buffer.duration-end : start
    audio.loopStart=begin
    audio.loopEnd=begin+end-start
    this.sources.add(audio)
    if(track>=0) this.voices[track]=audio
    audio.onended=()=>{
      this.sources.delete(audio)
      if(track>=0 && this.voices[track]===audio) this.voices[track]=null
      audio.disconnect(); gain.disconnect(); stereo.disconnect()
    }
    if(loop) audio.start(when,begin+offset*(end-start))
    else audio.start(when,begin+offset*(end-start),(end-start)*(1-offset))
    return audio
  }
  // Play a short grain between consecutive pointer positions. Reverse drags
  // read backwards, and the sample distance per second sets the pitch.
  scrub(s,from,to,seconds){
    if(!s||from===to||!s.level)return
    const c=this.ready(), length=Math.max(2,Math.round(c.sampleRate*Math.min(.075,Math.max(.018,seconds))))
    const buffer=c.createBuffer(1,length,c.sampleRate), out=buffer.getChannelData(0)
    const speed=(to-from)*s.pcm.length/(c.sampleRate*Math.max(.004,seconds))
    for(let i=0;i<length;i++){
      const pos=from*s.pcm.length+i*speed
      if(pos<0||pos>=s.pcm.length)break
      const n=Math.floor(pos),a=s.pcm[n],b=s.pcm[n+1]??a
      const envelope=Math.min(1,i/100,(length-i-1)/100)
      out[i]=(a+(b-a)*(pos-n))/32768*envelope*s.level/65535
    }
    const voice=c.createBufferSource()
    voice.buffer=buffer;voice.connect(this.master)
    this.sources.add(voice)
    voice.onended=()=>{this.sources.delete(voice);voice.disconnect()}
    voice.start()
  }
  preview(s,offset=0,loop=false,external=false) {
    this.external=external
    this.endPreview()
    if(!s) return
    const now=this.ready().currentTime
    const audio=this.trigger(s,now,Math.min(.999,offset),-1,-1,loop)
    if(!audio) return
    this.previewVoice=audio
    this.previewStart=now-offset*duration(s)
    this.previewDuration=duration(s)
    this.previewVoice.addEventListener('ended',()=>{
      if(audio===this.previewVoice) {this.previewVoice=null; this.changed()}
    })
    this.changed()
  }
  endPreview() {
    this.request++
    const v=this.previewVoice
    this.previewVoice=null
    v?.stop()
  }
  play() {
    if(this.playing) {this.stop();return}
    const c=this.ready()
    this.endPreview()
    this.voices=[]
    this.queue=[]
    this.playing=true
    let next=c.currentTime+.028, step=-1
    const schedule=()=>{
      if(next<c.currentTime-.05) next=c.currentTime+.02
      while(next<c.currentTime+.09) {
        const p=this.state.bank.patterns[this.state.pattern], mask=bits(p,8)
        if (!mask) {this.stop();return}
        do {step=(step+1)%16} while(!(mask&(1<<step)))
        for(let i=0;i<10;i++) {
          const k=part(i)
          if((bits(p,k+2)&(1<<step))) this.trigger(this.state.bank.slots[p[k]],next,0,i,step)
        }
        this.queue.push({step,time:next})
        next+=15/this.state.bpm
      }
    }
    this.timer=setInterval(schedule,25)
    schedule()
    this.changed()
  }
  stop() {
    this.request++
    clearInterval(this.timer)
    this.playing=false
    this.previewVoice=null
    for(const s of this.sources) s.stop()
    this.sources.clear()
    this.changed()
  }
  position() {
    if(!this.playing) return -1
    while(this.queue.length>1 && this.queue[1].time<=this.ctx.currentTime) this.queue.shift()
    return this.queue[0]?.step ?? -1
  }
  cyclePosition(){
    if(!this.playing)return 0
    const mask=bits(this.state.bank.patterns[this.state.pattern],8)
    const active=Array.from({length:16},(_,i)=>i).filter(i=>mask&(1<<i))
    const event=this.queue[0]
    if(!event||!active.length)return 0
    const fraction=Math.min(1,Math.max(0,(this.ctx.currentTime-event.time)*this.state.bpm/15))
    return (Math.max(0,active.indexOf(event.step))+fraction)/active.length
  }
}

// Use the playback engine for both the audible sequence and its one-cycle view.
export async function renderCycle(state,steps){
  if(!steps.length)return null
  const interval=15/state.bpm
  const mix=new Player(state,()=>{})
  const c=mix.offline=new OfflineAudioContext(1,Math.round(rate*interval*steps.length),rate)
  mix.master=c.destination;mix.voices=[]
  const p=state.bank.patterns[state.pattern]
  steps.forEach((step,j)=>{
    for(let i=0;i<10;i++){
      const k=part(i)
      if(bits(p,k+2)&(1<<step))mix.trigger(state.bank.slots[p[k]],j*interval,0,i,step)
    }
  })
  const audio=await c.startRendering()
  return sample('Mix',pcm16(audio.getChannelData(0)))
}
