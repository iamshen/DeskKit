- [x] 1.1 核对真实文件的四类排序及升降序。
- [x] 1.2 从原生格子菜单切换显示并复读布局，构建、测试和 AOT 通过。

Release 25/25；win-x64 Native AOT 成功。对隔离映射预览 HWND 派发真实菜单 WM_COMMAND，逐次从 layout.json 读回 view_mode=list、icon_size_override=64、sort_by=size、sort_order=desc，重建后窗口可找到。
