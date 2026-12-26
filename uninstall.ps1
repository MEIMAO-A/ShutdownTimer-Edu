# ShutdownTimer 卸载脚本（当前用户）
$ErrorActionPreference = 'Stop'
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\ShutdownTimer'

Get-Process -Name 'ShutdownTimer' -ErrorAction SilentlyContinue | ForEach-Object { try { $_.Kill() } catch { } }
Start-Sleep -Milliseconds 500

# 删除快捷方式
foreach ($p in @(
    (Join-Path ([Environment]::GetFolderPath('Desktop')) 'ShutdownTimer.lnk'),
    (Join-Path (Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs') 'ShutdownTimer.lnk'))) {
    if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Force }
}

# 删除卸载注册表项
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\ShutdownTimer'
if (Test-Path $uninstallKey) { Remove-Item $uninstallKey -Recurse -Force }

if (Test-Path -LiteralPath $installDir) {
    Remove-Item -LiteralPath $installDir -Recurse -Force
}
Write-Host 'ShutdownTimer 已卸载。'
