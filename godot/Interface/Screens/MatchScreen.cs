using System.Collections.Generic;

// A match before it begins, as one list at the left: the two clubs, how it is played, and what begins it. Up and down go through the list, left and right change what the cursor stands on, and
// the picture shows it at once. The main button on a club leads to its line-up. The captains stand at the right. The first page and the break before a match with a friend are both made of it.
internal abstract class MatchScreen(Menu menu) : Screen(menu)
{
    // Where the clubs stand, and what is in the list under them.
    public const float Clubs = 146, Lines = 400;
    public override bool Covers => false;
    protected abstract Fixture Shown { get; }
    // What is said at the end of a club's row, and whether a club is there to be seen.
    protected abstract string Beside(int side);
    protected virtual bool Told => true;

    // A club that can be changed. alone: whether nobody else may have the same one. Then his is left out.
    protected void Side(string name, int side, bool alone)
    {
        var pick = new Pick(Club.All.Length, i => Club.All[i].Name, () => Fixture.Teams[side].Club, i =>
        {
            Fixture.Send(side, Fixture.Known(i));
            Menu.Changed();
        });
        Rows.Add(new(new(Left - 14, Clubs + side * Facts.Pitch - 10, Wide + 28, Facts.Block + 20), name, Look.Bare, () => Menu.Squad(side), pick, Turn: by =>
        {
            int to = Turned(pick.Now(), by, pick.Count);
            pick.Set(alone && to == Fixture.Teams[1 - side].Club ? Turned(to, by, pick.Count) : to);
        }));
    }

    protected Pick Minutes => new(Fixture.HalfMinutes.Length, i => $"{Fixture.HalfMinutes[i]} minutes", () => Fixture.Half, i =>
    {
        Fixture.Half = i;
        Menu.Changed();
    });

    private bool OnClub => Menu.Row is { Look: Look.Bare };
    public override IEnumerable<(string, string)> More => OnClub ? [("A", "Line-up")] : [];

    public override void Behind() => Dusk();

    public override void Over()
    {
        if (!Told) return;
        for (int side = 0; side < 2; side++)
        {
            int row = Rows.FindIndex(r => r.Look == Look.Bare && r.Area.Position.Y == Clubs + side * Facts.Pitch - 10);
            bool on = row >= 0 && row == Menu.Cursor;
            if (on) Paint.Surface(Rows[row].Area, 18, Palette.White);
            var ink = on ? Palette.Night : Palette.White;
            float y = Clubs + side * Facts.Pitch;
            Facts.Side(Paint, Shown.Club(side), y, ink);
            if (!on)
            {
                Paint.Text(Beside(side), Left + Wide - 48, y + 54, 25, Palette.Dim, -1, Painter.Figures);
                continue;
            }
            Paint.Arrow(Left + Wide - 56, y + Facts.Block / 2, -1, 11, ink);
            Paint.Arrow(Left + Wide - 14, y + Facts.Block / 2, 1, 11, ink);
        }
    }
}
