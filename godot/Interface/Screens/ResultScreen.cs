// After a match: once more, at a level that fits better if it was one-sided, or back to the menu.
internal sealed class ResultScreen(Menu menu) : ScoreScreen(menu)
{
    // The goals by which the person at this machine has won.
    public int Margin;
    protected override string Title => "Full time";
    private bool Online => Menu.Online.Line != null;
    // Online: whether the friend has left, and whether he wants to play again.
    private (bool Gone, bool Invited) shown;
    private (bool, bool) Now => (Online && Menu.Online.Gone, Menu.Online.Invited);

    public override void Build()
    {
        shown = Now;
        if (shown.Gone)
        {
            Fill(("Main menu", () => Menu.Quit()));
            return;
        }
        int? fit = Online ? null : Fixture.Fitting(Margin);
        (string, System.Action) again = ("Rematch", () => Menu.Start()), home = ("Main menu", () => Menu.Quit());
        if (fit is int level) Fill(again, ("Rematch, " + Fixture.Levels[level], () =>
        {
            Fixture.Level = level;
            Menu.Changed();
            Menu.Start();
        }), home);
        else Fill(again, home);
    }

    public override bool Stale()
    {
        if (!Online || shown == Now) return false;
        Menu.Renew(Menu.RowName);
        return true;
    }

    public override void Over()
    {
        string say = shown.Gone ? "Your friend has left" : shown.Invited ? "Your friend wants a rematch" : "";
        if (say != "") Tell(say, Left, MatchScreen.Lines + 24 + 3 * Step + 20);
    }

    public override bool Back()
    {
        Menu.Quit();
        return true;
    }
}
