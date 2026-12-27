## Why
正常平台附属设备过多。自动更新与手动目录分离，缺驱动时也需要手动找包，过长的检索键可能挤掉通用型号。
## What Changes
优先处理问题码 28，联网自动补查目录，复用结果。精简正常附属设备。取消客户端固定搜索间隔，保留服务端限流处理。
## Capabilities
### Modified Capabilities
- driver-device-filtering
## Impact
联网时会向微软目录提交安全型号键及 Windows 大版本。候选仅供手动核对下载，安装流程不变。
