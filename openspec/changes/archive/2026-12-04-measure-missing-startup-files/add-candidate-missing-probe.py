"""Apply the non-shipping Win32 metadata probe for the same-source A/B."""
from pathlib import Path


def before(file, target, replacement):
    source = Path(file)
    text = source.read_text(encoding="utf-8")
    assert text.count(target) == 1, (file, target)
    source.write_text(text.replace(target, replacement), encoding="utf-8", newline="\n")


before("src/DeskKit.Core/Storage/PathResolver.cs",
       """    private static bool HasPortableMarker(string marker)
    {
        try""",
       """    private static bool HasPortableMarker(string marker)
    {
        if (MissingFileProbe.IsMissing(marker))
            return false;
        try""")
before("src/DeskKit.Core/Settings/SettingsDocument.cs",
       """        string path = Path.Combine(dataDirectory, "settings.json");
        try
        {""",
       """        string path = Path.Combine(dataDirectory, "settings.json");
        if (Storage.MissingFileProbe.IsMissing(path))
            return new();
        try
        {""")
before("src/DeskKit.Core/Layouts/LayoutStore.cs",
       """    private static byte[]? ReadExistingFile(string layoutPath)
    {
        try""",
       """    private static byte[]? ReadExistingFile(string layoutPath)
    {
        if (Storage.MissingFileProbe.IsMissing(layoutPath))
            return null;
        try""")
before("src/DeskKit.Host/Desktop/IconRecovery.cs",
       """    private static Snapshot? ReadSnapshot(string path)
    {
        FileStream stream;""",
       """    private static Snapshot? ReadSnapshot(string path)
    {
        if (DeskKit.Core.Storage.MissingFileProbe.IsMissing(path))
            return null;
        FileStream stream;""")

helper = Path("src/DeskKit.Core/Storage/MissingFileProbe.cs")
assert not helper.exists()
helper.write_text("""
using System.Runtime.InteropServices;

namespace DeskKit.Core.Storage;

public static class MissingFileProbe
{
    public static bool IsMissing(string path)
    {
        if (!OperatingSystem.IsWindows() || !Path.IsPathFullyQualified(path))
            return false;

        path = Path.GetFullPath(path);
        return path.Length < 260 && GetFileAttributesW(path) == uint.MaxValue &&
            Marshal.GetLastPInvokeError() == 2; // ERROR_FILE_NOT_FOUND
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern uint GetFileAttributesW(string path);
}
""".lstrip(), encoding="utf-8", newline="\n")
