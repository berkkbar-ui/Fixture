using Godot;
using FootballSim;

// Two friends before a match, or between two: each changes his own team until he is ready, and sees how far the other is. Until the friend has come
// there is nothing to change, and his side shows the code that brings him here.
internal sealed class RoomScreen(Menu menu) : ShelfScreen(menu)
{
    private Online Online => Menu.Online;
    private Room? Room => Online.Room;
    // Whether the friend's team is there to be seen.
    private bool Met => Room?.Theirs != null;
    private bool Quiet => Room?.Silence > 3;
    private (bool, string, Lineup?, bool, bool, bool, int, string) shown;
    private (bool, string, Lineup?, bool, bool, bool, int, string) Now => (Online.Waiting, Online.Status, Room?.Theirs, Room?.Ready == true, Room?.TheyAreReady == true, Quiet, Online.Meeting.Half, Online.Trouble);

    protected override (Club, Club) Clubs => (Online.Meeting.Club(0), Online.Meeting.Club(1));
    protected override string Line => Quiet ? "Nothing is heard from your friend. Waiting for the line to come back."
        : $"{Fixture.HalfMinutes[Online.Meeting.Half]} minute halves  ·  " + (Room!.Ready, Room.TheyAreReady) switch
        {
            (true, true) => "Here we go",
            (true, false) => "Your team is locked. Your friend is still editing.",
            (false, true) => "Your friend is ready and waits for you",
            _ => "The match begins when both are ready"
        };

    protected override void Fill()
    {
        shown = Now;
        if (!Met)
        {
            if (Online.Waiting) Capsules(Left, Deeds, ("Copy the code", "", Copy), ("Cancel", "", Menu.GoBack));
            else Capsules(Left, Deeds, ("Cancel", "", Menu.GoBack));
            return;
        }
        if (Room!.Ready)
        {
            Capsules(Left, Deeds, ("Edit again", "", () => Room?.Say(false)), ("Leave", "", Menu.GoBack));
            return;
        }
        Capsules(Left, Deeds, ("Ready", "", () => Room?.Say(true)), ("Team", "Your line-up", () => Menu.Squad(0)), ("Leave", "", Menu.GoBack));
        ClubShelf("Your club", "Club", 0);
        // How long it takes is for the host to say.
        if (Online.Hosting) Shelf("Match", 1, (_, area) => new(area, "Half length", Look.Tile, null, new(Fixture.HalfMinutes.Length, i => $"{Fixture.HalfMinutes[i]} minutes", () => Fixture.Half, i => { Fixture.Half = i; Menu.Changed(); })));
    }

    private void Copy()
    {
        DisplayServer.ClipboardSet(Online.Code);
        Menu.Say("Copied. Now send it to your friend.");
    }

    public override bool Stale()
    {
        if (shown == Now) return false;
        // Whoever is just choosing his team is not interrupted.
        Menu.Renew(Menu.RowName is "Team" or "Half length" or "Leave" || Menu.RowName.StartsWith("Club ") ? Menu.RowName : "");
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

    public override void Body()
    {
        if (Met) { base.Body(); return; }
        // The code to pass on, or how far the search has come.
        if (Online.Waiting)
        {
            // Large enough to be read out over the phone.
            Paint.Text("Send this code to your friend", Left, 330, 30, Palette.White, 0, Painter.Name);
            for (int i = 0; i < Online.Code.Length; i++) Paint.Text(Online.Code[i..(i + 1)], Left - 6 + i * 152, 520, 184, Palette.White, 0, Painter.Figures);
            Paint.Text("It is entered under Online. Then you both choose your teams here.", Left, 590, 25, Palette.White with { A = .8f }, 0, Painter.Name);
        }
        else
        {
            Paint.Text(Online.Hosting ? "One moment" : $"Code {Online.Code}", Left - 3, 548, 76, Palette.White, 0, Painter.Title);
            Paint.Text(Online.Status, Left, 596, 25, Palette.White with { A = .8f }, 0, Painter.Name);
        }
        string say = Menu.Notice != "" ? Menu.Notice : Online.Trouble;
        if (say != "") Tell(say, Left, 728);
    }
}
