using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Mogmail.Localization;

namespace Mogmail.UI;

public sealed class TakeDeleteConfirmDialog : Window
{
    private int _letterCount;
    private Action? _onConfirm;
    private bool _dontAskAgain;
    private int _centerFramesRemaining;
    private int _titleVersion = Loc.Version;
    private readonly Loc.Cached<int> _question = new();

    public TakeDeleteConfirmDialog() : base($"{Strings.TakeDelete_Title}###MogmailTakeDeleteConfirm",
        ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoSavedSettings)
    {
        Size = new Vector2(420, 0);
        SizeCondition = ImGuiCond.Always;
        IsOpen = false;
        ShowCloseButton = false;
        RespectCloseHotkey = true;
    }

    public void Show(int letterCount, Action onConfirm)
    {
        _letterCount = letterCount;
        _onConfirm = onConfirm;
        _dontAskAgain = false;
        _centerFramesRemaining = 2;
        IsOpen = true;
    }

    public override void PreDraw()
    {
        if (_titleVersion != Loc.Version)
        {
            WindowName = $"{Strings.TakeDelete_Title}###MogmailTakeDeleteConfirm";
            _titleVersion = Loc.Version;
        }
        Size = new Vector2(Theme.WindowWidth(420f, ContentWidth()), 0);

        if (_centerFramesRemaining <= 0) return;
        if (MailboxAddonPositioning.TryGetLetterListCenter(out var center))
            ImGui.SetNextWindowPos(center, ImGuiCond.Always, new Vector2(0.5f, 0.5f));
        _centerFramesRemaining--;
    }

    public override void Draw()
    {
        if (_onConfirm == null)
        {
            IsOpen = false;
            return;
        }

        ImGui.TextWrapped(_question.Get(nameof(Strings.TakeDelete_Question), _letterCount));

        ImGui.Spacing();
        Theme.SpacingSeparator();

        var cancelClicked = ImGui.Button(Strings.Common_Cancel, CancelSize());
        ImGui.SameLine();

        using (ImRaii.PushColor(ImGuiCol.Button, Theme.ColorDanger))
        using (ImRaii.PushColor(ImGuiCol.ButtonHovered, Theme.ColorDanger))
        {
            if (ImGui.Button(Strings.TakeDelete_Confirm, ConfirmSize()))
            {
                if (_dontAskAgain)
                {
                    Plugin.Config.ConfirmBeforeDelete = false;
                    Plugin.Config.Save();
                }
                var callback = _onConfirm;
                IsOpen = false;
                callback.Invoke();
                return;
            }
        }

        ImGui.Spacing();
        using (ImRaii.PushColor(ImGuiCol.Text, Theme.ColorSubdued))
            ImGui.Checkbox(Strings.Common_DontAskAgain, ref _dontAskAgain);
        if (ImGui.IsItemHovered())
            Theme.ShowTooltip(Strings.Common_DontAskAgainHelp);

        if (cancelClicked || (ImGui.IsKeyPressed(ImGuiKey.Escape) && !ImGui.IsAnyItemActive()))
            IsOpen = false;
    }

    private static Vector2 CancelSize() => Theme.ButtonSize(Strings.Common_Cancel, 120, 28);

    private static Vector2 ConfirmSize() => Theme.ButtonSize(Strings.TakeDelete_Confirm, 160, 28);

    private static float ContentWidth()
        => Math.Max(CancelSize().X + ImGui.GetStyle().ItemSpacing.X + ConfirmSize().X, Theme.ToggleWidth(Strings.Common_DontAskAgain));
}
