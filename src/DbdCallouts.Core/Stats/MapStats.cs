using System.Text.Json;

namespace DbdCallouts.Core.Stats;

/// <summary>How many times each map came up, counted on this PC only. Kept across updates, next to the settings.</summary>
public sealed class MapStats
{
    /// <summary>A detection this soon after the previous one, in the same match, replaces it (Alt+D after a wrong read).</summary>
    public static readonly TimeSpan SameMatchWindow = TimeSpan.FromMinutes(4);

    public DateTime Since { get; set; } = DateTime.Now;
    public Dictionary<string, MapCount> Maps { get; set; } = new();

    // The match the last detection was counted for, until it ends. Not saved: a restart starts a new match.
    private string? _matchMapId;
    private DateTime _matchCountedAt;
    private DateTime? _matchMapLastBefore; // its LastPlayed before this match, put back if the read was wrong
    private bool _redetecting;

    [System.Text.Json.Serialization.JsonIgnore]
    public int MatchesPlayed => Maps.Values.Sum(m => m.Played);
    [System.Text.Json.Serialization.JsonIgnore]
    public int MapsSeen => Maps.Values.Count(m => m.Played > 0);
    [System.Text.Json.Serialization.JsonIgnore]
    public int Searches => Maps.Values.Sum(m => m.Searched);

    /// <summary>Maps played at least once, most played first, the most recent first on a tie.</summary>
    public IReadOnlyList<(string Id, MapCount Count)> TopPlayed(int count) =>
        Maps.Where(m => m.Value.Played > 0)
            .OrderByDescending(m => m.Value.Played)
            .ThenByDescending(m => m.Value.LastPlayed)
            .Take(count)
            .Select(m => (m.Key, m.Value))
            .ToList();

    /// <summary>The map read on screen at the start of a match. Returns false if nothing changed.</summary>
    public bool RecordDetected(string mapId, DateTime now)
    {
        // Same match: soon after the last read, or any time after "detect again" before the match ended.
        var redetecting = _redetecting;
        _redetecting = false;
        if (_matchMapId is { } previous && (redetecting || now - _matchCountedAt < SameMatchWindow))
        {
            if (previous == mapId) return false;
            // Detected again in the same match: the new read replaces the first one.
            if (Maps.TryGetValue(previous, out var wrong) && wrong.Played > 0)
            {
                wrong.Played--;
                wrong.LastPlayed = _matchMapLastBefore;
            }
        }
        var entry = Entry(mapId);
        _matchMapLastBefore = entry.LastPlayed;
        entry.Played++;
        entry.LastPlayed = now;
        _matchMapId = mapId;
        _matchCountedAt = now;
        return true;
    }

    /// <summary>The match is over (or the game closed): the next detection is a new match.</summary>
    public void EndMatch()
    {
        _matchMapId = null;
        _redetecting = false;
    }

    /// <summary>The player asked to read the map again: the next read replaces this match's map.</summary>
    public void ExpectRedetection() => _redetecting = true;

    public void RecordSearched(string mapId) => Entry(mapId).Searched++;

    public void Reset(DateTime now)
    {
        Maps.Clear();
        Since = now;
        EndMatch();
    }

    private MapCount Entry(string mapId)
    {
        if (!Maps.TryGetValue(mapId, out var entry)) Maps[mapId] = entry = new MapCount();
        return entry;
    }
}

public sealed class MapCount
{
    public int Played { get; set; }
    public int Searched { get; set; }
    public DateTime? LastPlayed { get; set; }
}

public sealed class MapStatsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public const string FileName = "stats.json";

    public string Path { get; }

    public MapStatsStore(string path) => Path = path;

    public MapStats Load()
    {
        try
        {
            if (File.Exists(Path))
                return JsonSerializer.Deserialize<MapStats>(File.ReadAllText(Path), Options) ?? new MapStats();
        }
        catch (Exception ex)
        {
            try { File.Copy(Path, Path + ".bad", overwrite: true); } catch { }
            Log.Warn($"stats.json illisible, statistiques remises à zéro : {ex.Message}");
        }
        return new MapStats();
    }

    public void Save(MapStats stats)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        var temp = Path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(stats, Options));
        File.Move(temp, Path, overwrite: true);
    }
}
