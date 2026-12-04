## Context

设置中心已有登录自启动、日历、同步、热键、Everything、索引目录和重建操作。现有原生窗口从托盘或桌面菜单打开。

## Decisions

- 使用有可访问名称的原生列表表示五个页面。鼠标及方向键改变选项，Tab 仅进入可见控件；页面标题跟随选择。[Microsoft Learn](https://learn.microsoft.com/en-us/windows/win32/winauto/list-box)
- 已有控件及命令号保留。隐藏的页面保留打开期间的输入，统一保存或取消；外观及规则状态在访问该页时读出。
- 设置及子窗口只用于当前打开期间。关闭销毁 HWND 树和窗口状态，重开读取当前设置。

## Risks / Trade-offs

本案提供导航和已有设置行为，不扩展外观和规则的数据写入。
