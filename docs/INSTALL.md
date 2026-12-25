# 安装与维护

支持 64 位 Windows 10/11。把安装包解压到本地可写目录，建议使用较短路径。系统需要 .NET Framework 4.8、Windows PowerShell 5.1 或 PowerShell 7、Windows 自带的 curl.exe 和 tar.exe。源码编译还需要系统的 Framework64 编译器与 WPF 程序集。

## 用 AI Agent 安装

打开 VideoExtractor.Open.exe，在右下角选择「运行环境」，勾选功能并复制指令交给能在本机运行命令的 Agent。复制前可查看指令，它包含当前安装路径，不包含输入链接、视频或文稿。如果不方便向 Agent 提供目录名，可手动改成当前项目目录。没有 Agent 也可以按下方命令安装。

- Base 包含 Node.js 与 FFmpeg，供抖音和小红书使用。
- Platforms 包含 Base 和 yt-dlp 独立版，支持 YouTube 及 Bilibili。
- Speech 包含 Base 和独立的 Python、NumPy、sherpa-onnx、SenseVoiceSmall、Silero VAD。
- All 包含全部组件。只有需要下载扩展和本地转写时才选择它。

## 没有 AI 助手，怎么手动安装？

在文件资源管理器中打开解压后的文件夹，确认能看到 `VideoExtractor.Open.exe` 和 `setup`。点击窗口上方的地址栏，输入 `powershell`，按回车。接下来的命令都在这个窗口里运行，每次复制一行，按回车执行。

如果你拿到的是源码包，先在包含 `setup` 的文件夹里运行 `.\setup\build.ps1`。Windows 发行包可以省略这一步。

先按用途选一个代号。下面的命令以 `Speech` 为例，如果你只想下载抖音或小红书视频，把每行命令里的 `Speech` 换成 `Base` 即可。

| 想用的功能 | 命令里的代号 |
| --- | --- |
| 只下载抖音和小红书 | `Base` |
| 下载抖音、小红书、B 站和 YouTube | `Platforms` |
| 基础下载和本地转写 | `Speech` |
| 全部功能 | `All` |

**第一步，查看安装计划。** 这两行只显示当前状态和计划下载的内容。

```powershell
.\setup\check-env.ps1 -Json
.\setup\install.ps1 -Feature Speech
```

**第二步，确认安装并验证。** 在计划中查看下载来源（source）、预计下载量（Approx. download）和安装目录（Destination）。同意后再运行下面两行，保持与第一步相同的代号。

```powershell
.\setup\install.ps1 -Feature Speech -Approve
.\setup\verify.ps1 -Feature Speech
```

**第三步，回到软件。** 验证成功后，进入「运行环境」，点「重新检测」。只装基础下载时，前两项显示「已就绪」就可以了。组件检查核对版本清单和安装记录，验证脚本还会试运行组件，语音检查使用一秒静音，不会上传文件。检测通过不代表每个网络平台或作品都允许下载。

## 修复与卸载

- 安装器会复用通过 SHA-256 校验的缓存。加 `-Offline` 可禁止下载。校验失败应停止，先核对版本与来源。
- 正常重跑会补齐缺失和修复损坏的组件。若运行异常但校验正常，可先预览 `.\setup\install.ps1 -Feature Speech -Repair`。确认后加 `-Approve`，会重装此方案的所有组件，包括基础项。操作前请等任务结束并关闭程序。
- 先运行 `.\setup\uninstall.ps1 -Feature Speech` 预览，确认再加 `-Approve`。Platforms 和 Speech 分别只移出对应扩展，All 移出全部，原文件进入 .runtime\backups，缓存保留。不会删除下载内容、文案或偏好。
- 更新时把新版本放进新目录，先验证通过，再决定旧版如何处理。不要覆盖其他版本的运行环境。
- 如果脚本被系统策略阻止，先核实来源和签名，按所在组织的安全要求处理。不需要放宽系统执行策略。
- Windows 缺少运行库、网络中断、路径过长或磁盘空间不足时，先处理具体报错。下载、缓存和解压都会占用空间，完整安装建议预留 2 GB。


## 彻底释放空间

关闭使用这套环境的其他窗口，等下载、安装和转写结束。打开「运行环境」→「完整卸载」。核对路径，点「取消」可以原样返回。「确认永久删除」会删除该版本整个 `.runtime`，包括模型、组件、缓存、安装临时目录和组件备份。保留程序本体、Downloads 和个人设置。不要将私人文件保存在 .runtime 中。

也可以让本机 Agent 预览完整卸载。

```powershell
.\setup\uninstall.ps1 -Feature All -Purge
```

明确同意永久清理后，在上面的命令末尾加 `-Approve` 执行。卸载后使用 `.\setup\check-env.ps1` 检查，四项应全部显示 missing，且 .runtime 目录已移除。重新使用时可再次按需安装。

如果仍有任务占用、存在目录链接、缺少安装标记或运行环境顶层有未知文件，程序会停止卸载。先核对文件归属和占用情况。若有文件被其他进程锁定，卸载可能只完成一部分，可关闭占用后重试。
