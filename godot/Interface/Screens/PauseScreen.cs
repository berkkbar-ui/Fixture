using System;

// Over the match as it stands: how it stands with the figures of both sides, and under that a list of what can be done. The pause and the end of a match are the same page with other words.
internal abstract class ScoreScreen(Menu menu) : Screen(menu)
{
    public override bool Covers => false;
    protected abstract string Title { get; }

    protected void Fill(params (string Name, Action Act)[] all)
    {
        for (int i = 0; i < all.Length; i++) Entry(MatchScreen.Lines + 24 + i * Step, all[i].Name, all[i].Act);
    }

    public override void Behind()
    {
        Paint.Dusk(Painter.All, .62f, .62f, .62f, .62f);
        if (Menu.Match != null) Facts.Table(Paint, Menu.Playing!, Menu.Match, Title, MatchScreen.Clubs + 24);
    }
}

internal sealed class PauseScreen(Menu menu) : ScoreScreen(menu)
{
    protected override string Title => Hud.Clock(Menu.Match!);

    public override void Build() => Fill(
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
