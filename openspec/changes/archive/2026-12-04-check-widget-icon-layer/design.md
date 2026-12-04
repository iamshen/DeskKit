定位真实父层的 DefView 和 SysListView32，读取后者自身 WS_VISIBLE，再从被测 HWND 向应有方向遍历兄弟窗口直到命中同一 DefView。
