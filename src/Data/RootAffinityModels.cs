using System.Text.Json.Serialization;

namespace Custom.RootAffinity.Data;

public sealed record RootAffinityProfile(int Grade, int Affinity);

public sealed class WorldRootAffinitySaveFile
{
    public int SchemaVersion { get; set; } = 2;

    public Guid WorldId { get; set; }

    public int WorldSeed { get; set; }

    public Dictionary<string, Dictionary<string, RootAffinityProfile>> Characters { get; set; } =
        new(StringComparer.Ordinal);
}

public sealed record RootEvaluation(
    string RootId,
    int Grade,
    string GradeNameZh,
    string GradeNameEn,
    double GradeMultiplier,
    int BaseAffinity,
    int TechniqueBonus,
    int Affinity,
    int AffinityMin,
    int AffinityMax,
    int AffinityBaseline,
    double RawAbsorption,
    double Impurity)
{
    [JsonIgnore]
    public double AffinityRatio => Affinity / (double)AffinityBaseline;

    [JsonIgnore]
    public double RawPercent => RawAbsorption * 100.0;
}

public sealed record CharacterRootSummary(
    int RootCount,
    double TotalRawAbsorption,
    double AverageImpurity,
    double TurbidityFactor,
    double NetCultivationMultiplier,
    IReadOnlyDictionary<string, RootEvaluation> Roots)
{
    [JsonIgnore]
    public double NetPercent => NetCultivationMultiplier * 100.0;

    [JsonIgnore]
    public double TurbidityPercent => TurbidityFactor * 100.0;
}
