using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Mogmail.Constants;
using Mogmail.Localization;
using Mogmail.Managers;
using Mogmail.Models;

namespace Mogmail.UI;

public sealed class ToolbarWindow : Window
{
    private const float IconicButtonSize = 32f;
    private const float Gap = 5f;
    private const float VerticalOffset = 5f;
    private const float TooltipMargin = 5f;
    private const long OrientationTransitionSuppressMs = 350;

    private static readonly Vector4 ButtonBg = new(0f, 0f, 0f, 0.67f);
    private static readonly Vector4 ButtonHovered = new(0.28f, 0.28f, 0.32f, 0.95f);
    private static readonly Vector4 ButtonActive = new(0.35f, 0.35f, 0.40f, 1.0f);
    private static readonly Vector4 TransparentColor = new(0f, 0f, 0f, 0f);

    private readonly ConfirmDialog _confirmDialog;
    private readonly TakeDeleteConfirmDialog _takeDeleteConfirmDialog;

    private Vector2 _windowPos;
    private Vector2 _windowSize;
    private Vector2 _userWindowPadding;
    private static long _suppressTooltipsUntilMs;

    public ToolbarWindow(ConfirmDialog confirmDialog, TakeDeleteConfirmDialog takeDeleteConfirmDialog)
        : base("##MogmailToolbar",
            ImGuiWindowFlags.NoTitleBar
            | ImGuiWindowFlags.NoResize
            | ImGuiWindowFlags.NoScrollbar
            | ImGuiWindowFlags.NoSavedSettings
            | ImGuiWindowFlags.AlwaysAutoResize
            | ImGuiWindowFlags.NoCollapse
            | ImGuiWindowFlags.NoFocusOnAppearing
            | ImGuiWindowFlags.NoMove)
    {
        _confirmDialog = confirmDialog;
        _takeDeleteConfirmDialog = takeDeleteConfirmDialog;
        IsOpen = true;
        RespectCloseHotkey = false;
        ShowCloseButton = false;
    }

    public override unsafe bool DrawConditions()
    {
        var addon = GetLetterListAddon();
        if (addon == null || !addon->IsVisible) return false;
        if (IsAddonVisible(AddonNames.LetterEditor)) return false;
        return !IsAddonVisible(AddonNames.LetterViewer) || !AllRunsIdle();
    }

    public override void PreDraw()
    {
        ApplyWindowPosition();
        PushWindowStyle();
    }

    public override void PostDraw()
    {
        PopWindowStyle();
    }

    private unsafe void ApplyWindowPosition()
    {
        var attach = EffectiveAttach();
        var addon = GetLetterListAddon();
        if (addon == null) return;

        var node = addon->RootNode;
        if (node == null) return;

        var addonX = node->ScreenX;
        var addonY = node->ScreenY;
        var addonW = addon->GetScaledWidth(true);

        var lastWidth = _windowSize.X > 0 ? _windowSize.X : EstimateInitialWidth();
        var pos = attach switch
        {
            ToolbarAttach.SnappedLeft => new Vector2(addonX - lastWidth - Gap, addonY + VerticalOffset),
            ToolbarAttach.SnappedRight => new Vector2(addonX + addonW + Gap, addonY + VerticalOffset),
            _ => new Vector2(addonX - lastWidth - Gap, addonY),
        };

        ImGui.SetNextWindowPos(pos, ImGuiCond.Always);
    }

    private void PushWindowStyle()
    {
        _userWindowPadding = ImGui.GetStyle().WindowPadding;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(2f, 2f));
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(4f, 4f));
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 4f);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, TransparentColor);
        ImGui.PushStyleColor(ImGuiCol.Border, TransparentColor);
    }

    private static void PopWindowStyle()
    {
        ImGui.PopStyleColor(2);
        ImGui.PopStyleVar(4);
    }

    public override void Draw()
    {
        _windowPos = ImGui.GetWindowPos();
        _windowSize = ImGui.GetWindowSize();

        DrawVertical(ComputeEnabled());
    }

    private void DrawVertical(bool enabled)
    {
        foreach (var id in EnumerateButtons())
            DrawButton(id, enabled);
    }

    private void DrawButton(ButtonId id, bool enabled)
    {
        var spec = GetButtonSpec(id);
        var effective = enabled || spec.AlwaysEnabled;
        using var disabled = ImRaii.Disabled(!effective);

        var clicked = DrawIconicButton(spec);
        var rightClicked = ImGui.IsItemClicked(ImGuiMouseButton.Right);

        if (ImGui.IsItemHovered() && Environment.TickCount64 >= _suppressTooltipsUntilMs)
            DrawPinnedTooltip(spec);

        if (clicked && effective)
        {
            SuppressTooltipsBriefly();
            spec.OnClick();
        }
        else if (rightClicked && effective && spec.OnRightClick != null)
        {
            SuppressTooltipsBriefly();
            spec.OnRightClick();
        }
    }

    private void DrawPinnedTooltip(ButtonSpec spec)
    {
        var itemMin = ImGui.GetItemRectMin();
        var itemMax = ImGui.GetItemRectMax();
        var centerY = (itemMin.Y + itemMax.Y) * 0.5f;
        var toRight = EffectiveAttach() == ToolbarAttach.SnappedRight;

        var anchor = toRight
            ? new Vector2(itemMax.X + TooltipMargin, centerY)
            : new Vector2(itemMin.X - TooltipMargin, centerY);
        var pivot = toRight ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f);

        ImGui.SetNextWindowPos(anchor, ImGuiCond.Always, pivot);
        using (ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, _userWindowPadding))
            Theme.ShowTooltip(spec.Label, spec.Description);
    }

    private static void SuppressTooltipsBriefly()
    {
        _suppressTooltipsUntilMs = Environment.TickCount64 + OrientationTransitionSuppressMs;
    }

    private static bool DrawIconicButton(ButtonSpec spec)
    {
        var size = IconicButtonSize;
        using (ImRaii.PushColor(ImGuiCol.Button, ButtonBg))
        using (ImRaii.PushColor(ImGuiCol.ButtonHovered, ButtonHovered))
        using (ImRaii.PushColor(ImGuiCol.ButtonActive, ButtonActive))
        using (ImRaii.PushColor(ImGuiCol.Text, spec.Color))
        using (ImRaii.PushFont(UiBuilder.IconFont))
        {
            return ImGui.Button($"{spec.Icon.ToIconString()}##{spec.Key}", new Vector2(size, size));
        }
    }

    private IEnumerable<ButtonId> EnumerateButtons()
    {
        yield return ButtonId.Take;
        yield return ButtonId.ReadAll;
        yield return ButtonId.PopNow;
        yield return ButtonId.AutoPopToggle;
        yield return ButtonId.Delete;
        yield return ButtonId.CycleOrientation;
        yield return ButtonId.Settings;
    }

    private ButtonSpec GetButtonSpec(ButtonId id) => id switch
    {
        ButtonId.Take => new ButtonSpec(
            "btn_take",
            Strings.Toolbar_Take,
            FontAwesomeIcon.EnvelopeOpenText,
            Theme.ColorSuccess,
            Strings.Toolbar_TakeHelp,
            OnTakeClicked,
            OnRightClick: OnTakeAndDeleteClicked),
        ButtonId.ReadAll => new ButtonSpec(
            "btn_readall",
            Strings.Toolbar_ReadAll,
            FontAwesomeIcon.EnvelopeOpen,
            Theme.ColorAccent,
            Strings.Toolbar_ReadAllHelp,
            OnReadAllClicked,
            OnRightClick: OnReadAllAndDeleteClicked),
        ButtonId.Delete => new ButtonSpec(
            "btn_delete",
            Strings.Toolbar_Delete,
            FontAwesomeIcon.Times,
            Theme.ColorDanger,
            Strings.Toolbar_DeleteHelp,
            OnDeleteClicked),
        ButtonId.PopNow => new ButtonSpec(
            "btn_popnow",
            Strings.Toolbar_Pop,
            FontAwesomeIcon.BoxOpen,
            Theme.ColorSuccess,
            Strings.Toolbar_PopHelp,
            OnPopNowClicked),
        ButtonId.AutoPopToggle => new ButtonSpec(
            "btn_autopop",
            Plugin.Config.AutoPopAfterTake ? Strings.Toolbar_AutoPopOn : Strings.Toolbar_AutoPopOff,
            Plugin.Config.AutoPopAfterTake ? FontAwesomeIcon.ToggleOn : FontAwesomeIcon.ToggleOff,
            Plugin.Config.AutoPopAfterTake ? Theme.ColorSuccess : Theme.ColorSubdued,
            Strings.Toolbar_AutoPopHelp,
            OnAutoPopToggleClicked,
            AlwaysEnabled: true),
        ButtonId.CycleOrientation => new ButtonSpec(
            "btn_cycle",
            Strings.Toolbar_Side,
            Plugin.Config.ToolbarAttach == ToolbarAttach.SnappedRight
                ? FontAwesomeIcon.ChevronLeft
                : FontAwesomeIcon.ChevronRight,
            Theme.ColorNeutral,
            Strings.Toolbar_SideHelp,
            OnCycleOrientationClicked,
            AlwaysEnabled: true),
        ButtonId.Settings => new ButtonSpec(
            "btn_settings",
            Strings.Toolbar_Settings,
            FontAwesomeIcon.Cog,
            Theme.ColorNeutral,
            Strings.Toolbar_SettingsHelp,
            OnSettingsClicked,
            AlwaysEnabled: true),
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null),
    };

    private static void SetAttach(ToolbarAttach attach)
    {
        Plugin.Config.ToolbarAttach = attach;
        Plugin.Config.Save();
    }

    private static ToolbarAttach EffectiveAttach() => Plugin.Config.ToolbarAttach;

    private static bool ComputeEnabled()
    {
        if (!Plugin.ClientState.IsLoggedIn) return false;
        if (!Plugin.Instance.Mailbox.IsAvailable) return false;
        return AllRunsIdle();
    }

    private static bool AllRunsIdle() =>
        Plugin.Instance.ClaimQueue.IsIdle && Plugin.Instance.PopQueue.IsIdle && Plugin.Instance.ReadAll.IsIdle;

    private static IReadOnlyList<int> BuildCandidates(ClaimAction action, bool includeGM)
    {
        var mailbox = Plugin.Instance.Mailbox;
        var count = (int)mailbox.LoadedLetterCount;
        var result = new List<int>();
        for (var i = 0; i < count; i++)
        {
            if (!includeGM && mailbox.IsGMLetter(i)) continue;
            switch (action)
            {
                case ClaimAction.Take:
                    if (mailbox.LetterHasUnclaimedAttachments(i)) result.Add(i);
                    break;
                case ClaimAction.DeleteEmpty:
                    if (!mailbox.LetterHasUnclaimedAttachments(i)) result.Add(i);
                    break;
                case ClaimAction.DeleteReadEmpty:
                    if (mailbox.IsLetterReadFlag(i) && !mailbox.LetterHasUnclaimedAttachments(i)) result.Add(i);
                    break;
                case ClaimAction.DeleteSystem:
                    if (mailbox.GetLetterCategory(i) == 1) result.Add(i);
                    break;
                case ClaimAction.DeleteAll:
                    result.Add(i);
                    break;
            }
        }
        return result;
    }

    private static int CountGMInMailbox()
    {
        var mailbox = Plugin.Instance.Mailbox;
        var count = (int)mailbox.LoadedLetterCount;
        var n = 0;
        for (var i = 0; i < count; i++) if (mailbox.IsGMLetter(i)) n++;
        return n;
    }

    private static float EstimateInitialWidth() => IconicButtonSize + 20f;

    private static unsafe AtkUnitBase* GetLetterListAddon()
    {
        return Plugin.GameGui.GetAddonByName<AtkUnitBase>(AddonNames.LetterList, 1);
    }

    private static unsafe bool IsAddonVisible(string name)
    {
        var addon = Plugin.GameGui.GetAddonByName<AtkUnitBase>(name, 1);
        return addon != null && addon->IsVisible;
    }

    private static void OnTakeClicked()
    {
        var candidates = BuildCandidates(ClaimAction.Take, includeGM: false);
        if (candidates.Count == 0)
        {
            Common.Chat.Result(Loc.GameText(nameof(Strings.Chat_NoAttachments)));
            return;
        }
        Plugin.Instance.ClaimQueue.StartTake(new RunLabel(nameof(Strings.Run_TakeAttachments)), candidates);
    }

    private void OnTakeAndDeleteClicked()
    {
        var candidates = BuildCandidates(ClaimAction.Take, includeGM: false);
        if (candidates.Count == 0)
        {
            Common.Chat.Result(Loc.GameText(nameof(Strings.Chat_NoAttachments)));
            return;
        }

        if (!Plugin.Config.ConfirmBeforeDelete)
        {
            Plugin.Instance.ClaimQueue.StartTakeAndDelete(new RunLabel(nameof(Strings.Run_TakeAndDelete)), candidates);
            return;
        }

        _takeDeleteConfirmDialog.Show(
            candidates.Count,
            () =>
            {
                var fresh = BuildCandidates(ClaimAction.Take, includeGM: false);
                if (fresh.Count == 0)
                {
                    Common.Chat.Result(Loc.GameText(nameof(Strings.Chat_NoAttachments)));
                    return;
                }
                Plugin.Instance.ClaimQueue.StartTakeAndDelete(new RunLabel(nameof(Strings.Run_TakeAndDelete)), fresh);
            });
    }

    private static void OnSettingsClicked() => Plugin.Instance.OpenSettings();

    private static void OnReadAllClicked()
    {
        Plugin.Instance.ReadAll.Start(new RunLabel(nameof(Strings.Run_ReadAll)), deleteAfter: false);
    }

    private static void OnReadAllAndDeleteClicked()
    {
        Plugin.Instance.ReadAll.Start(new RunLabel(nameof(Strings.Run_ReadAllAndDelete)), deleteAfter: true);
    }

    private static void OnPopNowClicked() => Plugin.Instance.ArmPopInteractive("toolbar pop button");

    private static void OnAutoPopToggleClicked()
    {
        Plugin.Config.AutoPopAfterTake = !Plugin.Config.AutoPopAfterTake;
        Plugin.Config.Save();
    }

    private void OnCycleOrientationClicked()
    {
        var next = NextOrientation(Plugin.Config.ToolbarAttach);
        SetAttach(next);
        SuppressTooltipsBriefly();
    }

    private static ToolbarAttach NextOrientation(ToolbarAttach current) => current switch
    {
        ToolbarAttach.SnappedLeft => ToolbarAttach.SnappedRight,
        ToolbarAttach.SnappedRight => ToolbarAttach.SnappedLeft,
        _ => ToolbarAttach.SnappedLeft,
    };

    private void OnDeleteClicked()
    {
        var includeGM = Plugin.Config.IncludeGMInSweeps;

        if (!Plugin.Config.ConfirmBeforeDelete)
        {
            FireDeleteForScope(Plugin.Config.LastDeleteScope, includeGM);
            return;
        }

        _confirmDialog.Show(
            Plugin.Config.LastDeleteScope,
            scope => BuildScopePreview(scope, includeGM),
            scope =>
            {
                Plugin.Config.LastDeleteScope = scope;
                Plugin.Config.Save();
                FireDeleteForScope(scope, includeGM);
            });
    }

    private static ConfirmDialog.ScopePreview BuildScopePreview(ClaimAction scope, bool includeGM)
    {
        var candidates = BuildCandidates(scope, includeGM);
        var mailbox = Plugin.Instance.Mailbox;
        var skipped = candidates.Count(i => mailbox.LetterHasUnclaimedAttachments(i));
        var actualCount = candidates.Count - skipped;
        var samples = candidates.Take(5).Select(i => mailbox.GetSenderName(i)).ToList();
        var protectedGM = includeGM ? 0 : CountGMInMailbox();
        return new ConfirmDialog.ScopePreview(actualCount, samples, skipped, protectedGM);
    }

    private static void FireDeleteForScope(ClaimAction scope, bool includeGM)
    {
        var label = ScopeLabel(scope);
        var preview = BuildScopePreview(scope, includeGM);
        if (preview.LetterCount == 0)
        {
            Common.Chat.Result(Loc.GameFormat(nameof(Strings.Chat_NoMatchingLetters), label.GameText()));
            return;
        }
        var predicate = BuildDeletePredicate(scope, includeGM);
        var budget = preview.LetterCount + 2;
        Plugin.Instance.ClaimQueue.StartDelete(scope, label, predicate, budget);
    }

    private static RunLabel ScopeLabel(ClaimAction scope) => scope switch
    {
        ClaimAction.DeleteEmpty => new RunLabel(nameof(Strings.Run_DeleteEmpty)),
        ClaimAction.DeleteReadEmpty => new RunLabel(nameof(Strings.Run_DeleteReadEmpty)),
        ClaimAction.DeleteSystem => new RunLabel(nameof(Strings.Run_DeleteSystem)),
        ClaimAction.DeleteAll => new RunLabel(nameof(Strings.Run_DeleteAll)),
        _ => new RunLabel(nameof(Strings.Run_Delete)),
    };

    private static Func<int, bool> BuildDeletePredicate(ClaimAction action, bool includeGM)
    {
        var mailbox = Plugin.Instance.Mailbox;
        return action switch
        {
            ClaimAction.DeleteEmpty => i =>
                (includeGM || !mailbox.IsGMLetter(i))
                && !mailbox.LetterHasUnclaimedAttachments(i),
            ClaimAction.DeleteReadEmpty => i =>
                (includeGM || !mailbox.IsGMLetter(i))
                && mailbox.IsLetterReadFlag(i)
                && !mailbox.LetterHasUnclaimedAttachments(i),
            ClaimAction.DeleteSystem => i =>
                (includeGM || !mailbox.IsGMLetter(i))
                && mailbox.GetLetterCategory(i) == 1,
            ClaimAction.DeleteAll => i =>
                includeGM || !mailbox.IsGMLetter(i),
            _ => _ => false,
        };
    }

    private enum ButtonId { Take, ReadAll, PopNow, Delete, AutoPopToggle, CycleOrientation, Settings }

    private readonly record struct ButtonSpec(
        string Key,
        string Label,
        FontAwesomeIcon Icon,
        Vector4 Color,
        string Description,
        Action OnClick,
        bool AlwaysEnabled = false,
        Action? OnRightClick = null);
}
