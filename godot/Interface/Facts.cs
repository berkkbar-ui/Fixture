using Godot;
using FootballSim;
using System;

// The figures of a match side by side: at half time, beside the pause menu and behind the result.
internal static class Facts
{
    public const float Height = 540;

    private static readonly string[] Names = ["Possession", "Shots", "On target", "Pass accuracy", "Tackles won", "Saves", "Fouls"];
    private static string Unit(int row) => row is 0 or 3 ? "%" : "";

    private static (int, int) Figures(Match match, int row)
    {
        var (a, b) = (match.Teams[0], match.Teams[1]);
        int share = (int)Math.Round(100.0 * a.Possession / Math.Max(1, a.Possession + b.Possession));
        return row switch
        {
            0 => (share, 100 - share),
            1 => (a.Shots, b.Shots),
            2 => (a.ShotsOnTarget, b.ShotsOnTarget),
            3 => (a.Completed * 100 / Math.Max(1, a.Attempts), b.Completed * 100 / Math.Max(1, b.Attempts)),
            4 => (a.StandingWon + a.SlidesWon, b.StandingWon + b.SlidesWon),
            5 => (a.Saves, b.Saves),
            _ => (a.Fouls, b.Fouls)
        };
    }

    // The first few of them one at a time, on a strip under the score while the ball is out of play. open: how far it has come out, from 0 to 1.
    public const int Strips = 5;
    public static void Strip(Painter paint, Fixture fixture, Match match, int row, float x, float y, float open)
    {
        const float w = 348, h = 36;
        if (open < .05f) return;
        paint.Box(x, y, w * open, h, Palette.Panel, Painter.Small);
        if (open < .9f) return;
        var (left, right) = Figures(match, row);
        for (int t = 0; t < 2; t++) paint.Box(t == 0 ? x + 9 : x + w - 15, y + 9, 6, h - 18, fixture.Club(t).Shirt, 3);
        paint.Text(Painter.Number(left) + Unit(row), x + 24, y + 25, 19, Palette.Ink, 0, Painter.Figures);
        paint.Text(Painter.Number(right) + Unit(row), x + w - 24, y + 25, 19, Palette.Ink, -1, Painter.Figures);
        paint.Text(Names[row], x, y + 24, 16, Palette.Quiet, w);
    }

    public static void Draw(Painter paint, Fixture fixture, Match match, float x, float y, float w, string title)
    {
        var (a, b) = (match.Teams[0], match.Teams[1]);
        const float head = 152, score = 190, low = 12, high = (Height - head - 2 * low) / 7;
        float middle = x + w / 2;
        paint.Glass(new(x, y, w, Height), Painter.Round, Palette.Card);
        for (int t = 0; t < 2; t++)
        {
            var club = fixture.Club(t);
            paint.Crest(club, t == 0 ? x + 72 : x + w - 72, y + head / 2 + 6, .84f);
            paint.Text(club.Name, t == 0 ? x + 134 : x + w - 134, y + head / 2 + 18, 34, Palette.Ink, t == 0 ? 0 : -1, Painter.Title);
        }
        paint.Label(title, middle - score / 2, y + 40, 18, Palette.Quiet, score);
        paint.Text(Painter.Number(a.Goals), middle - score / 2, y + 104, 62, Palette.Ink, score / 2 - 12, Painter.Figures);
        paint.Box(middle - 9, y + 79, 18, 5, Palette.Quiet, 2);
        paint.Text(Painter.Number(b.Goals), middle + 12, y + 104, 62, Palette.Ink, score / 2 - 12, Painter.Figures);
        if (a.Kicks + b.Kicks > 0) paint.Text($"{a.Penalties} - {b.Penalties} on penalties", middle - score / 2, y + 136, 17, Palette.Quiet, score);
        // Two bars in the colours of the clubs, which share a line as the two share the figure.
        for (int i = 0; i < Names.Length; i++)
        {
            var (left, right) = Figures(match, i);
            float top = y + head + low + i * high, wide = w - 64, one = left + right == 0 ? .5f : (float)left / (left + right);
            paint.Text(Painter.Number(left) + Unit(i), x + 32, top + 27, 23, Palette.Ink, 0, Painter.Figures);
            paint.Text(Painter.Number(right) + Unit(i), x + w - 32, top + 27, 23, Palette.Ink, -1, Painter.Figures);
            paint.Label(Names[i], x, top + 25, 17, Palette.Quiet, w);
            if (left + right == 0) { paint.Box(x + 32, top + 36, wide, 6, Palette.Rail, 3); continue; }
            paint.Box(x + 32, top + 36, Mathf.Max(0, wide * one - 2), 6, fixture.Club(0).Shirt, 3);
            paint.Box(x + 34 + wide * one, top + 36, Mathf.Max(0, wide * (1 - one) - 2), 6, fixture.Club(1).Shirt, 3);
        }
    }
}
