# 交付

提交消息：fix(fences): move the visible fallback fence

SDK 11.0.100，Windows 22631 单屏原生预览，DeskKit.exe SHA-256 B901CE1E6DC35CF7F8A7C73213D7C84A02F48C384595B34F47746729BB4DDF7D。用 tests/smoke/fence-position.ps1 -OfflineDisplay -Exe <DeskKit.exe> 发送窗口鼠标消息并比较隔离目录中的布局，再去掉 -OfflineDisplay 复验八向缩放和原生窗口几何。离线历史由布局数据构造，未覆盖实体双屏拖动。
