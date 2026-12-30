using Godot;
using FootballSim;
using System;

// The figures of a match side by side: at half time, beside the pause menu and behind the result, always in the same way.
internal static class Facts
{
    private static readonly string[] Names = ["Possession", "Shots", "On target", "Passes", "Fouls"];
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
            _ => (a.Fouls, b.Fouls)
        };
    }

    // One of them at a time, at the lower right while the ball is out of play: white type on the picture, and a rule in the colour of each club.
    public static int Strips => Names.Length;
    public static void Line(Painter paint, Fixture fixture, Match match, int row, float right)
    {
        const float each = 124, y = 828;
        var (home, away) = Figures(match, row);
        paint.Text(Names[row], right, y - 76, 20, Palette.Dim, -1, Painter.Name);
        for (int t = 0; t < 2; t++)
        {
            float x = right - (2 - t) * each + (t == 0 ? -16 : 0);
            paint.Box(x, y - 58, each, 3, fixture.Club(t).Light, 1);
            paint.Text(Painter.Number(t == 0 ? home : away) + Unit(row), x, y - 12, 40, Palette.White, 0, Painter.Score);
            paint.Text(fixture.Club(t).Short, x, y + 14, 19, Palette.Dim, 0, Painter.Name);
        }
    }

    // A club as it stands on a page and in the table of a match: its crest on a block of its colour, as in the score over a match, and its name. y: of the upper edge. Returns where the name ends.
    public const float Block = 84, Pitch = 116;
    public static float Side(Painter paint, Club club, float y, Color ink)
    {
        const float x = Screen.Left;
        paint.Surface(new(x, y, Block, Block), 16, club.Shirt);
        paint.Crest(club, x + Block / 2, y + Block / 2, .66f);
        paint.Text(club.Name, x + Block + 22, y + 62, 58, ink, 0, Painter.Title);
        return x + Block + 22 + Painter.Width(club.Name, 58, Painter.Title);
    }

    // How a match stands, as a table: a line for either club with its goals and its figures, the better one of two bold. title: what the clock says. y: of the first line.
    public static void Table(Painter paint, Fixture fixture, Match match, string title, float y)
    {
        const float goals = 540, first = 720, each = 178;
        bool kicks = match.Teams[0].Kicks + match.Teams[1].Kicks > 0;
        paint.Text(title, Screen.Left, y - 18, 23, Palette.White, 0, Painter.Name);
        for (int i = 0; i < Names.Length; i++) paint.Text(Names[i], first + i * each, y - 18, 19, Palette.White with { A = .8f });
        for (int side = 0; side < 2; side++)
        {
            float top = y + side * (Block + 12), line = top + 58;
            Side(paint, fixture.Club(side), top, Palette.White);
            var team = match.Teams[side];
            paint.Text(Painter.Number(team.Goals), goals, line + 5, 66, Palette.White, 0, Painter.Score);
            if (kicks) paint.Text($"({Painter.Number(team.Penalties)})", goals + 62, line, 34, Palette.White with { A = .8f }, 0, Painter.Figures);
            for (int i = 0; i < Names.Length; i++)
            {
                var (home, away) = Figures(match, i);
                var (own, other) = side == 0 ? (home, away) : (away, home);
                // Of fouls it is better to have few.
                bool better = i == Names.Length - 1 ? own < other : own > other;
                paint.Text(Painter.Number(own) + Unit(i), first + i * each, line, 34, Palette.White with { A = better ? 1 : .8f }, 0, better ? Painter.Score : Painter.Figures);
            }
        }
    }
}
