# desktop-host-health Specification

## Purpose

让用户和自动化验收脚本用只读命令从桌匣进程外检查宿主可达性、有效窗口和实际桌面层级，并根据输出和退出码识别异常状态。

## Requirements

### Requirement: 查询桌面宿主健康状态

桌匣 SHALL 在单实例的本地管道上处理 `PING 1`，并为当前用户和会话提供实时桌面宿主状态。

#### Scenario: 窗口有效且位于桌面目标层
- **WHEN** 用户执行 `deskkit-cli --ping-host`
- **THEN** 输出版本 1 的单行 JSON，包含十六进制 HWND、父窗口类、窗口有效性和目标层检查结果，并以 0 退出

#### Scenario: 无法连接或没有及时应答
- **WHEN** 本会话没有可达的宿主，或连接或应答超过各自的一秒期限
- **THEN** 命令以 2 退出

#### Scenario: 窗口失效或协议异常
- **WHEN** 响应表明窗口失效、层级异常，或命令收到无效响应
- **THEN** 命令以 3 退出
