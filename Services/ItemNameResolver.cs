using System;
using Lumina.Excel.Sheets;
using Mogmail.Localization;

namespace Mogmail.Services;

public static class ItemNameResolver
{
    private const uint HighQualityOffset = 1_000_000;
    private const uint CollectableOffset = 500_000;

    public static string Resolve(uint itemId, bool game = false)
    {
        var (baseId, suffixKey) = Normalize(itemId);
        try
        {
            var sheet = Plugin.Data.GetExcelSheet<Item>();
            if (sheet == null) return Fallback(itemId, game);
            if (!sheet.TryGetRow(baseId, out var row)) return Fallback(itemId, game);
            var name = row.Name.ExtractText();
            if (string.IsNullOrEmpty(name)) return Fallback(itemId, game);
            return suffixKey == null ? name : Format(game, nameof(Strings.Item_WithSuffix), name, Text(game, suffixKey));
        }
        catch
        {
            return Fallback(itemId, game);
        }
    }

    private static (uint BaseId, string? SuffixKey) Normalize(uint raw)
    {
        if (raw >= HighQualityOffset) return (raw - HighQualityOffset, nameof(Strings.Item_HQ));
        if (raw >= CollectableOffset) return (raw - CollectableOffset, nameof(Strings.Item_Collectable));
        return (raw, null);
    }

    private static string Fallback(uint itemId, bool game) => Format(game, nameof(Strings.Item_Fallback), itemId);

    private static string Text(bool game, string key) => game ? Loc.GameText(key) : Loc.Text(key);

    private static string Format(bool game, string key, params object[] args) => game ? Loc.GameFormat(key, args) : Loc.Format(key, args);
}
