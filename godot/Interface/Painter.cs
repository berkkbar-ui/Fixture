using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Drawing on one control of 1600 x 900 units in the middle of the picture: tiles, bars, type and the buttons to press. Emblems.cs draws shirts, crests and pitches.
internal sealed partial class Painter
{
    // One family of type. Title: the page, and what a match is about. Name: names and headings. Body: what is read. Figures: scores and clocks, whose digits are all equally wide.
    public static readonly Font Title = GD.Load<Font>("res://fonts/Title.ttf"), Name = GD.Load<Font>("res://fonts/Name.ttf"), Body = GD.Load<Font>("res://fonts/Body.ttf"), Figures = GD.Load<Font>("res://fonts/Figures.ttf");
    // The whole picture on a screen of any shape, from 5:4 to 32:9.
    public static readonly Rect2 All = new(-1000, -250, 3600, 1400);
    // Name, a little bolder, for the score.
    public static readonly Font Score = new FontVariation { BaseFont = Figures, VariationEmbolden = .55f };
    // How round a card of the first page and of the match is.
    public const int Soft = 20;
    // How round the corners of a large tile, a row and a small sign are. Pill: as round as they can be.
    public const int Round = 20, Corner = 14, Small = 8, Pill = 44;
    private static readonly Texture2D mark = GD.Load<Texture2D>("res://textures/mark.png"), word = GD.Load<Texture2D>("res://textures/word.png");
    private static readonly string[] Numbers = [.. Enumerable.Range(0, 200).Select(i => i.ToString())];
    private readonly Dictionary<(Color, float), StyleBoxFlat> boxes = [];
    private readonly Vector2[] corners = new Vector2[4], triangle = new Vector2[3], star = new Vector2[10];
    public readonly Control Board = new() { Size = new(1600, 900), MouseFilter = Control.MouseFilterEnum.Ignore, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps };

    // What rows and figures stand on lies behind everything else that is drawn here.
    private readonly Rid glass = RenderingServer.CanvasItemCreate();

    // For whoever wants to know what it costs: how often it has been drawn, how many milliseconds that took, and how many bytes it has left to be collected.
    public int Drawings { get; private set; }
    public double Spent { get; private set; }
    public long Made { get; private set; }

    public Painter(Node layer, Action draw)
    {
        layer.AddChild(Board);
        RenderingServer.CanvasItemSetParent(glass, Board.GetCanvasItem());
        RenderingServer.CanvasItemSetDrawBehindParent(glass, true);
        Board.Draw += () =>
        {
            RenderingServer.CanvasItemClear(glass);
            foreach (var card in cards) RenderingServer.CanvasItemClear(card.Item);
            laid = 0;
            long start = System.Diagnostics.Stopwatch.GetTimestamp(), had = GC.GetAllocatedBytesForCurrentThread();
            draw();
            (Drawings, Spent, Made) = (Drawings + 1, Spent + System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds, Made + GC.GetAllocatedBytesForCurrentThread() - had);
        };
        Board.TreeExiting += () =>
        {
            RenderingServer.FreeRid(glass);
            foreach (var card in cards) RenderingServer.FreeRid(card.Item);
        };
    }

    // Text for a number, without making a new string every frame.
    public static string Number(int n) => n >= 0 && n < Numbers.Length ? Numbers[n] : n.ToString();

    public void Box(float x, float y, float w, float h, Color color, float radius = 0)
    {
        color = Faded(color);
        if (radius <= 0)
        {
            Board.DrawRect(new(x, y, w, h), color);
            return;
        }
        if (Fade < 1)
        {
            Surface(new(x, y, w, h), (int)radius, color);
            return;
        }
        if (!boxes.TryGetValue((color, radius), out var box))
        {
            box = new StyleBoxFlat { BgColor = color, AntiAliasing = true };
            box.SetCornerRadiusAll((int)radius);
            boxes[(color, radius)] = box;
        }
        Board.DrawStyleBox(box, new(x, y, w, h));
    }

    // A smooth surface with round corners, a soft shadow under it and, if it has a width, a line around it.
    private readonly StyleBoxFlat surface = new() { AntiAliasing = true, AntiAliasingSize = 1.2f, CornerDetail = 16, ShadowOffset = new(0, 8) };
    public void Surface(Rect2 area, int radius, Color fill, float shadow = 0, Color line = default, int width = 0)
    {
        Dress(radius, fill, shadow, line, width);
        Board.DrawStyleBox(surface, area);
    }

    private void Dress(int radius, Color fill, float shadow, Color line = default, int width = 0)
    {
        surface.BgColor = fill;
        surface.SetCornerRadiusAll(radius);
        surface.SetBorderWidthAll(width);
        surface.BorderColor = line;
        (surface.ShadowSize, surface.ShadowColor) = ((int)(34 * shadow), new(0, 0, 0, .16f * shadow));
    }

    // How much there is of what is drawn from now on, 0 to 1: what comes and goes does so without moving.
    public float Fade = 1;
    private Color Faded(Color color) => Fade >= 1 ? color : color with { A = color.A * Fade };

    // The whole picture on this screen, whatever its shape.
    public Rect2 Seen => new(-Board.GetGlobalTransformWithCanvas().Origin, Board.GetViewportRect().Size);

    // A card of the night, in which the colours of two teams glow from the left and from the right, if there are any. frosted: what is behind it shows out of focus. page: the light falls
    // from above over the whole of it. Each is an item of its own, because each has colours of its own, and lies behind everything that is drawn on the board.
    private sealed class Laid(Rid item)
    {
        public readonly Rid Item = item;
        public readonly ShaderMaterial Card = Shaders.Material("card"), Veil = Shaders.Material("veil");
        // What it was given last. To tell the engine costs more than to draw it, and most cards stay as they are for minutes.
        public (Rect2, Color, Color, Color, bool, float, bool) Look;
    }
    private static readonly StringName area_ = "area", radius_ = "radius", left_ = "left", right_ = "right", ground_ = "ground", page_ = "page";
    private readonly List<Laid> cards = [];
    private int laid;
    public void Card(Rect2 area, Color ground, Color left = default, Color right = default, bool frosted = false, float radius = Soft, bool page = false)
    {
        if (laid == cards.Count)
        {
            var made = RenderingServer.CanvasItemCreate();
            RenderingServer.CanvasItemSetParent(made, Board.GetCanvasItem());
            RenderingServer.CanvasItemSetDrawBehindParent(made, true);
            cards.Add(new(made));
        }
        var laying = cards[laid++];
        var item = laying.Item;
        if (!frosted) ground = Faded(ground);
        var wanted = (area, ground, left, right, frosted, radius, page);
        if (laying.Look != wanted)
        {
            laying.Look = wanted;
            var look = frosted ? laying.Veil : laying.Card;
            RenderingServer.CanvasItemSetMaterial(item, look.GetRid());
            look.SetShaderParameter(area_, new Vector4(area.Position.X, area.Position.Y, area.Size.X, area.Size.Y));
            look.SetShaderParameter(radius_, page ? 0 : Mathf.Min(radius, Mathf.Min(area.Size.X, area.Size.Y) / 2));
            look.SetShaderParameter(left_, left);
            look.SetShaderParameter(right_, right);
            look.SetShaderParameter(ground_, ground);
            look.SetShaderParameter(page_, page ? 1f : 0f);
        }
        // A little more than the card, for its soft edge.
        RenderingServer.CanvasItemAddRect(item, page ? area : area.Grow(1), Colors.White);
    }

    // The quiet surface on which rows or figures stand: a little lighter than the night of a page, and night itself where a stadium is behind it.
    public bool Outside;
    public void Glass(Rect2 area, int radius)
    {
        Dress(radius, Outside ? Palette.Shade : Palette.Fill, 0);
        surface.Draw(glass, area);
    }

    // The line around what the cursor stands on, where the page draws it itself.
    public void Ring(Rect2 area, int radius) => Surface(area.Grow(3), radius + 3, default, 0, Palette.White, 3);

    // The night over everything that has been drawn, with the light of two teams from the upper corners.
    public void Dawn(Color left, Color right)
    {
        const int Wide = 24, High = 14;
        var a = Seen;
        var (points, colours, order) = (new Vector2[(Wide + 1) * (High + 1)], new Color[(Wide + 1) * (High + 1)], new int[Wide * High * 6]);
        for (int i = 0, n = 0; i < points.Length; i++)
        {
            var at = new Vector2(i % (Wide + 1) / (float)Wide, i / (Wide + 1) / (float)High);
            // As a page of card.gdshaderinc is lit.
            float Lit(float corner) => 1 - Mathf.SmoothStep(0, 1, ((at - new Vector2(corner, -.08f)) * new Vector2(1.05f, .92f)).Length());
            float l = Lit(.02f) * left.A, r = Lit(.98f) * right.A, both = l + r;
            var light = both > 0 ? (left * l + right * r) / both : Palette.Night;
            points[i] = a.Position + at * a.Size;
            colours[i] = Faded(Palette.Night.Lerp(light with { A = 1 }, Mathf.Min(both, 1)));
            if (at.X >= 1 || at.Y >= 1) continue;
            foreach (int corner in (ReadOnlySpan<int>)[0, 1, Wide + 1, 1, Wide + 2, Wide + 1]) order[n++] = i + corner;
        }
        RenderingServer.CanvasItemAddTriangleArray(Board.GetCanvasItem(), order, points, colours);
    }

    // The mark of the game, so high from its upper left corner, and with the name beside it. tools/icon.py draws both.
    public void Mark(float x, float y, float h, Color color) => Board.DrawTextureRect(mark, new(x, y, h, h), false, Faded(color));
    public static float Long(float h) => h + h * word.GetWidth() / word.GetHeight();
    public void Logo(float x, float y, float h, Color color)
    {
        Mark(x, y, h, color);
        Board.DrawTextureRect(word, new(x + h, y, h * word.GetWidth() / word.GetHeight(), h), false, color);
    }

    // Darkness from one corner to the next, 0 to 1, from the upper left one round with the clock. It lies under the glass.
    public void Dusk(Rect2 area, float a, float b, float c, float d) =>
        RenderingServer.CanvasItemAddPolygon(glass, [area.Position, new(area.End.X, area.Position.Y), area.End, new(area.Position.X, area.End.Y)], [new(0, 0, 0, a), new(0, 0, 0, b), new(0, 0, 0, c), new(0, 0, 0, d)]);

    // A sign with its middle at a point: lines with round ends, on a square of 24 units.
    public void Icon(Sign sign, float x, float y, float size, Color color)
    {
        float scale = size / 24, wide = 2 * scale;
        var corner = new Vector2(x - size / 2, y - size / 2);
        color = Faded(color);
        foreach (var line in sign.Lines)
        {
            var at = new Vector2[line.Length];
            for (int i = 0; i < at.Length; i++) at[i] = corner + line[i] * scale;
            if (at.Length > 1) Board.DrawPolyline(at, color, wide, true);
            // Round where it ends and where it bends.
            if (line.Length < 12) foreach (var end in at) Board.DrawCircle(end, wide / 2, color, true, -1, true);
        }
    }

    // The full length in a quiet colour, and share of it, 0 to 1, in the given one.
    public void Bar(float x, float y, float w, float h, float share, Color color, Color? track = null)
    {
        float round = Mathf.Floor(h / 2);
        Box(x, y, w, h, track ?? Palette.Track, round);
        if (share > 0) Box(x, y, Mathf.Max(w * Mathf.Min(share, 1), h), h, color, round);
    }

    // width > 0 centres the text in it, width < 0 ends the text at x.
    public void Text(string text, float x, float baseline, int size, Color color, float width = 0, Font? font = null)
    {
        font ??= Body;
        if (width < 0) x -= Width(text, size, font);
        Board.DrawString(font, new(x, baseline), text, width > 0 ? HorizontalAlignment.Center : HorizontalAlignment.Left, width > 0 ? width : -1, size, Faded(color));
    }

    // A small heading over what it belongs to.
    public void Label(string text, float x, float baseline, int size, Color color, float width = 0) => Text(text, x, baseline, size, color, width, Name);
    public static float LabelWidth(string text, int size) => Width(text, size, Name);

    // As large as it can be up to a size without being wider than that.
    public void Fit(string text, float x, float baseline, int size, Color color, float widest, Font font)
    {
        while (size > 12 && Width(text, size, font) > widest) size--;
        Text(text, x, baseline, size, color, 0, font);
    }

    // Text in as many lines as it takes to stay within a width.
    public void Prose(string text, float x, float baseline, int size, Color color, float width) =>
        Board.DrawMultilineString(Body, new(x, baseline), text, HorizontalAlignment.Left, width, size, -1, color);

    public static float Width(string text, int size, Font? font = null) => (font ?? Body).GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    // A disc and a diamond as pictures, white and with smooth edges, that are tinted as they are drawn. The engine would put a circle together from triangles anew each time, and the radar has
    // some fifty of them.
    private const int Drawn = 64, Clear = 2;
    private static readonly Texture2D disc = Shape((x, y) => Mathf.Sqrt(x * x + y * y)), rhomb = Shape((x, y) => Mathf.Abs(x) + Mathf.Abs(y));
    private static ImageTexture Shape(Func<float, float, float> far)
    {
        var picture = Godot.Image.CreateEmpty(Drawn, Drawn, false, Godot.Image.Format.Rgba8);
        const float middle = (Drawn - 1) / 2f, radius = Drawn / 2f - Clear;
        for (int y = 0; y < Drawn; y++)
            for (int x = 0; x < Drawn; x++) picture.SetPixel(x, y, new(1, 1, 1, Mathf.Clamp(radius + .5f - far(x - middle, y - middle), 0, 1)));
        picture.GenerateMipmaps();
        return ImageTexture.CreateFromImage(picture);
    }
    private void Stamp(Texture2D shape, float x, float y, float radius, Color color)
    {
        float half = radius * Drawn / (Drawn - 2 * Clear);
        Board.DrawTextureRect(shape, new(x - half, y - half, 2 * half, 2 * half), false, Faded(color));
    }

    public void Dot(float x, float y, float radius, Color color)
    {
        if (radius < Drawn / 3f) Stamp(disc, x, y, radius, color);
        else Board.DrawCircle(new(x, y), radius, Faded(color), true, -1, true);
    }

    public void Diamond(float x, float y, float radius, Color color) => Stamp(rhomb, x, y, radius, color);

    // Home players are dots and away players diamonds, wherever they are only a few pixels wide.
    public void Man(int team, float x, float y, float radius, Color color)
    {
        if (team == 0) Dot(x, y, radius, color);
        else Diamond(x, y, radius * 1.3f, color);
    }

    private void Four(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
    {
        (corners[0], corners[1], corners[2], corners[3]) = (a, b, c, d);
        Board.DrawColoredPolygon(corners, color);
    }

    // How good a team is, in five stars and halves of them. The middle of the first is at x. 60 has one star and 85 all five.
    public void Stars(int rating, float x, float y, float size, Color? empty = null)
    {
        int halves = Math.Clamp((int)MathF.Round((rating - 60) / 25f * 8) + 2, 1, 10);
        for (int i = 0; i < 5; i++)
        {
            float at = x + i * size * 2.35f;
            Star(at, y, size, empty ?? Palette.Track, 10);
            if (halves > 2 * i) Star(at, y, size, Palette.Yellow, halves == 2 * i + 1 ? 6 : 10);
        }
    }

    // points: all ten, or the six of its left half.
    private void Star(float x, float y, float size, Color color, int points)
    {
        for (int k = 0; k < 10; k++)
        {
            float angle = -MathF.PI / 2 - k * MathF.PI / 5, far = k % 2 == 0 ? size : size * .42f;
            star[k] = new(x + MathF.Cos(angle) * far, y + MathF.Sin(angle) * far);
        }
        Board.DrawColoredPolygon(points == 10 ? star : star[..points], color);
    }

    // An arrow head that points left (-1) or right (1), or down (0).
    public void Arrow(float x, float y, int way, float size, Color color)
    {
        Vector2 tip = way == 0 ? new(0, .7f) : new(way * .6f, 0), first = way == 0 ? new(-1, -.5f) : new(-way * .5f, -1), second = way == 0 ? new(1, -.5f) : new(-way * .5f, 1);
        var at = new Vector2(x, y);
        (triangle[0], triangle[1], triangle[2]) = (at + first * size, at + tip * size, at + second * size);
        Board.DrawColoredPolygon(triangle, color);
    }

    // An arrow head that points any way.
    public void Pointer(Vector2 at, Vector2 way, float size, Color color)
    {
        var side = way.Orthogonal();
        (triangle[0], triangle[1], triangle[2]) = (at + way * size, at + (side * .8f - way * .6f) * size, at - (side * .8f + way * .6f) * size);
        Board.DrawColoredPolygon(triangle, color);
    }

    // The sign beside a value that can be opened: one way up, one way down.
    public void Choices(float x, float y, float size, Color color)
    {
        for (int way = -1; way < 2; way += 2)
        {
            Line(x - size * .7f, y + way * size * .45f, x, y + way * size * 1.15f, color, size * .34f);
            Line(x + size * .7f, y + way * size * .45f, x, y + way * size * 1.15f, color, size * .34f);
        }
    }

    // A check mark: the option that is chosen, a team that is ready.
    public void Tick(float x, float y, float size, Color color)
    {
        Line(x - size, y, x - size * .3f, y + size * .7f, color, size * .45f);
        Line(x - size * .3f, y + size * .7f, x + size, y - size * .7f, color, size * .45f);
    }

    public void Line(float x, float y, float x2, float y2, Color color, float width = 1.5f) => Board.DrawLine(new(x, y), new(x2, y2), color, width, true);

    public void Arc(float x, float y, float radius, float from, float to, Color color, float width) =>
        Board.DrawArc(new(x, y), radius, from, to, Math.Max(32, (int)(radius / 2)), color, width, true);

    // A button as it looks on what the player holds, or the sign between two of them. Returns how wide it is.
    private const int Said = 18;
    private static readonly Color Cap = new("2c2c30");
    public float Key(string part, float x, float y)
    {
        float w = KeyWidth(part), middle = x + w / 2;
        var color = Palette.White;
        if (part is "+" or "/" or ",")
        {
            if (part != ",") Text(part, x, y + 6, 16, color, w);
            return w;
        }
        if (part.Length == 1 && Prompts.Round(part))
        {
            Dot(middle, y, 15, Cap);
            Board.DrawArc(new(middle, y), 15, 0, Mathf.Tau, 32, new(1, 1, 1, .3f), 1.5f, true);
            if (Prompts.Signs) Sign(part, middle, y, Prompts.Face(part));
            else Text(part, x, y + 6, 17, Prompts.Face(part), w, Name);
            return w;
        }
        if (part[0] != Prompts.Typed && part.Length > 2 && part[1] == ' ')
        {
            int way = part[2] switch { 'u' => 0, 'l' => 1, 'd' => 2, _ => 3 };
            if (part[0] == 'D') Cross(middle, y, way, color);
            else { Stick(part[..1], middle, y, color); Flag(middle, y, way, 19, 5, color); }
            return w;
        }
        if (part is "L" or "R") Stick(part, middle, y, color);
        else if (part == "D") Cross(middle, y, -1, color);
        else
        {
            Surface(new(x, y - 14, w, 28), Small, Palette.Track);
            Text(Prompts.Word(part).TrimStart(Prompts.Typed), x, y + 6, 16, Palette.White, w, Name);
        }
        return w;
    }

    public static float KeyWidth(string part) => part switch
    {
        "+" or "/" => 14,
        "," => 2,
        _ when part.Length == 1 && (Prompts.Round(part) || part is "L" or "R" or "D") => 30,
        _ when part[0] == Prompts.Typed => Math.Max(30, Width(part[1..], 16, Name) + 18),
        _ when part.Length > 2 && part[1] == ' ' => part[0] == 'D' ? 30 : 46,
        _ => Math.Max(30, Width(Prompts.Word(part), 16, Name) + 18)
    };

    // The four signs of a PlayStation.
    private void Sign(string part, float x, float y, Color color)
    {
        const float r = 6.5f, line = 2.2f;
        switch (part)
        {
            case "A": Line(x - r * .8f, y - r * .8f, x + r * .8f, y + r * .8f, color, line); Line(x - r * .8f, y + r * .8f, x + r * .8f, y - r * .8f, color, line); break;
            case "B": Board.DrawArc(new(x, y), r, 0, Mathf.Tau, 28, color, line, true); break;
            case "X": Board.DrawRect(new(x - r * .85f, y - r * .85f, r * 1.7f, r * 1.7f), color, false, line, true); break;
            default: Board.DrawPolyline([new(x, y - r), new(x + r, y + r * .7f), new(x - r, y + r * .7f), new(x, y - r)], color, line, true); break;
        }
    }

    // A stick from above, and an arrowhead beside it where it is to be pushed.
    private void Stick(string side, float x, float y, Color color)
    {
        Dot(x, y, 14, Palette.Track);
        Board.DrawArc(new(x, y), 14, 0, Mathf.Tau, 32, color, 1.5f, true);
        Text(side, x - 14, y + 5, 14, Palette.White, 28, Name);
    }

    private void Flag(float x, float y, int way, float far, float size, Color color)
    {
        var to = way switch { 0 => Vector2.Up, 1 => Vector2.Left, 2 => Vector2.Down, _ => Vector2.Right };
        var (tip, side) = (new Vector2(x, y) + to * (far + size), to.Orthogonal());
        Three(tip, tip - to * size * 1.4f + side * size, tip - to * size * 1.4f - side * size, color);
    }

    // A D-pad, with the way that is meant filled in.
    private void Cross(float x, float y, int way, Color color)
    {
        const float arm = 14, half = 5;
        var rest = new Color(1, 1, 1, .32f);
        Box(x - half, y - arm, 2 * half, 2 * arm, rest, 2.5f);
        Box(x - arm, y - half, 2 * arm, 2 * half, rest, 2.5f);
        if (way < 0) return;
        var to = way switch { 0 => Vector2.Up, 1 => Vector2.Left, 2 => Vector2.Down, _ => Vector2.Right };
        var at = new Vector2(x, y) + to * (arm - half + .5f);
        Box(at.X - half, at.Y - half, 2 * half, 2 * half, color, 2.5f);
    }

    private void Three(Vector2 a, Vector2 b, Vector2 c, Color color)
    {
        (triangle[0], triangle[1], triangle[2]) = (a, b, c);
        Board.DrawColoredPolygon(triangle, color);
    }

    // The button and what it does, left to right from x with the middle at y. Returns where it ends.
    public float Hint(string button, string what, float x, float y, Color? ink = null)
    {
        foreach (string part in Prompts.Parts(button)) x += Key(part, x, y) + 4;
        Text(what, x + 6, y + 6, Said, ink ?? Palette.Dim);
        return x + 6 + Width(what, Said);
    }

    public static float HintWidth(string button, string what)
    {
        float w = 6 + Width(what, Said);
        foreach (string part in Prompts.Parts(button)) w += KeyWidth(part) + 4;
        return w;
    }
}
