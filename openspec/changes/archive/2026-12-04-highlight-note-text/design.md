# 设计

App 在已有原生编辑器中添加或移除 `<mark>` 标记。Core 投影成可访问的正文及高亮范围，保持和颜色与强调嵌套时的其它样式。Host 使用 DirectWrite 的范围命中矩形确认折行位置，在正文之前用便签暖黄配色的标题底色画标记背景，再照常绘制文字。 [DirectWrite 范围命中 API](https://learn.microsoft.com/en-us/windows/win32/api/dwrite/nf-dwrite-idwritetextlayout-hittesttextrange)
