using System;

// Over the match as it stands, and made like the page on which it began: at the left who plays whom and how it stands, with what can be done under it, and along the lower edge the line of its
// time and the figures. The pause and the end of a match are the same page with other words.
internal abstract class ScoreScreen(Menu menu) : Screen(menu)
{
    public override bool Covers => false;
    protected abstract string Title { get; }

    protected void List(params (string Name, Action Act)[] all) => Capsules(Left, MatchScreen.Deeds, [.. Array.ConvertAll(all, a => (a.Name, "", a.Act))]);

    public override void Behind()
    {
        Dusk(420);
        Facts.Side(Paint);
        if (Menu.Match == null) return;
        Facts.Score(Paint, Menu.Playing!, Menu.Match, Title, MatchScreen.Names);
        Facts.Story(Paint, Menu.Playing!, Menu.Match, 672);
        Facts.Figures(Paint, Menu.Match, Menu.Playing!, 762);
    }
}

internal sealed class PauseScreen(Menu menu) : ScoreScreen(menu)
{
    private bool Practice => Menu.Match?.Practice == true;
    protected override string Title => Practice ? "Practice" : Hud.Clock(Menu.Match!);

    public override void Build()
    {
        if (Practice) List(("Resume", () => Menu.Resume()), ("Controls", () => Menu.Enter(Menu.Page.Keys)), ("Settings", () => Menu.Enter(Menu.Page.Settings)), ("Leave practice", () => Menu.Quit()));
        else Whole();
    }

    private void Whole() => List(
        ("Resume", () => Menu.Resume()),
        ("Team and tactics", () => Menu.Squad(Menu.Playing!.Seat)),
        ("Controls", () => Menu.Enter(Menu.Page.Keys)),
        ("Settings", () => Menu.Enter(Menu.Page.Settings)),
        ("Leave match", () => Menu.Ask("Leave the match?", Menu.Online.Line != null ? "The other player goes on against the computer." : "It cannot be continued later.", "Leave", () => Menu.Quit())));

    public override bool Back()
    {
        Menu.Resume();
        return true;
    }
}
