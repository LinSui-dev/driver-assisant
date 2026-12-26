## ADDED Requirements

### Requirement: 常驻设置
系统 SHALL 独立管理托盘与开机启动。

#### Scenario: 初始设置
- **WHEN** 首次安装或运行
- **THEN** 默认不开机自启，托盘驻留独立可调

#### Scenario: 关闭窗口
- **WHEN** 用户关闭主窗口
- **THEN** 默认驻留托盘，设置关闭驻留后退出，并始终提供完全退出操作
