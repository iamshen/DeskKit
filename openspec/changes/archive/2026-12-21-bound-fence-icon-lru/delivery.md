# 格子图标滚动缓存
提交 perf(host): bound recently scrolled fence icons by count and pixel bytes

仅保存已解码的托管像素，不保存 HICON、HBITMAP 或 Direct2D 资源。FenceDrawing 对离开视口的位图仍立即 Release。先恢复当前帧命中再接收移出项，避免满缓存误淘汰。收到目录快照或切换目录时清空，下一次绘制不缓存从上一个快照删除的项。

Windows 22631，SDK 11.0.100。dotnet publish src/DeskKit.App -c Release -r win-x64 成功，SHA256 1219C856A11E8DB8EA9F988334F030180C9441530B7A60CA3035E1E7CB3864BB。dotnet test DeskKit.slnx -c Release 57/57。dotnet run --project tests/smoke/fence-icon-lru -c Release 使用实际缓存代码和计数加载器，验证容量、提升、字节上限、超大及空图标、文件身份和快照失效。

python -B tests/smoke/fence-smooth-scroll.py <EXE> 在 1.0.19 反向滚动观察到工作进程重启，退出 1。首次候选比对因滚轮清除悬停而像素不同，恢复相同悬停状态后候选退出 0，正向触发读取，回滚采样无读取器且像素相等，动画 4 帧、命中与底部通过。python -B tests/smoke/fence-refresh.py --continuous --require-icon-budget 退出 0，[同名替换、改名和持续写入](refresh.txt)通过。

python -B recover.py <EXE> 首次误用普通发布物，[未触发故障](recover.jsonl)，退出 1。另在临时导出的同源副本执行 [inject-first-request.py](../2026-12-04-recover-fence-icons/inject-first-request.py) 并重新发布 AOT，复跑退出 0。[初始加载和刷新](injected.jsonl)都只重试一次，最终像素与健康读取一致。正式源码无注入。

python -B tests/smoke/minimal-fence-residency.py --scope host --app <本轮 EXE> --cli <CLI> --default-only --measure-refresh --rounds 3 --output host.jsonl 退出 0。[三轮](host.jsonl)合计 21,209,088 / 21,168,128 / 21,270,528 B，启动 199.25 / 195.00 / 196.13 ms，最慢像素 194.4767 / 187.3852 / 180.7132 ms，守护均退出 0。该测量为默认视口，未计满缓存压力。
