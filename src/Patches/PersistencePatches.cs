using Custom.RootAffinity.Data;
using HarmonyLib;
using Xgame.Domain.World;
using Xgame.Infrastructure.Persistence;

namespace Custom.RootAffinity.Patches;

[HarmonyPatch(typeof(JsonSaveGameRepository), nameof(JsonSaveGameRepository.SaveAsync))]
internal static class SaveAsyncPatch
{
    private static void Prefix(WorldSnapshot snapshot)
    {
        RootAffinityStore.BindWorld(snapshot);
        RootAffinityStore.PersistActiveWorld();
    }
}

[HarmonyPatch(typeof(JsonSaveGameRepository), nameof(JsonSaveGameRepository.SaveToSlotAsync))]
internal static class SaveToSlotAsyncPatch
{
    private static void Prefix(WorldSnapshot snapshot)
    {
        RootAffinityStore.BindWorld(snapshot);
        RootAffinityStore.PersistActiveWorld();
    }
}
