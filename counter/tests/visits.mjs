import test from 'node:test'
import assert from 'node:assert/strict'
import {DatabaseSync} from 'node:sqlite'
import {readFileSync} from 'node:fs'
import worker from '../worker/index.js'

test('shared totals for distinct public IPs and all page loads, read-only refresh and hard limit',async()=>{
 const sql=new DatabaseSync(':memory:')
 sql.exec(readFileSync('drizzle/0000_visitors.sql','utf8'))
 sql.exec(readFileSync('drizzle/0001_page_views.sql','utf8'))
 const DB={prepare(text){
   const run=()=>({results:sql.prepare(text).all()})
   run.first=()=>sql.prepare(text).get()
   run.bind=k=>()=>({results:sql.prepare(text).all({'1':k})})
   return run
 },
 async batch(q){sql.exec('BEGIN');try{const result=q.map(run=>run());sql.exec('COMMIT');return result}catch(e){sql.exec('ROLLBACK');throw e}}}
 const env={DB,VISITOR_SECRET:crypto.randomUUID()}
 const origin='https://simonarrowhead.github.io'
 const visit=(ip,o=origin,method='POST',more={})=>worker.fetch(new Request('https://counter.example/visit',{method,headers:{Origin:o,...(ip?{'CF-Connecting-IP':ip}:{}),...more}}),env)
 const number=async(...args)=>(await visit(...args)).json()
 assert.equal((await visit(null,origin,'POST',{'X-Forwarded-For':'192.0.2.3'})).status,503)
 assert.equal((await visit('192.0.2.3','https://invalid.example')).status,403)
 const read=()=>number('192.0.2.3',origin,'GET')
 assert.equal((await visit('192.0.2.3',origin,'PUT')).status,405)
 assert.deepEqual(await read(),{value:0,visits:0,capped:false})
 assert.equal((await visit('2a06:98c0:3600::103')).status,503)
 const values=await Promise.all(Array.from({length:15},()=>number('192.0.2.4')))
 assert(values.every(r=>r.value===1&&r.number===1))
 assert.deepEqual(await read(),{value:1,visits:15,capped:false})
 assert.equal((await number('::ffff:c000:204')).value,1)
 assert.equal((await number('2001:0db8:0:0:0:0:0:1')).value,2)
 assert.equal((await number('2001:db8::1')).value,2)
 assert.equal((await number('192.0.2.4')).value,2)
 assert.equal((await number('192.0.2.5')).value,3)
 assert.deepEqual(await read(),{value:3,visits:20,capped:false})
 assert.deepEqual(await number('192.0.2.4'),{value:3,number:1,visits:21,capped:false})
 assert.deepEqual(await number('2001:db8::1'),{value:3,number:2,visits:22,capped:false})
 const rows=sql.prepare('SELECT * FROM visitors').all()
 assert.equal(rows.length,3)
 assert(rows.every(r=>r.visitor_key.length===44&&!r.visitor_key.includes('.')&&!r.visitor_key.includes(':')))
 sql.exec("WITH RECURSIVE seq(n) AS (SELECT 4 UNION ALL SELECT n+1 FROM seq WHERE n<9998) INSERT INTO visitors SELECT n,'test-'||n FROM seq")
 // Simulate upgrading a database with 9998 previously assigned visitor numbers.
 sql.exec('DROP TABLE page_views')
 sql.exec(readFileSync('drizzle/0001_page_views.sql','utf8'))
 assert.deepEqual(await read(),{value:9998,visits:9998,capped:false})
 assert.deepEqual(await number('192.0.2.6'),{value:9999,number:9999,visits:9999,capped:true})
 assert.deepEqual(await number('192.0.2.7'),{value:9999,number:null,visits:10000,capped:true})
 assert.deepEqual(await number('192.0.2.4'),{value:9999,number:1,visits:10001,capped:true})
 assert.deepEqual(await read(),{value:9999,visits:10001,capped:true})
 assert.deepEqual(await read(),{value:9999,visits:10001,capped:true})
 assert.equal(sql.prepare('SELECT COUNT(*) AS n FROM visitors').get().n,9999)
 sql.close()
})
