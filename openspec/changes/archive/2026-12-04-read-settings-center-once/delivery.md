# 交付

提交消息：perf(settings): read initial preferences from one document

在 b248d47 与候选上仅为计数构建临时加探针。在 SettingsDocument.Read 开头若 Environment.GetEnvironmentVariable("DESKKIT_SETTINGS_READ_TRACE") 返回路径，则 File.AppendAllText(trace, "read\n")，每次调用写一行。分别发布 win-x64 Native AOT，设置 PYTHONPATH 为仓库 tests/smoke，用 compare-reads.py <App> <预期次数> 复跑。两个正常打开/取消周期中，基线读 8/8 次、候选 1/1 次。Windows 22631，隔离临时数据；比较了原生设置窗口的值和文件内容。该实验衡量解析次数，未测四窗工作集。
无诊断 Native AOT SHA-256 为 20F39E5C14771C0AD255589383E3E2D4E245137CDC7902F2DB7DAE2ECC885CC9。
