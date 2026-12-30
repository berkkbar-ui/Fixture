using Godot;
using FootballSim;
using System;

// What the graphics tell: goals, cards and changes, whose moment a replay shows, the wipe before it, and the teams before the match.
internal sealed partial class Hud
{
    // What a goal means: how many the scorer has now, or what it does to the match.
    private readonly int[] goals = new int[22];
    private string headline = "";
    private string Headline(Incident e)
    {
        int side = known.ScoringTeam, lead = known.Teams[side].Goals - known.Teams[1 - side].Goals;
        if (e.Player / 11 != side) return "Own goal";
        int mine = ++goals[e.Player];
        return mine == 3 ? "Hat-trick" : mine > 3 ? $"{mine} goals today" : lead == 0 ? "Equaliser" : lead == 1 && known.Minute >= 80 ? "Late goal" : mine == 2 ? "Second goal today" : "Goal";
    }

    // Name and news stand at the lower left for a few seconds.
    private void Caption()
    {
        float hold = news.Kind == FootballSim.Moment.Goal ? 6.5f : 4;
        if (newsAge < .35 || newsAge > hold) return;
        float open = Ease((newsAge - .35f) * 5) * Ease((hold - newsAge) * 5);
        bool goal = news.Kind == FootballSim.Moment.Goal;
        var club = fixture.Club(goal ? known.ScoringTeam : news.Player / 11);
        string title = news.Kind switch
        {
            FootballSim.Moment.Goal => headline,
            FootballSim.Moment.Yellow => "Yellow card",
            FootballSim.Moment.Red => "Red card",
            FootballSim.Moment.Penalty => "Penalty",
            _ => "Offside"
        };
        Color? card = news.Kind switch { FootballSim.Moment.Yellow => Palette.Yellow, FootballSim.Moment.Red => Palette.Red, _ => null };
        // As low as it can be, above the names when those are shown.
        bool low = director.Now != Director.View.Play || match.State == Phase.Goal;
        Third(club, newsName, title, goal ? scoreline : minute, goal ? minute : "", card, goal ? 116 : 84, (low ? 860 : 742) - (goal ? 116 : 84), open);
    }

    // The lower third: the club, a name and what there is to say about it, and at the end the score or the minute.
    private void Third(Club club, string name, string title, string figure, string under, Color? card, float h, float y, float open)
    {
        bool large = h > 100;
        int size = large ? 34 : 25, small = large ? 19 : 16;
        float text = Mathf.Max(Painter.Width(name, size, Painter.Name), Painter.Width(title, small) + 24) + 44, end = large ? 150 : figure == "" ? 0 : 88, w = h + Mathf.Max(text, large ? 330 : 230) + end;
        paint.Fade = open;
        Plate(Rim, y, w, h, club);
        paint.Crest(club, Rim + h / 2 + 4, y + h / 2, h * .0064f);
        float left = Rim + h + 14, line = y + (large ? 46 : 34);
        if (card is Color color) paint.Box(left, line - 13, 10, 14, color, 2);
        paint.Text(title, left + (card == null ? 0 : 19), line, small, Palette.Dim);
        paint.Text(name, left - 1, y + (large ? 86 : 63), size, Palette.White, 0, Painter.Name);
        if (end > 0) paint.Text(figure, Rim + w - 24, y + (under != "" ? 60 : h / 2 + 9), large ? 38 : 25, Palette.White, -1, Painter.Figures);
        if (under != "") paint.Text(under, Rim + w - 24, y + 88, 18, Palette.Dim, -1, Painter.Figures);
        paint.Fade = 1;
    }

    // Who comes on and who goes off.
    private void Changes()
    {
        double age = (tape.Now - changedAt + ahead) / 120.0;
        if (age > ChangeShown || changes.Count == 0) return;
        const float w = 360, row = 72;
        float h = row * changes.Count + (changes.Count - 1) * 8, y = 742 - h;
        paint.Fade = Ease(age * 5) * Ease((ChangeShown - age) * 5);
        for (int i = 0; i < changes.Count; i++)
        {
            var (team, on, off) = changes[i];
            float top = y + i * (row + 8);
            Plate(Rim, top, w, row, fixture.Club(team));
            paint.Crest(fixture.Club(team), Rim + row / 2 + 4, top + row / 2, .44f);
            paint.Icon(Icon.Up, Rim + row + 24, top + 24, 18, Palette.Plus);
            paint.Text(on, Rim + row + 42, top + 31, 20, Palette.White, 0, Painter.Name);
            paint.Icon(Icon.Down, Rim + row + 24, top + 49, 18, Palette.Alert);
            paint.Text(off, Rim + row + 42, top + 55, 17, Palette.Dim);
        }
        paint.Fade = 1;
    }

    private void ReplayTag()
    {
        float w = Painter.LabelWidth("Replay", 19) + 74;
        Plate(Edge - w, Upper, w, 48);
        paint.Icon(Icon.Again, Edge - w + 32, Upper + 24, 20, Palette.White);
        paint.Label("Replay", Edge - w + 52, Upper + 31, 19, Palette.White);
        corner = Upper + 56;
        if (director.Scene is not Reel.Scene scene) return;
        // Whose moment it was: of a save the keeper's.
        int who = scene.What.Player, side = who / 11;
        Third(fixture.Club(side), fixture.Named(side, scene.Men[who]), fixture.Club(side).Name, scene.Minute, "", null, 84, 776, 1);
    }

    // The picture sinks into the night, lit by the two teams, and comes up again, and the cut is hidden while it is gone. After a goal the light is that of the club
    // that scored, with its crest in the middle, and otherwise the mark of the game stands there.
    private void Wipe()
    {
        float p = director.Wipe(ahead);
        if (p < 0) return;
        const float shut = .36f;
        bool goal = match.State == Phase.Goal;
        var (left, right) = goal ? (match.ScoringTeam, match.ScoringTeam) : (0, 1);
        paint.Fade = Ease(Mathf.Min(p, 1 - p) / shut);
        paint.Dawn(Palette.Glow(fixture.Club(left).Light, .1f), Palette.Glow(fixture.Club(right).Light, .1f));
        if (goal) paint.Crest(fixture.Club(match.ScoringTeam), 800, 450, 1.9f);
        else paint.Mark(800 - 60, 450 - 60, 120, Palette.White);
        paint.Fade = 1;
    }

    // Titles over the scenes before the match.
    private void Intro()
    {
        float t = IntroTime;
        Skip();
        if (t < Parade.Flyover)
        {
            Versus(Ease(t * 1.6 - .5) * Ease((Parade.Flyover - t) * 3));
            return;
        }
        t -= Parade.Flyover + Parade.Walkout;
        if (t < 0) return;
        int team = t < Parade.Line ? 0 : 1;
        if (team == 1) t -= Parade.Line;
        LineUp(team, Ease(t * 2 - .3) * Ease((Parade.Line - t) * 3));
    }

    // Who plays whom, and where.
    private void Versus(float open)
    {
        if (open <= 0) return;
        const float half = 540, y = 640, h = 148;
        paint.Fade = open;
        Plate(800 - half, y, 2 * half, h, fixture.Club(0), fixture.Club(1));
        for (int side = 0; side < 2; side++)
        {
            var club = fixture.Club(side);
            float middle = side == 0 ? 800 - half + 88 : 800 + half - 88;
            paint.Crest(club, middle, y + h / 2, .92f);
            paint.Text(club.Full, side == 0 ? middle + 74 : middle - 74, y + 72, 32, Palette.White, side == 0 ? 0 : -1, Painter.Name);
            paint.Text($"Since {club.Founded}", side == 0 ? middle + 75 : middle - 75, y + 102, 19, Palette.Dim, side == 0 ? 0 : -1);
        }
        paint.Text(Stadium.HourNames[fixture.Hour], 700, y + 72, 25, Palette.White, 200, Painter.Name);
        paint.Text(fixture.Club(0).Ground, 700, y + 102, 17, Palette.Dim, 200);
        paint.Fade = 1;
    }

    private void LineUp(int team, float open)
    {
        if (open <= 0) return;
        var club = fixture.Club(team);
        var side = fixture.Teams[team];
        const float x = 120, y = 552, h = 252, head = 300, w = 1360, field = 380;
        paint.Fade = open;
        Plate(x, y, w, h, club);
        paint.Crest(club, x + 74, y + 76, .84f);
        paint.Text(club.Name, x + 30, y + 170, 36, Palette.White, 0, Painter.Name);
        paint.Text($"{Fixture.Shapes[(int)side.Shape]}, overall {side.Rating}", x + 31, y + 202, 19, Palette.Dim);
        int captain = fixture.Captain(team);
        for (int i = 0; i < 11; i++)
        {
            float left = x + head + 16 + i / 4 * 218, top = y + 52 + i % 4 * 52;
            paint.Text(Painter.Number(side.Players[i].Number), left, top + 6, 23, Palette.Dim, 36, Painter.Figures);
            string name = fixture.Player(team * 11 + i);
            paint.Text(name, left + 48, top, 19, Palette.White);
            if (team * 11 + i == captain) paint.Text("C", left + 56 + Painter.Width(name, 19), top, 16, Palette.Dim, 0, Painter.Name);
            paint.Text(side.Position(i).ToString(), left + 48, top + 18, 14, Palette.Dim);
        }
        // The formation, attacking to the right.
        paint.Formation(fixture, team, x + w - field - 14, y + 16, field - 20, h - 32);
        paint.Fade = 1;
    }
}
