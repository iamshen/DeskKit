# 设计

沿现有原生便签及 WIC 解码路径，确认解码器、帧、缩放器、转换器和工厂已释放后，在注册了便签拖放目标的同一 STA 上调用 CoFreeUnusedLibrariesEx。按一秒宽限标记，至少 1.25 秒再次调用。图片频繁变化时重排第二次调用，让连续操作沿用已加载编解码器。记录工作集、实际模块映射和窗口像素。

便签关闭会销毁它的试验计时器。保留现有可见图像、STA 生命周期和 COM 自身的可卸载判定，不直接卸载模块。使用同一个二进制进行交错对照。先复用 note-residency.py，再补首次和连续操作的详细证据。依据原始样本选择采纳或仅归档。

[Microsoft COM 可卸载库的候选和延时规则](https://learn.microsoft.com/en-us/windows/win32/api/combaseapi/nf-combaseapi-cofreeunusedlibrariesex)
