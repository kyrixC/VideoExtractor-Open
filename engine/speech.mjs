import {spawn} from 'node:child_process'
import {existsSync,statSync} from 'node:fs'
import {fileURLToPath} from 'node:url'
import {join,dirname} from 'node:path'
import {createInterface} from 'node:readline'

const here=dirname(fileURLToPath(import.meta.url))
const base=join(here,'..','.runtime','speech')
const python=join(base,'py','python.exe')
const worker=join(here,'recognize.py')
const ff=join(base,'..','ffmpeg','ffmpeg.exe')
const local=s=>typeof s==='string'&&/^[a-z]:[\\/]/i.test(s)
export async function transcribe(file,folder,progress=()=>{}){
  try {
    if(!local(file)||!/\.(mp4|m4v|mov|mkv|webm|avi|flv|ts|mp3|aac|m4a|wav|flac|ogg|opus|wma)$/i.test(file))
      return {speechError:'请选择本地磁盘上的音视频文件。'}
    if(!statSync(file,{throwIfNoEntry:false})?.isFile()) return {speechError:'找不到本地音视频文件。'}
    folder??=dirname(file)
    if(!local(folder)) return {speechError:'请选择本地保存目录。'}
    if(![python,worker,ff,...['model/model.int8.onnx','model/tokens.txt','silero_vad.onnx'].map(s=>join(base,s))].every(existsSync))
      return {speechError:'请在运行环境中安装本地转写组件。'}
    progress('正在本机提取口播')
    const proc=spawn(python,['-I','-B','-X','utf8',worker,file,folder,ff],{windowsHide:true,stdio:['ignore','pipe','ignore']})
    const exit=new Promise(done=>{proc.on('error',()=>done(-1));proc.on('close',done)})
    let result={}
    for await(const line of createInterface({input:proc.stdout,crlfDelay:Infinity})){
      const item=JSON.parse(line)
      if(item.progress!=null) progress('本地转写 · 已识别到第 '+item.progress+' 秒')
      else result=item
    }
    if(await exit===0 && result.md && statSync(result.md,{throwIfNoEntry:false})?.size>0) return result
    return {speechError:result.error||'识别程序异常退出，请检查模型与本机环境。'}
  } catch {return {speechError:'无法提取口播，请检查本地文件和运行环境。'}}
}
