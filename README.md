# ShutdownTimer · 教育分支版（Edu）

MEIMAO-A 组织维护的 ShutdownTimer 教育分支版。自 `v1.3.0.0` 起，FolderGuard 的全部文件夹保护能力已内置到本程序，教育版同样完整包含，不再需要安装独立的 FolderGuard。

- 当前版本：`v1.3.0.0`（构建配置 `EducationBuild=true` / `-Edu`）
- 仓库：<https://github.com/MEIMAO-A/ShutdownTimer-Edu>
- 更新渠道：`Education`
- 原仓库 `MEIMAOA/ShutdownTimer-Edu` 的源码、标签和全部 27 个历史 Release（29 个资产）已迁移到本仓库；原仓库已取消归档并同步接收本版本的提交、标签与 Release，两处均可获取并构建最新教育版。

## 内置 FolderGuard

在左侧导航进入 **文件夹保护**，首次使用设置访问密码；已设置后再次管理需验证密码。包含：

- 全局访问密码（PQC：ML-KEM-768 + AES-256-GCM 封装的 PBKDF2 验证数据）；
- 受保护文件夹与嵌套受保护子文件夹的分级保护；
- 每个文件夹的单独访问密码；
- 按文件夹启用/解除 EFS + ACL 增强保护；
- 资源管理器全屏密码遮罩，错误密码或取消返回上一级；
- 录屏软件检测（OBS、Bandicam、ShareX 等）、保护范围扩大至上级目录及顶部提示；
- 保护状态、立即重新锁定、修改访问密码。

保护配置沿用 `%ProgramData%\FolderGuard\config.json` 的加密格式，升级前的旧 FolderGuard 配置可继续使用。安全边界与注意事项见程序内页面及正式版仓库 README。教育版与正式版的差异仍是教育/教室相关功能，文件夹保护本身三版全部包含、不做精简。

## 构建

```powershell
dotnet build Updater\Updater.csproj -c Release -p:Platform=x64
dotnet publish ShutdownTimer\ShutdownTimer.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o publish\edu
```

`ShutdownTimer.csproj` 默认 `EducationBuild=true`，程序集版本为 `1.3.0.0`。发布包命名为 `ShutdownTimer-Edu-v1.3.0.0-win-x64.zip`，保留 `publish\edu` 的根目录结构，包含 `ShutdownTimer.exe` 与 `Updater\ShutdownTimer.Updater.exe`。

## 更新与入口

- 程序内更新、关于页与资讯已指向 `MEIMAO-A` 下的 ShutdownTimer 仓库。
- 独立 FolderGuard 不再作为功能版本维护，仅保留检测/更新提示/下载并打开任一已安装 ShutdownTimer 的跳转版（见 `MEIMAO-A/FolderGuard`）。
