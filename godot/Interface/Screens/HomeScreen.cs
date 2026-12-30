using Godot;

// The first page: the match that is set up, in the light of the two teams, and under it what there is to do. The one thing that most people came for is
// lime, and the others are cards that say where they lead.
internal sealed class HomeScreen(Menu menu) : Screen(menu)
{
    private const float Row = 636, High = 116, Main = 314, Middle = 800, Aside = 350, Crests = 304;
    // Where the name of the game stands, and how high it is.
    public static readonly Vector3 Name = new(Left - 8, 44, 52);
    private static readonly string[] Names = ["Kick off", "Play online", "My team", "Settings"];
    private static readonly Sign[] Signs = [Icon.Up, Icon.Online, Icon.Team, Icon.Settings];
    // How much each row has of the look of the one under the cursor, 0 to 1.
    private readonly float[] near = new float[4];
    public override bool Frosted => false;
    public override bool Whole => true;
    public override bool Calm => true;

    public override void Build()
    {
        System.Action[] acts = [() => Menu.Enter(Menu.Page.Setup), () => Menu.Enter(Menu.Page.Online), () => Menu.Squad(0), () => Menu.Enter(Menu.Page.Settings)];
        float x = Left;
        for (int i = 0; i < Names.Length; i++)
        {
            float w = i == 0 ? Main : (Right - Left - Main) / 3 - Gap;
            Rows.Add(new(new(x, Row, w, High), Names[i], Look.Bare, acts[i]));
            x += w + Gap;
        }
    }

    public override bool Stale()
    {
        bool moves = false;
        float step = Settings.Tested ? 1 : (float)Paint.Board.GetProcessDeltaTime() * 5;
        for (int i = 0; i < near.Length; i++)
        {
            float to = Menu.Cursor == i ? 1 : 0;
            moves |= near[i] != to;
            near[i] = Mathf.MoveToward(near[i], to, step);
        }
        return moves;
    }

    public override void Dim() => Paint.Card(Paint.Seen, Palette.Night, Palette.Glow(Fixture.Club(0).Light, .1f), Palette.Glow(Fixture.Club(1).Light, .1f), page: true);

    // Who plays whom, and how it will be.
    public override void Behind()
    {
        if (!Entrance.Running) Paint.Logo(Name.X, Name.Y, Name.Z, Palette.White);
        for (int side = 0; side < 2; side++)
        {
            var club = Fixture.Club(side);
            float x = Middle + (side * 2 - 1) * Aside;
            Paint.Crest(club, x, Crests, 1.9f);
            Paint.Text(club.Full, x - 300, Crests + 162, 38, Palette.White, 600, Painter.Name);
            Paint.Text($"Overall {Fixture.Teams[side].Rating}", x - 300, Crests + 197, 21, Palette.Dim, 600);
        }
        Paint.Text("Next match", Middle - 200, Crests - 62, 21, Palette.Dim, 400);
        Paint.Text(Stadium.HourNames[Fixture.Hour], Middle - 200, Crests + 14, 56, Palette.White, 400, Painter.Title);
        Paint.Text($"{Fixture.HalfMinutes[Fixture.Half]} minute halves", Middle - 200, Crests + 62, 21, Palette.Dim, 400);
        Paint.Text(Fixture.Levels[Fixture.Level], Middle - 200, Crests + 92, 21, Palette.Dim, 400);
    }

    // At rest, under the mouse, under the cursor of keys or a gamepad, and pressed.
    public override void Over()
    {
        for (int i = 0; i < Rows.Count; i++)
        {
            var row = Rows[i];
            bool pressed = Menu.Pressed == row, main = i == 0;
            float on = Mathf.SmoothStep(0, 1, near[i]), press = pressed ? 1 : 0;
            // Whoever has no pointer to show where he is sees it from further away: the card turns white and comes a little nearer. The main button is lime wherever the mouse is.
            var rest = main && Menu.Pointing ? Palette.Lime : Palette.Fill;
            var chosen = main ? Menu.Pointing ? Palette.Lime.Lerp(Colors.White, .3f) : Palette.Lime : Menu.Pointing ? Palette.Over : Palette.White;
            var ground = rest.Lerp(chosen, on).Lerp(main ? Palette.Pressed : Menu.Pointing ? Palette.Fill : Palette.Press, press);
            bool filled = main ? Menu.Pointing || on > .5f : !Menu.Pointing && on > .5f;
            var area = row.Area.Grow(Menu.Pointing || pressed ? 0 : 4 * on);
            Paint.Surface(area, Painter.Soft, ground);
            var (ink, quiet) = filled ? (Palette.Night, new Color(Palette.Night, .7f)) : (main ? Palette.Lime : Palette.White, Palette.Dim);
            float x = row.Area.Position.X;
            if (main)
            {
                Paint.Text(row.Name, x, Row + High / 2 + 11, 31, ink, Main, Painter.Name);
                continue;
            }
            string detail = i switch
            {
                1 => "Play a friend with a code",
                2 => $"{Fixture.Club(0).Name}, {Fixture.Shapes[(int)Fixture.Teams[0].Shape]}",
                _ => "Picture, sound and controls"
            };
            Paint.Icon(Signs[i], x + 46, Row + High / 2, 30, ink);
            Paint.Text(row.Name, x + 84, Row + 52, 25, ink, 0, Painter.Name);
            Paint.Fit(detail, x + 84, Row + 81, 18, quiet, row.Area.Size.X - 104, Painter.Body);
        }
    }
}
