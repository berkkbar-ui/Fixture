using Godot;
using FootballSim;

// The first page: what there is to do in four words, the next fixture under them on a pitch of its own, and beside them on the pitch, in full light, the captain of the player's club.
internal sealed class HomeScreen(Menu menu) : Screen(menu)
{
    // The panel, and the space between its edge and what stands in it.
    private const float Side = 24, Wide = 560, Pad = 40, Upper = 180, High = 72, Sheet = 24, Field = 516, Tall = 268;
    public override bool Frosted => false;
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
        Paint.Glass(new(Side, Sheet, Wide, 900 - 2 * Sheet), Painter.Round + 6, Palette.Pane, 1);
        Paint.Logo(Side + Pad, 74, 64);
        Next();
        Captain();
    }

    // Who will play whom, and how, as it was chosen last.
    private void Next()
    {
        const float x = Side + Pad - 22, w = Wide - 2 * Pad + 44, half = w / 2, strip = w / 8, middle = Field + 116;
        // Seen from above, with the halfway line between the two.
        Paint.Surface(new(x, Field, w, Tall), Painter.Corner + 4, Palette.Turf);
        for (int i = 1; i < 8; i += 2) if (i < 7) Paint.Box(x + i * strip, Field, strip, Tall, Palette.Mown);
        var chalk = new Color(Colors.White, .75f);
        Paint.Box(x + half - 1.5f, Field, 3, Tall, chalk);
        Paint.Arc(x + half, middle, 64, 0, Mathf.Tau, chalk, 3);
        Paint.Dot(x + half, middle, 6, chalk);
        for (int side = 0; side < 2; side++)
        {
            float left = x + side * half;
            Paint.Crest(Fixture.Club(side), left + half / 2 + (side == 0 ? -20 : 20), middle - 22, .92f);
            Paint.Text(Fixture.Club(side).Name, left + (side == 0 ? -20 : 20), middle + 66, 25, Colors.White, half, Painter.Name);
        }
        string how = $"{Stadium.HourNames[Fixture.Hour]}, {Fixture.HalfMinutes[Fixture.Half]} min halves", level = Fixture.Levels[Fixture.Level];
        Paint.Text(how, x, Field + Tall - 26, 17, Colors.White, half);
        Paint.Text(level, x + half, Field + Tall - 26, 17, Colors.White, half);
    }

    // Who stands there, and for whom, as the match shows whoever has the ball.
    private void Captain()
    {
        int captain = Fixture.Captain(0);
        var club = Fixture.Club(0);
        string name = Fixture.Player(captain), role = $"Captain, {club.Name}";
        const float high = 84, inner = 10;
        float w = high + 34 + Mathf.Max(Painter.Width(name, 28, Painter.Name), Painter.Width(role, 17)), x = 1600 - Side - w, y = 900 - Side - high;
        Paint.Glass(new(x, y, w, high), Painter.Round, Palette.Pane);
        Paint.Box(x + inner, y + inner, high - 2 * inner, high - 2 * inner, club.Shirt, Painter.Corner);
        Paint.Text(Painter.Number(Fixture.Number(captain)), x + inner, y + 53, 30, club.Print, high - 2 * inner, Painter.Figures);
        Paint.Text(name, x + high + 8, y + 40, 28, Palette.Ink, 0, Painter.Name);
        Paint.Text(role, x + high + 8, y + 64, 17, Palette.Quiet);
    }
}
