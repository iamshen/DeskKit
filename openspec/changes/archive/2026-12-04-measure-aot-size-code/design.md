# 设计

沿用正常发布及安装配对夹具。基线为默认 win-x64 发布。候选仅对 App 使用 OptimizationPreference=Size 与 IlcDehydrate=false。检查 ILC 响应文件及有效载荷，先跑同一安装环境的交错配对，再依据实际结果决定是否采用。
