# 驱动助手

**v1.0.0 正式版 · Windows 10 / 11 x64 · 简体中文**

驱动助手用于检查电脑上的硬件、定位缺失或异常的驱动，并从 Windows Update、Microsoft Update Catalog 和受支持的 Intel 官方驱动包中查找可用驱动。离线也能扫描，联网后优先查找缺失驱动。安装和恢复均需用户确认。

## 下载与运行

| 下载 | 使用方式 |
| --- | --- |
| [安装版 EXE](https://github.com/LinSui-dev/driver-assisant/releases/download/v1.0.0/DriverAssistant-Setup-x64.exe) | 运行向导，可自行选择安装目录。安装应用时不会替换设备驱动。 |
| [便携版 ZIP](https://github.com/LinSui-dev/driver-assisant/releases/download/v1.0.0/DriverAssistant-Portable-x64.zip) | 完整解压后运行 `DriverAssistant.exe`，请保留同目录的其他文件。 |
| [SHA-256 校验清单](https://github.com/LinSui-dev/driver-assisant/releases/download/v1.0.0/SHA256SUMS.txt) | 用 PowerShell 的 `Get-FileHash` 核对下载文件。 |

两个版本均自带运行时，无需另装 .NET。当前 EXE 未做代码签名。升级前请先从系统托盘完全退出旧版。默认关闭窗口后驻留托盘，不随系统启动，可在设置中修改。

## 第一次扫描

1. 打开应用，先看“缺少驱动”和“需关注”的设备。顶栏显示全机统计，底栏显示当前筛选结果与勾选数量。
2. 默认的“驱动设备”范围省略正常的系统节点和辅助组件。切换到“全部设备”可查看完整清单。双击分组展开实例，双击实例查看硬件 ID、匹配来源和处理建议。
3. 选择设备后按下表操作。表头全选只影响当前筛选结果，普通搜索保留隐藏的勾选。从“全部设备”切回“驱动设备”会取消范围外的选择。
4. 确认安装前核对设备、版本、预计下载量及跳过原因。若同一更新涉及未选设备，程序会阻止该项操作，请切换到“全部设备”核查。

| 扫描结果 | 建议操作 |
| --- | --- |
| 缺少驱动 | 设备报告问题码 28。联网后优先按型号查找。缺少可靠型号标识时，请从“更多”打开整机厂商支持页。 |
| 可更新 | 点击“安装所选驱动”，核对安装计划并确认。固件不纳入普通驱动安装。 |
| 目录 N 个包 | 打开“查找驱动包”查看本次扫描的候选，在“微软详情”核对后可另存 CAB。目录候选不会直接安装。 |
| 无推送 / 目录未命中 | 当前来源未找到适用更新或候选。设备可能已正常工作，也可能需要厂商专用驱动。 |
| 目录查询失败 | 查看错误原因，在查找窗口重试失败项。遇到微软限流时，程序会等待并尝试续查。 |

## 查询来源与隐私

联网时程序会查询 Windows Update，并按需向微软更新目录发送公开硬件型号 ID（可能包含子系统及修订号）和 Windows 大版本。目录查询不发送设备实例路径或整机序列号。匹配会检查系统版本、架构和硬件 ID。不同机型的可用驱动取决于厂商发布范围，候选包的版本更高也不代表适合替换。

## 离线修复网卡

在可联网的电脑上从 Intel 官网下载下表中的完整 ZIP，复制到目标电脑后直接导入，无需解压。安装包和便携包都不附带驱动。

| 类型 | 受支持的官方文件 |
| --- | --- |
| [Intel 无线网卡](https://www.intel.com/content/www/us/en/download/18231/intel-proset-wireless-software-and-wi-fi-drivers-for-it-administrators.html) | `WiFi-24.90.0-Driver64-Win10-Win11.zip` |
| [Intel 有线网卡](https://www.intel.com/content/www/us/en/download/15084/intel-ethernet-adapter-complete-driver-pack.html) | `Release_31_4.zip`，约 1.47 GB |

导入上述 Intel 包时，程序核对包的 SHA-512、驱动目录签名、硬件 ID 和系统适用范围。官网更新版本后，新文件需要先加入受信目录。校验失败时停止处理，不从第三方站点下载替代包。

## 备份和恢复

替换前，程序请求管理员权限并导出当前可备份的第三方驱动。备份位于 `%ProgramFiles%\DriverAssistantBackups`。导出失败时暂停替换。首次安装缺失的驱动时可能没有旧包可备份。

要回退驱动，选中原设备并点击“备份与恢复 → 恢复单台设备”，核对备份版本后确认。若 Windows 要求重启，请重启后再次打开程序复检。卸载程序会保留本机备份。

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

测试会读取本机设备信息，不执行驱动安装。若要同时验证真实 Intel 包，请将环境变量 `DA_WIFI` 和 `DA_WIRED` 分别设为上述两个 ZIP 的绝对路径。缺少文件路径时，两个真实包测试会跳过。设置 `DA_LIVE=1` 可额外执行 Windows Update 只读查询及微软目录下载校验。设置 `DA_LOCAL_CATALOG=1` 会使用本机型号及模拟缺驱动设备执行真实目录检索。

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
