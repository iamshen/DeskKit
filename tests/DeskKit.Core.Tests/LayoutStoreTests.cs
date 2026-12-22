using System.Text.Json.Nodes;
using DeskKit.Core.Layouts;
using Xunit;

namespace DeskKit.Core.Tests;

public sealed class LayoutStoreTests : IDisposable
{
    private const string Sample = """
        {
          "$schema": "http://json-schema.org/draft-07/schema#",
          "version": 2,
          "theme": {"mode":"system","extension":{"value":true}},
          "displays": [
            {"device_id":"Primary","resolution":{"width":1920,"height":1080,"resolution_extension":1},
             "dpi_scale":1.25,"display_extension":"reserved","fences":[
               {"id":"docs","title":"Documents","rect":{"x":1200,"y":780,"width":400,"height":320,"rect_extension":[1,2]},
                "opacity":0.85,"is_pinned":true,"view_mode":"list","fence_extension":"unmanaged",
                "tabs":[{"tab_id":"folder","name":"Docs","target_path":"desktop://documents","is_mapped_folder":false,"tab_extension":1}]}
             ]},
            {"device_id":"Primary","resolution":{"width":2560,"height":1440},"fences":[
               {"id":"docs","title":"Wide","rect":{"x":100,"y":120,"width":320,"height":450}}
             ]},
            {"device_id":"Secondary","resolution":{"width":1920,"height":1080},"fences":[
               {"id":"secondary","rect":{"x":1600,"y":1000,"width":540,"height":440}},
               {"id":"docs","rect":{"x":0,"y":0,"width":100,"height":100}}
             ]}
          ]
        }
        """;

    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("deskkit-layout-");
    private string LayoutPath => Path.Combine(root.FullName, "layout.json");

    [Fact]
    public void ManualOwnersFollowTabsAcrossMergeRestartAndDissolve()
    {
        var store = LayoutStore.Load(root.FullName);
        LayoutDisplay display = new("Primary", 1920, 1080, 1, new(0, 0, 1920, 1040));
        LayoutRect bounds = new(32, 40, 320, 450);
        var desktop = store.AddInitialDesktopFence(display, bounds, "桌面");
        var extra = store.AddEmptyFence(display, bounds, "新建格子");
        var other = store.AddEmptyFence(display, bounds, "新建格子");
        Assert.Null(LayoutStore.DefaultDesktopTab([extra, other]));
        Assert.Equal(desktop.ActiveTab!.Id, LayoutStore.DefaultDesktopTab([other, extra, desktop]));
        string path = Path.Combine(root.FullName, "Example.lnk");
        store.SetItemOwner(path, extra.ActiveTab!.Id);
        store.SetItemOwner(path.ToUpperInvariant(), other.ActiveTab!.Id);
        Assert.True(store.MergeFences(display, other.Id, display, extra.Id));
        store.Save();

        store = LayoutStore.Load(root.FullName);
        var fences = store.Resolve([display]).Select(item => item.Fence).ToArray();
        var owners = store.ReadItemOwners(fences);
        Assert.Single(owners);
        Assert.Equal(other.ActiveTab.Id, owners[path]);
        Assert.Empty(store.ReadItemOwners([desktop]));
        Assert.True(store.RemoveFence(extra.Id));
        store.Save();
        Assert.Empty(LayoutStore.Load(root.FullName).ReadItemOwners(fences));
    }

    [Fact]
    public void ReturningAnIconReleasesOnlyItsOwnPath()
    {
        var store = LayoutStore.Load(root.FullName);
        LayoutDisplay display = new("Primary", 1920, 1080, 1, new(0, 0, 1920, 1040));
        var extra = store.AddEmptyFence(display, new(0, 0, 300, 400), "新建格子");
        string first = Path.Combine(root.FullName, "user", "same.lnk");
        string second = Path.Combine(root.FullName, "public", "same.lnk");
        store.SetItemOwner(first, extra.ActiveTab!.Id);
        store.SetItemOwner(second, extra.ActiveTab.Id);
        store.SetItemOwner(first.ToUpperInvariant(), null);
        store.Save();
        var owners = LayoutStore.Load(root.FullName).ReadItemOwners([extra]);
        Assert.Equal(second, Assert.Single(owners).Key);
    }

    [Fact]
    public void AnEmptyProfileDoesNotWriteWhenLoaded()
    {
        var store = LayoutStore.Load(root.FullName);
        Assert.Equal(0, store.SnapshotCount);
        Assert.Empty(store.Resolve([new("Primary", 1920, 1080, 1, new(0, 0, 1920, 1040))]));
        Assert.False(File.Exists(LayoutPath));
    }

    [Fact]
    public void PersistsInitialDesktopIdentityForCurrentView()
    {
        var store = LayoutStore.Load(root.FullName);
        LayoutDisplay display = new("Primary", 1920, 1080, 1, new(0, 0, 1920, 1040));
        var bounds = FencePlacementPolicy.Find(display.WorkArea, []);
        var first = store.AddInitialDesktopFence(display, bounds, "桌面");
        Assert.Equal("desktop", first.Id);
        Assert.True(store.SetViewOption(first.Id, FenceViewOption.List));
        store.Save();
        var saved = Assert.Single(LayoutStore.Load(root.FullName).Resolve([display])).Fence;
        Assert.Equal(first.Id, saved.Id);
        Assert.Equal("list", saved.ViewMode);
        Assert.Equal(bounds, saved.Bounds);
    }

    [Fact]
    public void CreatesAnOrdinaryFenceInAnEmptyLayout()
    {
        var store = LayoutStore.Load(root.FullName);
        LayoutDisplay display = new("Primary", 1920, 1080, 1, new(0, 0, 1920, 1040));
        FencePlacement fence = store.AddFence(display, new(32, 40, 320, 450), "New fence");
        store.Save();

        var saved = Assert.Single(LayoutStore.Load(root.FullName).Resolve([display])).Fence;
        Assert.Equal(fence.Id, saved.Id);
        var tab = Assert.Single(saved.Tabs);
        Assert.False(tab.IsMappedFolder);
        Assert.Equal($"desktop://{fence.Id}", tab.TargetPath);
    }

    [Fact]
    public void RemovesOnlyTheMappingFromEveryResolution()
    {
        var store = LoadSample();
        LayoutDisplay fullHd = new("Primary", 1920, 1080, 1, new(0, 0, 1920, 1040));
        LayoutDisplay wide = fullHd with { Width = 2560, Height = 1440, WorkArea = new(0, 0, 2560, 1400) };
        var source = root.CreateSubdirectory("mapping");
        var original = Path.Combine(source.FullName, "original.txt");
        File.WriteAllText(original, "original");
        var fence = store.AddFence(fullHd, new(32, 40, 320, 450), "Map", source.FullName);
        store.Save();

        var loaded = LayoutStore.Load(root.FullName);
        var wideFence = loaded.Resolve([wide]).Single(result => result.Fence.Id == fence.Id).Fence;
        Assert.Equal(source.FullName, Assert.Single(wideFence.Tabs).TargetPath);
        Assert.False(loaded.RemoveMappedFence("docs"));
        Assert.True(loaded.RemoveMappedFence(fence.Id));
        Assert.False(loaded.RemoveMappedFence(fence.Id));
        loaded.Save();

        var saved = LayoutStore.Load(root.FullName);
        Assert.DoesNotContain(saved.Resolve([fullHd]), result => result.Fence.Id == fence.Id);
        Assert.DoesNotContain(saved.Resolve([wide]), result => result.Fence.Id == fence.Id);
        Assert.Contains(saved.Resolve([wide]), result => result.Fence.Id == "docs");
        Assert.Equal("original", File.ReadAllText(original));
    }

    [Fact]
    public void ResolvesExactThenNearestAndKeepsDisconnectedSnapshotIntact()
    {
        var store = LoadSample();
        LayoutDisplay primary = new("primary", 2560, 1440, 1.25, new(0, 20, 2048, 1090), true);
        LayoutDisplay secondary = new("Secondary", 1920, 1080, 1, new(0, 0, 1920, 1040));
        var exact = store.Resolve([primary, secondary]);
        Assert.Equal("Wide", exact[0].Fence.Title);
        Assert.Equal(new LayoutRect(100, 120, 320, 450), exact[0].Fence.Bounds);
        Assert.Equal(new LayoutRect(1380, 600, 540, 440), exact.Single(item => item.Fence.Id == "secondary").Fence.Bounds);

        LayoutDisplay small = primary with { Width = 1600, Height = 900, WorkArea = new(20, 30, 1260, 680) };
        var fallback = store.Resolve([small]);
        Assert.Equal(["docs", "secondary"], fallback.Select(item => item.Fence.Id));
        Assert.All(fallback, item => Assert.Equal(small, item.Display));
        Assert.Equal(new LayoutRect(880, 390, 400, 320), fallback[0].Fence.Bounds);
        Assert.Equal(new LayoutRect(740, 270, 540, 440), fallback[1].Fence.Bounds);
        Assert.True(fallback[0].Fence.IsPinned);
        Assert.Equal("list", fallback[0].Fence.ViewMode);
        Assert.Equal("desktop://documents", Assert.Single(fallback[0].Fence.Tabs).TargetPath);

        var reconnected = store.Resolve([primary, secondary]);
        Assert.Equal(secondary, reconnected.Single(item => item.Fence.Id == "secondary").Display);
        Assert.Equal(Sample, File.ReadAllText(LayoutPath));
    }

    [Fact]
    public void ClampsOversizedFencesToTheLogicalWorkArea()
    {
        var store = LoadSample();
        LayoutRect area = new(10, 15, 200, 100);
        LayoutDisplay display = new("Primary", 1920, 1080, 1.5, area);
        Assert.All(store.Resolve([display]), item => Assert.Equal(area, item.Fence.Bounds));
    }

    [Fact]
    public void CanSaveNewResolutionWithoutChangingOriginalOrUnknownFields()
    {
        var store = LoadSample();
        LayoutDisplay display = new("Primary", 1600, 900, 1.25, new(20, 30, 1260, 680), true);
        Assert.True(store.SetFenceBounds(display, "docs", new(-10, 630.5, 300.25, 120)));
        store.Save();

        var loaded = LayoutStore.Load(root.FullName);
        Assert.Equal(4, loaded.SnapshotCount);
        Assert.Equal(new LayoutRect(20, 590, 300.25, 120), loaded.Resolve([display])[0].Fence.Bounds);
        var rootJson = JsonNode.Parse(File.ReadAllText(LayoutPath))!;
        var saved = rootJson["displays"]![3]!;
        Assert.Equal("reserved", saved["display_extension"]!.GetValue<string>());
        Assert.Equal(1, saved["resolution"]!["resolution_extension"]!.GetValue<int>());
        Assert.Equal(2, saved["fences"]![0]!["rect"]!["rect_extension"]!.AsArray().Count);
        Assert.Equal(1, saved["fences"]![0]!["tabs"]![0]!["tab_extension"]!.GetValue<int>());
        Assert.Equal("unmanaged", saved["fences"]![0]!["fence_extension"]!.GetValue<string>());
        Assert.True(rootJson["theme"]!["extension"]!["value"]!.GetValue<bool>());
        Assert.Equal(1200, rootJson["displays"]![0]!["fences"]![0]!["rect"]!["x"]!.GetValue<int>());
        Assert.Single(root.EnumerateFiles());
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{\"version\":3,\"displays\":[]}")]
    [InlineData("{\"version\":2,\"displays\":[{}]}")]
    public void InvalidLayoutIsReportedAndPreserved(string badJson)
    {
        File.WriteAllText(LayoutPath, badJson);
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => LayoutStore.Load(root.FullName));
        Assert.Contains(LayoutPath, error.Message);
        Assert.Equal(badJson, File.ReadAllText(LayoutPath));
    }

    [Fact]
    public void RefusesToReplaceAnExternallyChangedFile()
    {
        var store = LoadSample();
        Assert.True(store.SetFenceBounds("Primary", 1920, 1080, "docs", new(100, 100, 200, 200)));
        File.WriteAllText(LayoutPath, "{ external change");

        Assert.Throws<IOException>(() => store.Save());
        Assert.Equal("{ external change", File.ReadAllText(LayoutPath));
        Assert.Single(root.EnumerateFiles());
    }

    [Fact]
    public async Task SimultaneousSavesKeepExactlyOneRevision()
    {
        var first = LoadSample();
        var second = LayoutStore.Load(root.FullName);
        Assert.True(first.SetFenceBounds("Primary", 1920, 1080, "docs", new(100, 100, 200, 200)));
        Assert.True(second.SetFenceBounds("Primary", 1920, 1080, "docs", new(200, 100, 200, 200)));

        bool[] saved = await Task.WhenAll(Task.Run(() => TrySave(first)), Task.Run(() => TrySave(second)));
        Assert.Single(saved, success => success);
        var current = LayoutStore.Load(root.FullName);
        var primary = new LayoutDisplay("Primary", 1920, 1080, 1, new(0, 0, 1920, 1040));
        Assert.Equal(saved[0] ? 100 : 200, current.Resolve([primary])[0].Fence.Bounds.X);
        Assert.Single(root.EnumerateFiles());
    }

    private LayoutStore LoadSample()
    {
        File.WriteAllText(LayoutPath, Sample);
        return LayoutStore.Load(root.FullName);
    }

    private static bool TrySave(LayoutStore store)
    {
        try
        {
            store.Save();
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }

    public void Dispose() => root.Delete(recursive: true);
}
