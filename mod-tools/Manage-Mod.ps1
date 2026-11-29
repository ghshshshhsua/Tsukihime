param([string]$Python = '')
$ErrorActionPreference = 'Stop'
if (!$Python) {
    foreach ($name in @('python', 'py')) {
        $command = Get-Command $name -ErrorAction SilentlyContinue
        if ($command) {
            & $command.Source -c 'import sys; sys.exit(0 if sys.version_info >= (3,11) else 1)'
            if ($LASTEXITCODE -eq 0) { $Python = $command.Source; break }
        }
    }
}
if (!$Python) { throw 'Python 3.11+ is required. Install Python or supply -Python with its full path.' }
$tool = Join-Path $PSScriptRoot 'mod_tool.py'
Write-Host 'PC Mod installer: close the game before continuing.'
$game = Read-Host 'Game directory'
$action = Read-Host '1 Install/update; 2 Uninstall; 3 Restore backup; 4 Check Mod'
switch ($action) {
    '1' {
        $mod = Read-Host 'Converted Mod directory'
        $legacy = Read-Host 'Legacy receipt/profile path (leave empty for normal installation)'
        $arguments = @($tool, 'install', '--game', $game, '--mod', $mod)
        if ($legacy) { $arguments += @('--legacy-profile', $legacy) }
    }
    '2' {
        $id = Read-Host 'Mod id from mod.json'
        $legacy = Read-Host 'Legacy receipt/profile path (leave empty for normal uninstall)'
        $arguments = @($tool, 'uninstall', '--game', $game, '--id', $id)
        if ($legacy) { $arguments += @('--legacy-profile', $legacy) }
    }
    '3' {
        $backup = Read-Host 'Backup directory inside this game ModBackups'
        $arguments = @($tool, 'rollback', '--game', $game, '--backup', $backup)
    }
    '4' {
        $mod = Read-Host 'Converted Mod directory'
        $arguments = @($tool, 'check', '--game', $game, '--mod', $mod)
    }
    default { throw 'Unknown selection.' }
}
& $Python @arguments
if ($LASTEXITCODE -ne 0) { throw 'Operation failed; read the reason above. Existing files are preserved.' }
Write-Host 'Done. Restart the game after changing Mods.'
