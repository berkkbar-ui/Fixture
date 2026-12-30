using System;

// Over the match as it stands: who plays whom, a line of its time with what has happened on it, what can be done, and the figures. As a film is paused, and not left. The pause and the end of
// a match are the same page with other words.
internal abstract class ScoreScreen(Menu menu) : Screen(menu)
{
    private const float Deeds = 690;
    public override bool Covers => false;
    protected abstract string Title { get; }

    protected void List(params (string Name, Action Act)[] all) => Capsules(Left, Deeds, [.. Array.ConvertAll(all, a => (a.Name, "", a.Act))]);

    public override void Behind(float depth)
    {
        Dusk(0, 260);
        if (Menu.Match == null) return;
        Facts.Story(Paint, Menu.Playing!, Menu.Match, Title, 560);
        Facts.Figures(Paint, Menu.Match, 818);
    }
}

internal sealed class PauseScreen(Menu menu) : ScoreScreen(menu)
{
    protected override string Title => Hud.Clock(Menu.Match!);

    public override void Build() => List(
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
