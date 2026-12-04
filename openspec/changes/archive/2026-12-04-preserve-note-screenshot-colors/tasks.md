# 便签截图保真

父案 [M4 轻办公](../../2026-12-04-deliver-widget-suite/tasks.md)。

- [x] 1. Windows Sandbox 原始 CF_DIBV5 有 124 字节头、12 字节重复 RGB 掩码和 57,600 字节有效像素。旧 BMP 的像素偏移为 138，修复后为 150。
- [x] 2. 来宾正常便携宿主原生 Ctrl+V 的 14,400 个 RGB 像素全部一致。标准 V5 的首像素类似位掩码且有尾随数据时仍保持偏移 138、完整负载；既有 PNG 与经典 DIB 冒烟通过。
- [x] 3. Windows x64 的 Release 构建、49 项测试与 App/CLI 双 Native AOT 通过。见[交付证据](delivery.md)。
