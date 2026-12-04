using System.Reflection;
using Custom.RootAffinity.Config;
using Custom.RootAffinity.Data;
using Custom.RootAffinity.Engine;
using HarmonyLib;
using Xgame.Application.Contracts;
using Xgame.Application.Cultivation;
using Xgame.Application.World;
using Xgame.Domain.Content;
using Xgame.Domain.Cultivation;
using Xgame.Domain.World;

namespace Custom.RootAffinity.Patches;

[HarmonyPatch(typeof(CultivationDemand), nameof(CultivationDemand.MultiplierFor))]
internal static class CultivationDemandMultiplierPatch
{
    private static void Postfix(int rootCount, ref double __result)
    {
        RootAffinityConfig config = RootAffinityStore.Config;
        if (config.NeutralizeVanillaDemandMultiplier)
        {
            __result = config.DemandMultiplierFor(rootCount);
        }
    }
}

[HarmonyPatch(typeof(CultivationService), nameof(CultivationService.YieldFor))]
internal static class YieldForTrackPatch
{
    private static void Prefix(string track)
    {
        CultivationContext.PushYieldTrack(track);
    }

    private static void Finalizer()
    {
        CultivationContext.PopYieldTrack();
    }
}

[HarmonyPatch(typeof(CultivationService), nameof(CultivationService.RefineFactors))]
internal static class RefineFactorsPatch
{
    private static void Prefix(WorldSnapshot world, IContentCatalog content)
    {
        RootAffinityStore.BindWorld(world);
        RootAffinityStore.BindMethods(content.CultivationMethods);
        CultivationContext.EnterRefineFactors(world);
    }

    private static void Postfix(
        WorldSnapshot world,
        IContentCatalog content,
        WorldCharacter person,
        string? selectedMethodId,
        ref RefineFactorView __result)
    {
        RootAffinityConfig config = RootAffinityStore.Config;
        if (!config.ScaleCultivationProgress)
        {
            return;
        }

        string? contextTrack = CultivationContext.CurrentYieldTrack ?? CultivationContext.CurrentPractice?.Track;
        if (!string.IsNullOrEmpty(contextTrack) && !config.ScalesTrack(contextTrack))
        {
            return;
        }

        string effectiveMethodId = selectedMethodId ?? person.CultivationMethodId;
        CultivationMethodDefinition? method = content.CultivationMethods.Find(effectiveMethodId);
        if (method is not null && !config.ScalesTrack(method.Track))
        {
            return;
        }

        double mult = RootAffinityEngine.GetCultivationMethodMultiplier(
            world.WorldSeed,
            world.PlayerPersonId,
            person,
            method,
            contextTrack,
            content.CultivationMethods);

        if (Math.Abs(mult - 1.0) > 1e-6)
        {
            __result = __result with { Permanent = __result.Permanent * mult };
        }
    }

    private static void Finalizer()
    {
        CultivationContext.ExitRefineFactors();
    }
}

[HarmonyPatch(typeof(CultivationService), "PracticeOnce")]
internal static class PracticeOncePatch
{
    private static void Prefix(WorldSnapshot world, WorldCharacter player, IContentCatalog content, string track)
    {
        RootAffinityStore.BindWorld(world);
        RootAffinityStore.BindMethods(content.CultivationMethods);
        RootAffinityStore.BindMethodBooks(content.MethodBooks);
        CultivationContext.PushPractice(world, player, track);
    }

    private static void Postfix(ref MeditationOutcome __result)
    {
        List<(string PersonId, string RootId, int Delta)>? gains = CultivationContext.DrainPendingPracticeGains();
        if (gains is not null && __result is not null && __result.Accepted)
        {
            __result = __result with
            {
                World = RootAffinityStore.ApplyGainsToWorld(__result.World, gains)
            };
        }
    }

    private static void Finalizer()
    {
        CultivationContext.PopPractice();
    }
}

[HarmonyPatch(typeof(CultivationService), nameof(CultivationService.PracticeBook))]
internal static class PracticeBookPatch
{
    private static void Prefix(WorldSnapshot world, IContentCatalog content)
    {
        RootAffinityStore.BindWorld(world);
        RootAffinityStore.BindMethods(content.CultivationMethods);
        CultivationContext.PushBookPractice(world, world.PlayerCharacter, content.MethodBooks);
    }

    private static void Finalizer()
    {
        CultivationContext.PopBookPractice();
    }
}

[HarmonyPatch(typeof(WorldAdvanceService), "SettleMonth")]
internal static class SettleMonthPatch
{
    private static void Prefix(WorldSnapshot world, IContentCatalog content)
    {
        RootAffinityStore.BindWorld(world);
        RootAffinityStore.BindMethods(content.CultivationMethods);
        CultivationContext.EnterSettleMonth(world);
    }

    private static void Finalizer()
    {
        CultivationContext.ExitSettleMonth();
    }
}

[HarmonyPatch(typeof(WorldAdvanceService), nameof(WorldAdvanceService.Progress))]
internal static class QiMinorBreakthroughPatch
{
    private static void Postfix(
        WorldCharacter person,
        int worldSeed,
        ref WorldCharacter __result)
    {
        if (person is null || __result is null || !person.IsAlive || !__result.IsAlive)
        {
            return;
        }

        if (!string.Equals(person.Realm, __result.Realm, StringComparison.Ordinal))
        {
            return;
        }

        int stagesGained = __result.RealmStage - person.RealmStage;
        if (stagesGained <= 0)
        {
            return;
        }

        string? playerPersonId = CultivationContext.CurrentPractice?.PlayerPersonId
                                 ?? (CultivationContext.InSettleMonth ? CultivationContext.CurrentPlayerPersonId : RootAffinityStore.ActivePlayerPersonId);

        __result = MinorBreakthroughAffinityRules.GrantForMinorBreakthroughPure(
            worldSeed,
            playerPersonId,
            __result,
            stagesGained,
            "qi");
    }
}

[HarmonyPatch(typeof(MethodGrantRules), nameof(MethodGrantRules.CultivationMultiplier))]
internal static class NpcCultivationMultiplierPatch
{
    private static void Postfix(
        WorldCharacter person,
        CultivationMethodCatalogDefinition? methods,
        ref double __result)
    {
        if (methods is not null)
        {
            RootAffinityStore.BindMethods(methods);
        }

        RootAffinityConfig config = RootAffinityStore.Config;
        if (!CultivationContext.InSettleMonth
            || CultivationContext.InRefineFactors
            || !config.ScaleCultivationProgress
            || methods is null)
        {
            return;
        }

        string track = CultivationContext.GetNpcMonthTrack(person.PersonId);
        if (!config.ScalesTrack(track))
        {
            return;
        }

        string methodId = RootAffinityEngine.ActiveMethodIdForTrack(person, track);
        CultivationMethodDefinition? method = methods.Find(methodId);
        if (method is not null && !config.ScalesTrack(method.Track))
        {
            return;
        }

        double mult = RootAffinityEngine.GetCultivationMethodMultiplier(
            CultivationContext.CurrentWorldSeed,
            CultivationContext.CurrentPlayerPersonId,
            person,
            method,
            track,
            methods);

        if (Math.Abs(mult - 1.0) > 1e-6)
        {
            __result *= mult;
        }
    }
}

[HarmonyPatch(typeof(MethodGrantRules), nameof(MethodGrantRules.Advance))]
internal static class MethodMasteryAdvancePatch
{
    private static void Prefix(
        CultivationMethodDefinition? method,
        IReadOnlyList<string>? practitionerRoots,
        ref double months)
    {
        RootAffinityConfig config = RootAffinityStore.Config;
        if (method is null
            || practitionerRoots is null
            || months <= 0.0
            || !config.ScaleMethodMastery
            || !config.ScalesTrack(method.Track))
        {
            return;
        }

        CultivationContext.PracticeScope? scope = CultivationContext.CurrentPractice;
        if (scope is not null && ReferenceEquals(scope.Person.Profile.SpiritualRootIds, practitionerRoots))
        {
            double mult = RootAffinityEngine.GetCultivationMethodMultiplier(
                scope.WorldSeed,
                scope.PlayerPersonId,
                scope.Person,
                method,
                method.Track);
            months *= mult;
            return;
        }

        WorldCharacter? npc = CultivationContext.LastRankCeilingPerson;
        if (npc is not null && ReferenceEquals(npc.Profile.SpiritualRootIds, practitionerRoots))
        {
            double mult = RootAffinityEngine.GetCultivationMethodMultiplier(
                CultivationContext.CurrentWorldSeed,
                CultivationContext.CurrentPlayerPersonId,
                npc,
                method,
                method.Track);
            months *= mult;
            return;
        }

        if (!CultivationContext.InSettleMonth)
        {
            WorldCharacter? player = RootAffinityStore.ActivePlayer;
            if (player is not null && ReferenceEquals(player.Profile.SpiritualRootIds, practitionerRoots))
            {
                double mult = RootAffinityEngine.GetCultivationMethodMultiplier(
                    RootAffinityStore.ActiveWorldSeed,
                    RootAffinityStore.ActivePlayerPersonId,
                    player,
                    method,
                    method.Track);
                months *= mult;
            }
        }
    }
}

[HarmonyPatch(typeof(BookLearning), nameof(BookLearning.Advance))]
internal static class BookMasteryAdvancePatch
{
    private static void Prefix(MethodBookDefinition book, ref double months)
    {
        if (months <= 0.0 || !RootAffinityStore.Config.ScaleMethodBooks)
        {
            return;
        }

        CultivationContext.BookPracticeScope? scope = CultivationContext.CurrentBookPractice;
        if (scope is not null)
        {
            IReadOnlyList<string> roots = scope.Books.RootsOf(book);
            double mult = RootAffinityEngine.GetBookMultiplier(
                scope.WorldSeed,
                scope.PlayerPersonId,
                scope.Person,
                roots);
            months *= mult;
            return;
        }

        if (!CultivationContext.InSettleMonth)
        {
            WorldCharacter? player = RootAffinityStore.ActivePlayer;
            MethodBookCatalogDefinition? books = RootAffinityStore.ActiveMethodBooks;
            if (player is not null && books is not null)
            {
                IReadOnlyList<string> roots = books.RootsOf(book);
                double mult = RootAffinityEngine.GetBookMultiplier(
                    RootAffinityStore.ActiveWorldSeed,
                    RootAffinityStore.ActivePlayerPersonId,
                    player,
                    roots);
                months *= mult;
            }
        }
    }
}
internal static class DynamicCultivationHelperPatches
{
    private static FieldInfo? _trackBarTupleItem1Field;
    private static PropertyInfo? _trackBarRealmProp;
    private static PropertyInfo? _trackBarStageProp;

    public static void Apply(Harmony harmony)
    {
        PatchBySimpleTypeName(
            harmony,
            "TrackPreference",
            "TrackForMonth",
            postfix: new HarmonyMethod(typeof(DynamicCultivationHelperPatches), nameof(TrackForMonthPostfix)));

        PatchBySimpleTypeName(
            harmony,
            "TrackPreference",
            "StalledTrack",
            postfix: new HarmonyMethod(typeof(DynamicCultivationHelperPatches), nameof(StalledTrackPostfix)));

        PatchBySimpleTypeName(
            harmony,
            "MethodLearning",
            "RankCeiling",
            prefix: new HarmonyMethod(typeof(DynamicCultivationHelperPatches), nameof(RankCeilingPrefix)));

        PatchTrackBarAdd(harmony);
        EssencePricingPatch.Apply(harmony);
    }

    private static void PatchTrackBarAdd(Harmony harmony)
    {
        try
        {
            Type? targetType = AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => a.GetName().Name?.StartsWith("Xgame", StringComparison.Ordinal) == true)
                .SelectMany(SafeGetTypes)
                .FirstOrDefault(t => string.Equals(t.Name, "TrackBarRules", StringComparison.Ordinal));

            if (targetType is null)
            {
                Console.WriteLine("[custom.root_affinity] Helper type 'TrackBarRules' not found.");
                return;
            }

            MethodInfo? addMethod = AccessTools.GetDeclaredMethods(targetType)
                .FirstOrDefault(m =>
                    string.Equals(m.Name, "Add", StringComparison.Ordinal)
                    && m.GetParameters().Length >= 4
                    && m.GetParameters()[1].ParameterType == typeof(double)
                    && m.GetParameters()[2].ParameterType == typeof(WorldCharacter)
                    && m.GetParameters()[3].ParameterType == typeof(CultivationModelDefinition));

            if (addMethod is null)
            {
                Console.WriteLine("[custom.root_affinity] Helper method 'TrackBarRules.Add' not found.");
                return;
            }

            harmony.Patch(
                addMethod,
                postfix: new HarmonyMethod(typeof(DynamicCultivationHelperPatches), nameof(TrackBarAddPostfix)));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[custom.root_affinity] Could not patch 'TrackBarRules.Add': {ex.Message}");
        }
    }

    private static void PatchBySimpleTypeName(
        Harmony harmony,
        string simpleTypeName,
        string methodName,
        HarmonyMethod? prefix = null,
        HarmonyMethod? postfix = null)
    {
        try
        {
            Type? targetType = AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => a.GetName().Name?.StartsWith("Xgame", StringComparison.Ordinal) == true)
                .SelectMany(SafeGetTypes)
                .FirstOrDefault(t => string.Equals(t.Name, simpleTypeName, StringComparison.Ordinal));

            if (targetType is null)
            {
                Console.WriteLine($"[custom.root_affinity] Optional helper type '{simpleTypeName}' not found.");
                return;
            }

            MethodInfo? targetMethod = AccessTools.GetDeclaredMethods(targetType)
                .FirstOrDefault(m =>
                    string.Equals(m.Name, methodName, StringComparison.Ordinal)
                    && m.GetParameters().Length > 0
                    && m.GetParameters()[0].ParameterType == typeof(WorldCharacter));

            if (targetMethod is null)
            {
                Console.WriteLine($"[custom.root_affinity] Optional helper method '{simpleTypeName}.{methodName}' not found.");
                return;
            }

            harmony.Patch(targetMethod, prefix: prefix, postfix: postfix);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[custom.root_affinity] Could not patch helper '{simpleTypeName}.{methodName}': {ex.Message}");
        }
    }

    private static IEnumerable<Type> SafeGetTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(t => t is not null)!;
        }
    }

    private static void TrackForMonthPostfix(WorldCharacter __0, string __result)
    {
        if (CultivationContext.InSettleMonth && __0 is not null)
        {
            CultivationContext.RecordNpcMonthTrack(__0.PersonId, __result);
        }
    }

    private static void StalledTrackPostfix(WorldCharacter __0, string? __result)
    {
        if (CultivationContext.InSettleMonth && __0 is not null && !string.IsNullOrEmpty(__result))
        {
            CultivationContext.RecordNpcMonthTrack(__0.PersonId, __result);
        }
    }

    private static void RankCeilingPrefix(WorldCharacter __0)
    {
        if (CultivationContext.InSettleMonth && __0 is not null)
        {
            CultivationContext.RecordRankCeilingPerson(__0);
        }
    }

    private static void TrackBarAddPostfix(
        object? __0,
        WorldCharacter? __2,
        CultivationModelDefinition? __3,
        object? __result)
    {
        CultivationContext.PracticeScope? practice = CultivationContext.CurrentPractice;
        bool inSettleMonth = CultivationContext.InSettleMonth;

        if ((practice is null && !inSettleMonth) || __0 is null || __2 is null || __3 is null || __result is null)
        {
            return;
        }

        _trackBarTupleItem1Field ??= __result.GetType().GetField("Item1");
        object? afterBar = _trackBarTupleItem1Field?.GetValue(__result);
        if (afterBar is null)
        {
            return;
        }

        Type barType = __0.GetType();
        _trackBarRealmProp ??= AccessTools.Property(barType, "Realm");
        _trackBarStageProp ??= AccessTools.Property(barType, "Stage");
        if (_trackBarRealmProp is null || _trackBarStageProp is null)
        {
            return;
        }

        string beforeRealm = _trackBarRealmProp.GetValue(__0) as string ?? string.Empty;
        int beforeStage = _trackBarStageProp.GetValue(__0) is int bs ? bs : 0;
        string afterRealm = _trackBarRealmProp.GetValue(afterBar) as string ?? string.Empty;
        int afterStage = _trackBarStageProp.GetValue(afterBar) is int ast ? ast : 0;

        int beforeRank = __3.RealmRankOf(beforeRealm);
        int afterRank = __3.RealmRankOf(afterRealm);

        int stagesGained;
        if (beforeRank <= 0)
        {
            stagesGained = afterRank > 0 ? Math.Max(0, afterStage - 1) : 0;
        }
        else if (afterRank == beforeRank)
        {
            stagesGained = Math.Max(0, afterStage - beforeStage);
        }
        else if (afterRank > beforeRank)
        {
            stagesGained = Math.Max(0, (afterRank - beforeRank) * 10 + (afterStage - beforeStage));
        }
        else
        {
            stagesGained = 0;
        }

        if (stagesGained <= 0)
        {
            return;
        }

        int worldSeed = practice?.WorldSeed ?? CultivationContext.CurrentWorldSeed;
        string? playerPersonId = practice?.PlayerPersonId ?? CultivationContext.CurrentPlayerPersonId;
        string track = practice is not null
            ? practice.Track
            : CultivationContext.GetNpcMonthTrack(__2.PersonId);

        if (string.Equals(track, "qi", StringComparison.Ordinal))
        {
            track = "body";
        }

        MinorBreakthroughAffinityRules.GrantForMinorBreakthrough(
            worldSeed,
            playerPersonId,
            __2,
            stagesGained,
            track);
    }
}
