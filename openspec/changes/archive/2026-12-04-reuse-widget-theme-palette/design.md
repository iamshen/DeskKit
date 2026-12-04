## Design

每个月历与待办的渲染器实例持有自己的色板，其现有空闲回收和关闭生命周期负责清理。应用主题通知经顶层托盘路由给显示中的面板，清理该色板并让原生控件重绘。之后绘制时按当前设置重新解析。共享 D2D 对象不持有面板的色板。

托盘识别 Windows 应用主题的 `WM_SETTINGCHANGE`（`ImmersiveColorSet`）和 `WM_THEMECHANGED`。桌面嵌入的月历和待办仍由各自面板发出重绘，不依赖子窗口收到顶层广播。[设置变更消息](https://learn.microsoft.com/en-us/windows/win32/winmsg/wm-settingchange) [视觉主题变更消息](https://learn.microsoft.com/en-us/windows/win32/winmsg/wm-themechanged)

诊断补丁分别在基线与候选的注册表主题解析前和原生绘制入口计数。探针只存在于对应 AOT 夹具构建。
