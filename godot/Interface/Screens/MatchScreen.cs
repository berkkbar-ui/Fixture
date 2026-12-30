using Godot;
using FootballSim;
using System;

// One thing about a match that can be chosen: its name, its values, and a sign and a word for each of them. Side: whose club it is, or -1 if it is none.
internal sealed record Term(string Name, Pick Pick, Func<int, Sign> Sign, Func<int, string> Word, int Side = -1);

// A match as a page of its own, all of it in one view. Both captains stand at the right in the light of the ground. At the left is who plays whom, with a line about how, and what to do. Along
// the lower edge lies one row of tiles, one for each thing that can be chosen. Pressing a tile puts its choices in the place of that row: what the cursor stands on is seen at once in the
// picture behind, a press keeps it, and going back leaves everything as it was. The first page and the break before a match with a friend are both made of it.
internal abstract class MatchScreen(Menu menu) : Screen(menu)
{
    protected const float Deeds = 494;
    private const float Heading = 652, Tiles = 676, TileHigh = 172, Between = 20;
    private Term[] terms = [];
    // The one whose choices lie there now, or -1, where they begin, and how everything was before.
    private int part = -1, start;
    private (Lineup Home, Lineup Away, int Value) before;
    public override bool Covers => false;
    protected bool Choosing => part >= 0;

    protected abstract (Club Home, Club Away) Clubs { get; }
    protected abstract string Line { get; }
    // What is said beside the name of a club.
    protected abstract string Beside(int side);
    protected virtual bool Told => true;
    // What to do, on the line under the names, and what can be chosen.
    protected abstract void Fill();
    protected abstract Term[] Terms();

    public override int First => Choosing ? start + Math.Max(0, terms[part].Pick.Now()) : 0;
    public override string Way => Choosing ? "Cancel" : base.Way;

    public sealed override void Build()
    {
        var now = Terms();
        // Nothing can be chosen any more, because the friend has left.
        if (part >= now.Length) Closed();
        terms = now;
        if (!Choosing) Fill();
        start = Rows.Count;
        if (Choosing)
        {
            var term = terms[part];
            for (int i = 0; i < term.Pick.Count; i++)
            {
                int value = i;
                Rows.Add(new(Place(i, Math.Max(4, term.Pick.Count)), term.Pick.Name(i), Look.Tile, () => Close(true), Value: () => value == before.Value ? "chosen" : ""));
            }
        }
        else
            for (int i = 0; i < terms.Length; i++)
            {
                int at = i;
                Rows.Add(new(Place(i, 6), terms[i].Name, Look.Tile, () => Choose(at), Value: () => terms[at].Pick.Text));
            }

        static Rect2 Place(int i, int of)
        {
            float w = (Right - Left - (of - 1) * Between) / of;
            return new(Left + i * (w + Between), Tiles, w, TileHigh);
        }
    }

    private void Choose(int at)
    {
        part = at;
        before = (Fixture.Teams[0], Fixture.Teams[1], terms[at].Pick.Now());
        Menu.Renew();
    }

    // Keeps what the cursor stands on, or goes back to what was there before.
    private void Close(bool keep)
    {
        var term = terms[part];
        if (!keep) Restore(term);
        part = -1;
        if (keep) Menu.Changed();
        Menu.Renew(term.Name);
    }

    private void Restore(Term term)
    {
        if (term.Side < 0) term.Pick.Set(before.Value);
        else
        {
            Fixture.Send(0, before.Home);
            Fixture.Send(1, before.Away);
        }
    }

    // The picture behind shows what the cursor stands on. Each choice begins from what was there before, so that passing by a club changes nothing for the other side.
    public override void Moved()
    {
        if (!Choosing) return;
        Restore(terms[part]);
        if (Menu.Cursor - start != before.Value) terms[part].Pick.Set(Menu.Cursor - start);
    }

    public override void Opened() => part = -1;

    public override void Closed()
    {
        if (Choosing) Restore(terms[part]);
        part = -1;
    }

    public override bool Take(Key key, JoyButton pad)
    {
        // Straight on from a choice: it is kept.
        if (Choosing && pad == JoyButton.Start) Close(true);
        return false;
    }

    public override bool Back()
    {
        if (!Choosing) return false;
        Close(false);
        return true;
    }

    // A club as something to choose. swap: two teams at one machine are two clubs, so whoever takes the other one's gives him his own. Friends online may both play for the same one.
    protected Term Whose(string name, int side, bool swap) => new(name, new(Club.All.Length, i => Club.All[i].Name, () => Fixture.Teams[side].Club, i =>
    {
        if (Fixture.Teams[side].Club == i) return;
        if (swap && i == Fixture.Teams[1 - side].Club) Fixture.Send(1 - side, Fixture.Teams[side]);
        Fixture.Send(side, Fixture.Known(i));
    }), _ => Icon.Team, i => Club.All[i].Ground, side);

    protected Term Minutes => new("Half length", new(Fixture.HalfMinutes.Length, i => $"{Fixture.HalfMinutes[i]} minutes", () => Fixture.Half, i => Fixture.Half = i), _ => Icon.Wait, i => $"A match of about {Fixture.HalfMinutes[i] * 2 + 2} minutes");

    public override void Behind()
    {
        Dusk(420);
        var all = Painter.All;
        var dark = Palette.Night with { A = .86f };
        Paint.Shade(all.Position.X, 330, all.Position.Y, all.End.Y, dark, dark);
        Paint.Shade(330, 900, all.Position.Y, all.End.Y, dark, Palette.Night with { A = 0 });
    }

    public override void Body()
    {
        if (!Told) return;
        var (home, away) = Clubs;
        for (int side = 0; side < 2; side++)
        {
            var club = side == 0 ? home : away;
            const float block = 92;
            float y = 176 + side * (block + 18);
            // Each club has a block of its colour with its crest, as in the score of a match.
            Paint.Surface(new(Left, y, block, block), 22, club.Shirt);
            Paint.Crest(club, Left + block / 2, y + block / 2, .71f);
            Paint.Text(club.Name, Left + block + 26, y + 74, 80, Palette.White, 0, Painter.Title);
            float after = Left + block + 26 + Painter.Width(club.Name, 80, Painter.Title);
            Paint.Text(Beside(side), after + 24, y + 74, 30, Palette.Dim, 0, Painter.Figures);
        }
        Paint.Text(Line, Left, 440, 25, Palette.White with { A = .85f }, 0, Painter.Name);
        if (Choosing) Paint.Text(terms[part].Name, Left, Heading, 32, Palette.White, 0, Painter.Title);
    }

    public override void Over()
    {
        for (int i = start; i < Rows.Count; i++)
        {
            float lift = Menu.Lift(i);
            var term = terms[Choosing ? part : i - start];
            int value = Choosing ? i - start : term.Pick.Now();
            var area = Rows[i].Area.Grow(8 * lift);
            if (term.Side >= 0) Side(area, Club.All[value], term, lift, Rows[i].Says == "chosen");
            else Plain(area, term, value, lift, Rows[i].Says == "chosen");
        }
    }

    // A club in its own colour. What has the focus gets an edge of light, because the colour has to stay.
    private void Side(Rect2 area, Club club, Term term, float lift, bool chosen)
    {
        var (x, y, w, h) = (area.Position.X, area.Position.Y, area.Size.X, area.Size.Y);
        var print = Palette.On(club.Shirt);
        Paint.Surface(area, 24, club.Shirt, 1.6f * lift);
        if (Choosing)
        {
            Paint.Crest(club, x + 78, y + h / 2, 1.02f + .05f * lift);
            Paint.Fit(club.Name, x + 150, y + h / 2 - 4, 30, print, w - 164, Painter.Title);
            Paint.Fit(term.Word(club.Index), x + 150, y + h / 2 + 25, 19, print, w - 164, Painter.Body);
            if (chosen) Chosen(area, print, club.Shirt);
        }
        else
        {
            Paint.Crest(club, x + w - 62, y + 62, .84f + .05f * lift);
            Paint.Text(term.Name, x + 22, y + h - 58, 19, print, 0, Painter.Name);
            Paint.Fit(club.Name, x + 21, y + h - 24, 30, print, w - 40, Painter.Title);
        }
        if (lift > 0) Paint.Surface(area.Grow(4), 28, default, 0, Palette.White with { A = lift }, 4);
    }

    private void Plain(Rect2 area, Term term, int value, float lift, bool chosen)
    {
        var (x, y, w, h) = (area.Position.X, area.Position.Y, area.Size.X, area.Size.Y);
        bool dark = lift > .4f;
        var (ink, quiet) = dark ? (Palette.Night, new Color(Palette.Night, .7f)) : (Palette.White, Palette.White with { A = .75f });
        Paint.Surface(area, 24, Palette.Rest.Lerp(Palette.White, lift), 1.6f * lift);
        Paint.Icon(term.Sign(value), x + 42, y + 44, 38, ink);
        Paint.Text(Choosing ? term.Pick.Name(value) : term.Name, x + 22, y + h - 58, Choosing ? 30 : 19, Choosing ? ink : quiet, 0, Choosing ? Painter.Title : Painter.Name);
        Paint.Fit(Choosing ? term.Word(value) : term.Pick.Name(value), x + 21, y + h - 24, Choosing ? 19 : 30, Choosing ? quiet : ink, w - 40, Choosing ? Painter.Body : Painter.Title);
        if (chosen) Chosen(area, ink, dark ? Palette.White : Palette.Night);
    }

    // Which one it was until now.
    private void Chosen(Rect2 area, Color ink, Color mark)
    {
        Paint.Dot(area.End.X - 32, area.Position.Y + 32, 14, ink);
        Paint.Tick(area.End.X - 32, area.Position.Y + 31, 6, mark);
    }
}
