using System.Text;

namespace DeskKit.Core.Notes;

[Flags]
public enum NoteEmphasis { None = 0, Bold = 1, Italic = 2, Strike = 4 }

public readonly record struct NoteTextRange(int Start, int Length, NoteEmphasis Emphasis);

public sealed record NoteMarkup(string Text, IReadOnlyList<NoteTextRange> Ranges);

public static class NoteMarkdown
{
    private readonly record struct Marker(int Position, int Length, NoteEmphasis Emphasis, char Symbol, bool Opens);

    public static NoteMarkup Render(string source)
    {
        var output = new StringBuilder(source.Length);
        var ranges = new List<NoteTextRange>();
        bool first = true;
        foreach (string line in source.Split('\n'))
        {
            if (!first) output.Append('\n');
            first = false;
            ReadOnlySpan<char> body = line.AsSpan();
            int indent = 0;
            while (indent < body.Length && body[indent] is ' ' or '\t') indent++;
            output.Append(body[..indent]);
            body = body[indent..];

            if (body.StartsWith("- [x] ", StringComparison.OrdinalIgnoreCase))
            {
                output.Append("☑ ");
                body = body[6..];
            }
            else if (body.StartsWith("- [ ] ", StringComparison.Ordinal))
            {
                output.Append("☐ ");
                body = body[6..];
            }
            else if (body.StartsWith("- ") || body.StartsWith("+ ") || body.StartsWith("* "))
            {
                output.Append("• ");
                body = body[2..];
            }
            AppendInline(body, output, ranges);
        }
        return new(output.ToString(), ranges);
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
                    paired.Add(start.Position, opening.Pop());
                    paired.Add(index, new(index, length, emphasis, symbol, false));
                }
                else if (canOpen)
                    opening.Push(new(index, length, emphasis, symbol, true));
            }
            index = next;
        }
        return paired;
    }

    private static void AppendInline(ReadOnlySpan<char> line, StringBuilder output, List<NoteTextRange> ranges)
    {
        if (line.IndexOfAny("*_~\\".AsSpan()) < 0)
        {
            output.Append(line);
            return;
        }
        var markers = FindMarkers(line);
        var styles = new Stack<NoteEmphasis>();
        NoteEmphasis current = NoteEmphasis.None;
        int start = output.Length;
        for (int index = 0; index < line.Length;)
        {
            if (markers.TryGetValue(index, out Marker marker))
            {
                if (current != NoteEmphasis.None && output.Length > start)
                    ranges.Add(new(start, output.Length - start, current));
                if (marker.Opens)
                {
                    styles.Push(current);
                    current |= marker.Emphasis;
                }
                else
                    current = styles.Pop();
                start = output.Length;
                index += marker.Length;
            }
            else
            {
                if (IsEscape(line, index)) index++;
                output.Append(line[index++]);
            }
        }
    }

    private static bool IsEscape(ReadOnlySpan<char> line, int index) =>
        line[index] == '\\' && index + 1 < line.Length && line[index + 1] is '\\' or '*' or '_' or '~';
}
