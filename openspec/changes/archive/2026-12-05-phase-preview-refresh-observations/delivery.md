使用与 5283f37 排序验收相同的无插桩 Native AOT App，SHA-256 C77A20CDC0C89DCF4B12CC1F45874C554FC6E2690BC54B0889CD215D77E832D5。原预览五轮名称或删除像素均超限，见 ../2026-12-05-reuse-single-folder-order/refresh.txt。更改观测顺序后首轮普通增删与持续写入通过，但仍按旧方式读取的改名上界为 227.3 ms，见 preview.txt。改名也改为先确认真实提交，核验新名称和图标均区别于旧帧与空帧，并与从头读取的结果一致。启用 --require-icon-budget 时同时断言改名的 200 ms 上界。

运行 python -X utf8 -B tests/smoke/fence-refresh.py <App> --require-icon-budget --continuous。两冷三暖增删最大 193.3 ms；另一个文件持续写入时六次观测最大 194.01 ms，每次有 4～7 次并发写入；改名 162.9 ms。选择、同路径图标替换、突发合并通过，最终退出 0，完整输出见 complete.txt。每轮起点保持在文件操作之前。
