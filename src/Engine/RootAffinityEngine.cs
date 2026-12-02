using System.Reflection;
using Custom.RootAffinity.Config;
using Custom.RootAffinity.Data;
using HarmonyLib;
using Xgame.Domain.Content;
using Xgame.Domain.Cultivation;
using Xgame.Domain.World;

namespace Custom.RootAffinity.Engine;

public static class RootAffinityEngine
{
    private static readonly PropertyInfo? MethodRootsProperty =
        AccessTools.Property(typeof(CultivationMethodDefinition), "RequiredRoots")
        ?? AccessTools.Property(typeof(CultivationMethodDefinition), "RootIds");

    public static bool AppliesTo(WorldCharacter person, string? playerPersonId)
    {
        RootAffinityConfig config = RootAffinityStore.Config;
        bool isPlayer = !string.IsNullOrEmpty(playerPersonId)
            && string.Equals(person.PersonId, playerPersonId, StringComparison.Ordinal);

        return isPlayer ? config.ApplyToPlayer : config.ApplyToNpcs;
    }

    /// <summary>
    /// Computes the per-element affinity bonus granted by completed (100%) layers of elemental
    /// Cultivation Techniques (CultivationMethodDefinition only; +2 per completed layer per element).
    /// </summary>
    public static Dictionary<string, int> ComputeTechniqueLayerBonuses(
        WorldCharacter person,
        CultivationMethodCatalogDefinition? methods)
    {
        Dictionary<string, int> bonuses = new(StringComparer.Ordinal);
        TechniqueLayerBonusConfig cfg = RootAffinityStore.Config.TechniqueLayerBonus;
        if (!cfg.Enabled || cfg.AffinityPerLayer <= 0 || person is null)
        {
            return bonuses;
        }

        CultivationMethodCatalogDefinition? catalog = methods ?? RootAffinityStore.ActiveMethods;
        if (catalog is null)
        {
            return bonuses;
        }

        foreach ((string methodId, int rank) in MethodLearning.CultivatedAll(person))
        {
            if (rank <= 0 || string.IsNullOrEmpty(methodId))
            {
                continue;
            }

            CultivationMethodDefinition? def = catalog.Find(methodId);
            if (def is null)
            {
                continue;
            }

            IReadOnlyList<string> reqRoots = GetMethodRoots(def);
            if (reqRoots.Count == 0)
            {
                continue;
            }

            int layerGain = rank * cfg.AffinityPerLayer;
            for (int i = 0; i < reqRoots.Count; i++)
            {
                string rootId = reqRoots[i];
                if (!SpiritualRootIds.Elemental.Contains(rootId))
                {
                    continue;
                }

                bonuses[rootId] = bonuses.GetValueOrDefault(rootId, 0) + layerGain;
            }
        }

        return bonuses;
    }

    public static CharacterRootSummary EvaluateCharacter(
        int worldSeed,
        WorldCharacter person,
        CultivationMethodCatalogDefinition? methods = null)
    {
        if (methods is not null)
        {
            RootAffinityStore.BindMethods(methods);
        }

        RootAffinityConfig config = RootAffinityStore.Config;
        List<string> elementalRoots = RootAffinityStore.ExtractElementalRoots(person.Profile.SpiritualRootIds);
        int n = elementalRoots.Count;
        Dictionary<string, RootEvaluation> map = new(StringComparer.Ordinal);

        if (n == 0)
        {
            return new CharacterRootSummary(0, 1.0, 0.0, 1.0, 1.0, map);
        }

        Dictionary<string, int> techBonuses = ComputeTechniqueLayerBonuses(person, methods);

        double totalRaw = 0.0;
        double impuritySum = 0.0;

        for (int i = 0; i < n; i++)
        {
            string rootId = elementalRoots[i];
            RootAffinityProfile profile = RootAffinityStore.GetOrCreate(worldSeed, person.PersonId, rootId, n);
            RootGradeDefinition grade = config.ResolveGrade(profile.Grade);

            int techBonus = techBonuses.GetValueOrDefault(rootId, 0);
            int effectiveAffinity = Math.Clamp(profile.Affinity + techBonus, config.Affinity.Min, config.Affinity.Max);

            double affRatio = effectiveAffinity / (double)config.Affinity.Baseline;
            double rawAbsorption = affRatio * grade.SafeMultiplier;
            double impurity = Math.Max(0.0, 1.0 - affRatio);

            totalRaw += rawAbsorption;
            impuritySum += impurity;

            map[rootId] = new RootEvaluation(
                RootId: rootId,
                Grade: grade.Grade,
                GradeNameZh: grade.Name,
                GradeNameEn: grade.NameEn,
                GradeMultiplier: grade.SafeMultiplier,
                BaseAffinity: profile.Affinity,
                TechniqueBonus: techBonus,
                Affinity: effectiveAffinity,
                AffinityMin: config.Affinity.Min,
                AffinityMax: config.Affinity.Max,
                AffinityBaseline: config.Affinity.Baseline,
                RawAbsorption: rawAbsorption,
                Impurity: impurity);
        }

        double avgImpurity = impuritySum / n;
        double turbidityFactor = 1.0 / (1.0 + config.TurbidityCoefficient * (n - 1) * avgImpurity);
        double netMultiplier = Math.Clamp(totalRaw * turbidityFactor, config.MinSpeedMultiplier, config.MaxSpeedMultiplier);

        return new CharacterRootSummary(
            RootCount: n,
            TotalRawAbsorption: totalRaw,
            AverageImpurity: avgImpurity,
            TurbidityFactor: turbidityFactor,
            NetCultivationMultiplier: netMultiplier,
            Roots: map);
    }

    public static IReadOnlyList<string> GetMethodRoots(CultivationMethodDefinition? method)
    {
        if (method is null || MethodRootsProperty is null)
        {
            return Array.Empty<string>();
        }

        object? value = MethodRootsProperty.GetValue(method);
        if (value is IReadOnlyList<string> list)
        {
            return list;
        }

        if (value is IEnumerable<string> enumerable)
        {
            return enumerable.ToArray();
        }

        return Array.Empty<string>();
    }

    public static double GetCultivationMethodMultiplier(
        int worldSeed,
        string? playerPersonId,
        WorldCharacter person,
        CultivationMethodDefinition? method,
        string? explicitTrack = null,
        CultivationMethodCatalogDefinition? methods = null)
    {
        if (!AppliesTo(person, playerPersonId))
        {
            return 1.0;
        }

        RootAffinityConfig config = RootAffinityStore.Config;

        string effectiveTrack = !string.IsNullOrEmpty(explicitTrack)
            ? explicitTrack
            : (method?.Track ?? "qi");

        if (!config.ScalesTrack(effectiveTrack))
        {
            return 1.0;
        }

        if (method is not null && !config.ScalesTrack(method.Track))
        {
            return 1.0;
        }

        IReadOnlyList<string> requiredRoots = GetMethodRoots(method);
        return GetMultiplierForTechnique(worldSeed, person, requiredRoots, config.NonMatchingRootWeight, methods);
    }

    public static double GetBookMultiplier(
        int worldSeed,
        string? playerPersonId,
        WorldCharacter person,
        IReadOnlyList<string>? bookRoots)
    {
        if (!AppliesTo(person, playerPersonId) || bookRoots is null || bookRoots.Count == 0)
        {
            return 1.0;
        }

        return GetMultiplierForTechnique(worldSeed, person, bookRoots, nonMatchingWeight: 0.0, methods: null);
    }

    private static double GetMultiplierForTechnique(
        int worldSeed,
        WorldCharacter person,
        IReadOnlyList<string>? requiredRoots,
        double nonMatchingWeight,
        CultivationMethodCatalogDefinition? methods)
    {
        CharacterRootSummary summary = EvaluateCharacter(worldSeed, person, methods);
        if (summary.RootCount == 0)
        {
            return 1.0;
        }

        RootAffinityConfig config = RootAffinityStore.Config;

        if (requiredRoots is null || requiredRoots.Count == 0 || nonMatchingWeight >= 0.999999)
        {
            return summary.NetCultivationMultiplier;
        }

        HashSet<string> requiredSet = new(requiredRoots, StringComparer.Ordinal);
        double weightedRaw = 0.0;
        bool matchedAny = false;

        foreach (KeyValuePair<string, RootEvaluation> entry in summary.Roots)
        {
            if (requiredSet.Contains(entry.Key))
            {
                weightedRaw += entry.Value.RawAbsorption;
                matchedAny = true;
            }
            else if (nonMatchingWeight > 0.0)
            {
                weightedRaw += entry.Value.RawAbsorption * nonMatchingWeight;
            }
        }

        if (!matchedAny)
        {
            return 1.0;
        }

        return Math.Clamp(weightedRaw * summary.TurbidityFactor, config.MinSpeedMultiplier, config.MaxSpeedMultiplier);
    }

    public static string ActiveMethodIdForTrack(WorldCharacter person, string track) => track switch
    {
        "body" => person.BodyMethodId,
        "spirit" => person.SpiritMethodId,
        _ => person.CultivationMethodId
    };
}
