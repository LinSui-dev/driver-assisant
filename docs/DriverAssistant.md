# 驱动助手 0.2.2 · Windows x64 测试版

## 启动

在项目目录打开 `dist\DriverAssistant\DriverAssistant.exe` 即可运行。请保留同目录文件。便携 ZIP 需完整解压，安装 EXE 可以选择独立目录。默认关闭后进入托盘，开机启动默认关闭，可在设置中分别修改。升级或卸载前请完全退出。

## 查看与选择

本机设备会先显示，随后在联网时查询 Windows Update。查询失败和没有匹配结果分开显示。双击合并行或使用小箭头展开实例，双击单行查看设备 ID、版本及来源。点击类别表头或进入设置即可切换中英文。

表头复选框只改变当前筛选范围。部分选择时显示横杠，组内可逐个勾选。隐藏选择保留，使用“更多 → 取消全部勾选”清空。状态正常只表示当前未发现设备问题。

## 获取驱动

所有设备都参与硬件 ID 匹配。依次考虑可识别的整机厂商候选、Intel 受信目录和其他 Windows Update 候选。只有 Intel 部分网卡支持直接从厂商下载，其他厂商的自动获取依赖微软分发，无法保证任何型号均有适用更新。“更多”中可分别打开设备官方支持页、整机厂商支持页或按硬件 ID 搜索微软目录。整机入口不依赖勾选，设备入口以单个勾选项为先，多选时使用当前行。设备厂商未知时回退到微软目录。

“版本相同”表示匹配的目录版本与本机相同。“无推送”表示本次 Windows Update 未返回可匹配的记录且内置目录未命中，不代表所有厂商网站均无更新。双击设备可查看匹配来源和跳过原因。

勾选后点击“安装所选驱动”，先检查各项版本及跳过原因，再确认。下载量按包去重估计。Intel 下载显示速度，Windows Update 由系统处理，应用按包显示进度。处理时可能多次请求管理员确认。固件、禁用设备、不可验证版本和备份失败的项目不会自动安装。微软更新涉及其他未选实例时需一并确认，否则跳过。

断网请先检查网线、Wi-Fi 和禁用状态。选择单台网卡，使用“更多 → 导入驱动包”选择下列完整 ZIP。驱动文件未附在软件中，需事先从官网下载。

- [无线网卡 24.90.0](https://www.intel.com/content/www/us/en/download/18231/intel-proset-wireless-software-and-wi-fi-drivers-for-it-administrators.html) · WiFi-24.90.0-Driver64-Win10-Win11.zip
- [有线网卡 31.4](https://www.intel.com/content/www/us/en/download/15084/intel-ethernet-adapter-complete-driver-pack.html) · Release_31_4.zip，约 1.47 GB

## 主动查找驱动包

勾选一台或多台设备，点击“查找驱动包 → 开始搜索”。搜索会向微软目录提交公开型号 ID，包括子系统或硬件修订号。建议优先搜索缺失或异常设备。支持常见 PCI、USB、HID、HDAUDIO、INTELAUDIO 以及部分 ACPI 和蓝牙标识。虚拟设备或系统内置组件不一定有独立包。

每组依次尝试最多三个型号搜索词，每词检查目录首屏中最多六条系统相符的记录。核对 x64 和硬件 ID，最多展示三个候选。点击“微软详情”核对后，可点击“下载所选包”保存到新文件。只接受微软指定域名单个 CAB，校验文件大小及 SHA-256。查询可取消，结果在重新扫描前保留在主表。未命中不代表厂商没有其他驱动。

此功能不自动安装 CAB，下载摘要不能替代安装前的数字签名和适用性验证。请勿将 CAB 当成 Intel ZIP 导入。

## 备份与恢复

管理员确认后导出可备份的第三方驱动至 %ProgramFiles%\DriverAssistantBackups。内置驱动无法导出时停止替换。首次安装没有旧包。选择同一设备并点击“备份与恢复 → 恢复单台设备”，可逐个查看本机备份。需要重启时请手动重启再打开程序复检。卸载保留备份、设置与下载缓存，缓存位于 %LOCALAPPDATA%\DriverAssistant。请在隔离测试机验证安装和恢复后再用于生产设备。

## 构建与验证

使用 .NET 11 SDK，运行 dotnet build DriverAssistant.slnx 和 dotnet test tests/DriverAssistant.Tests。设置 DA_WIFI 和 DA_WIRED 为上述两个包的绝对路径可运行真实包测试。另设 DA_LIVE=1 可运行 Windows Update 只读查询。执行 scripts/Package-DriverAssistant.ps1 生成 dist 目录。
