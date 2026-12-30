using Godot;
using System;

// One thing about a match that can be chosen: its name, its values, and a sign for each of them. Side: whose club it is, or -1 if it is none. Turn: see Row.
internal sealed record Term(string Name, Pick Pick, Func<int, Sign> Sign, int Side = -1, Action<int>? Turn = null);

// A match as a page of its own, all of it in one view. Both captains stand at the right in the light of the ground, and at the left is who plays whom. Along the lower edge lies one row: what to
// do now, and a tile for each thing that can be chosen. Left and right go along it, and up and down change the tile under the cursor, which the picture shows at once. The main button on a
// club leads to its line-up. The first page and the break before a match with a friend are both made of it.
internal abstract class MatchScreen(Menu menu) : Screen(menu)
{
    // Where the names of the clubs begin and where what can be done stands, also over a match.
    public const float Names = 176, Deeds = 494;
    // The same above the row of tiles.
    protected const float Low = 416;
    private const float Tiles = 676, TileHigh = 172, Between = 16;
    private static readonly Color Glass = new("2c2c30b8");
    private Term[] terms = [];
    public override bool Covers => false;

    protected abstract (Club Home, Club Away) Clubs { get; }
    // How far a match with a friend has come, over the names.
    protected virtual string Line => "";
    // What is said beside the name of a club.
    protected abstract string Beside(int side);
    protected virtual bool Told => true;
    // What to do now, on the first tile, and what can be chosen.
    protected abstract (string Name, Action Act) Deed { get; }
    protected abstract Term[] Terms();

    public sealed override void Build()
    {
        terms = Terms();
        const float w = (Right - Left - 6 * Between) / 7;
        Rows.Add(new(new(Left, Tiles, w, TileHigh), Deed.Name, Look.Tile, Deed.Act));
        for (int i = 0; i < terms.Length; i++)
        {
            var (term, pick) = (terms[i], terms[i].Pick);
            Rows.Add(new(new(Left + (i + 1) * (w + Between), Tiles, w, TileHigh), term.Name, Look.Tile, term.Side < 0 ? null : () => Menu.Squad(term.Side), pick with { Set = to => { pick.Set(to); Menu.Changed(); } }, Turn: term.Turn));
        }
    }

    // Whose club. alone: two teams at one machine are two clubs, so the other one's is left out. Friends online may both play for the same one.
    protected Term Whose(string name, int side, bool alone)
    {
        var pick = new Pick(Club.All.Length, i => Club.All[i].Name, () => Fixture.Teams[side].Club, i => Fixture.Send(side, Fixture.Known(i)));
        return new(name, pick, _ => Icon.Team, side, by =>
        {
            int to = Turned(pick.Now(), by, pick.Count);
            pick.Set(alone && to == Fixture.Teams[1 - side].Club ? Turned(to, by, pick.Count) : to);
            Menu.Changed();
        });
    }

    protected Term Minutes => new("Half length", new(Fixture.HalfMinutes.Length, i => $"{Fixture.HalfMinutes[i]} minutes", () => Fixture.Half, i => Fixture.Half = i), _ => Icon.Wait);

    public override System.Collections.Generic.IEnumerable<(string, string)> More => Menu.Cursor > 0 && terms[Menu.Cursor - 1].Side >= 0 ? [("A", "Line-up")] : [];

    public override void Behind()
    {
        Dusk(420);
    }

    public override void Body()
    {
        if (!Told) return;
        var (home, away) = Clubs;
        Facts.Clubs(Paint, home, away, Low);
        for (int side = 0; side < 2; side++)
            Paint.Text(Beside(side), Left + Facts.Block + 50 + Painter.Width((side == 0 ? home : away).Name, 80, Painter.Title), Low + side * Facts.Pitch + 74, 30, Palette.White with { A = .8f }, 0, Painter.Figures);
        Paint.Text(Line, Left, Low - 30, 25, Palette.White with { A = .85f }, 0, Painter.Name);
    }

    public override void Over()
    {
        First();
        for (int i = 1; i < Rows.Count; i++)
        {
            float lift = Menu.Lift(i);
            var term = terms[i - 1];
            int value = term.Pick.Now();
            var area = Rows[i].Area.Grow(6 * lift);
            var (x, y, w, h) = (area.Position.X, area.Position.Y, area.Size.X, area.Size.Y);
            if (term.Side >= 0)
            {
                // A club in its own colour. What has the focus gets a line around it, because the colour has to stay.
                var club = Club.All[value];
                var print = Palette.On(club.Shirt);
                Paint.Surface(area, 24, club.Shirt);
                Paint.Crest(club, x + 54, y + 52, .64f);
                if (lift > 0) Ways(x + w - 34, y + 44, print with { A = lift });
                Paint.Text(term.Name, x + 22, y + h - 58, 19, print, 0, Painter.Name);
                Paint.Fit(club.Name, x + 21, y + h - 24, 30, print, w - 40, Painter.Title);
                if (lift > 0) Paint.Surface(area.Grow(6), 29, default, 0, Palette.White with { A = lift }, 3);
                continue;
            }
            bool dark = lift > .4f && !Menu.Pointing;
            var (ink, quiet) = dark ? (Palette.Night, new Color(Palette.Night, .7f)) : (Palette.White, Palette.White with { A = .75f });
            Paint.Card(area, Glass, true, 24);
            Paint.Surface(area, 24, Palette.White with { A = Mathf.Lerp(.06f, Menu.Pointing ? .24f : 1, lift) });
            Paint.Icon(term.Sign(value), x + 42, y + 44, 38, ink);
            if (lift > 0) Ways(x + w - 34, y + 44, ink with { A = lift });
            Paint.Text(term.Name, x + 22, y + h - 58, 19, quiet, 0, Painter.Name);
            Paint.Fit(Rows[i].Says, x + 21, y + h - 24, 30, ink, w - 40, Painter.Title);
        }

        // What there is to do now.
        void First()
        {
            float lift = Menu.Lift(0);
            var area = Rows[0].Area.Grow(6 * lift);
            var ink = lift > .4f && !Menu.Pointing ? Palette.Night : Palette.White;
            Paint.Card(area, Glass, true, 24);
            Paint.Surface(area, 24, Palette.White with { A = Mathf.Lerp(.16f, Menu.Pointing ? .3f : 1, lift) });
            Paint.Arrow(area.Position.X + 40, area.Position.Y + 44, 1, 17, ink);
            Paint.Fit(Rows[0].Name, area.Position.X + 21, area.End.Y - 24, 34, ink, area.Size.X - 40, Painter.Title);
        }

        // That up and down change it.
        void Ways(float x, float y, Color color)
        {
            Paint.Pointer(new(x, y - 11), Vector2.Up, 9, color);
            Paint.Pointer(new(x, y + 11), Vector2.Down, 9, color);
        }
    }
}
