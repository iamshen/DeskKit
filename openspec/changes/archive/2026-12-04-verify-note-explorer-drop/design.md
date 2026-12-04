## 设计

在隔离来宾创建 PNG 和临时资料，用 Explorer UI Automation 找到真实文件行，核实指针源与目标 HWND 后由 SendInput 进行 OLE 鼠标拖放。逐字节比对来源与附件，读回 SQLite 固定标识、位置和附件。正常重启后检查窗口几何和图片像素，切换桌面层并发送真正的两次 Win+D，从覆盖和命中顺序证实往返。
