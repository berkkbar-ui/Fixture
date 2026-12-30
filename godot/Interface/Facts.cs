using Godot;
using FootballSim;
using System;

// The figures of a match side by side: at half time, beside the pause menu and behind the result, always in the same way.
internal static class Facts
{
    private const float Head = 178, Row = 50;
    public static float Height => Head + Row * Names.Length + 22;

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
    public static void Strip(Painter paint, Fixture fixture, Match match, int row, float x, float y, float w, float open)
    {
        const float h = 38;
        paint.Fade = open;
        paint.Card(new(x, y, w, h), Palette.Veil, Palette.Glow(fixture.Club(0).Light), Palette.Glow(fixture.Club(1).Light));
        var (left, right) = Figures(match, row);
        paint.Text(Painter.Number(left) + Unit(row), x + 18, y + 26, 18, Palette.White, 0, Painter.Figures);
        paint.Text(Painter.Number(right) + Unit(row), x + w - 18, y + 26, 18, Palette.White, -1, Painter.Figures);
        paint.Text(Names[row], x, y + 25, 15, Palette.Dim, w);
        paint.Fade = 1;
    }

    // The same over the match itself: the score as large as it can be, and under it each figure on its own line. The better one of two stands in the light of its club.
    public static void Panel(Painter paint, Fixture fixture, Match match, float x, float y, float w, string title, bool page = false)
    {
        const float head = Head, row = Row, side = 36;
        float middle = x + w / 2;
        // On a page the light of the two clubs is behind it already.
        if (page) paint.Glass(new(x, y, w, Height), Painter.Round);
        else paint.Card(new(x, y, w, Height), Palette.Veil with { A = .93f }, Palette.Glow(fixture.Club(0).Light), Palette.Glow(fixture.Club(1).Light));
        for (int t = 0; t < 2; t++)
        {
            var club = fixture.Club(t);
            float at = t == 0 ? x + 112 : x + w - 112;
            paint.Crest(club, at, y + 72, .92f);
            paint.Text(club.Name, at - 100, y + 156, 21, Palette.White, 200, Painter.Name);
            paint.Text(Painter.Number(match.Teams[t].Goals), t == 0 ? middle - 206 : middle + 86, y + 112, 88, Palette.White, 120, Painter.Score);
        }
        paint.Text(title, middle - 90, y + 78, 21, Palette.White, 180, Painter.Name);
        if (match.Teams[0].Kicks + match.Teams[1].Kicks > 0) paint.Text($"{match.Teams[0].Penalties} - {match.Teams[1].Penalties} on penalties", middle - 100, y + 106, 16, Palette.Dim, 200);
        for (int i = 0; i < Names.Length; i++)
        {
            var (left, right) = Figures(match, i);
            float top = y + head + i * row, wide = (w - 2 * side) / 2 - 3;
            // Of fouls it is better to have few.
            bool few = i == Names.Length - 1;
            paint.Text(Names[i], x, top + 22, 17, Palette.Dim, w);
            for (int t = 0; t < 2; t++)
            {
                var (mine, other) = t == 0 ? (left, right) : (right, left);
                string text = Painter.Number(mine) + Unit(i);
                float room = Painter.Width(text, 19, Painter.Figures) + 24, from = t == 0 ? x + side : x + w - side - room;
                bool better = few ? mine < other : mine > other;
                var light = fixture.Club(t).Light;
                if (better) paint.Box(from, top + 1, room, 28, light, 14);
                paint.Text(text, from, top + 22, 19, better ? Palette.On(light) : Palette.White, room, Painter.Figures);
                // From the middle outwards, as long as his share of the two.
                float share = left + right == 0 ? 0 : (float)mine / (left + right) * wide, start = t == 0 ? middle - 3 - wide : middle + 3;
                paint.Box(start, top + 36, wide, 5, Palette.Track with { A = .1f }, 2);
                if (share >= 5) paint.Box(t == 0 ? middle - 3 - share : middle + 3, top + 36, share, 5, light.Lerp(Colors.White, .12f), 2);
            }
        }
    }
}
