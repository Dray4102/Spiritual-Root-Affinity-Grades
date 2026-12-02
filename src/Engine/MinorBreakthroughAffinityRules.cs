using Custom.RootAffinity.Config;
using Custom.RootAffinity.Data;
using Xgame.Domain.World;

namespace Custom.RootAffinity.Engine;

internal static class MinorBreakthroughAffinityRules
{
    public static void GrantForMinorBreakthrough(
        int worldSeed,
        string? playerPersonId,
        WorldCharacter person,
        int stagesGained,
        string track)
    {
        if (person is null || !person.IsAlive || stagesGained <= 0)
        {
            return;
        }

        RootAffinityConfig config = RootAffinityStore.Config;
        MinorBreakthroughConfig mb = config.MinorBreakthrough;
        if (!mb.Enabled || !mb.AppliesToTrack(track))
        {
            return;
        }

        string? effectivePlayerId = !string.IsNullOrEmpty(playerPersonId)
            ? playerPersonId
            : RootAffinityStore.ActivePlayerPersonId;

        if (!RootAffinityEngine.AppliesTo(person, effectivePlayerId))
        {
            return;
        }

        List<string> elementalRoots = RootAffinityStore.ExtractElementalRoots(person.Profile.SpiritualRootIds);
        if (elementalRoots.Count == 0)
        {
            return;
        }

        int effectiveSeed = worldSeed != 0 ? worldSeed : RootAffinityStore.ActiveWorldSeed;
        int maxAffinity = config.Affinity.Max;
        int safeSteps = Math.Clamp(stagesGained, 1, 20);
        int rootCount = elementalRoots.Count;

        for (int step = 0; step < safeSteps; step++)
        {
            CharacterRootSummary summary = RootAffinityEngine.EvaluateCharacter(effectiveSeed, person);
            List<string> eligible = new(rootCount);
            for (int i = 0; i < rootCount; i++)
            {
                string rootId = elementalRoots[i];
                if (summary.Roots.TryGetValue(rootId, out RootEvaluation? eval) && eval.Affinity < maxAffinity)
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
            int headroom = maxAffinity - summary.Roots[chosenRoot].Affinity;
            int actualGain = Math.Min(rolledGain, headroom);
            if (actualGain <= 0)
            {
                continue;
            }

            RootAffinityStore.AddAffinity(
                effectiveSeed,
                person.PersonId,
                chosenRoot,
                actualGain,
                rootCount);

            if (!string.IsNullOrEmpty(effectivePlayerId)
                && string.Equals(person.PersonId, effectivePlayerId, StringComparison.Ordinal))
            {
                int newTotal = summary.Roots[chosenRoot].Affinity + actualGain;
                Console.WriteLine(
                    $"[custom.root_affinity] Minor breakthrough ({track}): {chosenRoot} +{actualGain} -> {newTotal}/{maxAffinity}");
            }
        }
    }
}
