param([Parameter(Mandatory=$true)][string]$Compiler,[switch]$Test)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$target=Join-Path $root 'Assets/Plugins/x86_64/MoonlitWindowsShutdown.dll'
New-Item -ItemType Directory -Path (Split-Path $target) -Force|Out-Null
& $Compiler -shared -o $target (Join-Path $PSScriptRoot 'WindowsShutdownGuard.c') -luser32
if($LASTEXITCODE){throw 'Windows shutdown module compilation failed'}
if($Test){
 $testExe=Join-Path $PSScriptRoot 'test-windows-shutdown.exe'
 & $Compiler -o $testExe (Join-Path $PSScriptRoot 'test_shutdown.c') -luser32
 if($LASTEXITCODE){throw 'Windows shutdown fixture compilation failed'}
 & $testExe $target
 if($LASTEXITCODE){throw 'Windows shutdown fixture failed'}
}
Get-FileHash -LiteralPath $target -Algorithm SHA256
