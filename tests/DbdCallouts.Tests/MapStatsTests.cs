using DbdCallouts.Core.Stats;

namespace DbdCallouts.Tests;

public class MapStatsTests
{
    private static readonly DateTime Start = new(2026, 12, 5, 20, 0, 0);

    [Fact]
    public void Each_match_counts_once()
    {
        var stats = new MapStats();
        stats.RecordDetected("coal-tower", Start);
        stats.EndMatch();
        stats.RecordDetected("coal-tower", Start.AddMinutes(12));
        stats.EndMatch();
        stats.RecordDetected("midwich", Start.AddMinutes(25));

        Assert.Equal(3, stats.MatchesPlayed);
        Assert.Equal(2, stats.MapsSeen);
        Assert.Equal("coal-tower", stats.TopPlayed(5)[0].Id);
    }

    [Fact]
    public void Same_map_read_twice_in_a_match_counts_once()
    {
        var stats = new MapStats();
        Assert.True(stats.RecordDetected("coal-tower", Start));
        Assert.False(stats.RecordDetected("coal-tower", Start.AddSeconds(30)));
        Assert.Equal(1, stats.MatchesPlayed);
    }

    [Fact]
    public void Detecting_again_replaces_the_wrong_map()
    {
        var stats = new MapStats();
        stats.RecordDetected("coal-tower", Start);
        stats.RecordDetected("midwich", Start.AddSeconds(20));

        Assert.Equal(1, stats.MatchesPlayed);
        Assert.Equal(0, stats.Maps["coal-tower"].Played);
        Assert.Equal(1, stats.Maps["midwich"].Played);
        Assert.Single(stats.TopPlayed(5));
    }

    [Fact]
    public void Detect_again_late_in_the_match_still_replaces()
    {
        var stats = new MapStats();
        stats.RecordDetected("coal-tower", Start.AddDays(-3));
        stats.EndMatch();
        stats.RecordDetected("coal-tower", Start);
        stats.ExpectRedetection();
        stats.RecordDetected("midwich", Start.AddMinutes(9));

        Assert.Equal(2, stats.MatchesPlayed);
        Assert.Equal(1, stats.Maps["coal-tower"].Played);
        Assert.Equal(Start.AddDays(-3), stats.Maps["coal-tower"].LastPlayed);
    }

    [Fact]
    public void A_match_whose_end_was_missed_still_counts_later()
    {
        var stats = new MapStats();
        stats.RecordDetected("coal-tower", Start);
        stats.RecordDetected("midwich", Start + MapStats.SameMatchWindow + TimeSpan.FromMinutes(1));
        Assert.Equal(2, stats.MatchesPlayed);
    }

    [Fact]
    public void Searches_are_counted_apart()
    {
        var stats = new MapStats();
        stats.RecordSearched("coal-tower");
        stats.RecordSearched("coal-tower");
        Assert.Equal(2, stats.Searches);
        Assert.Equal(0, stats.MatchesPlayed);
        Assert.Empty(stats.TopPlayed(5));
    }

    [Fact]
    public void Saved_stats_load_back()
    {
        var path = Path.Combine(Path.GetTempPath(), $"dbdmap-stats-{Guid.NewGuid():N}.json");
        try
        {
            var stats = new MapStats { Since = Start };
            stats.RecordDetected("coal-tower", Start);
            stats.RecordSearched("midwich");
            new MapStatsStore(path).Save(stats);

            var loaded = new MapStatsStore(path).Load();
            Assert.Equal(Start, loaded.Since);
            Assert.Equal(1, loaded.Maps["coal-tower"].Played);
            Assert.Equal(Start, loaded.Maps["coal-tower"].LastPlayed);
            Assert.Equal(1, loaded.Searches);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Unreadable_file_starts_from_zero()
    {
        var path = Path.Combine(Path.GetTempPath(), $"dbdmap-stats-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, "{ not json");
            Assert.Equal(0, new MapStatsStore(path).Load().MatchesPlayed);
        }
        finally
        {
            File.Delete(path);
            File.Delete(path + ".bad");
        }
    }
}
