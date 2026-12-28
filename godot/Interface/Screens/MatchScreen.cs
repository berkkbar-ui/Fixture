using FootballSim;

// Both captains face each other between their teams, and everything about the match between them stands underneath.
internal sealed class MatchScreen(Menu menu) : Screen(menu)
{
    private const float Band = Top + TeamCard.Height + Gap, High = Bottom - Band, Small = (Right - Left - 4 * Gap - 376) / 4;
    private readonly TeamCard home = new(menu, () => (menu.Fixture, 0), Left, "Home", 0), away = new(menu, () => (menu.Fixture, 1), Right - TeamCard.Width, "Away", 1);
    public override bool Frosted => false;
    public override bool Carded(Row row) => true;
    // Kick off, so that one press is enough.
    public override int First => 2;

    // Online both may have the same club. Here there are two.
    public override void Opened()
    {
        if (Fixture.Teams[0].Club != Fixture.Teams[1].Club) return;
        Fixture.Send(1, Fixture.Known(Club.Unlike(Fixture.Teams[0].Club)));
        Menu.Changed();
    }

    public override void Build()
    {
        Tile(Left, "Opponent", 2, i => i > 0 ? "Player 2" : "Computer", () => Fixture.TwoPlayers ? 1 : 0, i => Fixture.TwoPlayers = i > 0);
        Tile(Left + Small + Gap, "Difficulty", Fixture.Levels.Length, i => Fixture.Levels[i], () => Fixture.Level, i => Fixture.Level = i);
        Button(Left + 2 * (Small + Gap), Band + 8, 376, High - 16, "Kick off", () => Menu.Start(), true);
        Tile(Right - 2 * Small - Gap, "Half length", Fixture.HalfMinutes.Length, i => $"{Fixture.HalfMinutes[i]} min", () => Fixture.Half, i => Fixture.Half = i);
        Tile(Right - Small, "Kick-off time", Stadium.HourNames.Length, i => Stadium.HourNames[i], () => Fixture.Hour, i => Fixture.Hour = i);
        home.Build(Rows);
        away.Build(Rows);
    }

    private void Tile(float x, string name, int count, System.Func<int, string> names, System.Func<int> now, System.Action<int> set) =>
        Choice(x, Band, Small, High, name, new(count, names, now, i => { set(i); Menu.Changed(); }), Look.Tile);

    public override void Behind()
    {
        // How it is played, and the button that begins it, on one bar.
        Card(Left, Band, Right - Left, High);
        home.Behind("Player 1");
        away.Behind(Fixture.TwoPlayers ? "Player 2" : "Computer");
    }

    public override void Over()
    {
        home.Over();
        away.Over();
    }
}
