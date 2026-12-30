using Godot;
using FootballSim;
using System;
using System.Collections.Generic;

// A match as a page of its own: over the picture of both captains who plays whom, a line about how, and what to do. Under that lie shelves of tiles, and the page moves up to the one that the
// cursor stands on. The first page and the break before a match with a friend are both made of it.
internal abstract class ShelfScreen(Menu menu) : Screen(menu)
{
    private const float Heading = 772, TileHigh = 200, Apart = 296, Seen = 236;
    protected const float Deeds = 634;
    private readonly List<(string Name, int First, int Count)> shelves = [];
    public override bool Covers => false;

    protected abstract (Club Home, Club Away) Clubs { get; }
    protected abstract string Line { get; }

    public sealed override void Build()
    {
        shelves.Clear();
        Fill();
    }

    protected abstract void Fill();

    // So many tiles on a shelf of their own, across the whole page.
    protected void Shelf(string name, int count, Func<int, Rect2, Row> tile)
    {
        const float between = 24;
        // Never wider than a quarter of the page.
        float w = (Right - Left - 3 * between) / 4, y = Heading + 26 + shelves.Count * Apart;
        shelves.Add((name, Rows.Count, count));
        for (int i = 0; i < count; i++) Rows.Add(tile(i, new(Left + i * (w + between), y, w, TileHigh)));
    }

    // A shelf of clubs, each in its own colour.
    protected void ClubShelf(string name, string prefix, int mine)
    {
        Shelf(name, Club.All.Length, (i, area) => new(area, $"{prefix} {Club.All[i].Name}", Look.Tile, () =>
        {
            if (Fixture.Teams[mine].Club == i) return;
            // Two teams at one machine are two clubs, so whoever takes the other one's gives him his own. Friends online may both play for the same one.
            if (prefix != "Club" && i == Fixture.Teams[1 - mine].Club) Fixture.Send(1 - mine, Fixture.Teams[mine]);
            Fixture.Send(mine, Fixture.Known(i));
            Menu.Changed();
        }, Value: () => Fixture.Teams[mine].Club == i ? "chosen" : ""));
    }

    // The shelf under the cursor, or -1 on the first view.
    private int On => shelves.FindIndex(s => Menu.Cursor >= s.First && Menu.Cursor < s.First + s.Count);
    public override float Scroll => On is >= 0 and var on ? Heading + on * Apart - Seen : 0;

    public override void Behind(float depth) => Dusk(depth);

    public override void Body()
    {
        var (home, away) = Clubs;
        string title = $"{home.Name}  v  {away.Name}";
        Paint.Text(title, Left - 3, 548, 76, Palette.White, 0, Painter.Title);
        Paint.Text(Line, Left, 596, 25, Palette.White with { A = .8f }, 0, Painter.Name);
        // A rule in the colour of each club under its name.
        float first = Painter.Width(home.Name, 76, Painter.Title), second = Painter.Width(away.Name, 76, Painter.Title), whole = Painter.Width(title, 76, Painter.Title);
        Paint.Box(Left, 454, first, 5, home.Light, 2);
        Paint.Box(Left - 3 + whole - second, 454, second, 5, away.Light, 2);
        for (int i = 0; i < shelves.Count; i++) Paint.Text(shelves[i].Name, Left, Heading + i * Apart, 27, Palette.White, 0, Painter.Name);
    }

    public override void Over()
    {
        for (int i = 0; i < Rows.Count; i++)
        {
            var row = Rows[i];
            if (row.Look != Look.Tile) continue;
            float lift = Menu.Lift(i);
            var area = row.Area.Grow(9 * lift);
            var (x, y, w, h) = (area.Position.X, area.Position.Y, area.Size.X, area.Size.Y);
            if (row.Pick == null)
            {
                var club = Array.Find(Club.All, c => row.Name.EndsWith(c.Name))!;
                var print = Palette.On(club.Shirt);
                Paint.Surface(area, 22, club.Shirt, 1.6f * lift);
                Paint.Crest(club, x + w / 2, y + 82 + 4 * lift, 1.08f + .06f * lift);
                Paint.Text(club.Name, x + 22, y + h - 20, 24, print, 0, Painter.Name);
                Paint.Text(Painter.Number(Lineup.Of(club.Index).Rating), x + w - 22, y + h - 20, 24, print, -1, Painter.Figures);
                if (row.Says != "")
                {
                    Paint.Dot(x + 32, y + 32, 14, Palette.White);
                    Paint.Tick(x + 32, y + 31, 6, Palette.Night);
                }
            }
            else
            {
                Paint.Surface(area, 22, Palette.Rest, 1.6f * lift);
                Paint.Text(row.Reads, x + 24, y + 44, 21, Palette.White with { A = .8f }, 0, Painter.Name);
                Paint.Fit(row.Says, x + 23, y + h - 30, 42, Palette.White, w - 46, Painter.Title);
            }
            // Whatever has the focus stands before the others, with an edge of light.
            if (lift > 0) Paint.Surface(area, 22, default, 0, Palette.White with { A = lift }, 4);
        }
    }
}
