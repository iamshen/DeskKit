## **9.3 核心配置文件 Schema 与数据结构**

### **1\. 布局快照：`layout.json`**

```json
{
  "$schema": "http://json-schema.org/draft-07/schema#",
  "version": 2,
  "theme": {
    "mode": "system",
    "material": "acrylic",
    "preset": "obsidian",
    "global_opacity": 0.62,
    "corner_radius": 8,
    "icon_size": 32,
    "double_click_hide_icons": true,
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

### **3\. 本地轻办公数据库：`deskkit.db`（SQLite DDL）**

```sql
-- 便签数据表
CREATE TABLE IF NOT EXISTS notes (
    id TEXT PRIMARY KEY NOT NULL,
    title TEXT,
    content_markdown TEXT NOT NULL,
    image_paths TEXT,           -- JSON Array: 存储图片在数据目录下的相对路径
    pinned_display TEXT,        -- 绑定的显示器 DeviceID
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

-- 全文检索降级表
CREATE VIRTUAL TABLE IF NOT EXISTS search_index USING fts5(
    file_name,
    file_path UNINDEXED,
    extension,
    is_directory UNINDEXED
);
```


## settings.json

活动数据目录中的 settings.json 保存独立用户偏好。月历默认显示农历和休班角标；缺少配置文件或对应键时沿用该默认值。修改单个设置组须保留其他组和未识别的字段。

```json
{
  "calendar": {
    "show_lunar": true,
    "show_holidays": true
  }
}
```
