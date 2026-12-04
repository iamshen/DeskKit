# 设计

Explorer 顶层动词以 `ExtendedSubCommandsKey` 值指向自身注册树中现有的命令集合。保留按用户安装、发布时隐藏未写完的菜单、启动升级及按同一所有权检查关闭。诊断只使用可销毁 Sandbox 来宾的 Explorer 桌面和注册表。[微软的级联菜单注册](https://learn.microsoft.com/en-us/windows/win32/shell/how-to-create-cascading-menus-with-the-extendedsubcommandskey-registry-entry)
