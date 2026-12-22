## 1. 网格选中名称
- [x] 1.1 修复名称位置并构建发布。Windows x64，dotnet build src/DeskKit.App -c Release -r win-x64 零警告零错误，dotnet publish src/DeskKit.App -c Release -r win-x64 Native AOT 退出 0。
- [x] 1.2 python -B tests/smoke/fence-selection-label.py 退出 0。96 DPI 独立预览第二行第二列单击，280 DIP 短名两侧变化由 2770 像素降至 0，1080 DIP 中文长名两侧变化 0，向下展开区变化 3622 像素。核对两张 PrintWindow 截图。未测其他物理 DPI。
