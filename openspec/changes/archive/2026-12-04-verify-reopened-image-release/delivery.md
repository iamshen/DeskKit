# 交付

提交消息：test(release): require saved image notes to reopen

源码 c8a3ffa，SDK 11.0.100，用户 MSI 1.0.6，Windows Sandbox 22621 单屏 96 DPI。产物由 scripts/package-portable.py 和 scripts/package-installer.py 正常入口生成，保存在本地 publish/DeskKit-c8a3ffa-win-x64.msi 和 publish/DeskKit-c8a3ffa-win-x64-portable.zip。SHA-256 分别为 8E633DA37B592A0870233CB32D75CB4735054B3E204BF7786EEFBB10C9A57434 和 CC2113CA530F0D991B9FE3CCAF54AB9398119C5B2DD827EA60F62B7FC726B6F6。实际 MSI 安装的 DeskKit.exe 为 9C3C7FBAF3FF58A4753C6FFF6A0DF6F3F9A41291EB04EDC352217CF23B6A2DF6。

使用 tests/smoke/run-installed-desktop-sandbox.ps1 -ImageNoteSha256 <App哈希>。未触及主机桌面与设置。三对交错运行的可用时间为 242.22–347.44 ms，计时截止在粘贴前。格子、便签、待办和月历同时可见时，文本组合 26,566,656–26,943,488 B，图片组合 27,275,264–27,639,808 B。二十四组文件及目录冷热增删中的可见像素最慢 136.37 ms。正常退出与强杀均恢复 Explorer。最后以同缓存和已保存图片重启，287.03 ms 可用且实际点位命中便签，读取两种测试色各 1,360 像素。完整原始记录见 measurements.jsonl 和 image-reopen.json。未覆盖 24H2+ 或混合 DPI。
