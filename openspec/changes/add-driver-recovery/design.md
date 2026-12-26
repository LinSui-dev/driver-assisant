## Context

系统还原点无法替代独立驱动备份。

## Goals / Non-Goals

备份与修复。仅 Windows 10/11 x64。

## Decisions

普通进程确认后单独提权。按设备导出旧包并核对版本，失败中止。只允许恢复本机备份。

## Risks / Trade-offs

设备差异可能影响结果。保留错误信息，不把未验证状态标为成功。
