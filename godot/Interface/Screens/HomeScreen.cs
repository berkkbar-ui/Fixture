using Godot;
using FootballSim;

// The first page: what there is to do in four words, the next fixture under them, and beside them on the pitch, in full light, the captain of the player's club.
internal sealed class HomeScreen(Menu menu) : Screen(menu)
{
    // The panel, and the space between its edge and what stands in it.
    private const float Side = 24, Wide = 560, Pad = 40, Upper = 188, High = 74, Sheet = 24, Card = 548, Tall = 224;
    public override float Cover => 0;
    public override bool Whole => true;
    public override bool Banded => false;
    public override float Edge => Side + Wide - Pad;

    // Another kind of match is another word here.
    public override void Build()
    {
        (string Name, System.Action Act)[] all =
        [
            ("Kick off", () => Menu.Enter(Menu.Page.Setup)),
            ("Play online", () => Menu.Enter(Menu.Page.Online)),
            ("My team", () => Menu.Squad(0)),
            ("Settings", () => Menu.Enter(Menu.Page.Settings))
        ];
        for (int i = 0; i < all.Length; i++) Rows.Add(new(new(Side + Pad - 22, Upper + i * (High + 6), Wide - 2 * Pad + 44, High), all[i].Name, Look.Item, all[i].Act));
    }

    public override void Behind()
    {
        Paint.Surface(new(Side, Sheet, Wide, 900 - 2 * Sheet), Painter.Round + 6, Palette.Tile, 1);
        Paint.Logo(Side + Pad, 76, 48, Palette.Ink);
        Next();
        Captain();
    }

    // Who will play whom, and how, as it was chosen last.
    private void Next()
    {
        const float x = Side + Pad - 22, w = Wide - 2 * Pad + 44, inner = 22;
        Paint.Surface(new(x, Card, w, Tall), Painter.Corner + 3, Palette.Paper);
        Paint.Text("Next fixture", x + inner, Card + 38, 17, Palette.Quiet);
        for (int side = 0; side < 2; side++)
        {
            float y = Card + 82 + side * 58;
            Paint.Crest(Fixture.Club(side), x + inner + 17, y, .42f);
            Paint.Text(Fixture.Club(side).Name, x + inner + 50, y + 9, 25, Palette.Ink, 0, Painter.Name);
            Paint.Text(Painter.Number(Fixture.Teams[side].Rating), x + w - inner, y + 9, 25, Palette.Ink, -1, Painter.Figures);
        }
        Paint.Text($"{Stadium.HourNames[Fixture.Hour]}, {Fixture.HalfMinutes[Fixture.Half]} minute halves, {Fixture.Levels[Fixture.Level]}", x + inner, Card + Tall - 22, 17, Palette.Quiet);
    }

    // Who stands there, and for whom, as the match shows whoever has the ball.
    private void Captain()
    {
        int captain = Fixture.Captain(0);
        var club = Fixture.Club(0);
        string name = Fixture.Player(captain), role = $"Captain, {club.Name}";
        const float high = 84, inner = 10;
        float w = high + 34 + Mathf.Max(Painter.Width(name, 28, Painter.Name), Painter.Width(role, 17)), x = 1600 - Side - w, y = 900 - Side - high;
        Paint.Card(x, y, w, high);
        Paint.Box(x + inner, y + inner, high - 2 * inner, high - 2 * inner, club.Shirt, Painter.Corner);
        Paint.Text(Painter.Number(Fixture.Number(captain)), x + inner, y + 53, 30, club.Print, high - 2 * inner, Painter.Figures);
        Paint.Text(name, x + high + 8, y + 40, 28, Palette.Ink, 0, Painter.Name);
        Paint.Text(role, x + high + 8, y + 64, 17, Palette.Quiet);
    }
}
