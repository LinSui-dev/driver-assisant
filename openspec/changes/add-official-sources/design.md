## Context

联网设备需要可信厂商来源，断网设备需要本地包。

## Goals / Non-Goals

厂商来源和离线网卡。仅 Windows 10/11 x64。

## Decisions

先覆盖 Intel 网卡，官网索引和离线导入共享可信包校验，源不可用时说明原因。

## Risks / Trade-offs

设备差异可能影响结果。保留错误信息，不把未验证状态标为成功。
