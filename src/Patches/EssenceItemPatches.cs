using System.Reflection;
using Custom.RootAffinity.Config;
using Custom.RootAffinity.Data;
using Custom.RootAffinity.Engine;
using Godot;
using HarmonyLib;
using Xgame.Application.Contracts;
using Xgame.Application.Items;
using Xgame.Domain.Content;
using Xgame.Domain.World;

namespace Custom.RootAffinity.Patches;

internal static class EssenceUseHelper
{
    private static FieldInfo? _contentField;
    private static bool _contentFieldResolved;

    private static readonly MethodInfo? AccrueToxinMethod = AccessTools.Method(
        typeof(ItemUseService),
        "AccrueToxin",
        [
            typeof(WorldCharacter),
            typeof(ItemDefinition),
            typeof(int),
            typeof(CultivationModelDefinition),
            typeof(WorldDate),
            typeof(List<string>),
            typeof(EffectCatalogDefinition),
            typeof(bool)
        ]);

    private static bool IsChineseUi()
    {
        try
        {
            string locale = TranslationServer.GetLocale() ?? string.Empty;
            return string.IsNullOrEmpty(locale) || locale.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return true;
        }
    }

    public static IContentCatalog? GetContent(ItemUseService instance)
    {
        if (!_contentFieldResolved)
        {
            _contentField = instance.GetType()
                .GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                .FirstOrDefault(f => typeof(IContentCatalog).IsAssignableFrom(f.FieldType));
            _contentFieldResolved = true;
        }

        return _contentField?.GetValue(instance) as IContentCatalog;
    }

    public static string CheckCanUse(
        int worldSeed,
        WorldCharacter person,
        EssenceSpec spec,
        IContentCatalog? content,
        bool ascended,
        ItemStack? selected,
        int neededQty = 1)
    {
        bool zh = IsChineseUi();
        RootAffinityConfig config = RootAffinityStore.Config;
        if (!config.Essence.Enabled)
        {
            return zh ? "灵根精粹功能已在配置中关闭。" : "Root Essence consumption is disabled in config.";
        }

        if (!person.IsAlive)
        {
            return zh ? "此身已陨落。" : "This character is deceased.";
        }

        if (selected is not null && (selected.ItemId != spec.ItemId || selected.Ascended != ascended || selected.IsEngraved))
        {
            return zh ? "这件东西刚才动过了，再选一次。" : "This item changed; please select it again.";
        }

        int have = selected is not null
            ? (ItemOperations.Remove(person, selected, neededQty).Removed ? neededQty : 0)
            : ItemOperations.CountOf(person, spec.ItemId, ascended);

        if (have < neededQty)
        {
            string name = zh
                ? (content?.Items.Find(spec.ItemId)?.DisplayName ?? spec.ItemId)
                : $"Grade {spec.Grade} {spec.ElementNameEn} Root Essence";
            return zh ? $"{name}不足（需 {neededQty}）。" : $"Not enough {name} (need {neededQty}).";
        }

        if (!person.Profile.SpiritualRootIds.Contains(spec.RootId, StringComparer.Ordinal))
        {
            return zh
                ? $"此身并无{spec.ElementNameZh}灵根，服下无益。"
                : $"No {spec.ElementNameEn} Spiritual Root possessed.";
        }

        CharacterRootSummary summary = RootAffinityEngine.EvaluateCharacter(worldSeed, person, content?.CultivationMethods);
        if (!summary.Roots.TryGetValue(spec.RootId, out RootEvaluation? eval))
        {
            return zh
                ? $"此身并无{spec.ElementNameZh}灵根，服下无益。"
                : $"No {spec.ElementNameEn} Spiritual Root possessed.";
        }

        if (eval.Grade != spec.Grade)
        {
            return zh
                ? $"此灵粹仅适用于第 {spec.Grade} 阶{spec.ElementNameZh}灵根（当前为第 {eval.Grade} 阶）。"
                : $"Requires a Grade {spec.Grade} {spec.ElementNameEn} Spiritual Root (current: Grade {eval.Grade}).";
        }

        if (eval.Affinity >= config.Affinity.Max)
        {
            return zh
                ? $"{spec.ElementNameZh}灵根亲和度已达上限（{config.Affinity.Max}），再服无益。"
                : $"{spec.ElementNameEn} Root Affinity is already at max ({config.Affinity.Max}).";
        }

        return string.Empty;
    }

    public static int ResolveQuality(WorldCharacter person, string itemId, bool ascended, ItemStack? selected)
    {
        ItemStack? stack = selected ?? person.Items.FirstOrDefault(s =>
            string.Equals(s.ItemId, itemId, StringComparison.Ordinal)
            && s.Ascended == ascended
            && !s.IsEngraved
            && !ItemOperations.IsFilledContainer(s));

        int q = stack?.Quality ?? 2;
        return q <= 0 ? 2 : Math.Clamp(q, 1, 4);
    }

    public static (WorldCharacter Person, string Reason, IReadOnlyList<string> Lines) ConsumeBatch(
        WorldCharacter person,
        EssenceSpec spec,
        IContentCatalog? content,
        WorldDate at,
        int worldSeed,
        bool ascended,
        ItemStack? selected,
        int quantity)
    {
        bool zh = IsChineseUi();
        if (quantity <= 0)
        {
            return (person, zh ? "数量超出可选范围。" : "Invalid quantity.", Array.Empty<string>());
        }

        string initialReason = CheckCanUse(worldSeed, person, spec, content, ascended, selected, quantity);
        if (initialReason.Length > 0)
        {
            return (person, initialReason, Array.Empty<string>());
        }

        RootAffinityConfig config = RootAffinityStore.Config;
        ItemDefinition? def = content?.Items.Find(spec.ItemId);
        string displayName = zh
            ? (def?.DisplayName ?? $"{spec.Grade}阶{spec.ElementNameZh}灵根精粹")
            : $"Grade {spec.Grade} {spec.ElementNameEn} Root Essence";
        int quality = ResolveQuality(person, spec.ItemId, ascended, selected);
        int rootCount = Math.Max(1, RootAffinityStore.ExtractElementalRoots(person.Profile.SpiritualRootIds).Count);

        WorldCharacter working = person;
        int consumed = 0;
        int totalGained = 0;
        int startAffinity = RootAffinityEngine.EvaluateCharacter(worldSeed, working, content?.CultivationMethods)
            .Roots[spec.RootId].Affinity;
        int currentAffinity = startAffinity;

        List<string> lines = new();

        for (int i = 0; i < quantity; i++)
        {
            if (currentAffinity >= config.Affinity.Max)
            {
                break;
            }

            (WorldCharacter nextPerson, bool removed) = selected is not null
                ? ItemOperations.Remove(working, selected, 1)
                : ItemOperations.Remove(working, spec.ItemId, 1, ascended);

            if (!removed)
            {
                break;
            }

            bool overPure = currentAffinity > config.Affinity.Baseline;
            int rolled = config.Essence.RollGain(quality, overPure, Random.Shared);
            int actual = Math.Min(rolled, config.Affinity.Max - currentAffinity);
            if (actual > 0)
            {
                nextPerson = RootAffinityStore.WithAddedAffinity(worldSeed, nextPerson, spec.RootId, actual);
                currentAffinity += actual;
                totalGained += actual;
            }

            working = nextPerson;
            consumed++;

            if (config.Essence.AccruesPillToxin && def is not null && content is not null && AccrueToxinMethod is not null)
            {
                object? next = AccrueToxinMethod.Invoke(
                    null,
                    [working, def, 1, content.CultivationModel, at, lines, content.Effects, false]);
                if (next is WorldCharacter withToxin)
                {
                    working = withToxin;
                }
            }
        }

        if (consumed == 0)
        {
            return (person, zh ? "东西不在手上了，这一颗没吃成。" : "Item no longer available.", Array.Empty<string>());
        }

        if (zh)
        {
            string qualityLabel = quality switch
            {
                1 => "下阶",
                2 => "中阶",
                3 => "上阶",
                4 => "顶阶",
                _ => "中阶"
            };

            lines.Insert(0, consumed > 1 ? $"服下{displayName}（{qualityLabel}）×{consumed}。" : $"服下{displayName}（{qualityLabel}）。");
            lines.Add($"{spec.ElementNameZh}灵根亲和度 +{totalGained}（{startAffinity} → {currentAffinity} / {config.Affinity.Max}）。");

            if (consumed < quantity && currentAffinity >= config.Affinity.Max)
            {
                lines.Add($"亲和度已达上限，余下 {quantity - consumed} 颗未消耗。");
            }
        }
        else
        {
            string qualityLabel = quality switch
            {
                1 => "Lesser",
                2 => "Mid",
                3 => "High",
                4 => "Peak",
                _ => "Mid"
            };

            lines.Insert(0, consumed > 1 ? $"Consumed {displayName} ({qualityLabel}) x{consumed}." : $"Consumed {displayName} ({qualityLabel}).");
            lines.Add($"{spec.ElementNameEn} Root Affinity +{totalGained} ({startAffinity} -> {currentAffinity} / {config.Affinity.Max}).");

            if (consumed < quantity && currentAffinity >= config.Affinity.Max)
            {
                lines.Add($"Reached max Affinity; {quantity - consumed} remaining essence(s) not consumed.");
            }
        }

        return (working, string.Empty, lines);
    }
}

[HarmonyPatch(typeof(ItemUseService), nameof(ItemUseService.WhyNot))]
internal static class EssenceWhyNotPatch
{
    private static bool Prefix(
        ItemUseService __instance,
        WorldSnapshot world,
        string personId,
        string itemId,
        bool ascended,
        ref string __result)
    {
        if (!EssenceCatalog.TryParseEssence(itemId, out EssenceSpec spec))
        {
            return true;
        }

        RootAffinityStore.BindWorld(world);
        IContentCatalog? content = EssenceUseHelper.GetContent(__instance);
        RootAffinityStore.BindMethods(content?.CultivationMethods);

        WorldCharacter? person = world.PersonById(personId);
        if (person is null)
        {
            __result = "查无此人。";
            return false;
        }

        __result = EssenceUseHelper.CheckCanUse(world.WorldSeed, person, spec, content, ascended, selected: null, neededQty: 1);
        return false;
    }
}

[HarmonyPatch(typeof(ItemUseService), nameof(ItemUseService.UseBy))]
internal static class EssenceUseByPatch
{
    private static bool Prefix(
        ItemUseService __instance,
        WorldCharacter person,
        string itemId,
        WorldDate at,
        bool ascended,
        ItemStack? selected,
        ref (WorldCharacter Person, string Reason, IReadOnlyList<string> Lines) __result)
    {
        if (!EssenceCatalog.TryParseEssence(itemId, out EssenceSpec spec))
        {
            return true;
        }

        IContentCatalog? content = EssenceUseHelper.GetContent(__instance);
        RootAffinityStore.BindMethods(content?.CultivationMethods);

        __result = EssenceUseHelper.ConsumeBatch(
            person,
            spec,
            content,
            at,
            RootAffinityStore.ActiveWorldSeed,
            ascended,
            selected,
            quantity: 1);

        return false;
    }
}

[HarmonyPatch(typeof(ItemUseService), nameof(ItemUseService.Use), typeof(WorldSnapshot), typeof(string), typeof(ItemStack), typeof(int))]
internal static class EssenceUseBatchPatch
{
    private static bool Prefix(
        ItemUseService __instance,
        WorldSnapshot world,
        string personId,
        ItemStack selected,
        int quantity,
        ref ItemUseOutcome __result)
    {
        if (selected is null || !EssenceCatalog.TryParseEssence(selected.ItemId, out EssenceSpec spec))
        {
            return true;
        }

        RootAffinityStore.BindWorld(world);
        IContentCatalog? content = EssenceUseHelper.GetContent(__instance);
        RootAffinityStore.BindMethods(content?.CultivationMethods);

        WorldCharacter? person = world.PersonById(personId);
        if (person is null)
        {
            __result = ItemUseOutcome.Rejected(world, "查无此人。");
            return false;
        }

        (WorldCharacter updated, string reason, IReadOnlyList<string> lines) = EssenceUseHelper.ConsumeBatch(
            person,
            spec,
            content,
            world.CurrentDate,
            world.WorldSeed,
            selected.Ascended,
            selected,
            quantity);

        if (reason.Length > 0)
        {
            __result = ItemUseOutcome.Rejected(world, reason);
            return false;
        }

        WorldSnapshot nextWorld = world with
        {
            Characters = world.Characters
                .Select(p => string.Equals(p.PersonId, updated.PersonId, StringComparison.Ordinal) ? updated : p)
                .ToArray()
        };

        __result = new ItemUseOutcome(Accepted: true, string.Empty, nextWorld, lines);
        return false;
    }
}
