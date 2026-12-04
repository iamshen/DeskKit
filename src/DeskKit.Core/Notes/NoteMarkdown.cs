using System.Globalization;
using System.Text;

namespace DeskKit.Core.Notes;

[Flags]
public enum NoteEmphasis { None = 0, Bold = 1, Italic = 2, Strike = 4 }

public readonly record struct NoteTextRange(int Start, int Length, NoteEmphasis Emphasis, uint? Foreground = null, bool Highlight = false);

public readonly record struct NoteChecklistItem(int TextPosition, int SourcePosition);

public sealed record NoteMarkup(string Text, IReadOnlyList<NoteTextRange> Ranges, IReadOnlyList<NoteChecklistItem> Checklist);

public readonly record struct NoteInlineEdit(int Start, int End, string Replacement, int SelectionStart, int SelectionEnd);

public static partial class NoteMarkdown
{
    private const string ForegroundPrefix = "<span style=\"color:#";
    public const string ForegroundClose = "</span>";
    public const string HighlightOpen = "<mark>", HighlightClose = "</mark>";
    public static int ForegroundOpeningLength => ForegroundPrefix.Length + 8;
    private const char ForegroundTag = 'c', HighlightTag = 'h';

    private readonly record struct Marker(int Position, int Length, NoteEmphasis Emphasis, char Symbol, bool Opens, uint? Foreground = null, int Partner = -1)
    {
        internal int End => Position + Length;
    }

    public static string OpenForeground(uint rgb) => FormattableString.Invariant($"{ForegroundPrefix}{rgb:X6}\">");

    public static bool TryReadForeground(ReadOnlySpan<char> tag, out uint rgb)
    {
        rgb = 0;
        return tag.Length >= ForegroundOpeningLength &&
            tag.StartsWith(ForegroundPrefix, StringComparison.OrdinalIgnoreCase) &&
            tag.Slice(ForegroundPrefix.Length + 6, 2).SequenceEqual("\">") &&
            uint.TryParse(tag.Slice(ForegroundPrefix.Length, 6), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb);
    }

    public static NoteMarkup Render(string source)
    {
        var projected = new StringBuilder(source.Length);
        var checklist = new List<NoteChecklistItem>();
        int lineStart = 0;
        foreach (string line in source.Split('\n'))
        {
            if (lineStart != 0) projected.Append('\n');
            ReadOnlySpan<char> body = line.AsSpan();
            int indent = 0;
            while (indent < body.Length && body[indent] is ' ' or '\t') indent++;
            projected.Append(body[..indent]);
            body = body[indent..];

            bool isChecked = body.StartsWith("- [x] ", StringComparison.OrdinalIgnoreCase);
            if (isChecked || body.StartsWith("- [ ] ", StringComparison.Ordinal))
            {
                checklist.Add(new(projected.Length, lineStart + indent + 3));
                projected.Append(isChecked ? "☑ " : "☐ ");
                body = body[6..];
            }
            else if (body.StartsWith("- ") || body.StartsWith("+ ") || body.StartsWith("* "))
            {
                projected.Append("• ");
                body = body[2..];
            }
            projected.Append(body);
            lineStart += line.Length + 1;
        }
        var output = new StringBuilder(projected.Length);
        var ranges = new List<NoteTextRange>();
        AppendInline(projected.ToString(), output, ranges, checklist);
        return new(output.ToString(), ranges, checklist);
    }

    private static Dictionary<int, Marker> FindMarkers(ReadOnlySpan<char> line)
    {
        var paired = new Dictionary<int, Marker>();
        var opening = new Stack<Marker>();
        for (int index = 0; index < line.Length;)
        {
            if (IsEscape(line, index))
            {
                index += 2;
                continue;
            }
            char symbol = line[index];
            if (symbol == '<' && TryReadTag(line[index..], index, out Marker tag))
            {
                if (tag.Opens)
                {
                    opening.Push(tag);
                }
                else if (TryFindOpeningTag(opening, tag.Symbol, out Marker start))
                {
                    AddPair(paired, start, tag);
                }
                index += tag.Length;
                continue;
            }
            if (symbol == '\n')
                while (opening.TryPeek(out Marker unfinished) && !IsTag(unfinished.Symbol)) opening.Pop();
            int length = 1;
            if (symbol is '*' or '_' or '~')
                while (index + length < line.Length && line[index + length] == symbol) length++;
            NoteEmphasis emphasis = (symbol, length) switch
            {
                ('*' or '_', 1) => NoteEmphasis.Italic,
                ('*' or '_', 2) => NoteEmphasis.Bold,
                ('*' or '_', 3) => NoteEmphasis.Bold | NoteEmphasis.Italic,
                ('~', 2) => NoteEmphasis.Strike,
                _ => NoteEmphasis.None
            };
            int next = index + length;
            if (emphasis != NoteEmphasis.None)
            {
                bool wordJoin = symbol == '_' && index > 0 && next < line.Length &&
                    char.IsAsciiLetterOrDigit(line[index - 1]) && char.IsAsciiLetterOrDigit(line[next]);
                bool canClose = !wordJoin && index > 0 && !char.IsWhiteSpace(line[index - 1]);
                bool canOpen = !wordJoin && next < line.Length && !char.IsWhiteSpace(line[next]);
                if (canClose && opening.TryPeek(out Marker start) && start.Symbol == symbol && start.Length == length)
                {
                    AddPair(paired, opening.Pop(), new(index, length, emphasis, symbol, false));
                }
                else if (canOpen)
                    opening.Push(new(index, length, emphasis, symbol, true));
            }
            index = next;
        }
        return paired;
    }

    private static void AddPair(Dictionary<int, Marker> paired, Marker open, Marker close)
    {
        paired.Add(open.Position, open with { Partner = close.Position });
        paired.Add(close.Position, close with { Partner = open.Position });
    }

    private static bool TryReadTag(ReadOnlySpan<char> text, int index, out Marker tag)
    {
        if (TryReadForeground(text, out uint color))
            tag = new(index, ForegroundOpeningLength, NoteEmphasis.None, ForegroundTag, true, color);
        else if (text.StartsWith(ForegroundClose, StringComparison.OrdinalIgnoreCase))
            tag = new(index, ForegroundClose.Length, NoteEmphasis.None, ForegroundTag, false);
        else if (text.StartsWith(HighlightOpen, StringComparison.OrdinalIgnoreCase))
            tag = new(index, HighlightOpen.Length, NoteEmphasis.None, HighlightTag, true);
        else if (text.StartsWith(HighlightClose, StringComparison.OrdinalIgnoreCase))
            tag = new(index, HighlightClose.Length, NoteEmphasis.None, HighlightTag, false);
        else
        {
            tag = default;
            return false;
        }
        return true;
    }

    private static bool TryFindOpeningTag(Stack<Marker> opening, char symbol, out Marker marker)
    {
        // A pending unmatched emphasis marker is literal if its containing HTML tag closes.
        marker = default;
        foreach (Marker candidate in opening)
        {
            if (!IsTag(candidate.Symbol)) continue;
            if (candidate.Symbol == symbol) marker = candidate;
            break;
        }
        if (marker == default) return false;
        while (opening.Peek() != marker) opening.Pop();
        opening.Pop();
        return true;
    }

    private static bool IsTag(char symbol) => symbol is ForegroundTag or HighlightTag;

    private static void AppendInline(ReadOnlySpan<char> line, StringBuilder output, List<NoteTextRange> ranges,
        List<NoteChecklistItem> checklist)
    {
        if (line.IndexOfAny("*_~\\<".AsSpan()) < 0)
        {
            output.Append(line);
            return;
        }
        var markers = FindMarkers(line);
        var styles = new Stack<(NoteEmphasis, uint?, bool)>();
        NoteEmphasis current = NoteEmphasis.None;
        uint? foreground = null;
        bool highlight = false;
        int start = output.Length;
        int itemIndex = 0;
        for (int index = 0; index < line.Length;)
        {
            if (markers.TryGetValue(index, out Marker marker))
            {
                if ((current != NoteEmphasis.None || foreground.HasValue || highlight) && output.Length > start)
                    ranges.Add(new(start, output.Length - start, current, foreground, highlight));
                if (marker.Opens)
                {
                    styles.Push((current, foreground, highlight));
                    current |= marker.Emphasis;
                    foreground = marker.Foreground ?? foreground;
                    highlight |= marker.Symbol == HighlightTag;
                }
                else
                    (current, foreground, highlight) = styles.Pop();
                start = output.Length;
                index += marker.Length;
            }
            else
            {
                if (IsEscape(line, index)) index++;
                if (itemIndex < checklist.Count && checklist[itemIndex].TextPosition == index)
                {
                    checklist[itemIndex] = checklist[itemIndex] with { TextPosition = output.Length };
                    itemIndex++;
                }
                output.Append(line[index++]);
            }
        }
    }

    private static bool IsEscape(ReadOnlySpan<char> line, int index) =>
        line[index] == '\\' && index + 1 < line.Length && line[index + 1] is '\\' or '*' or '_' or '~' or '<';
}
