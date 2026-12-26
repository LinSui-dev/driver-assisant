## ADDED Requirements

### Requirement: 用户控制和备份
系统 SHALL 仅执行用户确认的修复，在替换前备份并支持恢复。

#### Scenario: 替换驱动
- **WHEN** 用户确认选中设备
- **THEN** 跳过未选项，备份失败时暂停替换，成功安装后复查状态
