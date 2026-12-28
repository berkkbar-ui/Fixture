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
        int size = large ? 48 : 29, small = large ? 20 : 15;
        var face = large ? Painter.Title : Painter.Name;
        float text = Mathf.Max(Painter.Width(name, size, face), Painter.LabelWidth(title, small) + 24) + 48, end = large ? 168 : figure == "" ? 0 : 92, w = h + Mathf.Max(text, large ? 400 : 250) + end;
        // It grows out of the block with the crest.
        paint.Box(Rim, y, h + (w - h) * open, h, Palette.Panel, Painter.Round);
        paint.Box(Rim + 8, y + 8, h - 16, h - 16, club.Shirt, Painter.Corner);
        paint.Crest(club, Rim + h / 2, y + h / 2, h * .0061f);
        if (open < .92f) return;
        float left = Rim + h + 14, line = y + (large ? 43 : 68);
        if (card is Color color) paint.Box(left, line - 14, 11, 15, color, 2);
        paint.Label(title, left + (card == null ? 0 : 20), line, small, Palette.Quiet);
        paint.Text(name, left - 1, y + (large ? 98 : 41), size, Palette.Ink, 0, face);
        if (end == 0) return;
        paint.Box(Rim + w - end, y + 8, end - 8, h - 16, Palette.Rail, Painter.Corner);
        paint.Text(figure, Rim + w - end, y + (large ? 74 : 53), large ? 40 : 25, Palette.Ink, end - 8, Painter.Figures);
        if (under != "") paint.Text(under, Rim + w - end, y + 104, 19, Palette.Quiet, end - 8, Painter.Figures);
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
            paint.Icon(Icon.Up, Rim + row + 14, top + 22, 20, Palette.Good);
            paint.Text(on, Rim + row + 32, top + 29, 20, Palette.Ink);
            paint.Icon(Icon.Down, Rim + row + 14, top + 47, 20, Palette.Amber);
            paint.Text(off, Rim + row + 32, top + 53, 17, Palette.Quiet);
        }
    }

    private void ReplayTag()
    {
        float w = Painter.LabelWidth("Replay", 19) + 72;
        paint.Box(Edge - w, Upper, w, 44, Palette.Panel, Painter.Corner);
        paint.Mark(Edge - w + 12, Upper + 9, 26);
        paint.Label("Replay", Edge - w + 54, Upper + 29, 19, Palette.Ink);
        if (director.Scene is not Reel.Scene scene) return;
        // Whose moment it was: of a save the keeper's.
        int who = scene.What.Player, side = who / 11;
        Third(fixture.Club(side), fixture.Named(side, scene.Men[who]), fixture.Club(side).Name, scene.Minute, "", null, 88, 772, 1);
    }

    // The two halves of a pitch come from both sides, meet at the halfway line and part again, and the cut is hidden while they are shut. After a goal they
    // are in the colour of the club, and its crest stands on the spot.
    private void Wipe()
    {
        float p = director.Wipe(ahead);
        if (p < 0) return;
        const float middle = 800, reach = 1700, chalk = 7, shut = .36f, circle = 210, strip = 200;
        float open = reach * (1 - Ease(Mathf.Min(p, 1 - p) / shut));
        bool goal = match.State == Phase.Goal;
        for (int side = 0; side < 2; side++)
        {
            float inner = middle + (side == 0 ? -open : open);
            paint.Box(side == 0 ? inner - reach : inner, -300, reach, 1500, goal ? fixture.Club(match.ScoringTeam).Shirt : Palette.Turf);
            for (int i = 1; !goal && i * strip < reach; i += 2) paint.Box(side == 0 ? inner - (i + 1) * strip : inner + i * strip, -300, strip, 1500, Palette.Mown);
            paint.Box(side == 0 ? inner - chalk : inner, -300, chalk, 1500, Colors.White);
            float up = side == 0 ? MathF.PI / 2 : -MathF.PI / 2;
            paint.Arc(inner, 450, circle, up + .015f, up + MathF.PI - .015f, Colors.White, 2 * chalk);
        }
        if (!goal && open < 1) paint.Dot(middle, 450, 24, Colors.White);
        if (goal && open < 1) paint.Crest(fixture.Club(match.ScoringTeam), middle, 450, 2.3f);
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
            paint.Text(club.Name, side == 0 ? middle + 66 : middle - 66, y + 70, 40, Palette.Ink, side == 0 ? 0 : -1, Painter.Title);
            paint.Stars(fixture.Teams[side].Rating, side == 0 ? middle + 76 : middle - 76 - 4 * 23.5f, y + 94, 10);
        }
        paint.Text("v", 800 - gap / 2, y + 74, 34, Palette.Ink, gap, Painter.Name);
        if (open < .95f) return;
        string where = $"{fixture.Club(0).Name} Park";
        float w = Painter.LabelWidth(where, 18) + 48, left = 800 - w / 2;
        paint.Box(left, y + h + 14, w, 40, Palette.Panel, Painter.Corner);
        paint.Label(where, left, y + h + 40, 18, Palette.Ink, w);
    }

    private void LineUp(int team, float open)
    {
        if (open <= 0) return;
        var club = fixture.Club(team);
        var side = fixture.Teams[team];
        const float x = 120, y = 552, h = 252, head = 300, w = 1360, field = 380;
        paint.Box(x, y, head + (w - head) * open, h, Palette.Panel, Painter.Round);
        paint.Crest(club, x + 72, y + 74, .84f);
        paint.Text(club.Name, x + 28, y + 172, 40, Palette.Ink, 0, Painter.Title);
        paint.Text($"{Fixture.Shapes[(int)side.Shape]}, overall {side.Rating}", x + 29, y + 206, 19, Palette.Quiet);
        if (open < .94f) return;
        int captain = fixture.Captain(team);
        for (int i = 0; i < 11; i++)
        {
            float left = x + head + 16 + i / 4 * 218, top = y + 52 + i % 4 * 52;
            paint.Text(Painter.Number(side.Players[i].Number), left, top + 6, 23, Palette.Quiet, 36, Painter.Figures);
            string name = fixture.Player(team * 11 + i);
            paint.Text(name, left + 48, top, 19, Palette.Ink);
            if (team * 11 + i == captain) paint.Text("C", left + 56 + Painter.Width(name, 19), top, 16, Palette.Quiet, 0, Painter.Name);
            paint.Text(side.Position(i).ToString(), left + 48, top + 18, 14, Palette.Quiet);
        }
        // The formation, attacking to the right.
        paint.Formation(fixture, team, x + w - field - 14, y + 16, field - 20, h - 32);
    }
}
