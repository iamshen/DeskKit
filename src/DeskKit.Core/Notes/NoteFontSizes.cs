namespace DeskKit.Core.Notes;

public static class NoteFontSizes
{
    public const int Minimum = 12, Default = 14, Maximum = 20;

    public static bool IsSupported(int size) => size is >= Minimum and <= Maximum;
}
