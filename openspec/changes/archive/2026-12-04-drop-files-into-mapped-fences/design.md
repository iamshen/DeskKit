## Context
现有宿主使用 Windows 原生 HWND 线程，已有目录导航和 FileSystemWatcher。直接长驻 Windows 文件夹目标会把 Shell 初始化带入每个映射格的启动。本案在拖入时获取实际目录目标。

## Decisions
- 映射格窗口按可见生命周期使用 OleInitialize、RegisterDragDrop 和 RevokeDragDrop。普通格不加入该路径。
- Shell 目标通过绝对 PIDL 绑定 IShellFolder，调用 CreateViewObject 获取目录本身的 IDropTarget，原始数据对象、修饰键、坐标和效果交由系统处理。[Windows OLE 拖放](https://learn.microsoft.com/en-us/windows/win32/shell/dragdrop)
- 当前映射路径、卷帘状态或布局变更后，丢弃之前的目录目标。文件变更继续由现有监听更新视图。
- 用临时来源和目标对照系统拖入、取消、窗口注册及真实工作集。
