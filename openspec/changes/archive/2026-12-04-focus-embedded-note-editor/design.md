## 设计

先让原生 EDIT 处理左键按下和释放，再在按键落到自己的嵌入正文且焦点仍在其他窗口时，对这个 EDIT 调用 SetFocus。只检查按下能解决启动时的点击，但置顶切回嵌入后的整轮试验仍在松开后丢焦。加入按下和释放两次检查后通过该路径。便签窗口仍由正常宿主嵌入 Explorer。

微软拼音的组合与提交另行比对。收到组合消息和收到组合结果是两项独立观测；调试构建只读自己的 EDIT 消息并以同一 HWND 置顶作对照。[Microsoft Win32 组合消息](https://learn.microsoft.com/en-us/windows/win32/intl/wm-ime-composition)
