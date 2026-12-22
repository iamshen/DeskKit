using System.Text.Json;
using DeskKit.Cli;
using Xunit;

public class BetaPackageTests
{
    [Theory]
    [InlineData("v1.0.22")]
    [InlineData("v1.0.22-beta.01")]
    [InlineData("v1.0.22-beta.0")]
    [InlineData("v1.0.22-beta.100")]
    [InlineData("v1.0.655-beta.1")]
    [InlineData("v1.0.1-rc.1")]
    public void RejectInvalidTag(string tag) => Assert.Null(BetaPackage.Parse(tag));

    [Fact]
    public void SelectHighestPublicBetaForMatchingPackage()
    {
        const string name = "DeskKit-win-x64.msi";
        string Release(int n, bool draft = false, bool prerelease = true, string repo = "iamshen/DeskKit")
        {
            string tag = $"v1.0.22-beta.{n}";
            return $$"""
                {"draft":{{(draft ? "true" : "false")}},"prerelease":{{(prerelease ? "true" : "false")}},
                 "tag_name":"{{tag}}","assets":[{"name":"{{name}}","size":1,"digest":"sha256:{{new string('0', 64)}}",
                 "browser_download_url":"https://github.com/{{repo}}/releases/download/{{tag}}/{{name}}"}]}
                """;
        }
        var entries = new[] { Release(11, true), Release(10), Release(9),
            Release(12, prerelease: false), Release(13, repo: "another/DeskKit") };
        using var feed = JsonDocument.Parse("[" + string.Join(",", entries) + "]");
        var releases = feed.RootElement;
        var current = new Version(1, 0, 2201);
        var best = Assert.IsType<BetaPackage>(BetaPackage.Find(releases, current, false));
        Assert.Equal(new Version(1, 0, 2210), best.Version);
        Assert.Null(BetaPackage.Find(releases, best.Version, false));
        Assert.Null(BetaPackage.Find(releases, current, true));
        Assert.Throws<InvalidDataException>(() => best.Verify([1]));
        Assert.Throws<InvalidDataException>(() => best.Verify([]));
    }

    [Fact]
    public void FailedPortableSwapRestoresPreviousFiles()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var stage = root.CreateSubdirectory("new");
            foreach (var file in new[] { "DeskKit.Guard.exe", "deskkit-cli.exe" })
            {
                File.WriteAllText(Path.Combine(root.FullName, file), "old");
                File.WriteAllText(Path.Combine(stage.FullName, file), "new");
            }
            Assert.ThrowsAny<IOException>(() => BetaPackage.ReplacePortable(root.FullName, stage.FullName));
            Assert.All(root.GetFiles(), file => Assert.Equal("old", File.ReadAllText(file.FullName)));
            Assert.Equal(2, root.GetFiles().Length);
        }
        finally { root.Delete(true); }
    }
}
