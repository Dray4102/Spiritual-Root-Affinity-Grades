using System.Text.Json;
using System.Text.Json.Serialization;

namespace Custom.RootAffinity.Config;

public sealed class RootAffinityConfig
{
    public int SchemaVersion { get; set; } = 5;

    public bool ApplyToPlayer { get; set; } = true;

    public bool ApplyToNpcs { get; set; } = true;

    public bool ScaleCultivationProgress { get; set; } = true;

    public bool ScaleMethodMastery { get; set; } = true;

    public bool ScaleMethodBooks { get; set; } = true;

    public bool ScaleBodyCultivation { get; set; } = false;

    public bool ScaleSpiritCultivation { get; set; } = false;

    public bool NeutralizeVanillaDemandMultiplier { get; set; } = true;

    public double DemandMultiplierAt5Roots { get; set; } = 1.0;

    public double TurbidityCoefficient { get; set; } = 1.28;

    public double NonMatchingRootWeight { get; set; } = 1.0;

    public double MinSpeedMultiplier { get; set; } = 0.08;

    public double MaxSpeedMultiplier { get; set; } = 25.0;

    public AffinityRangeConfig Affinity { get; set; } = new();

    public List<RootGradeDefinition> Grades { get; set; } = CreateDefaultGrades();

    public MinorBreakthroughConfig MinorBreakthrough { get; set; } = new();

    public TechniqueLayerBonusConfig TechniqueLayerBonus { get; set; } = new();

    public EssenceSystemConfig Essence { get; set; } = new();

    public NpcStartingScalingConfig NpcStartingScaling { get; set; } = new();

    public static RootAffinityConfig Default => new();

    public static List<RootGradeDefinition> CreateDefaultGrades() =>
    [
        new() { Grade = 1, Name = "凡品", NameEn = "Mortal",   Multiplier = 0.8, Weight = 40 },
        new() { Grade = 2, Name = "灵品", NameEn = "Spirit",   Multiplier = 1.2, Weight = 30 },
        new() { Grade = 3, Name = "地品", NameEn = "Earth",    Multiplier = 1.8, Weight = 18 },
        new() { Grade = 4, Name = "天品", NameEn = "Heaven",   Multiplier = 2.6, Weight = 9  },
        new() { Grade = 5, Name = "仙品", NameEn = "Immortal", Multiplier = 3.6, Weight = 3  }
    ];

    public bool ScalesTrack(string? track) => track switch
    {
        "body" => ScaleBodyCultivation,
        "spirit" => ScaleSpiritCultivation,
        _ => true
    };

    public static RootAffinityConfig Load(string modFolder)
    {
        string path = Path.Combine(modFolder, "config", "root_affinity_config.json");
        if (!File.Exists(path))
        {
            return Default.Normalized();
        }

        try
        {
            string json = File.ReadAllText(path);
            JsonSerializerOptions options = new()
            {
                PropertyNameCaseInsensitive = true,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            };
            RootAffinityConfig? loaded = JsonSerializer.Deserialize<RootAffinityConfig>(json, options);
            return (loaded ?? Default).Normalized();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[custom.root_affinity] Failed to read config at '{path}', using defaults: {ex.Message}");
            return Default.Normalized();
        }
    }

    public RootAffinityConfig Normalized()
    {
        Affinity ??= new AffinityRangeConfig();
        Affinity.Min = Math.Clamp(Affinity.Min, 1, 1000);
        Affinity.Max = Math.Clamp(Affinity.Max, Affinity.Min, 1000);
        Affinity.BirthBudgetMin = Math.Clamp(Affinity.BirthBudgetMin, Affinity.Min, Affinity.Max);
        Affinity.BirthBudgetMax = Math.Clamp(Affinity.BirthBudgetMax, Affinity.BirthBudgetMin, Affinity.Max);
        Affinity.BirthErrorPct = Math.Clamp(Affinity.BirthErrorPct, 0.0, 0.75);
        if (Affinity.Baseline <= 0)
        {
            Affinity.Baseline = 100;
        }

        if (Grades == null || Grades.Count == 0)
        {
            Grades = CreateDefaultGrades();
        }

        Grades = Grades
            .OrderBy(g => g.Grade)
            .Select(g => new RootGradeDefinition
            {
                Grade = Math.Clamp(g.Grade, 1, 9),
                Name = string.IsNullOrWhiteSpace(g.Name) ? $"第{g.Grade}阶" : g.Name,
                NameEn = string.IsNullOrWhiteSpace(g.NameEn) ? $"Grade {g.Grade}" : g.NameEn,
                Multiplier = g.Multiplier > 0.0 ? g.Multiplier : 1.0,
                Weight = Math.Max(0, g.Weight)
            })
            .ToList();

        if (Grades.Sum(g => g.Weight) <= 0)
        {
            foreach (RootGradeDefinition g in Grades)
            {
                g.Weight = 1;
            }
        }

        DemandMultiplierAt5Roots = Math.Clamp(DemandMultiplierAt5Roots, 1.0, 10.0);
        TurbidityCoefficient = Math.Clamp(TurbidityCoefficient, 0.0, 10.0);
        NonMatchingRootWeight = Math.Clamp(NonMatchingRootWeight, 0.0, 1.0);
        MinSpeedMultiplier = Math.Clamp(MinSpeedMultiplier, 0.01, 1.0);
        MaxSpeedMultiplier = Math.Max(MinSpeedMultiplier, MaxSpeedMultiplier);

        MinorBreakthrough ??= new MinorBreakthroughConfig();
        MinorBreakthrough.Normalize();

        TechniqueLayerBonus ??= new TechniqueLayerBonusConfig();
        TechniqueLayerBonus.Normalize();

        Essence ??= new EssenceSystemConfig();
        Essence.Normalize();

        NpcStartingScaling ??= new NpcStartingScalingConfig();
        NpcStartingScaling.Normalize();

        return this;
    }

    public RootGradeDefinition ResolveGrade(int grade)
    {
        RootGradeDefinition? exact = Grades.FirstOrDefault(g => g.Grade == grade);
        if (exact != null)
        {
            return exact;
        }

        return grade <= Grades[0].Grade ? Grades[0] : Grades[^1];
    }

    public double DemandMultiplierFor(int rootCount)
    {
        int n = Math.Max(1, rootCount);
        if (!NeutralizeVanillaDemandMultiplier)
        {
            return 1.0 + (n - 1) / 2.0;
        }

        double step = (DemandMultiplierAt5Roots - 1.0) / 4.0;
        return 1.0 + (n - 1) * step;
    }
}

public sealed class AffinityRangeConfig
{
    public int Min { get; set; } = 5;

    public int Max { get; set; } = 150;

    public int BirthBudgetMin { get; set; } = 80;

    public int BirthBudgetMax { get; set; } = 100;

    public double BirthErrorPct { get; set; } = 0.15;

    public int Baseline { get; set; } = 100;
}

public sealed class RootGradeDefinition
{
    public int Grade { get; set; } = 1;

    public string Name { get; set; } = "凡品";

    public string NameEn { get; set; } = "Mortal";

    public double Multiplier { get; set; } = 1.0;

    public int Weight { get; set; } = 1;

    [JsonIgnore]
    public double SafeMultiplier => Multiplier > 0.0 ? Multiplier : 1.0;
}

public sealed class WeightedGainEntry
{
    public int Amount { get; set; } = 1;

    public int Weight { get; set; } = 1;
}

public sealed class MinorBreakthroughConfig
{
    public bool Enabled { get; set; } = true;

    public bool ApplyToQi { get; set; } = true;

    public bool ApplyToBody { get; set; } = true;

    public bool ApplyToSpirit { get; set; } = true;

    public List<WeightedGainEntry> AffinityGainWeights { get; set; } = CreateDefaultGainWeights();

    public static List<WeightedGainEntry> CreateDefaultGainWeights() =>
    [
        new() { Amount = 1, Weight = 60 },
        new() { Amount = 2, Weight = 30 },
        new() { Amount = 3, Weight = 10 }
    ];

    public bool AppliesToTrack(string track) => track switch
    {
        "qi" => ApplyToQi,
        "body" => ApplyToBody,
        "spirit" => ApplyToSpirit,
        _ => ApplyToBody || ApplyToSpirit
    };

    public int RollGain(Random rng)
    {
        if (AffinityGainWeights == null || AffinityGainWeights.Count == 0)
        {
            return 1;
        }

        int totalWeight = 0;
        for (int i = 0; i < AffinityGainWeights.Count; i++)
        {
            totalWeight += Math.Max(0, AffinityGainWeights[i].Weight);
        }

        if (totalWeight <= 0)
        {
            return Math.Max(0, AffinityGainWeights[0].Amount);
        }

        int roll = rng.Next(totalWeight);
        int cursor = 0;
        for (int i = 0; i < AffinityGainWeights.Count; i++)
        {
            cursor += Math.Max(0, AffinityGainWeights[i].Weight);
            if (roll < cursor)
            {
                return Math.Max(0, AffinityGainWeights[i].Amount);
            }
        }

        return Math.Max(0, AffinityGainWeights[^1].Amount);
    }

    public void Normalize()
    {
        if (AffinityGainWeights == null || AffinityGainWeights.Count == 0)
        {
            AffinityGainWeights = CreateDefaultGainWeights();
        }

        AffinityGainWeights = AffinityGainWeights
            .Select(e => new WeightedGainEntry
            {
                Amount = Math.Clamp(e.Amount, 0, 100),
                Weight = Math.Max(0, e.Weight)
            })
            .Where(e => e.Weight > 0)
            .ToList();

        if (AffinityGainWeights.Count == 0)
        {
            AffinityGainWeights = CreateDefaultGainWeights();
        }
    }
}

public sealed class TechniqueLayerBonusConfig
{
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// +2 Affinity per completed (100%) layer of every elemental Cultivation Technique (Qi/Body/Spirit methods only).
    /// </summary>
    public int AffinityPerLayer { get; set; } = 2;

    public void Normalize()
    {
        AffinityPerLayer = Math.Clamp(AffinityPerLayer, 0, 50);
    }
}

public sealed class EssenceQualityGainEntry
{
    public int Quality { get; set; } = 1;

    public int Min { get; set; } = 2;

    public int Max { get; set; } = 3;

    public int OverPureMin { get; set; } = 1;

    public int OverPureMax { get; set; } = 1;
}

public sealed class EssenceSystemConfig
{
    public bool Enabled { get; set; } = true;

    public bool AccruesPillToxin { get; set; } = false;

    public int FieldBaseRegenPerMonth { get; set; } = 3;

    public int FieldYieldMin { get; set; } = 2;

    public int FieldYieldMax { get; set; } = 4;

    public int FieldBaseStockMax { get; set; } = 12;

    public int MarketArrivalPct { get; set; } = 12;

    public int MarketArrivalMin { get; set; } = 2;

    public int MarketArrivalMax { get; set; } = 2;

    public int MarketStockCap { get; set; } = 2;

    public double PillBaseFruitMultiplier { get; set; } = 3.5;

    /// <summary>
    /// Fruit price multipliers for Lesser (Q1), Mid (Q2), High (Q3), and Peak (Q4) Root Essence pills.
    /// Default: 3.0x, 3.5x, 4.0x, 4.5x fruit price.
    /// </summary>
    public List<double> PillQualityFruitMultipliers { get; set; } = [3.0, 3.5, 4.0, 4.5];

    public List<EssenceQualityGainEntry> QualityGains { get; set; } = CreateDefaultQualityGains();

    public static List<EssenceQualityGainEntry> CreateDefaultQualityGains() =>
    [
        new() { Quality = 1, Min = 2, Max = 3, OverPureMin = 1, OverPureMax = 1 },
        new() { Quality = 2, Min = 3, Max = 4, OverPureMin = 1, OverPureMax = 2 },
        new() { Quality = 3, Min = 4, Max = 5, OverPureMin = 2, OverPureMax = 3 },
        new() { Quality = 4, Min = 5, Max = 6, OverPureMin = 3, OverPureMax = 3 }
    ];

    public double QualityPriceFactorFor(int quality)
    {
        int q = quality <= 0 ? 2 : Math.Clamp(quality, 1, 4);
        double baseMult = PillBaseFruitMultiplier > 0.0 ? PillBaseFruitMultiplier : 3.5;
        double targetMult = (PillQualityFruitMultipliers != null && q - 1 < PillQualityFruitMultipliers.Count)
            ? PillQualityFruitMultipliers[q - 1]
            : baseMult;
        return targetMult > 0.0 ? targetMult / baseMult : 1.0;
    }

    public int RollGain(int quality, bool overPure, Random rng)
    {
        int q = quality <= 0 ? 2 : Math.Clamp(quality, 1, 4);
        EssenceQualityGainEntry entry = QualityGains.FirstOrDefault(e => e.Quality == q)
            ?? QualityGains[Math.Clamp(q - 1, 0, QualityGains.Count - 1)];

        int lo = overPure ? entry.OverPureMin : entry.Min;
        int hi = overPure ? entry.OverPureMax : entry.Max;
        if (hi < lo)
        {
            hi = lo;
        }

        return rng.Next(lo, hi + 1);
    }

    public void Normalize()
    {
        FieldBaseRegenPerMonth = Math.Clamp(FieldBaseRegenPerMonth, 1, 20);
        FieldYieldMin = Math.Clamp(FieldYieldMin, 1, 20);
        FieldYieldMax = Math.Clamp(FieldYieldMax, FieldYieldMin, 30);
        FieldBaseStockMax = Math.Clamp(FieldBaseStockMax, 4, 100);
        MarketArrivalPct = Math.Clamp(MarketArrivalPct, 0, 100);
        MarketArrivalMin = Math.Clamp(MarketArrivalMin, 1, 10);
        MarketArrivalMax = Math.Clamp(MarketArrivalMax, MarketArrivalMin, 10);
        MarketStockCap = Math.Clamp(MarketStockCap, MarketArrivalMin, 20);
        if (PillBaseFruitMultiplier <= 0.0)
        {
            PillBaseFruitMultiplier = 3.5;
        }

        if (PillQualityFruitMultipliers == null || PillQualityFruitMultipliers.Count < 4)
        {
            PillQualityFruitMultipliers = [3.0, 3.5, 4.0, 4.5];
        }

        if (QualityGains == null || QualityGains.Count == 0)
        {
            QualityGains = CreateDefaultQualityGains();
        }
        else
        {
            QualityGains = QualityGains
                .OrderBy(e => e.Quality)
                .Select(e => new EssenceQualityGainEntry
                {
                    Quality = Math.Clamp(e.Quality, 1, 4),
                    Min = Math.Clamp(e.Min, 1, 50),
                    Max = Math.Clamp(Math.Max(e.Min, e.Max), 1, 50),
                    OverPureMin = Math.Clamp(e.OverPureMin, 1, 50),
                    OverPureMax = Math.Clamp(Math.Max(e.OverPureMin, e.OverPureMax), 1, 50)
                })
                .ToList();
        }
    }
}

public sealed class NpcStartingScalingConfig
{
    public bool Enabled { get; set; } = true;

    public double AgeMultiplierMin { get; set; } = 0.40;

    public double AgeMultiplierMax { get; set; } = 0.70;

    public double ErrorMin { get; set; } = 0.80;

    public double ErrorMax { get; set; } = 1.15;

    public double AffinityJitterPct { get; set; } = 0.08;

    public bool OnlyScaleUpFromBirthRoll { get; set; } = true;

    public double StageGrowthRate { get; set; } = 1.15;

    public double OverStageFactor { get; set; } = 2.0;

    public Dictionary<string, double> RealmBaselineYears { get; set; } = CreateDefaultRealmYears();

    public Dictionary<string, int> RealmNominalStageQi { get; set; } = CreateDefaultStageQi();

    public static Dictionary<string, double> CreateDefaultRealmYears() => new(StringComparer.Ordinal)
    {
        ["凡俗"] = 0.0,
        ["炼气"] = 11.0,
        ["筑基"] = 36.5,
        ["金丹"] = 84.0,
        ["元婴"] = 265.0,
        ["化神"] = 430.0,
        ["炼虚"] = 800.0,
        ["合体"] = 1500.0,
        ["大乘"] = 2800.0
    };

    public static Dictionary<string, int> CreateDefaultStageQi() => new(StringComparer.Ordinal)
    {
        ["炼气"] = 230,
        ["筑基"] = 2600,
        ["金丹"] = 10000,
        ["元婴"] = 32000,
        ["化神"] = 100000,
        ["炼虚"] = 300000,
        ["合体"] = 900000,
        ["大乘"] = 2700000
    };

    public double BaselineYearsFor(string realm)
    {
        if (RealmBaselineYears != null && RealmBaselineYears.TryGetValue(realm, out double years))
        {
            return Math.Max(0.0, years);
        }

        return CreateDefaultRealmYears().GetValueOrDefault(realm, 0.0);
    }

    public int NominalStageQiFor(string realm, int stage)
    {
        if (string.Equals(realm, "炼气", StringComparison.Ordinal))
        {
            int clamped = Math.Clamp(stage, 1, 10);
            int baseQi = 95 + (clamped - 1) * 30;
            if (stage > 10)
            {
                return (int)Math.Min(int.MaxValue, Math.Round(365.0 * Math.Pow(OverStageFactor, stage - 10)));
            }

            return baseQi;
        }

        int nominal = RealmNominalStageQi != null && RealmNominalStageQi.TryGetValue(realm, out int q)
            ? Math.Max(1, q)
            : CreateDefaultStageQi().GetValueOrDefault(realm, 1000);

        if (stage > 10)
        {
            return (int)Math.Min(int.MaxValue, Math.Round(nominal * Math.Pow(OverStageFactor, stage - 10)));
        }

        return nominal;
    }

    public void Normalize()
    {
        AgeMultiplierMin = Math.Clamp(AgeMultiplierMin, 0.10, 3.0);
        AgeMultiplierMax = Math.Clamp(AgeMultiplierMax, AgeMultiplierMin, 3.0);
        ErrorMin = Math.Clamp(ErrorMin, 0.10, 3.0);
        ErrorMax = Math.Clamp(ErrorMax, ErrorMin, 3.0);
        AffinityJitterPct = Math.Clamp(AffinityJitterPct, 0.0, 0.50);
        StageGrowthRate = Math.Clamp(StageGrowthRate, 1.0, 2.0);
        OverStageFactor = Math.Clamp(OverStageFactor, 1.0, 5.0);

        if (RealmBaselineYears == null || RealmBaselineYears.Count == 0)
        {
            RealmBaselineYears = CreateDefaultRealmYears();
        }
        else
        {
            RealmBaselineYears = new Dictionary<string, double>(RealmBaselineYears, StringComparer.Ordinal);
        }

        if (RealmNominalStageQi == null || RealmNominalStageQi.Count == 0)
        {
            RealmNominalStageQi = CreateDefaultStageQi();
        }
        else
        {
            RealmNominalStageQi = new Dictionary<string, int>(RealmNominalStageQi, StringComparer.Ordinal);
        }
    }
}
