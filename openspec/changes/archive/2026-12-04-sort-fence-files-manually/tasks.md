# 任务

- [x] 1.1 实施手动排序及持久化，验证图标、列表、重启、目录刷新、独立子目录、取消和原生外拖。

## 验收证据

- Windows 11 企业版 22631 与 .NET SDK 11.0.100。解决方案构建零警告、零错误，49 项测试通过。App、CLI 与 `tests/smoke/ole-file-data` 的 win-x64 Native AOT 发布均成功。
- `python -X utf8 -B tests/smoke/fence-manual-sort.py` 使用隔离映射目录向真实格子 HWND 发送原生鼠标与命令消息。通过网格、列表、拖动期间滚动到末端、Esc、目录刷新、子目录独立顺序、重启及内容完整性。
- 同一原生冒烟从手动格向外拖出临时文件进入 Shell OLE，随后发送释放和 Esc 并读到取消。AOT `OleFileData.exe` 的原生取消回执为 `0x40101`，独立进程取得一项 `CF_HDROP`，完整路径和源文件内容核对成功。没有执行物理鼠标跨应用落下。
- `python -X utf8 -B tests/smoke/fence-smooth-scroll.py` 复验连续重绘、半行命中与滚动下限。
