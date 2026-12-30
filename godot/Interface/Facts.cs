using Godot;
using FootballSim;
using System;

// The figures of a match side by side: at half time, beside the pause menu and behind the result, always in the same way.
internal static class Facts
{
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

    // The first few of them one at a time, at the lower right while the ball is out of play: white type on the picture, and a rule in the colour of each club.
    public const int Strips = 5;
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

    // Who plays whom, one club under the other, each with its crest on a block of its colour as in the score of a match. y: of the upper edge. Returns where the longer name ends.
    public const float Block = 92, Pitch = 110;
    public static float Clubs(Painter paint, Club home, Club away, float y)
    {
        const float x = Screen.Left;
        float end = 0;
        for (int side = 0; side < 2; side++)
        {
            var club = side == 0 ? home : away;
            float top = y + side * Pitch;
            paint.Surface(new(x, top, Block, Block), 22, club.Shirt);
            paint.Crest(club, x + Block / 2, top + Block / 2, .71f);
            paint.Text(club.Name, x + Block + 26, top + 74, 80, Palette.White, 0, Painter.Title);
            end = Mathf.Max(end, x + Block + 26 + Painter.Width(club.Name, 80, Painter.Title));
        }
        return end;
    }

    // The left side of the picture goes dark, where a page says who plays whom.
    public static void Side(Painter paint)
    {
        var all = Painter.All;
        var dark = Palette.Night with { A = .86f };
        paint.Shade(all.Position.X, 330, all.Position.Y, all.End.Y, dark, dark);
        paint.Shade(330, 1000, all.Position.Y, all.End.Y, dark, Palette.Night with { A = 0 });
    }

    // How a match stands: both clubs with their goals, and under them what the clock says. y as above.
    public static void Score(Painter paint, Fixture fixture, Match match, string title, float y)
    {
        float x = Clubs(paint, fixture.Club(0), fixture.Club(1), y) + 44;
        for (int side = 0; side < 2; side++)
        {
            float line = y + side * Pitch + 76;
            var team = match.Teams[side];
            paint.Text(Painter.Number(team.Goals), x, line, 88, Palette.White, 0, Painter.Score);
            if (match.Teams[0].Kicks + match.Teams[1].Kicks > 0) paint.Text($"({Painter.Number(team.Penalties)})", x + 86, line - 4, 44, Palette.White with { A = .8f }, 0, Painter.Figures);
        }
        paint.Text(title, Screen.Left, y + 264, 25, Palette.White with { A = .85f }, 0, Painter.Name);
    }

    // The line of its time from end to end of the page, as a film has one, with every goal and card on it: those of the home side above, the others below.
    public static void Story(Painter paint, Fixture fixture, Match match, float y)
    {
        const float left = Screen.Left, right = Screen.Right, high = 8;
        // The whole match, and extra time if it is played.
        float whole = match.Period > 1 ? 120 : 90;
        float At(float minute) => left + (right - left) * Mathf.Clamp(minute / whole, 0, 1);
        paint.Box(left, y, right - left, high, Palette.Track, high / 2);
        paint.Box(left, y, Mathf.Max(At(match.Minute) - left, high), high, Palette.White, high / 2);
        paint.Box(At(45) - 1, y - 5, 2, high + 10, Palette.Dim);
        foreach (var (minute, team, kind) in fixture.Story)
        {
            float at = At(minute), off = y + high / 2 + (team == 0 ? -26 : 26);
            if (kind == FootballSim.Moment.Goal) paint.Crest(fixture.Club(team), at, off, .32f);
            else paint.Box(at - 6, off - 9, 12, 18, kind == FootballSim.Moment.Red ? Palette.Red : Palette.Yellow, 2);
        }
    }

    // Every figure in one row, each with the share of either club under it. The better one of two is bold.
    public static void Figures(Painter paint, Match match, Fixture fixture, float y)
    {
        const float between = 28, each = (Screen.Right - Screen.Left + between) / 7, w = each - between;
        for (int i = 0; i < Names.Length; i++)
        {
            var (home, away) = Figures(match, i);
            float x = Screen.Left + i * each;
            // Of fouls it is better to have few.
            bool few = i == Names.Length - 1, first = few ? home < away : home > away, second = few ? away < home : away > home;
            paint.Text(Names[i], x, y, 19, Palette.White with { A = .8f }, 0, Painter.Name);
            paint.Text(Painter.Number(home) + Unit(i), x, y + 44, 34, first || !second ? Palette.White : Palette.Dim, 0, first ? Painter.Score : Painter.Figures);
            paint.Text(Painter.Number(away) + Unit(i), x + w, y + 44, 34, second || !first ? Palette.White : Palette.Dim, -1, second ? Painter.Score : Painter.Figures);
            if (home + away == 0)
            {
                paint.Box(x, y + 60, w, 5, Palette.Track, 2);
                continue;
            }
            float share = (w - 4) * home / (home + away);
            if (home > 0) paint.Box(x, y + 60, Mathf.Max(share, 5), 5, fixture.Club(0).Light, 2);
            if (away > 0) paint.Box(x + share + 4, y + 60, w - share - 4, 5, fixture.Club(1).Light, 2);
        }
    }
}
