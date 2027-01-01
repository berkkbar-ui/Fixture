using Godot;
using FootballSim;
using System;
using System.Collections.Generic;
using System.Text;

// A man as large as the team that he plays in: everything about the one under the cursor, and the eleven on their pitch with the bench below and how they play above. Two men who are chosen one after the other
// change places, and one of the bench comes on for one of the eleven. During a match the same page gives the orders for what is left of it.
internal sealed class SquadScreen(Menu menu) : Screen(menu)
{
    // The grass is the page. The man under the cursor stands on glass at its left, the bench on glass at its lower edge, and how they play on capsules at the upper one.
    private const float Man = 340, Pane = Left - 14, From = Pane + Man + 80, Inner = Pane + 26, Strip = 120, Seats = 706;
    private static readonly Rect2 Pitch = new(From - 40, 186, Right - From + 80, 500), Seen = new(From - 10, 200, Right - From + 20, 470), Person0 = new(Pane, Strip, Man + 52, 734), Dock = new(From, Seats - 8, Right - From + 14, 152);
    // Whose team it is.
    public int Side;
    // Who has been chosen and waits for the other one: a place of the eleven, or 11 and more for the bench. -1 for nobody.
    private int picked = -1;
    private bool figures;
    private Eleven team = null!;
    private Playing? Live => team as Playing;
    private int bench;
    private float looked;

    public override void Opened()
    {
        picked = -1;
        Take();
    }

    private void Take() => team = Menu.Within ? new Playing(Menu.Match!, Side, order => Menu.Orders(Side, order)) : new Chosen(Fixture, Side, Menu.Changed);

    // The kit it wears: in a match, or as the first or second team of the next one.
    private Fixture Kit => Menu.Within ? Menu.Playing! : Fixture;

    public override int First => 9;

    public override void Build()
    {
        bench = team.Bench.Length;
        for (int i = 0; i < 11; i++)
        {
            int place = i;
            var at = Where(place);
            Rows.Add(new(new(at.X - 62, at.Y - 46, 124, 92), $"Place {place + 1}", Look.Bare, () => Pick(place)));
        }
        for (int i = 0; i < bench; i++)
        {
            int man = i;
            Rows.Add(new(new(From + 8 + i * (Right - From - 2) / bench, Seats, (Right - From - 2) / bench, 136), $"Bench {man + 1}", Look.Bare, () => Pick(11 + man)));
        }
        // How they play, on one line. What is there depends on whether a match goes on.
        float x = From;
        void Next(string name, int count, Func<int, string> names, Func<int> now, Action<int> set)
        {
            float w = Painter.Width(names(now()), 22, Painter.Name) + 74;
            Rows.Add(new(new(x, Strip, w, 54), name, Look.Capsule, null, new(count, names, now, i => { picked = -1; set(i); Menu.Renew(name); })));
            x += w + 12;
        }
        void Deed(string name, Action act)
        {
            float w = Painter.Width(name, 22, Painter.Name) + 48;
            Rows.Add(new(new(x, Strip, w, 54), name, Look.Capsule, act));
            x += w + 12;
        }
        // Before a match against a friend there is only the player's own team.
        if (Menu.Within ? Menu.Playing!.TwoPlayers : !Menu.Online.Busy) Next("Team", 2, i => Kit.Club(i).Name, () => Side, i => { Side = i; Take(); Menu.Renew("Team"); });
        Next("Formation", Fixture.Shapes.Length, i => Fixture.Shapes[i], () => (int)team.Shape, i => { team.Reform((Shape)i); Menu.Renew("Formation"); });
        Next("Plan", Eleven.Plans.Length, i => Hud.Name(Eleven.Plans[i]), () => Array.IndexOf(Eleven.Plans, team.Plan), i => team.Replan(Eleven.Plans[i]));
        if (Live != null)
        {
            Next("Mentality", Hud.Mentalities.Length, i => Hud.Mentalities[i], () => Live.Mentality + Match.Boldest, i => Live.Bolder(i - Match.Boldest - Live.Mentality));
            if (Live.Fresher is var (tired, fresh)) Deed("Bring on fresh legs", () =>
            {
                team.Bring(fresh, tired);
                Menu.Renew($"Place {tired + 1}");
            });
        }
        else
        {
            var chosen = (Chosen)team;
            Deed("Best eleven", () => { chosen.Strongest(); Menu.Renew("Best eleven"); });
            Deed("Usual line-up", () => { chosen.Usual(); Menu.Renew("Usual line-up"); });
        }
    }

    // The men are drawn standing, so their feet are where the place is.
    private Vector2 Where(int place) => Painter.Spot(team.Shape, place) is var spot ? Painter.Onto(Seen, .02f + .9f * spot.X, spot.Y) - new Vector2(0, 14) : default;

    public override IEnumerable<(string, string)> More
    {
        get
        {
            if (Menu.Cursor < 11) yield return ("X", "Role");
            yield return ("Y", figures ? "Less" : "All figures");
        }
    }

    public override bool Take(Key key, JoyButton pad)
    {
        if (key == Key.R || pad == JoyButton.X)
        {
            int place = Menu.Cursor;
            if (place >= 11) return true;
            var roles = team.Duties(place);
            team.Assign(place, Turned(roles.IndexOf(team.Role(place)), 1, roles.Length));
        }
        else if (key == Key.F || pad == JoyButton.Y) figures = !figures;
        else return false;
        return true;
    }

    private Profile Who(int row) => row < 11 ? team.Man(row) : team.Bench[row - 11];

    private void Pick(int row)
    {
        if (row >= 11 && !team.Free(row - 11) && Live?.Coming(Who(row)) != true)
        {
            Menu.Say($"{team.Name(Who(row))} has already played");
            return;
        }
        if (Live != null && row < 11 && Live.Player(row).SentOff) { Menu.Say("He has been sent off"); return; }
        int other = picked;
        picked = -1;
        if (other == row) return;
        // Chosen anew: the first one, or another one of the bench.
        if (other < 0 || other >= 11 && row >= 11) { picked = row; return; }
        int place = Math.Min(other, row), man = Math.Max(other, row);
        if ((place == 0) != Who(man).Keeper) { Menu.Say("Only a goalkeeper can play in goal, and he only there"); return; }
        if (man < 11) team.Trade(place, man);
        else if (Live is { Left: <= 0 } && Live.Coming(place) < 0) { Menu.Say("All five changes have been made"); return; }
        else team.Bring(man - 11, place);
        Menu.Renew($"Place {(row < 11 ? row : place) + 1}");
        if (Live != null && man >= 11) Menu.Say(Live.Coming(place) >= 0 ? $"{team.Name(Who(man))} comes on when the ball is next out of play" : "Called off");
    }

    private bool friend;
    public override bool Stale()
    {
        // Online the match goes on behind the page.
        if (Live != null && Menu.Online.Line != null && Time.GetTicksMsec() / 500f is var now && now - looked > 1)
        {
            looked = now;
            if (Menu.Quiet(Side)) Live.Look();
            return true;
        }
        return friend != (friend = Menu.Online.Room?.TheyAreReady == true);
    }

    public override bool Back()
    {
        if (picked < 0) return false;
        picked = -1;
        return true;
    }

    public override void Behind()
    {
        // Mown grass under everything, darker towards the viewer, and the chalk of a pitch on it.
        Paint.Fall(Palette.Mown.Darkened(.12f), Palette.Turf.Darkened(.5f));
        Paint.Chalk(Pitch);
        Paint.Surface(Person0, 30, Palette.Night with { A = .72f });
        Paint.Surface(Dock, 30, Palette.Night with { A = .5f });
        string say = Menu.Online.Room is Room room ? room.TheyAreReady ? "Your friend is ready" : "Your friend is editing" : Live != null ? $"{Live.Left} changes left" : "";
        if (say != "") Paint.Text(say, Right, Seats - 24, 20, Palette.White, -1, Painter.Name);
    }

    // How good the parts of the team are where they play now, on the line under the man.
    private void Strength()
    {
        Span<int> sum = stackalloc int[3], count = stackalloc int[3];
        for (int i = 0; i < 11; i++)
        {
            int part = Positions.Line(team.Place(i)) switch { FootballSim.Line.Striker or FootballSim.Line.Wide => 0, FootballSim.Line.Middle => 1, _ => 2 };
            sum[part] += team.Overall(i);
            count[part]++;
        }
        ReadOnlySpan<string> names = ["Team", "Attack", "Midfield", "Defence"];
        const float each = Man / 4;
        Paint.Box(Inner, 776, Man, 1.5f, Palette.Hair);
        for (int k = 0; k < 4; k++)
        {
            int value = k == 0 ? team.Rating : count[k - 1] == 0 ? 0 : (2 * sum[k - 1] + count[k - 1]) / (2 * count[k - 1]);
            Paint.Text(Painter.Number(value), Inner + k * each, 816, 28, Palette.White, 0, Painter.Figures);
            Paint.Text(names[k], Inner + k * each, 838, 16, Palette.Dim);
        }
    }

    public override void Over()
    {
        for (int i = 0; i < 11; i++) Token(i);
        for (int i = 0; i < bench; i++) Reserved(i);
        Person(Math.Min(Menu.Cursor, 10 + bench) is var row && Menu.Cursor < 11 + bench ? row : Math.Max(picked, 9));
    }

    // One of the eleven in his place: his shirt, how good he is there, and his name.
    private void Token(int place)
    {
        var man = team.Man(place);
        var at = Where(place);
        var area = Rows[place].Area;
        bool on = Menu.Cursor == place, chosen = picked == place, off = Live?.Player(place).SentOff == true;
        // The one under the cursor stands on white, like every other choice. A man who has been picked for a change keeps a line around him.
        if (on) Paint.Surface(area.Grow(3), 20, Palette.White, 1.4f);
        else if (chosen) Paint.Surface(area, 20, Palette.Over, 0, Palette.White, 2);
        var (ink, quiet) = on ? (Palette.Night, new Color(Palette.Night, .7f)) : (Palette.White, new Color(Palette.White, .8f));
        Paint.Jersey(Kit.Club(Side), place == 0 ? Kit.Keeper(Side) : null, at.X + 13, at.Y - 11, .54f, man.Number);
        // How good he is there. In a place that he does not know it stands on a warning.
        bool strange = !man.Plays(team.Place(place));
        string label = team.Place(place).ToString();
        float width = Math.Max(34, Painter.Width(label, 16) + 6), left = at.X - 33 - width / 2;
        if (strange) Paint.Box(left, at.Y - 38, width, 46, Palette.Alert, Painter.Small);
        Paint.Text(Painter.Number(team.Overall(place)), left, at.Y - 18, 21, strange ? Palette.Night : ink, width, Painter.Figures);
        Paint.Text(label, left, at.Y + 1, 16, strange ? Palette.Night : quiet, width);
        Paint.Text(Shortened(team.Name(man), 19, 126), at.X - 65, at.Y + 37, 19, off ? quiet : ink, 130, Painter.Name);
        if (Live is not { } live) return;
        var player = live.Player(place);
        if (off) { Paint.Box(at.X + 34, at.Y - 40, 12, 17, Palette.Red, 2); return; }
        if (player.Bookings > 0) Paint.Box(at.X + 34, at.Y - 40, 12, 17, Palette.Yellow, 2);
        Paint.Bar(at.X - 32, at.Y + 44, 64, 4, player.Stamina, player.Fresh > .72f ? ink : Palette.Alert, on ? new(Palette.Night, .2f) : new(Palette.Night, .5f));
        if (live.Coming(place) is >= 0 and var next)
        {
            Paint.Box(at.X - 48, at.Y + 52, 96, 21, new(Palette.Night, .8f), Painter.Small);
            Paint.Icon(Icon.Up, at.X - 38, at.Y + 63, 15, Palette.Plus);
            Paint.Text(Shortened(team.Name(team.Bench[next]), 13, 72), at.X - 28, at.Y + 67, 13, Palette.White);
        }
    }

    private static string Shortened(string name, int size, float widest)
    {
        if (Painter.Width(name, size) <= widest) return name;
        int cut = name.Length - 1;
        while (cut > 1 && Painter.Width(name[..cut] + ".", size) > widest) cut--;
        return name[..cut] + ".";
    }

    private void Reserved(int i)
    {
        var man = team.Bench[i];
        var area = Rows[11 + i].Area;
        var (x, y, w) = (area.Position.X, area.Position.Y, area.Size.X);
        bool on = Menu.Cursor == 11 + i, coming = Live?.Coming(man) == true, free = team.Free(i);
        bool begun = picked == 11 + i;
        if (on) Paint.Surface(area.Grow(3), 20, Palette.White, 1.4f);
        else if (begun) Paint.Surface(area, 20, Palette.Over, 0, Palette.White, 2);
        var quiet = on ? new Color(Palette.Night, .7f) : Palette.Dim;
        var ink = !free ? quiet : on ? Palette.Night : Palette.White;
        Paint.Jersey(Kit.Club(Side), man.Keeper ? Kit.Keeper(Side) : null, x + w / 2 + 15, y + 38, .52f, man.Number);
        Paint.Text(Painter.Number(man.Overall()), x + 12, y + 34, 22, ink, 0, Painter.Figures);
        Paint.Text(man.Main.ToString(), x + 12, y + 54, 16, quiet);
        Paint.Text(Shortened(team.Name(man), 19, w - 8), x, y + 94, 19, ink, w);
        if (coming || !free) Paint.Text(coming ? "comes on" : "has played", x, y + 114, 16, quiet, w);
    }

    // The man under the cursor, and what would come of the change that has been begun.
    private void Person(int row)
    {
        const float x = Inner, w = Man;
        var man = Who(row);
        // His number and his club's crest on a block of its colour, as on his shirt.
        var club = Kit.Club(Side);
        Paint.Surface(new(x, Strip + 22, w, 130), 22, club.Shirt);
        Paint.Text(Painter.Number(man.Number), x + 22, Strip + 126, 108, Palette.On(club.Shirt), 0, Painter.Score);
        Paint.Crest(club, x + w - 66, Strip + 87, .9f);
        int size = 46;
        while (size > 28 && Painter.Width(team.Name(man), size, Painter.Title) > w) size--;
        Paint.Text(team.Name(man), x, Strip + 208, size, Palette.White, 0, Painter.Title);
        // His overall in each of his positions, and in the place he has now when that is none of them.
        float at = x;
        foreach (var position in Known(man))
            if (row < 11 && team.Place(row) == position) Tag(position, man.Overall(position), Palette.White, Palette.Night);
            else Tag(position, man.Overall(position), Palette.Track, Palette.White);
        if (row < 11 && !man.Plays(team.Place(row))) Tag(team.Place(row), team.Overall(row), Palette.Alert, Palette.Night);
        float line = Strip + 298;
        if (figures) { Details(man, x, line - 8); return; }
        if (row < 11) Line("Role", Spaced(team.Role(row).ToString()));
        Line("Foot", $"{(man.Foot == 0 ? "Left" : "Right")}, other {man.Weak} of 5");
        if (man.First != Talent.None) Line(man.First.ToString(), Gift(man.First));
        if (man.Other != Talent.None) Line(man.Other.ToString(), Gift(man.Other));
        if (Live != null && row < 11) Line("Fitness", $"{(int)(Live.Player(row).Fresh * 100)} %");
        // What he can do, as figures in two rows of three.
        int first = man.Keeper ? (int)FootballSim.Main.Diving : 0;
        const float each = Man / 3, high = 78;
        const float upper = 776 - 2 * high - 12;
        for (int k = 0; k < 6; k++)
        {
            int value = man.Of((Main)(first + k));
            float left = x + k % 3 * each, top = upper + k / 3 * high;
            Paint.Text(Painter.Number(value), left, top + 40, 42, value >= 60 ? Palette.White : Palette.Dim, 0, value >= 80 ? Painter.Score : Painter.Figures);
            Paint.Text(((Main)(first + k)).ToString(), left, top + 65, 19, Palette.Dim);
        }
        if (picked >= 0 && picked != row) Compare(picked, row, x, 774, w);
        else if (picked >= 0) Paint.Text("Now choose the other one", x, 820, 21, Palette.White);
        else Strength();

        void Line(string name, string value)
        {
            Paint.Text(name, x, line, 19, Palette.Dim);
            Paint.Text(value, x + w, line, 19, Palette.White, -1);
            line += 32;
        }

        void Tag(Position position, int value, Color color, Color ink)
        {
            string text = $"{position} {value}";
            float wide = Painter.Width(text, 17, Painter.Figures) + 20;
            Paint.Box(at, Strip + 228, wide, 30, color, Painter.Small);
            Paint.Text(text, at, Strip + 249, 17, ink, wide, Painter.Figures);
            at += wide + 6;
        }
    }

    private static IEnumerable<Position> Known(Profile man)
    {
        yield return man.Main;
        if (man.Second != man.Main) yield return man.Second;
        if (man.Third != man.Main && man.Third != man.Second) yield return man.Third;
    }

    // What the two are worth where they are, and where they would be.
    private void Compare(int one, int other, float x, float y, float w)
    {
        Paint.Box(x, y - 2, w, 1.5f, Palette.Hair);
        int place = Math.Min(one, other), man = Math.Max(one, other);
        if (place >= 11) return;
        Say(Who(man), place, y + 31);
        if (man < 11) Say(Who(place), man, y + 61);

        void Say(Profile who, int at, float line)
        {
            int now = team.Overall(at), then = who.Overall(team.Place(at));
            Paint.Text($"{team.Name(who)} as {team.Place(at)}", x, line, 19, Palette.White);
            Paint.Text(Painter.Number(then), x + w - 44, line + 1, 19, Palette.White, -1, Painter.Figures);
            Paint.Text($"{(then >= now ? "+" : "")}{then - now}", x + w, line + 1, 17, then >= now ? Palette.White : Palette.Alert, -1, Painter.Figures);
        }
    }

    // Everything he can do, in two columns under the main figures it belongs to.
    private void Details(Profile man, float x, float y)
    {
        int first = man.Keeper ? (int)FootballSim.Main.Diving : 0;
        float column = 0, line = y;
        for (int k = 0; k < 6; k++)
        {
            if (k == 3) (column, line) = ((Man + 16) / 2, y);
            Paint.Text(((Main)(first + k)).ToString(), x + column, line, 17, Palette.White, 0, Painter.Name);
            line += 23;
            for (int s = 0; s < Profile.All; s++)
            {
                if (Squads.Mains[first + k][s] == 0) continue;
                Paint.Text(Spaced(((Stat)s).ToString()), x + column, line, 14, Palette.Dim);
                Paint.Text(Painter.Number(man[(Stat)s]), x + column + 160, line, 15, Palette.White, -1, Painter.Figures);
                line += 22;
            }
            line += 13;
        }
    }

    // "HugsTheLine" as "Hugs the line".
    private static string Spaced(string name)
    {
        var text = new StringBuilder();
        foreach (char c in name)
            if (char.IsUpper(c) && text.Length > 0) text.Append(' ').Append(char.ToLowerInvariant(c));
            else text.Append(c);
        return text.ToString();
    }

    private static string Gift(Talent talent) => talent switch
    {
        Talent.Curler => "bends his shots",
        Talent.Hammer => "accurate power shots",
        Talent.Switcher => "straight long passes",
        Talent.Server => "exact crosses",
        Talent.Specialist => "free kicks, penalties",
        Talent.Showman => "skill moves",
        Talent.Starter => "quick first steps",
        Talent.Engine => "tires slowly",
        Talent.Sweeper => "long slide tackles",
        Talent.Reader => "cuts out passes",
        Talent.Tower => "wins headers",
        Talent.Oak => "shields the ball",
        Talent.Mindreader => "reads penalties",
        Talent.Cat => "quick to low shots",
        _ => ""
    };
}
