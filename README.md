# Tsukihime

Tsukihime 是使用 Unity 6.3 LTS（6000.3.10f1）制作的 Windows x64 移植项目。源码包含剧情运行时、菜单、存读档、媒体播放和资源包加载，以及 Windows 的菜单渐变与后台自动播放。

## 简体中文 Mod

在 [GitHub Releases](https://github.com/ghshshshhsua/Tsukihime/releases) 下载 `Tsukihime-PC-Official-ZH-Hans-Mod-1.0.zip`。它包含 `Mods/OfficialChinese/mod.json` 和完整的 `mod.pak`。退出游戏后，将压缩包里的 `Mods` 合并到与 `月姫.exe` 同级的游戏目录，再使用 `ゲーム設定.exe` 选择简体中文。仅适用于基线资源匹配、支持 `OfficialChinese` 的 PC Unity 移植版。剧情、对白和选项已适配简体中文，部分界面、图片内文字和视频字幕沿用本体资源。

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
