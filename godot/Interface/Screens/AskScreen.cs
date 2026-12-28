using Godot;
using System;

// One more question before something is lost.
internal sealed class AskScreen(Menu menu) : Screen(menu)
{
    private const float Edge = 452, Upper = 300, Wide = 696, Inner = 28, Half = (Wide - 2 * Inner - Gap) / 2;
    private string question = "", detail = "", yes = "";
    private Action act = () => { };
    public override float Cover => .72f;
    public override bool Carded(Row row) => true;
    // The answer that loses nothing.
    public override int First => 1;

    public void Put(string question, string detail, string yes, Action act) => (this.question, this.detail, this.yes, this.act) = (question, detail, yes, act);

    public override void Build()
    {
        Button(Edge + Inner, Upper + 168, Half, 72, yes, act);
        Button(Edge + Inner + Half + Gap, Upper + 168, Half, 72, "Stay", Menu.Leave, true);
    }

    public override void Behind()
    {
        Paint.Surface(new(Edge, Upper, Wide, 268), Painter.Round, new(Palette.Tile, 1), 1);
        Paint.Text(question, Edge + Inner + 4, Upper + 74, 36, Palette.Ink, 0, Painter.Name);
        Paint.Text(detail, Edge + Inner + 4, Upper + 118, 21, Palette.Quiet);
    }
}
