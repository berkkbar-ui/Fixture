using System;

// One more question before something is lost: nothing else is on the page.
internal sealed class AskScreen(Menu menu) : Screen(menu)
{
    private string question = "", detail = "", yes = "";
    private Action act = () => { };

    public void Put(string question, string detail, string yes, Action act) => (this.question, this.detail, this.yes, this.act) = (question, detail, yes, act);

    // First the answer that loses nothing.
    public override void Build()
    {
        float w = Painter.Width("Stay", Menu.Type, Painter.Name) + Painter.Width(yes, Menu.Type, Painter.Name) + 120 + Gap;
        Capsules(800 - w / 2, 486, ("Stay", "", Menu.Leave), (yes, "", act));
    }

    public override void Behind(float depth)
    {
        Paint.Text(question, 200, 380, 64, Palette.White, 1200, Painter.Title);
        Paint.Text(detail, 200, 430, 25, Palette.Dim, 1200);
    }
}
