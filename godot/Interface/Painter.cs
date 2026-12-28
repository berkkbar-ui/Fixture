using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Drawing on one full-screen control of 1600 x 900 units: tiles, bars, type and the buttons to press. Emblems.cs draws shirts, crests and pitches.
internal sealed partial class Painter
{
    // One family of type. Title: the page, and what a match is about, always in capitals. Name: names and headings. Body: what is read. Figures: scores and clocks, whose digits are all equally wide.
    public static readonly Font Title = GD.Load<Font>("res://fonts/Title.ttf"), Name = GD.Load<Font>("res://fonts/Name.ttf"), Body = Wider("Body"), Figures = GD.Load<Font>("res://fonts/Figures.ttf"),
        Signs = GD.Load<Font>("res://fonts/Icons.ttf");
    // How round the corners of a large tile, a row and a small sign are.
    public const int Round = 10, Corner = 6, Small = 4;
    private static readonly Texture2D stadium = GD.Load<Texture2D>("res://textures/backdrop.webp"), mark = GD.Load<Texture2D>("res://textures/mark.png"), logo = GD.Load<Texture2D>("res://textures/logo.png");
    // Small headings: Name in capitals with some air between them.
    private static readonly FontVariation Labels = Spaced();
    private static readonly string[] Numbers = [.. Enumerable.Range(0, 200).Select(i => i.ToString())];
    private static readonly Dictionary<string, string> capitals = [];
    private readonly Dictionary<(Color, float), StyleBoxFlat> boxes = [];
    private readonly Vector2[] corners = new Vector2[4], triangle = new Vector2[3], star = new Vector2[10];
    public readonly Control Board = new() { Size = new(1600, 900), MouseFilter = Control.MouseFilterEnum.Ignore, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps };

    // Small text with two pixels more between its words, which the font sets too close to be read at a glance.
    private static FontVariation Wider(string name)
    {
        var font = new FontVariation { BaseFont = GD.Load<Font>($"res://fonts/{name}.ttf") };
        font.SetSpacing(TextServer.SpacingType.Space, 2);
        return font;
    }

    private static FontVariation Spaced()
    {
        var font = new FontVariation { BaseFont = GD.Load<Font>("res://fonts/Name.ttf") };
        font.SetSpacing(TextServer.SpacingType.Glyph, 1);
        font.SetSpacing(TextServer.SpacingType.Space, 2);
        return font;
    }

    public Painter(Node layer, Action draw)
    {
        layer.AddChild(Board);
        Board.Draw += draw;
    }

    // Text for a number, and a word in capitals, without making a new string every frame.
    public static string Number(int n) => n >= 0 && n < Numbers.Length ? Numbers[n] : n.ToString();
    public static string Capitals(string text)
    {
        if (!capitals.TryGetValue(text, out string? large)) capitals[text] = large = text.ToUpperInvariant();
        return large;
    }

    public void Box(float x, float y, float w, float h, Color color, float radius = 0)
    {
        if (radius <= 0)
        {
            Board.DrawRect(new(x, y, w, h), color);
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

    // The stadium behind the pages, also beside them on a wider or taller screen.
    public void Backdrop() => Board.DrawTextureRect(stadium, new(-400, -225, 2400, 1350), false);

    // A smooth surface with round corners, a soft shadow under it and, if it has a width, a line around it.
    private readonly StyleBoxFlat surface = new() { AntiAliasing = true, AntiAliasingSize = 1.2f, CornerDetail = 16, ShadowOffset = new(0, 6) };
    public void Surface(Rect2 area, int radius, Color fill, float shadow = 0, Color line = default, int width = 0)
    {
        surface.BgColor = fill;
        surface.SetCornerRadiusAll(radius);
        surface.SetBorderWidthAll(width);
        surface.BorderColor = line;
        (surface.ShadowSize, surface.ShadowColor) = ((int)(24 * shadow), new(0, 0, 0, .45f * shadow));
        Board.DrawStyleBox(surface, area);
    }

    // A dark surface on which tiles or figures stand, with a fine edge.
    public void Card(float x, float y, float w, float h, int radius = Round) => Surface(new(x, y, w, h), radius, Palette.Panel, 0, Palette.Hair, 1);

    // The line around what the cursor stands on.
    public void Ring(Rect2 area, int radius) => Surface(area.Grow(4), radius + 4, default, 0, Palette.Grass, 3);

    // The mark of the game, and the mark with the name beside it, so high from its upper left corner. The pictures have 4 pixels around them.
    public void Mark(float x, float y, float h) => Whole(mark, x, y, h);
    public void Logo(float x, float y, float h) => Whole(logo, x, y, h);
    private void Whole(Texture2D picture, float x, float y, float h)
    {
        float unit = h / (picture.GetHeight() - 8);
        Board.DrawTextureRect(picture, new(x - 4 * unit, y - 4 * unit, picture.GetWidth() * unit, picture.GetHeight() * unit), false);
    }

    // From one colour on the left to another on the right.
    private readonly Color[] sides = new Color[4];
    public void Shade(float x, float y, float w, float h, Color left, Color right) => Shade(x, y, w, h, left, right, right, left);
    public void Shade(float x, float y, float w, float h, Color a, Color b, Color c, Color d)
    {
        (corners[0], corners[1], corners[2], corners[3]) = (new(x, y), new(x + w, y), new(x + w, y + h), new(x, y + h));
        (sides[0], sides[1], sides[2], sides[3]) = (a, b, c, d);
        Board.DrawPolygon(corners, sides);
    }

    // A sign from the icon typeface, with its middle at a point.
    public void Icon(string sign, float x, float y, int size, Color color) => Board.DrawString(Signs, new(x - size / 2f, y + size / 2f), sign, HorizontalAlignment.Left, -1, size, color);

    // The full length in a quiet colour, and share of it, 0 to 1, in the given one.
    public void Bar(float x, float y, float w, float h, float share, Color color, Color? track = null)
    {
        float round = Mathf.Floor(h / 2);
        Box(x, y, w, h, track ?? Palette.Rail, round);
        if (share > 0) Box(x, y, Mathf.Max(w * Mathf.Min(share, 1), h), h, color, round);
    }

    // width > 0 centres the text in it, width < 0 ends the text at x.
    public void Text(string text, float x, float baseline, int size, Color color, float width = 0, Font? font = null)
    {
        font ??= Body;
        if (width < 0) x -= Width(text, size, font);
        Board.DrawString(font, new(x, baseline), text, width > 0 ? HorizontalAlignment.Center : HorizontalAlignment.Left, width > 0 ? width : -1, size, color);
    }

    // A small heading in capitals over what it belongs to.
    public void Label(string text, float x, float baseline, int size, Color color, float width = 0) => Text(Capitals(text), x, baseline, size, color, width, Labels);
    public static float LabelWidth(string text, int size) => Width(Capitals(text), size, Labels);

    // The same straight on the picture, with a shadow that keeps it readable over anything bright.
    public void Over(string text, float x, float baseline, int size, Color color, float width = 0, Font? font = null)
    {
        Text(text, x + 1.5f, baseline + 1.5f, size, new(0, 0, 0, .6f), width, font);
        Text(text, x, baseline, size, color, width, font);
    }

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

    public void Dot(float x, float y, float radius, Color color) => Board.DrawCircle(new(x, y), radius, color, true, -1, true);

    public void Diamond(float x, float y, float radius, Color color) => Four(new(x, y - radius), new(x + radius, y), new(x, y + radius), new(x - radius, y), color);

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

    // A strip that leans as the mark does, 10 degrees. x: where its lower left corner is.
    public void Blade(float x, float y, float w, float h, Color color)
    {
        float lean = .1763f * h;
        Four(new(x + lean, y), new(x + lean + w, y), new(x + w, y + h), new(x, y + h), color);
    }

    // How good a team is, in five stars and halves of them. The middle of the first is at x. 60 has one star and 85 all five.
    public void Stars(int rating, float x, float y, float size, Color? empty = null)
    {
        int halves = Math.Clamp((int)MathF.Round((rating - 60) / 25f * 8) + 2, 1, 10);
        for (int i = 0; i < 5; i++)
        {
            float at = x + i * size * 2.35f;
            Star(at, y, size, empty ?? Palette.Rail, 10);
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

    // The sign for yes.
    public void Tick(float x, float y, float size, Color color)
    {
        Line(x - size, y, x - size * .3f, y + size * .7f, color, size * .45f);
        Line(x - size * .3f, y + size * .7f, x + size, y - size * .7f, color, size * .45f);
    }

    public void Line(float x, float y, float x2, float y2, Color color, float width = 1.5f) => Board.DrawLine(new(x, y), new(x2, y2), color, width, true);

    public void Arc(float x, float y, float radius, float from, float to, Color color, float width) =>
        Board.DrawArc(new(x, y), radius, from, to, 32, color, width, true);

    // A button as it looks on what the player holds, an outline with its name, and the sign between two of them. Returns how wide it is.
    private const int Said = 18;
    public float Key(string part, float x, float y, Color? ink = null)
    {
        float w = KeyWidth(part);
        if (part is "+" or "/")
        {
            Text(part, x, y + 6, 16, Palette.Ash, w);
            return w;
        }
        bool round = part.Length == 1 && Prompts.Round(part);
        Surface(new(x, y - 14, w, 28), round ? 14 : Small, default, 0, ink ?? Palette.Ash, 2);
        Text(part, x, y + 6, 16, round ? Prompts.Face(part) : ink ?? Palette.Chalk, w, Name);
        return w;
    }

    private static float KeyWidth(string part) => part is "+" or "/" ? 14 : part.Length == 1 && Prompts.Round(part) ? 28 : Math.Max(28, Width(part, 16, Name) + 18);

    // The button and what it does, left to right from x with the middle at y. Returns where it ends.
    public float Hint(string button, string what, float x, float y, Color? ink = null)
    {
        foreach (string part in Prompts.Parts(button)) x += Key(part, x, y, ink) + 4;
        Text(what, x + 6, y + 6, Said, ink ?? Palette.Ash);
        return x + 6 + Width(what, Said);
    }

    public static float HintWidth(string button, string what)
    {
        float w = 6 + Width(what, Said);
        foreach (string part in Prompts.Parts(button)) w += KeyWidth(part) + 4;
        return w;
    }
}
