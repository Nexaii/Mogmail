using System;
using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Mogmail.Localization;
using Mogmail.Services;
using Mogmail.UI.Helpers;

namespace Mogmail.UI.Tabs;

public sealed class PopTab : ISettingsTab
{
    private static readonly PopCategory[] AllCategories = (PopCategory[])Enum.GetValues(typeof(PopCategory));

    private static readonly (string LabelKey, Func<bool> Get, Action<bool> Set)[] SensitiveToggles =
    {
        (nameof(Strings.Pop_AllowFantasia),         () => Plugin.Config.AllowFantasiaInPop,            v => Plugin.Config.AllowFantasiaInPop = v),
        (nameof(Strings.Pop_AllowMsq),              () => Plugin.Config.AllowMsqProgressionInPop,      v => Plugin.Config.AllowMsqProgressionInPop = v),
        (nameof(Strings.Pop_AllowHerosJourney),     () => Plugin.Config.AllowOneHerosJourneyInPop,     v => Plugin.Config.AllowOneHerosJourneyInPop = v),
        (nameof(Strings.Pop_AllowRetainersJourney), () => Plugin.Config.AllowOneRetainersJourneyInPop, v => Plugin.Config.AllowOneRetainersJourneyInPop = v),
    };

    private readonly Loc.Cached<int, int> _categoriesHeader = new();
    private PopCategory[] _displayOrder = [];
    private int _displayOrderVersion = -1;

    public string Name => Strings.Settings_TabPop;

    public string Id => "pop";

    public void Draw()
    {
        if (!ImGui.BeginChild("PopTabScroll", new Vector2(0, 0), true)) { ImGui.EndChild(); return; }
        try
        {
            if (Theme.DrawSectionHeader(Strings.Pop_AutoPop, "autopop")) DrawAutoPopSection();
            ImGui.Spacing();

            var header = _categoriesHeader.Get(nameof(Strings.Pop_Categories), CountEnabled(), AllCategories.Length);
            if (Theme.DrawSectionHeader(header, "popcat")) DrawCategoriesSection();
            ImGui.Spacing();

            if (Theme.DrawSectionHeader(Strings.Pop_Sensitive, "sensitive")) DrawSensitiveSection();
        }
        finally
        {
            ImGui.EndChild();
        }
    }

    private static void DrawAutoPopSection()
    {
        var autoPop = Plugin.Config.AutoPopAfterTake;
        if (SettingsRows.Checkbox(Strings.Pop_AutoPopAfterTake, ref autoPop))
        {
            Plugin.Config.AutoPopAfterTake = autoPop;
            Plugin.Config.Save();
        }
    }

    private void DrawCategoriesSection()
    {
        if (SettingsRows.PrimaryButton(Strings.Pop_EnableAll))
        {
            Plugin.Config.PopCategoryMask = ulong.MaxValue;
            Plugin.Config.Save();
        }
        ImGui.SameLine();
        if (SettingsRows.PrimaryButton(Strings.Pop_DisableAll))
        {
            Plugin.Config.PopCategoryMask = 0UL;
            Plugin.Config.Save();
        }

        ImGui.Spacing();
        DrawCategoryGrid();
    }

    private static void DrawSensitiveSection()
    {
        Theme.HelperText(Strings.Pop_SensitiveNote);
        ImGui.Spacing();

        var flags = ImGuiTableFlags.Borders
                  | ImGuiTableFlags.RowBg
                  | ImGuiTableFlags.NoSavedSettings
                  | ImGuiTableFlags.SizingStretchSame;

        using var table = ImRaii.Table("MogmailSensitiveItems", 1, flags);
        if (!table) return;

        for (var i = 0; i < SensitiveToggles.Length; i++)
        {
            var entry = SensitiveToggles[i];
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            var value = entry.Get();
            if (ImGui.Checkbox($"{Loc.Text(entry.LabelKey)}##sens_{i}", ref value))
            {
                entry.Set(value);
                Plugin.Config.Save();
            }
        }
    }

    private static int CountEnabled()
    {
        var n = 0;
        foreach (var c in AllCategories)
            if (Plugin.Config.IsPopCategoryEnabled(c)) n++;
        return n;
    }

    private PopCategory[] DisplayOrder()
    {
        if (_displayOrderVersion == Loc.Version) return _displayOrder;
        var compare = Strings.Culture!.CompareInfo;
        var ordered = (PopCategory[])AllCategories.Clone();
        Array.Sort(ordered, (a, b) => compare.Compare(
            ItemRegistryClassifier.CategoryLabel(a),
            ItemRegistryClassifier.CategoryLabel(b),
            CompareOptions.IgnoreCase));
        _displayOrder = ordered;
        _displayOrderVersion = Loc.Version;
        return ordered;
    }

    private void DrawCategoryGrid()
    {
        var flags = ImGuiTableFlags.Borders
                  | ImGuiTableFlags.RowBg
                  | ImGuiTableFlags.SizingStretchSame
                  | ImGuiTableFlags.NoSavedSettings
                  | ImGuiTableFlags.PadOuterX;

        using var table = ImRaii.Table("MogmailPopCategoryGrid", 2, flags);
        if (!table) return;

        foreach (var category in DisplayOrder())
        {
            ImGui.TableNextColumn();
            var enabled = Plugin.Config.IsPopCategoryEnabled(category);
            if (ImGui.Checkbox($"{ItemRegistryClassifier.CategoryLabel(category)}##cat_{(int)category}", ref enabled))
            {
                Plugin.Config.SetPopCategoryEnabled(category, enabled);
                Plugin.Config.Save();
            }

            var tooltip = ItemRegistryClassifier.CategoryTooltip(category);
            if (tooltip.Length == 0) continue;
            ImGui.SameLine(0f, ImGui.GetStyle().ItemInnerSpacing.X);
            ImGui.TextDisabled("(?)");
            if (ImGui.IsItemHovered()) Theme.ShowTooltip(tooltip);
        }
    }
}
