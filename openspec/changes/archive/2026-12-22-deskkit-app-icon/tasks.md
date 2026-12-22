- [x] 1.1 绘制图标并接入主程序、托盘与打包。
- [x] 1.2 统一产品显示名并复核测试。
- [x] 1.3 构建、AOT 发布与沙盒验证。

## 验收记录

- 新装候选将全部图层存为 PNG 时，[首次操作静置](evidence/png-performance.json)安装版 25,071,616 B、便携版 25,149,440 B。安装版 windowscodecs.dll 比上版多驻留 499,712 B。改为小尺寸 DIB 后重新构建，未调整采样或门槛。
- 便携 ZIP SHA256 28cc273e392c4a301575816c0c58a51fe237fa6219360dc91a0a68014411bf98。解包后 app-icon.py 比对 32512 资源组十帧均通过。desktop-menu --registry-only 隔离注册测试通过，保留同级及其他程序项。
- 沙盒仅在来宾签名验证，08:48 的工作区尺寸改变触发旧测试坐标保护，菜单生命周期通过但未执行点击。08:49 在 96 DPI、工作区至少 1520×873 条件下使用原坐标复测，定位窗口标题改为 DeskKit。[右键入口](evidence/identity-default-menu.png)、[子菜单](evidence/identity-submenu.png)、[实际点击](evidence/identity-note-click.png)，[八次安装操作](evidence/identity-lifecycle.txt)退出 0，两种状态升级、无信任回退和清理通过。未导入主机证书。
- 08:50 用 1.0.21 旧包与新版 MSI 0b43bb1c2f22eef90dec5b6ec9e68520f338467096c383c7eaf31f259811959e 及便携 ZIP 复测。复用已归档免登录夹具，搜索标题更新为 DeskKit 快捷搜索，测量后接 check-installed-icon.ps1 和 tray.ps1。[常用](evidence/general.png)、[关于](evidence/about.png)、[MSAA 和键盘](evidence/navigation.txt)通过。小尺寸 DIB [静置清单](evidence/residency-idle.json)中不再有 windowscodecs.dll、iconcodecservice.dll。
- 升级后[开始菜单链接](evidence/icon-check.txt)与[安装图标](evidence/installed-icon.png)正确。来宾因隐藏图标未展开，旧 tray.ps1 等待失败，未执行最后汇总。将同一夹具的 performance_summary 函数对已复制的实测 JSON 原样运行，[八组](evidence/performance-summary.json)均通过，最高 24,612,864 B，293.89 ms。无重采样。
- 通知区诊断确认折叠时位置查询返回 E_FAIL，展开后为 0。修正来宾参数转换，以相同 MSI 在新来宾复测，[托盘截图](evidence/tray.png)和[重建与退出清理](evidence/tray.txt)通过。启动器退出 0，沙盒进程清零。Release 0 警告 0 错误，Core 63/63，OpenSpec 113/113。
