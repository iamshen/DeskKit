using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using DeskKit.Core.Rules;

namespace DeskKit.App;

internal sealed unsafe partial class SettingsCenter
{
    private const int RuleAutomaticId = 119, RuleExclusionLabelId = 120, RuleExclusionId = 121;
    private bool rulesVisited;
    private bool initialAutomatic;
    private string[] initialExclusions = [];

    private void ShowRulesPolicy(nint hwnd)
    {
        if (rulesVisited)
            return;
        rulesVisited = true;
        try
        {
            JsonObject rules = RulesDocument.Read(directory);
            var classifier = RulesDocument.Validate(rules);
            LoadRuleList(hwnd, (JsonArray)rules["rules"]!);
            initialAutomatic = classifier.AutoOrganizeNewFiles;
            initialExclusions = rules["excluded_patterns"] is JsonArray patterns
                ? patterns.Select(pattern => pattern!.GetValue<string>()).ToArray() : [];
            CheckDlgButton(hwnd, RuleAutomaticId, initialAutomatic ? 1u : 0u);
            SetWindowTextW(GetDlgItem(hwnd, RuleExclusionId), string.Join("\r\n", initialExclusions));
        }
        catch (Exception error) when (IsSettingsError(error))
        {
            SetWindowTextW(GetDlgItem(hwnd, RulesStateId), "无法读取整理规则。");
            EnableWindow(GetDlgItem(hwnd, RuleAutomaticId), false);
            EnableWindow(GetDlgItem(hwnd, RuleExclusionId), false);
            EnableWindow(GetDlgItem(hwnd, RuleListId), false);
            EnableWindow(GetDlgItem(hwnd, AddRuleId), false);
            UpdateRuleActions(hwnd, -1);
        }
    }

    private void SaveRulesPolicy(nint hwnd)
    {
        if (!rulesVisited || !IsWindowEnabled(GetDlgItem(hwnd, RuleAutomaticId)))
            return;
        bool automatic = IsDlgButtonChecked(hwnd, RuleAutomaticId) == 1;
        string[] exclusions = ReadRuleLines(hwnd, RuleExclusionId);
        bool automaticChanged = automatic != initialAutomatic;
        bool exclusionsChanged = !initialExclusions.SequenceEqual(exclusions, StringComparer.Ordinal);
        if (!automaticChanged && !exclusionsChanged && !rulesEdited)
            return;
        DesktopClassifier classifier = RulesDocument.Update(directory, rules =>
        {
            WriteRules(rules);
            if (automaticChanged)
                rules["auto_organize_new_files"] = automatic;
            if (exclusionsChanged)
                rules["excluded_patterns"] = new JsonArray(exclusions.Select(pattern => (JsonNode?)JsonValue.Create(pattern)).ToArray());
        });
        initialAutomatic = automatic;
        initialExclusions = exclusions;
        if (rulesEdited)
            originalRules = SnapshotDraftRules();
        rulesEdited = false;
        applyRules?.Invoke(classifier);
    }

    private static string ReadControlText(nint hwnd, int controlId)
    {
        nint control = GetDlgItem(hwnd, controlId);
        var buffer = new char[GetWindowTextLengthW(control) + 1];
        fixed (char* text = buffer)
            return new string(text, 0, GetWindowTextW(control, text, buffer.Length));
    }

    private static string[] ReadRuleLines(nint hwnd, int controlId) =>
        ReadControlText(hwnd, controlId).Split('\n').Select(line => line.TrimEnd('\r'))
            .Where(line => !string.IsNullOrWhiteSpace(line)).ToArray();

    [DllImport("user32")] private static extern bool IsWindowEnabled(nint window);
}
