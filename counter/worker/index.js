// Public API for the VolcaDesk wallpaper. Use only the address set by the edge.
// No request body, user-supplied forwarding headers, cookies, or raw visitor logs.
const app='https://simonarrowhead.github.io'
const headers={
  'Access-Control-Allow-Origin':app,
  'Access-Control-Allow-Methods':'POST',
  'Cache-Control':'private, no-store',
  'X-Content-Type-Options':'nosniff',
  'X-Robots-Tag':'noindex',
  'Vary':'Origin'
}
function canonical(ip){
  if(!ip||ip.length>45||!/^[a-f0-9:.]+$/i.test(ip))return null
  if(!ip.includes(':'))return /^(?:\d{1,3}\.){3}\d{1,3}$/.test(ip)&&ip.split('.').every(n=>+n<256)?ip.split('.').map(Number).join('.'):null
  try{
    const v6=new URL('https://['+ip+']/').hostname.slice(1,-1)
    if(v6==='2a06:98c0:3600::103'||v6==='::')return null
    if(!v6.startsWith('::ffff:'))return v6
    const [a,b]=v6.slice(7).split(':').map(n=>parseInt(n,16))
    return [a>>8,a&255,b>>8,b&255].join('.')
  }catch{return null}
}
async function visitorKey(secret,ip){
  const text=new TextEncoder()
  const key=await crypto.subtle.importKey('raw',text.encode(secret),{name:'HMAC',hash:'SHA-256'},false,['sign'])
  const tag=await crypto.subtle.sign('HMAC',key,text.encode('volcadesk-visitors-v1/'+ip))
  return btoa(String.fromCharCode(...new Uint8Array(tag)))
}
const empty=status=>new Response(null,{status,headers})
export default {
  async fetch(request,env){
    const url=new URL(request.url)
    if(url.pathname==='/'&&request.method==='GET'){
      return new Response('VolcaDesk Web · Visitor counter\n\nhttps://simonarrowhead.github.io/VolcaDesk/\n\nThe counter stores a keyed digest of the connection address and its assigned number. The database holds no raw addresses, names or audio files. Hide the counter in View to skip future requests.\n',{headers})
    }
    if(url.pathname!=='/visit'||url.search)return empty(404)
    if(request.headers.get('Origin')!==app)return empty(403)
    if(request.method==='OPTIONS')return empty(204)
    if(request.method!=='POST')return empty(405)
    if(Number(request.headers.get('Content-Length')||0)!==0)return empty(400)
    const address=canonical(request.headers.get('CF-Connecting-IP'))
    if(!address||!env.VISITOR_SECRET||!env.DB)return empty(503)
    try{
      const k=await visitorKey(env.VISITOR_SECRET,address)
      // One D1 transaction. Without AUTOINCREMENT, duplicates consume no numbers.
      const [,read]=await env.DB.batch([
        env.DB.prepare('INSERT OR IGNORE INTO visitors(visitor_key) SELECT ?1 WHERE (SELECT COALESCE(MAX(number),0) FROM visitors)<9999').bind(k),
        env.DB.prepare('SELECT number FROM visitors WHERE visitor_key=?1').bind(k)
      ])
      const value=read.results[0]?.number
      return Response.json({value:value??9999,capped:value===undefined},{headers})
    }catch{return empty(503)}
  }
}
