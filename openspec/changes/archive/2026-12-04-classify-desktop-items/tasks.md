- [x] 1.1 自动化验证优先级、模式、文件夹、默认类别、排除和无效数据。
- [x] 1.2 发布原生 CLI，通过临时目录检查归类预览及源文件完整性。
SDK 11.0.100，Windows 11 build 22631。dotnet build 0 警告/错误；dotnet test 16 项通过；dotnet publish src/DeskKit.Cli -c Release -r win-x64 退出 0，3213824 字节。pwsh -File tests/smoke/classification.ps1：items=3 matched=report excluded=1 directory=fence-folders sourceIntact=True。
