import {createWriteStream} from 'node:fs'
import {stat,mkdir,writeFile,readFile} from 'node:fs/promises'
import {join} from 'node:path'
import {pipeline} from 'node:stream/promises'

const agent = 'Mozilla/5.0 (iPhone; CPU iPhone OS 17_5 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.5 Mobile/15E148 Safari/604.1'
const xhs = /^(?:www\.|m\.)?xiaohongshu\.com$/
const bili = /^(?:(?:www|m)\.)?bilibili\.com$/
export class Problem extends Error {}
function https(u) {
  if(!['http:','https:'].includes(u.protocol)||u.port||u.username||u.password) throw new Problem('不支持该地址。')
  u.protocol='https:'
  return u
}
async function request(url,allow,media=false) {
  for(let i=0;i<5;i++) {
    const u=https(new URL(url))
    if(!allow.test(u.hostname)) throw new Problem('跳转地址不属于目标平台，已停止。')
    if(/^\/(?:404|login|captcha|verify|auth)(\/|$)/i.test(u.pathname)) throw new Problem('公开分享已失效或需要登录。请从 App 重新复制公开视频分享链接。')
    const r=await fetch(u,{headers:{'user-agent':agent},redirect:'manual', signal:AbortSignal.timeout(media?1800000:20000)})
    if(r.status===200) return r
    await r.body?.cancel()
    if(r.status>=300 && r.status<400 && r.headers.has('location')) url=new URL(r.headers.get('location'),u)
    else throw new Problem('公开链接返回 HTTP '+r.status+'，请检查作品是否仍可访问。')
  }
  throw new Problem('分享页跳转过多。')
}
export async function expand(u,kind) {
  const short=kind==='dy'?/^v\.douyin\.com$/:kind==='xhs'?/^(?:www\.)?xhslink\.com$/:/^(?:www\.)?b23\.tv$/
  const target=kind==='dy'?/^(?:www\.|m\.)?(?:ies)?douyin\.com$/:kind==='xhs'?xhs:bili
  for(let i=0;i<4;i++) {
    https(u)
    if(target.test(u.hostname)) return u
    if(!short.test(u.hostname)) break
    const r=await fetch(u,{headers:{'user-agent':agent},redirect:'manual',signal:AbortSignal.timeout(18000)})
    await r.body?.cancel()
    if(r.status<300||r.status>=400||!r.headers.has('location')) break
    u=new URL(r.headers.get('location'),u)
  }
  throw new Problem('短链接没有指向该平台的单条作品，请重新分享。')
}
export async function note(u,id) {
  const page=await request(u,xhs)
  let html=''
  for await(const chunk of page.body.pipeThrough(new TextDecoderStream())) {
    html+=chunk
    if(html.length>5e6) throw new Problem('页面超出预期大小。')
  }
  const state=html.match(/window\.__INITIAL_STATE__\s*=\s*(\{[\s\S]*?\})\s*;?\s*<\/script>/)?.[1]
  let data
  try { data=JSON.parse(state.replace(/"(?:\\.|[^"\\])*"|undefined/g,s=>s==='undefined'?'null':s)) } catch {}
  const item=data?.noteData?.data?.noteData ?? data?.note?.noteDetailMap?.[id]?.note
  if(!item || item.noteId!==id) throw new Problem('公开分享页没有返回目标笔记，请用刚复制的 xhslink.com 短链重试。')
  if(item.type!=='video') {
    if(!Array.isArray(item.imageList)||!item.imageList.length) throw new Problem('未读取到可用的视频或图片。')
    return {title:item.title||item.desc?.slice(0,42)||'小红书图文',images:item.imageList.map(img=>
      img.infoList?.find(v=>v.imageScene==='H5_DTL')?.url||img.url||img.urlDefault)}
  }
  const streams=Object.values(item.video?.media?.stream??{}).flat().filter(x=>x?.masterUrl)
  const area=x=>Number(x.width)*Number(x.height)||0
  streams.sort((a,b)=>area(b)-area(a)||Number(b.videoCodec==='h264')-Number(a.videoCodec==='h264')||b.size-a.size)
  if(!streams.length) throw new Problem('这条笔记没有提供公开的视频流。')
  return {title:item.title||item.desc?.slice(0,42)||'小红书视频',stream:streams[0]}
}
export async function douyinAlbum(id) {
  const r=await request('https://www.iesdouyin.com/share/note/'+id+'/',/^(?:www\.|m\.)?(?:ies)?douyin\.com$/)
  let html=''
  for await(const chunk of r.body.pipeThrough(new TextDecoderStream())) {
    html+=chunk
    if(html.length>5e6) throw new Problem('页面超出预期大小。')
  }
  const raw=html.match(/_ROUTER_DATA\s*=\s*(\{[\s\S]*?\})\s*;?\s*<\/script>/)?.[1]
  let pages
  try {pages=JSON.parse(raw).loaderData} catch {}
  const post=Object.values(pages??{}).flatMap(p=>p?.videoInfoRes?.item_list??[]).find(p=>String(p.aweme_id)===id)
  if(!Array.isArray(post?.images)||!post.images.length) throw new Problem('抖音图文链接未返回公开图片列表，请重新分享。')
  return {title:post.desc||'抖音图文',images:post.images.map(i=>i.url_list?.[0]||i.display_image?.url_list?.[0])}
}
function imageType(b) {
  const tag=b.subarray(0,12).toString('latin1')
  if(tag.startsWith('\xff\xd8\xff')&&b.at(-2)===255&&b.at(-1)===217) return 'jpg'
  if(tag.startsWith('\x89PNG\r\n\x1a\n')&&b.subarray(-8,-4).toString()==='IEND') return 'png'
  if(tag.startsWith('RIFF')&&tag.endsWith('WEBP')&&b.readUInt32LE(4)+8===b.length) return 'webp'
  if(/^GIF8[79]a/.test(tag)&&b.at(-1)===59) return 'gif'
  if(['ftypavif','ftypavis'].includes(tag.slice(4))) return 'avif'
  throw new Problem('图片格式不支持或内容不完整。')
}
export async function albumResult(t,album,folder,approval) {
  const count=album.images.length
  const expected=[t.kind,t.id,count].join(':')
  if(approval!==expected) return {status:'needs_confirmation',title:album.title,count,folder,confirmation:expected,
    message:'这是图文作品，共 '+count+' 张图片，是否按原顺序下载？'}
  const allow=t.kind==='xhs'?/^(?:[\w-]+\.)+xhscdn\.com$/:/^(?:[\w-]+\.)+(?:douyinpic|byteimg|douyinvod)\.com$/
  const paths=[],skipped=[],failed=[]
  for(const [index,url] of album.images.entries()) {
    const number=index+1
    try {
      if(!url) throw new Problem('分享页未提供图片地址。')
      const response=await request(url,allow,true)
      const chunks=[]
      let size=0
      for await(const chunk of response.body) {
        if((size+=chunk.length)>64*1024*1024) throw new Problem('图片超过单张大小限制。')
        chunks.push(chunk)
      }
      const bytes=Buffer.concat(chunks)
      const path=join(folder,String(number).padStart(Math.max(2,String(count).length),'0')+'.'+imageType(bytes))
      await mkdir(folder,{recursive:true})
      try { await writeFile(path,bytes,{flag:'wx'}) }
      catch(e) {
        if(e.code!=='EEXIST'||(await stat(path)).size!==size||!(await readFile(path)).equals(bytes)) throw e
        skipped.push(number)
      }
      paths.push(path)
    } catch(e) {
      failed.push({number,message:e instanceof Problem?e.message:e.code==='EEXIST'?'同名图片已存在且内容不同，未覆盖。':'读取或保存失败。'})
    }
  }
  return {status:failed.length?'images_incomplete':'images_saved',count,folder,paths,skipped,failed}
}
export async function saveNote(stream,dest) {
  const r=await request(stream.masterUrl,/^(?:[a-z0-9-]+\.)+xhscdn\.com$/,true)
  if(/text\/|json/i.test(r.headers.get('content-type')||'')) {
    await r.body.cancel()
    throw new Problem('返回内容不是视频。')
  }
  await pipeline(r.body,createWriteStream(dest,{flags:'wx'}))
  const {size}=await stat(dest)
  for (const n of [Number(r.headers.get('content-length')),Number(stream.size)])
    if(n>0 && size!==n) throw new Problem('小红书视频大小与来源不一致，已停止。')
}
