## ADDED Requirements

### Requirement: 全选
客户端 SHALL 支持勾选当前结果。
#### Scenario: 过滤后全选
- **WHEN** 点击全选
- **THEN** 所有筛选结果均勾选，隐藏记录不变，清空选择可取消全部

### Requirement: 安装位置
向导 SHALL 支持更改安装目录。
#### Scenario: 自定义路径
- **WHEN** 用户输入或浏览选择目录
- **THEN** 程序和卸载器写入所选位置
