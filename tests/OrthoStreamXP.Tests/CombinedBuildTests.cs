using OrthoGlobalXP.Geo;
using OrthoGlobalXP.Scenery;
using OrthoStreamXP.Gui;
using OrthoStreamXP.Setup;

namespace OrthoStreamXP.Tests;

/// <summary>A build of the Build tab with photo tiles and world objects both chosen, sceneryobjects-build.exe played by a script.</summary>
[Collection(nameof(HeadlessDesktop))]
public sealed class CombinedBuildTests(HeadlessSession fixture) : IDisposable
{
    private readonly TempTree _tree = new();

    public void Dispose() => _tree.Dispose();

    [Fact]
    public async Task Both_are_built_one_after_the_other_and_a_failed_photo_tile_does_not_keep_the_objects_from_being_made()
    {
        Assert.SkipWhen(SystemCheck.IsXPlaneRunning() == true, "X-Plane is running: world objects are not built meanwhile.");
        BuildSceneryViewModel model = await Build("""
            @echo off
            echo Building	+50+014	x
            echo Built	+50+014	made
            """, """
            printf '%s\n' 'Building	+50+014	x' 'Built	+50+014	made'
            """);

        Assert.Contains("Tiles for streaming done", model.Status, StringComparison.Ordinal);
        Assert.Contains("1 failed", model.Status, StringComparison.Ordinal);
        Assert.Contains("World objects done", model.Status, StringComparison.Ordinal);
        Assert.Contains("1 built or up to date, 0 failed", model.Status, StringComparison.Ordinal);
        Assert.Equal((3, 3), (model.ProgressValue, model.ProgressMaximum));
        List<string> log = [.. model.BuildLog];
        Assert.True(log.FindIndex(l => l.Contains("tile for streaming failed", StringComparison.Ordinal)) < log.FindIndex(l => l.Contains("world objects made", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Objects_that_cannot_be_built_leave_the_photo_tiles_done_and_say_why()
    {
        Assert.SkipWhen(SystemCheck.IsXPlaneRunning() == true, "X-Plane is running: world objects are not built meanwhile.");
        BuildSceneryViewModel model = await Build(windows: null, unix: null);

        Assert.Contains(model.BuildLog, l => l.Contains("Tiles for streaming done", StringComparison.Ordinal));
        Assert.Contains("The build stopped", model.Status, StringComparison.Ordinal);
        Assert.False(model.IsBuilding);
    }

    /// <summary>The real program reads the water and the real engine corrects the tile, a small one; the objects are played.</summary>
    [Fact]
    public async Task Photo_tiles_made_with_world_objects_get_the_maps_water_and_keep_it_when_made_alone()
    {
        Assert.SkipWhen(SystemCheck.IsXPlaneRunning() == true, "X-Plane is running: world objects are not built meanwhile.");
        WaterFixture.WriteMap(_tree, "downloads");
        string real = Path.Join(AppContext.BaseDirectory, SceneryObjectsWorker.FileName), package = Path.Join(_tree.PathOf("packages"), "OrthoGlobal_Europe_XP");

        string script = WriteWorker($"""
            @echo off
            echo %*>>"%~dp0asked.txt"
            if "%~1"=="--water" goto water
            echo Built	+50+014	made
            exit /b 0
            :water
            "{real}" %*
            """, $"""
            printf '%s\n' "$*" >> asked.txt
            if [ "$1" = "--water" ]; then exec "{real}" "$@"; fi
            printf '%s\n' 'Built	+50+014	made'
            """);
        BuildSceneryViewModel model = await Run(script, WaterFixture.WriteTile, objects: true);

        Assert.Contains(model.BuildLog, l => l.Contains("+50+014 water of the map: 1 shores", StringComparison.Ordinal));
        Assert.Contains(model.BuildLog, l => l.Contains("tile for streaming built", StringComparison.Ordinal) && l.Contains("water by the map", StringComparison.Ordinal));
        Assert.Contains("1 built, 0 up to date, 0 failed, 0 without X-Plane scenery.", model.Status, StringComparison.Ordinal);
        Assert.Equal((3, 3), (model.ProgressValue, model.ProgressMaximum));
        Assert.True(File.Exists(Path.Join(_tree.PathOf("packages"), "OrthoGlobal_Overlays_XP", "shores", "shore.bch")));
        string[] asked = File.ReadAllLines(_tree.PathOf("asked.txt"));
        Assert.Equal(2, asked.Length);
        Assert.StartsWith("--water ", asked[0], StringComparison.Ordinal);
        Assert.Contains($"--mesh {package}=+50+014 +50+014", asked[1].Replace("\"", "", StringComparison.Ordinal), StringComparison.Ordinal);

        model = await Run(script, (_, _) => { }, objects: false);
        Assert.Contains("0 built, 1 up to date", model.Status, StringComparison.Ordinal);
        Assert.Equal((1, 1), (model.ProgressValue, model.ProgressMaximum));
        Assert.Equal(2, File.ReadAllLines(_tree.PathOf("asked.txt")).Length);
    }

    [Fact]
    public async Task Photo_tiles_made_alone_keep_X_Planes_water_without_a_word_of_the_map()
    {
        BuildSceneryViewModel model = await Run(_tree.PathOf("missing.cmd"), WaterFixture.WriteTile, objects: false);

        Assert.Contains("1 built, 0 up to date, 0 failed, 0 without X-Plane scenery.", model.Status, StringComparison.Ordinal);
        Assert.DoesNotContain(model.BuildLog, l => l.Contains("OpenStreetMap", StringComparison.Ordinal) || l.Contains("water by the map", StringComparison.Ordinal) || l.Contains("own water", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(null, null, "is missing beside OrthoStreamXP")]
    [InlineData("""
        @echo off
        echo Failed	+50+014	the map's coastline has a gap in this tile
        """, "printf '%s\\n' 'Failed\t+50+014\tthe map coastline has a gap'", "coastline has a gap")]
    [InlineData("""
        @echo off
        echo No such host is known. 1>&2
        exit /b 1
        """, "echo 'No such host is known.' >&2; exit 1", "No such host is known")]
    public async Task Without_the_maps_water_the_photo_tile_is_built_with_X_Planes(string? windows, string? unix, string reason)
    {
        Assert.SkipWhen(SystemCheck.IsXPlaneRunning() == true, "X-Plane is running: world objects are not built meanwhile.");
        string program = WriteWorker(windows, unix);

        BuildSceneryViewModel model = await Run(program, WaterFixture.WriteTile, objects: true);

        Assert.Contains(model.BuildLog, l => l.Contains(reason, StringComparison.Ordinal));
        Assert.Contains(model.BuildLog, l => l.Contains("+50+014 keeps X-Plane's own water", StringComparison.Ordinal));
        Assert.Contains(model.BuildLog, l => l.Contains("1 built", StringComparison.Ordinal) && l.Contains("1 with X-Plane's own water", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Only_tiles_picked_to_be_updated_are_built_from_a_newer_map()
    {
        Assert.SkipWhen(SystemCheck.IsXPlaneRunning() == true, "X-Plane is running: world objects are not built meanwhile.");
        TileCoordinate tile = new(50, 14);
        PlayedGeofabrik.WriteBuilt(_tree, "X-Plane 12", (tile, 100));
        string script = WriteWorker("""
            @echo off
            echo %*>>"%~dp0asked.txt"
            echo Built	+50+014	made
            """, """
            printf '%s\n' "$*" >> asked.txt
            printf '%s\n' 'Built	+50+014	made'
            """);

        await Run(script, WaterFixture.WriteTile, objects: true);
        BuildSceneryViewModel model = await Run(script, (_, _) => { }, objects: true, update: true);

        string[] asked = File.ReadAllLines(_tree.PathOf("asked.txt"));
        Assert.Equal([false, false, true, true], asked.Select(a => a.Contains("--newer-map", StringComparison.Ordinal)));
        Assert.False(model.Objects!.GetsNewerMap([tile]));
        Assert.Empty(model.Objects.OutdatedTiles);
    }

    /// <summary>Builds +50+014, whose X-Plane DSF is damaged, photo tile and world objects.</summary>
    private Task<BuildSceneryViewModel> Build(string? windows, string? unix)
    {
        string program = WriteWorker(windows, unix);
        return Run(program, (tree, xplane) =>
        {
            string dsf = Path.Join(GlobalScenery.EarthNavDataOf(xplane), "+50+010", "+50+014.dsf");
            tree.WriteBytes(Path.GetRelativePath(tree.Root, dsf), "not a DSF"u8.ToArray());
        }, objects: true);
    }

    /// <summary>Builds +50+014 on a thread with a dispatcher as the window's has.</summary>
    /// <param name="writeTile">Puts the tile into the X-Plane folder.</param>
    private async Task<BuildSceneryViewModel> Run(string program, Action<TempTree, string> writeTile, bool objects, bool update = false)
    {
        string xplane = _tree.PathOf("X-Plane 12");
        Directory.CreateDirectory(Path.Join(xplane, "Custom Scenery"));
        writeTile(_tree, xplane);

        BuildSceneryViewModel? model = null;
        await fixture.Dispatch(async () =>
        {
            model = new BuildSceneryViewModel(new MountController(), () => xplane, () => _tree.PathOf("packages"), _ => { },
                new SceneryBuildPreferencesStore(_tree.PathOf("scenery-build.json")), new TestFolderPicker(),
                new WorldObjectsTools(new SceneryObjectsPreferencesStore(_tree.PathOf("scenery-objects.json")), _tree.PathOf("downloads"), new SceneryObjectsWorker(program)) { Http = new PlayedGeofabrik() })
            {
                BuildObjects = objects,
            };
            model.Map.SetAvailable([new TileCoordinate(50, 14)]);
            model.Map.Select([new TileCoordinate(50, 14)], true);
            if (update)
            {
                await model.Objects!.CheckMapAsync();
                model.PickOutdated.Execute(null);
            }
            await Assert.IsType<AsyncRelayCommand>(model.Build).ExecuteAsync();
        });
        return model!;
    }

    private string WriteWorker(string? windows, string? unix)
    {
        if (OperatingSystem.IsWindows())
            return windows is null ? _tree.PathOf("worker.cmd") : _tree.WriteText("worker.cmd", windows);
        if (unix is null) return _tree.PathOf("worker");
        string path = _tree.WriteText("worker", "#!/bin/sh\n" + unix + "\n");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path;
    }
}
