# ShutdownTimer 安装脚本（当前用户，无需管理员）
# 用法：把本脚本放在 ShutdownTimer 发布目录（ShutdownTimer.exe 所在目录）里，右键「使用 PowerShell 运行」
param([string]$Source = $PSScriptRoot)

$ErrorActionPreference = 'Stop'
$exeName = 'ShutdownTimer.exe'
$sourceExe = Join-Path $Source $exeName
if (-not (Test-Path -LiteralPath $sourceExe)) {
    Write-Host "未找到 $exeName。请把本脚本放在解压后的发布目录中运行。" -ForegroundColor Red
    exit 1
}

$installDir = Join-Path $env:LOCALAPPDATA 'Programs\ShutdownTimer'

Write-Host "正在安装 ShutdownTimer 到 $installDir ..."
# 关闭正在运行的实例
Get-Process -Name 'ShutdownTimer' -ErrorAction SilentlyContinue | ForEach-Object { try { $_.CloseMainWindow() | Out-Null } catch { } }
Start-Sleep -Milliseconds 500

if (-not (Test-Path -LiteralPath $installDir)) { New-Item -ItemType Directory -Path $installDir -Force | Out-Null }

# 复制除脚本本身以外的所有文件
Get-ChildItem -LiteralPath $Source -Force | Where-Object { $_.Name -ne 'install.ps1' -and $_.Name -ne 'uninstall.ps1' } | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination $installDir -Recurse -Force
}
$uninstaller = Join-Path $Source 'uninstall.ps1'
if (Test-Path -LiteralPath $uninstaller) { Copy-Item -LiteralPath $uninstaller -Destination (Join-Path $installDir 'uninstall.ps1') -Force }

# 创建快捷方式
$ws = New-Object -ComObject WScript.Shell
$shortcuts = @(
    (Join-Path ([Environment]::GetFolderPath('Desktop')) 'ShutdownTimer.lnk'),
    (Join-Path (Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs') 'ShutdownTimer.lnk')
)
foreach ($lnkPath in $shortcuts) {
    $lnk = $ws.CreateShortcut($lnkPath)
    $lnk.TargetPath = Join-Path $installDir $exeName
    $lnk.WorkingDirectory = $installDir
    $lnk.IconLocation = (Join-Path $installDir $exeName) + ',0'
    $lnk.Description = 'ShutdownTimer 定时关机 / 清理 / 文件保护（实验性）'
    $lnk.Save()
}

# 注册卸载信息（当前用户）
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\ShutdownTimer'
New-Item -Path $uninstallKey -Force | Out-Null
Set-ItemProperty -Path $uninstallKey -Name 'DisplayName' -Value 'ShutdownTimer'
Set-ItemProperty -Path $uninstallKey -Name 'InstallLocation' -Value $installDir
Set-ItemProperty -Path $uninstallKey -Name 'DisplayIcon' -Value (Join-Path $installDir $exeName)
Set-ItemProperty -Path $uninstallKey -Name 'UninstallString' -Value ('powershell.exe -NoProfile -ExecutionPolicy Bypass -File "' + (Join-Path $installDir 'uninstall.ps1') + '"')
Set-ItemProperty -Path $uninstallKey -Name 'NoModify' -Value 1 -Type DWord
Set-ItemProperty -Path $uninstallKey -Name 'NoRepair' -Value 1 -Type DWord

Write-Host ''
Write-Host '安装完成！' -ForegroundColor Green
Write-Host "  安装目录：$installDir"
Write-Host '  已创建桌面快捷方式和开始菜单快捷方式。'
