using Godot;
using FootballSim;

// The first page: what there is to do on a few plain tiles, and beside them on the pitch, in full light, the captain of the player's club.
internal sealed class HomeScreen(Menu menu) : Screen(menu)
{
    private const float Wide = 820, Upper = 196;
    public override float Cover => 0;
    public override bool Whole => true;
    public override int Rounding(Row row) => Painter.Round;

    // One large tile and a row of small ones. Another kind of match is another tile here.
    public override void Build()
    {
        const float high = 300, narrow = (Wide - 2 * Gap) / 3, low = 190, second = Upper + high + Gap;
        Tile(Left, Upper, Wide, high, "Kick off", () => Menu.Enter(Menu.Page.Setup), "Against the computer, or two at this machine");
        // Down from the large tile leads to the middle one: three presses open a match online.
        Tile(Left, second, narrow, low, "My team", () => Menu.Squad(0), $"{Fixture.Club(0).Name}, {Fixture.Shapes[(int)Fixture.Teams[0].Shape]}");
        Tile(Left + narrow + Gap, second, narrow, low, "Play online", () => Menu.Enter(Menu.Page.Online), "A friend and a code");
        Tile(Left + 2 * (narrow + Gap), second, narrow, low, "Settings", () => Menu.Enter(Menu.Page.Settings), "Picture, sound, controls");

        void Tile(float x, float y, float w, float h, string name, System.Action act, string help) => Rows.Add(new(new(x, y, w, h), name, Look.Bare, act, Help: help));
    }

    // The stadium sinks into the dark behind the tiles and nowhere else: nothing lies over the man.
    public override void Behind()
    {
        Color dark = Palette.Coal, clear = new(dark, 0);
        const float from = 480, to = 1040, step = (to - from) / 16;
        Paint.Box(-400, -200, 400 + from, 1300, new(dark, Deep(from)));
        for (float x = from; x < to; x += step) Paint.Shade(x, -200, step, 1300, new(dark, Deep(x)), new(dark, Deep(x + step)));

        static float Deep(float x) => .97f * (1 - Mathf.SmoothStep(from, to, x));
    }

    public override void Over()
    {
        Paint.Logo(Left, 66, 78);
        for (int i = 0; i < Rows.Count; i++) Tile(i);
        Captain();
    }

    private void Tile(int i)
    {
        var (row, large) = (Rows[i], i == 0);
        // How far the light has come to this tile, from 0 to 1.
        float on = 1 - Mathf.Clamp((Menu.Light.GetCenter() - row.Area.GetCenter()).Length() / 160, 0, 1);
        Paint.Surface(row.Area, Painter.Round, Palette.Tile.Lerp(Palette.Lifted, on), on, Palette.Hair, 1);
        float x = row.Area.Position.X + (large ? 34 : 24), low = row.Area.End.Y - (large ? 34 : 26);
        Paint.Text(row.Help, x, low, large ? 21 : 17, Palette.Ash.Lerp(Palette.Chalk, on * .6f));
        if (large) Paint.Text(Painter.Capitals(row.Name), x - 2, low - 38, 68, Palette.Chalk, 0, Painter.Title);
        else Paint.Text(row.Name, x, low - 30, 28, Palette.Chalk, 0, Painter.Name);
        var ink = Palette.Ash.Lerp(Palette.Grass, on);
        if (large) Fixtures(row.Area);
        else Sign(i, x + 20, row.Area.Position.Y + 48, ink);
    }

    // What a small tile is about, 40 units wide: a shirt, a globe, three sliders.
    private void Sign(int i, float x, float y, Color ink)
    {
        const float line = 3, r = 19;
        switch (i)
        {
            case 2:
                Paint.Arc(x, y, r, 0, Mathf.Tau, ink, line);
                Paint.Line(x - r, y, x + r, y, ink, line);
                for (int k = 0; k < globe.Length; k++) globe[k] = new(x + 8.5f * Mathf.Cos(k * Mathf.Tau / 32), y + r * Mathf.Sin(k * Mathf.Tau / 32));
                Paint.Board.DrawPolyline(globe, ink, line, true);
                break;
            case 1:
                for (int k = 0; k < shirt.Length; k++) shirt[k] = new Vector2(x, y) + Shirt[k % Shirt.Length];
                Paint.Board.DrawPolyline(shirt, ink, line, true);
                break;
            default:
                for (int k = 0; k < 3; k++)
                {
                    float at = y + (k - 1) * 13, knob = x + (k == 1 ? 8 : -7);
                    Paint.Line(x - r, at, x + r, at, ink, line);
                    Paint.Dot(knob, at, 5.5f, ink);
                }
                break;
        }
    }
    private static readonly Vector2[] Shirt = [new(-7, -18), new(-20, -11), new(-15, 0), new(-10, -3), new(-10, 18), new(10, 18), new(10, -3), new(15, 0), new(20, -11), new(7, -18), new(0, -12)];
    private readonly Vector2[] shirt = new Vector2[Shirt.Length + 1], globe = new Vector2[33];

    // Who will play whom, as it was chosen last.
    private void Fixtures(Rect2 area)
    {
        const float apart = 190;
        float x = area.End.X - 118 - apart, y = area.Position.Y + 90;
        Paint.Label("Next match", area.Position.X + 34, area.Position.Y + 48, 16, Palette.Ash);
        for (int side = 0; side < 2; side++)
        {
            Paint.Crest(Fixture.Club(side), x + side * apart, y, 1);
            Paint.Text(Fixture.Club(side).Name, x + side * apart - apart / 2, y + 88, 20, Palette.Chalk, apart, Painter.Name);
        }
        Paint.Text("v", x, y + 9, 26, Palette.Ash, apart, Painter.Name);
    }

    // Who stands there, and for whom, as the match shows whoever has the ball.
    private void Captain()
    {
        int captain = Fixture.Captain(0);
        var club = Fixture.Club(0);
        string name = Fixture.Player(captain), role = $"Captain, {club.Name}";
        const float high = 72, y = Menu.Band - 28 - high;
        float w = high + 40 + Mathf.Max(Painter.Width(name, 28, Painter.Name), Painter.Width(role, 17)), x = Right - w;
        Paint.Card(x, y, w, high, Painter.Corner);
        Paint.Box(x + 6, y + 6, high - 12, high - 12, club.Shirt, Painter.Small);
        Paint.Text(Painter.Number(Fixture.Number(captain)), x + 6, y + 46, 30, club.Print, high - 12, Painter.Figures);
        Paint.Text(name, x + high + 14, y + 34, 28, Palette.Chalk, 0, Painter.Name);
        Paint.Text(role, x + high + 14, y + 57, 17, Palette.Ash);
    }
}
