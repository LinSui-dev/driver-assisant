## ADDED Requirements
### Requirement: 搜索与键盘定位
应用 SHALL 显示可辨认的键盘焦点并保留文本检索。
#### Scenario: 键盘操作
- **WHEN** 用户聚焦搜索框或工具栏按钮
- **THEN** 显示明确边界，搜索仍触发原有筛选
### Requirement: 窄窗目录可读性
目录 SHALL 让设备名称和全部元数据可读。
#### Scenario: 窄窗
- **WHEN** 内容宽度为 520 像素
- **THEN** 设备列至少占可分配列宽的三分之一，表头和结果保持对应
