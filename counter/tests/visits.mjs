import test from 'node:test'
import assert from 'node:assert/strict'
import {DatabaseSync} from 'node:sqlite'
import {readFileSync} from 'node:fs'
import worker from '../worker/index.js'

test('one stable ordinal per address, no untrusted address or clear IP, hard limit',async()=>{
 const sql=new DatabaseSync(':memory:')
 sql.exec(readFileSync('drizzle/0000_visitors.sql','utf8'))
 const DB={prepare(text){return {bind(k){return ()=>({results:sql.prepare(text).all({'1':k})})}}},
 async batch(q){sql.exec('BEGIN');try{return q.map(run=>run())}finally{sql.exec('COMMIT')}}}
 const env={DB,VISITOR_SECRET:crypto.randomUUID()}
 const origin='https://simonarrowhead.github.io'
 const visit=(ip,o=origin,method='POST',more={})=>worker.fetch(new Request('https://counter.example/visit',{method,headers:{Origin:o,...(ip?{'CF-Connecting-IP':ip}:{}),...more}}),env)
 const number=async(...args)=>(await visit(...args)).json()
 assert.equal((await visit(null,origin,'POST',{'X-Forwarded-For':'192.0.2.3'})).status,503)
 assert.equal((await visit('192.0.2.3','https://invalid.example')).status,403)
 assert.equal((await visit('192.0.2.3',origin,'GET')).status,405)
 assert.equal((await visit('2a06:98c0:3600::103')).status,503)
 const values=await Promise.all(Array.from({length:15},()=>number('192.0.2.4')))
 assert(values.every(r=>r.value===1))
 assert.equal((await number('::ffff:c000:204')).value,1)
 assert.equal((await number('2001:0db8:0:0:0:0:0:1')).value,2)
 assert.equal((await number('2001:db8::1')).value,2)
 assert.equal((await number('192.0.2.4')).value,1)
 assert.equal((await number('192.0.2.5')).value,3)
 const rows=sql.prepare('SELECT * FROM visitors').all()
 assert.equal(rows.length,3)
 assert(rows.every(r=>r.visitor_key.length===44&&!r.visitor_key.includes('.')&&!r.visitor_key.includes(':')))
 sql.exec("INSERT INTO visitors VALUES(9998,'filler')")
 assert.deepEqual(await number('192.0.2.6'),{value:9999,capped:false})
 assert.deepEqual(await number('192.0.2.7'),{value:9999,capped:true})
 assert.deepEqual(await number('192.0.2.4'),{value:1,capped:false})
 sql.close()
})
