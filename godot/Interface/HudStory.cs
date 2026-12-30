using Godot;
using FootballSim;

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
        Third(club, newsName, title, goal ? scoreline : minute, goal ? minute : "", card, goal, open);
    }

    // The lower third: the crest, from which a rule in the colour of the club runs on, the name over it and what there is to say about it below, and at the end the score or the minute.
    private void Third(Club club, string name, string title, string figure, string under, Color? card, bool large, float open)
    {
        paint.Fade = open;
        Below();
        int size = large ? 62 : 44;
        float left = Rim + 24, crest = large ? 1.02f : .74f, wide = 57 * crest, rule = large ? 796 : 804, text = left + 2 * wide + 22;
        float w = Mathf.Max(Painter.Width(name, size, Painter.Title), Painter.Width(title, 22) + 60) + 40, end = figure == "" ? 0 : Painter.Width(figure, size, Painter.Score) + 30;
        paint.Crest(club, left + wide, rule - (large ? 14 : 8), crest);
        paint.Text(name, text, rule - 16, size, Palette.White, 0, Painter.Title);
        if (figure != "") paint.Text(figure, text + w + end, rule - 16, size, Palette.White, -1, Painter.Score);
        // It runs out from the crest as the name comes.
        Accent(club, text, rule, (w + end) * open);
        if (card is Color color) paint.Box(text, rule + 14, 13, 18, color, 2);
        paint.Text(title, text + (card == null ? 0 : 24), rule + 31, 22, Palette.White with { A = .8f }, 0, Painter.Name);
        if (under != "") paint.Text(under, text + w + end, rule + 31, 22, Palette.White with { A = .8f }, -1, Painter.Name);
        paint.Fade = 1;
    }

    // Who comes on and who goes off.
    private void Changes()
    {
        double age = (tape.Now - changedAt + ahead) / 120.0;
        if (age > ChangeShown || changes.Count == 0) return;
        const float row = 62;
        paint.Fade = Ease(age * 5) * Ease((ChangeShown - age) * 5);
        Below();
        for (int i = 0; i < changes.Count; i++)
        {
            var (team, on, off) = changes[i];
            var club = fixture.Club(team);
            float line = 826 - (changes.Count - 1 - i) * row, x = Rim + 24;
            paint.Crest(club, x + 24, line - 12, .42f);
            paint.Icon(Icon.Up, x + 74, line - 9, 22, Palette.Plus);
            paint.Text(on, x + 94, line, 30, Palette.White, 0, Painter.Title);
            float next = x + 94 + Painter.Width(on, 30, Painter.Title) + 34;
            paint.Icon(Icon.Down, next, line - 9, 20, Palette.Alert);
            paint.Text(off, next + 20, line, 22, Palette.White with { A = .8f }, 0, Painter.Name);
            Accent(club, x + 62, line + 13, next + 20 + Painter.Width(off, 22, Painter.Name) - x - 62);
        }
        paint.Fade = 1;
    }

    private void ReplayTag()
    {
        paint.Dusk(new(Painter.All.Position.X, 0, Painter.All.Size.X, 150), .5f, .5f, 0, 0);
        paint.Dusk(new(Painter.All.Position, new(Painter.All.Size.X, -Painter.All.Position.Y)), .5f, .5f, .5f, .5f);
        paint.Text("Replay", Edge, Upper + 28, 22, Palette.White, -1, Painter.Name);
        paint.Icon(Icon.Again, Edge - Painter.Width("Replay", 22, Painter.Name) - 22, Upper + 20, 21, Palette.White);
        corner = Upper + 56;
        if (director.Scene is not Reel.Scene scene) return;
        // Whose moment it was: of a save the keeper's.
        int who = scene.What.Player, side = who / 11;
        Third(fixture.Club(side), fixture.Named(side, scene.Men[who]), fixture.Club(side).Name, scene.Minute, "", null, false, 1);
    }

    // The picture sinks into one colour and comes up again, and the cut is hidden while it is gone. After a goal that is the colour of the club that scored, with its crest in the middle, and
    // otherwise the night with the mark of the game.
    private void Wipe()
    {
        float p = director.Wipe(ahead);
        if (p < 0) return;
        const float shut = .36f;
        bool goal = match.State == Phase.Goal;
        paint.Fade = Ease(Mathf.Min(p, 1 - p) / shut);
        var ground = goal ? fixture.Club(match.ScoringTeam).Shirt : Palette.Night;
        paint.Fall(ground, ground);
        if (goal) paint.Crest(fixture.Club(match.ScoringTeam), 800, 450, 2.4f);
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
        const float y = 726;
        paint.Fade = open;
        Below(430);
        for (int side = 0; side < 2; side++)
        {
            var club = fixture.Club(side);
            float way = side == 0 ? -1 : 1, near = 800 + way * 150;
            paint.Crest(club, 800 + way * 470, y - 100, 1.3f);
            paint.Text(club.Name, near, y - 14, 58, Palette.White, side == 0 ? -1 : 0, Painter.Title);
            Accent(club, side == 0 ? near - 470 : near, y + 8, 470);
            paint.Text($"Since {club.Founded}", near, y + 42, 20, Palette.White with { A = .8f }, side == 0 ? -1 : 0, Painter.Name);
        }
        paint.Text(Stadium.HourNames[fixture.Hour], 660, y - 16, 26, Palette.White, 280, Painter.Name);
        paint.Text(fixture.Club(0).Ground, 640, y + 42, 20, Palette.White with { A = .8f }, 320, Painter.Name);
        paint.Fade = 1;
    }

    private void LineUp(int team, float open)
    {
        if (open <= 0) return;
        var club = fixture.Club(team);
        var side = fixture.Teams[team];
        const float x = Rim + 24, y = 560, field = 380, w = Edge - 24 - x;
        paint.Fade = open;
        Below(330);
        paint.Crest(club, x + 58, y - 20, 1.02f);
        paint.Text(club.Name, x + 138, y - 4, 58, Palette.White, 0, Painter.Title);
        paint.Text($"{Fixture.Shapes[(int)side.Shape]},  overall {side.Rating}", x + w - field - 40, y - 6, 22, Palette.White with { A = .8f }, -1, Painter.Name);
        Accent(club, x + 138, y + 16, w - field - 40 - 138);
        int captain = fixture.Captain(team);
        for (int i = 0; i < 11; i++)
        {
            float left = x + 138 + i / 4 * 278, top = y + 66 + i % 4 * 56;
            paint.Text(Painter.Number(side.Players[i].Number), left, top + 6, 27, Palette.White with { A = .8f }, 40, Painter.Figures);
            string name = fixture.Player(team * 11 + i);
            paint.Text(name, left + 54, top, 23, Palette.White, 0, Painter.Name);
            if (team * 11 + i == captain) paint.Text("C", left + 64 + Painter.Width(name, 23, Painter.Name), top, 17, Palette.White with { A = .8f }, 0, Painter.Name);
            paint.Text(side.Position(i).ToString(), left + 54, top + 21, 15, Palette.White with { A = .8f });
        }
        // The formation, attacking to the right.
        paint.Formation(fixture, team, x + w - field, y - 60, field, 262);
        paint.Fade = 1;
    }
}
