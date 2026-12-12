# Tsukihime

Tsukihime 是使用 Unity 6.3 LTS（6000.3.10f1）制作的 Windows x64 移植项目。源码包含剧情运行时、菜单、存读档、媒体播放和资源包加载，以及 Windows 的菜单渐变与后台自动播放。

## Windows 安装包

2026-12-05 Windows 完整版将累计修复和简中 Mod 装在同一目录。把四个 RAR 分卷放在同一文件夹，从 `part1.rar` 解压，运行 `月姫.exe`。可用 `ゲーム設定.exe` 选择语言。

累计修复包括自动播放等待语音、菜单渐变、Windows 后台推进、序章影片字幕和 CG 鉴赏筛选。新版默认对高倍率放大的剧情画面启用 ArtCNN R8F64，用原图的透明度绘制立绘轮廓。表情使用底图和脸部差分，还原后的立绘沿用原始大小、位置和旋转。两份资源包合计约 18.94 GiB。

已有 2026-11-29 Windows 基线可从 [Windows 2.0 预发布页](https://github.com/ghshshshhsua/Tsukihime/releases/tag/pc-bundle-v2.0.0) 下载独立修复包，并运行其中的「安装累计修复.cmd」。

## 完整简体中文 Mod

[下载 Windows 简中 Mod 2.0（ZIP）](https://github.com/ghshshshhsua/Tsukihime/releases/download/pc-bundle-v2.0.0/Tsukihime-PC-ZH-Hans-Mod-2.0.zip)。压缩包包含官中剧情、游戏界面汉化和序章影片字幕。

退出游戏，将压缩包的 `Mods` 和 `Runtime` 合并到 `月姫.exe` 所在目录，再使用 `ゲーム設定.exe` 选择简体中文。

本仓库的 [简中界面及字幕资源](mod/Runtime/ChineseMedia/) 包含 32 张界面贴图和相应文案、时间轴。完整剧情资源 `Mods/OfficialChinese/mod.pak` 随 Release 的 ZIP 提供。

简中模式从 `Runtime/ChineseMedia/TranslatedUI` 读取界面贴图，从 `Runtime/ChineseMedia/presentation.json` 读取官中文案和序章字幕。文案记录由 `index` 和 `text` 组成，字幕记录由 `start`、`end` 和 `text` 组成，时间单位为秒。

本地已有匹配的官中影片时，可将 `prologue_zc.mp4`、`op1_arc_zc.mp4`、`op2_ciel_zc.mp4` 或 `phasetitle_*_zc.mp4` 放入 `Runtime/ChineseMedia`。简中模式优先播放对应文件。序章默认播放本体影片并叠加官中剧本字幕。

《月姫》及官方简中内容的权利归各自权利人所有。此仓库是 PC 移植项目。

## 联系方式

- 个人 QQ 3937325437
- QQ 群 722488596

## 源码目录

- [`pc/`](pc/) 是 Unity 工程。使用 Unity Hub 打开该目录，安装 Windows Build Support（Mono）模块。
- [`pc/Tools/`](pc/Tools/) 包含资源封包器、Windows 启动器及原生退出保护工具。
- [`pc/Tools/ArtCNN/`](pc/Tools/ArtCNN/) 是 Windows 画质增强进程，使用 .NET 8 和 DirectML。
- [`android/`](android/) 包含现有 Android 工程的绘制更新及应用方法。
- [`mod-tools/`](mod-tools/) 包含独立 Mod 安装和转换工具，以及合成测试。Release 中的官方简中 Mod 可按上面的目录方式安装。

工程以源码形式发布。完整构建和运行要准备本地的 `Chapter01`、`OriginalUI` 等游戏资源或匹配的运行包。构建入口为 Unity Editor 的 `Moonlit.Editor.BuildBlurCandidate.Build`，可用 `--moonlit-build-output=` 指定 Windows 可执行文件的输出路径。运行自建程序读取本地加密资源包时，在该程序的环境里设置 `MOONLIT_PACK_ENCRYPTION_KEY` 和 `MOONLIT_PACK_AUTHENTICATION_KEY`，值为与所用资源包匹配的 Base64 格式 32 字节密钥。维持公开项目与本地游戏资源的独立存储。

用 `dotnet publish pc/Tools/ArtCNN/ArtPreview.csproj -c Release -o <Windows运行目录>/ArtCNN` 构建增强进程。将 [ArtCNN 上游](https://github.com/Artoriuz/ArtCNN/releases) 的 FP32 `ArtCNN_R8F64.onnx` 放在同一目录。常规画面使用 GPU 采样，并在增强进程兼容时自动增强高倍率剧情图。资源包中的脸部差分由底图、局部 PNG 和基于底部原点的像素坐标还原。

## 验证 Mod 安装工具

```powershell
Set-Location mod-tools
python -m unittest discover -s tests -v
```
