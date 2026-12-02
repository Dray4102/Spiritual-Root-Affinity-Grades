using System.Buffers.Binary;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Custom.RootAffinity.Config;
using Custom.RootAffinity.Data;
using HarmonyLib;
using Xgame.Application.Contracts;
using Xgame.Application.World;
using Xgame.Domain.Content;
using Xgame.Domain.World;

namespace Custom.RootAffinity.Patches;

/// <summary>
/// Sets Essence Fruit base Spirit Field yield to 2-4 per month (avg 3/month at Grade 1),
/// while preserving vanilla FieldTending.CropScale(tier) = 0.7^(tier - 1) so Grades 2-5
/// progressively take longer than the previous grade.
/// </summary>
[HarmonyPatch(typeof(FieldTending), nameof(FieldTending.Apply))]
internal static class EssenceFieldGrowthPatch
{
    private static void Postfix(
        LocationSlotDefinition slot,
        WorldSnapshot? world,
        ref LocationSlotDefinition __result)
    {
        if (world is null || __result is null || !RootAffinityStore.Config.Essence.Enabled)
        {
            return;
        }

        string? cropId = null;
        if (world.PlantedFieldMap.TryGetValue(slot.Id, out string? planted) && !string.IsNullOrEmpty(planted))
        {
            cropId = planted;
        }
        else
        {
            cropId = slot.YieldItemId;
        }

        if (!EssenceCatalog.TryParseFruit(cropId, out EssenceSpec spec))
        {
            return;
        }

        EssenceSystemConfig cfg = RootAffinityStore.Config.Essence;
        int tending = world.FieldTendingMap.TryGetValue(slot.Id, out int t) && t > 0 ? t : 0;
        double cropScale = FieldTending.CropScale(spec.Grade);
        double spiritScale = world.FieldSpiritRankMap.TryGetValue(slot.Id, out int rank)
            ? FieldTending.SpiritScale(rank)
            : 1.0;
        double ownerScale = world.FieldOwnerYieldMap.TryGetValue(slot.Id, out int pct) && pct > 0
            ? (1.0 + pct / 100.0)
            : 1.0;

        int baseStock = Math.Max(4, (int)Math.Round(cfg.FieldBaseStockMax * cropScale));
        int tendedTotal = Math.Max(baseStock, (int)Math.Round((cfg.FieldBaseStockMax + tending * FieldTending.StockPerTier) * cropScale));

        __result = __result with
        {
            RegenPerMonth = cfg.FieldBaseRegenPerMonth + tending,
            YieldMin = cfg.FieldYieldMin,
            YieldMax = cfg.FieldYieldMax,
            StockMax = baseStock,
            TendedStock = Math.Max(0, tendedTotal - baseStock),
            RegenScale = cropScale * spiritScale * ownerScale
        };
    }
}

/// <summary>
/// Rarely spawns Elemental Essence Fruits (Grades 1-5) in city market pools on world creation
/// and every Year Start (Month 1). Uses MarketRules.SetHeld so StockIndex stays in sync and
/// sold-out entries disappear cleanly from the shelf.
/// </summary>
[HarmonyPatch(typeof(MarketRules), nameof(MarketRules.SettleSeldomSupply))]
internal static class EssenceMarketSupplyPatch
{
    private static readonly MethodInfo? SetHeldMethod =
        AccessTools.Method(typeof(MarketRules), "SetHeld", [typeof(Dictionary<string, int>), typeof(LocationSlotDefinition), typeof(string), typeof(int)]);

    private static void Postfix(
        Dictionary<string, int> stocks,
        Dictionary<string, int> funds,
        IContentCatalog content,
        int seed,
        int year,
        bool opening)
    {
        EssenceSystemConfig cfg = RootAffinityStore.Config.Essence;
        if (!cfg.Enabled || cfg.MarketArrivalPct <= 0 || cfg.MarketStockCap <= 0 || stocks is null || content is null)
        {
            return;
        }

        LocationSlotDefinition[] cityCounters = content.LocationInteriors
            .Where(site => string.Equals(site.Kind, "settlement", StringComparison.Ordinal)
                && string.Equals(site.SizeTier, "large", StringComparison.Ordinal))
            .SelectMany(site => site.Slots)
            .Where(slot => string.Equals(slot.Building, "building.shop", StringComparison.Ordinal) && slot.Pool is not null)
            .GroupBy(slot => slot.Pool!.Id, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => g.First())
            .ToArray();

        if (cityCounters.Length == 0)
        {
            return;
        }

        IReadOnlyList<EssenceSpec> fruits = EssenceCatalog.AllFruits;
        for (int c = 0; c < cityCounters.Length; c++)
        {
            LocationSlotDefinition counter = cityCounters[c];
            string poolId = counter.Pool!.Id;

            for (int f = 0; f < fruits.Count; f++)
            {
                EssenceSpec spec = fruits[f];
                ItemDefinition? itemDef = content.Items.Find(spec.ItemId);
                if (itemDef is null)
                {
                    continue;
                }

                byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(
                    $"custom.root_affinity|market_fruit|v1|{seed}|{poolId}|{spec.ItemId}|{year}"));
                uint chanceRoll = BinaryPrimitives.ReadUInt32LittleEndian(hash.AsSpan(0, 4)) % 100U;
                if (chanceRoll >= (uint)cfg.MarketArrivalPct)
                {
                    continue;
                }

                int held = MarketRules.Held(stocks, counter, spec.ItemId);
                int room = cfg.MarketStockCap - held;
                if (room <= 0)
                {
                    continue;
                }

                int span = Math.Max(1, cfg.MarketArrivalMax - cfg.MarketArrivalMin + 1);
                int arriving = cfg.MarketArrivalMin + (int)(BinaryPrimitives.ReadUInt32LittleEndian(hash.AsSpan(4, 4)) % (uint)span);
                int toAdd = Math.Min(arriving, room);
                if (toAdd <= 0)
                {
                    continue;
                }

                if (!opening)
                {
                    int unitCost = MarketRules.SellPrice(itemDef, content.EconomyModel);
                    if (unitCost > 0)
                    {
                        int affordable = Math.Max(0, MarketRules.FundsOf(funds, counter, content)) / unitCost;
                        toAdd = Math.Min(toAdd, affordable);
                    }

                    if (toAdd <= 0 || !MarketRules.PayFromShop(funds, counter, content, toAdd * unitCost, "shop_restock"))
                    {
                        continue;
                    }
                }

                int nextStock = held + toAdd;
                if (SetHeldMethod is not null)
                {
                    SetHeldMethod.Invoke(null, [stocks, counter, spec.ItemId, nextStock]);
                }
                else
                {
                    stocks[MarketRules.StockKey(counter.Id, spec.ItemId)] = nextStock;
                }
            }
        }
    }
}

/// <summary>
/// Overrides EconomyModelDefinition.QualityFactor for our 25 Root Essence pills so that
/// Lesser / Mid / High / Peak qualities price cleanly at 3.0x / 3.5x / 4.0x / 4.5x fruit price.
/// </summary>
internal static class EssencePricingPatch
{
    public static void Apply(Harmony harmony)
    {
        try
        {
            MethodInfo? qualityFactorMethod = AccessTools.GetDeclaredMethods(typeof(EconomyModelDefinition))
                .FirstOrDefault(m =>
                    string.Equals(m.Name, "QualityFactor", StringComparison.Ordinal)
                    && m.GetParameters().Length >= 2
                    && m.GetParameters()[0].ParameterType == typeof(ItemDefinition)
                    && m.GetParameters()[1].ParameterType == typeof(ItemStack)
                    && m.ReturnType == typeof(double));

            if (qualityFactorMethod is null)
            {
                Console.WriteLine("[custom.root_affinity] EconomyModelDefinition.QualityFactor not found; using vanilla pill quality factors.");
                return;
            }

            harmony.Patch(
                qualityFactorMethod,
                postfix: new HarmonyMethod(typeof(EssencePricingPatch), nameof(QualityFactorPostfix)));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[custom.root_affinity] Could not patch EconomyModelDefinition.QualityFactor: {ex.Message}");
        }
    }

    private static void QualityFactorPostfix(ItemDefinition? __0, ItemStack? __1, ref double __result)
    {
        if (__0 is null || !EssenceCatalog.IsEssence(__0.Id))
        {
            return;
        }

        int quality = __1?.Quality ?? 2;
        __result = RootAffinityStore.Config.Essence.QualityPriceFactorFor(quality);
    }
}
