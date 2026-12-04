- [x] 验证接收本地图片的 OLE 数据路径和便签窗口注册。

Windows 11 22631，win-x64 Native AOT 发布通过。dotnet run --project tests/smoke/ole-file-data -c Release -- --drop-target 在真实 HWND 注册目标，以 Shell 文件数据对象验证 CF_HDROP 图片路径、仅复制、原文件保留及非图片拒绝，并回归映射格复制、移动和取消。python -X utf8 -B tests/smoke/note-image-export.py 核实已发布便签窗口具备系统 OleDropTargetInterface 属性并回归原图保存。实际从 Explorer 用鼠标拖入后重启的整链路未覆盖。
