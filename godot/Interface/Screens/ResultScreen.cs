// After a match, under its result: once more, at a level that fits better if it was one-sided, or back to the menu.
internal sealed class ResultScreen(Menu menu) : Screen(menu)
{
    // The goals by which the person at this machine has won.
    public int Margin;
    private const float Y = 734, Wide = 360, High = 62, Middle = 800 - Wide / 2;
    public override bool Frosted => false;
    public override bool Whole => true;
    // The figures of the match stand over this page, so it is dark only below them.
    public override void Dim() => Paint.Dusk(new(Painter.All.Position.X, 820, Painter.All.Size.X, Painter.All.End.Y - 820), .3f, .3f, .8f, .8f);
    private bool Online => Menu.Online.Line != null;
    // Online: whether the friend has left, and whether he wants to play again.
    private (bool Gone, bool Invited) shown;
    private (bool, bool) Now => (Online && Menu.Online.Gone, Menu.Online.Invited);

    public override void Build()
    {
        shown = Now;
        if (shown.Gone)
        {
            Button(Middle, Y, Wide, High, "Main menu", () => Menu.Quit(), true);
            return;
        }
        int? fit = Online ? null : Fixture.Fitting(Margin);
        float x = fit == null ? Middle - (Wide + Gap) / 2 : Middle - Wide - Gap;
        Button(x, Y, Wide, High, "Rematch", () => Menu.Start(), true);
        if (fit is int level) Button(Middle, Y, Wide, High, "Rematch, " + Fixture.Levels[level], () =>
        {
            Fixture.Level = level;
            Menu.Changed();
            Menu.Start();
        });
        Button(2 * Middle - x, Y, Wide, High, "Main menu", () => Menu.Quit());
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
        if (say == "") return;
        float w = Painter.Width(say, 20) + 56;
        Paint.Box(800 - w / 2, 120, w, 40, Palette.Veil, Painter.Pill);
        Paint.Text(say, 800 - w / 2, 147, 20, Palette.White, w);
    }

    public override bool Back()
    {
        Menu.Quit();
        return true;
    }
}
