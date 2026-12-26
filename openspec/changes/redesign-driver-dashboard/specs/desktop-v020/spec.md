## ADDED Requirements

### Requirement: 桌面体验 1
系统 SHALL 窗口与安装向导适配高 DPI，应用、托盘、安装及卸载统一多尺寸图标。

#### Scenario: 桌面操作 1
- **WHEN** 用户在笔记本上运行安装器或应用
- **THEN** 窗口不超出工作区，图标一致

### Requirement: 桌面体验 2
系统 SHALL 重复设备可展开，异常汇总，类别中英文可切换并持久化。

#### Scenario: 桌面操作 2
- **WHEN** 存在多个同型号设备
- **THEN** 默认合并，展开可单独勾选，切换语言保留选择

### Requirement: 桌面体验 3
系统 SHALL 表头三态选择作用于筛选结果，精简工具栏，增加详情、统计和底部操作区并测试。

#### Scenario: 桌面操作 3
- **WHEN** 用户筛选并点击全选框
- **THEN** 只改变可见实例且不自动安装
