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

    // What has happened in a match: who plays whom and how it stands, and the line of its time with goals and cards on it, as a film has one. y: of the names.
    public static void Story(Painter paint, Fixture fixture, Match match, string title, float y)
    {
        const float left = Screen.Left, right = Screen.Right, high = 8;
        float x = left - 3, line = y + 62;
        for (int t = 0; t < 2; t++)
        {
            var club = fixture.Club(t);
            string goals = Painter.Number(match.Teams[t].Goals);
            if (t == 1)
            {
                paint.Text(goals, x, y, 72, Palette.White, 0, Painter.Score);
                x += Painter.Width(goals, 72, Painter.Score) + 34;
            }
            float w = Painter.Width(club.Name, 60, Painter.Title);
            paint.Text(club.Name, x, y - 2, 60, Palette.White, 0, Painter.Title);
            paint.Box(x + 3, y + 14, w - 4, 5, club.Light, 2);
            x += w + 34;
            if (t == 1) continue;
            paint.Text(goals, x, y, 72, Palette.White, 0, Painter.Score);
            x += Painter.Width(goals, 72, Painter.Score) + 20;
            paint.Box(x, y - 26, 22, 6, Palette.White, 3);
            x += 42;
        }
        if (match.Teams[0].Kicks + match.Teams[1].Kicks > 0) title += $", {match.Teams[0].Penalties} - {match.Teams[1].Penalties} on penalties";
        paint.Text(title, right, y - 2, 27, Palette.White, -1, Painter.Name);
        // The whole match, and extra time if it is played.
        float whole = match.Period > 1 ? 120 : 90;
        float At(float minute) => left + (right - left) * Mathf.Clamp(minute / whole, 0, 1);
        paint.Box(left, line, right - left, high, Palette.Track, high / 2);
        paint.Box(left, line, Mathf.Max(At(match.Minute) - left, high), high, Palette.White, high / 2);
        paint.Box(At(45) - 1, line - 4, 2, high + 8, Palette.Dim);
        foreach (var (minute, team, kind) in fixture.Story)
        {
            float at = At(minute);
            if (kind == FootballSim.Moment.Goal) paint.Crest(fixture.Club(team), at, line + high / 2, .3f);
            else paint.Box(at - 5, line + high / 2 - 8, 10, 16, kind == FootballSim.Moment.Red ? Palette.Red : Palette.Yellow, 2);
        }
    }

    // Every figure on one line. The better one of two is bold.
    public static void Figures(Painter paint, Match match, float y)
    {
        const float each = (Screen.Right - Screen.Left) / 7;
        for (int i = 0; i < Names.Length; i++)
        {
            var (home, away) = Figures(match, i);
            float x = Screen.Left + i * each;
            // Of fouls it is better to have few.
            bool few = i == Names.Length - 1, first = few ? home < away : home > away, second = few ? away < home : away > home;
            string one = Painter.Number(home), two = Painter.Number(away) + Unit(i);
            var (bold, plain) = (Painter.Score, Painter.Figures);
            paint.Text(one, x, y, 30, first || !second ? Palette.White : Palette.Dim, 0, first ? bold : plain);
            float w = Painter.Width(one, 30, first ? bold : plain);
            paint.Text(":", x + w + 7, y - 2, 28, Palette.Dim);
            paint.Text(two, x + w + 22, y, 30, second || !first ? Palette.White : Palette.Dim, 0, second ? bold : plain);
            paint.Text(Names[i], x, y + 28, 19, Palette.Dim);
        }
    }
}
