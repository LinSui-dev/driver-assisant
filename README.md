# 驱动助手

驱动助手是一款简体中文的 Windows 桌面工具，用于查看电脑上的硬件、排查驱动问题，并在用户确认后备份、安装或恢复驱动。打开程序即可离线扫描，无需先连接网络。

**0.2.3 测试版**面向 Windows 10 / 11 x64。全机扫描会查询 Windows Update 提供的多厂商驱动，Intel 部分有线、无线网卡还可直接使用厂商目录。具体可下载的型号受硬件 ID、系统适用性和官方分发范围限制。

查找驱动包前会预览可检索型号和跳过原因。系统管理的正常处理器无需单独下载。混合选择仅查询符合条件的型号，可单独重试失败项。

## 第一次使用

1. 打包后直接运行 `dist\DriverAssistant\DriverAssistant.exe`。也可完整解压便携 ZIP 后打开主程序，或使用安装向导选择目录。不要单独移动 EXE。
2. 本机设备先显示，随后后台查询官方候选。双击同型号分组展开各实例，双击设备查看硬件 ID 和来源。点击类别表头切换中英文。
3. 默认显示“驱动设备”，在顶栏切换“全部设备”查看系统实例。切回后取消范围外的选择。使用搜索和状态筛选。表头复选框作用于当前结果，其他已选设备保留。点击“更多 → 取消全部勾选”清空。
4. 点击“安装所选驱动”查看版本、预计下载量和跳过原因。确认后按包执行，可能需要多次授权。涉及未选设备的微软更新、固件、无法验证版本或备份失败的项目会跳过或停止。

正常状态不能证明驱动是最新版本。Windows Update 由系统负责分发与验证，“更多”可分别打开设备支持页、整机厂商支持页和微软目录。无推送不等于驱动已是最新版。应用默认驻留托盘、不开机自启，可从设置分别修改。

## 没有更新推送时怎样查找驱动？

勾选设备，点击“查找驱动包 → 开始搜索”。程序按型号查询微软更新目录，不发送设备实例路径或整机序列号。按设备型号、子系统、系统发行版和架构筛选候选。点击“微软详情”核对后，选择“下载所选包”另存 CAB。目录有包不代表适合升级，下载不会触发安装。

## 离线修复网卡

在可联网的电脑上从 Intel 官网下载下表中的完整 ZIP，复制到目标电脑后直接导入，无需解压。安装包和便携包都不附带驱动。

| 类型 | 受支持的官方文件 |
| --- | --- |
| [Intel 无线网卡](https://www.intel.com/content/www/us/en/download/18231/intel-proset-wireless-software-and-wi-fi-drivers-for-it-administrators.html) | `WiFi-24.90.0-Driver64-Win10-Win11.zip` |
| [Intel 有线网卡](https://www.intel.com/content/www/us/en/download/15084/intel-ethernet-adapter-complete-driver-pack.html) | `Release_31_4.zip`，约 1.47 GB |

导入上述 Intel 包时，程序核对包的 SHA-512、驱动目录签名、硬件 ID 和系统适用范围。官网更新版本后，新文件需要先加入受信目录。校验失败时停止处理，不从第三方站点下载替代包。

## 备份和恢复

替换前，程序请求管理员权限并导出当前可备份的第三方驱动。备份位于 `%ProgramFiles%\DriverAssistantBackups`。导出失败时暂停替换。首次安装缺失的驱动时可能没有旧包可备份。

要回退驱动，选中原设备并点击“恢复”，核对备份版本后确认。若 Windows 要求重启，请重启后再次打开程序复检。卸载程序会保留本机备份。

## 从源码构建

在 Windows x64 上安装 [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0)，使用 PowerShell 在仓库根目录执行以下命令。

```powershell
dotnet build DriverAssistant.slnx
dotnet run --project src/DriverAssistant
```

### 测试

```powershell
dotnet test tests/DriverAssistant.Tests
```

测试会读取本机设备信息，不执行驱动安装。若要同时验证真实 Intel 包，请将环境变量 `DA_WIFI` 和 `DA_WIRED` 分别设为上述两个 ZIP 的绝对路径。缺少文件路径时，两个真实包测试会跳过。设置 `DA_LIVE=1` 可额外执行 Windows Update 只读测试。

### 打包

```powershell
.\scripts\Package-DriverAssistant.ps1
.\scripts\Test-DriverAssistantPackages.ps1
```

首次打包需要联网获取构建依赖和 NSIS，并使用支持解压 7z 的 `tar.exe`。脚本在 `dist` 生成安装 EXE、便携 ZIP 和 `SHA256SUMS.txt`。测试脚本在临时目录检查直接运行目录、安装包与便携包的文件和只读扫描，不注册开始菜单快捷方式或卸载项。

## 验证范围

已在 Windows 11 x64 上验证设备枚举、界面筛选、两款 Intel 包的匹配和签名校验，Windows Update 只读查询、同包选择边界及自定义路径解包。Windows 10、真实断网、驱动替换与恢复、重启复检仍需在隔离测试机上验收。当前生成的 EXE 未做发行签名。

更多信息见[使用说明](docs/DriverAssistant.md)、[阶段验收记录](docs/驱动助手阶段验收.md)和 [OpenSpec 变更](openspec/changes)。

## 许可

项目使用 [MIT 许可证](LICENSE)。厂商驱动包遵循各自的许可条款。
