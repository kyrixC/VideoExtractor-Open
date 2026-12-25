# Video Extractor Open

[User guide](USER_GUIDE.md) · [Offline HTML guide](USER_GUIDE.html) · [简体中文](README.md) · [Components and credits](THIRD_PARTY_NOTICES.md)

Windows x64 desktop app for saving videos you are authorized to download and transcribing speech to Markdown offline. Six themes, English and Simplified Chinese. Select English in the upper right.

## Start here

Extract the whole package to a writable local folder. Windows 10/11 x64, .NET Framework 4.8, Windows PowerShell 5.1 or PowerShell 7, system curl and tar are required. Build a source checkout with `.\setup\build.ps1` using the .NET Framework x64 compiler. The Windows archive already contains VideoExtractor.Open.exe and both helpers.

Open the app, select **Runtime**, choose features and copy the request to a trusted agent that can run local commands. The text contains the local install folder. Check the text before sharing it. You can also ask the agent directly:

> Review AGENTS.md and the setup scripts. I want Base and local transcription. Show me the plan with sources, sizes and paths, wait for my approval before changes and then verify offline.

## Manual alternative

```powershell
.\setup\check-env.ps1 -Json
.\setup\install.ps1 -Feature Speech
# Review the plan. Only run the next step if you accept it.
.\setup\install.ps1 -Feature Speech -Approve
.\setup\verify.ps1 -Feature Speech
```

Choose Base (Node, FFmpeg and FFprobe for Douyin and Xiaohongshu), Platforms (Base plus yt-dlp for YouTube and Bilibili), Speech (Base plus private Python, SenseVoiceSmall and Silero VAD) or All. No global PATH or Python environment changes. The installer checks pinned SHA-256 values, stages components, and preserves replaced versions under .runtime/backups. The -Offline switch uses only verified cached archives. Preview reinstalls with -Repair, then add -Approve if needed. Preview removal with `.\setup\uninstall.ps1 -Feature Platforms` (Platforms, Speech or All), then confirm with -Approve. Removal detaches components and keeps backups, caches, media and preferences.

For a permanent uninstall, choose **Runtime → Uninstall all** and confirm the displayed path. This removes .runtime including backups, models, staged packages and cache. Keep personal files outside that folder. The app, Downloads and preferences remain. Preview with `.\setup\uninstall.ps1 -Feature All -Purge`. Add -Approve only with explicit permission to permanently delete the listed contents.

Recheck the Runtime page after installation. Choose Local files for offline transcription or paste links and optionally enable Markdown output. Images require confirmation. Default media destination is Downloads under the app folder. Review transcripts for spelling and punctuation. Only save content when permitted by both rights holders and platform terms. Access restrictions and platform changes can prevent downloads. No account credentials are required by the installer.

Original source code is licensed under [GPL-3.0-only](LICENSE). External assets have separate terms. See [tests](tests/README.md) and [usage boundaries](DISCLAIMER.md).
