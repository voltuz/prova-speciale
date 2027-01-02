using Godot;

namespace RallyGame;

/// <summary>How the menus look: colours, lettering, and the signs, plates and stripes of rallies of the 70s to 90s.</summary>
public static class Look
{
    public static readonly Color Ink = new("0c0e13"), Gold = new("ffd54a"), Green = new("00703f"), Red = new("cf2027"), Cream = new("f2ecdb"), Print = new("23272e"),
        White = Colors.White, Soft = new(1, 1, 1, 0.74f), Faint = new(1, 1, 1, 0.45f), Good = new("5fe07a"), Bad = new("ff6a4d"), Panel = new(0.047f, 0.055f, 0.075f, 0.86f), Line = new(1, 1, 1, 0.10f);

    static Font? _head;
    /// <summary>Heavy slanted letters like the logo's, for headings and figures.</summary>
    public static Font Head => _head ??= GD.Load<Font>("res://fonts/Kanit-ExtraBoldItalic.ttf");
    public static Font Body => ThemeDB.FallbackFont;

    public static void Text(CanvasItem c, float x, float y, string s, int size, Color col, HorizontalAlignment align = HorizontalAlignment.Left, float width = -1) => c.DrawString(Body, new(x, y), s, align, width, size, col);
    public static void Title(CanvasItem c, float x, float y, string s, int size, Color col, HorizontalAlignment align = HorizontalAlignment.Left, float width = -1) => c.DrawString(Head, new(x, y), s, align, width, size, col);
    public static float Wide(Font f, string s, int size) => f.GetStringSize(s, HorizontalAlignment.Left, -1, size).X;
    /// <summary>The largest size up to this one at which the text fits.</summary>
    public static int Fit(Font f, string s, int size, float width) { while (size > 5 && Wide(f, s, size) > width) size--; return size; }

    /// <summary>Figures that change while you look, ending at x. Each takes the same room, or the whole number would tremble.</summary>
    public static void Digits(CanvasItem c, float x, float y, string s, int size, Color col)
    {
        float wide = Wide(Head, "0", size) * 1.02f, thin = wide * 0.5f;
        for (int i = s.Length - 1; i >= 0; i--) { float w = char.IsDigit(s[i]) ? wide : thin; x -= w; c.DrawString(Head, new(x, y), s[i].ToString(), HorizontalAlignment.Center, w, size, col); }
    }

    /// <summary>Text over several lines. Returns the height used.</summary>
    public static float Lines(CanvasItem c, float x, float y, string s, int size, Color col, float width)
    {
        c.DrawMultilineString(Body, new(x, y), s, HorizontalAlignment.Left, width, size, -1, col);
        return Body.GetMultilineStringSize(s, HorizontalAlignment.Left, width, size).Y;
    }

    /// <summary>A box that leans forward like the lettering.</summary>
    public static void Slant(CanvasItem c, Rect2 r, Color col, float lean = 0.2f)
    {
        float k = r.Size.Y * lean; Vector2 a = r.Position, b = r.End;
        c.DrawColoredPolygon([new(a.X + k, a.Y), new(b.X, a.Y), new(b.X - k, b.Y), new(a.X, b.Y)], col);
    }

    /// <summary>A box that changes from one colour to another, downwards or to the right.</summary>
    public static void Blend(CanvasItem c, Rect2 r, Color from, Color to, bool down = true)
    {
        Vector2 a = r.Position, b = r.End;
        c.DrawPolygon([a, new(b.X, a.Y), b, new(a.X, b.Y)], down ? [from, from, to, to] : [from, to, to, from]);
    }

    /// <summary>The bar across the top of a screen, with the stripes. Every screen takes it from here, or the stripes change their height from one to the next.</summary>
    public static void Header(CanvasItem c, float wide) { c.DrawRect(new Rect2(0, 0, wide, 56), new Color(0.047f, 0.055f, 0.075f, 0.9f)); Stripes(c, 0, 0, wide); }

    /// <summary>The three stripes, one below the other. Smaller only on a card, never along the top of a screen.</summary>
    public static void Stripes(CanvasItem c, float x, float y, float wide, float k = 1)
    {
        c.DrawRect(new Rect2(x, y, wide, 4 * k), Green); c.DrawRect(new Rect2(x, y + 5 * k, wide, 1 * k), White); c.DrawRect(new Rect2(x, y + 7 * k, wide, 4 * k), Red);
    }

    /// <summary>A dark panel with the stripes on its upper edge.</summary>
    public static void Board(CanvasItem c, Rect2 r, float alpha = 0.86f, bool stripes = true)
    {
        c.DrawRect(r, Panel with { A = alpha });
        if (stripes) { float w = r.Size.X; c.DrawRect(new Rect2(r.Position, new(w * 0.5f, 2.5f)), Green); c.DrawRect(new Rect2(r.Position + new Vector2(w * 0.5f, 0), new(w * 0.12f, 2.5f)), White); c.DrawRect(new Rect2(r.Position + new Vector2(w * 0.62f, 0), new(w * 0.38f, 2.5f)), Red); }
    }

    /// <summary>The board that stands at the start of a stage: its number, black on white, with a red foot.</summary>
    public static void Sign(CanvasItem c, Rect2 r, string number)
    {
        c.DrawRect(r.Grow(1), Print); c.DrawRect(r, Cream); float foot = r.Size.Y * 0.2f; c.DrawRect(new Rect2(r.Position.X, r.End.Y - foot, r.Size.X, foot), Red); c.DrawRect(new Rect2(r.Position.X, r.End.Y - foot * 1.35f, r.Size.X, foot * 0.35f), Green);
        int size = Fit(Head, number, (int)(r.Size.Y * 0.62f), r.Size.X * 0.9f);
        Title(c, r.Position.X, r.Position.Y + r.Size.Y * 0.36f + size * 0.36f, number, size, Print, HorizontalAlignment.Center, r.Size.X);
    }

    /// <summary>A start number as on a car door.</summary>
    public static void Plate(CanvasItem c, Rect2 r, string number)
    {
        c.DrawRect(r.Grow(1), Print); c.DrawRect(r, Cream); float head = r.Size.Y * 0.26f;
        c.DrawRect(new Rect2(r.Position, new(r.Size.X, head)), Green); Title(c, r.Position.X, r.Position.Y + head * 0.78f, "PROVA SPECIALE", Fit(Head, "PROVA SPECIALE", (int)(head * 0.7f), r.Size.X - 6), White, HorizontalAlignment.Center, r.Size.X);
        int size = Fit(Head, number, (int)(r.Size.Y * 0.72f), r.Size.X * 0.86f);
        Title(c, r.Position.X, r.Position.Y + head + (r.Size.Y - head) / 2 + size * 0.35f, number, size, Print, HorizontalAlignment.Center, r.Size.X);
    }

    /// <summary>Part of a picture that fills a box without being stretched. Across chooses the part, 0 left to 1 right.</summary>
    public static void Cover(CanvasItem c, Texture2D t, Rect2 r, Color tint, float across = 0.5f, float zoom = 1)
    {
        var size = t.GetSize(); float k = Mathf.Min(size.X / r.Size.X, size.Y / r.Size.Y) / zoom; var part = r.Size * k;
        c.DrawTextureRectRegion(t, r, new Rect2((size.X - part.X) * across, (size.Y - part.Y) * 0.6f, part), tint);
    }

    /// <summary>An icon, its value and what it means, in one line or as two lines beside the icon.</summary>
    public static void Fact(CanvasItem c, float x, float y, string icon, string value, string name, float size = 22)
    {
        Icons.Draw(c, icon, new(x + size / 2, y), size, Gold);
        Title(c, x + size + 8, y + 1, value, 14, White); Text(c, x + size + 8, y + 12, name, 10, Soft);
    }

    /// <summary>How hard something is, out of ten: slanted cells from green to red. With a label as a line above, or small and followed by the number.</summary>
    public static void Grade(CanvasItem c, float x, float y, float wide, int grade, string label = "", float alpha = 1)
    {
        bool large = label != ""; float high = large ? 9 : 7, room = large ? wide : wide - 30, step = room / 10; Color Of(int k) => k <= 3 ? Good : k <= 6 ? Gold : k <= 8 ? new Color("ff9a2e") : Red.Lightened(0.12f);
        if (large) { Text(c, x, y, label, 11, Soft with { A = Soft.A * alpha }); Title(c, x, y + 1, $"{grade}/10", 15, Of(grade) with { A = alpha }, HorizontalAlignment.Right, wide); y += 7; } else c.DrawRect(new Rect2(x - 5, y - 4, wide + 8, high + 8), new Color(0.03f, 0.035f, 0.05f, 0.72f * alpha));
        for (int k = 1; k <= 10; k++) Slant(c, new Rect2(x + (k - 1) * step, y, step - 1.5f, high), k <= grade ? Of(grade) with { A = alpha } : new Color(1, 1, 1, 0.16f * alpha), 0.35f);
        if (!large) Title(c, x + room + 5, y + 7.5f, $"{grade}/10", 10, White with { A = alpha });
    }

    /// <summary>Quick at first, then settling.</summary>
    public static float Ease(float t) { t = 1 - Mathf.Clamp(t, 0, 1); return 1 - t * t * t; }
}
