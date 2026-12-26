## ADDED Requirements

### Requirement: 0.2.0 交付 1
系统 SHALL 更新版本、说明和打包脚本，提供可直接运行的 EXE。

#### Scenario: 运行发行程序 1
- **WHEN** 用户打开交付目录
- **THEN** 直接运行主程序无需安装

### Requirement: 0.2.0 交付 2
系统 SHALL 验证构建、测试、OpenSpec、两种交付和直接扫描，记录未验证范围。

#### Scenario: 运行发行程序 2
- **WHEN** 运行交付验证
- **THEN** 分别记录哈希、扫描结果和测试边界
