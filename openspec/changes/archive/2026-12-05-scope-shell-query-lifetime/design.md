## Context

APPDATA 与 LocalAppData 在非便携入口解析。普通及便携桌面都查询用户和公共桌面，搜索查询默认根、Programs 和 Recent。原守护正常静置中不持有这两个模块，实际恢复由原程序实现。

## Goals / Non-Goals

界定仅由短调用造成的宿主映像驻留，保留路径重定向、Shell 原生交互和恢复顺序。ShellExecute、IContextMenu 及 OLE 继续走现有调用。

## Decisions

按托盘既有 SYSTEM32 安全加载方式取得并释放自己的引用。系统已知目录保持原标志、空值及 AppData 错误回退。使用 Windows Sandbox 比较真实安装件并复核原生交互后的独立采样。

## Risks / Trade-offs

Shell 原生菜单或其他操作可能留下独立驻留，四窗初开可回收的页不能直接视为后续可回收。模块引用减少需要在宿主和守护合计上复现。
