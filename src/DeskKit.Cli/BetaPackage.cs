using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace DeskKit.Cli;

internal sealed record BetaPackage(string Tag, Version Version, string Url, long Size, string Digest)
{
    internal const int Limit = 64 * 1024 * 1024;
    internal const string Feed = "https://api.github.com/repos/iamshen/DeskKit/releases?per_page=100";
    private static readonly string[] Files = ["DeskKit.Guard.exe", "deskkit-cli.exe", "e_sqlite3.dll", "DeskKit.exe"];

    internal static Version? Parse(string? tag)
    {
        if (tag is not { Length: >= 13 and <= 20 } || tag[0] != 'v') return null;
        var parts = tag[1..].Split("-beta.");
        if (parts.Length != 2 || !System.Version.TryParse(parts[0], out var v) ||
            v.Major > 255 || v.Minor > 255 || v.Build is < 0 or > 654 || v.Revision != -1 ||
            !int.TryParse(parts[1], out int beta) || beta is < 1 or > 99 ||
            tag != $"v{v}-beta.{beta}") return null;
        return new Version(v.Major, v.Minor, v.Build * 100 + beta);
    }

    internal static BetaPackage? Find(JsonElement releases, Version current, bool portable)
    {
        string name = portable ? "DeskKit-win-x64-portable.zip" : "DeskKit-win-x64.msi";
        BetaPackage? best = null;
        foreach (var release in releases.EnumerateArray())
        {
            if (release.GetProperty("draft").GetBoolean() || !release.GetProperty("prerelease").GetBoolean()) continue;
            var tag = release.GetProperty("tag_name").GetString();
            if (Parse(tag) is not { } version || version <= (best?.Version ?? current)) continue;
            string url = $"https://github.com/iamshen/DeskKit/releases/download/{tag}/{name}";
            foreach (var asset in release.GetProperty("assets").EnumerateArray())
            {
                if (asset.GetProperty("name").GetString() != name ||
                    asset.GetProperty("browser_download_url").GetString() != url) continue;
                long length = asset.GetProperty("size").GetInt64();
                string? digest = asset.GetProperty("digest").GetString();
                if (length is <= 0 or > Limit || digest is not { Length: 71 } ||
                    !digest.StartsWith("sha256:", StringComparison.Ordinal))
                    throw new InvalidDataException();
                best = new BetaPackage(tag!, version, url, length, digest[7..]);
            }
        }
        return best;
    }

    internal void Verify(byte[] data)
    {
        if (data.LongLength != Size || !Convert.ToHexString(SHA256.HashData(data)).Equals(Digest, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException();
    }

    internal static void Extract(byte[] data, string stage)
    {
        using var zip = new ZipArchive(new MemoryStream(data));
        if (zip.Entries.Count != Files.Length + 1 || zip.GetEntry("portable.flag")?.Length != 0)
            throw new InvalidDataException();
        foreach (var file in Files)
        {
            var entry = zip.GetEntry(file);
            if (entry is null || entry.Length is <= 0 or > Limit) throw new InvalidDataException();
            entry.ExtractToFile(Path.Combine(stage, file));
        }
    }

    internal static void ReplacePortable(string root, string stage)
    {
        var replaced = new Stack<string>();
        try
        {
            foreach (var file in Files)
            {
                File.Replace(Path.Combine(stage, file), Path.Combine(root, file), Path.Combine(stage, file + ".old"));
                replaced.Push(file);
            }
        }
        catch
        {
            foreach (var file in replaced)
                File.Move(Path.Combine(stage, file + ".old"), Path.Combine(root, file), true);
            throw;
        }
    }
}
