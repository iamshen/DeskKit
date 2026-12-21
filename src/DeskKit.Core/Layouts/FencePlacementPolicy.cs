namespace DeskKit.Core.Layouts;

public static class FencePlacementPolicy
{
    public const double Width = 280, Height = 418, Gap = 4, TopInset = 24;

    // Search from the right edge of the work area and stack down before moving left.
    // Obstacle boundaries also allow placement in smaller irregular spaces.
    public static LayoutRect Find(LayoutRect work, IEnumerable<LayoutRect> occupied)
    {
        double right = work.X + work.Width, bottom = work.Y + work.Height;
        var obstacles = occupied.Where(b => b.IsValid && b.X < right && b.Y < bottom &&
            b.X + b.Width > work.X && b.Y + b.Height > work.Y).Select(b => new LayoutRect(
                b.X - Gap, b.Y - Gap, b.Width + Gap * 2, b.Height + Gap * 2)).ToArray();
        double top = work.Y + Math.Min(TopInset, Math.Max(0, work.Height - Height));
        var rightEdges = obstacles.Select(b => b.X).Append(right).Where(x => x > work.X)
            .Distinct().OrderDescending();
        var topEdges = obstacles.Select(b => b.Y + b.Height).Append(top).Where(y => y < bottom)
            .Distinct().Order();
        LayoutRect best = default;
        double largest = 0;
        foreach (double x in rightEdges)
        foreach (double y in topEdges)
        {
            double candidateRight = Math.Min(right, x), candidateTop = Math.Max(top, y);
            double width = Math.Min(Width, candidateRight - work.X);
            double height = Math.Min(Height, bottom - candidateTop);
            if (width <= 0 || height <= 0) continue;
            var leftEdges = obstacles.Select(b => b.X + b.Width).Append(candidateRight - width);
            foreach (double left in leftEdges)
            {
                double candidateLeft = Math.Max(left, candidateRight - width);
                if (candidateLeft >= candidateRight) continue;
                double availableHeight = height;
                foreach (var obstacle in obstacles)
                {
                    if (obstacle.X >= candidateRight || obstacle.X + obstacle.Width <= candidateLeft ||
                        obstacle.Y + obstacle.Height <= candidateTop) continue;
                    availableHeight = Math.Min(availableHeight, obstacle.Y - candidateTop);
                }
                double area = (candidateRight - candidateLeft) * availableHeight;
                if (availableHeight < Math.Min(32, work.Height) || candidateRight - candidateLeft < Math.Min(32, work.Width) || area <= largest) continue;
                best = new(candidateLeft, candidateTop, candidateRight - candidateLeft, availableHeight);
                largest = area;
                if (area >= Width * Height) return best;
            }
        }

        return largest > 0 ? best : throw new InvalidOperationException("工作区没有可放置新格子的空间。");
    }
}
