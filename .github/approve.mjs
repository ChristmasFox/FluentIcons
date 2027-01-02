import {inflateSync} from 'node:zlib'
import {pathToFileURL} from 'node:url'

const sizes=[16,20,24,32,40,48,64,96,128,256]
function check(ok,reason){if(!ok)throw Error(reason)}
export function validateICO(b){
  check(b.length>=166 && b.length<=1048576 && b.readUInt32LE(0)===65536 && b.readUInt16LE(4)===10,'ICO header')
  let offset=166
  for(const [i,n] of sizes.entries()){
    const k=6+i*16,end=offset+b.readUInt32LE(k+8)
    check(b[k]===n%256 && b[k+1]===n%256 && b.readUInt16LE(k+6)===32 && b.readUInt32LE(k+12)===offset && end<=b.length,'ICO layer')
    check(b.subarray(offset,offset+8).toString('hex')==='89504e470d0a1a0a','PNG')
    let p=offset+8,parts=[],done=false
    while(p<end){
      const len=b.readUInt32BE(p),type=b.toString('latin1',p+4,p+8),q=p+8+len
      check(q+4<=end && !done,'chunk bounds')
      let crc=-1
      for(let j=p+4;j<q;j++){
        crc^=b[j]
        for(let bit=0;bit<8;bit++)crc=crc&1?(crc>>>1)^0xedb88320:crc>>>1
      }
      check(((~crc)>>>0)===b.readUInt32BE(q),'CRC')
      if(p===offset+8)check(type==='IHDR'&&len===13&&b.readUInt32BE(p+8)===n&&b.readUInt32BE(p+12)===n&&b.subarray(p+16,q).toString('hex')==='0806000000','RGBA size')
      else if(type==='IDAT')parts.push(b.subarray(p+8,q))
      else if(type==='IEND')done=len===0
      else check(['sRGB','gAMA','pHYs','cHRM'].includes(type),'unexpected metadata')
      p=q+4
    }
    const stride=4*n+1,expected=n*stride
    check(done,'missing IEND')
    const pixels=inflateSync(Buffer.concat(parts),{maxOutputLength:expected})
    check(pixels.length===expected,'pixel data')
    for(let row=0;row<n;row++)check(pixels[row*stride]<=4,'PNG filter')
    offset=end
  }
  check(offset===b.length,'trailing bytes')
}

function decodeLayerRGBA(b,index){
  const n=sizes[index],k=6+index*16,offset=b.readUInt32LE(k+12),end=offset+b.readUInt32LE(k+8)
  let p=offset+8,parts=[]
  while(p<end){
    const len=b.readUInt32BE(p),type=b.toString('latin1',p+4,p+8),q=p+8+len
    if(type==='IDAT')parts.push(b.subarray(p+8,q))
    p=q+4
  }
  const stride=4*n+1,raw=inflateSync(Buffer.concat(parts),{maxOutputLength:n*stride})
  const rgba=Buffer.alloc(n*n*4)
  const paeth=(a,b,c)=>{const pr=a+b-c,pa=Math.abs(pr-a),pb=Math.abs(pr-b),pc=Math.abs(pr-c);return pa<=pb&&pa<=pc?a:pb<=pc?b:c}
  for(let y=0;y<n;y++){
    const f=raw[y*stride],rowOff=y*n*4,prevOff=(y-1)*n*4
    for(let i=0;i<n*4;i++){
      const x=raw[y*stride+1+i]
      const a=i>=4?rgba[rowOff+i-4]:0
      const up=y>0?rgba[prevOff+i]:0
      const ul=(y>0&&i>=4)?rgba[prevOff+i-4]:0
      rgba[rowOff+i]=(f===0?x:f===1?x+a:f===2?x+up:f===3?x+((a+up)>>1):x+paeth(a,up,ul))&255
    }
  }
  return {n,rgba}
}

function relLum(r,g,b){
  const lin=c=>{const s=c/255;return s<=0.03928?s/12.92:Math.pow((s+0.055)/1.055,2.4)}
  return 0.2126*lin(r)+0.7152*lin(g)+0.0722*lin(b)
}
function contrast(l1,l2){return (Math.max(l1,l2)+0.05)/(Math.min(l1,l2)+0.05)}

export function inspectICO(b){
  validateICO(b)
  const {n,rgba}=decodeLayerRGBA(b,9)
  const lDark=relLum(32,32,32),lLight=relLum(246,247,249)
  let area=0,edges=0,vivid=0,darkOk=0,lightOk=0
  let left=n,right=-1,top=n,bottom=-1
  for(let y=0;y<n;y++)for(let x=0;x<n;x++){
    const o=(y*n+x)*4,a=rgba[o+3]
    if(a<128)continue
    const r=rgba[o],g=rgba[o+1],bl=rgba[o+2]
    area++
    if(x===0||y===0||x===n-1||y===n-1)edges++
    if(Math.max(r,g,bl)>245&&Math.min(r,g,bl)<10)vivid++
    const l=relLum(r,g,bl)
    if(contrast(l,lDark)>=3)darkOk++
    if(contrast(l,lLight)>=3)lightOk++
    if(x<left)left=x; if(x>right)right=x
    if(y<top)top=y; if(y>bottom)bottom=y
  }
  const span=right>=left?Math.max(right-left+1,bottom-top+1):0
  return {
    sizeKB:+(b.length/1024).toFixed(1),
    coverage:+(area/(n*n)*100).toFixed(1),
    boundsPct:+(span/n*100).toFixed(1),
    edgeRatio:+(edges/n).toFixed(2),
    vividPct:area?+(vivid/area*100).toFixed(1):0,
    darkContrastPct:area?+(darkOk/area*100).toFixed(1):0,
    lightContrastPct:area?+(lightOk/area*100).toFixed(1):0
  }
}

export function formatPrecheck(filename,sha,b){
  const m=inspectICO(b)
  const okMargin=m.edgeRatio<=0.2
  const okSpan=m.boundsPct>=80&&m.boundsPct<=96
  const okVivid=m.vividPct<=80
  const okDark=m.darkContrastPct>=50
  const okLight=m.lightContrastPct>=50
  return [
    `<!-- fluent-icon-precheck:${sha} -->`,
    `### 图标自动预检 · \`${filename}\``,
    '',
    '| 检查项 | 结果 | 数值 |',
    '|---|---|---|',
    `| ICO 结构（10 档 RGBA PNG / CRC32） | ✅ 通过 | ${m.sizeKB} KiB |`,
    `| 主体占比（目标 ≈ 91.4%） | ${okSpan?'✅ 通过':'⚠️ 建议复核'} | ${m.boundsPct}%（覆盖率 ${m.coverage}%） |`,
    `| 透明留白（防通用方底/裁切） | ${okMargin?'✅ 通过':'⚠️ 边缘触边'} | 触边比 ${m.edgeRatio} |`,
    `| 柔和版饱和度检查 | ${okVivid?'✅ 通过':'⚠️ 偏艳'} | 高饱和像素 ${m.vividPct}% |`,
    `| 深色底可读性（≥3:1） | ${okDark?'✅ 通过':'⚠️ 偏暗'} | ${m.darkContrastPct}% |`,
    `| 浅色底可读性（≥3:1） | ${okLight?'✅ 通过':'⚠️ 偏淡'} | ${m.lightContrastPct}% |`,
    '',
    '> 维护者确认视觉风格、品牌原形与授权无误后点击 **Approve**，工作流将在下一轮巡检自动 Squash 合并。'
  ].join('\n')
}

export function isValidIconPR(pr,files){
  if(pr.state!=='open'||pr.draft||pr.base.ref!=='main'||!/^icon\/[a-f0-9]{32}$/.test(pr.head.ref)
      ||pr.commits!==1||pr.changed_files!==1||files.length!==1)return false
  const file=files[0]
  return file.status==='added'&&/^Icons\/[^.\s<>:"/\\|?*\p{Cc}\p{Cf}][^<>:"/\\|?*\p{Cc}\p{Cf}]{0,79}\.ico$/u.test(file.filename)
      &&!/^Icons\/(con|prn|aux|nul|com[0-9¹²³]|lpt[0-9¹²³])\./i.test(file.filename)
}

export function eligible(pr,files,reviews,role){
  if(!isValidIconPR(pr,files))return false
  const last=new Map()
  for(const review of reviews){
    if(['APPROVED','CHANGES_REQUESTED','DISMISSED'].includes(review.state))last.set(review.user.login,review)
  }
  return ![...last.values()].some(r=>r.state==='CHANGES_REQUESTED') &&
    [...last.values()].some(r=>r.state==='APPROVED'&&r.commit_id===pr.head.sha&&r.user.login!==pr.user.login&&
      ['admin','write','maintain'].includes(role.get(r.user.login)))
}

async function api(path,body,method){
  const res=await fetch('https://api.github.com/repos/'+process.env.GITHUB_REPOSITORY+'/'+path,{
    method:method||(body?'PUT':'GET'),redirect:'error',headers:{Authorization:'Bearer '+process.env.GITHUB_TOKEN,'Content-Type':'application/json'},
    body:body?JSON.stringify(body):undefined})
  check(res.ok,'GitHub HTTP '+res.status)
  return res.json()
}
function matchingEntries(tree,filename){
  check(tree.truncated===false&&Array.isArray(tree.tree),'incomplete tree')
  return tree.tree.filter(e=>e.path.toLowerCase()===filename.toLowerCase())
}

const BOT_LOGIN='github-actions[bot]',BOT_ID=41898282
async function hasBotPrecheck(number,marker,request){
  for(let page=1;;page++){
    const comments=await request('issues/'+number+'/comments?per_page=100&page='+page)
    check(Array.isArray(comments),'invalid comments')
    if(comments.some(c=>c?.user?.id===BOT_ID&&c.user.login===BOT_LOGIN&&c.user.type==='Bot'&&
      typeof c.body==='string'&&c.body.split(/\r?\n/,1)[0]===marker))return true
    if(comments.length<100)return false
  }
}

export async function precheckPR(number,request=api){
  const url='pulls/'+number,pr=await request(url)
  if(pr.draft||pr.commits!==1||pr.changed_files!==1)return false
  const files=await request(url+'/files')
  if(!isValidIconPR(pr,files))return false
  const marker=`<!-- fluent-icon-precheck:${pr.head.sha} -->`
  if(await hasBotPrecheck(number,marker,request))return false
  const file=files[0],tree=await request('git/trees/'+pr.head.sha+'?recursive=1')
  const entries=matchingEntries(tree,file.filename)
  check(entries.length===1&&entries[0].mode==='100644'&&entries[0].sha===file.sha&&entries[0].size<=1048576,'duplicate or invalid file')
  const blob=await request('git/blobs/'+file.sha)
  const body=formatPrecheck(file.filename,pr.head.sha,Buffer.from(blob.content,'base64'))
  await request('issues/'+number+'/comments',{body},'POST')
  return true
}

export async function processPR(number,request=api){
  const url='pulls/'+number,pr=await request(url)
  if(pr.draft||pr.commits!==1||pr.changed_files!==1)return
  const reviews=await request(url+'/reviews?per_page=100'),role=new Map()
  if(!reviews.length||reviews.length>=100)return
  for(const r of reviews)if(r.state==='APPROVED'&&r.commit_id===pr.head.sha)
    role.set(r.user.login,(await request('collaborators/'+encodeURIComponent(r.user.login)+'/permission')).permission)
  const files=await request(url+'/files')
  if(!eligible(pr,files,reviews,role))return
  const file=files[0],tree=await request('git/trees/'+pr.head.sha+'?recursive=1')
  const entries=matchingEntries(tree,file.filename)
  check(entries.length===1&&entries[0].mode==='100644'&&entries[0].sha===file.sha&&entries[0].size<=1048576,'duplicate or invalid file')
  const blob=await request('git/blobs/'+file.sha)
  validateICO(Buffer.from(blob.content,'base64'))
  const current=await request(url+'/reviews?per_page=100')
  check(current.length<100&&eligible(pr,files,current,role),'review changed')
  // A previous merge in this run may have added a case variant absent from the PR.
  const main=await request('git/trees/main?recursive=1')
  check(matchingEntries(main,file.filename).length===0,'duplicate on main')
  const result=await request(url+'/merge',{sha:pr.head.sha,merge_method:'squash',commit_title:'Add reviewed icon (#'+number+')',commit_message:''})
  check(result.merged,'not merged')
  console.log('Merged #'+number)
}
if(import.meta.url===pathToFileURL(process.argv[1]).href){
  const prs=await api('pulls?state=open&base=main&per_page=100')
  for(const pr of prs)if(pr.head.ref.startsWith('icon/')){
    try{await precheckPR(pr.number)}catch(e){console.error('Precheck skipped #'+pr.number+': '+e.message)}
    try{await processPR(pr.number)}catch(e){console.error('Skipped #'+pr.number+': '+e.message);process.exitCode=1}
  }
}
