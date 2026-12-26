# 驱动助手 0.1.0 · x64 测试版

面向 Windows 10/11 x64。安装后从开始菜单打开，便携包请完整解压再运行 DriverAssistant.exe。两个入口使用同一功能和用户设置。默认关闭窗口后驻留，设置或托盘菜单可完全退出。默认不开机启动。升级或卸载前请完全退出。

安装向导中可输入或浏览选择当前用户可写的独立文件夹，也可沿用默认路径。

## 设备清单

“全选”勾选当前搜索和分类下的所有设备，保留隐藏项原有选择。“清空选择”取消全部勾选。全选不会自动安装驱动，匹配、备份和恢复仍按单台设备执行。

启动后读取本机在场 PnP 实例。设备正常指 Windows 未报告问题且有版本记录，不能据此判断驱动是否最新。悬停查看实例 ID。缺少记录时保留待确认状态。当前每次只处理一个勾选设备，筛选不会清除选择。断网时优先显示网络设备，先检查 Wi-Fi、网线和禁用状态。

## 获取驱动

自动匹配首批支持 Intel PCI 网卡。勾选后选择官网匹配，核对所选有线或无线包。官网变更、联网失败、硬件不匹配或签名校验不通过会停止。不会自动搜索第三方站点。当前采用固定校验目录，未实现所有厂商、所有型号或最新版本自动发现。

无网电脑可在另一台设备从以下厂商页面下载对应 ZIP，遵守 Intel 许可，使用 U 盘复制完整 ZIP 后点击导入网卡包。安装包不含驱动。其他版本需先更新受信目录。

- [无线网卡 24.90.0](https://www.intel.com/content/www/us/en/download/18231/intel-proset-wireless-software-and-wi-fi-drivers-for-it-administrators.html) · WiFi-24.90.0-Driver64-Win10-Win11.zip
- [有线网卡 31.4](https://www.intel.com/content/www/us/en/download/15084/intel-ethernet-adapter-complete-driver-pack.html) · Release_31_4.zip，约 1.47 GB

## 备份与恢复

管理员确认后导出可备份的第三方驱动至 %ProgramFiles%\DriverAssistantBackups。内置驱动无法导出时停止替换。首次安装没有旧包。选择同一设备并点击恢复，可逐个查看本机备份。需要重启时请手动重启再打开程序复检。卸载保留备份、设置与下载缓存，缓存位于 %LOCALAPPDATA%\DriverAssistant。请在隔离测试机验证安装和恢复后再用于生产设备。

## 构建与验证

使用 .NET 11 SDK，运行 dotnet build DriverAssistant.slnx 和 dotnet test tests/DriverAssistant.Tests。设置 DA_WIFI 和 DA_WIRED 为上述两个包的绝对路径可运行真实包测试。执行 scripts/Package-DriverAssistant.ps1 生成 dist 目录。
