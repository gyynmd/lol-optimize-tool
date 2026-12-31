# LOL 优化清理工具（英雄联盟国服）

一个带图形界面的 Windows 小工具，用于清理英雄联盟国服客户端里附带的若干非核心组件。灵感来自社区流传的清理批处理，本仓库提供用 C# / WinForms 重写的版本，并增加了自动检测游戏目录、手动选择目录和管理员权限运行功能。

> 本工具会永久删除游戏目录内的部分文件，并且会删除 `C:\Program Files (x86)\yxq_nethelper`（如果存在）。使用前请先阅读“注意事项”。

## 功能

- **自动检测安装目录**：优先从注册表 `HKCU\Software\Tencent\LOL` 的 `InstallPath` / `setup` 读取，同时从卸载项、正在运行的客户端和常见安装路径查找。
- **手动选择目录**：点击“浏览...”重新选择游戏根目录；如果不小心选了 `LeagueClient` 子文件夹，会自动修正到上一级目录。
- **管理员权限运行**：程序已内嵌 `requireAdministrator` 清单，双击时会弹出 UAC 提示。
- **执行前确认**：列出即将删除的内容，二次确认后才开始。
- **运行状态检查**：检测到英雄联盟客户端或启动器仍在运行时会提示先退出。
- **结果反馈**：每个步骤的删除数量、跳过项和错误都会显示在窗口下方。

## 下载

请从 [Releases](https://github.com/gyynmd/lol-optimize-tool/releases) 页面下载最新的 `LOL_Optimize.exe`。

- v1.0.1
- 系统要求：Windows 10 / 11
- 运行依赖：.NET Framework 4.x（Windows 10/11 自带）
- SHA256：`b87c414897855e8976f0721e14f63400767165d3f854694f629e2443eefd5269`

## 使用

1. 完全退出英雄联盟客户端和启动器。
2. 双击 `LOL_Optimize.exe`，在 UAC 提示中点击“是”。
3. 确认窗口里自动检测到的游戏目录；如果不正确，点击“浏览...”手动选择游戏根目录（包含 `LeagueClient`、`Cross` 等文件夹的目录）。
4. 点击“开始清理”，在确认框中点击“是”。
5. 查看窗口下方显示的清理结果。

## 清理内容

下表路径均相对于英雄联盟游戏根目录：

| 步骤 | 路径 | 操作 |
| --- | --- | --- |
| 1 | `Cross\` | 清空文件夹内容（保留 `Cross` 空文件夹） |
| 2 | `LeagueClient\FeedBack\FeedBack.exe` | 替换为 0 字节文件 |
| 3 | `LeagueClient\NetworkAssist\` | 清空文件夹内容（保留 `NetworkAssist` 空文件夹） |
| 4 | `C:\Program Files (x86)\yxq_nethelper` | 删除整个文件夹（如果存在） |
| 5 | `WeGameLauncher\` | 删除整个文件夹（如果存在） |

说明：

- 游戏目录不会被删除。
- 不修改 ACE、Riot Client、LeagueClient 核心文件。
- 不写入注册表、服务或系统设置，只读取注册表用于定位游戏目录。

## 自动检测顺序

1. 正在运行的 `LeagueClient` 等进程所在目录。
2. 注册表 `HKCU\Software\Tencent\LOL` 的 `InstallPath` 和 `setup`。
3. 注册表 `HKLM\SOFTWARE\WOW6432Node\Tencent\LOL`。
4. Windows 卸载项中名称包含“英雄联盟”或“League of Legends”的条目。
5. 各固定磁盘上的常见安装路径。
6. 以上都失败时，由用户点击“浏览...”手动选择。

## 注意事项

- 删除是**永久的**，不会进入回收站，也没有自动备份。
- 游戏更新或客户端校验后，这些文件可能会被重新下载。
- 删除客户端附加组件可能影响客户端内的部分功能（如反馈、活动、助手等），具体取决于当前游戏版本。
- 请确认选中的是英雄联盟游戏根目录，而不是 `LeagueClient`、`Game` 等子目录；程序会校验，但用户仍需自行承担误删其他目录的风险。
- 本工具只适用于腾讯国服客户端。
- 仅用于学习交流，使用风险自负。

## 更新日志

- **v1.0.1**：修复把工具本身放在游戏目录里运行时，被自己误判为“英雄联盟相关进程”导致无法执行的问题；检测运行中进程时会先排除自身。
- **v1.0.0**：首个版本。

## 构建

环境要求：Windows 10/11、.NET Framework 4.x（使用系统自带的 `csc.exe`）。

```powershell
Set-ExecutionPolicy Bypass -Scope Process
.\build.ps1
```

输出：`bin\LOL_Optimize.exe`

编译命令使用 `/platform:anycpu`，并嵌入 `app.manifest` 来要求管理员权限。

## 项目结构

| 文件 | 说明 |
| --- | --- |
| `Program.cs` | 主程序源码（WinForms） |
| `app.manifest` | 要求管理员权限的应用程序清单 |
| `build.ps1` | 构建脚本 |
| `.gitignore` | 忽略构建产物和临时文件 |
| `README.md` | 本说明 |
