using Godot;

// The first page: the match that comes next. One press begins it.
internal sealed class HomeScreen(Menu menu) : MatchScreen(menu)
{
    // Where the name of the game stands on every page, and how high it is.
    public static readonly Vector3 Name = new(Left - 6, 50, 44);
    protected override (Club, Club) Clubs => (Fixture.Club(0), Fixture.Club(1));
    protected override string Beside(int side) => Painter.Number(Fixture.Teams[side].Rating);

    // Online both may have the same club. Here there are two.
    public override void Opened()
    {
        if (Fixture.Teams[0].Club != Fixture.Teams[1].Club) return;
        Fixture.Send(1, Fixture.Known(Club.Unlike(Fixture.Teams[0].Club)));
        Menu.Changed();
    }

    protected override (string, System.Action) Deed => ("Kick off", () => Menu.Start());

    protected override Term[] Terms() =>
    [
        Whose("Your club", 0, true),
        Whose("Opponent", 1, true),
        new("Played by", new(2, i => i > 0 ? "Player 2" : "Computer", () => Fixture.TwoPlayers ? 1 : 0, i => Fixture.TwoPlayers = i > 0), i => i > 0 ? Icon.Pad : Icon.Picture),
        new("Difficulty", new(Fixture.Levels.Length, i => Fixture.Levels[i], () => Fixture.Level, i => Fixture.Level = i), _ => Icon.Bars),
        Minutes,
        new("Time of day", new(Stadium.HourNames.Length, i => Stadium.HourNames[i], () => Fixture.Hour, i => Fixture.Hour = i), i => i == 0 ? Icon.Sun : i == 1 ? Icon.Dawn : Icon.Moon)
    ];
}
