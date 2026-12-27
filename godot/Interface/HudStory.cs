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

    // Name and news slide in at the lower left for a few seconds.
    private void Caption()
    {
        float hold = news.Kind == FootballSim.Moment.Goal ? 6.5f : 4;
        if (newsAge < .35 || newsAge > hold) return;
        float open = Ease((newsAge - .35f) * 3) * Ease((hold - newsAge) * 3);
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
        Third(club, newsName, title, goal ? scoreline : minute, goal ? minute : "", card, goal ? 132 : 88, (low ? 860 : 716) - (goal ? 132 : 88), open);
    }

    // The lower third: the club, a name and what there is to say about it, and at the end the score or the minute.
    private void Third(Club club, string name, string title, string figure, string under, Color? card, float h, float y, float open)
    {
        if (open < .03f) return;
        bool large = h > 100;
        int size = large ? 46 : 29, small = large ? 21 : 18;
        float text = Mathf.Max(Painter.Width(name, size, Painter.Name), Painter.Width(title, small) + 24) + 48, end = large ? 168 : figure == "" ? 0 : 92, w = h + Mathf.Max(text, large ? 400 : 250) + end;
        // It grows out of the block with the crest.
        paint.Box(Rim, y, h + (w - h) * open, h, Palette.Panel, Painter.Round);
        paint.Box(Rim + 8, y + 8, h - 16, h - 16, club.Shirt, Painter.Corner);
        paint.Crest(club, Rim + h / 2, y + h / 2, h * .0061f);
        if (open < .92f) return;
        float left = Rim + h + 14, line = y + (large ? 43 : 68);
        if (card is Color color) paint.Box(left, line - 14, 11, 15, color, 2);
        paint.Text(title, left + (card == null ? 0 : 20), line, small, Palette.Ash);
        paint.Text(name, left - 1, y + (large ? 96 : 41), size, Palette.Chalk, 0, Painter.Name);
        if (end == 0) return;
        paint.Box(Rim + w - end, y + 8, end - 8, h - 16, Palette.Rail, Painter.Corner);
        paint.Text(figure, Rim + w - end, y + (large ? 74 : 53), large ? 40 : 25, Palette.Chalk, end - 8, Painter.Figures);
        if (under != "") paint.Text(under, Rim + w - end, y + 104, 19, Palette.Ash, end - 8, Painter.Figures);
    }

    // Who comes on and who goes off.
    private void Changes()
    {
        double age = (tape.Now - changedAt + ahead) / 120.0;
        if (age > ChangeShown || changes.Count == 0) return;
        const float w = 360, row = 66;
        float open = Ease(age * 4) * Ease((ChangeShown - age) * 4), h = row * changes.Count + (changes.Count - 1) * 7, y = 730 - h;
        if (open < .05f) return;
        for (int i = 0; i < changes.Count; i++)
        {
            var (team, on, off) = changes[i];
            float top = y + i * (row + 7);
            paint.Box(Rim, top, w * open, row, Palette.Panel, Painter.Corner);
            paint.Crest(fixture.Club(team), Rim + row / 2, top + row / 2, .42f);
            if (open < .9f) continue;
            paint.Icon(Icon.Up, Rim + row + 14, top + 22, 20, Palette.Grass);
            paint.Text(on, Rim + row + 32, top + 29, 20, Palette.Chalk);
            paint.Icon(Icon.Down, Rim + row + 14, top + 47, 20, Palette.Amber);
            paint.Text(off, Rim + row + 32, top + 53, 17, Palette.Ash);
        }
    }

    private void ReplayTag()
    {
        float w = Painter.Width("Replay", 20, Painter.Name) + 60;
        paint.Box(Edge - w, Upper, w, 42, Palette.Panel, Painter.Corner);
        paint.Icon(Icon.Again, Edge - w + 26, Upper + 21, 22, Palette.Grass);
        paint.Text("Replay", Edge - w + 44, Upper + 28, 20, Palette.Chalk, 0, Painter.Name);
        if (director.Scene is not Reel.Scene scene) return;
        // Whose moment it was: of a save the keeper's.
        int who = scene.What.Player, side = who / 11;
        Third(fixture.Club(side), fixture.Named(side, scene.Men[who]), fixture.Club(side).Name, scene.Minute, "", null, 88, 772, 1);
    }

    // One broad surface in the club's colour crosses the picture and hides the cut.
    private void Wipe()
    {
        float p = director.Wipe(ahead);
        if (p < 0) return;
        var club = fixture.Club(match.State == Phase.Goal ? match.ScoringTeam : 0);
        const float wide = 3000, rim = 60;
        float at = Mathf.Lerp(-wide - 300, 1900, Mathf.SmoothStep(0, 1, p));
        paint.Box(at, -300, wide, 1500, Palette.Coal, 260);
        paint.Box(at + rim, -300, wide - 2 * rim, 1500, club.Shirt, 220);
        paint.Crest(club, at + wide / 2, 450, 2.3f);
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
        const float half = 460, y = 634, h = 124, gap = 104;
        float wide = half * open;
        for (int side = 0; side < 2; side++)
        {
            var club = fixture.Club(side);
            float x = side == 0 ? 800 - gap / 2 - wide : 800 + gap / 2;
            paint.Box(x, y, wide, h, Palette.Panel, Painter.Round);
            if (open < .95f) continue;
            float middle = side == 0 ? x + 76 : x + wide - 76;
            paint.Crest(club, middle, y + h / 2, .86f);
            paint.Text(club.Name, side == 0 ? middle + 66 : middle - 66, y + 68, 42, Palette.Chalk, side == 0 ? 0 : -1, Painter.Name);
            paint.Stars(fixture.Teams[side].Rating, side == 0 ? middle + 76 : middle - 76 - 4 * 23.5f, y + 94, 10);
        }
        paint.Text("v", 800 - gap / 2, y + 74, 34, Palette.Chalk, gap, Painter.Name);
        if (open < .95f) return;
        string where = $"Kick Off Cup, {fixture.Club(0).Name} Park";
        float w = Painter.Width(where, 19) + 44;
        paint.Box(800 - w / 2, y + h + 14, w, 38, Palette.Panel, Painter.Corner);
        paint.Text(where, 800 - w / 2, y + h + 39, 19, Palette.Ash, w);
    }

    private void LineUp(int team, float open)
    {
        if (open <= 0) return;
        var club = fixture.Club(team);
        var side = fixture.Teams[team];
        const float x = 120, y = 584, h = 252, head = 300, w = 1360, field = 380;
        paint.Box(x, y, head + (w - head) * open, h, Palette.Panel, Painter.Round);
        paint.Crest(club, x + 72, y + 74, .84f);
        paint.Text(club.Name, x + 28, y + 172, 40, Palette.Chalk, 0, Painter.Name);
        paint.Text($"{Fixture.Shapes[(int)side.Shape]}, overall {side.Rating}", x + 29, y + 206, 19, Palette.Ash);
        if (open < .94f) return;
        int captain = fixture.Captain(team);
        for (int i = 0; i < 11; i++)
        {
            float left = x + head + 16 + i / 4 * 218, top = y + 52 + i % 4 * 52;
            paint.Text(Painter.Number(side.Players[i].Number), left, top + 6, 23, Palette.Ash, 36, Painter.Figures);
            string name = fixture.Player(team * 11 + i);
            paint.Text(name, left + 48, top, 19, Palette.Chalk);
            if (team * 11 + i == captain) paint.Text("C", left + 56 + Painter.Width(name, 19), top, 16, Palette.Grass, 0, Painter.Name);
            paint.Text(side.Position(i).ToString(), left + 48, top + 18, 14, Palette.Ash);
        }
        // The formation, attacking to the right.
        paint.Formation(fixture, team, x + w - field - 14, y + 16, field - 20, h - 32);
    }
}
