using System;
using System.Collections.Generic;
using Dalamud.Game;
using Lumina.Excel.Sheets;
using Mogmail.Diagnostics;

namespace Mogmail.Services;

public enum SensitiveCategory
{
    Fantasia,
    MsqProgression,
    OneHerosJourney,
    OneRetainersJourney,
}

public static class SensitiveItemRegistry
{
    private const uint FantasiaBaseId = 6221;

    private static readonly string[] MsqSuffixes =
    {
        " A Realm Reborn",
        " Heavensward",
        " Stormblood",
        " Shadowbringers",
        " Endwalker",
    };

    private static readonly string[] HerosJourneySuffixes =
    {
        " Journey IV",
        " Journey V",
        " Journey VI",
        " Journey I-IV",
        " Journey I-V",
        " Journey I-VI",
    };

    private static readonly Lazy<IReadOnlyDictionary<uint, SensitiveCategory>> Cache = new(BuildCache);

    public static bool TryGetCategory(uint baseItemId, out SensitiveCategory category) =>
        Cache.Value.TryGetValue(baseItemId, out category);

    private static IReadOnlyDictionary<uint, SensitiveCategory> BuildCache()
    {
        var map = new Dictionary<uint, SensitiveCategory>();
        var sheet = Plugin.Data.GetExcelSheet<Item>(ClientLanguage.English);
        if (sheet == null)
        {
            Log.Warning("[Mogmail] sensitive registry: English Item sheet unavailable. No items will be flagged sensitive.");
            return map;
        }

        foreach (var row in sheet)
        {
            var rowId = row.RowId;
            if (rowId == 0) continue;

            if (rowId == FantasiaBaseId)
            {
                map[rowId] = SensitiveCategory.Fantasia;
                continue;
            }

            var name = row.Name.ExtractText();
            if (string.IsNullOrEmpty(name)) continue;
            if (!name.StartsWith("Tales of Adventure: ", StringComparison.Ordinal)) continue;

            if (TryMatchMsq(name)) { map[rowId] = SensitiveCategory.MsqProgression; continue; }
            if (TryMatchRetainer(name)) { map[rowId] = SensitiveCategory.OneRetainersJourney; continue; }
            if (TryMatchHerosJourney(name)) { map[rowId] = SensitiveCategory.OneHerosJourney; continue; }
        }

        if (!map.ContainsKey(FantasiaBaseId))
            Log.Warning($"[Mogmail] sensitive registry: Fantasia row {FantasiaBaseId} missing from Item sheet. Fantasia protection disabled.");
        if (map.Count < 2)
            Log.Warning($"[Mogmail] sensitive registry: only {map.Count} entries built. Tales of Adventure patterns may have changed.");

        return map;
    }

    private static bool TryMatchMsq(string name)
    {
        foreach (var suffix in MsqSuffixes)
            if (name.EndsWith(suffix, StringComparison.Ordinal)) return true;
        return false;
    }

    private static bool TryMatchRetainer(string name)
    {
        if (!name.StartsWith("Tales of Adventure: One Retainer's Journey ", StringComparison.Ordinal)) return false;
        foreach (var suffix in HerosJourneySuffixes)
            if (name.EndsWith(suffix, StringComparison.Ordinal)) return true;
        return false;
    }

    private static bool TryMatchHerosJourney(string name)
    {
        if (!name.StartsWith("Tales of Adventure: One ", StringComparison.Ordinal)) return false;
        if (name.StartsWith("Tales of Adventure: One Retainer's Journey ", StringComparison.Ordinal)) return false;
        foreach (var suffix in HerosJourneySuffixes)
            if (name.EndsWith(suffix, StringComparison.Ordinal)) return true;
        return false;
    }
}
