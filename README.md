# DeskKit

DeskKit 是一款轻量的 **WPS 桌面复刻版**，只做桌面整理和桌面小工具。无需登录，不捆绑办公套件，桌面功能可离线使用。

**便携包约 8 MB**。此前版本同时打开格子、便签、待办和日历后，[实测静置内存约 24.6 MB](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-22-deskkit-app-icon/evidence/performance-summary.json)。

![DeskKit v1.0.23 桌面实拍，左侧是影展项目的六个格子，中间是平安夜彩蛋，右侧是周历、待办和便签](docs/images/deskkit-desktop-v1.0.23.png)

## 下载

**Windows x64 正式版 v1.0.23** · [下载 MSI](https://github.com/iamshen/DeskKit/releases/download/v1.0.23/DeskKit-win-x64.msi) · [下载 ZIP](https://github.com/iamshen/DeskKit/releases/download/v1.0.23/DeskKit-win-x64-portable.zip)

[查看所有版本及校验文件](https://github.com/iamshen/DeskKit/releases) · [从源码构建](docs/build.md) · [MIT 许可证](LICENSE) · [Code signing policy](docs/code-signing.md)

DeskKit 正在申请 SignPath Foundation 免费代码签名，当前正式包尚未签名。

**从公测版升级**　旧版托盘只检查公测更新。直接安装的用户请下载上方 MSI 覆盖升级。便携版请先退出，再解压覆盖程序文件，保留原有的 `data` 和 `cache`。通过包管理器安装的用户请使用原渠道更新。

### 使用 Scoop 安装

```powershell
scoop bucket add iamshen https://github.com/iamshen/scoop-bucket
scoop install iamshen/deskkit
```

更新前先退出 DeskKit，再运行 `scoop update deskkit`。

## 使用

右键点击任务栏通知区的 **DeskKit** 图标。找不到时，先展开隐藏的图标。

- **整理桌面**：选择「一键整理桌面」，也可以「撤销上次整理」。
- **管理格子**：选择「新建格子」或「映射文件夹」，按文档、文件夹、图片等分类查看。选中文件或文件夹后按 `F2` 原地重命名。
- **快捷搜索**：按 `Alt + X` 搜索文件、便签和待办。
- **记录与提醒**：选择「新建桌面便签」「待办」或「月历」。
- **今日彩蛋**　点击月历右上角的礼物图标，每天看一条离线冷知识。试试点一下印章。
