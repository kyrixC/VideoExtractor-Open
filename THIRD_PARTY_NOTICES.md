# Third-party components / 第三方组件

The application calls separate tools and reads model files installed at the user's request. The source and Windows packages do not bundle those dependencies. Versioned URLs and SHA-256 values are in [the dependency manifest](setup/dependencies.json). Keep these credits with the project. The project's GPL license does not replace third-party terms.

- [Node.js](https://nodejs.org/) · [MIT and bundled notices](https://github.com/nodejs/node/blob/main/LICENSE).
- [FFmpeg and FFprobe](https://ffmpeg.org/legal.html) · [Gyan Windows essentials builds](https://github.com/GyanD/codexffmpeg). Check the build's license, configuration, code and redistribution obligations before distributing binaries.
- [yt-dlp licensing](https://github.com/yt-dlp/yt-dlp#licensing) · The upstream Windows standalone build includes third-party code. Consult its GPLv3+ terms and [EJS documentation](https://github.com/yt-dlp/yt-dlp/wiki/EJS). No remote component fetch is enabled by the app.
- [Python](https://docs.python.org/3/license.html) · Windows embeddable distribution. [NumPy](https://numpy.org/doc/stable/license.html) · BSD and bundled components.
- [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) · Apache-2.0. [ASR conversion assets](https://github.com/k2-fsa/sherpa-onnx/releases/tag/asr-models) include the INT8 ONNX model, token vocabulary and voice detection model.
- SenseVoiceSmall by FunAudioLLM / FunASR, Alibaba Group. [Original model](https://huggingface.co/FunAudioLLM/SenseVoiceSmall) · [FunASR Model License v1.1 and SenseVoiceSmall clarification](https://github.com/QwenAudio/SenseVoice/blob/995f3f014d60436dd3f0272b1cad4daa6a46d35c/MODEL_LICENSE.md). The upstream model terms are separate from the runtime license.
- [Silero VAD](https://github.com/snakers4/silero-vad) · See the [upstream license](https://github.com/snakers4/silero-vad/blob/master/LICENSE) and the terms for the specific model release.

请保留模型名称、作者与来源。自行重新打包任何第三方组件、转换文件、词表或模型前，请逐项确认版本和授权条件。本清单用于标明来源，并非对外再分发许可审计。
