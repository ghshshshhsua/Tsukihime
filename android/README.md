# Android 简中版与中日双语版

以下步骤基于已有的 Android Unity 工程。请先备份本地改动，在工程副本中操作。仓库中的 pc 目录不能直接作为 Android 工程。

## 绘制更新（已应用的工程跳过）

渲染更新沿用现有 Android 工程和 APK 内的 WebP 资源。高倍率剧情图片通过 GPU 采样提升颜色细节，透明度继续从原纹理读取，表情切换沿用原始尺寸和坐标。Android 使用 OpenGL ES 3 的绘制路径。

在此仓库根目录运行下面的命令。其中 `$project` 指向现有 Android Unity 工程。

```powershell
$project = 'D:\Moonlit\AndroidProject'
$patch = (Resolve-Path -LiteralPath 'android/mobile-rendering.patch').Path
git -C $project apply --check $patch
if ($LASTEXITCODE) { throw 'Android project does not match the patch baseline.' }
git -C $project apply $patch
if ($LASTEXITCODE) { throw 'Android rendering patch failed.' }
foreach ($shader in 'NativeArtworkSampling.cginc','NativeLayer.shader','NativeCompositionRt.shader') {
    Copy-Item -LiteralPath "pc/Assets/Resources/$shader" -Destination (Join-Path $project "Assets/Resources/$shader")
}
Copy-Item -LiteralPath 'pc/LICENSE-FidelityFX-FSR.txt' -Destination $project
```

Android 工程需要 Unity 6000.3.10f1 及对应的 Android Build Support、SDK、NDK 和 JDK。

## 应用转场修复与双语更新

关闭 Unity，从仓库根目录运行 `./android/Apply-Bilingual.ps1 -Project $project`。脚本先检查目标文件，再把 10 个共用文件和 9 个 Android 专用文件复制到工程。目标需已有移动端触控、画中画 Activity、简中加载和完整包验证代码。本步骤会覆盖这 19 个文件的本地修改。

| 构建 | 应用 ID | Unity 参数 | 输出文件（工程 Builds 目录） |
| --- | --- | --- | --- |
| 简中 0.2.16 | `local.moonlit.full` | 省略双语参数 | `Moonlit-full-balanced-official-cn.apk` |
| 双语 0.2.17 | `local.moonlit.bilingual` | `--bilingual` | `Moonlit-full-bilingual.apk` |

双语构建需要在工程根目录准备 UTF-8 文件 `ParallelScript.bytes`，内容为原版日文剧本 JSON。顶层 `lines` 数组中的每项须有整数 `id` 和日文字符串 `ja`，并与简中剧本行 ID 一一对应。构建时临时导入 Resources，完成后自动移除临时资源。保留工程根目录原件。

```powershell
& $unity -batchmode -nographics -quit -projectPath $project -buildTarget Android -executeMethod Moonlit.Editor.BuildOfficialChineseAndroid.Run --bilingual
if ($LASTEXITCODE) { throw 'Unity build failed.' }
```

## 封装与验证

在 Windows 上使用 Python 3.12 及以上版本、JDK 和 Android SDK Build Tools。准备同签名的上一版完整 APK、已核验的 `content-manifest.json` 和自己的签名凭据。通过环境变量 `MOONLIT_SIGN_PASS` 提供密码。以下示例用双语 0.2.15 中的资源生成双语版，输出目录应已存在，输出文件须为新文件。

```powershell
python android/package_android.py --bilingual --build-tools "$tools" --java "$java" --player "$project/Builds/Moonlit-full-bilingual.apk" --previous "$delivery/Tsukihime-Android-0.2.15-ja-zh-Hans.apk" --manifest "$manifest" --keystore "$keystore" --alias "$alias" --output "$delivery/Tsukihime-Android-0.2.17-ja-zh-Hans.apk"
```

生成简中版时省略 `--bilingual`，改用对应的 Unity 输出、匹配的原完整包和新的输出路径。脚本核对资源 SHA-256、包名、版本、两种 ABI、ZIP 对齐、签名证书及 v2/v3 签名，另存校验和及验证记录。不要提交签名材料、剧本、完整包或验证日志。

## 转场回归检查

简中和双语版会合并同一帧内的重复绘制，保留渐变前后的画面。一次性动画播放结束后停止刷新，循环动画继续计时。

在测试设备上分别运行下面两条命令。检查会在临时存档目录重建场景 717 的进度，依次推进到第 32961 行，检查连续 56 条图层指令、渐变和循环动画。请等待每次检查退出，再读取对应应用的报告。

```powershell
adb shell am start -W -S -n local.moonlit.full/local.moonlit.MoonlitGameActivity --ez moonlit.fullAudit true --ez moonlit.stageBurst true
adb shell cat /sdcard/Android/data/local.moonlit.full/files/stage-burst.json
adb shell am start -W -S -n local.moonlit.bilingual/local.moonlit.MoonlitGameActivity --ez moonlit.fullAudit true --ez moonlit.stageBurst true
adb shell cat /sdcard/Android/data/local.moonlit.bilingual/files/stage-burst.json
```

核对报告生成时间和版本。通过时 `passed` 为 `true`，`lastLine` 为 32961，每帧绘制次数峰值 `peak` 不超过 3。

可在测试设备上执行以下命令重新运行双语检查，查看 Unity 日志中的 `Bilingual OK` 记录。

```powershell
adb shell am start -W -S -n local.moonlit.bilingual/local.moonlit.MoonlitGameActivity --ez moonlit.fullAudit true --ez moonlit.bilingual true
```
