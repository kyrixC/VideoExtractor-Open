# Video Extractor Open

User guide · Version 1.0.1 · Windows x64

Save a video from a shared link or turn a local recording into a Markdown transcript. You can use the app without an AI agent after setup.

## First launch

1. Extract the entire **Windows x64 ZIP** into a folder you can write to, such as `C:\VideoExtractor`. Keep the app, `engine` and `setup` folders together.
2. Open `VideoExtractor.Open.exe`. The first screen is in Simplified Chinese. Select **English** in the upper-right corner. The app remembers your language and color theme.
3. Select **Runtime** in the lower-right corner. **0 / 4 ready** is normal on a new installation. You can open the app before installing any components.

**Before you install** — Use Windows 10 or 11 x64 with .NET Framework 4.8, Windows PowerShell 5.1 or PowerShell 7, and the Windows tools curl and tar. Allow about 2 GB of free space for a full setup, plus space for your media. The first installation needs internet access unless you already have a verified local cache.

## Choose your features

Leave **Base (required)** checked. Add only the features you plan to use. These estimates cover a fresh download, including Base.

| What you want to do | Extra boxes to check | Profile | Download |
| --- | --- | --- | ---: |
| Save Douyin or Xiaohongshu videos | None | Base | 150 MiB |
| Download from all four platforms | YouTube and Bilibili | Platforms | 173 MiB |
| Transcribe local recordings or videos from the two base platforms | Local transcription | Speech | 351 MiB |
| Download from all four platforms and transcribe | Both boxes | All | 373 MiB |

Base installs Node.js, FFmpeg and FFprobe. The platform extension adds yt-dlp. Local transcription adds a private Python runtime, NumPy, sherpa-onnx, SenseVoiceSmall and Silero VAD. You can add either extension later.

**Example** — If you only need a transcript of a meeting saved on your PC, select **Local transcription** and leave **YouTube and Bilibili** unchecked. The app can process the recording offline once setup is complete.

## Install with a local AI agent

Use an agent you trust that can read local files and run PowerShell commands on this PC.

1. On **Runtime**, select your features and read the generated request. It includes the app's local folder path. Check it for personal information before sharing.
2. Select **Copy agent prompt**. Paste it into your agent and send it. Copying the prompt alone does not start a download.
3. Review the agent's plan. Check which components are missing, their sources, the download size and the destination. Approve only the changes you want. The bundled scripts use the app's own `.runtime` folder.
4. Wait for the agent's offline verification to finish. Return to **Runtime**, choose **Check again**, then **Back**.

**How to tell when setup is complete** — Base needs the Node.js and FFmpeg rows. Add the yt-dlp row for YouTube and Bilibili, or the Python row for transcription. When those rows show **Ready**, you can leave any unused rows marked **Missing**.

## Download a video

1. Copy a public link or share message for a video you have permission to save. Paste it into **Shared links**. For a batch, put one link or message on each line.
2. Check **Save to**. Choose **Change** to pick a different local folder. Leave **Group by platform** on to keep each platform in its own subfolder.
3. To create a transcript alongside each video, select **Save transcript (.md)** before starting. Leave it off for video only.
4. Select **Download** or press **Ctrl + Enter**. Follow the results in **Queue**. Use **Folder** for one result or **Open folder** for the selected destination.

**Image posts** — The app asks about each image set separately. Check the title and count. Select **Download images** to save the set in order, or **Skip** to save none of its images. Each set has its own folder.

**Cancel a batch** — Select **Cancel** to stop unfinished tasks. Files already saved remain on disk.

## Transcribe a local recording

1. Confirm that the **Speech** profile is installed. Choose a destination under **Save to** before selecting any files.
2. Select **Local files** and choose one or more recordings. Common inputs include MP4, MOV, MKV, MP3, WAV and M4A. Processing starts when you confirm your selection. No link is needed.
3. When the batch finishes, select **Text** on a completed item. Use **Copy text** for the transcript body or **Folder** for the Markdown file.

The app reads the first audio track and leaves the original recording in place. For example, `Interview.mp4` produces `Interview_口播.md`. The suffix means “spoken text” and stays the same in English. You can open the file in a text editor. An identical transcript is reused. If the contents differ, the app saves another numbered copy to protect your edits.

Review names, technical terms, homophones and punctuation before sharing. The output is a readable transcript without subtitle timestamps.

## Find your files and protect your privacy

- **Videos and transcripts** go to `Downloads` inside the app folder by default. Check **Save to** before each batch. This folder may differ from your Windows Downloads folder.
- **Components and models** live in `.runtime` beside the app. Keep your own files outside this folder.
- **Language and theme** are saved in `%LOCALAPPDATA%\VideoExtractorOpen\appearance.txt`. Choose the theme button beside the language switch to preview six themes.
- **Network access** is used to obtain components and retrieve online media. Local speech recognition runs on your PC. You do not need to send your media, browser cookies or passwords to an agent for installation.

Only save content when the rights holder and platform terms allow it. Access checks, private posts and platform changes can prevent downloads.

## Troubleshooting

| What you see | What to do |
| --- | --- |
| The ZIP has no app executable | Check whether you downloaded the source archive. Use the Windows x64 package for a ready-to-open app. |
| A required row says Missing, Repair or Update | Select the affected feature, copy a fresh agent prompt and review the proposed changes. Then choose **Check again**. |
| The video was saved but transcription failed | Check the Python row and confirm the file has speech on its first audio track. Retry with **Local files** to avoid downloading the video again. |
| A share link fails | Try a fresh public link to a single post. If the platform asks for access or verification, stop and respect that restriction. |
| A package fails its integrity check | Stop the installation. Ask the agent to check the source and expected SHA-256 value. Keep verification enabled. |
| Windows blocks a setup script | Check the package source and follow your device administrator's policy. Do not lower system security settings. |

## Remove the runtime

Finish active tasks and close other copies of the app. Go to **Runtime → Uninstall all** and check the exact folder shown.

**Permanent removal** — **Permanently delete** removes the entire listed `.runtime` folder, including models, cached downloads, temporary installation files and component backups. Select **Cancel** if you need to check its contents first.

The app, preferences and files in **Downloads** remain. After removal, expect **0 / 4 ready**. You can reinstall individual features later. If removal stops, check for running tasks or unexpected files before retrying.

To disable only one extension, ask your agent to preview removal of **Speech** or **Platforms** without a purge. This moves the extension into a backup and keeps its disk space in use.

## Manual setup without an agent

Open PowerShell in the folder containing `VideoExtractor.Open.exe`. This example installs **Speech**. Substitute **Base**, **Platforms** or **All** in every command if you chose a different profile.

First, inspect the local state and preview the download.

```powershell
.\setup\check-env.ps1
.\setup\install.ps1 -Feature Speech
```

Once you have reviewed the sources, size and destination, run these commands only if you approve the plan.

```powershell
.\setup\install.ps1 -Feature Speech -Approve
.\setup\verify.ps1 -Feature Speech
```

Return to **Runtime** and select **Check again**. Offline verification checks the local tools. A particular online video may still be unavailable.

For source builds, see [README_EN.md](README_EN.md). For component credits and license terms, see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
