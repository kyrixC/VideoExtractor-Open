"""Offline smoke test. No network and no user media."""
from pathlib import Path
import sys
import numpy as np
import sherpa_onnx as so

base=Path(sys.argv[1])
vad=so.VadModelConfig()
vad.silero_vad.model=str(base/'silero_vad.onnx')
detector=so.VoiceActivityDetector(vad)
detector.accept_waveform(np.zeros(512,dtype=np.float32))
asr=so.OfflineRecognizer.from_sense_voice(str(base/'model'/'model.int8.onnx'),
    str(base/'model'/'tokens.txt'),num_threads=2,language='auto',use_itn=True)
s=asr.create_stream()
s.accept_waveform(16000,np.zeros(16000,dtype=np.float32))
asr.decode_stream(s)
print('Python',sys.version.split()[0],'/ NumPy',np.__version__,'/ SenseVoiceSmall + Silero VAD')
