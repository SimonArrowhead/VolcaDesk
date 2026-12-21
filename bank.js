export const rate = 31250, limit = 8125000
export const pad = (i, n = 3) => String(i).padStart(n, '0')
export const part = i => 128 + i * 768
export const bits = (data, pos) => data[pos] | (data[pos + 1] << 8)
export function setBit(data, pos, step, on) {
  const byte = pos + (step >> 3), mask = 1 << (step % 8)
  data[byte] = on ? data[byte] | mask : data[byte] & ~mask
}
export function check(value, msg = 'Invalid .vlcspllib') {
  if (!value) throw new Error(msg)
}
const encoder = new TextEncoder()
const decoder = new TextDecoder('utf-8', { fatal: true })
export const nameAt = (data, pos, len) => String.fromCharCode(...data.subarray(pos, pos + len))
  .split('\0')[0].replace(/[^\x20-\x7e]/g, '?').trimEnd()
export const patternName = p => nameAt(p, 16, 32)
export function rename(p, name) {
  p.fill(0, 16, 48)
  p.set(encoder.encode(name.replace(/[^\x20-\x7e]/g, '?').slice(0, 32)), 16)
}
export function validatePattern(p) {
  check(p?.length === 7936 && nameAt(p, 0, 4) === 'PTST' && nameAt(p, 7932, 4) === 'PTED', 'Invalid pattern')
  for (let i = 0; i < 10; i++) check(p[part(i)] < 200, 'Invalid slot')
}
export function blankPattern() {
  const p = new Uint8Array(7936)
  p.set(encoder.encode('PTST'))
  p.set([184, 51, 255, 0, 255, 255], 4)
  p.set(encoder.encode('PTED'), 7932)
  for (let i = 0; i < 10; i++) {
    p[part(i)] = i
    p.set([127, 16, 127, 64, 192, 0, 127, 64, 0, 0, 0, 127, 0, 0], part(i) + 8)
  }
  return p
}
export const emptyBank = () => ({
  slots: Array(200).fill(null), patterns: Array.from({length: 16}, blankPattern)
})
export const size = bank => bank.slots.reduce((a, s) => a + (s?.pcm.byteLength ?? 0), 0)
export function pcm16(samples) {
  const values = new Int16Array(samples.length)
  for (let i = 0; i < values.length; i++) values[i] = Math.round(Math.max(-1, Math.min(1, samples[i])) * 32767)
  return values
}
export const sample = (name, pcm, level = 65535, speed = 16384) => ({name, pcm, level, speed})
export const ratio = s => (s.speed || 16384) / 16384
export const duration = s => s.pcm.length / rate / ratio(s)

// ZIP subset used by the desktop app. Never extract paths or trust a declared size.
const checksumTable = Uint32Array.from({length:256}, (_, n) => {
  for (let i = 0; i < 8; i++) n = n & 1 ? 0xedb88320 ^ (n >>> 1) : n >>> 1
  return n
})
function crc32(data) {
  let n = 0xffffffff
  for (const byte of data) n = checksumTable[(n ^ byte) & 255] ^ (n >>> 8)
  return (~n) >>> 0
}
function zip(files) {
  const sections = [], directory = []
  let offset = 0, length = 0
  for (const [filename, data] of files) {
    const name = encoder.encode(filename), crc = crc32(data)
    for (const central of [false, true]) {
      const header = new Uint8Array((central ? 46 : 30) + name.length)
      const v = new DataView(header.buffer)
      v.setUint32(0, central ? 0x02014b50 : 0x04034b50, true)
      if (central) {
        v.setUint16(4, 20, true)
        v.setUint32(42, offset, true)
      }
      // The central directory has two extra bytes before the flags.
      const shift = central ? 2 : 0
      v.setUint16(4 + shift, 20, true)
      v.setUint16(12 + shift, 0x21, true)
      v.setUint32(14 + shift, crc, true)
      v.setUint32(18 + shift, data.length, true)
      v.setUint32(22 + shift, data.length, true)
      v.setUint16(26 + shift, name.length, true)
      header.set(name, central ? 46 : 30)
      if (central) { directory.push(header); length += header.length }
      else sections.push(header, data)
    }
    offset += 30 + name.length + data.length
  }
  const end = new DataView(new ArrayBuffer(22))
  end.setUint32(0, 0x06054b50, true)
  end.setUint16(8, files.size, true)
  end.setUint16(10, files.size, true)
  end.setUint32(12, length, true)
  end.setUint32(16, offset, true)
  return new Blob([...sections, ...directory, end], {type:'application/zip'})
}
async function unpack(input) {
  check(input.size >= 22 && input.size <= 64 * 1024 * 1024, 'ZIP size')
  const bytes = new Uint8Array(await input.arrayBuffer())
  const v = new DataView(bytes.buffer)
  const u32 = off => v.getUint32(off, true), u16 = off => v.getUint16(off, true)
  let end = bytes.length - 22
  while (end >= Math.max(0, bytes.length - 65557) && u32(end) !== 0x06054b50) end--
  check(end >= 0 && u32(end) === 0x06054b50 && end + 22 + u16(end+20) === bytes.length)
  const count = u16(end+10), start = u32(end+16)
  check(count >= 233 && count <= 433 && start + u32(end+12) === end)
  let at = start, total = 0
  const files = new Map()
  for (let i = 0; i < count; i++) {
    check(at + 46 <= end && u32(at) === 0x02014b50)
    const len = u16(at+28), name = decoder.decode(bytes.subarray(at+46, at+46+len))
    const offset = u32(at+42), packed = u32(at+20), size = u32(at+24), method = u16(at+10)
    check(!files.has(name) && /^(FileInformation\.xml|(Prog_\d{3}\.prog|Smpl_\d{3}\.smpl)_(bin|info))$/.test(name))
    check((method === 0 || method === 8) && !(u16(at+8) & 1) && offset + 30 <= start && u32(offset) === 0x04034b50)
    const pos = offset + 30 + u16(offset+26) + u16(offset+28)
    check(pos + packed <= start && u16(offset+8) === method && packed <= 32*1024*1024)
    check(decoder.decode(bytes.subarray(offset+30, offset+30+u16(offset+26))) === name)
    total += size
    check(total <= 48*1024*1024 && size <= (name.endsWith('_bin') ? 32*1024*1024 : 131072), 'ZIP limit')
    let data = bytes.slice(pos, pos+packed)
    if (method === 8) {
      const reader = new Blob([data]).stream().pipeThrough(new DecompressionStream('deflate-raw')).getReader()
      const raw = new Uint8Array(size)
      let n = 0
      try {
        for (;;) {
          const {value, done} = await reader.read()
          if (done) break
          check(n + value.length <= size)
          raw.set(value, n)
          n += value.length
        }
      } finally { await reader.cancel() }
      check(n === size)
      data = raw
    }
    check(size === data.length && crc32(data) === u32(at+16), 'ZIP CRC • ' + name)
    files.set(name, data)
    at += 46 + len + u16(at+30) + u16(at+32)
  }
  check(at === end)
  return files
}
const prefix = (prog, i) => (prog ? 'Prog_' : 'Smpl_') + pad(i) + (prog ? '.prog' : '.smpl')
const sum = bytes => bytes.length ? SparkMD5.ArrayBuffer.hash(bytes.buffer) : ''
function parseXML(bytes, root) {
  check(bytes)
  const str = decoder.decode(bytes)
  check(!/<!DOCTYPE|<!ENTITY/i.test(str))
  const xml = new DOMParser().parseFromString(str, 'application/xml').documentElement
  check(xml.nodeName === root && !xml.querySelector('parsererror'))
  return xml
}
function field(node, name) {
  const children = [...node.children].filter(c => c.nodeName === name)
  check(children.length === 1, 'XML • ' + name)
  return children[0]
}
function readNum(xml, key, max) {
  const value = field(xml, key).textContent.trim()
  check(/^\d+$/.test(value) && Number(value) <= max)
  return Number(value)
}
export async function openBank(input) {
  const files = await unpack(input)
  const manifest = parseXML(files.get('FileInformation.xml'), 'KorgMSLibrarian_Data')
  const contents = field(manifest, 'Contents')
  check(field(manifest, 'Product').textContent === 'volca sample 2')
  const bank = emptyBank()
  bank.meta = new Map()
  let expected = 233
  for (const prog of [true, false]) {
    const count = prog ? 16 : 200, type = prog ? 'Program' : 'Sample'
    const items = [...contents.children].filter(e => e.nodeName === type + 'Data')
    check(items.length === count && +contents.getAttribute('Num' + type + 'Data') === count)
    for (let i = 0; i < count; i++) {
      const key = prefix(prog, i), infoKey = key + '_info', binKey = key + '_bin'
      check(field(items[i], 'Information').textContent === infoKey && field(items[i], type + 'Binary').textContent === binKey)
      const meta = parseXML(files.get(infoKey), type + 'Information')
      const data = files.get(binKey)
      check(sum(data || []) === field(meta, 'MD5').textContent.trim().toLowerCase(), 'MD5 • ' + key)
      if (prog) {
        validatePattern(data)
        bank.patterns[i] = data
      } else {
        const frames = readNum(meta, 'Length', 16777216)
        check(frames ? data?.length === frames*2 : !data)
        const name = field(meta, 'Name').textContent
        if (frames) {
          bank.slots[i] = sample(name, new Int16Array(data.buffer), readNum(meta, 'Level', 65535), readNum(meta, 'Speed', 65535))
          bank.slots[i].meta = meta
          expected++
        }
      }
      bank.meta.set(key, meta)
    }
  }
  check(files.size === expected)
  return bank
}
const xml = text => encoder.encode('<?xml version="1.0" encoding="UTF-8"?>\r\n\r\n' + text + '\r\n')
export function saveBank(bank) {
  const files = new Map()
  const items = []
  for (const prog of [true, false]) {
    const type = prog ? 'Program' : 'Sample'
    for (let i = 0; i < (prog ? 16 : 200); i++) {
      const key = prefix(prog, i), slot = bank.slots[i]
      const bytes = prog ? bank.patterns[i] : new Uint8Array(slot?.pcm.buffer || 0)
      if (prog) validatePattern(bytes)
      const prior = prog || !slot ? bank.meta?.get(key) : slot.meta
      const info = prior?.cloneNode(true) || document.implementation.createDocument(null, type + 'Information').documentElement
      const set = (key, value) => {
        let el = info.getElementsByTagName(key)[0]
        if (!el) el = info.appendChild(info.ownerDocument.createElement(key))
        el.textContent = String(value)
      }
      set('Name', prog ? patternName(bytes) : slot?.name || '')
      if (!prior) {
        if (!prog) set('Author','')
        set('Comment','')
      }
      set('MD5',sum(bytes))
      if (!prog) {
        set('Length',bytes.length/2)
        set('Level',slot?.level ?? 0)
        set('Speed',slot?.speed ?? 0)
      }
      if (bytes.length) files.set(key+'_bin',bytes)
      files.set(key+'_info',xml(new XMLSerializer().serializeToString(info)))
      items.push('<'+type+'Data><Information>'+key+'_info</Information><'+type+'Binary>'+key+'_bin</'+type+'Binary></'+type+'Data>')
    }
  }
  files.set('FileInformation.xml',xml('<KorgMSLibrarian_Data><Product>volca sample 2</Product><Contents NumProgramData="16" NumSampleData="200" NumPresetInformation="0">'+items.join('')+'</Contents></KorgMSLibrarian_Data>'))
  return zip(files)
}
export function wav(s) {
  const pcm = s.pcm, header = new DataView(new ArrayBuffer(44))
  const text = (off, value) => new Uint8Array(header.buffer).set(encoder.encode(value), off)
  const u32 = (off, value) => header.setUint32(off, value, true)
  text(0,'RIFF'); u32(4,36+pcm.byteLength); text(8,'WAVEfmt '); u32(16,16)
  header.setUint16(20,1,true); header.setUint16(22,1,true)
  u32(24,rate); u32(28,rate*2); header.setUint16(32,2,true); header.setUint16(34,16,true)
  text(36,'data'); u32(40,pcm.byteLength)
  return new Blob([header, pcm],{type:'audio/wav'})
}
