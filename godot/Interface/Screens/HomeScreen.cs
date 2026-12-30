using Godot;

// The first page: the match that comes next. One press begins it, and everything about it lies on the shelves below.
internal sealed class HomeScreen(Menu menu) : ShelfScreen(menu)
{
    // Where the name of the game stands on every page, and how high it is.
    public static readonly Vector3 Name = new(Left - 6, 50, 44);
    protected override (Club, Club) Clubs => (Fixture.Club(0), Fixture.Club(1));
    protected override string Line => $"{Stadium.HourNames[Fixture.Hour]}  ·  {Fixture.HalfMinutes[Fixture.Half]} minute halves  ·  {(Fixture.TwoPlayers ? "Two players" : Fixture.Levels[Fixture.Level])}";

    // Online both may have the same club. Here there are two.
    public override void Opened()
    {
        if (Fixture.Teams[0].Club != Fixture.Teams[1].Club) return;
        Fixture.Send(1, Fixture.Known(Club.Unlike(Fixture.Teams[0].Club)));
        Menu.Changed();
    }

    protected override void Fill()
    {
        Capsules(Left, Deeds, ("Kick off", "", () => Menu.Start()), ("Home team", "Your line-up", () => Menu.Squad(0)), ("Away team", "Their line-up", () => Menu.Squad(1)));
        ClubShelf("Your club", "Home", 0);
        ClubShelf("Opponent", "Away", 1);
        (string Name, Pick Pick)[] all =
        [
            ("Played by", new(2, i => i > 0 ? "Player 2" : "Computer", () => Fixture.TwoPlayers ? 1 : 0, i => Fixture.TwoPlayers = i > 0)),
            ("Difficulty", new(Fixture.Levels.Length, i => Fixture.Levels[i], () => Fixture.Level, i => Fixture.Level = i)),
            ("Half length", new(Fixture.HalfMinutes.Length, i => $"{Fixture.HalfMinutes[i]} minutes", () => Fixture.Half, i => Fixture.Half = i)),
            ("Kick-off time", new(Stadium.HourNames.Length, i => Stadium.HourNames[i], () => Fixture.Hour, i => Fixture.Hour = i))
        ];
        Shelf("Match", all.Length, (i, area) => new(area, all[i].Name, Look.Tile, null, all[i].Pick with { Set = value => { all[i].Pick.Set(value); Menu.Changed(); } }));
    }
}
