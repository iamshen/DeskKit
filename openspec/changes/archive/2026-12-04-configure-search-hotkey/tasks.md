- [x] 验证默认、持久化、冲突时回退及重新启动。

Windows 11 22631、SDK 11.0.100。App win-x64 Native AOT 发布成功。python tests/smoke/search-hotkey.py 在隔离目录验证：系统确认 Alt+X 被宿主占用；探针占用 Ctrl+Alt+K 时实际设置对话框报错，Alt+X 与原布局保持；释放后保存成功，原键释放、新键占用，WM_HOTKEY 打开正确搜索窗口，重启读回，退出释放，布局其他字段保留。未合成物理键盘输入。
