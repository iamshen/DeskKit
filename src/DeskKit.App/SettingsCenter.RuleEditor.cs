using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using DeskKit.Core.Rules;

namespace DeskKit.App;

internal sealed unsafe partial class SettingsCenter
{
    private sealed class OrganizationRuleEditor(JsonObject? original)
    {
        private const ushort NameId = 301, TargetId = 303, MatchId = 305, ExtensionId = 307, PatternId = 309,
            KeywordId = 311, DirectoryId = 313, PresetId = 315, AppendId = 316;
        private const uint Child = 0x50000000, Tab = 0x10000;
        private const uint SetSelection = 0x14E, GetSelection = 0x147, AddString = 0x143;
        private static readonly (string Id, string Label)[] Categories =
        [
            ("fence-docs-01", "文档"), ("fence-folders", "文件夹"), ("fence-images-02", "图片"),
            ("fence-apps", "软件与应用"), ("fence-other", "其他")
        ];
        private static readonly (string Key, string Label)[] Modes =
        [
            ("any", "满足任一条件"), ("all", "满足全部条件"), ("extension", "仅按扩展名"),
            ("name", "仅按文件名"), ("directory", "仅按目录属性")
        ];
        private static readonly (string Label, string Extensions)[] Presets =
        [
            ("压缩包", ".zip .7z .rar .tar .gz .bz2 .xz .tgz .zst"),
            ("音频", ".mp3 .wav .flac .aac .m4a .ogg .opus .wma"),
            ("视频", ".mp4 .mkv .mov .avi .webm .wmv .m4v .mpeg .mpg")
        ];
        private JsonObject? result;

        public static string LabelFor(string category) =>
            Categories.FirstOrDefault(entry => entry.Id == category).Label ?? category;

        public static JsonObject? Show(nint owner, JsonObject? original)
        {
            var editor = new OrganizationRuleEditor(original);
            var state = GCHandle.Alloc(editor);
            try
            {
                using var template = new NativeDialogTemplate(original is null ? "新建分类规则" : "编辑分类规则", 256, 279, 19);
                AddEditor(template, NameId, "规则名称", 9, 14);
                AddCombo(template, TargetId, "目标分类（新格子 ID 将在下次整理时创建）", 38, editable: true);
                AddCombo(template, MatchId, "匹配方式", 67);
                AddEditor(template, ExtensionId, "文件扩展名（每行一个）", 96, 28, 130);
                template.Item(145, 96, 102, 10, PresetId - 1, 0x82, "追加扩展名", Child);
                template.Item(145, 107, 60, 80, PresetId, 0x85, "", Child | Tab | 3);
                template.Item(209, 107, 38, 15, AppendId, 0x80, "添加", Child | Tab);
                AddEditor(template, PatternId, "文件名通配符（每行一个）", 139, 28);
                AddEditor(template, KeywordId, "文件名关键词（每行一个）", 182, 28);
                AddCombo(template, DirectoryId, "目录属性", 225);
                template.Item(148, 254, 46, 16, 1, 0x80, "确定", Child | Tab | 1);
                template.Item(201, 254, 46, 16, 2, 0x80, "取消", Child | Tab);
                fixed (byte* bytes = template.Bytes())
                    if (DialogBoxIndirectParamW(GetModuleHandleW(null), bytes, owner, &DialogProc, GCHandle.ToIntPtr(state)) == -1)
                        throw new Win32Exception();
                return editor.result;
            }
            finally { state.Free(); }
        }

        private static void AddEditor(NativeDialogTemplate template, ushort id, string label, short top, short height, short width = 238)
        {
            template.Item(9, top, width, 10, (ushort)(id - 1), 0x82, label, Child);
            uint style = height == 14 ? 0x80u : 0x002010c4;
            template.Item(9, (short)(top + 11), width, height, id, 0x81, "", Child | Tab | style, 0x200);
        }

        private static void AddCombo(NativeDialogTemplate template, ushort id, string label, short top, bool editable = false)
        {
            template.Item(9, top, 238, 10, (ushort)(id - 1), 0x82, label, Child);
            template.Item(9, (short)(top + 11), 238, 70, id, 0x85, "", Child | Tab | 0x00200000 | (editable ? 2u : 3u));
        }

        private void Populate(nint hwnd)
        {
            var conditions = original?["conditions"] as JsonObject;
            var target = GetDlgItem(hwnd, TargetId);
            foreach (var entry in Categories)
                SendListText(target, AddString, 0, entry.Label);
            if (original is null)
                SendMessageW(target, SetSelection, 0, 0);
            else
            {
                string id = original["target_fence_id"]!.GetValue<string>();
                int index = Array.FindIndex(Categories, entry => entry.Id == id);
                if (index >= 0)
                    SendMessageW(target, SetSelection, (nuint)index, 0);
                else
                    SetWindowTextW(target, id);
            }
            SetWindowTextW(GetDlgItem(hwnd, NameId), original?["name"]?.ToString() ?? "");
            var mode = GetDlgItem(hwnd, MatchId);
            foreach (var entry in Modes)
                SendListText(mode, AddString, 0, entry.Label);
            string key = conditions?["match_type"]?.GetValue<string>() ?? "any";
            SendMessageW(mode, SetSelection, (nuint)Math.Max(0, Array.FindIndex(Modes, item => item.Key == key)), 0);
            var preset = GetDlgItem(hwnd, PresetId);
            foreach (var entry in Presets)
                SendListText(preset, AddString, 0, entry.Label);
            SendMessageW(preset, SetSelection, 0, 0);
            ReadConditions(hwnd, ExtensionId, conditions?["extensions"]);
            ReadConditions(hwnd, PatternId, conditions?["name_patterns"]);
            ReadConditions(hwnd, KeywordId, conditions?["keywords"]);
            var directoryOption = GetDlgItem(hwnd, DirectoryId);
            foreach (string label in (string[])["不限", "仅目录", "仅文件"])
                SendListText(directoryOption, AddString, 0, label);
            bool? isDirectory = conditions?["is_directory"]?.GetValue<bool>();
            SendMessageW(directoryOption, SetSelection, isDirectory switch { true => 1u, false => 2u, _ => 0u }, 0);
            SetAvailableConditions(hwnd);
        }

        private static void ReadConditions(nint hwnd, ushort id, JsonNode? value)
        {
            if (value is JsonArray values)
                SetWindowTextW(GetDlgItem(hwnd, id), string.Join("\r\n", values.Select(item => item!.GetValue<string>())));
        }

        private static void SetAvailableConditions(nint hwnd)
        {
            int selected = (int)SendMessageW(GetDlgItem(hwnd, MatchId), GetSelection, 0, 0);
            EnableWindow(GetDlgItem(hwnd, AppendId), selected is 0 or 1 or 2);
            EnableWindow(GetDlgItem(hwnd, PresetId), selected is 0 or 1 or 2);
            EnableWindow(GetDlgItem(hwnd, ExtensionId), selected is 0 or 1 or 2);
            EnableWindow(GetDlgItem(hwnd, PatternId), selected is 0 or 1 or 3);
            EnableWindow(GetDlgItem(hwnd, KeywordId), selected is 0 or 1 or 3);
            EnableWindow(GetDlgItem(hwnd, DirectoryId), selected is 0 or 1 or 4);
        }

        private static void AppendPreset(nint hwnd)
        {
            nint preset = GetDlgItem(hwnd, PresetId);
            int index = (int)SendMessageW(preset, GetSelection, 0, 0);
            if ((uint)index >= Presets.Length || !IsWindowEnabled(preset))
                return;

            var lines = ReadRuleLines(hwnd, ExtensionId).ToList();
            var existing = new HashSet<string>(lines.Select(value => value.TrimStart('.')), StringComparer.OrdinalIgnoreCase);
            foreach (string extension in Presets[index].Extensions.Split(' '))
                if (existing.Add(extension[1..]))
                    lines.Add(extension);
            SetWindowTextW(GetDlgItem(hwnd, ExtensionId), string.Join("\r\n", lines));
        }

        private JsonObject ReadResult(nint hwnd)
        {
            JsonObject rule = original is null ? new() { ["id"] = Guid.NewGuid().ToString("N") } : (JsonObject)original.DeepClone();
            int targetIndex = (int)SendMessageW(GetDlgItem(hwnd, TargetId), GetSelection, 0, 0);
            string targetText = ReadControlText(hwnd, TargetId).Trim();
            string target = targetIndex >= 0 && targetText == Categories[targetIndex].Label ? Categories[targetIndex].Id : targetText;
            rule["target_fence_id"] = target;
            string name = ReadControlText(hwnd, NameId).Trim();
            rule["name"] = name.Length == 0 ? LabelFor(target) : name;
            var conditions = (JsonObject?)rule["conditions"] ?? new JsonObject();
            int match = (int)SendMessageW(GetDlgItem(hwnd, MatchId), GetSelection, 0, 0);
            conditions["match_type"] = Modes[match].Key;
            WriteCondition(conditions, "extensions", ReadRuleLines(hwnd, ExtensionId).Select(extension =>
                extension.StartsWith('.') ? extension : "." + extension));
            WriteCondition(conditions, "name_patterns", ReadRuleLines(hwnd, PatternId));
            WriteCondition(conditions, "keywords", ReadRuleLines(hwnd, KeywordId));
            int selection = (int)SendMessageW(GetDlgItem(hwnd, DirectoryId), GetSelection, 0, 0);
            if (selection is 1 or 2)
                conditions["is_directory"] = selection == 1;
            else
                conditions.Remove("is_directory");
            if (rule["conditions"] is null)
                rule["conditions"] = conditions;

            RulesDocument.Validate(new JsonObject { ["version"] = 2, ["rules"] = new JsonArray(rule.DeepClone()) });
            return rule;
        }

        private static void WriteCondition(JsonObject conditions, string key, IEnumerable<string> lines)
        {
            var values = new JsonArray(lines.Select(line => (JsonNode?)JsonValue.Create(line)).ToArray());
            if (values.Count == 0)
                conditions.Remove(key);
            else
                conditions[key] = values;
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
        private static nint DialogProc(nint hwnd, uint message, nuint wp, nint lp)
        {
            int offset = 2 * IntPtr.Size;
            if (message == 0x110) // WM_INITDIALOG
            {
                WindowIcon.Apply(hwnd);
                NativeControls.Attach(hwnd);
                SetWindowLongPtrW(hwnd, offset, lp);
                ((OrganizationRuleEditor)GCHandle.FromIntPtr(lp).Target!).Populate(hwnd);
                return 1;
            }
            if (message == 0x10 || (message == 0x111 && wp == 2))
            {
                EndDialog(hwnd, 0);
                return 1;
            }
            if (message != 0x111)
                return 0;
            if (wp == ((1u << 16) | MatchId)) // CBN_SELCHANGE
            {
                SetAvailableConditions(hwnd);
                return 1;
            }
            if (wp == AppendId)
            {
                AppendPreset(hwnd);
                return 1;
            }
            if (wp != 1)
                return 0;
            var editor = (OrganizationRuleEditor)GCHandle.FromIntPtr(GetWindowLongPtrW(hwnd, offset)).Target!;
            try
            {
                editor.result = editor.ReadResult(hwnd);
                EndDialog(hwnd, 1);
            }
            catch (Exception error) when (IsSettingsError(error))
            {
                WindowIcon.Message(hwnd, error.Message, "无法保存分类规则", 0x10);
            }
            return 1;
        }
    }
}
