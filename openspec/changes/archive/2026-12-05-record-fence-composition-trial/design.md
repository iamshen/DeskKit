# 设计

两种方案用同一个独立 C++ 试验程序，在自己创建的父窗内呈现 320×450、96 DPI 的同一 BGRA 预乘位图。软件 Direct2D 和 DirectWrite 生成同一测试画面，ULW 分支直接提交 DIB，DirectComposition 分支把 DIB 上传至 D2D 位图，再绘制至其 Surface 并提交。每种方案在新进程中运行，以正反序配对。采样首次呈现后约五秒、局部改图后、隐藏后；DirectComposition 另采释放设备后。

以实际 WindowFromPoint 比较不透明主体、透明角、原生标题按钮及隐藏重显的命中。探针验证 OLE 注册状态和按钮窗口及文字。WARP 来宾另读回首帧及更新帧的实际屏幕 RGB，并在释放设备后读取改动像素。
