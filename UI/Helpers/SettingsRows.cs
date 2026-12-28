using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;

namespace Mogmail.UI.Helpers;

public static class SettingsRows
{
    private static readonly Vector4 DangerHover = new(0.80f, 0.20f, 0.20f, 1.00f);

    public static bool Checkbox(string label, ref bool value, string? tooltip = null)
    {
        var changed = ImGui.Checkbox(label, ref value);
        if (tooltip != null && ImGui.IsItemHovered()) Theme.ShowTooltip(tooltip);
        return changed;
    }

    public static bool PrimaryButton(string label, string? tooltip = null)
    {
        using var color = ImRaii.PushColor(ImGuiCol.ButtonHovered, ImGui.GetStyle().Colors[(int)ImGuiCol.TabHovered]);
        var clicked = ImGui.Button(label);
        if (tooltip != null && ImGui.IsItemHovered()) Theme.ShowTooltip(tooltip);
        return clicked;
    }

    public static bool PrimaryButton(string label, Vector2 size, string? tooltip = null)
    {
        using var color = ImRaii.PushColor(ImGuiCol.ButtonHovered, ImGui.GetStyle().Colors[(int)ImGuiCol.TabHovered]);
        var clicked = ImGui.Button(label, size);
        if (tooltip != null && ImGui.IsItemHovered()) Theme.ShowTooltip(tooltip);
        return clicked;
    }

    public static bool DangerButton(string label, string? tooltip = null)
    {
        using var color = ImRaii.PushColor(ImGuiCol.ButtonHovered, DangerHover)
                                .Push(ImGuiCol.ButtonActive, DangerHover);
        var clicked = ImGui.Button(label);
        if (tooltip != null && ImGui.IsItemHovered()) Theme.ShowTooltip(tooltip);
        return clicked;
    }

    public static bool DangerButton(string label, Vector2 size, string? tooltip = null)
    {
        using var color = ImRaii.PushColor(ImGuiCol.ButtonHovered, DangerHover)
                                .Push(ImGuiCol.ButtonActive, DangerHover);
        var clicked = ImGui.Button(label, size);
        if (tooltip != null && ImGui.IsItemHovered()) Theme.ShowTooltip(tooltip);
        return clicked;
    }

}
