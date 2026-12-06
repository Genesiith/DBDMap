using DbdCallouts.Core.Updates;

namespace DbdCallouts.Tests;

public class UpdateManifestTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"dbdmap-update-{Guid.NewGuid():N}");

    public UpdateManifestTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private string Write(string relative, string content)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    private UpdateManifest Release()
    {
        Write("release/maps/maps.json", "{ \"realms\": [] }");
        Write("release/maps/packs/Hens333/Coal Tower.png", "image A");
        Write("release/maps/packs/Hens333/Midwich.png", "image B");
        var exe = Write("release/DBDMap.exe", "exe");
        var zip = Write("release/DBDMap-maps.zip", "zip");
        return UpdateManifest.Build("1.3.0", exe, zip, Path.Combine(_root, "release/maps"));
    }

    [Fact]
    public void Lists_every_maps_file_with_forward_slashes()
    {
        var manifest = Release();
        Assert.Equal(new[] { "maps.json", "packs/Hens333/Coal Tower.png", "packs/Hens333/Midwich.png" },
                     manifest.MapsFiles.Select(f => f.Path));
        Assert.Equal("DBDMap.exe", manifest.Exe.Name);
        Assert.Equal(3, manifest.Exe.Size);
    }

    [Fact]
    public void Round_trips_through_json()
    {
        var manifest = UpdateManifest.Parse(Release().ToJson());
        Assert.Equal("1.3.0", manifest.Version);
        Assert.Equal(3, manifest.MapsFiles.Count);
        Assert.Equal(64, manifest.Maps.Sha256.Length);
    }

    [Fact]
    public void Same_maps_need_nothing()
    {
        var manifest = Release();
        Assert.Empty(manifest.MissingMapsFiles(Path.Combine(_root, "release/maps")));
    }

    [Fact]
    public void Changed_or_missing_files_are_needed_and_own_packs_are_ignored()
    {
        var manifest = Release();
        Write("local/maps/maps.json", "{ \"realms\": [] }");
        Write("local/maps/packs/Hens333/Coal Tower.png", "image a"); // same size, other content
        Write("local/maps/packs/MyPack/Extra.png", "mine");
        var missing = manifest.MissingMapsFiles(Path.Combine(_root, "local/maps")).Select(f => f.Path);
        Assert.Equal(new[] { "packs/Hens333/Coal Tower.png", "packs/Hens333/Midwich.png" }, missing);
    }

    [Fact]
    public void Files_are_checked_by_size_and_hash()
    {
        var manifest = Release();
        var exe = Path.Combine(_root, "release/DBDMap.exe");
        Assert.True(manifest.Exe.Matches(exe));
        File.WriteAllText(exe, "EXE");
        Assert.False(manifest.Exe.Matches(exe));
        Assert.False(manifest.Exe.Matches(Path.Combine(_root, "nothing.exe")));
    }
}
