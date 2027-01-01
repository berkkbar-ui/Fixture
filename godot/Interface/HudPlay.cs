using Godot;
using FootballSim;
using System;
using System.Collections.Generic;

// What stands over the picture while the ball is in play: score and clock, radar, who is under control, tactics, and what the buttons do. The football comes first: everything here is as
// small as it can be read, and what says nothing at the moment is not there.
internal sealed partial class Hud
{
    // A strip at the upper left, built as Apple builds it for its football: the clock on black, the colour of a club, and the two clubs with the score between them in dark type on white,
    // because nothing else in a stadium is as bright and as still. What is not always true, as an advantage or how much is added, comes out beside it for as long as it is.
    private const float BugHigh = 42, Time = 88, Block = 42, Half = 112, Bug = Time + 2 * Block + 2 * Half;
    private void ScoreBug()
    {
        if (match.Practice)
        {
            string title = match.Lesson == Exercise.Free ? "Practice" : match.Lesson.ToString();
            if (match.PressureOn) title += " + defender";
            var team = known.Teams[0];
            string result = match.Lesson == Exercise.Pass ? $"{Painter.Number(team.Completed)} / {Painter.Number(team.Attempts)} passes"
                : team.Goals == 1 ? "1 goal" : $"{Painter.Number(team.Goals)} goals";
            string next = $"{Prompts.Of("D down", controls[0])}  New ball    {Prompts.Of("D left", controls[0])}  Repeat    {Prompts.Of("D up", controls[0])}  Drill    {Prompts.Of("D right", controls[0])}  Pressure";
            float first = Painter.Width(title, 21, Painter.Name) + 30, second = Painter.Width(result, 21, Painter.Name) + 30;
            paint.Surface(new(Rim, Upper, first + second, BugHigh), Painter.Small, Palette.Strip);
            paint.Surface(new(Rim, Upper, first, BugHigh), Painter.Small, Palette.Night);
            paint.Text(title, Rim, Upper + BugHigh / 2 + 7.5f, 21, Palette.White, first, Painter.Name);
            paint.Text(result, Rim + first, Upper + BugHigh / 2 + 7.5f, 21, Palette.Night, second, Painter.Name);
            next = next.Replace($"{Prompts.Typed}", "");
            paint.Surface(new(Rim, Upper + BugHigh + 6, Painter.Width(next, 18, Painter.Name) + 30, 34), Painter.Small, Palette.Night);
            paint.Text(next, Rim + 15, Upper + BugHigh + 29, 18, Palette.White, 0, Painter.Name);
            return;
        }
        int seconds = (int)(match.Minute * 60);
        if (seconds != clockSeconds)
        {
            clockSeconds = seconds;
            clock = $"{seconds / 60:00}:{seconds % 60:00}";
        }
        bool kicks = match.State == Phase.Shootout || match.Teams[0].Kicks + match.Teams[1].Kicks > 0, added = !kicks && match.Added > 0 && match.Remaining <= match.Added;
        const float middle = Rim + Time + Block + Half, line = Upper + BugHigh / 2;
        // Its ends are round, and so the last block lies under all of it.
        paint.Surface(new(Rim, Upper, Bug, BugHigh), Painter.Small, fixture.Club(1).Shirt, .8f);
        paint.Surface(new(Rim, Upper, Time + Painter.Small, BugHigh), Painter.Small, Palette.Night);
        paint.Box(Rim + Time, Upper, Block, BugHigh, fixture.Club(0).Shirt);
        paint.Box(middle - Half, Upper, 2 * Half, BugHigh, Palette.Strip);
        paint.Text(kicks ? "Pens" : clock, Rim, line + 7.5f, 21, Palette.White, Time, Painter.Figures);
        for (int t = 0; t < 2; t++)
        {
            var club = fixture.Club(t);
            float way = t == 0 ? -1 : 1;
            paint.Crest(club, middle + way * (Half + Block / 2), line, .29f);
            paint.Text(club.Short, middle + way * 72 - 34, line + 7.5f, 21, Palette.Night, 68, Painter.Name);
            for (int i = 0; i < reds[t]; i++) paint.Box(middle + way * 72 - 20 + i * 12, line + 13, 9, 4, Palette.Red, 1);
            paint.Text(Painter.Number(known.Teams[t].Goals), middle + way * 20 - 18, line + 9, 25, Palette.Night, 36, Painter.Score);
        }
        paint.Box(middle - 1, Upper + 8, 2, BugHigh - 16, Palette.Night);
        string note = match.State == Phase.Penalty ? "Penalty" : match.State == Phase.Play && match.Advantage ? "Advantage"
            : added ? $"+{(int)Math.Ceiling(match.Added * 45.0 / (Fixture.HalfMinutes[fixture.Half] * 60 * 120))}" : "";
        if (note != "")
        {
            float w = Painter.Width(note, 20, Painter.Name) + 26;
            paint.Surface(new(Rim + Bug + 8, Upper, w, BugHigh), Painter.Small, Palette.Night with { A = .9f });
            paint.Text(note, Rim + Bug + 8, line + 7, 20, Palette.White, w, Painter.Name);
        }
        if (kicks) Shootout();
    }

    // What has to be read at any moment, over whatever is behind it, stands on night. It has no colours of its own: those of a club are a rule beside its name, as in the menus.
    private void Plate(float x, float y, float w, float h) => paint.Card(new(x, y, w, h), Palette.Veil, radius: Painter.Corner);
    private void Accent(Club club, float x, float y, float w) => paint.Box(x, y, w, 3, club.Light, 1);

    // What comes for a few seconds has no ground at all. The picture gets darker towards its edge, and white type stands in that.
    private void Below(float from = 560)
    {
        var all = Painter.All;
        paint.Dusk(new(all.Position.X, from, all.Size.X, 900 - from), 0, 0, .78f, .78f);
        paint.Dusk(new(all.Position.X, 900, all.Size.X, all.End.Y - 900), .78f, .78f, .78f, .78f);
    }

    // Below the score.
    private const float Under = Upper + BugHigh + 8;

    // The kicks from the spot: full for a goal, a cross for a miss, faint for one still to come.
    private void Shootout()
    {
        const float row = 38;
        Plate(Rim, Under, Bug, 2 * row + 16);
        for (int t = 0; t < 2; t++)
        {
            float middle = Under + 8 + (t + .5f) * row;
            paint.Dot(Rim + 26, middle, 6, fixture.Club(t).Shirt.Lerp(Colors.White, .15f));
            paint.Text(fixture.Club(t).Short, Rim + 44, middle + 7, 19, Palette.White, 0, Painter.Name);
            var s = match.Teams[t];
            paint.Text(Painter.Number(s.Penalties), Rim + Bug - 58, middle + 8, 23, Palette.White, 40, Painter.Figures);
            for (int i = 0; i < Math.Max(5, s.Kicks) && i < 7; i++)
            {
                float x = Rim + 126 + i * 27;
                if (i >= s.Kicks + (match.Taken(t) ? 1 : 0)) paint.Dot(x, middle, 7, Palette.Track);
                else if ((s.Converted >> i & 1) != 0) paint.Dot(x, middle, 7, Palette.Plus);
                else for (int way = -1; way < 2; way += 2) paint.Line(x - 5, middle - 5 * way, x + 5, middle + 5 * way, Palette.Alert, 3);
            }
        }
    }

    // Every ten minutes or so, when the ball is out of play, one figure of the match at the lower right.
    private int fact, factAt;
    private float factMinute;
    private void Fact()
    {
        double age = (tape.Now - factAt + ahead) / 120.0;
        if (Display == Shows.Least) return;
        if (age > 4.5 && known.Minute - factMinute >= 10 && match.State is Phase.GoalKick or Phase.Corner or Phase.Throw or Phase.FreeKick && newsAge > 5)
        {
            (factAt, factMinute, fact, age) = (tape.Now, (float)known.Minute, (fact + 1) % Facts.Strips, 0);
        }
        if (age >= 4.5) return;
        paint.Fade = Ease(age * 4) * Ease((4.5 - age) * 4);
        Below(640);
        Facts.Line(paint, fixture, known, fact, Edge);
        paint.Fade = 1;
    }

    // How much of the radar shows. It disappears while a player or the ball is under it.
    private float radar = 1;
    private const float RadarWide = 210, RadarHigh = 136, RadarX = 800 - RadarWide / 2, RadarY = 706;

    // Its ground, which never changes, and who moves on it.
    private void RadarGround()
    {
        paint.Card(new(RadarX - 8, RadarY - 8, RadarWide + 16, RadarHigh + 16), new(Palette.Night, .42f * radar), radius: 12);
        paint.Pitch(RadarX, RadarY, RadarWide, RadarHigh, new(1, 1, 1, .3f * radar), 1);
    }

    private void Radar()
    {
        const float x = RadarX, y = RadarY, w = RadarWide, h = RadarHigh;
        Color Seen(Color color) => color with { A = color.A * radar };
        for (int i = 0; i < 22; i++)
        {
            var p = match.Players[i];
            if (p.SentOff) continue;
            float px = x + w * (.5f + p.P.X / 105), py = y + h * (.5f - p.P.Y / 68);
            if (i == match.Selected[p.Team] && fixture.Ours(p.Team)) quick.Dot(px, py, 8, Seen(Palette.Markers[p.Team]));
            quick.Man(p.Team, px, py, 5.2f, Seen(Palette.White));
            quick.Man(p.Team, px, py, 4.2f, Seen(p.Keeper ? fixture.Keeper(p.Team) : fixture.Club(p.Team).Shirt));
        }
        float bx = x + w * (.5f + match.Ball.P.X / 105), by = y + h * (.5f - match.Ball.P.Y / 68);
        quick.Dot(bx, by, 4.2f, Seen(Palette.Night));
        quick.Dot(bx, by, 3.2f, Seen(Palette.White));
    }

    // In board coordinates, including the transform at non-native resolutions.
    internal bool RadarObscuresPlay()
    {
        const float near = 34;
        var camera = paint.Board.GetViewport().GetCamera3D();
        var board = paint.Board.GetGlobalTransformWithCanvas().AffineInverse();
        bool Covers(Vector3 world)
        {
            var at = board * camera.UnprojectPosition(world);
            return at.X > RadarX - near && at.X < RadarX + RadarWide + near
                && at.Y > RadarY - near && at.Y < RadarY + RadarHigh + near;
        }
        if (Covers(new(match.Ball.P.X, match.Ball.H, -match.Ball.P.Y))) return true;
        foreach (var p in match.Players)
            if (!p.SentOff && Covers(new(p.P.X, 1, -p.P.Y))) return true;
        return false;
    }

    private void Duck(float dt)
    {
        bool under = RadarObscuresPlay();
        float to = under ? 0 : 1;
        moving |= radar != to;
        radar = under ? 0 : Mathf.MoveToward(radar, to, dt * 3);
    }

    // Who is under control: his number, his name and how fresh he is, on one line. It is there when it says something: he has just been taken over, he runs flat out, he is tired or
    // booked. Then it goes. An opponent's name nobody needs to play, so it is only there for whoever wants everything.
    private const float Foot = 808;
    private readonly int[] who = [-1, -1];
    private readonly float[] named = new float[2], since = new float[2];

    private void Name(int t, float dt)
    {
        int id = match.Selected[t];
        var p = match.Players[id];
        since[t] += dt;
        if (who[t] != id) (who[t], since[t]) = (id, 0);
        bool ours = fixture.Ours(t), wants = Display == Shows.Everything || ours && (since[t] < 3 || Display == Shows.Balanced && (p.Stamina < .55f || p.Bookings > 0 || match.Halted));
        float to = wants ? 1 : 0;
        moving |= named[t] != to;
        named[t] = Mathf.MoveToward(named[t], to, dt * (wants ? 8 : 2.5f));
    }

    private void PlayerBar(int t)
    {
        if (named[t] <= 0) return;
        int id = match.Selected[t];
        var player = match.Players[id];
        var club = fixture.Club(t);
        // Built like the score: his number on the colour of his club, and his name on black.
        const float h = 42, block = 46, breath = 62, high = 4;
        string name = fixture.Player(id);
        float text = Painter.Width(name, 21, Painter.Name), card = player.Bookings > 0 ? 20 : 0, w = block + 14 + text + card + 16 + breath + 16;
        bool left = t == 0;
        // From the outer edge inwards, whichever side it stands on.
        float At(float from, float wide) => left ? Rim + from : Edge - from - wide;
        paint.Fade = Ease(named[t]);
        var shirt = player.Keeper ? fixture.Keeper(t) : club.Shirt;
        float line = Foot + h / 2, from = block + 14;
        paint.Surface(new(At(0, w), Foot, w, h), Painter.Small, Palette.Night with { A = .9f });
        paint.Surface(new(At(0, block), Foot, block, h), Painter.Small, shirt);
        paint.Box(At(block - Painter.Small, Painter.Small), Foot, Painter.Small, h, shirt);
        paint.Text(Painter.Number(fixture.Number(id)), At(0, block), line + 7.5f, 21, player.Keeper ? Palette.On(shirt) : club.Print, block, Painter.Figures);
        paint.Text(name, At(from, text), line + 7.5f, 21, Palette.White, 0, Painter.Name);
        from += text;
        if (card > 0) paint.Box(At(from + 10, 10), line - 7, 10, 14, Palette.Yellow, 2);
        from += card + 16;
        // His breath, and behind it what is left of it for the match.
        paint.Box(At(from, breath), line - high / 2, breath, high, Palette.Track, 2);
        Length(player.Fresh, Palette.Dim);
        Length(player.Stamina, player.Stamina > .3f ? Palette.White : Palette.Alert);
        paint.Fade = 1;
        void Length(float share, Color color)
        {
            float wide = Mathf.Max(breath * share, high);
            paint.Box(At(from, wide), line - high / 2, wide, high, color, 2);
        }
    }

    // Where the man under control stands, from whoever draws him.
    private readonly Vector3[] stands = new Vector3[2];
    public void Place(int t, Vector3 at) => stands[t] = at;

    // At his feet, where the eye is already and no opponent is hidden: how hard the kick will be that is being held, with marks where it begins to be a lot and too much. It stays for a
    // moment after the button has been let go, so that everybody sees what he has given it. When he is outside the picture an arrow at its edge says where.
    private static readonly float[] Marks = [.6f, .82f];
    private const float Lingers = .45f;
    private readonly float[] given = new float[2], gone = new float[2];
    private void Over(int t)
    {
        const float wide = 72, high = 7, rim = 34;
        var camera = quick.Board.GetViewport().GetCamera3D();
        var corner = quick.Board.GetGlobalTransformWithCanvas().Origin;
        var size = quick.Board.GetViewportRect().Size;
        var head = stands[t] + Vector3.Up * 2.2f;
        bool behind = camera.IsPositionBehind(head), dead = director.Now != Director.View.Play;
        var at = camera.UnprojectPosition(head);
        var feet = camera.UnprojectPosition(stands[t]);
        bool away = !dead && (behind || at.X < 0 || at.X > size.X || at.Y < 0 || feet.Y > size.Y);
        if (away)
        {
            var middle = size / 2;
            var way = ((behind ? middle * 2 - at : at) - middle).Normalized();
            float far = Mathf.Min((middle.X - rim) / Mathf.Max(Mathf.Abs(way.X), .001f), (middle.Y - rim) / Mathf.Max(Mathf.Abs(way.Y), .001f));
            feet = middle + way * far;
            var edge = feet - corner;
            quick.Dot(edge.X, edge.Y, 18, Palette.Veil);
            quick.Pointer(edge, way, 10, Palette.Markers[t]);
            feet.Y += feet.Y > size.Y / 2 ? -52 : 12;
        }
        // With two at one screen each has his number, because a colour alone is not enough for everybody.
        else if (fixture.TwoPlayers && !dead)
        {
            var above = at - corner;
            quick.Dot(above.X, above.Y - 22, 10, Palette.Markers[t]);
            quick.Text(Painter.Number(t + 1), above.X - 10, above.Y - 17, 14, Palette.Night, 20, Painter.Figures);
        }
        float power = controls[t].Power;
        if (power > 0) (given[t], gone[t]) = (power, 0);
        else gone[t] += (float)quick.Board.GetProcessDeltaTime();
        if (given[t] <= 0 || gone[t] >= Lingers) return;
        quick.Fade = Ease((Lingers - gone[t]) / Lingers * 2);
        // Behind a dead ball he stands in the middle of the picture, and it lies below him.
        float w = dead ? 2 * wide : wide, x = dead ? 800 - wide : Mathf.Clamp(feet.X, w / 2 + 12, size.X - w / 2 - 12) - corner.X - w / 2, y = dead ? Foot + 14 : Mathf.Min(feet.Y - corner.Y + 20, 862);
        quick.Box(x - 1.5f, y - 1.5f, w + 3, high + 3, new(Palette.Night, .7f), (high + 3) / 2);
        quick.Box(x, y, Mathf.Max(w * given[t], high), high, given[t] > .82f ? Palette.Hot : given[t] > .6f ? Palette.Yellow : Palette.White, high / 2);
        foreach (float mark in Marks) quick.Box(x + w * mark - .75f, y, 1.5f, high, given[t] > mark ? new(Palette.Night, .55f) : new(Palette.White, .6f));
        quick.Fade = 1;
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
            const float y = 624, h = 164;
            if (offer.Length == 0) { Bench(t); return; }
            Plate(x, y, wide, h);
            for (int i = 0; i < 4; i++)
            {
                // Up, left, down, right, each with its key. What is in force stands dark on white.
                float left = i switch { 1 => x, 3 => x + 160, _ => x + 80 }, line = y + (i switch { 0 => 28, 2 => 128, _ => 78 });
                bool on = match.InForce(t, offer[i]);
                float word = Painter.Width(Name(offer[i]), 19) + 16;
                string way = Prompts.Of(Ways[i], controls[t]);
                paint.Key(way, left + 80 - Painter.KeyWidth(way) / 2, line - 6);
                if (on) paint.Box(left + 80 - word / 2, line + 12, word, 24, Palette.White, 12);
                paint.Text(Name(offer[i]), left, line + 30, 19, on ? Palette.Night : Palette.White, 160);
            }
            return;
        }
        float age = (tape.Now + ahead - told[t].At) / 120;
        if (age > Said) return;
        const float top = Foot - 52;
        paint.Fade = Ease(age * 5) * Ease((Said - age) * 5);
        Plate(x, top, wide, 44);
        paint.Text(told[t].Text, x + 20, top + 29, 20, Palette.White);
        for (int i = 0; i < Mentalities.Length; i++)
            paint.Box(x + wide - 104 + i * 17, top + 19, 13, 6, i <= told[t].Mentality + Match.Boldest ? Palette.White : Palette.Track, 3);
        paint.Fade = 1;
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
        float w = Painter.HintWidth(key, text) + 40, x = t == 0 ? Rim : Edge - w;
        Plate(x, Foot - 52, w, 44);
        paint.Hint(key, text, x + 18, Foot - 30, Palette.White);
    }

    // What the buttons do while the ball is dead, for whoever has a say in it, and before the first kick of a match the ones that matter most.
    private const int Enough = 3;
    private readonly Dictionary<(string Key, string What)[], int> seenKeys = [];
    private (string Key, string What)[]? shownKeys;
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
        if (keys == null) { shownKeys = null; return; }
        if (keys != shownKeys)
        {
            shownKeys = keys;
            seenKeys[keys] = seenKeys.GetValueOrDefault(keys) + 1;
        }
        // Whoever has seen them a few times knows them.
        if (Display == Shows.Least || Display == Shows.Balanced && seenKeys[keys] > Enough) return;
        // As they are called on what this side has in its hands: one below the other at the upper right, the buttons under each other.
        var who = controls[ours ? side : 1 - side];
        const float line = 36, y = Upper;
        float w = 0;
        for (int i = 0; i < keys.Length; i++) w = Mathf.Max(w, Painter.HintWidth(Prompts.Of(keys[i].Key, who), keys[i].What));
        Plate(Edge - w - 36, y, w + 36, keys.Length * line + 20);
        for (int i = 0; i < keys.Length; i++) paint.Hint(Prompts.Of(keys[i].Key, who), keys[i].What, Edge - w - 18, y + 10 + (i + .5f) * line, Palette.White);

        (string Key, string What)[]? Free() => match.Shooting ? ours ? Guide.AtGoal : Guide.InWall : !ours ? null : match.Crossing ? Guide.IntoBox : match.Long ? Guide.FarOff : null;
    }

    private void Skip()
    {
        string button = controls[fixture.Seat].Gamepad ? "A" : Prompts.Typed + "Enter";
        float w = Painter.HintWidth(button, "Skip") + 40;
        Plate(Edge - w, 802, w, 48);
        paint.Hint(button, "Skip", Edge - w + 18, 826, Palette.White);
    }
}
