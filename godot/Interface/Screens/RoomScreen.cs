using Godot;
using FootballSim;

// Two friends before a match, or between two: each changes his own team until he is ready, and sees how far the other is. Until the friend has come
// there is nothing to change, and his side shows the code that brings him here.
internal sealed class RoomScreen : Screen
{
    private const float Band = Top + TeamCard.Height + Gap, High = Bottom - Band, Aside = Right - Left - TeamCard.Width - Gap, Inner = 36;
    private readonly TeamCard[] cards;

    public RoomScreen(Menu menu) : base(menu) =>
        cards = [new(menu, () => (Online.Meeting, 0), Left, "", 0), new(menu, () => (Online.Meeting, 1), Right - TeamCard.Width, "", 0)];

    public override bool Frosted => false;
    public override bool Carded(Row row) => true;
    private Online Online => Menu.Online;
    private Room? Room => Online.Room;
    private int Seat => Online.Meeting.Seat;
    // Whether the friend's team is there to be seen.
    private bool Met => Room?.Theirs != null;
    private bool Quiet => Room?.Silence > 3;
    private (bool, string, Lineup?, bool, bool, bool, int, string) shown;
    private (bool, string, Lineup?, bool, bool, bool, int, string) Now => (Online.Waiting, Online.Status, Room?.Theirs, Room?.Ready == true, Room?.TheyAreReady == true, Quiet, Online.Meeting.Half, Online.Trouble);
    public override int First => Rows.FindIndex(r => r.Name is "Ready" or "Edit again" or "Copy the code" or "Cancel");

    public override void Build()
    {
        shown = Now;
        bool ready = Room?.Ready == true;
        if (Met)
        {
            // How long it takes is for the host to say, before he is ready.
            if (Online.Hosting && !ready) Choice(Left, Band, TeamCard.Width, High, "Half length", () => $"{Fixture.HalfMinutes[Fixture.Half]} min", Longer, Look.Tile);
            Button(Left + TeamCard.Width + Gap, Band + 8, Right - Left - 2 * (TeamCard.Width + Gap), High - 16, ready ? "Edit again" : "Ready", () => Room?.Say(!ready), true);
            Button(Right - TeamCard.Width, Band + 8, TeamCard.Width - 8, High - 16, "Leave", Menu.GoBack);
        }
        else
        {
            if (Online.Waiting) Button(Empty + Inner, Top + TeamCard.Height - 188, Aside - 2 * Inner, 84, "Copy the code", Copy, true);
            Button(Empty + Inner, Top + TeamCard.Height - 92, Aside - 2 * Inner, 60, "Cancel", Menu.GoBack, !Online.Waiting);
        }
        if (Met && !ready) cards[Seat].Build(Rows);
    }

    private void Longer(int by)
    {
        Fixture.Half = Turned(Fixture.Half, by, Fixture.HalfMinutes.Length);
        Menu.Changed();
    }

    private void Copy()
    {
        DisplayServer.ClipboardSet(Online.Code);
        Menu.Say("Copied. Now send it to your friend.");
    }

    // The left edge of the panel on the side of whoever has not come yet.
    private float Empty => Seat == 0 ? Right - Aside : Left;

    public override bool Stale()
    {
        if (shown == Now) return false;
        // Whoever is just choosing his team is not interrupted.
        Menu.Renew(Menu.RowName is "Club" or "Formation" or "Team" or "Half length" or "Leave" ? Menu.RowName : "");
        return true;
    }

    // Nobody is left alone without a question.
    public override bool Back()
    {
        if (Met) Menu.Ask("Leave your friend?", "The match does not begin, and your friend is told.", "Leave", Off);
        else Off();
        return true;
    }

    private void Off()
    {
        Online.Leave();
        Menu.Open(Menu.Page.Online);
    }

    public override void Behind()
    {
        cards[Seat].Behind("You", Met ? Room!.Ready : null);
        if (!Met) { Alone(); return; }
        cards[1 - Seat].Behind("Your friend", Room!.TheyAreReady);
        // Like the page Kick off: everything about the match on one bar.
        Card(Left, Band, Right - Left, High);
        if (!Online.Hosting || Room.Ready)
        {
            Paint.Text("Half length", Left + 22, Band + 38, 18, Palette.Quiet);
            Paint.Text($"{Fixture.HalfMinutes[Online.Meeting.Half]} min", Left + 22, Band + High - 26, 29, Palette.Ink, 0, Painter.Name);
        }
        string say = Quiet ? "Nothing is heard from your friend. Waiting for the line to come back."
            : (Room.Ready, Room.TheyAreReady) switch
            {
                (true, true) => "Here we go",
                (true, false) => "Your team is locked. Your friend is still editing.",
                (false, true) => "Your friend is ready and waits for you",
                _ => "Change what you like. The match begins when both are ready."
            };
        float w = Painter.Width(say, 19) + 56;
        Paint.Box(800 - w / 2, Band - Gap - 48, w, 42, Quiet ? Palette.Amber : Palette.Panel, Painter.Pill);
        Paint.Text(say, 800 - w / 2, Band - Gap - 20, 19, Quiet ? Palette.Paper : Palette.Ink, w);
    }

    // The code to pass on, or how far the search has come.
    private void Alone()
    {
        float x = Empty + Inner;
        Card(Empty, Top, Aside, TeamCard.Height);
        if (Online.Waiting)
        {
            const float step = 132, wide = 120, high = 140;
            Paint.Text("Send this code to your friend", x, Top + 66, 34, Palette.Ink, 0, Painter.Name);
            for (int i = 0; i < Online.Code.Length; i++)
            {
                Paint.Box(x + i * step, Top + 100, wide, high, Palette.Rail, Painter.Corner);
                Paint.Text(Online.Code[i..(i + 1)], x + i * step, Top + 202, 92, Palette.Ink, wide, Painter.Figures);
            }
            Paint.Prose("Your friend enters it under Play online. Then you both choose your teams here.", x, Top + 282, 20, Palette.Quiet, Aside - 2 * Inner);
        }
        else
        {
            if (!Online.Hosting) Paint.Text($"Code {Online.Code}", x, Top + 66, 34, Palette.Ink, 0, Painter.Name);
            Paint.Prose(Online.Status, x, Top + 170, 26, Palette.Ink, Aside - 2 * Inner);
        }
        string say = Menu.Notice != "" ? Menu.Notice : Online.Trouble;
        if (say != "") Tell(say, Band + 24);
    }

    public override void Over()
    {
        cards[Seat].Over(Met && !Room!.Ready);
        if (Met) cards[1 - Seat].Over(false);
    }
}
