using Godot;
using System.Linq;
using FootballSim;
using System;

// Shirts, crests, pitches and formations.
internal sealed partial class Painter
{

    // The outline of a pitch, seen from above with the main stand at the bottom.
    public void Pitch(float x, float y, float w, float h, Color color, float line = 1.5f)
    {
        var mid = new Vector2(x + w * .5f, y + h * .5f);
        Board.DrawRect(new(x, y, w, h), color, false, line);
        Line(mid.X, y, mid.X, y + h, color, line);
        Arc(mid.X, mid.Y, h * .134f, 0, Mathf.Tau, color, line);
        for (int side = 0; side < 2; side++)
        {
            float deep = w * .157f, wide = h * .593f, small = w * .052f, narrow = h * .269f;
            Board.DrawRect(new(side == 0 ? x : x + w - deep, mid.Y - wide * .5f, deep, wide), color, false, line);
            Board.DrawRect(new(side == 0 ? x : x + w - small, mid.Y - narrow * .5f, small, narrow), color, false, line);
        }
    }

    // The same on mown grass.
    public void Grass(float x, float y, float w, float h, int strips = 10)
    {
        for (int i = 0; i < strips; i++) Box(x + i * w / strips, y, w / strips, h, i % 2 == 0 ? Palette.Turf : Palette.Mown);
        Pitch(x + 8, y + 8, w - 16, h - 16, new(Colors.White, .7f), 1.6f);
    }

    // A pitch that lies before the viewer and is attacked away from him, as television shows a line-up: where a point of it is seen. along: from the own
    // goal line, 0, to the other, 1. across: from the left touchline to the right one.
    private const float Tilt = .24f;
    public static Vector2 Onto(Rect2 area, float along, float across)
    {
        float far = 1 / (1 + Tilt * along);
        return new(area.GetCenter().X + (across - .5f) * area.Size.X * far, area.End.Y - area.Size.Y * along * (1 + Tilt) * far);
    }

    private readonly Vector2[] round = new Vector2[33];
    public void Lying(Rect2 area)
    {
        const int strips = 12;
        for (int i = 0; i < strips; i++)
            Four(Onto(area, i / (float)strips, 0), Onto(area, (i + 1f) / strips, 0), Onto(area, (i + 1f) / strips, 1), Onto(area, i / (float)strips, 1), i % 2 == 0 ? Palette.Turf : Palette.Mown);
        Chalk(area);
    }

    // Only its lines, on whatever grass there is.
    public void Chalk(Rect2 area)
    {
        var chalk = new Color(Colors.White, .2f);
        Frame(.012f, .988f, .02f, .98f);
        Draw(Onto(area, .5f, .02f), Onto(area, .5f, .98f));
        for (int k = 0; k < round.Length; k++) round[k] = Onto(area, .5f + 9.15f / 105 * MathF.Sin(k * MathF.Tau / 32), .5f + 9.15f / 68 * MathF.Cos(k * MathF.Tau / 32));
        Board.DrawPolyline(round, chalk, 2, true);
        for (int end = 0; end < 2; end++)
        {
            float line = end == 0 ? .012f : .988f, into = end == 0 ? 1 : -1;
            Frame(line, line + into * .157f, .5f - .296f, .5f + .296f);
            Frame(line, line + into * .052f, .5f - .135f, .5f + .135f);
        }

        void Draw(Vector2 a, Vector2 b) => Board.DrawLine(a, b, chalk, 2, true);
        void Frame(float near, float far, float left, float right)
        {
            Draw(Onto(area, near, left), Onto(area, far, left));
            Draw(Onto(area, far, left), Onto(area, far, right));
            Draw(Onto(area, far, right), Onto(area, near, right));
            Draw(Onto(area, near, right), Onto(area, near, left));
        }
    }

    // Where a place of a formation lies on a pitch that is attacked to the right, as shares of its length and width.
    public static Vector2 Spot(Shape shape, int place) => Positions.Of(shape)[place] is var at ? new(place == 0 ? .065f : .56f + at.X * .0225f, .5f - at.Y / 53) : default;

    // Eleven numbered shirts in their places on a pitch.
    public void Formation(Fixture fixture, int team, float x, float y, float w, float h, float size = 1)
    {
        var side = fixture.Teams[team];
        Grass(x, y, w, h);
        for (int i = 0; i < 11; i++)
        {
            var at = new Vector2(x, y) + Spot(side.Shape, i) * new Vector2(w, h);
            Jersey(fixture.Club(team), i == 0 ? fixture.Keeper(team) : null, at.X, at.Y, .3f * size, side.Players[i].Number);
        }
    }

    // A shirt with its number, 100 units wide at scale 1. keeper: the colour of a goalkeeper's.
    private static readonly Vector2[] Cut = [new(-17, -46), new(-7, -40), new(7, -40), new(17, -46), new(34, -39), new(52, -14), new(37, -2), new(29, -11), new(29, 46), new(-29, 46), new(-29, -11), new(-37, -2), new(-52, -14), new(-34, -39)];
    private readonly Vector2[] cut = new Vector2[Cut.Length], seam = new Vector2[Cut.Length + 1];
    public void Jersey(Club club, Color? keeper, float x, float y, float scale, int number)
    {
        for (int k = 0; k <= Cut.Length; k++) seam[k] = new Vector2(x, y) + Cut[k % Cut.Length] * scale;
        Array.Copy(seam, cut, cut.Length);
        Board.DrawColoredPolygon(cut, keeper ?? club.Shirt);
        // The sleeves in the second colour of the club.
        if (keeper == null)
            for (int way = -1; way < 2; way += 2)
                Four(new Vector2(x, y) + new Vector2(way * 45, -23) * scale, new Vector2(x, y) + new Vector2(way * 52, -14) * scale, new Vector2(x, y) + new Vector2(way * 37, -2) * scale, new Vector2(x, y) + new Vector2(way * 31, -9) * scale, club.Second);
        Board.DrawPolyline(seam, new(Palette.Ink, .35f), 1.4f, true);
        int size = (int)(46 * scale);
        if (size >= 10) Text(Number(number), x - 50 * scale, y + 22 * scale, size, keeper == null ? club.Print : Palette.Ink, 100 * scale, Figures);
    }

    // A club's badge, about 110 units high at scale 1. It is the same whatever the club wears. tools/crests.py draws them, and a second time without letters for small ones.
    private static readonly Texture2D[] crests = Badges("crest"), small = Badges("small");
    private static Texture2D[] Badges(string name) => [.. Enumerable.Range(0, 4).Select(i => GD.Load<Texture2D>($"res://textures/{name}{i}.png"))];
    public void Crest(Club club, float x, float y, float scale) =>
        Board.DrawTextureRect((scale < .7f ? small : crests)[club.Index], new(x - 57 * scale, y - 57 * scale, 114 * scale, 114 * scale), false, Faded(Colors.White));
}
