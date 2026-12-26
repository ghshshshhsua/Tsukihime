param([Parameter(Mandatory)][string]$Project)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $Project).Path
$shared = Join-Path $PSScriptRoot '../pc/Assets/Engine/Unity'
$overlay = Join-Path $PSScriptRoot 'bilingual/Assets'
$files = @{}
foreach ($name in 'MoonlitPlayer.StageSubmission','MoonlitPlayer.GlobalFade','MoonlitPlayer.Bilingual','MoonlitPlayer.NativeHistory','MoonlitPlayer.OriginalChoices','MoonlitPlayer.PageMarkerClock','NativeBodyText','OriginalFontFallback') {
    $files["Engine/Unity/$name.cs"] = Join-Path $shared "$name.cs"
}
foreach ($name in 'NativeLayerCommands','NativePresentation') {
    $files["Engine/Core/$name.cs"] = Join-Path $shared "../Core/$name.cs"
}
foreach ($file in Get-ChildItem -LiteralPath $overlay -File -Recurse) {
    $files[$file.FullName.Substring($overlay.Length + 1)] = $file.FullName
}
foreach ($relative in $files.Keys) {
    $target = Join-Path $root "Assets/$relative"
    if (!(Test-Path -LiteralPath $files[$relative] -PathType Leaf)) { throw "Missing source for $relative" }
    if ($target -notmatch 'MoonlitPlayer[.](Bilingual(Audit)?|StageBurstAudit)[.]cs$' -and !(Test-Path -LiteralPath $target -PathType Leaf)) {
        throw "Missing Android project file $relative"
    }
}
foreach ($relative in $files.Keys) {
    Copy-Item -LiteralPath $files[$relative] -Destination (Join-Path $root "Assets/$relative") -Force
}
Write-Output "Updated $($files.Count) Android project files."
