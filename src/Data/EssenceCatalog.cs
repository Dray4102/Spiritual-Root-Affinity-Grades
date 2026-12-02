namespace Custom.RootAffinity.Data;

internal readonly record struct EssenceSpec(
    string ItemId,
    string ElementKey,
    string RootId,
    string ElementNameZh,
    string ElementNameEn,
    int Grade,
    bool IsFruit);

/// <summary>
/// Lookup registry for the 25 Elemental Essence Fruits and 25 Elemental Root Essences.
/// </summary>
internal static class EssenceCatalog
{
    private static readonly (string Key, string RootId, string Zh, string En)[] Elements =
    [
        ("metal", "root.metal", "金", "Metal"),
        ("wood",  "root.wood",  "木", "Wood"),
        ("water", "root.water", "水", "Water"),
        ("fire",  "root.fire",  "火", "Fire"),
        ("earth", "root.earth", "土", "Earth")
    ];

    private static readonly Dictionary<string, EssenceSpec> FruitsById = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, EssenceSpec> EssencesById = new(StringComparer.Ordinal);
    private static readonly List<EssenceSpec> AllFruitsList = new(25);

    static EssenceCatalog()
    {
        foreach ((string key, string rootId, string zh, string en) in Elements)
        {
            for (int grade = 1; grade <= 5; grade++)
            {
                string fruitId = $"item.custom.root_affinity.essence_fruit_{key}_g{grade}";
                EssenceSpec fruitSpec = new(fruitId, key, rootId, zh, en, grade, IsFruit: true);
                FruitsById[fruitId] = fruitSpec;
                AllFruitsList.Add(fruitSpec);

                string pillId = $"item.custom.root_affinity.root_essence_{key}_g{grade}";
                EssenceSpec pillSpec = new(pillId, key, rootId, zh, en, grade, IsFruit: false);
                EssencesById[pillId] = pillSpec;
            }
        }
    }

    public static IReadOnlyList<EssenceSpec> AllFruits => AllFruitsList;

    public static bool TryParseFruit(string? itemId, out EssenceSpec spec)
    {
        if (!string.IsNullOrEmpty(itemId) && FruitsById.TryGetValue(itemId, out spec))
        {
            return true;
        }

        spec = default;
        return false;
    }

    public static bool TryParseEssence(string? itemId, out EssenceSpec spec)
    {
        if (!string.IsNullOrEmpty(itemId) && EssencesById.TryGetValue(itemId, out spec))
        {
            return true;
        }

        spec = default;
        return false;
    }

    public static bool IsFruit(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && FruitsById.ContainsKey(itemId);

    public static bool IsEssence(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && EssencesById.ContainsKey(itemId);
}
