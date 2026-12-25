"""Local speech transcription. Read the private runtime next to the app."""
import json, sys, subprocess, re, time, tempfile
from pathlib import Path
import numpy as np
import sherpa_onnx as so

ROOT = Path(__file__).resolve().parent.parent / '.runtime' / 'speech'
RATE = 16000
class Failure(Exception): pass

def emit(**data):
    print(json.dumps(data,ensure_ascii=False),flush=True)

def groups(filename,ffmpeg):
    cfg=so.VadModelConfig()
    cfg.silero_vad.model=str(ROOT/'silero_vad.onnx')
    cfg.silero_vad.min_silence_duration=1.65
    cfg.silero_vad.min_speech_duration=0.19
    cfg.silero_vad.max_speech_duration=25
    vad=so.VoiceActivityDetector(cfg)
    cmd=[ffmpeg,'-nostdin','-loglevel','error','-xerror','-protocol_whitelist','file,pipe',
         '-i',str(filename),'-map','0:a:0','-vn','-ac','1','-ar',str(RATE),'-f','f32le','pipe:1']
    with tempfile.TemporaryFile() as err,subprocess.Popen(cmd,stdout=subprocess.PIPE,stderr=err,
            creationflags=subprocess.CREATE_NO_WINDOW) as proc:
        try:
            buf=np.empty(0,np.float32)
            origin=0
            pending=None
            while True:
                chunk=proc.stdout.read(512*32*4)
                if chunk:
                    samples=np.frombuffer(chunk,dtype='<f4')
                    buf=np.concatenate([buf,samples])
                    for i in range(0,len(samples),512):
                        vad.accept_waveform(samples[i:i+512])
                else:
                    vad.flush()
                while not vad.empty():
                    v=vad.front
                    start,end=v.start,v.start+len(v.samples)
                    vad.pop()
                    if pending and (start-pending[1]>1.85*RATE or end-pending[0]>24*RATE):
                        left,right=pending
                        yield max(origin,left-1920),buf[max(0,left-origin-1920):right+1920-origin]
                        pending=None
                    pending=(pending[0] if pending else start,end)
                # Keep enough audio for VAD lookback and the next group.
                cut=min(len(buf)-32*RATE,pending[0]-origin-3200 if pending else len(buf))
                if cut>0:
                    buf=buf[cut:].copy()
                    origin+=cut
                if not chunk: break
            if proc.wait()!=0:
                err.seek(0)
                reason=err.read(2500).lower()
                if b'matches no streams' in reason or b'does not contain any stream' in reason:
                    raise Failure('文件没有可用音轨。')
                raise Failure('无法解码音轨，请检查文件是否完整。')
            if pending:
                left,right=pending
                yield max(origin,left-1920),buf[max(0,left-origin-1920):right-origin+1920]
        finally:
            if proc.poll() is None: proc.kill()

def markdown_document(stem,parts):
    # Keep literal speech and file names from becoming Markdown links, embeds or HTML.
    def escape(value):
        return re.sub(r'([\\\x60*_\[\]<>#~|])',r'\\\1',value)
    return '# '+escape(stem)+'\r\n\r\n'+'\r\n\r\n'.join(escape(p) for p in parts)+'\r\n'

def save_document(folder,stem,document):
    folder.mkdir(parents=True,exist_ok=True)
    data=document.encode('utf-8')
    for n in range(1,10000):
        path=folder/(stem+'_口播'+('' if n==1 else f'_{n:02}')+'.md')
        try:
            fp=path.open('xb')
        except FileExistsError:
            if path.is_file() and path.stat().st_size==len(data) and path.read_bytes()==data:
                return path,True
            continue
        try:
            with fp: fp.write(data)
            return path,False
        except OSError:
            path.unlink(missing_ok=True)
            raise
    raise Failure('同名文件过多，请更换输出目录。')

def main():
    start=time.monotonic()
    f,folder,ffmpeg=sys.argv[1:4]
    media=Path(f)
    if not media.is_file() or not media.is_absolute(): raise Failure('找不到本地音视频文件。')
    model=ROOT/'model'
    asr=so.OfflineRecognizer.from_sense_voice(str(model/'model.int8.onnx'),str(model/'tokens.txt'),
                      num_threads=4,language='auto',use_itn=True)
    parts=[]
    for offset,x in groups(media,ffmpeg):
        st=asr.create_stream()
        st.accept_waveform(RATE,x)
        asr.decode_stream(st)
        result=st.result
        text=result.text.strip()
        if not text: continue
        end=round((offset+len(x))/16)
        emit(progress=round(end/1000))
        parts.append(text)
    if not parts: raise Failure('未检测到清晰人声，没有生成文字稿。')
    document=markdown_document(media.stem,parts)
    path,reused=save_document(Path(folder),media.stem,document)
    emit(md=str(path),chars=sum(map(len,parts)),reused=reused,seconds=round(time.monotonic()-start,2))

if __name__=='__main__':
    try: main()
    except Failure as ex: emit(error=str(ex));sys.exit(1)
    except OSError: emit(error='文件无法读写，请检查磁盘空间、路径和权限。');sys.exit(1)
    except Exception: emit(error='本地识别失败，请检查模型、运行环境和文件。');sys.exit(1)
