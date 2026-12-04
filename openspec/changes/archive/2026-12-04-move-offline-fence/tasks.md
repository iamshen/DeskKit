# 验收

- [x] 23ea269 对照 AOT 的同名离线历史夹具报 Move changed the wrong offline snapshot；候选回退格从 (180,110) 移到 (208,144)，保留 310×230 尺寸，重启读回且 A 的两个历史布局完整相等。
- [x] 基于 6ba8347 的 Release 测试 57/57，win-x64 Native AOT 发布成功。在线格子的八向缩放、取消、锁定、切换视图、重启与解锁后拖动均通过。
