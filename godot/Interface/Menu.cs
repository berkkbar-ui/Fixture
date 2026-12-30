using Godot;
using FootballSim;
using System;
using System.Collections.Generic;
using System.Linq;

// The menus: the name of the page at the top and the pages beside it, the page itself, and at the bottom what the buttons do. Pages are in Screens.
// Here the cursor moves between their rows, and one page leads to another and back. A direction only ever moves the cursor. A value is opened first (see MenuPick).
internal sealed partial class Menu
{
    public enum Page { None, Home, Setup, Online, Room, Squad, Settings, Keys, Credits, Pause, Result, Ask }

    // The lines on which the name of the page and the names of the buttons stand.
    public const float Title = 104, Foot = 855;
    // The pages that lie side by side, from one to the next with LB and RB: those of the menu, and those over a match.
    private static readonly Page[] Main = [Page.Home, Page.Setup, Page.Online, Page.Squad, Page.Settings], Over = [Page.Pause, Page.Squad, Page.Keys, Page.Settings];
    private readonly List<(Rect2 Area, Page Page)> tabs = [];

    public readonly Painter Paint;
    public readonly Fixture Fixture;
    public readonly Settings Settings;
    public readonly Online Online;
    private readonly Dictionary<Page, Screen> screens;
    private readonly Stack<Page> back = new();
    public static readonly string Version = ProjectSettings.GetSetting("application/config/version").AsString();

    // What the game does when a row asks for it.
    public Action Start = () => { }, Resume = () => { }, Quit = () => { }, Close = () => { }, Changed = () => { }, Applied = () => { };
    // A sound for the cursor that moves (false) and for something chosen (true).
    public Action<bool> Sound = _ => { };
    // An order for a side of the match behind the pages, which it obeys once it goes on, and whether it has obeyed all of them.
    public Action<int, Command> Orders = (_, _) => { };
    public Func<int, bool> Quiet = _ => true;
    // What is being played, for the pages over a match.
    public Fixture? Playing { get; private set; }
    public Match? Match { get; private set; }

    public Page Now { get; private set; } = Page.None;
    public int Cursor { get; private set; }
    // Something the player should know at once.
    public string Notice { get; private set; } = "";
    // The light behind the row under the cursor, which glides from one to the next, and how far a page has come in, from 0 to 1.
    public Rect2 Light { get; private set; }
    private float open = 1;
    // Whether the mouse was used last, and the row on which its button is held down.
    public bool Pointing { get; private set; }
    public Row? Pressed { get; private set; }
    // The glass over the whole picture. It stays while one page follows another.
    private readonly ColorRect frost = new() { Position = Painter.All.Position, Size = Painter.All.Size, Material = Shaders.Material("frost"), MouseFilter = Control.MouseFilterEnum.Ignore };

    public Menu(CanvasLayer layer, Fixture fixture, Settings settings, Online online)
    {
        (Fixture, Settings, Online) = (fixture, settings, online);
        layer.AddChild(frost);
        Paint = new Painter(layer, Draw);
        Paint.Board.MouseFilter = Control.MouseFilterEnum.Stop;
        Paint.Board.GuiInput += Click;
        screens = new()
        {
            [Page.Home] = new HomeScreen(this),
            [Page.Setup] = new MatchScreen(this),
            [Page.Online] = new OnlineScreen(this),
            [Page.Room] = new RoomScreen(this),
            [Page.Squad] = new SquadScreen(this),
            [Page.Settings] = new SettingsScreen(this),
            [Page.Keys] = new KeysScreen(this),
            [Page.Credits] = new CreditsScreen(this),
            [Page.Pause] = new PauseScreen(this),
            [Page.Result] = new ResultScreen(this),
            [Page.Ask] = new AskScreen(this)
        };
    }

    private T Of<T>(Page page) where T : Screen => (T)screens[page];
    private Screen Screen => screens[Now];
    public Row? Row => Now == Page.None ? null : Screen.Rows[Cursor];
    public string RowName => Row?.Name ?? "";
    public int Rows => Screen.Rows.Count;
    public bool On(Row row) => Row == row;
    // Everything that the page says now, for the tests.
    public string Values => string.Join("\n", Screen.Rows.Select(r => $"{r.Name}: {r.Says}"));
    public bool Listening => Now == Page.Keys && Of<KeysScreen>(Page.Keys).Listening;
    public bool Typing => Now == Page.Online && Of<OnlineScreen>(Page.Online).Typing;
    // The page that is looked at, also while a question stands in front of it.
    public Page Seen => Now == Page.Ask && back.Count > 0 ? back.Peek() : Now;
    // Whether two teams stand behind the page, and whether a match does.
    public bool Staged => Seen is Page.Setup or Page.Room;
    private Page[] Pages => Within ? Over : Main;
    private bool Beside => (Within || !Online.Busy) && back.All(p => p == Pages[0]) && Pages.Contains(Now);
    public bool Within => (back.Count == 0 ? Now : back.Last()) is Page.Pause or Page.Result;

    public void Load(Fixture playing, Match match) => (Playing, Match) = (playing, match);

    // From outside: nothing leads back from here.
    public void Open(Page page, string notice = "")
    {
        back.Clear();
        Show(page);
        Notice = notice;
    }

    // After a match that was won by so many goals.
    public void Finish(int margin)
    {
        Of<ResultScreen>(Page.Result).Margin = margin;
        Open(Page.Result);
    }

    public void Enter(Page page)
    {
        back.Push(Now);
        Show(page);
    }

    // The next page beside this one, or the one before.
    private void Slide(int by)
    {
        var pages = Pages;
        Turn(pages[(Array.IndexOf(pages, Now) + by + pages.Length) % pages.Length]);
    }

    private void Turn(Page page)
    {
        Sound(true);
        var pages = Pages;
        back.Clear();
        if (page != pages[0]) back.Push(pages[0]);
        if (page == Page.Squad) Of<SquadScreen>(page).Side = Within ? Playing!.Seat : 0;
        Show(page);
    }

    public void Squad(int side)
    {
        Of<SquadScreen>(Page.Squad).Side = side;
        Enter(Page.Squad);
    }

    public void Ask(string question, string detail, string yes, Action act)
    {
        Of<AskScreen>(Page.Ask).Put(question, detail, yes, act);
        Enter(Page.Ask);
    }

    public void Leave()
    {
        if (back.Count > 0) Show(back.Pop());
        else if (Now != Page.Home) Show(Page.Home);
        else Ask("Quit the game?", "Your teams and settings are saved.", "Quit the game", () => Close());
    }

    private void Show(Page page)
    {
        Now = page;
        Picking = false;
        Notice = "";
        Paint.Board.Visible = page != Page.None;
        frost.Visible &= page != Page.None;
        if (page == Page.None) return;
        Screen.Opened();
        Renew();
        Light = Row!.Area;
        open = 0;
    }

    // The rows of the page anew, with the cursor on its first one, or on the one of this name if there still is one.
    public void Renew(string name = "")
    {
        Picking = false;
        Screen.Rows.Clear();
        Screen.Build();
        int same = Screen.Rows.FindIndex(r => r.Name == name);
        Cursor = same < 0 ? Screen.First : same;
        Paint.Board.QueueRedraw();
    }

    public void Say(string notice) => Notice = notice;
    public void Point(string row) => Hover(Screen.Rows.FindIndex(r => r.Name == row));

    public void Hover(int row)
    {
        if (Cursor == row || row < 0) return;
        Cursor = row;
        Screen.Moved();
        Paint.Board.QueueRedraw();
    }

    // Every picture. What happens elsewhere may change the page, and the light glides to the row under the cursor.
    public void Refresh(float dt = 0)
    {
        if (Now == Page.None) return;
        if (Now == Page.Room || back.Contains(Page.Room))
        {
            // Without the friend there is nothing to change and nobody to leave, only the room with its code, or not even that.
            while (Now != Page.Room && Online.Room?.Theirs == null) Show(back.Pop());
            if (!Online.Busy) Open(Page.Online);
        }
        var to = Row!.Area;
        if (Screen.Stale() || Light != to) Paint.Board.QueueRedraw();
        float way = Settings.Tested ? 1 : 1 - Mathf.Exp(-dt * 26);
        Light = new(Light.Position.Lerp(to.Position, way), Light.Size.Lerp(to.Size, way));
        if (Light.Position.DistanceTo(to.Position) + Light.Size.DistanceTo(to.Size) < .5f) Light = to;
        // A page comes in within a fifth of a second, without moving.
        open = Settings.Tested ? 1 : Mathf.Min(open + dt * 5, 1);
        float there = Mathf.SmoothStep(0, 1, open), iced = Mathf.MoveToward(frost.Visible ? frost.Color.A : 0, Screen.Frosted ? 1 : 0, Settings.Tested ? 1 : dt * 6);
        (frost.Color, frost.Visible) = (new(1, 0, Palette.Page, iced), iced > 0);
        Paint.Board.Modulate = new(1, 1, 1, there);
    }

    // A direction that is held, on the stick or the cross of a gamepad, moves the cursor again and again. In seconds, tuned by feel: what passes before
    // it does so for the first time, and between two times. The first step with the cross comes as a press of its own.
    private const float First = .42f, Again = .12f;
    private JoyButton held = JoyButton.Invalid;
    private float wait;
    public JoyButton Held => held;
    public void Hold(JoyButton way, bool stick, float dt)
    {
        if (Now == Page.None) way = JoyButton.Invalid;
        if (way != held)
        {
            (held, wait) = (way, First);
            if (stick && way != JoyButton.Invalid) Input(Key.None, way);
        }
        else if (way != JoyButton.Invalid && (wait -= dt) <= 0)
        {
            wait += Again;
            Input(Key.None, way);
        }
    }

    // A code from the clipboard. Returns whether there was one.
    public bool Paste(string text) => Now == Page.Online && Of<OnlineScreen>(Page.Online).Paste(text);

    // Returns whether the menu used the event.
    public bool Input(Key key, JoyButton pad)
    {
        if (Now == Page.None) return false;
        if (key != Key.None || pad != JoyButton.Invalid) Prompts.Pad = pad != JoyButton.Invalid;
        (Pointing, Pressed) = (false, null);
        Refresh();
        Paint.Board.QueueRedraw();
        if (Picking) return Choosing(key, pad);
        if (Screen.Take(key, pad)) return true;
        if (Beside && (key == Key.Tab || pad is JoyButton.LeftShoulder or JoyButton.RightShoulder)) Slide(pad == JoyButton.LeftShoulder ? -1 : 1);
        else if (key == Key.Up || pad == JoyButton.DpadUp) Move(0, -1);
        else if (key == Key.Down || pad == JoyButton.DpadDown) Move(0, 1);
        else if (key == Key.Left || pad == JoyButton.DpadLeft) Move(-1, 0);
        else if (key == Key.Right || pad == JoyButton.DpadRight) Move(1, 0);
        else if (key == Key.Enter || pad == JoyButton.A) Choose();
        else if (key == Key.Escape || pad == JoyButton.B) GoBack();
        // What most people want here: go on, kick off, ready, once more.
        else if (pad == JoyButton.Start && Now is Page.Pause or Page.Setup or Page.Room or Page.Result) Screen.Rows[Screen.First].Act!();
        else return false;
        return true;
    }

    private void Choose()
    {
        var row = Row!;
        Sound(true);
        if (row.Act != null) row.Act();
        else Open(row.Pick!);
    }

    public void GoBack()
    {
        Sound(true);
        if (!Screen.Back()) Leave();
    }

    // To the nearest row in that direction.
    private void Move(int dx, int dy)
    {
        var rows = Screen.Rows;
        var from = rows[Cursor].Area;
        int best = -1;
        float score = float.MaxValue;
        for (int i = 0; i < rows.Count; i++)
        {
            var to = rows[i].Area;
            var gap = to.GetCenter() - from.GetCenter();
            float along = gap.X * dx + gap.Y * dy;
            // What lies beside this row is not in that direction, even if its middle is a little further on.
            var (size, other) = dx == 0 ? (from.Size.Y, to.Size.Y) : (from.Size.X, to.Size.X);
            if (along < Mathf.Max(size, other) / 2) continue;
            // Across the way only what separates the two counts, and a little of how far their middles are from one line.
            float apart = dx == 0 ? Apart(from.Position.X, from.End.X, to.Position.X, to.End.X) : Apart(from.Position.Y, from.End.Y, to.Position.Y, to.End.Y);
            float across = apart * 2.5f + .15f * (Mathf.Abs(gap.X * dy) + Mathf.Abs(gap.Y * dx));
            if (along + across >= score) continue;
            (best, score) = (i, along + across);
        }
        if (best < 0) return;
        Sound(false);
        Hover(best);

        static float Apart(float a, float b, float c, float d) => Mathf.Max(0, Mathf.Max(c - b, a - d));
    }

    private void Click(InputEvent e)
    {
        if (Listening || e is not InputEventMouse mouse) return;
        (Prompts.Pad, Pointing) = (false, true);
        var button = e as InputEventMouseButton;
        bool pressed = button is { Pressed: true, ButtonIndex: MouseButton.Left };
        if (Picking)
        {
            Choosing(mouse.Position, pressed);
            return;
        }
        if (pressed && leave.HasPoint(mouse.Position))
        {
            GoBack();
            return;
        }
        if (pressed && tabs.Find(t => t.Area.HasPoint(mouse.Position)) is { Page: not Page.None } tab)
        {
            if (tab.Page != Now) Turn(tab.Page);
            return;
        }
        int at = Screen.Rows.FindIndex(r => r.Area.HasPoint(mouse.Position));
        if (Screen.Calm && button is { ButtonIndex: MouseButton.Left })
        {
            // It is pressed for as long as the button is held, and chosen when that is let go over it.
            var held = Pressed;
            Pressed = pressed && at >= 0 ? Screen.Rows[at] : null;
            Paint.Board.QueueRedraw();
            if (!pressed && at >= 0 && held == Screen.Rows[at]) Choose();
            return;
        }
        if (at < 0) return;
        Hover(at);
        if (!pressed) return;
        Choose();
        if (Picking) Choosing(mouse.Position, false);
        Paint.Board.QueueRedraw();
    }

    private void Draw()
    {
        if (Now == Page.None) return;
        tabs.Clear();
        if (!Screen.Frosted) Screen.Dim();
        Screen.Behind();
        if (!Screen.Whole && Now != Page.Ask) Top();
        if (Notice != "" && Now is not (Page.Online or Page.Room or Page.Keys)) Tell();
        if (Screen.Calm)
        {
            Screen.Over();
            Footer();
            return;
        }
        Grounds();
        // What is chosen stands white on grass, which glides from one row to the next. A row that the page draws itself gets a line around it instead.
        if (Row!.Look != Look.Bare)
        {
            bool listed = Listed(Cursor);
            // On a bar of glass there is some of it left around what is chosen.
            int inset = Row!.Look == Look.Item || Row!.Look == Look.Tile && Screen.Carded(Row!) ? 8 : listed ? Inset : 0;
            Paint.Surface(Light.Grow(-inset), Radius(Cursor) - inset, Palette.Grass);
        }
        for (int i = 0; i < Screen.Rows.Count; i++) if (Screen.Rows[i].Look != Look.Bare) Draw(Screen.Rows[i], i == Cursor);
        Screen.Over();
        if (Row!.Look == Look.Bare) Paint.Ring(Light, Screen.Rounding(Row!));
        if (Picking) Offer();
        Footer();
    }

    // Whether a row belongs to a list: one of its neighbours touches it.
    private const int Inset = 4;
    private bool Listed(int row) => Follows(row) || Follows(row + 1);
    private bool Follows(int row)
    {
        if (row < 1 || row >= Screen.Rows.Count) return false;
        var (last, next) = (Screen.Rows[row - 1], Screen.Rows[row]);
        return last.Look is Look.Line or Look.Button && next.Look is Look.Line or Look.Button && last.Area.Size.X == next.Area.Size.X && last.Area.Position.X == next.Area.Position.X && Mathf.Abs(last.Area.End.Y - next.Area.Position.Y) < 1;
    }

    // How round a row is: a button is a capsule, and what holds more than one line of type a card.
    private int Radius(int row) => Listed(row) ? Painter.Corner : Screen.Rows[row].Look == Look.Tile ? Painter.Round : Screen.Rows[row].Area.Size.Y > 100 ? Painter.Corner : Painter.Pill;

    // What the rows stand on. Those of a list share one surface, with a fine line between two of them, except beside the one that is chosen.
    private void Grounds()
    {
        for (int i = 0; i < Screen.Rows.Count; i++)
        {
            var row = Screen.Rows[i];
            if (row.Look is Look.Bare or Look.Item) continue;
            if (Follows(i))
            {
                if (Cursor != i && Cursor != i - 1) Paint.Box(row.Area.Position.X + 20, row.Area.Position.Y - .75f, row.Area.Size.X - 40, 1.5f, Palette.Hair);
                continue;
            }
            int last = i;
            while (Follows(last + 1)) last++;
            var whole = row.Area.Merge(Screen.Rows[last].Area);
            if (!Screen.Carded(row)) Paint.Glass(whole, Radius(i), 0);
            else if (row.Look != Look.Tile) Paint.Surface(whole, Radius(i), Palette.Inlay);
        }
    }

    // The name of the page, and the pages beside it with this one on a white tab.
    private void Top()
    {
        Paint.Text(Name(Now), 61, Title, 58, Palette.White, 0, Painter.Title);
        if (!Beside || Notice != "") return;
        const float high = 52, around = 22, y = Title - 45;
        const int size = 19;
        float w = 0;
        foreach (var page in Pages) w += Painter.Width(Tab(page), size, Painter.Name) + 2 * around;
        float x = Screen.Right - w;
        Paint.Glass(new(x, y, w, high), Painter.Pill, 0);
        foreach (var page in Pages)
        {
            float wide = Painter.Width(Tab(page), size, Painter.Name) + 2 * around;
            tabs.Add((new(x, y, wide, high), page));
            if (page == Now) Paint.Surface(new Rect2(x, y, wide, high).Grow(-5), Painter.Pill, Palette.White, .25f);
            Paint.Text(Tab(page), x, y + high / 2 + 7, size, page == Now ? Palette.Ink : Palette.Quiet, wide, Painter.Name);
            x += wide;
        }
    }

    private string Tab(Page page) => page switch
    {
        Page.Setup => "Kick off",
        Page.Online => "Play online",
        Page.Squad => Within ? "Team" : "My team",
        Page.Keys => "Controls",
        Page.Pause => "Match",
        _ => page.ToString()
    };

    private static string Name(Page page) => page switch
    {
        Page.Setup => "Kick off",
        Page.Online => "Play online",
        Page.Room => "Match with a friend",
        Page.Squad => "Team",
        Page.Keys => "Controls",
        Page.Credits => "Credits and licences",
        Page.Pause => "Paused",
        _ => page.ToString()
    };

    // What the player should know, at the upper right.
    private void Tell()
    {
        float w = Painter.Width(Notice, 19) + 72, x = 1536 - w;
        Paint.Box(x, Title - 40, w, 48, Palette.Amber, Painter.Pill);
        Paint.Icon(Icon.Warning, x + 30, Title - 16, 24, Palette.Paper);
        Paint.Text(Notice, x + 52, Title - 9, 19, Palette.Paper);
    }

    // What the buttons do here, the same ones on every page and in the same order.
    private Rect2 leave;
    private void Footer()
    {
        Paint.Text(Version, Screen.Right, Foot + 6, 16, Palette.Soft, -1);
        var row = Row!;
        float x = 64;
        if (Picking)
        {
            if (row.Pick!.Level) Add(Prompts.Pad ? "D-pad" : "< / >", "Adjust");
            Add(Prompts.Menu("A"), row.Pick.Level ? "Done" : "Choose");
            Add(Prompts.Menu("B"), "Cancel");
            leave = default;
            return;
        }
        Add(Prompts.Menu("A"), row.Act != null ? "Select" : "Change");
        float from = x;
        Add(Prompts.Menu("B"), Now == Page.Home ? "Quit" : Now == Page.Pause ? "Resume" : "Back");
        leave = new(from - 8, Foot - 24, x - from - 12, 48);
        if (Beside) Add(Prompts.Pad ? "LB / RB" : "Tab", "Next page");
        foreach (var (button, what) in Screen.More) Add(Prompts.Menu(button), what);

        void Add(string button, string what) => x = Paint.Hint(button, what, x, Foot, Palette.Soft) + 28;
    }

    // What is written on a row.
    private void Draw(Row row, bool on)
    {
        var a = row.Area;
        var (x, y, w, h) = (a.Position.X, a.Position.Y, a.Size.X, a.Size.Y);
        float middle = y + h / 2, inner = Mathf.Min(24, h * .42f);
        var (ink, quiet) = on ? (Palette.White, Palette.White) : (Palette.Ink, Palette.Quiet);
        int size = h >= 60 ? 22 : 19;
        switch (row.Look)
        {
            case Look.Main:
                size = h > 90 ? 36 : 25;
                Paint.Text(row.Name, x, middle + size * .35f, size, ink, w, Painter.Title);
                break;
            case Look.Item:
                size = 27;
                Paint.Text(row.Name, x, middle + size * .35f, size, ink, w, Painter.Name);
                break;
            case Look.Button:
                Paint.Text(row.Name, x + inner, middle + size * .35f, size, ink, 0, Painter.Name);
                Paint.Arrow(x + w - inner, middle, 1, 6, quiet);
                break;
            case Look.Tile:
                Paint.Text(row.Name, x + 22, y + 38, 18, quiet);
                Paint.Fit(row.Says, x + 21, y + h - 26, 29, ink, w - 44, Painter.Name);
                Paint.Choices(x + w - 26, y + 32, 7, quiet);
                break;
            default:
                Paint.Text(row.Name, x + inner, middle + size * .35f, size, ink);
                Value(row, x + w - inner + 6, middle, size, on, on ? ink : quiet);
                break;
        }
    }

    // The value at the end of a line, with the sign of a list beside it if there is one to choose from, and for a level how far it is up.
    private void Value(Row row, float right, float middle, int size, bool on, Color ink)
    {
        string text = row.Says;
        if (row.Pick is { Level: false }) Paint.Choices(right - 8, middle, 6, ink);
        right -= 24;
        Paint.Text(text, right, middle + size * .35f, size, ink, -1);
        if (row.Pick is { Level: true } pick) Paint.Bar(right - 262, middle - 3, 200, 6, pick.Share, on ? Palette.White : Palette.Ink, on ? new(Palette.White, .35f) : Palette.Rail);
    }
}
