## ADDED Requirements
### Requirement: 版本一致
应用 SHALL 在程序、卸载信息和使用说明中使用一致的发行版本。
#### Scenario: 构建首个正式版
- **WHEN** 从发行提交构建 Windows x64 包
- **THEN** 程序和安装信息均显示 1.0.0，安装版与便携版均通过只读自检
