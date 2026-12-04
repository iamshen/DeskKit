using System.Text;

namespace DeskKit.Core.Notes;

public static partial class NoteMarkdown
{
    private readonly record struct InlinePart(int Open, int Start, int End, int Close);

    public static NoteInlineEdit? EditCrossingInlineStyle(string source, int start, int end, string opening, bool highlight)
    {
        if (start == end || source.AsSpan().IndexOfAny("*_~<".AsSpan()) < 0)
            return null;

        var markers = FindMarkers(source);
        char symbol = highlight ? HighlightTag : ForegroundTag;
        int openingLength = highlight ? HighlightOpen.Length : ForegroundOpeningLength;
        string closing = highlight ? HighlightClose : ForegroundClose;
        if (FindGroupedStyle(markers, start, end, symbol, openingLength, closing.Length) is { } group)
            return ReplaceParts(source, group, highlight ? "" : opening, opening.Length == 0 || highlight ? "" : closing);
        if (opening.Length == 0)
            return null;

        foreach (Marker marker in markers.Values)
        {
            if (marker.Position < start && start < marker.End)
                start = marker.End;
            if (marker.Position < end && end < marker.End)
                end = marker.Position;
        }

        if (SplitsEscape(source, start))
            start--;
        if (SplitsEscape(source, end))
            end++;

        // A tag cannot straddle one side of an existing pair. Leave its delimiter outside
        // the new style, while retaining complete nested pairs within each styled part.
        var boundaries = markers.Values
            .Where(marker => marker.Position >= start && marker.End <= end &&
                (marker.Partner < start || markers[marker.Partner].End > end))
            .OrderBy(marker => marker.Position);
        var parts = new List<InlinePart>();
        int from = start;
        foreach (Marker marker in boundaries)
        {
            AddPart(marker.Position);
            from = marker.End;
        }
        if (from == start)
            return null;
        AddPart(end);
        return parts.Count > 0 ? ReplaceParts(source, parts, opening, closing) : null;

        void AddPart(int to)
        {
            if (SkipMarkers(markers, from, to) >= to)
                return;

            // An HTML tag changes the adjacent character used by the flanking rules.
            // Isolate a boundary literal so the wrapper cannot turn it into emphasis.
            int first = from, last = to;
            if (IsLiteralDelimiter(first))
            {
                while (first < to && source[first] == source[from]) first++;
                parts.Add(new(from, from, first, first));
            }
            while (last > first && source[last - 1] == source[to - 1]) last--;
            if (last == to || !IsLiteralDelimiter(last))
                last = to;
            if (first < last)
                parts.Add(new(first, first, last, last));
            if (last < to)
                parts.Add(new(last, last, to, to));
        }

        bool IsLiteralDelimiter(int position) =>
            source[position] is '*' or '_' or '~' && !markers.ContainsKey(position) && !SplitsEscape(source, position);
    }

    private static bool SplitsEscape(string source, int position)
    {
        if (position == 0 || !IsEscape(source, position - 1))
            return false;
        int first = position - 1;
        while (first > 0 && source[first - 1] == '\\') first--;
        return (position - first) % 2 != 0;
    }

    private static List<InlinePart>? FindGroupedStyle(Dictionary<int, Marker> markers, int start, int end,
        char symbol, int openingLength, int closingLength)
    {
        foreach ((int open, int close) in new[] { (start - openingLength, end), (start, end - closingLength) })
        {
            if (!markers.TryGetValue(open, out Marker first) || first.Symbol != symbol || !first.Opens ||
                !markers.TryGetValue(close, out Marker last) || last.Symbol != symbol || last.Opens ||
                first.Partner >= close)
                continue;

            var parts = new List<InlinePart>();
            Marker marker = first;
            while (marker.Opens && marker.Symbol == symbol && marker.Partner <= close)
            {
                Marker tail = markers[marker.Partner];
                parts.Add(new(marker.Position, marker.End, tail.Position, tail.End));
                if (tail == last)
                    return parts;
                int next = tail.End;
                while (next < close && markers.TryGetValue(next, out marker) && (!marker.Opens || marker.Symbol != symbol))
                    next = marker.End;
                if (next >= close || !markers.TryGetValue(next, out marker))
                    break;
            }
        }
        return null;
    }

    private static int SkipMarkers(Dictionary<int, Marker> markers, int start, int end)
    {
        while (start < end && markers.TryGetValue(start, out Marker marker))
            start = marker.End;
        return start;
    }

    private static NoteInlineEdit ReplaceParts(string source, List<InlinePart> parts, string opening, string closing)
    {
        int editStart = parts[0].Open, editEnd = parts[^1].Close;
        var replacement = new StringBuilder(editEnd - editStart);
        int cursor = editStart, selectionEnd = 0;
        foreach (InlinePart part in parts)
        {
            replacement.Append(source.AsSpan(cursor, part.Open - cursor));
            replacement.Append(opening).Append(source.AsSpan(part.Start, part.End - part.Start));
            selectionEnd = editStart + replacement.Length;
            replacement.Append(closing);
            cursor = part.Close;
        }
        return new(editStart, editEnd, replacement.ToString(), editStart + opening.Length, selectionEnd);
    }
}
