构建阶段校验版本与哈希，提取 MSI 产品码，生成三种包并归档。发布后使用独立矩阵和各自密钥，Scoop 写独立 bucket，WinGet 提 PR，Chocolatey 推送预发布包。通过 MSI 属性和 Scoop 便携标记区分更新来源。
