using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Mogmail.Localization;
using Mogmail.Models;

namespace Mogmail.UI;

public sealed class ConfirmDialog : Window
{
    public readonly record struct ScopePreview(
        int LetterCount,
        IReadOnlyList<string> SampleSenders,
        int SkippedAttachmentCount,
        int GmProtectedCount);

    private static readonly (ClaimAction Scope, string LabelKey)[] ScopeOptions =
    {
        (ClaimAction.DeleteEmpty, nameof(Strings.Confirm_ScopeEmpty)),
        (ClaimAction.DeleteReadEmpty, nameof(Strings.Confirm_ScopeReadEmpty)),
        (ClaimAction.DeleteSystem, nameof(Strings.Confirm_ScopeSystem)),
        (ClaimAction.DeleteAll, nameof(Strings.Confirm_ScopeAll)),
    };

    private ClaimAction _scope = ClaimAction.DeleteReadEmpty;
    private Func<ClaimAction, ScopePreview>? _previewProvider;
    private Action<ClaimAction>? _onConfirm;
    private ScopePreview _preview;
    private bool _dontAskAgain;
    private int _centerFramesRemaining;
    private int _titleVersion = Loc.Version;
    private readonly Loc.Cached<int> _willDelete = new();
    private readonly Loc.Cached<int> _moreSenders = new();
    private readonly Loc.Cached<int> _skipped = new();
    private readonly Loc.Cached<int> _gmProtected = new();

    public ConfirmDialog() : base($"{Strings.Confirm_DeleteTitle}###MogmailConfirm",
        ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoSavedSettings)
    {
        Size = new Vector2(460, 0);
        SizeCondition = ImGuiCond.Always;
        IsOpen = false;
        ShowCloseButton = true;
        RespectCloseHotkey = true;
    }

    public void Show(ClaimAction initialScope, Func<ClaimAction, ScopePreview> previewProvider, Action<ClaimAction> onConfirm)
    {
        _scope = initialScope;
        _previewProvider = previewProvider;
        _onConfirm = onConfirm;
        _preview = previewProvider(initialScope);
        _dontAskAgain = false;
        _centerFramesRemaining = 2;
        IsOpen = true;
    }

    public override void PreDraw()
    {
        if (_titleVersion != Loc.Version)
        {
            WindowName = $"{Strings.Confirm_DeleteTitle}###MogmailConfirm";
            _titleVersion = Loc.Version;
        }
        Size = new Vector2(Theme.WindowWidth(460f, ContentWidth()), 0);

        if (_centerFramesRemaining <= 0) return;
        if (MailboxAddonPositioning.TryGetLetterListCenter(out var center))
            ImGui.SetNextWindowPos(center, ImGuiCond.Always, new Vector2(0.5f, 0.5f));
        _centerFramesRemaining--;
    }

    public override void Draw()
    {
        if (_previewProvider == null)
        {
            IsOpen = false;
            return;
        }

        ImGui.TextUnformatted(Strings.Confirm_ChooseScope);
        ImGui.Spacing();

        var scopeIndex = (int)_scope;
        var changed = false;
        foreach (var (option, labelKey) in ScopeOptions)
        {
            if (ImGui.RadioButton(Loc.Text(labelKey), ref scopeIndex, (int)option))
                changed = true;
        }
        if (changed)
        {
            _scope = (ClaimAction)scopeIndex;
            _preview = _previewProvider(_scope);
        }

        ImGui.Spacing();
        Theme.SpacingSeparator();
        ImGui.Spacing();

        ImGui.TextUnformatted(WillDeleteText());

        if (_preview.SampleSenders.Count > 0)
        {
            ImGui.Spacing();
            Theme.HelperText(Strings.Confirm_Senders);
            foreach (var sender in _preview.SampleSenders)
                ImGui.BulletText(sender);
            if (_preview.LetterCount > _preview.SampleSenders.Count)
                Theme.HelperText(_moreSenders.Get(nameof(Strings.Confirm_MoreSenders), _preview.LetterCount - _preview.SampleSenders.Count));
        }

        if (_preview.SkippedAttachmentCount > 0)
        {
            ImGui.Spacing();
            using (ImRaii.PushColor(ImGuiCol.Text, Theme.ColorWarning))
                ImGui.TextWrapped(_skipped.Get(nameof(Strings.Confirm_SkippedAttachments), _preview.SkippedAttachmentCount));
        }

        if (_preview.GmProtectedCount > 0)
        {
            ImGui.Spacing();
            using (ImRaii.PushColor(ImGuiCol.Text, Theme.ColorAccent))
                ImGui.TextWrapped(_gmProtected.Get(nameof(Strings.Confirm_GmProtected), _preview.GmProtectedCount));
        }

        Theme.SpacingSeparator();

        var cancelClicked = ImGui.Button(Strings.Common_Cancel, CancelSize());
        ImGui.SameLine();

        using (ImRaii.Disabled(_preview.LetterCount == 0))
        using (ImRaii.PushColor(ImGuiCol.Button, Theme.ColorDanger))
        using (ImRaii.PushColor(ImGuiCol.ButtonHovered, Theme.ColorDanger))
        {
            if (ImGui.Button(Strings.Confirm_Delete, DeleteSize()))
            {
                if (_dontAskAgain)
                {
                    Plugin.Config.ConfirmBeforeDelete = false;
                    Plugin.Config.Save();
                }
                _onConfirm?.Invoke(_scope);
                IsOpen = false;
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

    private string WillDeleteText() => _willDelete.Get(nameof(Strings.Confirm_WillDelete), _preview.LetterCount);

    private static Vector2 CancelSize() => Theme.ButtonSize(Strings.Common_Cancel, 120, 28);

    private static Vector2 DeleteSize() => Theme.ButtonSize(Strings.Confirm_Delete, 160, 28);

    private float ContentWidth()
    {
        var widest = Math.Max(ImGui.CalcTextSize(Strings.Confirm_ChooseScope).X, ImGui.CalcTextSize(WillDeleteText()).X);
        foreach (var (_, labelKey) in ScopeOptions)
            widest = Math.Max(widest, Theme.ToggleWidth(Loc.Text(labelKey)));
        widest = Math.Max(widest, CancelSize().X + ImGui.GetStyle().ItemSpacing.X + DeleteSize().X);
        return Math.Max(widest, Theme.ToggleWidth(Strings.Common_DontAskAgain));
    }
}
