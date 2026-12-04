- [x] 1.1 接入文件拖出，复验系统 CF_HDROP、跨进程接收、取消、Native AOT 和原文件。
原生 App 及 tests/smoke/ole-file-data 均 dotnet publish -c Release -r win-x64 成功。OleFileData.exe 返回 0：真实 SHDoDragDrop 对取消源返回 0x40101、effect=0，独立进程从相同 Shell 数据对象读到 CF_HDROP=1，临时 Unicode 完整路径匹配，文件内容保留。右键菜单（37 项）、映射、双击打开与标签回归通过；Release 41/41。GetCursorPos 返回错误 5，未验证真实鼠标拖入浏览器或物理 Esc。
