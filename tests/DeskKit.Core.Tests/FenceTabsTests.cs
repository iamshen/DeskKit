using System.Text.Json.Nodes;
using DeskKit.Core.Desktop;
using DeskKit.Core.Layouts;
using Xunit;

namespace DeskKit.Core.Tests;

public sealed class FenceTabsTests : IDisposable
{
    private const string Sample = """
        {"version":2,"displays":[
          {"device_id":"Display1","resolution":{"width":1440,"height":900},"fences":[
            {"id":"first","title":"First","rect":{"x":80,"y":60,"width":320,"height":250},"appearance_extension":"retain",
             "tabs":[{"tab_id":"main","name":"Docs","target_path":"D:/docs","is_mapped_folder":true,"tab_extension":7}]},
            {"id":"second","title":"Second","rect":{"x":480,"y":60,"width":320,"height":250},"theme_override":"mist",
             "tabs":[{"tab_id":"main","name":"Images","target_path":"D:/images","is_mapped_folder":true}]},
            {"id":"locked","title":"Locked","is_locked":true,"rect":{"x":880,"y":60,"width":320,"height":250}},
            {"id":"legacy","title":"Legacy","rect":{"x":880,"y":400,"width":320,"height":250}}
          ]}
        ]}
        """;

    private static readonly LayoutDisplay Display = new("Display1", 1440, 900, 1, new(0, 0, 1440, 860), true);
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("deskkit-tabs-");
    private string FilePath => Path.Combine(directory.FullName, "layout.json");

    [Fact]
    public void MergeSwitchAndDetachSurviveReload()
    {
        var store = Load();
        Assert.True(store.MergeFences(Display, "first", Display, "second"));
        var target = Fence(store, "second");
        Assert.Equal("Images", target.ActiveTab?.Name);
        Assert.Collection(target.Tabs, first => Assert.Equal("Images", first.Name), second => Assert.Equal("Docs", second.Name));
        string incoming = target.Tabs[1].Id;
        Assert.NotEqual("main", incoming);
        Assert.True(store.SetActiveTab(Display, "second", incoming));
        store.Save();

        store = LayoutStore.Load(directory.FullName);
        Assert.Equal("D:/docs", Fence(store, "second").ActiveTab?.TargetPath);
        Assert.True(store.DetachTab(Display, "second", incoming, Display, new(1390, 800, 330, 270)));
        store.Save();

        store = LayoutStore.Load(directory.FullName);
        Assert.Equal("D:/images", Fence(store, "second").ActiveTab?.TargetPath);
        var detached = Fence(store, "first");
        Assert.Equal(new LayoutRect(1110, 590, 330, 270), detached.Bounds);
        Assert.Equal("First", detached.Title);
        Assert.True(Assert.Single(detached.Tabs).IsMappedFolder);
        Assert.Equal("Docs", detached.ActiveTab?.Name);

        JsonArray rawFences = JsonNode.Parse(File.ReadAllText(FilePath))!["displays"]![0]!["fences"]!.AsArray();
        JsonNode rawFirst = rawFences.Single(node => node!["id"]!.GetValue<string>() == "first")!;
        Assert.Equal("retain", rawFirst["appearance_extension"]!.GetValue<string>());
        Assert.Equal(7, rawFirst["tabs"]![0]!["tab_extension"]!.GetValue<int>());
    }

    [Fact]
    public void DoesNotAlterLockedOrInvalidTabGestures()
    {
        var store = Load();
        Assert.False(store.MergeFences(Display, "first", Display, "first"));
        Assert.False(store.MergeFences(Display, "first", Display, "locked"));
        Assert.False(store.MergeFences(Display, "locked", Display, "second"));
        Assert.False(store.SetActiveTab(Display, "first", "nonexistent"));
        Assert.False(store.SetActiveTab(Display, "first", "main"));
        Assert.False(store.DetachTab(Display, "first", "main", Display, new(80, 80, 320, 250)));
        Assert.Equal(4, store.Resolve([Display]).Count);
        Assert.Equal(Sample, File.ReadAllText(FilePath));
    }

    [Fact]
    public void UnmappingTheActiveTabKeepsTheRestOfTheGroup()
    {
        var store = Load();
        Assert.True(store.MergeFences(Display, "first", Display, "second"));
        string docs = Fence(store, "second").Tabs[1].Id;
        Assert.True(store.SetActiveTab(Display, "second", docs));
        Assert.True(store.RemoveMappedTab("second", docs));
        Assert.Equal("Images", Assert.Single(Fence(store, "second").Tabs).Name);
        Assert.Equal("main", Fence(store, "second").ActiveTab?.Id);
    }

    [Fact]
    public void MaterializesOnlyTheEditedResolutionAndSupportsLegacyFences()
    {
        var store = Load();
        LayoutDisplay resized = Display with { Width = 1280, Height = 720, WorkArea = new(0, 0, 1280, 680) };
        Assert.True(store.MergeFences(resized, "legacy", resized, "second"));
        string tab = store.Resolve([resized]).Single(item => item.Fence.Id == "second").Fence.Tabs[1].Id;
        LayoutDisplay newMonitor = new("Display2", 1920, 1080, 1, new(0, 0, 1920, 1000));
        Assert.True(store.DetachTab(resized, "second", tab, newMonitor, new(300, 200, 320, 250)));
        store.Save();

        store = LayoutStore.Load(directory.FullName);
        Assert.Equal(3, store.SnapshotCount);
        Assert.Equal(4, store.Resolve([Display, newMonitor]).Count(item => item.Display == Display));
        var detached = store.Resolve([resized, newMonitor]).Single(item => item.Display == newMonitor).Fence;
        Assert.Equal("desktop://legacy", detached.ActiveTab?.TargetPath);
    }

    [Fact]
    public void AppendsAndActivatesMappedTabWithoutDroppingLegacyOrExistingLayout()
    {
        var store = Load();
        string path = Path.Combine(directory.FullName, "incoming");
        Assert.False(store.AddMappedTab(Display, "missing", "Incoming", path));
        Assert.Equal(1, store.SnapshotCount);
        Assert.True(store.AddMappedTab(Display, "first", "Incoming", path));
        Assert.True(store.AddMappedTab(Display, "legacy", "Incoming", path));
        store.Save();

        store = LayoutStore.Load(directory.FullName);
        FencePlacement target = Fence(store, "first");
        Assert.Equal(4, store.Resolve([Display]).Count);
        Assert.Equal(new LayoutRect(80, 60, 320, 250), target.Bounds);
        Assert.Collection(target.Tabs,
            first => Assert.Equal("D:/docs", first.TargetPath),
            second => Assert.Equal(path, second.TargetPath));
        Assert.True(target.ActiveTab!.IsMappedFolder);
        Assert.Equal(target.Tabs[1].Id, target.ActiveTab.Id);
        Assert.Equal("desktop://legacy", Fence(store, "legacy").Tabs[0].TargetPath);
        Assert.Equal(path, Fence(store, "legacy").ActiveTab!.TargetPath);

        JsonNode raw = JsonNode.Parse(File.ReadAllText(FilePath))!["displays"]![0]!["fences"]![0]!;
        Assert.Equal("retain", raw["appearance_extension"]!.GetValue<string>());
        Assert.Equal(7, raw["tabs"]![0]!["tab_extension"]!.GetValue<int>());
    }

    [Fact]
    public void AppendsAndSelectsTabsInTheOriginalSnapshotOfAnOfflineFence()
    {
        var store = Load();
        var connected = new LayoutDisplay("Connected", 1920, 1080, 1, new(0, 0, 1920, 1000), true);
        var fallback = store.Resolve([connected]).Single(item => item.Fence.Id == "first");
        Assert.Equal(connected, fallback.Display);
        Assert.Equal(Display.DeviceId, fallback.StoredDisplay.DeviceId);
        Assert.Equal(Display.Width, fallback.StoredDisplay.Width);

        string path = Path.Combine(directory.FullName, "fallback");
        Assert.True(store.AddMappedTab(fallback.StoredDisplay, fallback.Fence.Id, "Incoming", path));
        Assert.True(store.SetActiveTab(fallback.StoredDisplay, fallback.Fence.Id, "main"));
        store.Save();

        store = LayoutStore.Load(directory.FullName);
        Assert.Equal(1, store.SnapshotCount);
        Assert.Equal("main", Fence(store, "first").ActiveTab!.Id);
        Assert.Equal(path, Fence(store, "first").Tabs[1].TargetPath);
    }

    [Fact]
    public void ManualOrderFollowsTheTabAcrossDirectoriesAndClearsWhenRetargeting()
    {
        var store = Load();
        string root = Path.Combine(directory.FullName, "mapped"), child = Path.Combine(root, "child");
        string rootA = Path.Combine(root, "a.txt"), rootB = Path.Combine(root, "b.txt");
        string childA = Path.Combine(child, "a.txt"), childB = Path.Combine(child, "b.txt");
        Assert.True(store.SetViewOption("first", FenceViewOption.Manual));
        Assert.True(store.SetManualFileOrder("first", "main", [root], [rootB, rootA]));
        Assert.True(store.SetManualFileOrder("first", "main", [child], [childB, childA]));
        Assert.True(store.SetManualFileOrder("first", "main", [root], [rootA, rootB]));
        store.Save();

        store = LayoutStore.Load(directory.FullName);
        Assert.Equal(FenceSort.Manual, Fence(store, "first").SortBy);
        Assert.Equal([childB, childA, rootA, rootB], Fence(store, "first").ActiveTab!.ManualOrder);
        Assert.Empty(Fence(store, "second").ActiveTab!.ManualOrder);
        Assert.True(store.RetargetMappedTab("first", "main", root));
        Assert.Empty(Fence(store, "first").ActiveTab!.ManualOrder);
    }

    private LayoutStore Load()
    {
        File.WriteAllText(FilePath, Sample);
        return LayoutStore.Load(directory.FullName);
    }

    private static FencePlacement Fence(LayoutStore store, string id) =>
        store.Resolve([Display]).Single(item => item.Fence.Id == id).Fence;

    public void Dispose() => directory.Delete(recursive: true);
}
