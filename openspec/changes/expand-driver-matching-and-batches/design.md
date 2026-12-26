## Context

仅支持两种 Intel 包不能覆盖全机。

## Goals / Non-Goals

官方匹配和批量处理。不静默修改驱动。

## Decisions

全设备参与，按硬件 ID 使用官网目录和 Windows Update Agent 获取多厂商候选。匹配时不安装，保留手工官方入口。批次逐包处理并核对影响实例。

## Risks / Trade-offs

微软服务可能被策略禁用。未知或不可靠候选不强制安装。
