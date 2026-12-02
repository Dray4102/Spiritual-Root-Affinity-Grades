using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Custom.RootAffinity.Config;
using Custom.RootAffinity.Engine;
using Xgame.Domain.Content;
using Xgame.Domain.World;

namespace Custom.RootAffinity.Data;

public static class RootAffinityStore
{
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
    private static CultivationMethodCatalogDefinition? _activeMethods;
    private static WorldRootAffinitySaveFile _activeData = new();
    private static bool _dirty;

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

    public static void Initialize(string modFolder, RootAffinityConfig config)
    {
        lock (Sync)
        {
            _modFolder = modFolder;
            _config = config.Normalized();
            Cache.Clear();
        }
    }

    public static void BindWorld(WorldSnapshot? world)
    {
        if (world is null)
        {
            return;
        }

        lock (Sync)
        {
            _activePlayerPersonId = world.PlayerPersonId;

            bool switched = _activeWorldId != world.WorldId
                || _activeWorldSeed != world.WorldSeed
                || world.WorldId == Guid.Empty;

            if (switched)
            {
                if (_dirty && _activeWorldId != Guid.Empty)
                {
                    SaveLocked();
                }

                _activeWorldId = world.WorldId;
                _activeWorldSeed = world.WorldSeed;
                Cache.Clear();
                _activeData = LoadWorldLocked(world.WorldId, world.WorldSeed);
                _dirty = false;
            }

            if (world.Characters is not null)
            {
                bool addedAny = SeedMissingCharactersLocked(world);
                if (addedAny && switched)
                {
                    SaveLocked();
                }
            }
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
            _dirty = true;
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

            _dirty = true;
            return clamped;
        }
    }

    public static void PersistActiveWorld()
    {
        lock (Sync)
        {
            if (_dirty && _activeWorldId != Guid.Empty)
            {
                SaveLocked();
            }
        }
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
                _dirty = true;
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

    private static string DataPathFor(Guid worldId)
    {
        string dataDir = Path.Combine(_modFolder, "data");
        return Path.Combine(dataDir, $"world_{worldId:N}.json");
    }

    private static WorldRootAffinitySaveFile LoadWorldLocked(Guid worldId, int worldSeed)
    {
        if (worldId == Guid.Empty || string.IsNullOrEmpty(_modFolder))
        {
            return new WorldRootAffinitySaveFile { WorldId = worldId, WorldSeed = worldSeed };
        }

        string path = DataPathFor(worldId);
        if (!File.Exists(path))
        {
            return new WorldRootAffinitySaveFile { WorldId = worldId, WorldSeed = worldSeed };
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
                return loaded;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[custom.root_affinity] Could not read world data '{path}': {ex.Message}");
        }

        return new WorldRootAffinitySaveFile { WorldId = worldId, WorldSeed = worldSeed };
    }

    private static void SaveLocked()
    {
        if (_activeWorldId == Guid.Empty || string.IsNullOrEmpty(_modFolder))
        {
            return;
        }

        try
        {
            string path = DataPathFor(_activeWorldId);
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string tmp = path + ".tmp";
            string json = JsonSerializer.Serialize(_activeData, JsonOptions);
            File.WriteAllText(tmp, json, Encoding.UTF8);
            File.Move(tmp, path, overwrite: true);
            _dirty = false;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[custom.root_affinity] Could not save world data: {ex.Message}");
        }
    }
}
