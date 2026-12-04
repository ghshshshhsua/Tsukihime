# Tsukihime

Tsukihime 是使用 Unity 6.3 LTS（6000.3.10f1）制作的 Windows x64 移植项目。源码包含剧情运行时、菜单、存读档、媒体播放和资源包加载，以及 Windows 的菜单渐变与后台自动播放。

## Windows 安装包

两份 ZIP 均可在 [Windows 2.0 预发布页](https://github.com/ghshshshhsua/Tsukihime/releases/tag/pc-bundle-v2.0.0) 下载。适用于 2026-11-29 Windows 完整版及其后续热修复版本。

1. 退出游戏，解压 `Tsukihime-PC-Cumulative-Repair-1.0.zip`，运行「安装累计修复.cmd」并选择游戏目录里的 `月姫.exe`。累计修复包含自动播放等待语音、菜单渐变、Windows 后台推进、序章影片字幕支持和 CG 鉴赏筛选。需要还原时运行同包里的「还原上一版程序.cmd」。
2. 将 `Tsukihime-PC-ZH-Hans-Mod-2.0.zip` 内的 `Mods` 和 `Runtime` 文件夹合并到游戏目录，再使用 `ゲーム設定.exe` 选择简体中文。一个 ZIP 已包含官方简中剧情、按原版风格重译的界面和序章字幕数据。

简中模式从 `Runtime/ChineseMedia/TranslatedUI` 读取界面贴图，从 `Runtime/ChineseMedia/presentation.json` 读取官中文案和序章字幕。文案记录由 `index` 和 `text` 组成，字幕记录由 `start`、`end` 和 `text` 组成，时间单位为秒。

本地已有匹配的官中影片时，可将 `prologue_zc.mp4`、`op1_arc_zc.mp4`、`op2_ciel_zc.mp4` 或 `phasetitle_*_zc.mp4` 放入 `Runtime/ChineseMedia`。简中模式优先播放对应文件。序章默认播放本体影片并叠加官中剧本字幕。

《月姫》及官方简中内容的权利归各自权利人所有。此仓库是 PC 移植项目。

## 联系方式

- 个人 QQ 3937325437
- QQ 群 722488596

## 源码目录

- [`pc/`](pc/) 是 Unity 工程。使用 Unity Hub 打开该目录，安装 Windows Build Support（Mono）模块。
- [`pc/Tools/`](pc/Tools/) 包含资源封包器、Windows 启动器及原生退出保护工具。
- [`mod-tools/`](mod-tools/) 包含独立 Mod 安装和转换工具，以及合成测试。Release 中的官方简中 Mod 可按上面的目录方式安装。

工程以源码形式发布。完整构建和运行要准备本地的 `Chapter01`、`OriginalUI` 等游戏资源或匹配的运行包。构建入口为 Unity Editor 的 `Moonlit.Editor.BuildBlurCandidate.Build`，可用 `--moonlit-build-output=` 指定 Windows 可执行文件的输出路径。运行自建程序读取本地加密资源包时，在该程序的环境里设置 `MOONLIT_PACK_ENCRYPTION_KEY` 和 `MOONLIT_PACK_AUTHENTICATION_KEY`，值为与所用资源包匹配的 Base64 格式 32 字节密钥。维持公开项目与本地游戏资源的独立存储。

## 验证 Mod 安装工具

```powershell
Set-Location mod-tools
python -m unittest discover -s tests -v
```
