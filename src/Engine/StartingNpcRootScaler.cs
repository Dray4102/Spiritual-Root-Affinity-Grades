using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Custom.RootAffinity.Config;
using Custom.RootAffinity.Data;
using Xgame.Domain.World;

namespace Custom.RootAffinity.Engine;

internal static class StartingNpcRootScaler
{
    private static readonly string[] RealmOrder =
    [
        "凡俗",
        "炼气",
        "筑基",
        "金丹",
        "元婴",
        "化神",
        "炼虚",
        "合体",
        "大乘"
    ];

    public static Dictionary<string, RootAffinityProfile> RollAllRootsForNpc(
        int worldSeed,
        WorldCharacter person,
        IReadOnlyList<string> elementalRoots,
        RootAffinityConfig config)
    {
        int n = elementalRoots.Count;
        Dictionary<string, RootAffinityProfile> birthProfiles =
            RootAffinityStore.RollBirthProfiles(worldSeed, person.PersonId, elementalRoots, config);

        NpcStartingScalingConfig scaling = config.NpcStartingScaling;
        if (!scaling.Enabled
            || n == 0
            || string.IsNullOrEmpty(person.Realm)
            || string.Equals(person.Realm, "凡俗", StringComparison.Ordinal))
        {
            return birthProfiles;
        }

        double expectedYears = EstimateExpectedYears(person, n, config);
        if (expectedYears <= 0.0)
        {
            return birthProfiles;
        }

        byte[] charHash = SHA256.HashData(Encoding.UTF8.GetBytes(
            $"custom.root_affinity|npc_char|v2|{worldSeed}|{person.PersonId}"));
        uint ageRaw = BinaryPrimitives.ReadUInt32LittleEndian(charHash.AsSpan(0, 4));
        uint errRaw = BinaryPrimitives.ReadUInt32LittleEndian(charHash.AsSpan(4, 4));

        double ageUnit = ageRaw / (double)uint.MaxValue;
        double errUnit = errRaw / (double)uint.MaxValue;

        double kAge = scaling.AgeMultiplierMin + ageUnit * (scaling.AgeMultiplierMax - scaling.AgeMultiplierMin);
        double errorFactor = scaling.ErrorMin + errUnit * (scaling.ErrorMax - scaling.ErrorMin);
        double ageBudget = Math.Max(1.0, Math.Max(1, person.AgeYears) * kAge);

        double targetNetRate = Math.Clamp(
            (expectedYears / ageBudget) * errorFactor,
            config.MinSpeedMultiplier,
            config.MaxSpeedMultiplier);

        double birthNetRate = ComputeBodyNetRate(birthProfiles.Values, config);
        if (scaling.OnlyScaleUpFromBirthRoll && targetNetRate <= birthNetRate)
        {
            return birthProfiles;
        }

        double natLow = Math.Max(0.25, 0.55 / Math.Sqrt(n));
        double natHigh = 1.05;
        double center = n == 1 ? 0.75 : Math.Max(0.45, 0.75 / Math.Pow(n, 0.35));
        double affMinRatio = config.Affinity.Min / (double)config.Affinity.Baseline;
        double affMaxRatio = config.Affinity.Max / (double)config.Affinity.Baseline;

        Dictionary<string, RootAffinityProfile> result = new(StringComparer.Ordinal);
        for (int i = 0; i < n; i++)
        {
            string rootId = elementalRoots[i];
            byte[] rootHash = SHA256.HashData(Encoding.UTF8.GetBytes(
                $"custom.root_affinity|npc_root|v2|{worldSeed}|{person.PersonId}|{rootId}"));
            uint gradePickRaw = BinaryPrimitives.ReadUInt32LittleEndian(rootHash.AsSpan(0, 4));
            uint jitterRaw = BinaryPrimitives.ReadUInt32LittleEndian(rootHash.AsSpan(4, 4));

            (RootGradeDefinition chosenGrade, double reqAffRatio) = SelectGradeAndAffinityRatio(
                targetNetRate,
                n,
                natLow,
                natHigh,
                center,
                affMinRatio,
                affMaxRatio,
                gradePickRaw,
                config);

            double jitterUnit = (jitterRaw / (double)uint.MaxValue) * 2.0 - 1.0;
            double jitteredRatio = reqAffRatio * (1.0 + scaling.AffinityJitterPct * jitterUnit);
            int finalAffinity = Math.Clamp(
                (int)Math.Round(jitteredRatio * config.Affinity.Baseline, MidpointRounding.AwayFromZero),
                config.Affinity.Min,
                config.Affinity.Max);

            result[rootId] = new RootAffinityProfile(chosenGrade.Grade, finalAffinity);
        }

        return result;
    }

    public static double EstimateExpectedYears(
        WorldCharacter person,
        int elementalRootCount,
        RootAffinityConfig config)
    {
        NpcStartingScalingConfig scaling = config.NpcStartingScaling;
        int realmIndex = Array.IndexOf(RealmOrder, person.Realm);
        if (realmIndex <= 0)
        {
            return 0.0;
        }

        double cumulativeYears = 0.0;
        for (int i = 1; i < realmIndex; i++)
        {
            cumulativeYears += scaling.BaselineYearsFor(RealmOrder[i]);
        }

        double currentRealmYears = scaling.BaselineYearsFor(person.Realm);
        double nominalStageQi = Math.Max(1.0, scaling.NominalStageQiFor(person.Realm, person.RealmStage) * config.DemandMultiplierFor(elementalRootCount));
        double inStageFraction = Math.Clamp(person.CultivationPoints / nominalStageQi, 0.0, 1.0);
        double progressFraction = ProgressiveStageFraction(
            person.RealmStage,
            inStageFraction,
            scaling.StageGrowthRate,
            scaling.OverStageFactor);

        cumulativeYears += currentRealmYears * progressFraction;

        return cumulativeYears * config.DemandMultiplierFor(elementalRootCount);
    }

    public static double ProgressiveStageFraction(
        int stage,
        double inStageFraction,
        double growthRate,
        double overStageFactor)
    {
        const int thresholdStages = 10;
        double clampedInStage = Math.Clamp(inStageFraction, 0.0, 1.0);
        double[] weights = new double[thresholdStages];
        double totalWeight = 0.0;

        for (int s = 0; s < thresholdStages; s++)
        {
            weights[s] = Math.Pow(growthRate, s);
            totalWeight += weights[s];
        }

        if (stage <= 1)
        {
            return (weights[0] * clampedInStage) / totalWeight;
        }

        if (stage <= thresholdStages)
        {
            double completed = 0.0;
            for (int s = 0; s < stage - 1; s++)
            {
                completed += weights[s];
            }

            completed += weights[stage - 1] * clampedInStage;
            return completed / totalWeight;
        }

        double lastStageWeight = weights[thresholdStages - 1];
        double extra = 0.0;
        int overIndex = stage - thresholdStages;
        for (int o = 1; o < overIndex; o++)
        {
            extra += lastStageWeight * Math.Pow(overStageFactor, o);
        }

        extra += lastStageWeight * Math.Pow(overStageFactor, overIndex) * clampedInStage;
        return 1.0 + (extra / totalWeight);
    }

    public static double SolveUniformAffinityRatio(
        double targetNetRate,
        int rootCount,
        double gradeMultiplier,
        double turbidityCoeff)
    {
        int n = Math.Max(1, rootCount);
        double pureBoundary = n * gradeMultiplier;
        if (targetNetRate >= pureBoundary)
        {
            return targetNetRate / pureBoundary;
        }

        double kTerm = turbidityCoeff * (n - 1);
        double denom = pureBoundary + targetNetRate * kTerm;
        return denom > 0.0 ? (targetNetRate * (1.0 + kTerm)) / denom : 0.0;
    }

    private static (RootGradeDefinition Grade, double AffinityRatio) SelectGradeAndAffinityRatio(
        double targetNetRate,
        int rootCount,
        double natLow,
        double natHigh,
        double center,
        double affMinRatio,
        double affMaxRatio,
        uint gradePickRaw,
        RootAffinityConfig config)
    {
        List<(RootGradeDefinition Grade, double AffRatio, int Weight, bool InBand)> candidates = new();

        for (int i = 0; i < config.Grades.Count; i++)
        {
            RootGradeDefinition g = config.Grades[i];
            double reqAff = SolveUniformAffinityRatio(
                targetNetRate,
                rootCount,
                g.SafeMultiplier,
                config.TurbidityCoefficient);

            if (reqAff >= affMinRatio && reqAff <= affMaxRatio)
            {
                bool inBand = reqAff >= natLow && reqAff <= natHigh;
                int weight;
                if (inBand)
                {
                    double fitBonus = Math.Max(0.25, 1.5 - Math.Abs(reqAff - center) * 2.0);
                    weight = Math.Max(1, (int)Math.Round(Math.Pow(Math.Max(1, g.Weight), 0.6) * fitBonus * 100.0));
                }
                else
                {
                    weight = Math.Max(1, (int)Math.Round(Math.Pow(Math.Max(1, g.Weight), 0.5) * 10.0));
                }

                candidates.Add((g, reqAff, weight, inBand));
            }
        }

        List<(RootGradeDefinition Grade, double AffRatio, int Weight, bool InBand)> inBandList =
            candidates.Where(c => c.InBand).ToList();
        List<(RootGradeDefinition Grade, double AffRatio, int Weight, bool InBand)> pool =
            inBandList.Count > 0 ? inBandList : candidates;

        if (pool.Count == 0)
        {
            RootGradeDefinition top = config.Grades[^1];
            double maxPossible = rootCount * top.SafeMultiplier * affMaxRatio;
            if (targetNetRate >= maxPossible)
            {
                return (top, affMaxRatio);
            }

            return (config.Grades[0], affMinRatio);
        }

        long totalWeight = 0;
        for (int i = 0; i < pool.Count; i++)
        {
            totalWeight += pool[i].Weight;
        }

        long pick = (long)((ulong)gradePickRaw % (ulong)totalWeight);
        long cursor = 0;
        for (int i = 0; i < pool.Count; i++)
        {
            cursor += pool[i].Weight;
            if (pick < cursor)
            {
                return (pool[i].Grade, pool[i].AffRatio);
            }
        }

        return (pool[0].Grade, pool[0].AffRatio);
    }

    private static double ComputeBodyNetRate(
        IEnumerable<RootAffinityProfile> profiles,
        RootAffinityConfig config)
    {
        double raw = 0.0;
        double impSum = 0.0;
        int count = 0;

        foreach (RootAffinityProfile p in profiles)
        {
            double a = p.Affinity / (double)config.Affinity.Baseline;
            double g = config.ResolveGrade(p.Grade).SafeMultiplier;
            raw += a * g;
            impSum += Math.Max(0.0, 1.0 - a);
            count++;
        }

        if (count == 0)
        {
            return 1.0;
        }

        double avgImp = impSum / count;
        double turb = 1.0 / (1.0 + config.TurbidityCoefficient * (count - 1) * avgImp);
        return Math.Clamp(raw * turb, config.MinSpeedMultiplier, config.MaxSpeedMultiplier);
    }
}
