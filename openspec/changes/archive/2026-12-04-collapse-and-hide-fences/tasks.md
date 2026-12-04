- [x] 1.1 通过真实 HWND 验证手动折叠、自动折叠、延迟恢复和贴边细条。关闭预览后进程退出 0。
- [x] 1.2 在临时布局中核对每格开关、延迟、原展开尺寸及重启读回；构建、测试和 Native AOT 通过。

## 完成记录

2026-12-04，Windows 11 企业版 x64，内部版本 22631，.NET SDK 11.0.100。最终复验基线 `38975b8`。

- `dotnet build`：0 个警告、0 个错误，退出 0。`dotnet test --no-build`：Core 40 项、Engine 1 项通过，退出 0。
- `dotnet publish src/DeskKit.App -c Release -r win-x64` 生成原生代码并退出 0，`DeskKit.exe` 为 4540928 字节。`openspec validate --all --strict` 检查 25 项，全部通过。
- `./tests/smoke/fence-rollup.ps1`：手动标题折叠、菜单展开、重启恢复和 32 DIP 自动折叠通过。选择的 250 ms 离开延迟入库，顶部、左侧、右侧细条均为 4 DIP 并通过 `WindowFromPoint` 命中，左侧在透明度为 0 时仍可命中。右侧、顶部从悬停消息到区域完整展开分别为 260、292 ms，包含 120 ms 等待和展开动画。鼠标离开恢复细条，标签区双击保留当前折叠状态，预览退出 0。
- `./tests/smoke/fence-tabs.ps1`：原生合并、切换、取消拖动及拖出通过。
- 基线 `3e6c7b4` 上运行 `./tests/smoke/fence-memory.ps1`，空格子与混合文件各三轮预览回归通过，子进程计数为 0。
- 验收仅开启临时目录独立预览。最终测试会话未提供实际指针访问，悬停使用目标窗口的原生消息验证，细条用系统命中 API 验证。
