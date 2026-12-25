import {spawn} from 'node:child_process'
import {transcribe} from './speech.mjs'
import {existsSync,constants} from 'node:fs'
import {realpath,mkdir,stat,readdir,mkdtemp,link,copyFile,unlink,rmdir,open} from 'node:fs/promises'
import {resolve,join,basename,dirname} from 'node:path'
import {fileURLToPath} from 'node:url'
import {expand,note,saveNote,Problem,douyinAlbum,albumResult} from './share.mjs'

const here=dirname(fileURLToPath(import.meta.url)), runtime=join(here,'..','.runtime')
const emit=row=>console.log(JSON.stringify(row))
let progress=()=>{}
const folders={dy:'01. 抖音',yt:'02. YouTube',xhs:'03. 小红书',bili:'04. Bilibili'}
const ff=join(runtime,'ffmpeg','ffmpeg.exe')
const yt=join(runtime,'ytdlp','yt-dlp.exe')
const clean=s=>String(s||'视频').replace(/[<>:"/\\|?*\p{C}]/gu,' ').replace(/\s+/g,' ').trim().slice(0,48).replace(/[\ud800-\udbff. ]+$/g,'')||'视频'
function check(ok,msg) {if(!ok) throw new Problem(msg)}
function child(exe,args,cwd,env={}) {
  return new Promise((done,fail)=>{
    const proc=spawn(exe,args,{cwd,windowsHide:true,shell:false,stdio:['ignore','pipe','pipe'],
      env:{...process.env,PYTHONUTF8:'1',PYTHONDONTWRITEBYTECODE:'1',...env}})
    let out='',err=''
    proc.stdout.setEncoding('utf8').on('data',s=>out=(out+s).slice(-65536))
    proc.stderr.setEncoding('utf8').on('data',s=>err=(err+s).slice(-65536))
    proc.on('error',()=>fail(new Problem('无法启动 '+basename(exe)+'，请检查本机依赖。')))
    proc.on('close',code=>done({code,out,err}))
  })
}
export function split(text) {
  return (text.match(/https?:\/\/[a-z0-9_.~:/?#@!$&'()*+,;=%-]+/gi)||[]).map(s=>s.replace(/[.,;!')]+$/,''))
}
export async function identify(raw) {
  const u=new URL(raw)
  check(!u.port&&!u.username&&!u.password&&/^https?:$/.test(u.protocol),'链接包含异常地址。')
  const h=u.hostname,p=u.pathname
  if(/^(?:www\.|m\.|v\.)?(?:ies)?douyin\.com$/.test(h)) {
    const album=p.match(/^\/(?:share\/)?(?:note|slides)\/(\d{15,22})\/?$/)?.[1]
    if(album) return {kind:'dy',id:album,album:true}
    const id=p.match(/^\/(?:share\/)?video\/(\d{15,22})\/?$/)?.[1]||u.searchParams.get('modal_id')
    if(id&&/^\d{15,22}$/.test(id)) return {kind:'dy',id,url:'https://www.douyin.com/video/'+id}
    check(h==='v.douyin.com'&&/^\/[\w-]{3,80}\/?$/.test(p),'请提供抖音单条视频链接。')
    const full=await expand(new URL('https://v.douyin.com'+p),'dy')
    const albumId=full.pathname.match(/^\/(?:share\/)?(?:note|slides)\/(\d{15,22})\/?$/)?.[1]
    if(albumId) return {kind:'dy',id:albumId,album:true}
    const resolved=full.pathname.match(/^\/(?:share\/)?video\/(\d{15,22})\/?$/)?.[1]
    check(resolved,'抖音短链接已失效或没有指向单条视频。')
    return {kind:'dy',id:resolved,url:'https://www.douyin.com/video/'+resolved}
  }
  if(/^(?:(?:www|m|music)\.)?youtube\.com$/.test(h)||/^(?:www\.)?youtu\.be$/.test(h)) {
    const id=h.endsWith('youtu.be')?p.slice(1).replace(/\/$/,''):p==='/watch'?u.searchParams.get('v'):p.match(/^\/(?:shorts|embed|live)\/([\w-]+)\/?$/)?.[1]
    check(id&&/^[\w-]{11}$/.test(id),'请提供单条 YouTube 视频或 Shorts 链接。')
    return {kind:'yt',id,url:'https://www.youtube.com/watch?v='+id}
  }
  if(/^(?:(?:www|m)\.)?(?:b23\.tv|bilibili\.com)$/.test(h)) {
    const full=await expand(u,'bili')
    const id=full.pathname.match(/^\/video\/(BV[a-zA-Z0-9]{10}|av\d{1,20})\/?$/)?.[1]
    const page=full.searchParams.get('p')||'1'
    check(id&&/^[1-9]\d{0,4}$/.test(page),'请提供 B 站单条视频的 BV 或 av 地址。')
    return {kind:'bili',id:id+(page==='1'?'':'_p'+page),url:'https://www.bilibili.com/video/'+id+'?p='+page}
  }
  if(/^(?:(?:www|m)\.)?(?:xhslink\.com|xiaohongshu\.com)$/.test(h)) {
    const full=await expand(u,'xhs')
    const id=full.pathname.match(/^\/(?:explore|discovery\/item|user\/profile\/[a-f\d]+)\/([a-f\d]{24})\/?$/i)?.[1]
    check(id,'小红书短链接已失效或未指向单条笔记，请从 App 重新复制。')
    full.pathname='/discovery/item/'+id
    full.hostname='www.xiaohongshu.com'
    return {kind:'xhs',id,url:full}
  }
  throw new Problem('仅支持抖音、YouTube、小红书和 Bilibili。')
}
async function inspect(file) {
  progress('正在校验音画')
  const handle=await open(file,'r'),header=Buffer.alloc(12)
  try { await handle.read(header,0,12,0) } finally {await handle.close()}
  const bytes=(await stat(file)).size
  check(bytes>=1024&&header.toString('ascii',4,8)==='ftyp','文件不是完整 MP4，未覆盖原文件。')
  const r=await child(ff,['-hide_banner','-nostdin','-nostats','-xerror','-protocol_whitelist','file','-i',file,
    '-map','0:v:0','-map','0:a:0?','-f','null','-'],here)
  const input=r.err.split('Stream mapping:')[0]
  const resolution=input.match(/Video:[^\n]*?\b(\d{2,5}x\d{2,5})\b/)?.[1]
  const duration=input.match(/Duration:\s*([\d:.]+)/)?.[1]
  const frames=Number(r.err.match(/frame=\s*(\d+)/)?.[1]||0)
  check(r.code===0&&frames>0&&duration&&resolution,'文件未通过完整解码检查，请检查来源或换一个保存目录。')
  return {bytes,resolution,duration,frames,audio:/Audio:/.test(input)}
}
async function produce(t,tmp) {
  progress('正在下载视频')
  const dest=join(tmp,'movie.mp4')
  if(t.kind==='dy') {
    const r=await child(join(here,'download.exe'),[t.url,tmp],tmp)
    let info
    try {info=JSON.parse(r.out)} catch {}
    check(!r.code&&info?.status==='downloaded',info?.message||'抖音未返回有效视频。')
    return {source:info.path,name:basename(info.path)}
  }
  let title
  if(t.kind==='xhs') {
    const n=t.note
    title=n.title
    await saveNote(n.stream,dest)
  } else {
    const args=['--ignore-config','--no-plugin-dirs','--no-cache-dir','--no-remote-components','--no-js-runtimes',
      '--js-runtimes','node:'+process.execPath,'--no-playlist','--playlist-items','1','--socket-timeout','20',
      '--retries','1','--fragment-retries','1','--extractor-retries','1','--abort-on-unavailable-fragments',
      '--no-progress','--no-overwrites','--no-mtime','--windows-filenames','--ffmpeg-location',ff,
      '--merge-output-format','mp4','--remux-video','mp4','--format','bv*+ba/b','--match-filters','!is_live',
      '--print','after_move:%(title)j','--no-simulate','-o','movie.%(ext)s',t.url]
    check(existsSync(yt),'请在运行环境中安装多平台扩展。')
    const r=await child(yt,args,tmp)
    if(r.code!==0||!existsSync(dest)) {
      const why=/login|sign in|cookies|not a bot|please log/i.test(r.err)?'平台要求登录或验证。':
        /private|members.only|unavailable|premium/i.test(r.err)?'作品不可访问或需要额外权限。':
        /timeout|timed out|network|connection/i.test(r.err)?'连接失败或超时。':
        /HTTP Error \d+/.exec(r.err)?.[0]||'没有取得可用视频，请检查是否为公开的非直播作品。'
      throw new Problem(why)
    }
    try { title=JSON.parse(r.out.trim().split('\n').pop()) } catch {}
  }
  return {source:dest,name:clean(title)+'_'+t.id+'.mp4'}
}
async function existing(file) {
  return {status:'exists',path:file,...await inspect(file)}
}
async function save(t,folder,approval) {
  if(!t.album&&!approval&&t.id&&existsSync(folder)) {
    const hit=(await readdir(folder)).find(f=>f.endsWith('_'+t.id+'.mp4'))
    if(hit) return existing(join(folder,hit))
  }
  if(t.kind==='xhs') t.note=await note(t.url,t.id)
  if(t.album) t.note=await douyinAlbum(t.id)
  if(t.note?.images&&approval) progress('正在保存图片')
  if(t.note?.images) return albumResult(t,t.note,join(folder,clean(t.note.title)+'_'+t.id),approval)
  check(!approval,'链接未指向已确认的图文，未下载。')
  await mkdir(folder,{recursive:true})
  const tmp=await mkdtemp(join(folder,'.download-'))
  progress('正在准备下载',tmp)
  let published=false,intermediate
  try {
    const {source,name}=await produce(t,tmp)
    check(dirname(source)===tmp&&basename(name)===name,'下载结果路径异常。')
    intermediate=source
    const file=join(folder,name)
    if(existsSync(file)) { const result=await existing(file); published=true;return result }
    const info=await inspect(source)
    try {await link(source,file)} catch(e) {
      if(!['EPERM','ENOSYS','ENOTSUP','EINVAL','EXDEV'].includes(e.code)) throw e
      await copyFile(source,file,constants.COPYFILE_EXCL)
    }
    check((await stat(file)).size===info.bytes,'保存后文件大小不一致。')
    published=true
    return {status:'downloaded',path:file,...info}
  } finally {
    // Only remove the successful task's own intermediate; preserve failed transfers for diagnosis.
    if(published) await unlink(intermediate).catch(()=>{})
    await rmdir(tmp).catch(()=>{})
  }
}
async function safeOutput(dir){
  let parent=resolve(dir)
  while(!existsSync(parent)&&dirname(parent)!==parent) parent=dirname(parent)
  const dest=(await realpath(parent)).toLowerCase()
  const reserved=(await realpath(runtime)).toLowerCase()
  check(dest!==reserved&&!dest.startsWith(reserved+'\\'),'请将文件保存在运行环境目录之外。')
}
async function run({text,root,group,only,approval,speech,files}) {
  check(typeof root==='string'&&/^[a-z]:[\\/]/i.test(root),'请选择本地磁盘目录。')
  await safeOutput(root)
  if(Array.isArray(files)&&files.length) {
    emit({status:'queue',count:files.length})
    for(const [pos,path] of files.entries()){
      const row={index:pos+1,platform:'本地文件',path,folder:root}
      const res=await transcribe(path,root,message=>emit({...row,status:'progress',message}))
      emit({...row,...res,status:res.speechError?'error':'transcribed',message:res.speechError})
    }
    return
  }
  check(typeof text==='string','请粘贴分享文字。')
  const all=split(text)
  check(all.length,'没有识别到链接，请粘贴视频分享地址。')
  const confirming=!!approval
  if(confirming) check(Number.isInteger(only)&&only>=1&&only<=all.length&&/^(?:dy:\d{15,22}|xhs:[a-f0-9]{24}):[1-9]\d*$/.test(approval),'确认信息无效。')
  const seen=new Map(),resolved=new Map()
  if(!confirming) emit({status:'queue',count:all.length})
  for(const [offset,raw] of all.entries()){
    const index=offset+1
    if(confirming&&index!==only) continue
    let platform='',tick,tmp
    progress=(message,dir)=>{
      emit({index,platform,status:'progress',message})
      if(dir) {
        tmp=dir
        tick=setInterval(async()=>{
          try {
            const files=await readdir(tmp)
            const sizes=await Promise.all(files.map(async f=>(await stat(join(tmp,f))).size))
            if(tmp&&sizes.length&&Math.max(...sizes)>0)
              emit({index,platform,status:'progress',message:'处理中 · 当前最大文件 '+(Math.max(...sizes)/1048576).toFixed(1)+' MiB'})
          } catch{}
        },1300)
      } else if(tick) {clearInterval(tick); tmp=null}
    }
    try{
      progress('正在识别链接')
      const t=resolved.get(raw)??await identify(raw)
      resolved.set(raw,t)
      platform=folders[t.kind].slice(4)
      const key=t.kind+':'+t.id
      if(seen.has(key)){
        emit({index,platform,status:'repeat',message:'与第 '+seen.get(key)+' 条相同，已跳过'})
        continue
      }
      if(!confirming) check(existsSync(ff),'请在运行环境中安装基础组件。')
      progress('正在解析作品')
      const folder=group?join(root,folders[t.kind]):root
      const result=await save(t,folder,approval)
      if(speech&&['downloaded','exists'].includes(result.status))
        Object.assign(result,await transcribe(result.path,folder,progress))
      seen.set(key,index)
      emit({...result,index,platform})
    }catch(e){
      const message=e instanceof Problem?e.message:e.code==='EEXIST'?'同名文件已存在，未覆盖。':
        e.code==='ENOSPC'?'磁盘空间不足。':e.code==='EACCES'||e.code==='EPERM'?'无法写入该目录。':
        e.name==='TimeoutError'||e.cause?.code?'网络请求失败或超时。':'处理失败，请检查链接、文件权限和网络。'
      emit({index,platform,status:'error',message})
    } finally {tmp=null;clearInterval(tick)}
  }
}
async function main(){
  process.stdin.setEncoding('utf8')
  let input=''
  for await(const chunk of process.stdin) input+=chunk
  await run(JSON.parse(input.replace(/^\uFEFF/,'')))
}
if(resolve(process.argv[1]||'')===fileURLToPath(import.meta.url)) main().catch(e=>{
  emit({status:'fatal',message:e instanceof Problem?e.message:'无法读取下载任务。'});process.exitCode=2
})
