提交消息：fix(search): 离开快捷搜索时释放面板

从输入或列表的 WM_KILLFOCUS 投递延迟检查，避免在内部焦点转换或窗口销毁时重复关闭。来宾的前台与焦点均通过 Windows API 核实。
