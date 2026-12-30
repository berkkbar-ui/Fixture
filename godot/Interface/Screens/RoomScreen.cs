using Godot;
using FootballSim;

// Two friends before a match, or between two: each changes his own team until he is ready, and sees how far the other is. Until the friend has come
// there is nothing to change, and his side shows the code that brings him here.
internal sealed class RoomScreen(Menu menu) : MatchScreen(menu)
{
    private Online Online => Menu.Online;
    private Room? Room => Online.Room;
    // Whether the friend's team is there to be seen.
    private bool Met => Room?.Theirs != null;
    private bool Quiet => Room?.Silence > 3;
    private (bool, string, Lineup?, bool, bool, bool, int, string) shown;
    private (bool, string, Lineup?, bool, bool, bool, int, string) Now => (Online.Waiting, Online.Status, Room?.Theirs, Room?.Ready == true, Room?.TheyAreReady == true, Quiet, Online.Meeting.Half, Online.Trouble);

    protected override (Club, Club) Clubs => (Online.Meeting.Club(0), Online.Meeting.Club(1));
    protected override bool Told => Met;
    protected override string Line => Quiet ? "Nothing is heard from your friend. Waiting for the line to come back."
        : (Room!.Ready, Room.TheyAreReady) switch
        {
            (true, true) => "Here we go",
            (true, false) => "Your team is locked. Your friend is still editing.",
            (false, true) => "Your friend is ready and waits for you",
            _ => "The match begins when both are ready"
        } + $"  ·  {Fixture.HalfMinutes[Online.Meeting.Half]} minute halves";
    protected override string Beside(int side) => side == Online.Meeting.Seat ? Room!.Ready ? "You, ready" : "You" : Room!.TheyAreReady ? "Your friend, ready" : "Your friend";

    protected override void Fill()
    {
        shown = Now;
        if (!Met)
        {
            if (Online.Waiting) Capsules(Left, Deeds, ("Copy the code", "", Copy), ("Cancel", "", Menu.GoBack));
            else Capsules(Left, Deeds, ("Cancel", "", Menu.GoBack));
        }
        else if (Room!.Ready) Capsules(Left, Deeds, ("Edit again", "", () => Room?.Say(false)), ("Leave", "", Menu.GoBack));
        else Capsules(Left, Deeds, ("Ready", "", () => Room?.Say(true)), ("Team", "Your line-up", () => Menu.Squad(0)), ("Leave", "", Menu.GoBack));
    }

    // How long it takes is for the host to say.
    protected override Term[] Terms() => !Met || Room!.Ready ? [] : Online.Hosting ? [Whose("Your club", 0, false), Minutes] : [Whose("Your club", 0, false)];

    private void Copy()
    {
        DisplayServer.ClipboardSet(Online.Code);
        Menu.Say("Copied. Now send it to your friend.");
    }

    public override bool Stale()
    {
        if (shown == Now) return false;
        // Whoever is just choosing his team is not interrupted.
        shown = Now;
        Menu.Renew(Choosing || Menu.RowName is "Team" or "Your club" or "Half length" or "Leave" ? Menu.RowName : "");
        return true;
    }

    // Nobody is left alone without a question.
    public override bool Back()
    {
        if (base.Back()) return true;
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
            Paint.Text("Send this code to your friend", Left, 210, 30, Palette.White, 0, Painter.Name);
            for (int i = 0; i < Online.Code.Length; i++) Paint.Text(Online.Code[i..(i + 1)], Left - 4 + i * 136, 372, 156, Palette.White, 0, Painter.Figures);
            Paint.Text("It is entered under Online. Then you both choose your teams here.", Left, 440, 25, Palette.White with { A = .85f }, 0, Painter.Name);
        }
        else
        {
            Paint.Text(Online.Hosting ? "One moment" : $"Code {Online.Code}", Left - 3, 372, 80, Palette.White, 0, Painter.Title);
            Paint.Text(Online.Status, Left, 440, 25, Palette.White with { A = .85f }, 0, Painter.Name);
        }
        string say = Menu.Notice != "" ? Menu.Notice : Online.Trouble;
        if (say != "") Tell(say, Left, 596);
    }
}
