using Godot;
using FootballSim;
using System;
using System.Collections.Generic;

// A team as it is chosen: its crest and name, how good it and its lines are, its formation and the way to its players. shown: the match and the side in
// it that the card is about. mine: which of the player's own two teams its rows change.
internal sealed class TeamCard(Menu menu, Func<(Fixture Match, int Side)> shown, float x, string prefix, int mine)
{
    public const float Width = 384, Height = 520;
    // The part with the crest and the name, on which another club is chosen, and the rows below it.
    private const float Y = 148, Inner = 12, Wide = Width - 2 * Inner, From = Y + 50, Block = 262, Line = 52, Low = Y + Height - Inner - Line;
    private Row club = null!;

    public void Build(List<Row> rows)
    {
        var fixture = menu.Fixture;
        string Name(string what) => prefix == "" ? char.ToUpperInvariant(what[0]) + what[1..] : $"{prefix} {what}";
        rows.Add(club = new(new(x + Inner, From, Wide, Block), Name("club"), Look.Bare, null, new(Club.All.Length, i => Club.All[i].Name, () => fixture.Teams[mine].Club, i =>
        {
            // Two teams at one machine are two clubs, so whoever takes the other one's gives him his own. Friends online may both play for the same one.
            if (prefix != "" && i == fixture.Teams[1 - mine].Club) fixture.Send(1 - mine, fixture.Teams[mine]);
            fixture.Send(mine, fixture.Known(i));
            menu.Changed();
        })));
        rows.Add(new(new(x + Inner, Low - Line, Wide, Line), Name("formation"), Look.Line, null, new(Fixture.Shapes.Length, i => Fixture.Shapes[i], () => (int)fixture.Teams[mine].Shape, i =>
        {
            fixture.Send(mine, fixture.Teams[mine].In((Shape)i));
            menu.Changed();
        })));
        rows.Add(new(new(x + Inner, Low, Wide, Line), Name("team"), Look.Button, () => menu.Squad(mine)));
    }

    // player: who has this team. decided: whether he is ready or still changing it, where that matters.
    public void Behind(string player, bool? decided = null)
    {
        var paint = menu.Paint;
        paint.Glass(new(x, Y, Width, Height), Painter.Round);
        string first = prefix != "" ? prefix : player, second = prefix != "" ? player : decided switch { true => "Ready", false => "Editing", _ => "" };
        paint.Label(first, x + 24, Y + 34, 17, Palette.Ink);
        paint.Text(second, x + Width - 24, Y + 35, 18, decided == true ? Palette.Good : Palette.Quiet, -1);
        if (decided == true) paint.Tick(x + Width - 44 - Painter.Width("Ready", 18), Y + 29, 7, Palette.Good);
    }

    // The crest and the figures. free: whether the team can be changed here.
    public void Over(bool free = true)
    {
        var (paint, (match, team)) = (menu.Paint, shown());
        var (side, wears) = (match.Teams[team], match.Club(team));
        float middle = x + Width / 2;
        bool on = free && menu.On(club);
        if (on) paint.Surface(new(x + Inner, From, Wide, Block), Painter.Corner, Palette.Inlay);
        if (free) paint.Choices(x + Width - Inner - 24, From + 26, 8, on ? Palette.Ink : Palette.Quiet);
        paint.Crest(wears, middle, From + 88, 1.16f);
        paint.Text(wears.Name, x, From + 202, 38, Palette.Ink, Width, Painter.Name);
        const float star = 11;
        paint.Stars(side.Rating, middle - 2 * star * 2.35f, From + 232, star);
        var (attack, centre, defence) = Lines(side);
        ReadOnlySpan<(string Name, int Value)> parts = [("Overall", side.Rating), ("Attack", attack), ("Midfield", centre), ("Defence", defence)];
        const float wide = Wide / 4;
        for (int i = 0; i < parts.Length; i++)
        {
            float left = x + Inner + i * wide, line = From + Block;
            paint.Text(Painter.Number(parts[i].Value), left, line + 36, 30, Palette.Ink, wide, Painter.Figures);
            paint.Label(parts[i].Name, left, line + 60, 14, Palette.Quiet, wide);
        }
        if (free) return;
        paint.Box(x + Inner, Low, Wide, Line, Palette.Inlay, Painter.Corner);
        paint.Text("Formation", x + Inner + 20, Low + Line / 2 + 7, 19, Palette.Quiet);
        paint.Text(Fixture.Shapes[(int)side.Shape], x + Width - Inner - 20, Low + Line / 2 + 7, 19, Palette.Ink, -1);
    }

    // How good the parts of a team are on average.
    private static (int Attack, int Centre, int Defence) Lines(Lineup side)
    {
        Span<int> sum = stackalloc int[3], count = stackalloc int[3];
        for (int i = 0; i < 11; i++)
        {
            int part = Positions.Line(side.Position(i)) switch { FootballSim.Line.Striker or FootballSim.Line.Wide => 0, FootballSim.Line.Middle => 1, _ => 2 };
            sum[part] += side.Overall(i);
            count[part]++;
        }
        return (Mean(sum[0], count[0]), Mean(sum[1], count[1]), Mean(sum[2], count[2]));

        static int Mean(int sum, int count) => count == 0 ? 0 : (2 * sum + count) / (2 * count);
    }
}
