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
        Entry(Middle, "Stay", Menu.Leave);
        Entry(Middle + Step, yes, act);
    }

    private const float Middle = 420;

    public override void Behind()
    {
        Paint.Text(question, Left + 22, Middle - 90, 56, Palette.White, 0, Painter.Title);
        Paint.Text(detail, Left + 24, Middle - 40, 25, Palette.Dim);
    }
}
