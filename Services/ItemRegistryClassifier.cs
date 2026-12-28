using Dalamud.Utility;
using Lumina.Excel.Sheets;
using Mogmail.Localization;

namespace Mogmail.Services;

public enum PopCategory
{
    Minion = 0,
    Barding = 1,
    Mount = 2,
    SecretRecipeBook = 3,
    UnlockLink = 4,
    TripleTriadCard = 5,
    FolkloreTome = 6,
    FieldNotes = 7,
    Ornament = 8,
    OrchestrionRoll = 9,
    FramersKit = 10,
    Glasses = 11,
    CompanySealVouchers = 12,
    OccultRecords = 13,
    SoulShards = 14,
    Gifts = 15,
}

public static class ItemRegistryClassifier
{
    private const uint WrappedGiftItemId = 51268;

    public static bool IsGift(uint baseItemId) => baseItemId == WrappedGiftItemId;

    public static bool IsSensitive(uint baseItemId) => SensitiveItemRegistry.TryGetCategory(baseItemId, out _);

    public static bool TryGetSensitiveCategory(uint baseItemId, out SensitiveCategory category) =>
        SensitiveItemRegistry.TryGetCategory(baseItemId, out category);

    public static string SensitiveItemName(uint baseItemId) => ItemNameResolver.Resolve(baseItemId);

    public static bool IsBlacklistedFromPop(uint baseItemId) => PopBlacklistRegistry.Contains(baseItemId);

    public static bool TryClassify(uint rawItemId, out PopCategory category, out uint baseItemId)
    {
        category = default;
        baseItemId = 0;
        var (b, _) = ItemUtil.GetBaseId(rawItemId);
        baseItemId = b;
        if (IsGift(b)) { category = PopCategory.Gifts; return true; }
        var sheet = Plugin.Data.GetExcelSheet<Item>();
        if (!sheet.TryGetRow(b, out var item)) return false;
        if (item.ItemAction.RowId == 0) return false;
        return TryMapActionType(item.ItemAction.Value.Action.RowId, out category);
    }

    public static bool IsAlreadyUnlocked(uint baseItemId)
    {
        var sheet = Plugin.Data.GetExcelSheet<Item>();
        if (!sheet.TryGetRow(baseItemId, out var item)) return false;
        if (!Plugin.UnlockState.IsItemUnlockable(item)) return false;
        return Plugin.UnlockState.IsItemUnlocked(item);
    }

    public static string CategoryLabel(PopCategory category) => category switch
    {
        PopCategory.Minion => Strings.Category_Minion,
        PopCategory.Barding => Strings.Category_Barding,
        PopCategory.Mount => Strings.Category_Mount,
        PopCategory.SecretRecipeBook => Strings.Category_SecretRecipeBook,
        PopCategory.UnlockLink => Strings.Category_UnlockLink,
        PopCategory.TripleTriadCard => Strings.Category_TripleTriadCard,
        PopCategory.FolkloreTome => Strings.Category_FolkloreTome,
        PopCategory.FieldNotes => Strings.Category_FieldNotes,
        PopCategory.Ornament => Strings.Category_Ornament,
        PopCategory.OrchestrionRoll => Strings.Category_OrchestrionRoll,
        PopCategory.FramersKit => Strings.Category_FramersKit,
        PopCategory.Glasses => Strings.Category_Glasses,
        PopCategory.CompanySealVouchers => Strings.Category_CompanySealVouchers,
        PopCategory.OccultRecords => Strings.Category_OccultRecords,
        PopCategory.SoulShards => Strings.Category_SoulShards,
        PopCategory.Gifts => Strings.Category_Gifts,
        _ => category.ToString(),
    };

    public static string CategoryTooltip(PopCategory category) => category switch
    {
        PopCategory.UnlockLink => Strings.Category_UnlockLinkHelp,
        PopCategory.Gifts => Strings.Category_GiftsHelp,
        _ => string.Empty,
    };

    private static bool TryMapActionType(uint actionType, out PopCategory category)
    {
        switch (actionType)
        {
            case 853: category = PopCategory.Minion; return true;
            case 1013: category = PopCategory.Barding; return true;
            case 1322: category = PopCategory.Mount; return true;
            case 2136: category = PopCategory.SecretRecipeBook; return true;
            case 2633: category = PopCategory.UnlockLink; return true;
            case 3357: category = PopCategory.TripleTriadCard; return true;
            case 4107: category = PopCategory.FolkloreTome; return true;
            case 19743: category = PopCategory.FieldNotes; return true;
            case 20086: category = PopCategory.Ornament; return true;
            case 25183: category = PopCategory.OrchestrionRoll; return true;
            case 29459: category = PopCategory.FramersKit; return true;
            case 37312: category = PopCategory.Glasses; return true;
            case 41120: category = PopCategory.CompanySealVouchers; return true;
            case 43141: category = PopCategory.OccultRecords; return true;
            case 43142: category = PopCategory.SoulShards; return true;
            default: category = default; return false;
        }
    }
}
