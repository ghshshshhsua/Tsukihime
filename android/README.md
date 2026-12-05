# Android 绘制更新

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

Android 工程需要 Unity 6000.3.10f1 及对应的 Android Build Support、SDK、NDK 和 JDK。后续 APK 构建沿用现有应用 ID 和签名流程。
