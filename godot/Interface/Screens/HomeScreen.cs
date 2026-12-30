using Godot;

// The first page: the match that comes next. One press begins it.
internal sealed class HomeScreen(Menu menu) : MatchScreen(menu)
{
    // Where the name of the game stands on every page, and how high it is.
    public static readonly Vector3 Name = new(Left - 6, 50, 44);
    protected override Fixture Shown => Fixture;
    protected override string Beside(int side) => Painter.Number(Fixture.Teams[side].Rating);
    // To begin, which most people want.
    public override int First => Rows.Count - 1;

    // Online both may have the same club. Here there are two.
    public override void Opened()
    {
        if (Fixture.Teams[0].Club != Fixture.Teams[1].Club) return;
        Fixture.Send(1, Fixture.Known(Club.Unlike(Fixture.Teams[0].Club)));
        Menu.Changed();
    }

    public override void Build()
    {
        Side("Home", 0, true);
        Side("Away", 1, true);
        (string Name, Pick Pick)[] all =
        [
            ("Opponent", new(2, i => i > 0 ? "Player 2" : "Computer", () => Fixture.TwoPlayers ? 1 : 0, i => Fixture.TwoPlayers = i > 0)),
            ("Difficulty", new(Fixture.Levels.Length, i => Fixture.Levels[i], () => Fixture.Level, i => Fixture.Level = i)),
            ("Half length", Minutes),
            ("Time of day", new(Stadium.HourNames.Length, i => Stadium.HourNames[i], () => Fixture.Hour, i => Fixture.Hour = i))
        ];
        for (int i = 0; i < all.Length; i++)
        {
            var pick = all[i].Pick;
            Entry(Lines + i * Step, all[i].Name, null, pick with { Set = to => { pick.Set(to); Menu.Changed(); } });
        }
        Primary(Lines + all.Length * Step + 30, "Kick off", () => Menu.Start());
    }
}
