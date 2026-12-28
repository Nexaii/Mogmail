using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Colors;
using Dalamud.Interface.ImGuiFileDialog;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Mogmail.Common;
using Mogmail.Diagnostics;
using Mogmail.Localization;

namespace Mogmail.UI;

public enum InfoTab
{
    Changelog,
    Logs,
    Credits
}

public class InfoWindow : Window
{
    private const string Name = "Mogmail";
    public const string SupportUrl = "https://ko-fi.com/nexai";
    public const string IssuesUrl = "https://github.com/Nexaii/Mogmail/issues";

    private static readonly string[] LetterLabels = { nameof(Strings.Info_From), nameof(Strings.Info_To), nameof(Strings.Info_Subject) };

    private readonly Loc.Cached<int, int> _pageText = new();
    private static readonly (float Y, float Width)[] InkBars = [(12f, 0.3f), (20f, 0.22f), (28f, 0.42f), (46f, 0.92f), (54f, 0.86f), (62f, 0.55f)];
    private const int VersionsPerPage = 10;
    private const float EnvelopeHoldMs = 250f;
    private const float EnvelopeTotalMs = 1630f;

    private readonly FileDialogManager _fileDialogManager;
    private readonly bool[] _versionOpen;
    private InfoTab? _pendingTab;
    private int _changelogPage;
    private float _separatorWidth;
    private float _envelopeMs;
    private int _creditsLastFrame;
    private float _cardHeight;

    private static string WindowTitle()
    {
        var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        return version == null
            ? $"{Name}###{Name}Info"
            : $"{Name} {version.Major}.{version.Minor}.{version.Build}.{version.Revision}###{Name}Info";
    }

    public InfoWindow()
        : base(WindowTitle())
    {
        _fileDialogManager = new FileDialogManager();

        _versionOpen = new bool[Changelog.Versions.Length];
        if (_versionOpen.Length > 0) _versionOpen[0] = true;

        Size = new Vector2(640, 460);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public void OpenTo(InfoTab tab)
    {
        _pendingTab = tab;
        IsOpen = true;
    }

    public override void PreDraw()
    {
        _fileDialogManager.Draw();
    }

    public override void Draw()
    {
        if (!ImGui.BeginTabBar("InfoTabs", ImGuiTabBarFlags.None)) return;

        DrawTab(Strings.Info_TabChangelog, "changelog", InfoTab.Changelog, DrawChangelogTab);
        DrawTab(Strings.Info_TabLogs, "logs", InfoTab.Logs, DrawLogsTab);
        DrawTab(Strings.Info_TabCredits, "credits", InfoTab.Credits, DrawCreditsTab);

        ImGui.EndTabBar();
        _pendingTab = null;
    }

    private void DrawTab(string label, string id, InfoTab tab, System.Action body)
    {
        var flags = _pendingTab == tab ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
        if (ImGui.BeginTabItem($"{label}###{id}", flags))
        {
            body();
            ImGui.EndTabItem();
        }
    }

    private void DrawChangelogTab()
    {
        _separatorWidth = ImGui.CalcTextSize("·").X;

        int total = Changelog.Versions.Length;
        int pageCount = System.Math.Max(1, (total + VersionsPerPage - 1) / VersionsPerPage);
        _changelogPage = System.Math.Clamp(_changelogPage, 0, pageCount - 1);

        int start = _changelogPage * VersionsPerPage;
        int end = System.Math.Min(start + VersionsPerPage, total);

        float footerHeight = pageCount > 1
            ? ImGui.GetFrameHeightWithSpacing() + ImGui.GetStyle().ItemSpacing.Y
            : 0f;

        if (ImGui.BeginChild("ChangelogVersions", new Vector2(0f, -footerHeight), false))
        {
            ImGui.Dummy(new Vector2(0f, 2f));
            for (int i = start; i < end; i++)
                DrawVersionFold(i);
        }
        ImGui.EndChild();

        if (pageCount > 1)
            DrawChangelogPager(pageCount);
    }

    private void DrawChangelogPager(int pageCount)
    {
        var style = ImGui.GetStyle();
        ImGui.Separator();

        bool hasPrev = _changelogPage > 0;
        bool hasNext = _changelogPage < pageCount - 1;

        if (!hasPrev) ImGui.BeginDisabled();
        if (ImGui.ArrowButton("clPrev", ImGuiDir.Left) && hasPrev) _changelogPage--;
        if (!hasPrev) ImGui.EndDisabled();

        string label = _pageText.Get(nameof(Strings.Info_Page), _changelogPage + 1, pageCount);
        float labelWidth = ImGui.CalcTextSize(label).X;
        float center = (ImGui.GetContentRegionAvail().X - labelWidth) * 0.5f;

        ImGui.SameLine(0f, center > 0f ? center : style.ItemSpacing.X);
        ImGui.AlignTextToFramePadding();
        ImGui.PushStyleColor(ImGuiCol.Text, style.Colors[(int)ImGuiCol.TextDisabled]);
        ImGui.TextUnformatted(label);
        ImGui.PopStyleColor();

        float nextX = ImGui.GetWindowContentRegionMax().X - ImGui.GetFrameHeight();
        ImGui.SameLine();
        ImGui.SetCursorPosX(nextX);
        if (!hasNext) ImGui.BeginDisabled();
        if (ImGui.ArrowButton("clNext", ImGuiDir.Right) && hasNext) _changelogPage++;
        if (!hasNext) ImGui.EndDisabled();
    }

    private static Vector2 BeginBand()
    {
        var start = ImGui.GetCursorScreenPos();
        var drawList = ImGui.GetWindowDrawList();
        drawList.ChannelsSplit(2);
        drawList.ChannelsSetCurrent(1);
        ImGui.Dummy(new Vector2(0f, ImGui.GetStyle().ItemSpacing.Y * 0.5f));
        return start;
    }

    private static void EndBand(Vector2 start, float width)
    {
        ImGui.Dummy(new Vector2(0f, ImGui.GetStyle().ItemSpacing.Y * 0.5f));

        var drawList = ImGui.GetWindowDrawList();
        float end = ImGui.GetCursorScreenPos().Y;
        drawList.ChannelsSetCurrent(0);
        drawList.AddRectFilled(start, new Vector2(start.X + width, end),
            ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.03f)), 4f);
        drawList.ChannelsMerge();
    }

    private void DrawVersionFold(int index)
    {
        var version = Changelog.Versions[index];
        var style = ImGui.GetStyle();
        var drawList = ImGui.GetWindowDrawList();

        float width = ImGui.GetContentRegionAvail().X;
        float height = ImGui.GetFrameHeight();
        float fontSize = ImGui.GetFontSize();
        var origin = ImGui.GetCursorScreenPos();

        ImGui.PushID(version.Label);
        ImGui.InvisibleButton("fold", new Vector2(width, height));
        bool hovered = ImGui.IsItemHovered();
        if (ImGui.IsItemClicked()) _versionOpen[index] = !_versionOpen[index];
        ImGui.PopID();

        bool open = _versionOpen[index];

        var bandColor = open
            ? new Vector4(0.30f, 0.32f, 0.44f, 0.55f)
            :(index % 2 == 0 ? new Vector4(1f, 1f, 1f, 0.04f) : new Vector4(0f, 0f, 0f, 0f));

        if (hovered) bandColor = style.Colors[(int)ImGuiCol.HeaderHovered];

        if (bandColor.W > 0f)
            drawList.AddRectFilled(origin, new Vector2(origin.X + width, origin.Y + height),
                ImGui.ColorConvertFloat4ToU32(bandColor), 4f);

        uint caretColor = ImGui.ColorConvertFloat4ToU32(style.Colors[(int)ImGuiCol.TextDisabled]);
        float caretCenterX = origin.X + style.FramePadding.X + fontSize * 0.5f;
        float caretCenterY = origin.Y + height * 0.5f;
        float arrow = fontSize * 0.42f;
        if (open)
            drawList.AddTriangleFilled(
                new Vector2(caretCenterX - arrow * 0.55f, caretCenterY - arrow * 0.35f),
                new Vector2(caretCenterX + arrow * 0.55f, caretCenterY - arrow * 0.35f),
                new Vector2(caretCenterX, caretCenterY + arrow * 0.5f), caretColor);
        else
            drawList.AddTriangleFilled(
                new Vector2(caretCenterX - arrow * 0.35f, caretCenterY - arrow * 0.55f),
                new Vector2(caretCenterX - arrow * 0.35f, caretCenterY + arrow * 0.55f),
                new Vector2(caretCenterX + arrow * 0.5f, caretCenterY), caretColor);

        uint accentColor = ImGui.ColorConvertFloat4ToU32(ImGuiColors.DalamudOrange);
        float textX = origin.X + style.FramePadding.X + fontSize + style.ItemInnerSpacing.X;
        float textY = origin.Y + style.FramePadding.Y;
        drawList.AddText(new Vector2(textX, textY), accentColor, version.Label);

        float dateX = textX + ImGui.CalcTextSize(version.Label).X + style.ItemInnerSpacing.X * 2f;
        drawList.AddText(new Vector2(dateX, textY),
            ImGui.ColorConvertFloat4ToU32(style.Colors[(int)ImGuiCol.TextDisabled]), version.Date);

        ImGui.Separator();

        if (open)
        {
            float indent = style.FramePadding.X + fontSize;
            var bodyStart = BeginBand();

            ImGui.Indent(indent);
            float lineX = ImGui.GetCursorPosX() + _separatorWidth + style.ItemInnerSpacing.X * 2f;
            foreach (var line in version.Lines)
            {
                ImGui.TextUnformatted("·");
                ImGui.SameLine(0f, 0f);
                ImGui.SetCursorPosX(lineX);
                ImGui.PushTextWrapPos(0f);
                ImGui.TextUnformatted(line);
                ImGui.PopTextWrapPos();
            }
            ImGui.Unindent(indent);

            EndBand(bodyStart, width);
        }

        ImGui.Dummy(new Vector2(0f, style.ItemSpacing.Y));
    }

    private void DrawLogsTab()
    {
        LogPanel.Draw(_fileDialogManager);
    }

    private void DrawCreditsTab()
    {
        int frame = ImGui.GetFrameCount();
        if (_creditsLastFrame != frame - 1) _envelopeMs = 0f;
        _creditsLastFrame = frame;
        _envelopeMs = System.Math.Min(_envelopeMs + ImGui.GetIO().DeltaTime * 1000f, EnvelopeTotalMs);

        ImGui.Dummy(new Vector2(0f, 2f));
        if (ImGui.BeginChild("CreditsBody", new Vector2(0f, 0f), false))
        {
            float t = _envelopeMs - EnvelopeHoldMs;
            bool playing = _envelopeMs < EnvelopeTotalMs;
            float scale = ImGuiHelpers.GlobalScale;
            var bodyMin = ImGui.GetCursorScreenPos();
            var bodySize = ImGui.GetContentRegionAvail();

            float envelopeWidth = System.MathF.Min(240f * scale, bodySize.X * 0.46f);
            var envelopeSize = new Vector2(envelopeWidth, envelopeWidth * 0.6f);
            float envelopeTop = System.MathF.Max(0f, System.MathF.Min(118f * scale, bodySize.Y - envelopeSize.Y - 40f * scale));
            var envelopeMin = bodyMin + new Vector2((bodySize.X - envelopeSize.X) * 0.5f, envelopeTop);

            var paperSize = envelopeSize - new Vector2(24f * scale, 16f * scale);
            float rise = 1f - System.MathF.Pow(1f - Progress(t, 440f, 860f), 3f);
            var paperMin = envelopeMin + new Vector2(12f * scale, 8f * scale - rise * paperSize.Y * 0.66f);
            float grow = EaseInOut(Progress(t, 900f, 1260f));
            var letterMin = Vector2.Lerp(paperMin, bodyMin, grow);
            var letterSize = Vector2.Lerp(paperSize, new Vector2(bodySize.X, _cardHeight), grow);

            if (playing)
            {
                DrawEnvelope(envelopeMin, envelopeSize, t, false);
                if (grow == 0f) DrawLetterPaper(letterMin, letterSize, t);
                ImGui.PushClipRect(letterMin, letterMin + letterSize, true);
            }

            for (int i = 0; i < Credits.Rows.Length; i++)
            {
                float height = DrawCreditCard(i, Progress(t, 1120f, 1380f));
                if (i == 0) _cardHeight = height;
            }

            if (playing)
            {
                ImGui.PopClipRect();
                DrawEnvelope(envelopeMin, envelopeSize, t, true);
                if (grow > 0f) DrawLetterPaper(letterMin, letterSize, t);
            }
        }
        ImGui.EndChild();
    }

    private static void DrawEnvelope(Vector2 min, Vector2 size, float t, bool front)
    {
        float fade = 1f - Progress(t, 860f, 1120f);
        if (fade <= 0f) return;

        var colors = ImGui.GetStyle().Colors;
        var drawList = ImGui.GetWindowDrawList();
        var windowBg = colors[(int)ImGuiCol.WindowBg] with { W = 1f };
        var separator = colors[(int)ImGuiCol.Separator];
        uint edge = Faded(separator, fade);

        float drop = Progress(t, 860f, 1160f);
        var topLeft = min + new Vector2(0f, drop * drop * drop * 40f * ImGuiHelpers.GlobalScale);
        var topRight = topLeft + new Vector2(size.X, 0f);
        var bottomLeft = topLeft + new Vector2(0f, size.Y);
        var bottomRight = topLeft + size;

        float flap = Progress(t, 180f, 480f);
        var flapTip = topLeft + new Vector2(size.X * 0.5f, (1f - 2f * EaseInOut(flap)) * size.Y * 0.56f);
        bool flapOpen = flapTip.Y <= topLeft.Y;
        var flapLit = Vector4.Lerp(separator, colors[(int)ImGuiCol.CheckMark], System.MathF.Sin(System.MathF.PI * flap));
        uint flapEdge = Faded(flapLit, fade);

        if (!front)
        {
            uint inside = Faded((windowBg * 0.6f) with { W = 1f }, fade);
            drawList.AddRectFilled(topLeft, bottomRight, inside);
            drawList.AddRect(topLeft, bottomRight, edge);
            if (flapOpen)
            {
                drawList.AddTriangleFilled(topRight, topLeft, flapTip, inside);
                drawList.AddTriangle(topRight, topLeft, flapTip, flapEdge);
            }
            return;
        }

        var pocketTip = topLeft + new Vector2(size.X * 0.5f, size.Y * 0.56f);
        var foldTip = topLeft + new Vector2(size.X * 0.5f, size.Y * 0.64f);
        var bottomMid = topLeft + new Vector2(size.X * 0.5f, size.Y);
        uint body = Faded(Opaque(colors[(int)ImGuiCol.FrameBg], windowBg), fade);
        drawList.AddQuadFilled(topLeft, pocketTip, bottomMid, bottomLeft, body);
        drawList.AddQuadFilled(pocketTip, topRight, bottomRight, bottomMid, body);
        drawList.AddLine(topLeft, pocketTip, edge);
        drawList.AddLine(pocketTip, topRight, edge);
        drawList.AddLine(bottomLeft, foldTip, edge);
        drawList.AddLine(bottomRight, foldTip, edge);
        drawList.AddRect(topLeft, bottomRight, edge);

        if (!flapOpen)
        {
            drawList.AddTriangleFilled(topLeft, topRight, flapTip, Faded(Opaque(colors[(int)ImGuiCol.FrameBgHovered], windowBg), fade));
            drawList.AddTriangle(topLeft, topRight, flapTip, flapEdge);
        }

        float seal = 1f - Progress(t, 100f, 260f);
        if (seal <= 0f) return;

        var sealCenter = flapOpen ? new Vector2(flapTip.X, topLeft.Y) : flapTip;
        float radius = 10f * ImGuiHelpers.GlobalScale * (1f + (1f - seal) * 0.3f);
        drawList.AddCircleFilled(sealCenter, radius, Faded(colors[(int)ImGuiCol.CheckMark], seal * fade));
        drawList.AddCircle(sealCenter, radius * 0.58f, Faded(windowBg, 0.55f * seal * fade));
    }

    private static void DrawLetterPaper(Vector2 min, Vector2 size, float t)
    {
        float paper = 1f - Progress(t, 1160f, 1380f);
        if (paper <= 0f) return;

        var colors = ImGui.GetStyle().Colors;
        var drawList = ImGui.GetWindowDrawList();
        float scale = ImGuiHelpers.GlobalScale;
        var windowBg = colors[(int)ImGuiCol.WindowBg] with { W = 1f };
        var max = min + size;
        drawList.AddRectFilled(min, max, Faded(Vector4.Lerp(windowBg, Vector4.One, 0.03f), paper), 4f);
        drawList.AddRect(min, max, Faded(colors[(int)ImGuiCol.Separator], paper), 4f);

        float ink = 1f - Progress(t, 920f, 1100f);
        if (ink <= 0f) return;

        uint inkColor = Faded(colors[(int)ImGuiCol.TextDisabled], 0.45f * ink);
        float inkLeft = min.X + 10f * scale;
        float inkWidth = size.X - 20f * scale;
        foreach (var bar in InkBars)
        {
            float y = min.Y + bar.Y * scale;
            drawList.AddRectFilled(new Vector2(inkLeft, y), new Vector2(inkLeft + inkWidth * bar.Width, y + 3f * scale), inkColor);
        }

        float ruleY = min.Y + 38f * scale;
        drawList.AddLine(new Vector2(inkLeft, ruleY), new Vector2(inkLeft + inkWidth, ruleY), Faded(colors[(int)ImGuiCol.Separator], ink));
    }

    private static float Progress(float t, float from, float to) => System.Math.Clamp((t - from) / (to - from), 0f, 1f);

    private static float EaseInOut(float p) => p < 0.5f ? 4f * p * p * p : 1f - System.MathF.Pow(-2f * p + 2f, 3f) * 0.5f;

    private static Vector4 Opaque(Vector4 color, Vector4 under) => Vector4.Lerp(under, color, color.W) with { W = 1f };

    private static uint Faded(Vector4 color, float alpha) => ImGui.ColorConvertFloat4ToU32(color with { W = color.W * alpha });

    public static void OpenLink(string url)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true,
                Verb = string.Empty,
            });
        }
        catch (System.Exception ex)
        {
            Log.Warning($"[InfoWindow] Failed to open {url}: {ex.Message}");
        }
    }

    private float DrawCreditCard(int index, float alpha)
    {
        var row = Credits.Rows[index];
        var style = ImGui.GetStyle();
        using var fade = ImRaii.PushStyle(ImGuiStyleVar.Alpha, alpha * style.Alpha);

        if (index > 0)
            ImGui.Dummy(new Vector2(0f, style.ItemSpacing.Y));

        float width = ImGui.GetContentRegionAvail().X;
        float padding = style.FramePadding.X * 2f;
        float wrapX = ImGui.GetCursorPosX() + width - padding;
        uint lineColor = ImGui.GetColorU32(ImGuiCol.Separator);
        var letterStart = BeginBand();
        ImGui.Dummy(new Vector2(0f, style.FramePadding.Y));

        ImGui.Indent(padding);
        float labelWidth = 0f;
        foreach (var label in LetterLabels)
            labelWidth = System.Math.Max(labelWidth, ImGui.CalcTextSize(Loc.Text(label)).X);
        float valueX = ImGui.GetCursorPosX() + labelWidth + style.ItemSpacing.X * 2f;
        DrawLetterRow(Loc.Text(LetterLabels[0]), Name, valueX);
        DrawLetterRow(Loc.Text(LetterLabels[1]), row.To, valueX);
        DrawLetterRow(Loc.Text(LetterLabels[2]), row.Subject, valueX);

        var ruleStart = ImGui.GetCursorScreenPos();
        ImGui.GetWindowDrawList().AddLine(ruleStart, new Vector2(ruleStart.X + width - padding * 2f, ruleStart.Y), lineColor);
        ImGui.Dummy(new Vector2(0f, style.ItemSpacing.Y));

        ImGui.PushTextWrapPos(wrapX);
        ImGui.TextUnformatted(row.Note);
        ImGui.PopTextWrapPos();
        ImGui.Unindent(padding);

        ImGui.Dummy(new Vector2(0f, style.FramePadding.Y));
        EndBand(letterStart, width);
        float bottom = ImGui.GetCursorScreenPos().Y;
        ImGui.GetWindowDrawList().AddRect(letterStart, new Vector2(letterStart.X + width, bottom), lineColor, 4f);

        ImGui.Dummy(new Vector2(0f, style.ItemSpacing.Y));
        return bottom - letterStart.Y;
    }

    private static void DrawLetterRow(string label, string value, float valueX)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled]);
        ImGui.TextUnformatted(label);
        ImGui.PopStyleColor();
        ImGui.SameLine(0f, 0f);
        ImGui.SetCursorPosX(valueX);
        ImGui.TextUnformatted(value);
    }
}
