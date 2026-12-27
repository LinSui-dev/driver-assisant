## Why
单个详情页异常会使整个型号丢失已验证结果，主表不说明失败阶段。
## What Changes
隔离请求异常，保留有效候选，提供失败阶段与重试提示。
## Capabilities
### Modified Capabilities
- driver-device-filtering
## Impact
仅目录检索、显示和测试，不更改安装、平台或硬件校验。
