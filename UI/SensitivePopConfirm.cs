using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Dalamud.Utility;
using Mogmail.Localization;
using Mogmail.Services;

namespace Mogmail.UI;

public sealed class SensitivePopConfirm : Window
{
    private Action? _onYes;
    private Action? _onNo;
    private string[] _itemNames = Array.Empty<string>();
    private int _titleVersion = Loc.Version;
    private readonly Loc.Cached<int> _detected = new();

    public SensitivePopConfirm() : base($"{Strings.SensitivePop_Title}###MogmailSensitivePop",
        ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoSavedSettings)
    {
        Size = new Vector2(480, 0);
        SizeCondition = ImGuiCond.Always;
        IsOpen = false;
        ShowCloseButton = false;
        RespectCloseHotkey = true;
    }

    public void Show(IReadOnlyList<uint> eligibleRawItemIds, Action onYes, Action onNo)
    {
        _itemNames = eligibleRawItemIds
            .Select(raw => ItemRegistryClassifier.SensitiveItemName(GetBaseId(raw)))
            .Distinct()
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();
        _onYes = onYes;
        _onNo = onNo;
        IsOpen = true;
    }

    public override void PreDraw()
    {
        if (_titleVersion != Loc.Version)
        {
            WindowName = $"{Strings.SensitivePop_Title}###MogmailSensitivePop";
            _titleVersion = Loc.Version;
        }
        Size = new Vector2(Theme.WindowWidth(480f, ContentWidth()), 0);
    }

    public override void Draw()
    {
        using (ImRaii.PushColor(ImGuiCol.Text, Theme.ColorWarning))
            ImGui.TextUnformatted(DetectedText());

        ImGui.Spacing();
        foreach (var name in _itemNames)
        {
            ImGui.Bullet();
            ImGui.SameLine();
            ImGui.TextWrapped(name);
        }

        ImGui.Spacing();
        ImGui.TextWrapped(Strings.SensitivePop_Warning);
        ImGui.Spacing();
        Theme.HelperText(Strings.SensitivePop_NoHint);
        Theme.SpacingSeparator();

        var no = ImGui.Button(Strings.SensitivePop_No, NoSize());
        ImGui.SameLine();
        using (ImRaii.PushColor(ImGuiCol.Button, Theme.ColorDanger))
        using (ImRaii.PushColor(ImGuiCol.ButtonHovered, Theme.ColorDanger))
        {
            if (ImGui.Button(Strings.SensitivePop_Yes, YesSize()))
            {
                _onYes?.Invoke();
                IsOpen = false;
                _onYes = null;
                _onNo = null;
                return;
            }
        }

        if (no || (ImGui.IsKeyPressed(ImGuiKey.Escape) && !ImGui.IsAnyItemActive()))
        {
            _onNo?.Invoke();
            IsOpen = false;
            _onYes = null;
            _onNo = null;
        }
    }

    private string DetectedText() => _detected.Get(nameof(Strings.SensitivePop_Detected), _itemNames.Length);

    private static Vector2 NoSize() => Theme.ButtonSize(Strings.SensitivePop_No, 140, 28);

    private static Vector2 YesSize() => Theme.ButtonSize(Strings.SensitivePop_Yes, 240, 28);

    private float ContentWidth()
        => Math.Max(ImGui.CalcTextSize(DetectedText()).X, NoSize().X + ImGui.GetStyle().ItemSpacing.X + YesSize().X);

    private static uint GetBaseId(uint rawItemId)
    {
        var (baseId, _) = ItemUtil.GetBaseId(rawItemId);
        return baseId;
    }
}
