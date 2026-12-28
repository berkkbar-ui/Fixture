using Godot;
using FootballSim;
using System;

// What stands over the picture while the ball is in play: score and clock, radar, who is under control, tactics, and what the buttons do.
internal sealed partial class Hud
{
    // The clock, the two sides with their crests, and the score between them. After it what is added to the half, and a word about the state of play.
    private void ScoreBug()
    {
        int seconds = (int)(match.Minute * 60);
        if (seconds != clockSeconds)
        {
            clockSeconds = seconds;
            clock = $"{seconds / 60:00}:{seconds % 60:00}";
        }
        bool kicks = match.State == Phase.Shootout || match.Teams[0].Kicks + match.Teams[1].Kicks > 0;
        const float y = Upper, h = 48, line = y + 32, sign = 50, time = 84, block = 48, name = 58, middle = 92, sides = Rim + sign + time, score = sides + block + name, end = score + middle + name + block;
        paint.Box(Rim, y, end - Rim, h, Palette.Panel, Painter.Pill);
        paint.Mark(Rim + 14, y + 10, 28);
        paint.Text(kicks ? "Pens" : clock, Rim + sign, line, 21, Palette.Ink, time - 4, Painter.Figures);
        paint.Box(sides - .75f, y + 13, 1.5f, h - 26, Palette.Hair);
        for (int t = 0; t < 2; t++)
        {
            var club = fixture.Club(t);
            float word = t == 0 ? sides + block : score + middle;
            paint.Crest(club, t == 0 ? sides + block / 2 + 1 : end - block / 2 - 3, y + h / 2, .34f);
            paint.Text(club.Short, word, line, 22, Palette.Ink, name, Painter.Name);
            for (int i = 0; i < reds[t]; i++) paint.Box(word + 9 + i * 14, y + h + 4, 10, 14, Palette.Red, 2);
        }
        paint.Text(Painter.Number(known.Teams[0].Goals), score, y + 35, 31, Palette.Ink, middle / 2 - 4, Painter.Figures);
        paint.Text(Painter.Number(known.Teams[1].Goals), score + middle / 2 + 4, y + 35, 31, Palette.Ink, middle / 2 - 4, Painter.Figures);
        paint.Box(score + middle / 2 - 5, y + h / 2 - 1, 10, 3, Palette.Quiet, 1);

        float at = end + 10;
        if (!kicks && match.Added > 0 && match.Remaining <= match.Added)
        {
            int minutes = (int)Math.Ceiling(match.Added * 45.0 / (Fixture.HalfMinutes[fixture.Half] * 60 * 120));
            paint.Box(at, y, 60, h, Palette.Grass, Painter.Pill);
            paint.Text("+", at + 14, line, 21, Palette.White, 0, Painter.Figures);
            paint.Text(Painter.Number(minutes), at + 30, line, 21, Palette.White, 0, Painter.Figures);
            at += 70;
        }
        string? note = match.State switch
        {
            Phase.Penalty => "Penalty",
            Phase.Play when match.Advantage => "Advantage",
            _ => match.Period > 1 && !kicks ? "Extra time" : null
        };
        if (note != null)
        {
            float w = Painter.LabelWidth(note, 19) + 40;
            paint.Box(at, y, w, h, Palette.Panel, Painter.Pill);
            paint.Label(note, at, line, 19, Palette.Ink, w);
        }
        if (kicks) Shootout();
    }

    // Below the score, and below the red cards that hang on it.
    private float Under => Upper + 56 + (reds[0] + reds[1] > 0 ? 16 : 0);

    // The kicks from the spot: full for a goal, a cross for a miss, a ring for one still to come.
    private void Shootout()
    {
        for (int t = 0; t < 2; t++)
        {
            float y = Under + t * 40;
            const float w = 296;
            paint.Box(Rim, y, w, 36, Palette.Panel, Painter.Pill);
            paint.Dot(Rim + 20, y + 18, 6, fixture.Club(t).Shirt);
            paint.Text(fixture.Club(t).Short, Rim + 36, y + 25, 19, Palette.Ink, 0, Painter.Figures);
            var s = match.Teams[t];
            paint.Text(Painter.Number(s.Penalties), Rim + w - 44, y + 26, 21, Palette.Ink, 44, Painter.Figures);
            for (int i = 0; i < Math.Max(5, s.Kicks) && i < 7; i++)
            {
                float x = Rim + 104 + i * 22;
                if (i >= s.Kicks + (match.Taken(t) ? 1 : 0)) paint.Arc(x, y + 18, 6, 0, Mathf.Tau, Palette.Quiet, 1.5f);
                else if ((s.Converted >> i & 1) != 0) paint.Dot(x, y + 18, 7, Palette.Good);
                else for (int way = -1; way < 2; way += 2) paint.Line(x - 5, y + 18 - 5 * way, x + 5, y + 18 + 5 * way, Palette.Amber, 3);
            }
        }
    }

    // Every ten minutes or so, when the ball is out of play, one figure of the match under the score.
    private int fact, factAt;
    private float factMinute;
    private void Fact()
    {
        double age = (tape.Now - factAt + ahead) / 120.0;
        if (age > 4.5 && known.Minute - factMinute >= 10 && match.State is Phase.GoalKick or Phase.Corner or Phase.Throw or Phase.FreeKick && newsAge > 5)
        {
            (factAt, factMinute, fact, age) = (tape.Now, (float)known.Minute, (fact + 1) % Facts.Strips, 0);
        }
        if (age < 4.5) Facts.Strip(paint, fixture, known, fact, Rim, Under, Ease(age * 4) * Ease((4.5 - age) * 4));
    }

    // How much of the radar shows. It steps back while the ball is under it, as at a throw-in on the near side.
    private float radar = 1;

    private void Radar()
    {
        const float w = 232, h = 150, x = 800 - w / 2, y = 726, near = 40;
        // The corner of the board lies inside the picture when the screen is not 16:9.
        var at = paint.Board.GetViewport().GetCamera3D().UnprojectPosition(new(match.Ball.P.X, match.Ball.H, -match.Ball.P.Y)) - paint.Board.GetGlobalTransformWithCanvas().Origin;
        bool under = at.X > x - near && at.X < x + w + near && at.Y > y - near;
        radar = Mathf.MoveToward(radar, under ? .3f : 1, (float)paint.Board.GetProcessDeltaTime() * 3);
        Color Seen(Color color) => color with { A = color.A * radar };
        paint.Box(x - 12, y - 12, w + 24, h + 24, Seen(new(Palette.Ink, .42f)), Painter.Round);
        paint.Pitch(x, y, w, h, Seen(new(Palette.Paper, .55f)), 1.2f);
        for (int i = 0; i < 22; i++)
        {
            var p = match.Players[i];
            if (p.SentOff) continue;
            float px = x + w * (.5f + p.P.X / 105), py = y + h * (.5f - p.P.Y / 68);
            if (i == match.Selected[p.Team] && fixture.Ours(p.Team)) paint.Dot(px, py, 9, Seen(Palette.Markers[p.Team]));
            paint.Man(p.Team, px, py, 6, Seen(Palette.Paper));
            paint.Man(p.Team, px, py, 4.8f, Seen(p.Keeper ? fixture.Keeper(p.Team) : fixture.Club(p.Team).Shirt));
        }
        float bx = x + w * (.5f + match.Ball.P.X / 105), by = y + h * (.5f - match.Ball.P.Y / 68);
        paint.Dot(bx, by, 4.6f, Seen(Palette.Ink));
        paint.Dot(bx, by, 3.4f, Seen(Palette.White));
    }

    // Who is under control on each side: his number and name, and how fresh he is.
    private const float Foot = 822;
    private void PlayerBar(int t)
    {
        int id = match.Selected[t];
        var player = match.Players[id];
        var club = fixture.Club(t);
        const float h = 52, block = 44, inner = 4, bar = 5;
        string who = fixture.Player(id);
        float text = Painter.Width(who, 20, Painter.Name), w = Mathf.Max(270, block + text + 60 + (player.Bookings > 0 ? 24 : 0));
        bool left = t == 0;
        float x = left ? Rim : Edge - w, colour = left ? x + inner : Edge - inner - block;
        paint.Box(x, Foot, w, h, Palette.Panel, Painter.Pill);
        paint.Dot(colour + block / 2, Foot + h / 2, block / 2, player.Keeper ? fixture.Keeper(t) : club.Shirt);
        paint.Text(Painter.Number(fixture.Number(id)), colour, Foot + 34, 21, player.Keeper ? Palette.On(fixture.Keeper(t)) : club.Print, block, Painter.Figures);
        float from = left ? x + inner + block + 14 : Edge - inner - block - 14, length = w - block - inner - 38;
        paint.Text(who, from, Foot + 28, 20, Palette.Ink, left ? 0 : -1, Painter.Name);
        if (player.Bookings > 0) paint.Box(left ? from + text + 12 : from - text - 22, Foot + 13, 10, 15, Palette.Yellow, 2);
        // His breath, and behind it what is left of it for the match.
        paint.Box(left ? from : from - length, Foot + 37, length, bar, Palette.Rail, 2);
        Length(player.Fresh, Palette.Quiet);
        Length(player.Stamina, player.Stamina > .3f ? Palette.Ink : Palette.Amber);
        void Length(float share, Color color) => paint.Box(left ? from : from - length * share, Foot + 37, Mathf.Max(length * share, bar), bar, color, 2);
    }

    // Where the man under control stands, from whoever draws him.
    private readonly Vector3[] stands = new Vector3[2];
    public void Place(int t, Vector3 at) => stands[t] = at;

    // Over his head: how hard the kick will be that is being held, with marks where it begins to be a lot and too much. When he is outside the picture an arrow at its edge says where.
    private static readonly float[] Marks = [.6f, .82f];
    private void Over(int t)
    {
        const float wide = 84, high = 12, rim = 34;
        var camera = paint.Board.GetViewport().GetCamera3D();
        var corner = paint.Board.GetGlobalTransformWithCanvas().Origin;
        var size = paint.Board.GetViewportRect().Size;
        var head = stands[t] + Vector3.Up * 2.2f;
        bool behind = camera.IsPositionBehind(head), dead = director.Now != Director.View.Play;
        var at = camera.UnprojectPosition(head);
        bool away = !dead && (behind || at.X < 0 || at.X > size.X || at.Y < 0 || camera.UnprojectPosition(stands[t]).Y > size.Y);
        if (away)
        {
            var middle = size / 2;
            var way = ((behind ? middle * 2 - at : at) - middle).Normalized();
            float far = Mathf.Min((middle.X - rim) / Mathf.Max(Mathf.Abs(way.X), .001f), (middle.Y - rim) / Mathf.Max(Mathf.Abs(way.Y), .001f));
            at = middle + way * far;
            var edge = at - corner;
            paint.Dot(edge.X, edge.Y, 21, Palette.Panel);
            paint.Pointer(edge, way, 11, Palette.Ink);
            paint.Arc(edge.X, edge.Y, 21, 0, Mathf.Tau, Palette.Markers[t], 3);
        }
        float power = controls[t].Power;
        if (power <= 0) return;
        // Behind a dead ball he stands in the middle of the picture, and it lies below him.
        float x = dead ? 800 - wide : Mathf.Clamp(at.X, wide / 2 + 12, size.X - wide / 2 - 12) - corner.X - wide / 2, y = dead ? Foot + 24 : at.Y - corner.Y - (away ? 42 : 30), w = dead ? 2 * wide : wide;
        paint.Box(x, y, w, high, new(Palette.Ink, .72f), high / 2);
        paint.Box(x + 2, y + 2, Mathf.Max((w - 4) * power, high - 4), high - 4, power > .82f ? Palette.Hot : power > .6f ? Palette.Yellow : Palette.White, (high - 4) / 2);
        foreach (float mark in Marks) paint.Box(x + 2 + (w - 4) * mark - .75f, y + 2, 1.5f, high - 4, power > mark ? new(Palette.Ink, .55f) : new(Palette.White, .55f));
    }

    // The quick tactics on offer, laid out like the D-pad, or else the latest order.
    // For so many seconds an order is confirmed.
    private const float Said = 2.6f;
    private static readonly string[] Ways = ["D up", "D left", "D down", "D right"];
    private void Tactics(int t)
    {
        const float wide = 320;
        float x = t == 0 ? Rim : Edge - wide;
        if (controls[t].Offer is Call[] offer)
        {
            const float y = 626, h = 164;
            if (offer.Length == 0) { Bench(t); return; }
            paint.Box(x, y, wide, h, Palette.Panel, Painter.Round);
            for (int i = 0; i < 4; i++)
            {
                // Up, left, down, right, each with its key. What is in force stands white on grass. How bold the team is stands between the two ways to change it.
                float left = i switch { 1 => x, 3 => x + 160, _ => x + 80 }, line = y + (i switch { 0 => 28, 2 => 128, _ => 78 });
                if (offer[i] == Call.None)
                {
                    if (i == 0) paint.Text(Mentalities[match.Mentality(t) + Match.Boldest], x, line + 8, 18, Palette.Ink, wide, Painter.Name);
                    continue;
                }
                bool on = match.InForce(t, offer[i]);
                float word = Painter.Width(Name(offer[i]), 15) + 16;
                string way = Prompts.Of(Ways[i], controls[t]);
                paint.Key(way, left + 80 - Painter.KeyWidth(way) / 2, line - 6, Palette.Ink);
                if (on) paint.Box(left + 80 - word / 2, line + 12, word, 23, Palette.Grass, Painter.Pill);
                paint.Text(Name(offer[i]), left, line + 29, 15, on ? Palette.White : Palette.Ink, 160);
            }
            return;
        }
        float age = (tape.Now + ahead - told[t].At) / 120;
        if (age > Said) return;
        float open = Ease(age * 6) * Ease((Said - age) * 4);
        const float top = 768;
        if (open < .05f) return;
        paint.Box(x, top, wide * open, 40, Palette.Panel, Painter.Pill);
        if (open < .9f) return;
        paint.Text(told[t].Text, x + 16, top + 27, 18, Palette.Ink);
        for (int i = 0; i < Mentalities.Length; i++)
            paint.Box(x + wide - 100 + i * 17, top + 17, 13, 6, i <= told[t].Mentality + Match.Boldest ? Palette.Ink : Palette.Rail, 3);
    }

    // A tired man and who could replace him, on offer whenever the ball is out of play. The D-pad brings him on, without a menu.
    private void Offer()
    {
        for (int t = 0; t < 2; t++)
        {
            // An order that was just given stands in the same place, and so do the tactics on offer.
            if (controls[t].Offer != null || tape.Now - told[t].At < Said * 120) continue;
            if (!fixture.Ours(t) || !match.Halted || match.Fresher(t) is not (>= 0 and var id, var bench)) continue;
            Change(t, id, bench, "D down");
        }
    }

    // The substitute that the D-pad has just offered. The same way once more brings him on.
    private void Bench(int t)
    {
        if (match.Fresher(t) is (>= 0 and var id, var bench)) Change(t, id, bench, "D down");
    }

    private void Change(int t, int id, int bench, string button)
    {
        string text = $"{fixture.Named(t, match.Lineup(t).Bench[bench].Number)} for {fixture.Player(id)}", key = Prompts.Of(button, controls[t]);
        float w = Painter.HintWidth(key, text) + 36, x = t == 0 ? Rim : Edge - w;
        paint.Box(x, 768, w, 42, Palette.Panel, Painter.Pill);
        paint.Hint(key, text, x + 16, 789, Palette.Ink);
    }

    // What the buttons do while the ball is dead, for whoever has a say in it, and before the first kick of a match the ones that matter most.
    private void DeadBall()
    {
        int side = match.State is Phase.Penalty or Phase.Shootout ? match.PenaltyTeam : match.Last / 11;
        bool ours = fixture.Ours(side);
        var keys = match.State switch
        {
            _ when match is { Period: 0, Clock: 0 } => ours ? Guide.WithBall : Guide.Without,
            Phase.Penalty or Phase.Shootout => ours ? Guide.FromSpot : Guide.OnLine,
            Phase.Throw => ours ? Guide.ByLine : null,
            Phase.Corner or Phase.FreeKick or Phase.GoalKick => Free(),
            Phase.Play when match.Placed => match.Throwing ? ours ? Guide.ByLine : null : Free(),
            _ => null
        };
        if (keys == null) return;
        // As they are called on what this side has in its hands: one below the other at the upper right, the buttons under each other.
        var who = controls[ours ? side : 1 - side];
        const float line = 36, y = Upper + 92;
        float w = 0;
        for (int i = 0; i < keys.Length; i++) w = Mathf.Max(w, Painter.HintWidth(Prompts.Of(keys[i].Key, who), keys[i].What));
        paint.Box(Edge - w - 32, y, w + 32, keys.Length * line + 20, Palette.Panel, Painter.Round);
        for (int i = 0; i < keys.Length; i++) paint.Hint(Prompts.Of(keys[i].Key, who), keys[i].What, Edge - w - 16, y + 10 + (i + .5f) * line, Palette.Ink);

        (string Key, string What)[]? Free() => match.Shooting ? ours ? Guide.AtGoal : Guide.InWall : !ours ? null : match.Crossing ? Guide.IntoBox : match.Long ? Guide.FarOff : null;
    }

    private void Skip()
    {
        string button = controls[fixture.Seat].Gamepad ? "A" : Prompts.Typed + "Enter";
        float w = Painter.HintWidth(button, "Skip") + 36;
        paint.Box(Edge - w, 820, w, 44, Palette.Panel, Painter.Pill);
        paint.Hint(button, "Skip", Edge - w + 16, 842, Palette.Ink);
    }
}
