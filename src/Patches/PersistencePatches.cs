using Custom.RootAffinity.Data;
using HarmonyLib;
using Xgame.Domain.World;
using Xgame.Infrastructure.Persistence;

namespace Custom.RootAffinity.Patches;

internal static class SaveLoadHookHelper
{
    public static async Task<WorldSnapshot?> OnLoadedAsync(Task<WorldSnapshot?> loadTask)
    {
        WorldSnapshot? loaded = await loadTask.ConfigureAwait(false);
        if (loaded is not null)
        {
            RootAffinityStore.LoadFromSavedSnapshot(loaded);
        }

        return loaded;
    }
}

[HarmonyPatch(typeof(JsonSaveGameRepository), nameof(JsonSaveGameRepository.SaveAsync))]
internal static class SaveAsyncPatch
{
    private static void Prefix(ref WorldSnapshot snapshot)
    {
        snapshot = RootAffinityStore.EmbedIntoSnapshot(snapshot);
    }
}

[HarmonyPatch(typeof(JsonSaveGameRepository), nameof(JsonSaveGameRepository.SaveToSlotAsync))]
internal static class SaveToSlotAsyncPatch
{
    private static void Prefix(ref WorldSnapshot snapshot)
    {
        snapshot = RootAffinityStore.EmbedIntoSnapshot(snapshot);
    }
}

[HarmonyPatch(typeof(JsonSaveGameRepository), nameof(JsonSaveGameRepository.LoadLatestAsync))]
internal static class LoadLatestAsyncPatch
{
    private static void Postfix(ref Task<WorldSnapshot?> __result)
    {
        __result = SaveLoadHookHelper.OnLoadedAsync(__result);
    }
}

[HarmonyPatch(typeof(JsonSaveGameRepository), nameof(JsonSaveGameRepository.LoadSlotAsync))]
internal static class LoadSlotAsyncPatch
{
    private static void Postfix(ref Task<WorldSnapshot?> __result)
    {
        __result = SaveLoadHookHelper.OnLoadedAsync(__result);
    }
}