using Custom.RootAffinity.Config;
using Custom.RootAffinity.Data;
using Custom.RootAffinity.Engine;
using Custom.RootAffinity.Patches;
using HarmonyLib;
using Xgame.Domain.World;
using Xgame.Infrastructure.Modding;

namespace Custom.RootAffinity;

public static class ModEntry
{
    private static bool _initialized;

    [ModInitializer]
    public static void Initialize(ModCodeContext context)
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;

        RootAffinityConfig config = RootAffinityConfig.Load(context.Folder);
        RootAffinityStore.Initialize(context.Folder, config);

        Harmony harmony = new(context.ModId);
        harmony.PatchAll(typeof(ModEntry).Assembly);
        DynamicCultivationHelperPatches.Apply(harmony);

        Console.WriteLine(
            $"[custom.root_affinity] v1.4.1 Initialized (k_turb={config.TurbidityCoefficient:0.##}, techBonus=+{config.TechniqueLayerBonus.AffinityPerLayer}/layer, essence={config.Essence.Enabled}, marketPct={config.Essence.MarketArrivalPct}%).");
    }
}

public static class RootAffinityApi
{
    public static CharacterRootSummary Evaluate(int worldSeed, WorldCharacter person) =>
        RootAffinityEngine.EvaluateCharacter(worldSeed, person);

    public static RootAffinityProfile SetRoot(string personId, string rootId, int grade, int affinity) =>
        RootAffinityStore.SetRoot(personId, rootId, grade, affinity);

    public static RootAffinityProfile AddAffinity(int worldSeed, string personId, string rootId, int delta, int elementalRootCount = 1) =>
        RootAffinityStore.AddAffinity(worldSeed, personId, rootId, delta, elementalRootCount);
}
