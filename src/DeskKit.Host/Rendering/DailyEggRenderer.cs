using System.Runtime.InteropServices;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;
using Windows.Win32.Graphics.DirectWrite;
using Windows.Win32.Graphics.Gdi;
using static DeskKit.Host.Rendering.FenceTokens;

namespace DeskKit.Host.Rendering;

public sealed class DailyEggRenderer : IDisposable
{
    public const int Width = 364, Height = 382;
    private readonly FenceDrawing drawing = new(fenceFormats: false);

    public void Draw(nint dc, int width, int height, uint dpi, DateOnly date, string fact, string stamp,
        int focus, string copyLabel, float progress) =>
        drawing.DrawEgg(dc, width, height, dpi, date, fact, stamp, focus, copyLabel, progress);

    public void Dispose() => drawing.Dispose();
}

internal sealed unsafe partial class FenceDrawing
{
    internal void DrawEgg(nint dc, int width, int height, uint dpi, DateOnly date, string fact, string stamp,
        int focus, string copyLabel, float progress)
    {
        if (width <= 0 || height <= 0) return;
        if (dayNumber == null) dayNumber = CreateFormat(westernFamily, 106, 600, false, true);
        if (listText == null) listText = CreateFormat(chineseFamily, 15, 600, false, true);
        if (titleText == null) titleText = CreateFormat(chineseFamily, 20, 700, false, true);
        if (expandedText == null)
        {
            expandedText = CreateFormat(chineseFamily, 16, 400, true, false);
            expandedText->SetLineSpacing(DWRITE_LINE_SPACING_METHOD.DWRITE_LINE_SPACING_METHOD_UNIFORM, 25, 18);
        }
        (uint ink, uint seal) = stamp switch
        {
            "春节" => (0xB63731u, 0x99511Eu),
            "元宵" => (0x99511Eu, 0xB63731u),
            "端午" => (0x176752u, 0x99511Eu),
            "七夕" => (0x544290u, 0xAA395Cu),
            "中秋" => (0x344864u, 0x99511Eu),
            "重阳" => (0x99511Eu, 0x544290u),
            "腊八" => (0x544290u, 0xB63731u),
            "除夕" => (0xB63731u, 0x544290u),
            "元旦" => (0x245DA7u, 0xB63731u),
            "情人节" => (0xAA395Cu, 0xAA395Cu),
            "妇女节" => (0xAA395Cu, 0x544290u),
            "植树节" => (0x176752u, 0x176752u),
            "劳动节" => (0xB63731u, 0x344864u),
            "儿童节" => (0x245DA7u, 0xAA395Cu),
            "教师节" => (0x99511Eu, 0x176752u),
            "国庆" => (0xB63731u, 0xB63731u),
            "平安夜" => (0x176752u, 0xB63731u),
            "圣诞" => (0xB63731u, 0x176752u),
            "今日" => (0x344864u, 0xB63731u),
            "加一天" or "圆周率" => (0x544290u, 0x544290u),
            _ => (0x176752u, 0x245DA7u)
        };
        Prepare(dc, width, height, dpi);
        RECT bounds = new() { right = width, bottom = height };
        target->BindDC(new HDC(dc), &bounds);
        var paper = Color(0xFBF8F3, 1);
        target->BeginDraw();
        try
        {
            target->Clear(&paper);
            Block(0, 0, 365, 52, 0, ink, 1);
            Text($"{date.Year} 年 {date.Month} 月    ·    星期{"日一二三四五六"[(int)date.DayOfWeek]}",
                listText, 72, 0, 220, 52, Color(0xFFFFFF, 1), false);
            SetColor(Color(0xFFFFFF, 1));
            HeaderLine(330, 20, 342, 32);
            HeaderLine(342, 20, 330, 32);
            if (focus == 3) Block(318, 8, 354, 44, 6, 0xFFFFFF, .22f);
            for (int x = 14; x <= 350; x += 12)
                Block(x - 2, 50, x + 2, 54, 2, 0xFBF8F3, 1);
            Text($"{date.Day:00}", dayNumber, 26, 48, 156, 146, Color(ink, 1), false);
            for (int x = 26; x < 338; x += 10)
                Block(x, 195, x + 5, 196, 0, ink, .35f);
            Text(fact, expandedText, 27, 201, 310, 125, Color(0x1F2937, 1), false);
            Block(26, 326, 338, 362, 8, ink, focus == 2 ? .2f : .09f);
            Text(copyLabel, listText, 26, 326, 312, 36, Color(ink, 1), false);
            DrawSeal(stamp, seal, progress, focus == 1);
        }
        finally
        {
            try { target->EndDraw(null, null); }
            catch (COMException error) when (error.HResult == unchecked((int)0x8899000C))
            {
                ReleaseTarget();
                throw;
            }
        }

        void Block(float left, float top, float right, float bottom, float radius, uint rgb, float opacity)
        {
            SetColor(Color(rgb, opacity));
            var rect = Rounded(left, top, right, bottom, radius);
            target->FillRoundedRectangle(&rect, (ID2D1Brush*)brush);
        }
    }

    private void DrawSeal(string stamp, uint ink, float t, bool focused)
    {
        const float x = 259, y = 125;
        float scale = 1 - .21f * MathF.Sin(5 * MathF.PI * t) * MathF.Exp(-6 * t);
        float angle = -.18f + .15f * MathF.Sin(4 * MathF.PI * t) * (1 - t);
        float c = MathF.Cos(angle) * scale, s = MathF.Sin(angle) * scale;
        D2D_MATRIX_3X2_F matrix = default;
        Span<float> m = new(&matrix, 6);
        m[0] = m[3] = c;
        m[1] = s;
        m[2] = -s;
        m[4] = x;
        m[5] = y;
        target->SetTransform(&matrix);
        try
        {
            D2D1_ELLIPSE ring = new() { radiusX = 48, radiusY = 48 };
            SetColor(Color(ink, focused ? .14f : .04f));
            target->FillEllipse(&ring, (ID2D1Brush*)brush);
            SetColor(Color(ink, .9f));
            target->DrawEllipse(&ring, (ID2D1Brush*)brush, 2.6f, null);
            ring.radiusX = ring.radiusY = 43;
            target->DrawEllipse(&ring, (ID2D1Brush*)brush, 1, null);
            foreach (int sign in (ReadOnlySpan<int>)[-1, 1])
            {
                int v = sign * 23;
                HeaderLine(-29, v, -9, v);
                HeaderLine(9, v, 29, v);
                HeaderLine(-4, v, 4, v);
                HeaderLine(0, v - 4, 0, v + 4);
            }
            Text(stamp, titleText, -41, -19, 82, 38, Color(ink, 1), false);
        }
        finally
        {
            m.Clear();
            m[0] = m[3] = 1;
            target->SetTransform(&matrix);
        }
        if (t >= 1) return;
        for (int i = 0; i < 22; i++)
        {
            float a = i * 2.4f, r = 43 + (35 + i % 5 * 6) * t * (2 - t);
            float px = x + r * MathF.Cos(a), py = y + .68f * r * MathF.Sin(a) + 20 * t * t;
            SetColor(Color((i % 3) switch { 0 => ink, 1 => 0xD97706, _ => 0xEF4444 }, 1 - t));
            HeaderLine(px, py, px + 5 * MathF.Cos(a + t * 7), py + 5 * MathF.Sin(a + t * 7));
        }
    }
}
