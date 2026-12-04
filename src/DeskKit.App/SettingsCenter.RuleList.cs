using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;

namespace DeskKit.App;

internal sealed unsafe partial class SettingsCenter
{
    private const ushort RuleListLabelId = 130, RuleListId = 131, AddRuleId = 132, EditRuleId = 133,
        DeleteRuleId = 134, MoveRuleUpId = 135, MoveRuleDownId = 136;
    private const nuint RuleSelected = (1u << 16) | RuleListId, RuleDoubleClicked = (2u << 16) | RuleListId;
    private const uint DragBegin = 0x485, Dragging = 0x486, DragDropped = 0x487, DragCancelled = 0x488;
    private static uint dragListMessage;
    private JsonArray? originalRules;
    private readonly List<JsonObject> draftRules = [];
    private bool rulesEdited;
    private int dragSource = -1;

    private void LoadRuleList(nint hwnd, JsonArray rules)
    {
        originalRules = rules;
        draftRules.AddRange(rules.Cast<JsonObject>().OrderBy(rule => rule["priority"]?.GetValue<int>() ?? 0)
            .Select(rule => (JsonObject)rule.DeepClone()));
        nint list = GetDlgItem(hwnd, RuleListId);
        if (MakeDragList(list))
            dragListMessage = RegisterWindowMessageW("commctrl_DragListMsg");
        ShowRuleList(hwnd, 0);
    }

    private void ShowRuleList(nint hwnd, int index)
    {
        nint list = GetDlgItem(hwnd, RuleListId);
        SendMessageW(list, 0x184, 0, 0); // LB_RESETCONTENT
        foreach (JsonObject rule in draftRules)
        {
            string name = rule["name"]?.ToString() ?? rule["id"]!.GetValue<string>();
            string target = OrganizationRuleEditor.LabelFor(rule["target_fence_id"]!.GetValue<string>());
            SendListText(list, 0x180, 0, $"{name} → {target}");
        }
        SendMessageW(list, 0x186, unchecked((nuint)index), 0); // LB_SETCURSEL
        UpdateRuleActions(hwnd, SelectedRule(hwnd));
    }

    private static int SelectedRule(nint hwnd) =>
        (int)SendMessageW(GetDlgItem(hwnd, RuleListId), 0x188, 0, 0); // LB_GETCURSEL

    private void UpdateRuleActions(nint hwnd, int index)
    {
        bool selected = (uint)index < draftRules.Count;
        EnableWindow(GetDlgItem(hwnd, EditRuleId), selected);
        EnableWindow(GetDlgItem(hwnd, DeleteRuleId), selected);
        EnableWindow(GetDlgItem(hwnd, MoveRuleUpId), selected && index > 0);
        EnableWindow(GetDlgItem(hwnd, MoveRuleDownId), selected && index + 1 < draftRules.Count);
    }

    private bool RuleCommand(nint hwnd, nuint command)
    {
        if (originalRules is null)
            return false;
        int index = SelectedRule(hwnd);
        switch (command)
        {
            case RuleSelected:
                UpdateRuleActions(hwnd, index);
                return true;
            case AddRuleId:
                if (OrganizationRuleEditor.Show(hwnd, null) is JsonObject added)
                {
                    added["priority"] = draftRules.LastOrDefault()?["priority"]?.GetValue<int>() ?? 0;
                    draftRules.Add(added);
                    DraftChanged(hwnd, draftRules.Count - 1);
                }
                return true;
        }
        if ((uint)index >= draftRules.Count)
            return false;
        switch (command)
        {
            case RuleDoubleClicked:
            case EditRuleId:
                if (OrganizationRuleEditor.Show(hwnd, draftRules[index]) is JsonObject edited)
                {
                    draftRules[index] = edited;
                    DraftChanged(hwnd, index);
                }
                return true;
            case DeleteRuleId:
                draftRules.RemoveAt(index);
                DraftChanged(hwnd, Math.Min(index, draftRules.Count - 1));
                return true;
            case MoveRuleUpId:
                MoveRule(hwnd, index, index - 1);
                return true;
            case MoveRuleDownId:
                MoveRule(hwnd, index, index + 1);
                return true;
        }
        return false;
    }

    private void MoveRule(nint hwnd, int source, int target)
    {
        if ((uint)source >= draftRules.Count || (uint)target >= draftRules.Count || source == target)
            return;
        var moved = draftRules[source];
        draftRules.RemoveAt(source);
        draftRules.Insert(target, moved);
        for (int i = 0; i < draftRules.Count; i++)
            draftRules[i]["priority"] = i + 1;
        DraftChanged(hwnd, target);
    }

    private void DraftChanged(nint hwnd, int index)
    {
        rulesEdited = true;
        ShowRuleList(hwnd, index);
    }

    private nint HandleRuleDrag(nint hwnd, DragListInfo* info)
    {
        if (info is null || info->List != GetDlgItem(hwnd, RuleListId))
            return 0;
        int row = LBItemFromPt(info->List, info->Cursor, info->Notification == Dragging);
        nint result = 0;
        switch (info->Notification)
        {
            case DragBegin:
                dragSource = row;
                result = row >= 0 ? 1 : 0;
                break;
            case Dragging:
                if (row >= 0)
                    SendMessageW(info->List, 0x186, (nuint)row, 0);
                result = row >= 0 ? 3 : 1; // DL_MOVECURSOR or DL_STOPCURSOR
                break;
            case DragDropped:
                if (row >= 0)
                    MoveRule(hwnd, dragSource, row);
                else if (dragSource >= 0)
                    SendMessageW(info->List, 0x186, (nuint)dragSource, 0);
                dragSource = -1;
                UpdateRuleActions(hwnd, SelectedRule(hwnd));
                break;
            case DragCancelled:
                if (dragSource >= 0)
                    SendMessageW(info->List, 0x186, (nuint)dragSource, 0);
                dragSource = -1;
                UpdateRuleActions(hwnd, SelectedRule(hwnd));
                break;
        }
        SetWindowLongPtrW(hwnd, 0, result); // DWLP_MSGRESULT
        return 1;
    }

    private void WriteRules(JsonObject document)
    {
        if (!rulesEdited)
            return;
        if (!JsonNode.DeepEquals(document["rules"], originalRules))
            throw new InvalidDataException("规则列表已被其他程序修改。请关闭设置并重新打开后编辑。");
        document["rules"] = SnapshotDraftRules();
    }

    private JsonArray SnapshotDraftRules() => new(draftRules.Select(rule => rule.DeepClone()).ToArray());

    [StructLayout(LayoutKind.Sequential)]
    private struct DragListInfo
    {
        public uint Notification;
        public nint List;
        public Point Cursor;
    }

    [DllImport("comctl32", ExactSpelling = true)]
    private static extern bool MakeDragList(nint list);
    [DllImport("comctl32", ExactSpelling = true)]
    private static extern int LBItemFromPt(nint list, Point cursor, bool autoScroll);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint RegisterWindowMessageW(string name);
}
