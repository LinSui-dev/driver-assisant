## ADDED Requirements

### Requirement: 目录搜索
系统 SHALL 允许对选中设备按型号跨品牌搜索，无需 Windows Update 主动推送。
#### Scenario: 多设备
- **WHEN** 用户请求检索
- **THEN** 去重硬件标识，显示匹配、无结果或失败，不上传设备实例或序列号

### Requirement: 下载
系统 SHALL 在用户选定后下载并验证官方文件。
#### Scenario: 同版和旧版
- **WHEN** 存在可匹配的同版或旧版驱动
- **THEN** 明确比较版本，允许另存，不自动安装或降级
