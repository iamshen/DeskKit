## **9.3 核心配置文件 Schema 与数据结构**

### **1\. 布局快照：`layout.json`**

```json
{
  "$schema": "http://json-schema.org/draft-07/schema#",
  "version": 2,
  "theme": {
    "mode": "desktop",
    "material": "acrylic",
    "preset": "obsidian",
    "global_opacity": 0.62,
    "corner_radius": 8,
    "icon_size": 32,
    "double_click_hide_icons": true,
    "double_click_hide_widgets": false,
    "search_hotkey": "Alt+X"
  },
  "displays": [
    {
      "device_id": "\\\\.\\DISPLAY1",
      "resolution": { "width": 2560, "height": 1440 },
      "dpi_scale": 1.25,
      "fences": [
        {
          "id": "fence-docs-01",
          "title": "常用文档",
          "rect": { "x": 100, "y": 80, "width": 320, "height": 450 },
          "is_collapsed": false,
          "is_pinned": true,
          "is_locked": false,
          "auto_collapse": false,
          "edge_auto_hide": false,
          "opacity": 0.85,
          "view_mode": "icon_grid",
          "icon_size_override": null,
          "sort_by": "name",
          "sort_order": "asc",
          "theme_override": null,
          "tabs": [
            {
              "tab_id": "tab-main",
              "name": "文档",
              "target_path": "desktop://documents",
              "is_mapped_folder": false
            }
          ]
        }
      ]
    }
  ]
}
```

`theme.material` 接受 `acrylic`（毛玻璃亚克力）或 `solid`（半透明纯色）。已保存的布局若没有该字段，沿用半透明纯色。

`sort_by` 接受 `manual`。手动排列后，标签页可保存一个 `manual_order` 字符串数组，记录按顺序排列的项目完整路径。在同一标签内，可依据路径所属的一级目录应用对应顺序。

### **2\. 分类规则：`rules.json`**

```json
{
  "$schema": "http://json-schema.org/draft-07/schema#",
  "version": 2,
  "auto_organize_new_files": true,
  "excluded_patterns": ["*.lnk"],
  "rules": [
    {
      "id": "rule-docs",
      "name": "文档归类",
      "target_fence_id": "fence-docs-01",
      "priority": 10,
      "conditions": {
        "extensions": [".docx", ".doc", ".pdf", ".xlsx", ".pptx", ".txt", ".md"],
        "name_patterns": ["*方案*", "*汇报*"],
        "match_type": "any"
      }
    },
    {
      "id": "rule-images-design",
      "name": "图片与设计稿分流",
      "target_fence_id": "fence-images-02",
      "priority": 20,
      "conditions": {
        "extensions": [".png", ".jpg", ".jpeg", ".webp", ".gif", ".svg", ".psd", ".ai", ".sketch", ".rp"],
        "match_type": "extension"
      }
    }
  ]
}
```

### 布局与规则备份

常规设置导出的 JSON 包包含以下字段。布局和规则完整嵌入，沿用各自的版本和扩展字段。

```json
{
  "format": "DeskKit.LayoutRules",
  "version": 1,
  "layout": { "version": 2, "displays": [] },
  "rules": { "version": 2, "rules": [] }
}
```

### **3\. 本地轻办公数据库：`deskkit.db`（SQLite DDL）**

```sql
-- 便签数据表
CREATE TABLE IF NOT EXISTS notes (
    id TEXT PRIMARY KEY NOT NULL,
    title TEXT,
    content_markdown TEXT NOT NULL,
    image_paths TEXT,           -- JSON Array: 存储图片在数据目录下的相对路径
    pinned_display TEXT,        -- 最近的 GDI 显示器名；monitor: 前缀表示手动固定的设备身份
    pos_x INTEGER NOT NULL,
    pos_y INTEGER NOT NULL,
    width INTEGER NOT NULL,
    height INTEGER NOT NULL,
    bg_color TEXT DEFAULT '#FEF3C7',
    color_preset TEXT DEFAULT 'warm_yellow',
    font_size INTEGER DEFAULT 14,
    opacity REAL DEFAULT 0.95,
    is_topmost INTEGER DEFAULT 0,
    is_collapsed INTEGER DEFAULT 0,
    edge_auto_hide INTEGER DEFAULT 0,
    is_deleted INTEGER DEFAULT 0,
    created_at INTEGER NOT NULL,
    updated_at INTEGER NOT NULL
);

-- 待办事项表
CREATE TABLE IF NOT EXISTS todos (
    id TEXT PRIMARY KEY NOT NULL,
    list_name TEXT DEFAULT 'default',
    content TEXT NOT NULL,
    is_completed INTEGER DEFAULT 0,
    priority INTEGER DEFAULT 1, -- 1: Normal, 2: Medium, 3: High
    due_date INTEGER,
    repeat_rule TEXT,           -- 周期重复规则（如 daily, weekdays, weekly 等）
    created_at INTEGER NOT NULL,
    completed_at INTEGER
);

-- 日程事件表
CREATE TABLE IF NOT EXISTS calendar_events (
    id TEXT PRIMARY KEY NOT NULL,
    title TEXT NOT NULL,
    start_at INTEGER NOT NULL,
    end_at INTEGER NOT NULL,
    remind_before_minutes INTEGER DEFAULT 15,
    remind_type TEXT DEFAULT 'toast',  -- 'toast' | 'dialog'
    repeat_rule TEXT,
    color_tag TEXT DEFAULT 'work',
    created_at INTEGER NOT NULL
);

```

### **4\. 本机可重建缓存：`search-files.db`（SQLite DDL）**

本文件位于活动缓存目录。`indexed_files` 是目录快照的行号与本地路径索引，增量变更由数据库触发器同步到 FTS5 表。

```sql
CREATE TABLE IF NOT EXISTS indexed_files(
    rowid INTEGER PRIMARY KEY,
    file_path TEXT NOT NULL UNIQUE,
    file_name TEXT NOT NULL,
    extension TEXT NOT NULL,
    is_directory INTEGER NOT NULL
);

CREATE VIRTUAL TABLE IF NOT EXISTS search_index USING fts5(
    file_name,
    file_path UNINDEXED,
    extension,
    is_directory UNINDEXED,
    tokenize='trigram case_sensitive 1'
);
```


## settings.json

活动数据目录中的 settings.json 保存独立用户偏好。月历默认显示农历和休班角标；缺少配置文件或对应键时沿用该默认值。修改单个设置组须保留其他组和未识别的字段。

`search.index_roots` 可选，仅接受驱动器限定的本机绝对目录路径。缺少该键时，默认索引本机桌面、文档及 Windows 下载目录；空数组停用内置目录扫描。

`search.prefer_everything` 为可选布尔值，默认优先使用本机 Everything；`false` 使用内置文件索引。

`desktop.detect_conflicts` 为可选布尔值，默认在启动时检测同类桌面整理软件。

`shortcuts.new_note` 为可选的 Windows 全局组合键字符串，缺省时停用新建便签快捷键。`shortcuts.toggle_fences` 同样为可选字符串，用于显示和隐藏桌面格子。

```json
{
  "calendar": {
    "show_lunar": true,
    "show_holidays": true
  },
  "search": {
    "index_roots": ["D:\\工作文档"],
    "prefer_everything": true
  },
  "desktop": {
    "detect_conflicts": true
  },
  "shortcuts": {
    "new_note": "Ctrl+Alt+Shift+N",
    "toggle_fences": "Ctrl+Alt+Shift+H"
  }
}
```
