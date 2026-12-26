## Context

无开发环境的机器需要独立运行。

## Goals / Non-Goals

打包与兼容性。仅 Windows 10/11 x64。

## Decisions

同一自包含发布目录生成安装程序与便携 ZIP，干净环境验收与本机烟测分开记录。

## Risks / Trade-offs

设备差异可能影响结果。保留错误信息，不把未验证状态标为成功。
