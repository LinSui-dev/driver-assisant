# 驱动助手

驱动助手是一款简体中文的 Windows 桌面工具，用于查看电脑上的硬件、排查驱动问题，并在用户确认后备份、安装或恢复驱动。打开程序即可离线扫描，无需先连接网络。

**0.1.0 测试版**面向 Windows 10 / 11 x64。设备扫描覆盖当前在场的即插即用设备。自动匹配目前只支持部分 Intel PCI 网卡，具体型号以驱动包中的硬件 ID 和 Windows 兼容性检查为准。

## 第一次使用

1. 运行 `DriverAssistant-Setup-x64.exe`，选择当前用户可写的独立安装目录。也可完整解压 `DriverAssistant-Portable-x64.zip` 后运行 `DriverAssistant.exe`。
2. 等待本机扫描完成。选择“需关注”查看缺少驱动、已禁用、待确认或异常的设备。悬停可查看设备实例和硬件 ID。
3. 用设备名、厂商或硬件 ID 搜索。“全选”只勾选当前结果，保留已隐藏的选择。“清空选择”取消全部勾选。
4. 需要处理某个设备时，只勾选这一项。联网时点击“官网匹配”，断网时点击“导入网卡包”。核对设备、当前版本和候选版本后再确认。

“正常”表示 Windows 没有报告问题且能读取版本信息，不能据此判断驱动是否最新。断网时程序会优先提示网卡状态，请同时检查网线、Wi-Fi 和设备是否被禁用。

关闭窗口后默认驻留托盘，默认不开机自启。可在“设置”中分别调整，或从托盘菜单完全退出。

## 离线修复网卡

在可联网的电脑上从 Intel 官网下载下表中的完整 ZIP，复制到目标电脑后直接导入，无需解压。安装包和便携包都不附带驱动。

| 类型 | 受支持的官方文件 |
| --- | --- |
| [Intel 无线网卡](https://www.intel.com/content/www/us/en/download/18231/intel-proset-wireless-software-and-wi-fi-drivers-for-it-administrators.html) | `WiFi-24.90.0-Driver64-Win10-Win11.zip` |
| [Intel 有线网卡](https://www.intel.com/content/www/us/en/download/15084/intel-ethernet-adapter-complete-driver-pack.html) | `Release_31_4.zip`，约 1.47 GB |

程序核对包的 SHA-512、驱动目录签名、硬件 ID 和系统适用范围。官网更新版本后，新文件需要先加入受信目录。校验失败时停止处理，不从第三方站点下载替代包。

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

测试会读取本机设备信息，不执行驱动安装。若要同时验证真实 Intel 包，请将环境变量 `DA_WIFI` 和 `DA_WIRED` 分别设为上述两个 ZIP 的绝对路径。缺少文件路径时，两个真实包测试会跳过。

### 打包

```powershell
.\scripts\Package-DriverAssistant.ps1
.\scripts\Test-DriverAssistantPackages.ps1
```

首次打包需要联网获取构建依赖和 NSIS，并使用支持解压 7z 的 `tar.exe`。脚本在 `dist` 生成安装 EXE、便携 ZIP 和 `SHA256SUMS.txt`。测试脚本在临时目录检查两种交付形式的文件和只读扫描，不注册开始菜单快捷方式或卸载项。

## 验证范围

已在 Windows 11 x64 上验证设备枚举、界面筛选、两款 Intel 包的匹配和签名校验，以及自定义路径解包。Windows 10、真实断网、驱动替换与恢复、重启复检仍需在隔离测试机上验收。当前生成的 EXE 未做发行签名。

更多信息见[使用说明](docs/DriverAssistant.md)、[阶段验收记录](docs/驱动助手阶段验收.md)和 [OpenSpec 变更](openspec/changes)。

## 许可

项目使用 [MIT 许可证](LICENSE)。厂商驱动包遵循各自的许可条款。
