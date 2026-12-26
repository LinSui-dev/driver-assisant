## ADDED Requirements

### Requirement: 完整设备清单
系统 SHALL 在联网前列出所有在场设备的驱动状态，保留各实例。

#### Scenario: 无驱动记录
- **WHEN** 设备没有匹配的驱动行
- **THEN** 保留设备并结合问题码区分缺失与未知，禁用设备单独标记
