# Tsukihime

Tsukihime 是使用 Unity 6.3 LTS（6000.3.10f1）制作的 Windows x64 移植项目。源码包含剧情运行时、菜单、存读档、媒体播放和资源包加载，以及 Windows 的菜单渐变与后台自动播放。

## Windows 转场崩溃修复 · 2026-12-26

[下载 Windows 累计修复 2.1](https://github.com/ghshshshhsua/Tsukihime/releases/download/pc-bundle-v2.1.0/Tsukihime-PC-Cumulative-Repair-2.1.zip) · [版本说明](https://github.com/ghshshshhsua/Tsukihime/releases/tag/pc-bundle-v2.1.0)

2026-12-26 双语整合版已包含修复，无需再安装。使用 2026-11-29 Windows 版、累计修复 1.0 或 2026-12-12 双语版的玩家，请退出游戏，解压补丁并打开 `StageFix.exe`。点击「安装修复」，选择游戏目录中的 `月姫.exe`。如需回退，在同一工具中选择「还原修复前版本」。

修复了多条图层指令在同一帧反复绘制导致的内存激增和卡死。程序按原顺序处理剧情和图层，合并重复绘制，保留渐变前后的画面。一次性动画停在末帧，循环动画继续播放。资源初始化失败时会记录错误并退出，避免连续写入日志。

## 中日双语对照

PC 双语整合版和 Android 双语版启动后，正文、选项和历史记录都按上方小号日文、下方简中逐句显示。没有游戏内切换键。日文和中文按照原剧本行 ID 配对，加载时会核对行数和 ID。日文数据缺失或对不上时保留简中显示。

| 版本 | 使用方式 |
| --- | --- |
| Windows 双语整合版（2026-12-26） | 已内置转场修复、简中和双语 Mod。四卷放在同一目录，从 `Tsukihime-PC-Bilingual-20261226.part1.rar` 解压后运行 `月姫.exe`。 |
| Windows 双语 Mod 1.0 | 已装 2026-12-05 PC 完整版且启用 OfficialChinese 时，退出游戏，合并双语包中的 `Mods` 和 `Runtime`。移出 `Mods/Bilingual` 即可恢复简中。 |
| Android 简中 0.2.18 和双语 0.2.19 | 两个构建目标均包含转场与音频缓存修复，应用可共存。详见 [Android 构建说明](android/README.md)。 |

上述整合包与 APK 是本地构建产物。仓库提供 [双语 Mod 清单、说明和打包工具](bilingual/)，剧情和语音由现有游戏及简中 Mod 提供。旧版需要配套运行库，单独复制 `mod.json` 无法增加双语功能。

用下方的 Unity 工程生成 Windows x64 Mono 运行程序后，可以这样制作独立补丁。请使用与目标版本匹配的运行库。公开源码构建的运行库仍需配置下方列出的资源包环境变量。

```powershell
python bilingual/package_pc.py "Runtime/Tsukihime_Data/Managed/Assembly-CSharp.dll" Tsukihime-PC-Bilingual-Mod-1.0.zip
```

在测试副本中给运行程序 `Runtime/Tsukihime.exe` 传入 `--moonlit-bilingual-audit --moonlit-report=报告目录 --moonlit-offscreen-capture` 可检查序章、长页、历史、隐藏文字和选项。实际场景回放检查读取绘制用的 `StageImage`。本地双语版通过 41 项检查，移出双语 Mod 后简中版通过 44 项检查。四个 RAR 分卷通过整组校验。

## Windows 累计修复

累计修复包括自动播放等待语音、菜单渐变、Windows 后台推进、序章影片字幕和 CG 鉴赏筛选。新版默认对高倍率放大的剧情画面启用 ArtCNN R8F64，用原图的透明度绘制立绘轮廓。表情使用底图和脸部差分，还原后的立绘沿用原始大小、位置和旋转。两份资源包合计约 18.94 GiB。

回归测试可在完整游戏副本中运行。将下面的参数传给 `Runtime/Tsukihime.exe`，报告目录请指定为可写的临时目录。测试会重建场景 717 的临时存档，从第 32955 句推进至第 32961 句，检查转场绘制次数、动画和存档。

```text
--moonlit-actual-scene-audit --moonlit-stage-burst --moonlit-report=报告目录 -force-d3d12 -screen-fullscreen 0 -screen-width 1600 -screen-height 900
```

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
- [`android/`](android/) 包含现有 Android 工程的绘制补丁、双语适配和 APK 封装工具。
- [`mod-tools/`](mod-tools/) 包含独立 Mod 安装和转换工具，以及合成测试。Release 中的官方简中 Mod 可按上面的目录方式安装。

工程以源码形式发布。完整构建和运行要准备本地的 `Chapter01`、`OriginalUI` 等游戏资源或匹配的运行包。构建入口为 Unity Editor 的 `Moonlit.Editor.BuildBlurCandidate.Build`，可用 `--moonlit-build-output=` 指定 Windows 可执行文件的输出路径。运行自建程序读取本地加密资源包时，在该程序的环境里设置 `MOONLIT_PACK_ENCRYPTION_KEY` 和 `MOONLIT_PACK_AUTHENTICATION_KEY`，值为与所用资源包匹配的 Base64 格式 32 字节密钥。维持公开项目与本地游戏资源的独立存储。

用 `dotnet publish pc/Tools/ArtCNN/ArtPreview.csproj -c Release -o <Windows运行目录>/ArtCNN` 构建增强进程。将 [ArtCNN 上游](https://github.com/Artoriuz/ArtCNN/releases) 的 FP32 `ArtCNN_R8F64.onnx` 放在同一目录。常规画面使用 GPU 采样，并在增强进程兼容时自动增强高倍率剧情图。资源包中的脸部差分由底图、局部 PNG 和基于底部原点的像素坐标还原。

## 验证 Mod 安装工具

```powershell
Set-Location mod-tools
python -m unittest discover -s tests -v
```
