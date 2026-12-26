## Context

设备清单需要包含无驱动实例。

## Goals / Non-Goals

检测。仅 Windows 10/11 x64。

## Decisions

采用 .NET 和 x64 WPF，默认只做本机检测。按 PnP 实例关联驱动，筛选只改变视图。

## Risks / Trade-offs

设备差异可能影响结果。保留错误信息，不把未验证状态标为成功。
