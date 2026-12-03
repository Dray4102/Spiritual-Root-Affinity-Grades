using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Custom.RootAffinity.Config;
using Custom.RootAffinity.Engine;
using Xgame.Domain.Characters;
using Xgame.Domain.Content;
using Xgame.Domain.Cultivation;
using Xgame.Domain.World;

namespace Custom.RootAffinity.Data;

public static class RootAffinityStore
{
    private const string EmbeddedGradesKey = "custom.root_affinity:g";
    private const string EmbeddedAffinitiesKey = "custom.root_affinity:a";
    private const long EmbeddedVersionFlag = 1L << 60;

    private static readonly string[] CanonicalRoots =
    [
        "root.metal",
        "root.wood",
        "root.water",
        "root.fire",
        "root.earth"
    ];

    private static readonly object Sync = new();
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static string _modFolder = string.Empty;
    private static RootAffinityConfig _config = RootAffinityConfig.Default;

    private static Guid _activeWorldId = Guid.Empty;
    private static int _activeWorldSeed;
    private static string? _activePlayerPersonId;
    private static WorldCharacter? _activePlayer;
    private static CultivationMethodCatalogDefinition? _activeMethods;
    private static MethodBookCatalogDefinition? _activeMethodBooks;
    private static WorldRootAffinitySaveFile _activeData = new();

    private static readonly Dictionary<(int Seed, string PersonId, string RootId), RootAffinityProfile> Cache = new();

    public static RootAffinityConfig Config => _config;

    public static int ActiveWorldSeed
    {
        get
        {
            lock (Sync)
            {
                return _activeWorldSeed;
            }
        }
    }

    public static string? ActivePlayerPersonId
    {
        get
        {
            lock (Sync)
            {
                return _activePlayerPersonId;
            }
        }
    }

    public static WorldCharacter? ActivePlayer
    {
        get
        {
            lock (Sync)
            {
                return _activePlayer;
            }
        }
    }

    public static MethodBookCatalogDefinition? ActiveMethodBooks
    {
        get
        {
            lock (Sync)
            {
                return _activeMethodBooks;
            }
        }
    }

    public static CultivationMethodCatalogDefinition? ActiveMethods
    {
        get
        {
            lock (Sync)
            {
                return _activeMethods;
            }
        }
    }

    public static void BindMethods(CultivationMethodCatalogDefinition? methods)
    {
        if (methods is null)
        {
            return;
        }

        lock (Sync)
        {
            _activeMethods = methods;
        }
    }

    public static void BindMethodBooks(MethodBookCatalogDefinition? books)
    {
        if (books is null)
        {
            return;
        }

        lock (Sync)
        {
            _activeMethodBooks = books;
        }
    }

    public static void Initialize(string modFolder, RootAffinityConfig config)
    {
        lock (Sync)
        {
            _modFolder = modFolder;
            _config = config.Normalized();
            Cache.Clear();
        }
    }

    /// <summary>
    /// Force-reloads in-memory root profiles strictly from a save file snapshot that was just
    /// loaded by JsonSaveGameRepository. Guarantees rolling back to an older save slot (even with
    /// the same WorldId) restores that save's exact Grades and Affinities.
    /// </summary>
    public static void LoadFromSavedSnapshot(WorldSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            return;
        }

        lock (Sync)
        {
            ResetFromSnapshotLocked(snapshot);
        }
    }

    /// <summary>
    /// Binds the active runtime world snapshot. Resets RAM when switching to a different world
    /// (e.g., starting a New Game) and seeds any newly spawned characters or newly gained roots.
    /// </summary>
    public static void BindWorld(WorldSnapshot? world)
    {
        if (world is null)
        {
            return;
        }

        lock (Sync)
        {
            BindWorldLocked(world);
        }
    }

    /// <summary>
    /// Embeds every character's current Grades and Affinities directly into the WorldSnapshot
    /// before JsonSaveGameRepository serializes it to disk (autosave, quicksave, manual, ironman).
    /// </summary>
    public static WorldSnapshot EmbedIntoSnapshot(WorldSnapshot snapshot)
    {
        if (snapshot is null)
        {
            return snapshot!;
        }

        lock (Sync)
        {
            BindWorldLocked(snapshot);

            WorldCharacter[]? updatedChars = EmbedListLocked(snapshot.Characters);
            WorldCharacter[]? updatedDeparted = snapshot.Departed is not null
                ? EmbedListLocked(snapshot.Departed)
                : null;

            if (updatedChars is null && updatedDeparted is null)
            {
                return snapshot;
            }

            return snapshot with
            {
                Characters = updatedChars ?? snapshot.Characters,
                Departed = updatedDeparted ?? snapshot.Departed
            };
        }
    }

    public static RootAffinityProfile GetOrCreate(int worldSeed, string personId, string rootId, int elementalRootCount = 1)
    {
        lock (Sync)
        {
            if (_activeData.Characters.TryGetValue(personId, out Dictionary<string, RootAffinityProfile>? byRoot) &&
                byRoot.TryGetValue(rootId, out RootAffinityProfile? saved))
            {
                return Clamp(saved);
            }

            (int, string, string) key = (worldSeed, personId, rootId);
            if (Cache.TryGetValue(key, out RootAffinityProfile? cached))
            {
                return cached;
            }

            RootAffinityProfile rolled = RollSingleBirthRoot(worldSeed, personId, rootId, Math.Max(1, elementalRootCount), _config);
            Cache[key] = rolled;
            return rolled;
        }
    }

    public static RootAffinityProfile SetRoot(string personId, string rootId, int grade, int affinity)
    {
        lock (Sync)
        {
            RootAffinityProfile clamped = Clamp(new RootAffinityProfile(grade, affinity));
            if (!_activeData.Characters.TryGetValue(personId, out Dictionary<string, RootAffinityProfile>? byRoot))
            {
                byRoot = new Dictionary<string, RootAffinityProfile>(StringComparer.Ordinal);
                _activeData.Characters[personId] = byRoot;
            }

            byRoot[rootId] = clamped;
            Cache[(_activeWorldSeed, personId, rootId)] = clamped;
            return clamped;
        }
    }

    public static RootAffinityProfile AddAffinity(int worldSeed, string personId, string rootId, int delta, int elementalRootCount = 1)
    {
        lock (Sync)
        {
            RootAffinityProfile current;
            if (_activeData.Characters.TryGetValue(personId, out Dictionary<string, RootAffinityProfile>? byRoot) &&
                byRoot.TryGetValue(rootId, out RootAffinityProfile? saved))
            {
                current = Clamp(saved);
            }
            else if (Cache.TryGetValue((worldSeed, personId, rootId), out RootAffinityProfile? cached))
            {
                current = Clamp(cached);
            }
            else
            {
                current = RollSingleBirthRoot(worldSeed, personId, rootId, Math.Max(1, elementalRootCount), _config);
            }

            RootAffinityProfile clamped = Clamp(new RootAffinityProfile(current.Grade, current.Affinity + delta));
            if (byRoot is null)
            {
                byRoot = new Dictionary<string, RootAffinityProfile>(StringComparer.Ordinal);
                _activeData.Characters[personId] = byRoot;
            }

            byRoot[rootId] = clamped;
            Cache[(worldSeed, personId, rootId)] = clamped;
            if (worldSeed != _activeWorldSeed)
            {
                Cache[(_activeWorldSeed, personId, rootId)] = clamped;
            }

            return clamped;
        }
    }

    /// <summary>
    /// Retained for API compatibility; persistence is now embedded directly into each game save
    /// via EmbedIntoSnapshot on SaveAsync / SaveToSlotAsync.
    /// </summary>
    public static void PersistActiveWorld()
    {
    }

    private static void BindWorldLocked(WorldSnapshot world)
    {
        _activePlayerPersonId = world.PlayerPersonId;
        _activePlayer = world.PersonById(world.PlayerPersonId);

        bool switched = _activeWorldId != world.WorldId
            || _activeWorldSeed != world.WorldSeed
            || world.WorldId == Guid.Empty;

        if (switched)
        {
            ResetFromSnapshotLocked(world);
            return;
        }

        if (world.Characters is not null)
        {
            SeedMissingCharactersLocked(world);
        }
    }

    private static void ResetFromSnapshotLocked(WorldSnapshot world)
    {
        _activeWorldId = world.WorldId;
        _activeWorldSeed = world.WorldSeed;
        _activePlayerPersonId = world.PlayerPersonId;
        _activePlayer = world.PersonById(world.PlayerPersonId);
        Cache.Clear();

        WorldRootAffinitySaveFile nextData = new()
        {
            WorldId = world.WorldId,
            WorldSeed = world.WorldSeed
        };

        int embeddedCount = ReadEmbeddedCharactersLocked(world, nextData);
        if (embeddedCount == 0)
        {
            // One-time read-only migration for saves created with v1.4.1 (which wrote to data/world_<id>.json).
            WorldRootAffinitySaveFile? legacy = TryLoadLegacyWorldFileLocked(world.WorldId, world.WorldSeed);
            if (legacy is not null)
            {
                nextData = legacy;
            }
        }

        _activeData = nextData;

        if (world.Characters is not null)
        {
            SeedMissingCharactersLocked(world);
        }
    }

    private static int ReadEmbeddedCharactersLocked(WorldSnapshot world, WorldRootAffinitySaveFile target)
    {
        int loadedCount = 0;
        if (world.Characters is not null)
        {
            loadedCount += ReadEmbeddedListLocked(world.Characters, world.WorldSeed, target);
        }

        if (world.Departed is not null)
        {
            loadedCount += ReadEmbeddedListLocked(world.Departed, world.WorldSeed, target);
        }

        return loadedCount;
    }

    private static int ReadEmbeddedListLocked(
        IReadOnlyList<WorldCharacter> list,
        int worldSeed,
        WorldRootAffinitySaveFile target)
    {
        int count = 0;
        for (int i = 0; i < list.Count; i++)
        {
            WorldCharacter person = list[i];
            if (person is null)
            {
                continue;
            }

            IReadOnlyDictionary<string, long>? events = person.Crafts?.LastPracticeEvents;
            if (events is null
                || !events.TryGetValue(EmbeddedGradesKey, out long packedGrades)
                || !events.TryGetValue(EmbeddedAffinitiesKey, out long packedAffinities))
            {
                continue;
            }

            Dictionary<string, RootAffinityProfile>? unpacked = UnpackProfiles(packedGrades, packedAffinities);
            if (unpacked is null || unpacked.Count == 0)
            {
                continue;
            }

            Dictionary<string, RootAffinityProfile> clampedMap = new(StringComparer.Ordinal);
            foreach (KeyValuePair<string, RootAffinityProfile> pair in unpacked)
            {
                RootAffinityProfile clamped = Clamp(pair.Value);
                clampedMap[pair.Key] = clamped;
                Cache[(worldSeed, person.PersonId, pair.Key)] = clamped;
            }

            target.Characters[person.PersonId] = clampedMap;
            count++;
        }

        return count;
    }

    private static WorldCharacter[]? EmbedListLocked(IReadOnlyList<WorldCharacter> list)
    {
        if (list.Count == 0)
        {
            return null;
        }

        WorldCharacter[]? copy = null;
        for (int i = 0; i < list.Count; i++)
        {
            WorldCharacter person = list[i];
            if (person is null)
            {
                continue;
            }

            if (!_activeData.Characters.TryGetValue(person.PersonId, out Dictionary<string, RootAffinityProfile>? byRoot)
                || byRoot.Count == 0)
            {
                continue;
            }

            (long packedGrades, long packedAffinities) = PackProfiles(byRoot);
            if (packedGrades == 0L || packedAffinities == 0L)
            {
                continue;
            }

            IReadOnlyDictionary<string, long>? existingEvents = person.Crafts?.LastPracticeEvents;
            if (existingEvents is not null
                && existingEvents.TryGetValue(EmbeddedGradesKey, out long curG) && curG == packedGrades
                && existingEvents.TryGetValue(EmbeddedAffinitiesKey, out long curA) && curA == packedAffinities)
            {
                continue;
            }

            CraftState craftState = person.Crafts ?? CraftState.Empty;
            Dictionary<string, long> nextEvents = existingEvents is not null
                ? new Dictionary<string, long>(existingEvents, StringComparer.Ordinal)
                : new Dictionary<string, long>(StringComparer.Ordinal);
            nextEvents[EmbeddedGradesKey] = packedGrades;
            nextEvents[EmbeddedAffinitiesKey] = packedAffinities;

            WorldCharacter updated = person with
            {
                Crafts = craftState with
                {
                    LastPracticeEvents = nextEvents
                }
            };

            if (copy is null)
            {
                copy = new WorldCharacter[list.Count];
                for (int j = 0; j < list.Count; j++)
                {
                    copy[j] = list[j];
                }
            }

            copy[i] = updated;
        }

        return copy;
    }

    private static (long Grades, long Affinities) PackProfiles(Dictionary<string, RootAffinityProfile> byRoot)
    {
        long g = EmbeddedVersionFlag;
        long a = EmbeddedVersionFlag;
        bool any = false;

        for (int i = 0; i < CanonicalRoots.Length; i++)
        {
            if (!byRoot.TryGetValue(CanonicalRoots[i], out RootAffinityProfile? profile))
            {
                continue;
            }

            int grade = Math.Clamp(profile.Grade, 1, 9);
            int affinity = Math.Clamp(profile.Affinity, 1, 1000);
            g |= ((long)grade & 0xFL) << (i * 4);
            a |= ((long)affinity & 0x3FFL) << (i * 10);
            any = true;
        }

        return any ? (g, a) : (0L, 0L);
    }

    private static Dictionary<string, RootAffinityProfile>? UnpackProfiles(long packedGrades, long packedAffinities)
    {
        if ((packedGrades & EmbeddedVersionFlag) == 0L || (packedAffinities & EmbeddedVersionFlag) == 0L)
        {
            return null;
        }

        Dictionary<string, RootAffinityProfile> result = new(StringComparer.Ordinal);
        for (int i = 0; i < CanonicalRoots.Length; i++)
        {
            int grade = (int)((packedGrades >> (i * 4)) & 0xFL);
            int affinity = (int)((packedAffinities >> (i * 10)) & 0x3FFL);
            if (grade > 0 && affinity > 0)
            {
                result[CanonicalRoots[i]] = new RootAffinityProfile(grade, affinity);
            }
        }

        return result;
    }

    private static bool SeedMissingCharactersLocked(WorldSnapshot world)
    {
        bool addedAny = false;
        IReadOnlyList<WorldCharacter> characters = world.Characters;

        for (int i = 0; i < characters.Count; i++)
        {
            WorldCharacter person = characters[i];
            if (person is null)
            {
                continue;
            }

            List<string> elementalRoots = ExtractElementalRoots(person.Profile.SpiritualRootIds);
            if (elementalRoots.Count == 0)
            {
                continue;
            }

            bool isPlayer = string.Equals(person.PersonId, world.PlayerPersonId, StringComparison.Ordinal);

            if (!_activeData.Characters.TryGetValue(person.PersonId, out Dictionary<string, RootAffinityProfile>? byRoot))
            {
                byRoot = new Dictionary<string, RootAffinityProfile>(StringComparer.Ordinal);
                _activeData.Characters[person.PersonId] = byRoot;
            }

            bool hasMissing = false;
            for (int r = 0; r < elementalRoots.Count; r++)
            {
                if (!byRoot.ContainsKey(elementalRoots[r]))
                {
                    hasMissing = true;
                    break;
                }
            }

            if (!hasMissing)
            {
                continue;
            }

            Dictionary<string, RootAffinityProfile> rolled = isPlayer || !_config.NpcStartingScaling.Enabled
                ? RollBirthProfiles(world.WorldSeed, person.PersonId, elementalRoots, _config)
                : StartingNpcRootScaler.RollAllRootsForNpc(world.WorldSeed, person, elementalRoots, _config);

            for (int r = 0; r < elementalRoots.Count; r++)
            {
                string rootId = elementalRoots[r];
                if (byRoot.ContainsKey(rootId))
                {
                    continue;
                }

                RootAffinityProfile clamped = Clamp(rolled[rootId]);
                byRoot[rootId] = clamped;
                Cache[(world.WorldSeed, person.PersonId, rootId)] = clamped;
                addedAny = true;
            }
        }

        return addedAny;
    }

    internal static Dictionary<string, RootAffinityProfile> RollBirthProfiles(
        int worldSeed,
        string personId,
        IReadOnlyList<string> elementalRoots,
        RootAffinityConfig config)
    {
        int n = Math.Max(1, elementalRoots.Count);
        Dictionary<string, RootAffinityProfile> map = new(StringComparer.Ordinal);
        for (int i = 0; i < elementalRoots.Count; i++)
        {
            string rootId = elementalRoots[i];
            map[rootId] = RollSingleBirthRoot(worldSeed, personId, rootId, n, config);
        }

        return map;
    }

    internal static RootAffinityProfile RollSingleBirthRoot(
        int worldSeed,
        string personId,
        string rootId,
        int elementalRootCount,
        RootAffinityConfig config)
    {
        int n = Math.Max(1, elementalRootCount);

        byte[] charHash = SHA256.HashData(Encoding.UTF8.GetBytes(
            $"custom.root_affinity|birth_budget|v2|{worldSeed}|{personId}"));
        uint budgetRaw = BinaryPrimitives.ReadUInt32LittleEndian(charHash.AsSpan(0, 4));
        double budgetUnit = budgetRaw / (double)uint.MaxValue;
        double totalBudget = config.Affinity.BirthBudgetMin
            + budgetUnit * (config.Affinity.BirthBudgetMax - config.Affinity.BirthBudgetMin);
        double basePerRoot = totalBudget / n;

        byte[] rootHash = SHA256.HashData(Encoding.UTF8.GetBytes(
            $"custom.root_affinity|birth_root|v2|{worldSeed}|{personId}|{rootId}"));
        uint gradeRollRaw = BinaryPrimitives.ReadUInt32LittleEndian(rootHash.AsSpan(0, 4));
        uint errorRollRaw = BinaryPrimitives.ReadUInt32LittleEndian(rootHash.AsSpan(4, 4));

        long totalWeight = 0;
        for (int i = 0; i < config.Grades.Count; i++)
        {
            totalWeight += Math.Max(0, config.Grades[i].Weight);
        }

        int chosenGrade = config.Grades[0].Grade;
        if (totalWeight > 0)
        {
            long target = (long)((ulong)gradeRollRaw % (ulong)totalWeight);
            long cursor = 0;
            for (int i = 0; i < config.Grades.Count; i++)
            {
                cursor += Math.Max(0, config.Grades[i].Weight);
                if (target < cursor)
                {
                    chosenGrade = config.Grades[i].Grade;
                    break;
                }
            }
        }

        double errorUnit = (errorRollRaw / (double)uint.MaxValue) * 2.0 - 1.0;
        int rolledAffinity = (int)Math.Round(
            basePerRoot * (1.0 + config.Affinity.BirthErrorPct * errorUnit),
            MidpointRounding.AwayFromZero);
        rolledAffinity = Math.Clamp(rolledAffinity, config.Affinity.Min, config.Affinity.Max);

        return new RootAffinityProfile(chosenGrade, rolledAffinity);
    }

    internal static List<string> ExtractElementalRoots(IReadOnlyList<string> roots)
    {
        List<string> result = new(roots.Count);
        for (int i = 0; i < roots.Count; i++)
        {
            string id = roots[i];
            if (SpiritualRootIds.Elemental.Contains(id) && !result.Contains(id, StringComparer.Ordinal))
            {
                result.Add(id);
            }
        }

        return result;
    }

    private static RootAffinityProfile Clamp(RootAffinityProfile profile)
    {
        int minGrade = _config.Grades[0].Grade;
        int maxGrade = _config.Grades[^1].Grade;
        int grade = Math.Clamp(profile.Grade, minGrade, maxGrade);
        int affinity = Math.Clamp(profile.Affinity, _config.Affinity.Min, _config.Affinity.Max);
        return new RootAffinityProfile(grade, affinity);
    }

    private static WorldRootAffinitySaveFile? TryLoadLegacyWorldFileLocked(Guid worldId, int worldSeed)
    {
        if (worldId == Guid.Empty || string.IsNullOrEmpty(_modFolder))
        {
            return null;
        }

        string path = Path.Combine(_modFolder, "data", $"world_{worldId:N}.json");
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            string json = File.ReadAllText(path);
            WorldRootAffinitySaveFile? loaded = JsonSerializer.Deserialize<WorldRootAffinitySaveFile>(json, JsonOptions);
            if (loaded is not null)
            {
                loaded.Characters ??= new Dictionary<string, Dictionary<string, RootAffinityProfile>>(StringComparer.Ordinal);
                loaded.WorldId = worldId;
                loaded.WorldSeed = worldSeed;
                Console.WriteLine($"[custom.root_affinity] Migrated legacy world data '{Path.GetFileName(path)}' into memory; it will embed directly into the game save on next save.");
                return loaded;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[custom.root_affinity] Could not read legacy world data '{path}': {ex.Message}");
        }

        return null;
    }
}