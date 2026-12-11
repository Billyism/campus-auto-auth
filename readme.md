# 校园网自动认证

Windows 托盘常驻的校园网（锐捷 ePortal）自动认证工具。连上校园 WiFi 就自动登录，掉线自动重试，无需手动打开浏览器点认证页。

认证核心流程移植自本项目早期的 `../ruijie-auth.ps1` 脚本版本，改为原生托盘程序后不再需要计划任务和弹窗。

## 特性

- **托盘常驻，无主窗口**：占用约 33 MB 内存，exe 本体仅 26 KB
- **账号密码在程序内配置**：首次运行自动弹设置窗口，不写死在代码里，配置文件在 `%APPDATA%\RuijieAuth\config.ini`
- **网络变化即时触发**：连上 WiFi、IP 变动、掉线恢复，2 秒内自动认证
- **检查间隔可配**：默认 10 分钟，设置窗口里可选 1 / 5 / 10 / 30 分钟，也可自填 1-1440 之间任意值
- **204 探针判在线**：用国内连通性检测地址判断是否真的通网，已在线不做多余动作
- **日志自动截断**：超过 200KB 只保留最近 200 行，不会无限膨胀
- **零依赖**：.NET Framework 4.x（Win10/11 自带），用系统自带 `csc.exe` 编译，不需要装 SDK

## 安装

从 [Releases](../../releases) 下载 `RuijieAuth-Setup-x.y.z.exe`，双击安装即可。

- 用户级安装，装到 `%LOCALAPPDATA%\Programs\RuijieAuth`，**不需要管理员权限**
- 首次启动会弹「账号设置」窗口，填自己的学号和密码
- 安装包不含任何人的账号信息，可自由分发

## 使用

右键托盘图标：

| 菜单项 | 作用 |
|---|---|
| 立即检测并认证 | 手动触发一次，双击图标同效 |
| 设置（账号 / 检查间隔）... | 改账号、密码、检查间隔，保存后立即生效 |
| 打开日志 | 用记事本打开运行日志 |
| 开机自启 | 写入 HKCU Run 项，登录自动启动 |
| 退出 | 完全退出程序 |

图标颜色：金色 = 正在检测，绿色 = 在线，红色 = 离线。

## 编译

需要 .NET Framework 4.x（Win10/11 自带）与 Inno Setup 6。

```bat
:: 编译 exe（生成 RuijieAuth.exe，并注入版本资源）
build.cmd

:: 编译安装包（生成 dist\RuijieAuth-Setup-x.y.z.exe）
"C:\Program Files (x86)\Inno Setup 6\ISCC.exe" setup.iss
```

`build.cmd` 分两步：先用系统自带 `csc.exe` 编译，再由 `add-versioninfo.ps1` 通过 `UpdateResource` 把 Win32 版本资源写进 exe。**这一步不能省**——`csc` 只写 .NET 程序集属性，不生成 Win32 版本资源，而资源管理器「详细信息」和任务管理器「启动-发布者」读的是后者，不写就是空白。

注意 `add-versioninfo.ps1` 必须保存为 **UTF-8 with BOM**，否则 Windows PowerShell 5.1 会按 ANSI 解析，中文参数变乱码导致语法错误。

改版本号：`RuijieAuth.cs` 的 `AssemblyVersion`/`AssemblyFileVersion` 与 `setup.iss` 的 `MyAppVersion` 保持一致。

## 配置项

配置文件 `%APPDATA%\RuijieAuth\config.ini`，程序每次检测都会重读，改完无需重启。参考 `config.ini.example`。

| 键 | 说明 |
|---|---|
| `userId` | 校园网账号（学号） |
| `password` | 校园网密码（明文存储，注意保护） |
| `intervalMinutes` | 兜底检测间隔，默认 10，范围 1-1440；也可在设置窗口里选 1/5/10/30 或自填 |
| `authHost` | ePortal 服务器地址 |
| `wlanAcName` / `ssid` / `nasIp` / `tType` | 认证参数，随学校网络配置变化 |
| `redirectUrl` | 认证成功后的跳转地址 |

当前默认参数对应华侨大学厦门校区。其他学校需要按自己学校认证页的实际参数修改。

## 注意

- 密码以明文保存在 config.ini 中，这是本工具的设计取舍（本地单机工具，加解密收益有限）。**不要把 config.ini 提交到任何仓库**，`.gitignore` 已排除。
- 程序不是锐捷官方产品，只是复刻了 ePortal 的登录请求流程。
- 仅在你自己的账号上使用，不要拿去做批量认证之类的操作。

## 隐私与脱敏说明

本仓库公开后不会包含任何人的凭据或身份信息，具体约定如下：

- **不含账号密码**：`config.ini` 被 `.gitignore` 排除，仓库里只有空模板 `config.ini.example`。提交前已扫描过全部 Git 历史，确认账号、密码从未被提交。
- **不含本机路径**：脚本一律使用 `%~dp0`、`%APPDATA%`、`{localappdata}` 等环境变量，不出现绝对路径与用户名。
- **不含第三方密钥**：项目早期 DDNS 相关的 API Key 与本项目无关，且从未进入本仓库。
- **提交作者身份**：提交作者统一为 `anny <Billyism@users.noreply.github.com>`，使用 GitHub 的 noreply 地址，不暴露真实邮箱。
- **默认 ePortal 参数**：`authHost` / `nasIp` 等是校园网门户的公开地址（同一网络内人人可见），不是凭据，保留为示例以便开箱可用；非本校用户需按自己学校修改。

如果你是使用者：你自己的 `config.ini` 里是**明文密码**，请勿提交到任何仓库、勿截图外发。

## 致谢

- `ChineseSimplified.isl` 为 Inno Setup 简体中文语言包，来自 [kira-96/Inno-Setup-Chinese-Simplified-Translation](https://github.com/kira-96/Inno-Setup-Chinese-Simplified-Translation)，版权归其作者所有。
- 编译链使用 Windows 自带的 .NET Framework `csc.exe` 与 [Inno Setup](https://jrsoftware.org/isinfo.php)，无其他第三方依赖。
## 许可

个人自用工具，未附许可协议。如需使用请自行评估风险。
