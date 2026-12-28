using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;

namespace Mogmail.UI;

public static class Theme
{
    public static readonly Vector4 ColorSubdued = new(0.75f, 0.75f, 0.75f, 1.0f);
    public static readonly Vector4 ColorDanger = new(0.85f, 0.30f, 0.30f, 1.0f);
    public static readonly Vector4 ColorWarning = new(0.95f, 0.70f, 0.30f, 1.0f);
    public static readonly Vector4 ColorSuccess = new(0.50f, 0.78f, 0.50f, 1.0f);
    public static readonly Vector4 ColorNeutral = new(0.92f, 0.92f, 0.92f, 1.0f);
    public static readonly Vector4 ColorAccent = new(0.40f, 0.65f, 0.95f, 1.0f);

    public static bool DrawSectionHeader(string label, string id)
    {
        ImGui.SetNextItemOpen(true, ImGuiCond.FirstUseEver);
        return ImGui.CollapsingHeader($"{label}###{id}");
    }

    public static void ShowTooltip(string text, string? detail = null)
    {
        ImGuiP.BeginTooltipEx(ImGuiTooltipFlags.OverridePreviousTooltip, ImGuiWindowFlags.None);
        ImGui.PushTextWrapPos(ImGui.GetFontSize() * 35f);
        ImGui.TextUnformatted(text);
        if (detail != null)
        {
            using (ImRaii.PushColor(ImGuiCol.Text, ColorSubdued))
                ImGui.TextUnformatted(detail);
        }
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
    }

    public static Vector2 ButtonSize(string label, float minWidth, float minHeight)
        => new(Math.Max(minWidth, ImGui.CalcTextSize(label).X + ImGui.GetStyle().FramePadding.X * 2f),
               Math.Max(minHeight, ImGui.GetFrameHeight()));

    public static float ToggleWidth(string label)
        => ImGui.GetFrameHeight() + ImGui.GetStyle().ItemInnerSpacing.X + ImGui.CalcTextSize(label).X;

    public static float WindowWidth(float minWidth, float contentWidth)
        => Math.Max(minWidth, (contentWidth + ImGui.GetStyle().WindowPadding.X * 2f) / ImGuiHelpers.GlobalScale);

    public static void HelperText(string text)
    {
        using (ImRaii.PushColor(ImGuiCol.Text, ColorSubdued))
            ImGui.TextWrapped(text);
    }

    public static void SpacingSeparator()
    {
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
    }
}
