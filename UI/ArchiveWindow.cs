using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Mogmail.Localization;
using Mogmail.Models;
using Mogmail.Services;
using Mogmail.UI.Helpers;

namespace Mogmail.UI;

public sealed class ArchiveWindow : Window
{
    private static readonly (string LabelKey, int Value)[] CategoryOptions =
    {
        (nameof(Strings.Archive_CategoryAll), -1),
        (nameof(Strings.Archive_CategoryFriends), 0),
        (nameof(Strings.Archive_CategoryGM), 2),
        (nameof(Strings.Archive_CategoryPurchases), 1),
    };

    private string _focusedKey = "";
    private readonly HashSet<string> _selected = new();
    private string? _rangeAnchorKey;
    private string? _dragAnchorKey;
    private bool _dragging;
    private bool _confirmReset;
    private bool _confirmEntryDelete;
    private bool _confirmBatchDelete;
    private string _searchFilter = "";
    private int _categoryIndex;

    private string _searchCacheFor = "";
    private int _searchCacheEntryCount = -1;
    private readonly Dictionary<string, string> _searchTextCache = new();
    private int _searchCacheVersion = -1;

    private int _titleVersion = Loc.Version;
    private readonly Loc.Cached<int> _footer = new();
    private readonly Loc.Cached<int, int> _footerSelected = new();
    private readonly Loc.Cached<int> _selectedText = new();
    private readonly Loc.Cached<int> _hiddenText = new();
    private readonly Loc.Cached<int> _deleteSelectedText = new();
    private readonly Loc.Cached<uint> _gilText = new();
    private readonly Loc.Cached<long> _totalGilText = new();
    private readonly Loc.Cached<long> _totalAttachmentsText = new();
    private readonly Loc.Cached<int> _senderCountText = new();
    private (uint Min, uint Max, int Version, string Text) _range = (0, 0, -1, "");
    private (string Key, int Count, int Version, string[] Lines) _attachments = ("", -1, -1, []);

    public ArchiveWindow() : base($"{Strings.Archive_Title}###MogmailArchive", ImGuiWindowFlags.None)
    {
        Size = new Vector2(800, 500);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(540, 340),
        };
    }

    public override void PreDraw()
    {
        if (_titleVersion == Loc.Version) return;
        WindowName = $"{Strings.Archive_Title}###MogmailArchive";
        _titleVersion = Loc.Version;
    }

    public override void PreOpenCheck()
    {
        if (!Plugin.Config.EnableArchive)
            IsOpen = false;
    }

    public override void Draw()
    {
        if (!Plugin.Config.EnableArchive) return;

        var footerHeight = ImGui.GetFrameHeightWithSpacing();
        if (ImGui.BeginChild("ArchiveScroll", new Vector2(0, -footerHeight), true))
        {
            DrawTopBar();
            ImGui.Spacing();
            DrawFilterRow();
            ImGui.Spacing();
            DrawSplitView();
        }
        ImGui.EndChild();

        DrawFooter();
    }

    private void DrawFooter()
    {
        var count = Plugin.Instance.Archive.EntryCount;
        ImGui.TextUnformatted(_selected.Count > 0
            ? _footerSelected.Get(nameof(Strings.Archive_FooterSelected), count, _selected.Count)
            : _footer.Get(nameof(Strings.Archive_Footer), count));
    }

    private void DrawTopBar()
    {
        if (_confirmReset)
        {
            DrawResetConfirmInline();
            return;
        }

        if (SettingsRows.PrimaryButton(Strings.Archive_ExportAll, Strings.Archive_ExportAllHelp))
            OpenExportAllDialog();
        ImGui.SameLine();
        if (SettingsRows.DangerButton(Strings.Archive_ResetAll, Strings.Archive_ResetAllHelp))
            _confirmReset = true;
    }

    private void DrawResetConfirmInline()
    {
        using (ImRaii.PushColor(ImGuiCol.Text, Theme.ColorWarning))
            ImGui.TextUnformatted(Strings.Archive_ResetQuestion);
        ImGui.SameLine();
        using var id = ImRaii.PushId("archive-reset");
        if (SettingsRows.DangerButton(Strings.Common_Yes, Theme.ButtonSize(Strings.Common_Yes, 80, 22)))
        {
            Plugin.Instance.Archive.Reset();
            ClearSelection();
            _confirmReset = false;
        }
        ImGui.SameLine();
        if (SettingsRows.PrimaryButton(Strings.Common_Cancel, Theme.ButtonSize(Strings.Common_Cancel, 80, 22)))
            _confirmReset = false;
    }

    private void DrawFilterRow()
    {
        ImGui.SetNextItemWidth(Math.Max(260f, ImGui.CalcTextSize(Strings.Archive_SearchHint).X + ImGui.GetStyle().FramePadding.X * 2f));
        ImGui.InputTextWithHint("##archive-search", Strings.Archive_SearchHint, ref _searchFilter, 96);

        ImGui.SameLine();
        ImGui.SetNextItemWidth(CategoryComboWidth());
        if (ImGui.BeginCombo("##archive-category", Loc.Text(CategoryOptions[_categoryIndex].LabelKey)))
        {
            for (var i = 0; i < CategoryOptions.Length; i++)
            {
                var isSelected = _categoryIndex == i;
                if (ImGui.Selectable(Loc.Text(CategoryOptions[i].LabelKey), isSelected))
                    _categoryIndex = i;
                if (isSelected) ImGui.SetItemDefaultFocus();
            }
            ImGui.EndCombo();
        }
    }

    private void DrawSplitView()
    {
        var entries = OrderedEntries();
        var listSize = new Vector2(260f, 0f);
        var detailSize = new Vector2(0f, 0f);

        if (ImGui.BeginChild("ArchiveList", listSize, true))
        {
            DrawListEntries(entries);
            if (entries.Count == 0)
                Theme.HelperText(Strings.Archive_NoMatches);
        }
        ImGui.EndChild();

        ImGui.SameLine();

        if (ImGui.BeginChild("ArchiveDetail", detailSize, true))
        {
            DrawDetailRegion();
        }
        ImGui.EndChild();
    }

    private void DrawListEntries(List<ArchiveEntry> entries)
    {
        var width = Math.Max(2, entries.Count.ToString().Length);
        var format = "D" + width;
        var io = ImGui.GetIO();

        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var number = (i + 1).ToString(format);
            var label = $"{number}. {FormatDateShort(entry.Timestamp)} - {entry.Sender}";
            var isSelected = _selected.Contains(entry.Key);

            if (ImGui.Selectable($"{label}##{entry.Key}", isSelected))
                HandleRowClick(entry.Key, entries, io.KeyCtrl, io.KeyShift);

            if (!io.KeyShift && !io.KeyCtrl && ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
                HandleRowDrag(entry.Key, entries);
        }

        if (_dragging && !ImGui.IsMouseDown(ImGuiMouseButton.Left))
            _dragging = false;
    }

    private void HandleRowClick(string key, List<ArchiveEntry> entries, bool ctrl, bool shift)
    {
        _confirmEntryDelete = false;
        _confirmBatchDelete = false;

        if (shift && _rangeAnchorKey != null)
        {
            if (SelectRange(entries, _rangeAnchorKey, key, additive: ctrl))
            {
                _focusedKey = key;
                return;
            }
        }

        if (ctrl)
        {
            if (!_selected.Add(key)) _selected.Remove(key);
            _rangeAnchorKey = key;
            _focusedKey = _selected.Contains(key) ? key : "";
            return;
        }

        _selected.Clear();
        _selected.Add(key);
        _rangeAnchorKey = key;
        _focusedKey = key;
    }

    private void HandleRowDrag(string key, List<ArchiveEntry> entries)
    {
        _confirmEntryDelete = false;
        _confirmBatchDelete = false;

        if (!_dragging)
        {
            _dragging = true;
            _dragAnchorKey = _rangeAnchorKey ?? key;
        }

        if (_dragAnchorKey == null) return;
        if (SelectRange(entries, _dragAnchorKey, key, additive: false))
            _focusedKey = key;
    }

    private bool SelectRange(List<ArchiveEntry> entries, string fromKey, string toKey, bool additive)
    {
        var fromIndex = entries.FindIndex(e => e.Key == fromKey);
        var toIndex = entries.FindIndex(e => e.Key == toKey);
        if (fromIndex < 0 || toIndex < 0) return false;

        var lo = Math.Min(fromIndex, toIndex);
        var hi = Math.Max(fromIndex, toIndex);
        if (!additive) _selected.Clear();
        for (var i = lo; i <= hi; i++)
            _selected.Add(entries[i].Key);
        return true;
    }

    private void DrawDetailRegion()
    {
        if (_selected.Count >= 2)
        {
            DrawBatchPane();
            return;
        }

        if (!Plugin.Instance.Archive.TryGetEntry(_focusedKey, out var selected))
        {
            Theme.HelperText(Strings.Archive_PickLetter);
            return;
        }
        DrawDetailPane(selected);
    }

    private void DrawDetailPane(ArchiveEntry entry)
    {
        var labelWidth = Math.Max(Math.Max(ImGui.CalcTextSize(Strings.Archive_From).X, ImGui.CalcTextSize(Strings.Archive_Date).X),
            Math.Max(ImGui.CalcTextSize(Strings.Archive_Category).X, ImGui.CalcTextSize(Strings.Archive_Gil).X));
        if (BeginFields("archiveDetailFields", labelWidth))
        {
            DrawFieldRow(Strings.Archive_From, entry.Sender);
            DrawFieldRow(Strings.Archive_Date, FormatTimestamp(entry.Timestamp));
            DrawFieldRow(Strings.Archive_Category, MailArchiveService.CategoryLabel(entry.Category));
            if (entry.Gil > 0)
                DrawFieldRow(Strings.Archive_Gil, _gilText.Get(nameof(Strings.Common_Number), entry.Gil));
            ImGui.EndTable();
        }

        if (entry.Attachments.Count > 0)
        {
            ImGui.Spacing();
            Theme.HelperText(Strings.Archive_Attachments);
            foreach (var line in AttachmentLines(entry))
                ImGui.BulletText(line);
        }

        ImGui.Spacing();
        Theme.HelperText(Strings.Archive_Body);
        ImGui.TextWrapped(ResolveBodyDisplay(entry));

        ImGui.Spacing();
        Theme.SpacingSeparator();
        DrawEntryActions(entry);
    }

    private void DrawBatchPane()
    {
        var archive = Plugin.Instance.Archive;
        var resolved = _selected
            .Select(k => archive.TryGetEntry(k, out var e) ? e : null)
            .Where(e => e != null)
            .Select(e => e!)
            .ToList();

        if (resolved.Count == 0)
        {
            ClearSelection();
            Theme.HelperText(Strings.Archive_PickLetter);
            return;
        }

        var visibleKeys = new HashSet<string>(OrderedEntries().Select(e => e.Key));
        var hidden = resolved.Count(e => !visibleKeys.Contains(e.Key));

        ImGui.TextUnformatted(_selectedText.Get(nameof(Strings.Archive_Selected), resolved.Count));
        if (hidden > 0)
            Theme.HelperText(_hiddenText.Get(nameof(Strings.Archive_Hidden), hidden));

        ImGui.Spacing();
        var totalGil = resolved.Sum(e => (long)e.Gil);
        var totalAttachments = resolved.Sum(e => e.Attachments.Sum(a => (long)a.Count));
        var senderCount = resolved.Select(e => e.Sender).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var minTs = resolved.Min(e => e.Timestamp);
        var maxTs = resolved.Max(e => e.Timestamp);

        var labelWidth = Math.Max(Math.Max(ImGui.CalcTextSize(Strings.Archive_TotalGil).X, ImGui.CalcTextSize(Strings.Archive_TotalAttachments).X),
            Math.Max(ImGui.CalcTextSize(Strings.Archive_Senders).X, ImGui.CalcTextSize(Strings.Archive_Range).X));
        if (BeginFields("archiveBatchFields", labelWidth))
        {
            if (totalGil > 0)
                DrawFieldRow(Strings.Archive_TotalGil, _totalGilText.Get(nameof(Strings.Common_Number), totalGil));
            if (totalAttachments > 0)
                DrawFieldRow(Strings.Archive_TotalAttachments, _totalAttachmentsText.Get(nameof(Strings.Common_Number), totalAttachments));
            DrawFieldRow(Strings.Archive_Senders, _senderCountText.Get(nameof(Strings.Common_Number), senderCount));
            DrawFieldRow(Strings.Archive_Range, RangeText(minTs, maxTs));
            ImGui.EndTable();
        }

        ImGui.Spacing();
        Theme.SpacingSeparator();

        if (SettingsRows.PrimaryButton(Strings.Archive_ExportSelected, Strings.Archive_ExportSelectedHelp))
            OpenExportSelectedDialog(resolved);
        ImGui.SameLine();
        if (SettingsRows.PrimaryButton(Strings.Archive_ClearSelection))
            ClearSelection();
        ImGui.Spacing();
        DrawBatchDeleteControls(resolved.Count);
    }

    private void DrawBatchDeleteControls(int count)
    {
        if (!_confirmBatchDelete)
        {
            if (SettingsRows.DangerButton(Strings.Archive_DeleteSelected, Strings.Archive_DeleteSelectedHelp))
                _confirmBatchDelete = true;
            return;
        }

        using (ImRaii.PushColor(ImGuiCol.Text, Theme.ColorWarning))
            ImGui.TextWrapped(_deleteSelectedText.Get(nameof(Strings.Archive_DeleteSelectedQuestion), count));

        using var id = ImRaii.PushId("batch-del");
        if (SettingsRows.DangerButton(Strings.Common_Yes, Theme.ButtonSize(Strings.Common_Yes, 80, 24)))
        {
            var keys = _selected.ToArray();
            Plugin.Instance.Archive.DeleteEntries(keys);
            ClearSelection();
            _confirmBatchDelete = false;
        }
        ImGui.SameLine();
        if (SettingsRows.PrimaryButton(Strings.Common_Cancel, Theme.ButtonSize(Strings.Common_Cancel, 80, 24)))
            _confirmBatchDelete = false;
    }

    private void DrawEntryActions(ArchiveEntry entry)
    {
        if (SettingsRows.PrimaryButton(Strings.Archive_Export, Strings.Archive_ExportHelp))
            OpenSingleExportDialog(entry);
        ImGui.Spacing();
        DrawEntryDeleteControls(entry.Key);
    }

    private void DrawEntryDeleteControls(string key)
    {
        if (!_confirmEntryDelete)
        {
            if (SettingsRows.DangerButton(Strings.Archive_DeleteEntry, Strings.Archive_DeleteEntryHelp))
                _confirmEntryDelete = true;
            return;
        }

        using (ImRaii.PushColor(ImGuiCol.Text, Theme.ColorWarning))
            ImGui.TextWrapped(Strings.Archive_DeleteEntryQuestion);

        using var id = ImRaii.PushId("entry-del");
        if (SettingsRows.DangerButton(Strings.Common_Yes, Theme.ButtonSize(Strings.Common_Yes, 80, 24)))
        {
            Plugin.Instance.Archive.DeleteEntry(key);
            _selected.Remove(key);
            if (_focusedKey == key) _focusedKey = "";
            if (_rangeAnchorKey == key) _rangeAnchorKey = null;
            _confirmEntryDelete = false;
        }
        ImGui.SameLine();
        if (SettingsRows.PrimaryButton(Strings.Common_Cancel, Theme.ButtonSize(Strings.Common_Cancel, 80, 24)))
            _confirmEntryDelete = false;
    }

    private void ClearSelection()
    {
        _selected.Clear();
        _focusedKey = "";
        _rangeAnchorKey = null;
        _dragAnchorKey = null;
        _dragging = false;
        _confirmEntryDelete = false;
        _confirmBatchDelete = false;
    }

    private static string ResolveBodyDisplay(ArchiveEntry entry)
    {
        var cleaned = SanitizeForDisplay(entry.Body);
        if (!string.IsNullOrEmpty(cleaned)) return cleaned;
        if (entry.Read) return Strings.Archive_BodyEmpty;
        return Strings.Archive_BodyUnread;
    }

    private static string SanitizeForDisplay(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        var sb = new System.Text.StringBuilder(raw.Length);
        foreach (var ch in raw)
        {
            if (ch == '\n' || ch == '\r' || ch == '\t') { sb.Append(ch); continue; }
            if (ch < 0x20) continue;
            if (ch == 0x7F) continue;
            if (ch == '�') continue;
            sb.Append(ch);
        }
        return sb.ToString().Trim();
    }

    private List<ArchiveEntry> OrderedEntries()
    {
        var filter = _searchFilter.Trim();
        var lowered = filter.ToLowerInvariant();
        var categoryFilter = CategoryOptions[_categoryIndex].Value;

        EnsureSearchCacheCurrent();

        IEnumerable<ArchiveEntry> source = Plugin.Instance.Archive.SnapshotEntries();
        if (categoryFilter >= 0)
            source = source.Where(e => e.Category == categoryFilter);
        if (lowered.Length > 0)
            source = source.Where(e => _searchTextCache.TryGetValue(e.Key, out var text) && text.Contains(lowered));
        return source.OrderByDescending(e => e.Timestamp).ToList();
    }

    private void EnsureSearchCacheCurrent()
    {
        var entries = Plugin.Instance.Archive.SnapshotEntries();
        var characterKey = Plugin.Instance.Archive.LoadedContentId.ToString("X");
        if (_searchCacheFor == characterKey && _searchCacheEntryCount == entries.Count && _searchCacheVersion == Loc.Version) return;
        _searchTextCache.Clear();
        foreach (var entry in entries)
            _searchTextCache[entry.Key] = BuildSearchableText(entry);
        _searchCacheFor = characterKey;
        _searchCacheEntryCount = entries.Count;
        _searchCacheVersion = Loc.Version;
    }

    private static string BuildSearchableText(ArchiveEntry entry)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(entry.Sender).Append(' ');
        sb.Append(entry.Body).Append(' ');
        sb.Append(FormatTimestamp(entry.Timestamp)).Append(' ');
        foreach (var a in entry.Attachments)
        {
            sb.Append(LookupItemName(a.ItemId)).Append(' ');
        }
        return sb.ToString().ToLowerInvariant();
    }

    private void OpenExportAllDialog()
    {
        var character = SanitizeFileNameComponent(Plugin.Instance.Archive.CurrentCharacterLabel());
        var defaultName = $"mogmail-archive-{character}-{DateTime.Now:yyyy-MM-dd}";
        Plugin.FileDialogManager.SaveFileDialog(
            "Export Mogmail Archive",
            "Markdown{.md}",
            defaultName,
            ".md",
            (success, path) =>
            {
                if (!success || string.IsNullOrEmpty(path)) return;
                WriteExportAll(EnsureMarkdownExtension(path));
            });
    }

    private void OpenSingleExportDialog(ArchiveEntry entry)
    {
        var character = SanitizeFileNameComponent(Plugin.Instance.Archive.CurrentCharacterLabel());
        var senderTag = SanitizeFileNameComponent(entry.Sender);
        var stamp = FormatTimestampForFilename(entry.Timestamp);
        var defaultName = $"mogmail-letter-{character}-{senderTag}-{stamp}";
        var key = entry.Key;
        Plugin.FileDialogManager.SaveFileDialog(
            "Export Letter",
            "Markdown{.md}",
            defaultName,
            ".md",
            (success, path) =>
            {
                if (!success || string.IsNullOrEmpty(path)) return;
                WriteSingleExport(key, EnsureMarkdownExtension(path));
            });
    }

    private void OpenExportSelectedDialog(List<ArchiveEntry> selected)
    {
        var character = SanitizeFileNameComponent(Plugin.Instance.Archive.CurrentCharacterLabel());
        var defaultName = $"mogmail-selection-{character}-{DateTime.Now:yyyy-MM-dd}-{selected.Count}entries";
        var snapshot = selected.OrderByDescending(e => e.Timestamp).ToList();
        Plugin.FileDialogManager.SaveFileDialog(
            "Export Selected Letters",
            "Markdown{.md}",
            defaultName,
            ".md",
            (success, path) =>
            {
                if (!success || string.IsNullOrEmpty(path)) return;
                WriteSelectedExport(snapshot, EnsureMarkdownExtension(path));
            });
    }

    private void WriteExportAll(string path)
    {
        var entries = OrderedEntries();
        if (entries.Count == 0)
        {
            Common.Chat.Result(Loc.GameText(nameof(Strings.Chat_ExportNothing)));
            return;
        }

        var filterDescription = BuildFilterDescription();
        var markdown = Plugin.Instance.Archive.BuildMarkdownExport(entries, filterDescription, LookupItemName);
        try
        {
            File.WriteAllText(path, markdown);
            Common.Chat.Result(Loc.GameFormat(nameof(Strings.Chat_Exported), entries.Count, path));
        }
        catch (Exception ex)
        {
            Common.Chat.Warn(Loc.GameFormat(nameof(Strings.Chat_ExportFailed), ex.Message));
        }
    }

    private void WriteSingleExport(string key, string path)
    {
        if (!Plugin.Instance.Archive.TryGetEntry(key, out var entry))
        {
            Common.Chat.Warn(Loc.GameText(nameof(Strings.Chat_ExportNotFound)));
            return;
        }
        var markdown = Plugin.Instance.Archive.BuildSingleEntryMarkdown(entry, LookupItemName);
        try
        {
            File.WriteAllText(path, markdown);
            Common.Chat.Result(Loc.GameFormat(nameof(Strings.Chat_ExportedOne), path));
        }
        catch (Exception ex)
        {
            Common.Chat.Warn(Loc.GameFormat(nameof(Strings.Chat_ExportFailed), ex.Message));
        }
    }

    private void WriteSelectedExport(List<ArchiveEntry> entries, string path)
    {
        if (entries.Count == 0)
        {
            Common.Chat.Result(Loc.GameText(nameof(Strings.Chat_ExportNothing)));
            return;
        }
        var markdown = Plugin.Instance.Archive.BuildMarkdownExport(entries, Loc.Format(nameof(Strings.Export_FilterSelection), entries.Count), LookupItemName);
        try
        {
            File.WriteAllText(path, markdown);
            Common.Chat.Result(Loc.GameFormat(nameof(Strings.Chat_Exported), entries.Count, path));
        }
        catch (Exception ex)
        {
            Common.Chat.Warn(Loc.GameFormat(nameof(Strings.Chat_ExportFailed), ex.Message));
        }
    }

    private static string EnsureMarkdownExtension(string path)
        => path.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ? path : path + ".md";

    private static string FormatTimestampForFilename(uint epochSeconds)
    {
        try
        {
            var dt = DateTimeOffset.FromUnixTimeSeconds(epochSeconds).LocalDateTime;
            return dt.ToString("yyyy-MM-dd-HHmm");
        }
        catch
        {
            return epochSeconds.ToString();
        }
    }

    private string BuildFilterDescription()
    {
        var parts = new List<string>();
        var category = CategoryOptions[_categoryIndex];
        if (category.Value >= 0) parts.Add(Loc.Format(nameof(Strings.Export_FilterCategory), Loc.Text(category.LabelKey)));
        var search = _searchFilter.Trim();
        if (search.Length > 0) parts.Add(Loc.Format(nameof(Strings.Export_FilterSearch), search));
        return string.Join(Loc.Text(nameof(Strings.Common_ListSeparator)), parts);
    }

    private static string SanitizeFileNameComponent(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "character";
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new System.Text.StringBuilder(raw.Length);
        foreach (var ch in raw)
        {
            if (Array.IndexOf(invalid, ch) >= 0) { sb.Append('_'); continue; }
            if (ch == ' ' || ch == '@') { sb.Append('_'); continue; }
            sb.Append(ch);
        }
        var result = sb.ToString().Trim('_');
        return result.Length == 0 ? "character" : result;
    }

    private static string FormatTimestamp(uint epochSeconds)
    {
        try
        {
            var dt = DateTimeOffset.FromUnixTimeSeconds(epochSeconds).LocalDateTime;
            return dt.ToString("yyyy-MM-dd HH:mm");
        }
        catch
        {
            return epochSeconds.ToString();
        }
    }

    private static string FormatDateShort(uint epochSeconds)
    {
        try
        {
            var dt = DateTimeOffset.FromUnixTimeSeconds(epochSeconds).LocalDateTime;
            return dt.ToString("dd/MM/yy HH:mm");
        }
        catch
        {
            return epochSeconds.ToString();
        }
    }

    private static float CategoryComboWidth()
    {
        var widest = 0f;
        foreach (var (labelKey, _) in CategoryOptions)
            widest = Math.Max(widest, ImGui.CalcTextSize(Loc.Text(labelKey)).X);
        return Math.Max(180f, widest + ImGui.GetStyle().FramePadding.X * 2f + ImGui.GetFrameHeight());
    }

    private static bool BeginFields(string id, float labelWidth)
    {
        if (!ImGui.BeginTable(id, 2)) return false;
        ImGui.TableSetupColumn("##label", ImGuiTableColumnFlags.WidthFixed, labelWidth);
        ImGui.TableSetupColumn("##value", ImGuiTableColumnFlags.WidthStretch);
        return true;
    }

    private static void DrawFieldRow(string label, string value)
    {
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        ImGui.TextUnformatted(label);
        ImGui.TableNextColumn();
        ImGui.TextUnformatted(value);
    }

    private string RangeText(uint min, uint max)
    {
        if (_range.Min != min || _range.Max != max || _range.Version != Loc.Version)
            _range = (min, max, Loc.Version, Loc.Format(nameof(Strings.Archive_RangeValue), FormatDateShort(min), FormatDateShort(max)));
        return _range.Text;
    }

    private string[] AttachmentLines(ArchiveEntry entry)
    {
        if (_attachments.Key == entry.Key && _attachments.Count == entry.Attachments.Count && _attachments.Version == Loc.Version)
            return _attachments.Lines;
        var lines = new string[entry.Attachments.Count];
        for (var i = 0; i < lines.Length; i++)
        {
            var a = entry.Attachments[i];
            var name = LookupItemName(a.ItemId);
            lines[i] = a.Count > 1 ? Loc.Format(nameof(Strings.Archive_ItemCount), name, a.Count) : name;
        }
        _attachments = (entry.Key, entry.Attachments.Count, Loc.Version, lines);
        return lines;
    }

    private static string LookupItemName(uint itemId) => ItemNameResolver.Resolve(itemId);
}
