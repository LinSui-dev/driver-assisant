## Context

相同 CPU 实例重复出现，工具栏占用空间，小屏和高缩放下可读性不足。

## Goals / Non-Goals

桌面体验。不静默修改驱动。

## Decisions

按名称、类别、驱动包、厂商和版本分组，保留实例状态。界面以逻辑像素布局，NSIS 声明 DPI 感知。

## Risks / Trade-offs

多种缩放用布局测试覆盖，实际屏幕另行验收。
