using Godot;
using FootballSim;

// The first page: the stadium and the captain of the player's club over the whole picture, one bar with what there is to do, and over it in large type
// what the word under the cursor is about.
internal sealed class HomeScreen(Menu menu) : Screen(menu)
{
    private const float Bar = 692, High = 84, Around = 36, Line = 598;
    private static readonly string[] Names = ["Kick off", "Play online", "My team", "Settings"];
    public override bool Frosted => false;
    public override bool Whole => true;

    public override void Build()
    {
        System.Action[] acts = [() => Menu.Enter(Menu.Page.Setup), () => Menu.Enter(Menu.Page.Online), () => Menu.Squad(0), () => Menu.Enter(Menu.Page.Settings)];
        float x = Left;
        for (int i = 0; i < Names.Length; i++)
        {
            float w = Painter.Width(Names[i], 27, Painter.Name) + 2 * Around;
            Rows.Add(new(new(x, Bar, w, High), Names[i], Look.Item, acts[i]));
            x += w;
        }
    }

    public override void Behind()
    {
        // It is darker on the left as well, where the headline is.
        const float dark = -400, clear = 1100;
        var all = Painter.All;
        Paint.Dusk(new(all.Position, new(dark - all.Position.X, all.Size.Y)), .7f, .7f, .7f, .7f);
        Paint.Dusk(new(dark, all.Position.Y, clear - dark, all.Size.Y), .7f, 0, 0, .7f);
        Paint.Logo(Left, 52, 62, Palette.White);
        Headline();
        var last = Rows[^1].Area;
        Paint.Glass(new(Left, Bar, last.End.X - Left, High), Painter.Pill);
        Captain();
    }

    // What the word under the cursor leads to, as it stands now.
    private void Headline()
    {
        var club = Fixture.Club(0);
        var (title, detail) = Menu.RowName switch
        {
            "Kick off" => ($"{club.Name} v {Fixture.Club(1).Name}", $"{Stadium.HourNames[Fixture.Hour]}, {Fixture.HalfMinutes[Fixture.Half]} minute halves, {Fixture.Levels[Fixture.Level]}"),
            "Play online" => ("Play a friend", "Open a match, send the code, and meet on the pitch"),
            "My team" => (club.Name, $"{Fixture.Shapes[(int)Fixture.Teams[0].Shape]}, overall {Fixture.Teams[0].Rating}"),
            _ => ("Settings", "Picture, sound, camera and controls")
        };
        Paint.Text(title, Left - 5, Line, 104, Palette.White, 0, Painter.Title);
        Paint.Text(detail, Left, Line + 50, 26, Palette.Soft);
        if (Menu.RowName is not ("Kick off" or "My team")) return;
        const float size = 1.12f;
        Paint.Crest(club, Left + 50, Line - 168, size);
        if (Menu.RowName == "Kick off") Paint.Crest(Fixture.Club(1), Left + 186, Line - 168, size);
    }

    // Who stands there, and for whom, as the match shows whoever has the ball.
    private void Captain()
    {
        int captain = Fixture.Captain(0);
        var club = Fixture.Club(0);
        string name = Fixture.Player(captain), role = $"Captain, {club.Name}";
        float w = High + 38 + Mathf.Max(Painter.Width(name, 27, Painter.Name), Painter.Width(role, 17)), x = Right - w;
        Paint.Glass(new(x, Bar, w, High), Painter.Pill);
        Paint.Dot(x + High / 2, Bar + High / 2, 33, club.Shirt);
        Paint.Text(Painter.Number(Fixture.Number(captain)), x, Bar + High / 2 + 11, 30, club.Print, High, Painter.Figures);
        Paint.Text(name, x + High + 4, Bar + 40, 27, Palette.Ink, 0, Painter.Name);
        Paint.Text(role, x + High + 4, Bar + 63, 17, Palette.Quiet);
    }
}
