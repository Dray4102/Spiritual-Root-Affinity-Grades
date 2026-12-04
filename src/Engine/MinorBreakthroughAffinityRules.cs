using Custom.RootAffinity.Config;
using Custom.RootAffinity.Data;
using Xgame.Domain.World;

namespace Custom.RootAffinity.Engine;

internal static class MinorBreakthroughAffinityRules
{
    public static WorldCharacter GrantForMinorBreakthroughPure(
        int worldSeed,
        string? playerPersonId,
        WorldCharacter person,
        int stagesGained,
        string track)
    {
        if (!TryRollGains(worldSeed, playerPersonId, person, stagesGained, track, out List<(string RootId, int Gain)> gains))
        {
            return person;
        }

        int effectiveSeed = worldSeed != 0 ? worldSeed : RootAffinityStore.ActiveWorldSeed;
        WorldCharacter updated = person;
        for (int i = 0; i < gains.Count; i++)
        {
            updated = RootAffinityStore.WithAddedAffinity(effectiveSeed, updated, gains[i].RootId, gains[i].Gain);
        }

        return updated;
    }

    public static void GrantForMinorBreakthrough(
        int worldSeed,
        string? playerPersonId,
        WorldCharacter person,
        int stagesGained,
        string track)
    {
        if (!TryRollGains(worldSeed, playerPersonId, person, stagesGained, track, out List<(string RootId, int Gain)> gains))
        {
            return;
        }

        bool inPractice = CultivationContext.CurrentPractice is not null;
        for (int i = 0; i < gains.Count; i++)
        {
            if (inPractice)
            {
                CultivationContext.RecordPendingPracticeGain(person.PersonId, gains[i].RootId, gains[i].Gain);
            }
            else
            {
                RootAffinityStore.AddPendingAffinityDelta(person.PersonId, gains[i].RootId, gains[i].Gain);
            }
        }
    }

    private static bool TryRollGains(
        int worldSeed,
        string? playerPersonId,
        WorldCharacter person,
        int stagesGained,
        string track,
        out List<(string RootId, int Gain)> gains)
    {
        gains = new List<(string RootId, int Gain)>();
        if (person is null || !person.IsAlive || stagesGained <= 0)
        {
            return false;
        }

        RootAffinityConfig config = RootAffinityStore.Config;
        MinorBreakthroughConfig mb = config.MinorBreakthrough;
        if (!mb.Enabled || !mb.AppliesToTrack(track))
        {
            return false;
        }

        string? effectivePlayerId = !string.IsNullOrEmpty(playerPersonId)
            ? playerPersonId
            : RootAffinityStore.ActivePlayerPersonId;

        if (!RootAffinityEngine.AppliesTo(person, effectivePlayerId))
        {
            return false;
        }

        List<string> elementalRoots = RootAffinityStore.ExtractElementalRoots(person.Profile.SpiritualRootIds);
        if (elementalRoots.Count == 0)
        {
            return false;
        }

        int effectiveSeed = worldSeed != 0 ? worldSeed : RootAffinityStore.ActiveWorldSeed;
        int maxAffinity = config.Affinity.Max;
        int safeSteps = Math.Clamp(stagesGained, 1, 20);

        CharacterRootSummary summary = RootAffinityEngine.EvaluateCharacter(effectiveSeed, person);
        Dictionary<string, int> runningAffinity = new(StringComparer.Ordinal);
        for (int i = 0; i < elementalRoots.Count; i++)
        {
            string rootId = elementalRoots[i];
            if (summary.Roots.TryGetValue(rootId, out RootEvaluation? eval))
            {
                runningAffinity[rootId] = eval.Affinity;
            }
        }

        bool isPlayer = !string.IsNullOrEmpty(effectivePlayerId)
            && string.Equals(person.PersonId, effectivePlayerId, StringComparison.Ordinal);

        for (int step = 0; step < safeSteps; step++)
        {
            List<string> eligible = new(elementalRoots.Count);
            for (int i = 0; i < elementalRoots.Count; i++)
            {
                string rootId = elementalRoots[i];
                if (runningAffinity.TryGetValue(rootId, out int cur) && cur < maxAffinity)
                {
                    eligible.Add(rootId);
                }
            }

            if (eligible.Count == 0)
            {
                break;
            }

            int rolledGain = mb.RollGain(Random.Shared);
            if (rolledGain <= 0)
            {
                continue;
            }

            string chosenRoot = eligible[Random.Shared.Next(eligible.Count)];
            int headroom = maxAffinity - runningAffinity[chosenRoot];
            int actualGain = Math.Min(rolledGain, headroom);
            if (actualGain <= 0)
            {
                continue;
            }

            runningAffinity[chosenRoot] += actualGain;
            gains.Add((chosenRoot, actualGain));

            if (isPlayer)
            {
                Console.WriteLine(
                    $"[custom.root_affinity] Minor breakthrough ({track}): {chosenRoot} +{actualGain} -> {runningAffinity[chosenRoot]}/{maxAffinity}");
            }
        }

        return gains.Count > 0;
    }
}