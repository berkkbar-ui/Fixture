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

    protected override Fixture Shown => Online.Meeting;
    protected override bool Told => Met;
    protected override string Beside(int side) => side == Online.Meeting.Seat ? "You" : "Friend";
    // To say that one is ready.
    public override int First => Rows.Count - 1;

    public override void Build()
    {
        shown = Now;
        const float deed = Lines + 2 * Step + 30;
        if (!Met)
        {
            if (Online.Waiting) Primary(deed, "Copy the code", Copy);
            else Primary(deed, "Cancel", Menu.GoBack);
            return;
        }
        if (Room!.Ready)
        {
            Primary(deed, "Edit again", () => Room?.Say(false));
            return;
        }
        Side("Your club", 0, false);
        // How long it takes is for the host to say.
        if (Online.Hosting) Entry(Lines, "Half length", null, Minutes);
        Primary(deed, "Ready", () => Room?.Say(true));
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
        Menu.Renew(Menu.RowName is "Your club" or "Half length" ? Menu.RowName : "");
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

    public override void Over()
    {
        base.Over();
        string say = Menu.Notice != "" ? Menu.Notice : Online.Trouble;
        const float line = Lines + 2 * Step;
        if (Met)
        {
            if (!Online.Hosting || Room!.Ready) Paint.Text($"{Fixture.HalfMinutes[Online.Meeting.Half]} minute halves", Left + 24, Lines + 35, 25, Palette.Dim);
            string state = Quiet ? "Nothing is heard from your friend. Waiting for the line to come back." : Room!.Ready ? Room.TheyAreReady ? "Here we go" : "Your team is locked. Your friend is still editing." : Room.TheyAreReady ? "Your friend is ready and waits for you" : "The match begins when both are ready";
            Paint.Text(state, Left + 24, line - 21, 21, Palette.Dim);
        }
        // The code to pass on, large enough to be read out over the phone, or how far the search has come.
        else if (Online.Waiting)
        {
            Paint.Text("Send this code to your friend", Left, 210, 30, Palette.White, 0, Painter.Name);
            for (int i = 0; i < Online.Code.Length; i++) Paint.Text(Online.Code[i..(i + 1)], Left - 4 + i * 112, 356, 132, Palette.White, 0, Painter.Figures);
            Paint.Text("It is entered under Online. Then you both choose your teams here.", Left, 420, 22, Palette.Dim);
        }
        else
        {
            Paint.Text(Online.Hosting ? "One moment" : $"Code {Online.Code}", Left - 3, 356, 72, Palette.White, 0, Painter.Title);
            Paint.Text(Online.Status, Left, 420, 22, Palette.Dim);
        }
        if (say != "") Tell(say, Left, line + 124);
    }
}
