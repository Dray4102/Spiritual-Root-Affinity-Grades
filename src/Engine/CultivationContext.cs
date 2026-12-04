using Xgame.Domain.Content;
using Xgame.Domain.World;

namespace Custom.RootAffinity.Engine;

internal static class CultivationContext
{
    [ThreadStatic]
    private static int _refineFactorsDepth;

    [ThreadStatic]
    private static int _settleMonthDepth;

    [ThreadStatic]
    private static int _worldSeed;

    [ThreadStatic]
    private static string? _playerPersonId;

    [ThreadStatic]
    private static Stack<PracticeScope>? _practiceScopes;

    [ThreadStatic]
    private static Stack<string>? _yieldTracks;

    [ThreadStatic]
    private static Stack<BookPracticeScope>? _bookScopes;

    [ThreadStatic]
    private static Dictionary<string, string>? _npcMonthTracks;

    [ThreadStatic]
    private static WorldCharacter? _lastRankCeilingPerson;

    [ThreadStatic]
    private static List<(string PersonId, string RootId, int Delta)>? _pendingPracticeGains;
    
    public static bool InRefineFactors => _refineFactorsDepth > 0;

    public static bool InSettleMonth => _settleMonthDepth > 0;

    public static int CurrentWorldSeed => _worldSeed;

    public static string? CurrentPlayerPersonId => _playerPersonId;

    public static void EnterRefineFactors(WorldSnapshot world)
    {
        _worldSeed = world.WorldSeed;
        _playerPersonId = world.PlayerPersonId;
        _refineFactorsDepth++;
    }

    public static void ExitRefineFactors()
    {
        if (_refineFactorsDepth > 0)
        {
            _refineFactorsDepth--;
        }
    }

    public static void PushYieldTrack(string track)
    {
        _yieldTracks ??= new Stack<string>();
        _yieldTracks.Push(track ?? "qi");
    }

    public static void PopYieldTrack()
    {
        if (_yieldTracks is { Count: > 0 })
        {
            _yieldTracks.Pop();
        }
    }

    public static string? CurrentYieldTrack =>
        _yieldTracks is { Count: > 0 } ? _yieldTracks.Peek() : null;

    public static void EnterSettleMonth(WorldSnapshot world)
    {
        _worldSeed = world.WorldSeed;
        _playerPersonId = world.PlayerPersonId;
        _settleMonthDepth++;
        if (_settleMonthDepth == 1)
        {
            _npcMonthTracks ??= new Dictionary<string, string>(StringComparer.Ordinal);
            _npcMonthTracks.Clear();
            _lastRankCeilingPerson = null;
        }
    }

    public static void ExitSettleMonth()
    {
        if (_settleMonthDepth > 0)
        {
            _settleMonthDepth--;
        }

        if (_settleMonthDepth == 0)
        {
            _npcMonthTracks?.Clear();
            _lastRankCeilingPerson = null;
        }
    }

    public static void RecordNpcMonthTrack(string personId, string? track)
    {
        if (_settleMonthDepth <= 0 || string.IsNullOrEmpty(track))
        {
            return;
        }

        _npcMonthTracks ??= new Dictionary<string, string>(StringComparer.Ordinal);
        _npcMonthTracks[personId] = track;
    }

    public static string GetNpcMonthTrack(string personId)
    {
        if (_npcMonthTracks != null && _npcMonthTracks.TryGetValue(personId, out string? track))
        {
            return track;
        }

        return "qi";
    }

    public static void RecordRankCeilingPerson(WorldCharacter? person)
    {
        if (_settleMonthDepth > 0 && person is not null)
        {
            _lastRankCeilingPerson = person;
        }
    }

    public static WorldCharacter? LastRankCeilingPerson => _settleMonthDepth > 0 ? _lastRankCeilingPerson : null;

    public static void RecordPendingPracticeGain(string personId, string rootId, int delta)
    {
        if (delta == 0 || string.IsNullOrEmpty(personId) || string.IsNullOrEmpty(rootId))
        {
            return;
        }

        _pendingPracticeGains ??= new List<(string PersonId, string RootId, int Delta)>();
        _pendingPracticeGains.Add((personId, rootId, delta));
    }

    public static List<(string PersonId, string RootId, int Delta)>? DrainPendingPracticeGains()
    {
        if (_pendingPracticeGains is null || _pendingPracticeGains.Count == 0)
        {
            return null;
        }

        List<(string PersonId, string RootId, int Delta)> drained = new(_pendingPracticeGains);
        _pendingPracticeGains.Clear();
        return drained;
    }
    
    public static void PushPractice(WorldSnapshot world, WorldCharacter person, string track)
    {
        _worldSeed = world.WorldSeed;
        _playerPersonId = world.PlayerPersonId;
        _practiceScopes ??= new Stack<PracticeScope>();
        _practiceScopes.Push(new PracticeScope(world.WorldSeed, world.PlayerPersonId, person, track));
    }

    public static void PopPractice()
    {
        if (_practiceScopes is { Count: > 0 })
        {
            _practiceScopes.Pop();
        }

        if (_practiceScopes is null || _practiceScopes.Count == 0)
        {
            _pendingPracticeGains?.Clear();
        }
    }

    public static PracticeScope? CurrentPractice =>
        _practiceScopes is { Count: > 0 } ? _practiceScopes.Peek() : null;

    public static void PushBookPractice(WorldSnapshot world, WorldCharacter person, MethodBookCatalogDefinition books)
    {
        _worldSeed = world.WorldSeed;
        _playerPersonId = world.PlayerPersonId;
        _bookScopes ??= new Stack<BookPracticeScope>();
        _bookScopes.Push(new BookPracticeScope(world.WorldSeed, world.PlayerPersonId, person, books));
    }

    public static void PopBookPractice()
    {
        if (_bookScopes is { Count: > 0 })
        {
            _bookScopes.Pop();
        }
    }

    public static BookPracticeScope? CurrentBookPractice =>
        _bookScopes is { Count: > 0 } ? _bookScopes.Peek() : null;

    internal sealed record PracticeScope(int WorldSeed, string PlayerPersonId, WorldCharacter Person, string Track);

    internal sealed record BookPracticeScope(
        int WorldSeed,
        string PlayerPersonId,
        WorldCharacter Person,
        MethodBookCatalogDefinition Books);
}
