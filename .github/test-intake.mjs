import {crc32,deflateSync,inflateSync} from 'node:zlib'
import {eligible,validateICO,inspectICO,formatPrecheck,precheckPR,processPR} from './approve.mjs'
import assert from 'node:assert/strict'
import fs from 'node:fs'
const pr={state:'open',base:{ref:'main'},head:{ref:'icon/'+'a'.repeat(32),sha:'abc'},user:{login:'author'},commits:1,changed_files:1}
const review={state:'APPROVED',commit_id:'abc',user:{login:'maintainer'}}
const files=[{filename:'Icons/New.ico',status:'added'}]
const role=new Map([['maintainer','write']])
assert(eligible(pr,files,[review],role))
assert(!eligible(pr,files,[],role))
assert(!eligible(pr,files,[review],new Map()))
assert(!eligible(pr,files,[{...review,commit_id:'old'}],role))
assert(!eligible(pr,files,[review,{...review,state:'DISMISSED'}],role))
assert(!eligible(pr,[{...files[0],status:'modified'}],[review],role))
assert(!eligible(pr,[{...files[0],filename:'Icons/../evil.ico'}],[review],role))
assert(!eligible({...pr,user:review.user},files,[review],role))
const b=fs.readFileSync('Icons/微信.ico')
validateICO(b)
const damaged=Buffer.from(b); damaged[256]^=1
assert.throws(()=>validateICO(damaged))

// Replace the first layer's IDAT and repair the directory so only the filter is invalid.
function withFilter(filter){
  let start=b.readUInt32LE(18)+8
  while(b.toString('ascii',start+4,start+8)!=='IDAT')start+=12+b.readUInt32BE(start)
  const end=start+12+b.readUInt32BE(start)
  const pixels=inflateSync(b.subarray(start+8,end-4))
  assert.equal(pixels.length,16*65)
  pixels[15*65]=filter
  const data=deflateSync(pixels)
  const chunk=Buffer.alloc(data.length+12)
  chunk.writeUInt32BE(data.length)
  chunk.write('IDAT',4)
  data.copy(chunk,8)
  chunk.writeUInt32BE(crc32(chunk.subarray(4,-4)),chunk.length-4)
  const out=Buffer.concat([b.subarray(0,start),chunk,b.subarray(end)])
  const delta=out.length-b.length
  out.writeUInt32LE(b.readUInt32LE(14)+delta,14)
  for(let k=34;k<166;k+=16)out.writeUInt32LE(b.readUInt32LE(k)+delta,k)
  return out
}
for(let filter=0;filter<=4;filter++)validateICO(withFilter(filter))
assert.throws(()=>validateICO(withFilter(5)),/PNG filter/)

let main={truncated:false,tree:[]}
const merged=[]
async function mock(path,body){
  if(path==='git/trees/main?recursive=1')return main
  if(path==='collaborators/maintainer/permission')return {permission:'write'}
  if(path==='git/blobs/blob')return {content:b.toString('base64')}
  const number=Number(path.match(/[0-9]+/)[0])
  const filename=number===1?'Icons/New.ico':'Icons/NEW.ico'
  const sha='head'+number
  if(path==='pulls/'+number)return {...pr,head:{...pr.head,sha}}
  if(path==='pulls/'+number+'/reviews?per_page=100')return [{...review,commit_id:sha}]
  if(path==='pulls/'+number+'/files')return [{filename,status:'added',sha:'blob'}]
  if(path==='git/trees/'+sha+'?recursive=1')
    return {truncated:false,tree:[{path:filename,mode:'100644',sha:'blob',size:b.length}]}
  if(path==='pulls/'+number+'/merge'){
    assert.equal(body.sha,sha)
    merged.push(number)
    main={truncated:false,tree:[{path:filename}]}
    return {merged:true}
  }
  assert.fail(path)
}
await processPR(1,mock)
await assert.rejects(processPR(2,mock),/duplicate on main/)
await assert.rejects(processPR(1,mock),/duplicate on main/)
for(main of [{truncated:true,tree:[]},{tree:[]},{truncated:false}])
  await assert.rejects(processPR(2,mock),/incomplete tree/)
assert.deepEqual(merged,[1])
const report=inspectICO(b)
assert(report.boundsPct>=80&&report.boundsPct<=96,'boundsPct')
assert(report.edgeRatio<=0.2,'edgeRatio')
const md=formatPrecheck('Icons/微信.ico','abc123',b)
assert(md.includes('<!-- fluent-icon-precheck:abc123 -->')&&md.includes('ICO 结构'))
const posted=[]
const bot={login:'github-actions[bot]',type:'Bot',id:41898282}
const current=formatPrecheck('Icons/New.ico','sha9',b)
const spoofed=[
  {user:{login:'attacker',type:'User'},body:current},
  {user:{...bot,id:1},body:current},
  {user:{...bot,type:'User'},body:current},
  {user:{...bot,login:'other[bot]'},body:current},
  {user:null,body:current},
  {user:bot,body:md},
  {user:bot,body:'Quoted report\n'+current}
]
async function mockPrecheck(path,body,method){
  if(path==='pulls/9')return {...pr,head:{...pr.head,sha:'sha9'}}
  if(path==='pulls/9/files')return [{filename:'Icons/New.ico',status:'added',sha:'blob'}]
  if(path==='issues/9/comments?per_page=100&page=1')return spoofed.concat(posted)
  if(path==='git/trees/sha9?recursive=1')return {truncated:false,tree:[{path:'Icons/New.ico',mode:'100644',sha:'blob',size:b.length}]}
  if(path==='git/blobs/blob')return {content:b.toString('base64')}
  if(path==='issues/9/comments'&&method==='POST'){posted.push({user:bot,body:body.body});return {id:1}}
  assert.fail(path)
}
assert.equal(await precheckPR(9,mockPrecheck),true)
assert.equal(await precheckPR(9,mockPrecheck),false)
assert.deepEqual(posted,[{user:bot,body:current}])

// Verify pagination when the bot's precheck comment is on page 2 (comment #101+)
const filler=Array.from({length:100},(_,i)=>({user:{login:'user'+i,type:'User'},body:'hi'}))
let page2Posts=0
async function mockPaginated(path,body,method){
  if(path==='pulls/10')return {...pr,head:{...pr.head,sha:'sha10'}}
  if(path==='pulls/10/files')return [{filename:'Icons/New.ico',status:'added',sha:'blob'}]
  if(path==='issues/10/comments?per_page=100&page=1')return filler
  if(path==='issues/10/comments?per_page=100&page=2')return [{user:bot,body:'<!-- fluent-icon-precheck:sha10 -->'}]
  if(path==='issues/10/comments'&&method==='POST'){page2Posts++;return {id:2}}
  assert.fail(path)
}
assert.equal(await precheckPR(10,mockPaginated),false)
assert.equal(page2Posts,0)
console.log('Icon intake tests passed')
