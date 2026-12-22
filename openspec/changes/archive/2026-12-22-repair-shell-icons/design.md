## Context
经典菜单的图标由 Explorer 按注册值获取。

## Decisions
引用安装路径下的主程序图标索引 0。复用命令归属检查，注册完整时避免重写。

## Risks / Trade-offs
仅更新已启用且归属已确认的菜单。避免清空全局图标缓存。
