import {check, emptyBank, sample, nameAt, bits, pad, validatePattern} from './bank.js'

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
  // No generic MIDI passthrough. Only a model inquiry or one of three data requests can reach send().
  async #query(req, timeout) {
    check(!this.closed && !this.abort, 'lost')
    const identify = req.length === 6 && req[2] === 0x50 && req[3] === 0
    check(identify || ([0x1d,0x1e,0x1f].includes(req[6]) && req.length <= 10), 'badRequest')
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
  async download(signal, report, verify = false) {
    const cancel = () => this.abort?.('cancel')
    signal.addEventListener('abort',cancel)
    const bank = emptyBank()
    let bytes = 0
    try {
      const channel = await this.identify(signal)
      const read = async (command,index,n) => {
        if (signal.aborted) throw new Error('cancel')
        const req = [240,66,48+channel,0,1,45,command,index & 127]
        if (command !== 0x1d) req.push(index >> 7)
        req.push(247)
        const reply = await this.#query(req, 4500 + n / 12)
        return unpack(req,reply,n,index)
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
