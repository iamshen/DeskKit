## Context

入口在模式判断前对 APPDATA 和 LOCALAPPDATA 调用 Windows Known Folder 包装。便携模式只使用程序同目录，两个解析结果被丢弃。首次静置页快照出现 Shell32 与 Windows Storage。

## Decisions

把用户配置目录查询移到常规分支。保留已存在的配置目录解析、目录探测及错误。用可观测测试约束便携分支未调用配置目录解析器。
