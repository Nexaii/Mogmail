using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Dalamud;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Colors;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Utility.Raii;
using Mogmail.Diagnostics;
using Mogmail.Localization;
using Mogmail.UI.Helpers;

namespace Mogmail.UI.Tabs;

public sealed class GeneralTab : ISettingsTab, IDisposable
{
    private const string ResetPopupId = "##MogmailResetConfirm";
    private const int SimplifiedChineseFontNo = 2;

    private readonly Loc.Cached<string> _automaticLabel = new();
    private readonly IFontHandle _namesFont;
    private bool _namesFontWarned;
    private string _glyphNote = "";
    private int _glyphNoteVersion = -1;
    private (int Version, char Missing) _glyphCheckLogged = (-1, '\0');

    public GeneralTab()
    {
        var glyphRanges = LanguageNameGlyphRanges();
        _namesFont = Plugin.PluginInterface.UiBuilder.FontAtlas.NewDelegateFontHandle(e => e.OnPreBuild(tk =>
        {
            var font = tk.AddDalamudDefaultFont(UiBuilder.DefaultFontSizePx);
            tk.AddDalamudAssetFont(DalamudAsset.NotoSansCjkRegular, new SafeFontConfig
            {
                SizePx = UiBuilder.DefaultFontSizePx,
                FontNo = SimplifiedChineseFontNo,
                GlyphRanges = glyphRanges,
                MergeFont = font,
            });
            tk.Font = font;
        }));
    }

    public string Name => Strings.Settings_TabGeneral;

    public string Id => "general";

    public void Dispose()
    {
        _namesFont.Dispose();
    }

    private static ushort[] LanguageNameGlyphRanges()
    {
        var glyphs = new SortedSet<char>();
        foreach (var language in Loc.Languages)
        {
            var automatic = Strings.ResourceManager.GetString(nameof(Strings.General_LanguageAutomatic), CultureInfo.GetCultureInfo(language.CultureName));
            foreach (var c in language.NativeName + language.Tag + automatic)
            {
                if (c >= 0x3000) glyphs.Add(c);
            }
        }

        var ranges = new ushort[glyphs.Count * 2 + 1];
        var i = 0;
        foreach (var c in glyphs)
        {
            ranges[i++] = c;
            ranges[i++] = c;
        }
        return ranges;
    }

    public void Draw()
    {
        if (!ImGui.BeginChild("GeneralTabScroll", new Vector2(0, 0), true)) { ImGui.EndChild(); return; }
        try
        {
            if (Theme.DrawSectionHeader(Strings.General_Deletion, "deletion")) DrawDeletionSection();
            ImGui.Spacing();

            if (Theme.DrawSectionHeader(Strings.General_Notifications, "notifications")) DrawGiftEchoSection();
            ImGui.Spacing();

            if (Theme.DrawSectionHeader(Strings.General_Archive, "archive")) DrawArchiveSection();
            ImGui.Spacing();

            if (Theme.DrawSectionHeader(Strings.General_Language, "language"))
            {
                DrawLanguageSection();
                DrawGlyphNote();
            }
            ImGui.Spacing();

#if DEBUG
            if (Theme.DrawSectionHeader("Pop tracing", "poptrace")) DrawPopTraceSection();
            ImGui.Spacing();
#endif

            DrawResetSection();
        }
        finally
        {
            ImGui.EndChild();
        }
    }

    private static void DrawGiftEchoSection()
    {
        var enabled = Plugin.Config.EnableGiftEcho;
        if (SettingsRows.Checkbox(Strings.General_GiftEcho, ref enabled, Strings.General_GiftEchoHelp))
        {
            Plugin.Config.EnableGiftEcho = enabled;
            Plugin.Config.Save();
        }
    }

    private static void DrawArchiveSection()
    {
        var enabled = Plugin.Config.EnableArchive;
        if (SettingsRows.Checkbox(Strings.General_EnableArchive, ref enabled, Strings.General_EnableArchiveHelp))
        {
            var wasEnabled = Plugin.Config.EnableArchive;
            Plugin.Config.EnableArchive = enabled;
            Plugin.Config.Save();
            if (wasEnabled && !enabled)
                Plugin.Instance.CloseArchiveWindow();
        }

        if (Plugin.Config.EnableArchive)
        {
            if (SettingsRows.PrimaryButton(Strings.General_OpenArchive, Strings.General_OpenArchiveHelp))
                Plugin.Instance.OpenArchiveWindow();
        }
    }

    private static void DrawDeletionSection()
    {
        var confirm = Plugin.Config.ConfirmBeforeDelete;
        if (SettingsRows.Checkbox(Strings.General_ConfirmBeforeDelete, ref confirm, Strings.General_ConfirmBeforeDeleteHelp))
        {
            Plugin.Config.ConfirmBeforeDelete = confirm;
            Plugin.Config.Save();
        }

        var includeGm = Plugin.Config.IncludeGMInSweeps;
        if (SettingsRows.Checkbox(Strings.General_IncludeGM, ref includeGm))
        {
            Plugin.Config.IncludeGMInSweeps = includeGm;
            Plugin.Config.Save();
        }
    }

    private void DrawLanguageSection()
    {
        using var table = ImRaii.Table("languageRows", 2);
        if (!table) return;

        ImGui.TableSetupColumn("##label", ImGuiTableColumnFlags.WidthFixed, ImGui.CalcTextSize(Strings.General_Language).X);
        ImGui.TableSetupColumn("##control", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(Strings.General_Language);
        ImGui.TableNextColumn();

        if (_namesFont.LoadException != null && !_namesFontWarned)
        {
            _namesFontWarned = true;
            Log.Warning($"[Loc] Language names font failed to build, names may show boxes: {_namesFont.LoadException.Message}");
        }

        var automatic = _automaticLabel.Get(nameof(Strings.General_LanguageAutomatic), Loc.AutomaticLanguage.Tag);
        using (_namesFont.Push())
        {
            ImGui.SetNextItemWidth(LanguageComboWidth(automatic));
            if (ImGui.BeginCombo("##language", Loc.IsAutomatic ? automatic : Loc.Current.NativeName))
            {
                if (ImGui.Selectable(automatic, Loc.IsAutomatic)) ChooseLanguage("");
                foreach (var language in Loc.Languages)
                {
                    if (ImGui.Selectable(language.NativeName, !Loc.IsAutomatic && language.Code == Loc.Current.Code))
                        ChooseLanguage(language.Code);
                }
                ImGui.EndCombo();
            }
        }

        ImGui.SameLine();
        ImGui.TextDisabled("(?)");
        if (ImGui.IsItemHovered()) Theme.ShowTooltip(Strings.General_LanguageHelp);
    }

    private void DrawGlyphNote()
    {
        var missing = FirstMissingTabNameGlyph();
        if (_glyphCheckLogged != (Loc.Version, missing))
        {
            _glyphCheckLogged = (Loc.Version, missing);
            var result = missing == '\0' ? "hidden, the font has every tab name character" : $"shown, the font has no {missing}";
            Log.Info($"[Loc] Glyph note {result} ({Loc.Current.CultureName}, Dalamud language {Plugin.PluginInterface.UiLanguage}, Dalamud font {Plugin.PluginInterface.UiBuilder.DefaultFontSpec})");
        }

        if (missing == '\0')
            return;

        if (_glyphNoteVersion != Loc.Version)
        {
            _glyphNote = Loc.Invariant(nameof(Strings.General_GlyphNote), Loc.Current.DalamudName);
            _glyphNoteVersion = Loc.Version;
        }

        using (ImRaii.PushColor(ImGuiCol.Text, ImGuiColors.DalamudYellow))
            ImGui.TextWrapped(_glyphNote);
    }

    private static unsafe char FirstMissingTabNameGlyph()
    {
        var font = ImGui.GetFont();
        ReadOnlySpan<string> names = [Strings.Settings_TabGeneral, Strings.Settings_TabPop];
        foreach (var name in names)
        {
            foreach (var c in name)
            {
                if (font.FindGlyphNoFallback(c) == null) return c;
            }
        }
        return '\0';
    }

    private static float LanguageComboWidth(string automatic)
    {
        var widest = ImGui.CalcTextSize(automatic).X;
        foreach (var language in Loc.Languages)
            widest = System.Math.Max(widest, ImGui.CalcTextSize(language.NativeName).X);
        return widest + ImGui.GetStyle().FramePadding.X * 2f + ImGui.GetFrameHeight();
    }

    private static void ChooseLanguage(string code)
    {
        Plugin.Config.Language = code;
        Plugin.Config.Save();
        Loc.Apply();
    }

#if DEBUG
    private static void DrawPopTraceSection()
    {
        var everyFrame = Plugin.Config.PopTraceEveryFrame;
        if (SettingsRows.Checkbox("Log pop holds every frame", ref everyFrame))
        {
            Plugin.Config.PopTraceEveryFrame = everyFrame;
            Plugin.Config.Save();
        }
    }
#endif

    private static void DrawResetSection()
    {
        ImGui.Separator();
        ImGui.Spacing();

        if (SettingsRows.DangerButton(Strings.General_Reset, Strings.General_ResetHelp))
            ImGui.OpenPopup(ResetPopupId);

        if (!ImGui.BeginPopup(ResetPopupId)) return;

        ImGui.TextUnformatted(Strings.General_ResetQuestion);
        ImGui.Spacing();

        if (SettingsRows.DangerButton(Strings.General_ResetYes))
        {
            Plugin.Config.ResetToDefaults();
            Plugin.Config.Save();
            Loc.Apply();
            ImGui.CloseCurrentPopup();
        }
        ImGui.SameLine();
        if (SettingsRows.PrimaryButton(Strings.Common_Cancel))
            ImGui.CloseCurrentPopup();

        ImGui.EndPopup();
    }
}
