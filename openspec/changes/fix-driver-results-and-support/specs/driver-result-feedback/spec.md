## ADDED Requirements

### Requirement: 匹配解释
客户端 SHALL 区分同版、旧版、无结果、无 ID、查询异常、固件及状态限制。
#### Scenario: 版本相同
- **WHEN** 本地版本等于已匹配目录版本且设备正常
- **THEN** 告知用户已匹配同版本，不生成安装操作

### Requirement: 分开支持页
客户端 SHALL 提供独立的设备、整机和微软目录入口。
#### Scenario: Acer 电脑上的网卡
- **WHEN** 用户查看设备厂商支持
- **THEN** 打开对应网卡支持资源，不跳往整机首页
