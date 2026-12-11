# 校园网自动认证

Windows 托盘常驻的校园网（锐捷 ePortal）自动认证工具。连上校园 WiFi 就自动登录，掉线自动重试，不用再手动打开浏览器点认证页。

[![最新版本](https://img.shields.io/github/v/release/Billyism/campus-auto-auth?style=flat-square&color=2ea44f&label=release)](https://github.com/Billyism/campus-auto-auth/releases/latest)
[![平台](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078d6?style=flat-square)](https://github.com/Billyism/campus-auto-auth/releases/latest)
[![运行时](https://img.shields.io/badge/.NET%20Framework-4.x-512bd4?style=flat-square)](https://dotnet.microsoft.com/download/dotnet-framework)
[![体积](https://img.shields.io/badge/setup-2.0%20MB-lightgrey?style=flat-square)](https://github.com/Billyism/campus-auto-auth/releases/latest)

## 下载

**[⬇ 下载最新安装包](https://github.com/Billyism/campus-auto-auth/releases/latest)**

| 项目 | 说明 |
|---|---|
| 文件名 | `RuijieAuth-Setup-1.5.1.exe` |
| 版本 | v1.5.1 |
| 大小 | 2047158 字节（约 2.0 MB） |
| SHA256 | `08D1D63EC86697CF35994D6B9A0250F8F84D8901D169DBC2C104B41BD1A6707D` |
| 安装方式 | 用户级安装，**不需要管理员权限** |

下载后可自行校验完整性：

```powershell
Get-FileHash .\RuijieAuth-Setup-1.5.1.exe -Algorithm SHA256
```

## 特性

| 特性 | 说明 |
|---|---|
| 托盘常驻 | 无主窗口，内存约 33 MB，exe 本体 26 KB |
| 账号在程序内配置 | 首次运行弹设置窗口，不写死在代码里 |
| 网络变化即时触发 | 连上 WiFi、IP 变动、掉线恢复，2 秒内自动认证 |
| 检查间隔可配 | 默认 10 分钟，可选 1 / 5 / 10 / 30，或自填 1-1440 任意值 |
| 判在线才跳过 | 用国内连通性检测地址判断是否真的通网，已在线不做多余动作 |
| 日志自动截断 | 超过 200 KB 只保留最近 200 行，长期运行不会膨胀 |
| 零第三方依赖 | 只需系统自带的 .NET Framework 4.x |

## 系统要求

- Windows 10 / 11（x64）
- .NET Framework 4.x（系统自带，无需单独安装）
- 校园网为锐捷 ePortal 认证方式

## 使用

安装后从开始菜单或桌面快捷方式启动，程序进入托盘。右键托盘图标：

| 菜单项 | 作用 |
|---|---|
| 立即检测并认证 | 手动触发一次，双击图标同效 |
| 设置（账号 / 检查间隔）... | 修改账号、密码、检查间隔，保存后立即生效，无需重启 |
| 打开日志 | 用记事本打开运行日志 |
| 开机自启 | 写入 `HKCU\...\Run`，登录后自动启动 |
| 退出 | 完全退出程序 |

托盘图标颜色代表状态：**金色** = 正在检测，**绿色** = 在线，**红色** = 离线。

程序为单实例运行，重复启动会提示"已在运行"，不会开出第二个进程。

## 配置

配置文件位于 `%APPDATA%\RuijieAuth\config.ini`，日志 `ruijie-auth.log` 在同目录。程序每次检测都会重读配置，手改后立即生效，无需重启。仓库内附空模板 `config.ini.example`。

| 键 | 说明 |
|---|---|
| `userId` | 校园网账号（学号） |
| `password` | 校园网密码 |
| `intervalMinutes` | 兜底检测间隔，默认 10，范围 1-1440 |
| `authHost` | ePortal 服务器地址 |
| `wlanAcName` / `ssid` / `nasIp` / `tType` | 认证参数，随学校网络配置变化 |
| `redirectUrl` | 认证成功后的跳转地址 |

默认参数对应华侨大学厦门校区。其他学校需按本校认证页的实际参数修改后三项。

密码以明文保存在 `config.ini`，这是本地单机工具的设计取舍；该文件已在 `.gitignore` 中排除，请勿提交到任何仓库或截图外发。

## 编译

需要 .NET Framework 4.x 与 [Inno Setup 6](https://jrsoftware.org/isinfo.php)。

```bat
:: 编译 exe，生成 RuijieAuth.exe（含 Win32 版本资源）
build.cmd

:: 编译安装包，生成 dist\RuijieAuth-Setup-x.y.z.exe
"C:\Program Files (x86)\Inno Setup 6\ISCC.exe" setup.iss
```

`build.cmd` 分两步：先用系统自带 `csc.exe` 编译，再由 `add-versioninfo.ps1` 通过 `UpdateResource` 写入 Win32 版本资源。后者不能省——`csc` 只写 .NET 程序集属性，而资源管理器「详细信息」和任务管理器读取的是 Win32 版本资源。该脚本需保存为 UTF-8 with BOM。

改版本号需三处同步：`RuijieAuth.cs` 的 `AssemblyVersion` / `AssemblyFileVersion`、`add-versioninfo.ps1` 的 `$Version`、`setup.iss` 的 `MyAppVersion`。

## 常见问题

**托盘里看不到图标**：Windows 11 默认把新图标折叠进「^」，点开即可看到，也可拖到任务栏常驻区。

**杀毒软件提示未知发布者**：程序未做代码签名，属正常现象，选择放行即可。

**开机不自动启动**：托盘右键勾选「开机自启」，或在安装器最后一页勾选随系统启动。

## 许可

个人自用工具，未附许可协议，使用前请自行评估风险。非锐捷官方产品，仅复刻 ePortal 的登录请求流程，请仅用于本人账号。

`ChineseSimplified.isl` 为 Inno Setup 简体中文语言包，版权归 [kira-96/Inno-Setup-Chinese-Simplified-Translation](https://github.com/kira-96/Inno-Setup-Chinese-Simplified-Translation) 作者所有。
