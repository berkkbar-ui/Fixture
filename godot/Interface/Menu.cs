using Godot;
using FootballSim;
using System;
using System.Collections.Generic;
using System.Linq;

// The menus: the name of the page at the top and the pages beside it, the page itself, and at the bottom what the buttons do. Pages are in Screens.
// Here the cursor moves between their rows, and one page leads to another and back. A direction only ever moves the cursor. A value is opened first (see MenuPick).
internal sealed partial class Menu
{
    public enum Page { None, Home, Online, Room, Squad, Settings, Keys, Credits, Pause, Result, Ask }

    // The line on which the pages at the top stand. How large the name of something to do is, and how high its capsule.
    public const float Title = 80;
    public const int Type = 26;
    public const float High = 68;
    // The pages that lie side by side, from one to the next with LB and RB: those of the menu, and those over a match.
    private static readonly Page[] Main = [Page.Home, Page.Squad, Page.Online, Page.Settings], Over = [Page.Pause, Page.Squad, Page.Keys, Page.Settings];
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
    // How far a page has come in, from 0 to 1.
    private float open = 1;
    // Whether the mouse was used last.
    public bool Pointing { get; private set; }
    // What is behind a page, on a board of its own: it stays while one page follows another. How much of it there is, and whether a match lies under it.
    private readonly Painter ground;
    private float iced;
    private bool over;
    // How far each row has come out towards the viewer, 0 to 1.
    private float[] lift = [];
    // How far the page has been moved up.
    private float moved;
    public float Lift(int row) => row < lift.Length ? Mathf.SmoothStep(0, 1, lift[row]) : 0;

    public Menu(CanvasLayer layer, Fixture fixture, Settings settings, Online online)
    {
        (Fixture, Settings, Online) = (fixture, settings, online);
        ground = new Painter(layer, Ground);
        ground.Board.Visible = false;
        Paint = new Painter(layer, Draw);
        Paint.Board.MouseFilter = Control.MouseFilterEnum.Stop;
        Paint.Board.GuiInput += Click;
        screens = new()
        {
            [Page.Home] = new HomeScreen(this),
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
    public bool Staged => Seen is Page.Home or Page.Room;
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
        if (Now != Page.None) Screen.Closed();
        Now = page;
        Picking = false;
        Notice = "";
        Paint.Board.Visible = page != Page.None;
        if (page == Page.None)
        {
            iced = 0;
            ground.Board.Visible = false;
            return;
        }
        over = Within;
        ground.Board.QueueRedraw();
        Screen.Opened();
        Renew();
        (lift, moved) = ([], 0);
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
        if (Cursor == row || row < 0 || row >= Screen.Rows.Count) return;
        Cursor = row;
        Screen.Moved();
        Paint.Board.QueueRedraw();
    }

    // Every picture. What happens elsewhere may change the page, and the focus goes over to the row under the cursor.
    public void Refresh(float dt = 0)
    {
        if (Now == Page.None) return;
        if (Now == Page.Room || back.Contains(Page.Room))
        {
            // Without the friend there is nothing to change and nobody to leave, only the room with its code, or not even that.
            while (Now != Page.Room && Online.Room?.Theirs == null) Show(back.Pop());
            if (!Online.Busy) Open(Page.Online);
        }
        if (Screen.Stale()) Paint.Board.QueueRedraw();
        if (lift.Length != Screen.Rows.Count) Array.Resize(ref lift, Screen.Rows.Count);
        // What has the focus comes forward at once and what had it goes back a little slower.
        bool moving = false;
        for (int i = 0; i < lift.Length; i++)
        {
            float to = i == Cursor ? 1 : 0;
            if (lift[i] == to) continue;
            lift[i] = Settings.Tested ? to : Mathf.MoveToward(lift[i], to, dt * (to > 0 ? 8 : 5));
            moving = true;
        }
        if (moved != Screen.Scroll)
        {
            moved = Settings.Tested || Mathf.Abs(moved - Screen.Scroll) < .5f ? Screen.Scroll : Mathf.Lerp(moved, Screen.Scroll, 1 - Mathf.Exp(-dt * 18));
            moving = true;
        }
        if (moving) Paint.Board.QueueRedraw();
        // A page comes in within a fifth of a second, without moving.
        open = Settings.Tested ? 1 : Mathf.Min(open + dt * 5, 1);
        float there = Mathf.SmoothStep(0, 1, open);
        iced = Mathf.MoveToward(iced, Screen.Covers ? 1 : 0, Settings.Tested ? 1 : dt * 6);
        (ground.Board.Modulate, ground.Board.Visible) = (new(1, 1, 1, iced), iced > 0);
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
        Pointing = false;
        Refresh();
        Paint.Board.QueueRedraw();
        if (Picking) return Choosing(key, pad);
        if (Screen.Take(key, pad)) return true;
        if (Beside && (key == Key.Tab || pad is JoyButton.LeftShoulder or JoyButton.RightShoulder)) Slide(pad == JoyButton.LeftShoulder ? -1 : 1);
        else if (key == Key.Up || pad == JoyButton.DpadUp) Move(0, -1);
        else if (key == Key.Down || pad == JoyButton.DpadDown) Move(0, 1);
        else if (key == Key.Left || pad == JoyButton.DpadLeft) Aside(-1);
        else if (key == Key.Right || pad == JoyButton.DpadRight) Aside(1);
        else if (key == Key.Enter || pad == JoyButton.A) Choose();
        else if (key == Key.Escape || pad == JoyButton.B) GoBack();
        // What most people want here: go on, kick off, ready, once more.
        else if (pad == JoyButton.Start && Now is Page.Pause or Page.Home or Page.Room or Page.Result) Screen.Rows[Screen.First].Act!();
        else return false;
        return true;
    }

    private void Choose()
    {
        var row = Row!;
        Sound(true);
        if (row.Act != null) row.Act();
        else if (row.Look != Look.Line) Open(row.Pick!);
        else if (!row.Pick!.Level) Step(1);
    }

    // The value of a line in a list changes at once: left and right, and the main button goes on to the next one.
    private static bool Direct(Row? row) => row is { Pick: not null, Look: Look.Line };
    private void Aside(int by) { if (Direct(Row)) Step(by); else Move(by, 0); }

    private void Step(int by)
    {
        var pick = Row!.Pick!;
        int now = pick.Now(), to = pick.Level ? Math.Clamp(now + by, 0, pick.Count - 1) : (now + by + pick.Count) % pick.Count;
        if (to == now) return;
        Sound(false);
        pick.Set(to);
        Paint.Board.QueueRedraw();
    }

    // Whether what begins there on a long page is between the bar at the top and the lower edge.
    public bool Seeing(float y) => y - moved is > 116 and < 800;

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
        // The wheel goes through a list.
        if (button is { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown })
        {
            Move(0, button.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
            return;
        }
        // The end of a bar stays under the mouse while its button is down.
        if (Row is { Pick.Level: true } held && (e as InputEventMouseMotion)?.ButtonMask.HasFlag(MouseButtonMask.Left) == true)
        {
            Slip(held);
            return;
        }
        int at = Screen.Rows.FindIndex(r => Seeing(r.Area.Position.Y) && r.Area.HasPoint(mouse.Position + new Vector2(0, moved)));
        if (at < 0) return;
        Hover(at);
        if (!pressed) return;
        // One arrow goes back, and the rest of the line on.
        if (Row is { Pick.Level: true } bar) Slip(bar);
        else if (Direct(Row) && Mathf.Abs(mouse.Position.X - Back(Row!)) < 24) Step(-1);
        else Choose();
        if (Picking) Choosing(mouse.Position, false);
        Paint.Board.QueueRedraw();

        void Slip(Row row)
        {
            int to = Mathf.RoundToInt(Mathf.Clamp((mouse.Position.X - row.Area.End.X + Track) / Long, 0, 1) * (row.Pick!.Count - 1));
            if (to != row.Pick.Now()) Step(to - row.Pick.Now());
        }
    }

    // Where the bar of a level begins before the end of its row, how long it is, and where the arrow back stands.
    private const float Track = 330, Long = 220;
    private static float Back(Row row) => row.Area.End.X - 24 - 44 - Painter.Width(row.Says, 25);

    // A dark room that is a little lighter above. A match that waits behind the page shows through it, out of focus.
    private void Ground()
    {
        if (over) ground.Card(ground.Seen, Palette.Night with { A = Palette.Page }, true, 0);
        else ground.Fall(Palette.High, Palette.Low);
    }

    private void Draw()
    {
        if (Now == Page.None) return;
        tabs.Clear();
        Screen.Behind();
        Paint.Move(-moved);
        Screen.Body();
        for (int i = 0; i < Screen.Rows.Count; i++) if (i != Cursor) Draw(Screen.Rows[i], i);
        Draw(Row!, Cursor);
        Screen.Over();
        Paint.Move(0);
        if (Now != Page.Ask) Top();
        if (Notice != "" && Now is not (Page.Online or Page.Room or Page.Keys)) Tell();
        if (Picking) Offer();
    }

    // Glass for controls over the picture of a stadium: it lets that through out of focus, darker so that white type can be read on it. Never for what is only looked at.
    public void Glass(Rect2 area)
    {
        Paint.Card(area, Palette.Night with { A = .5f }, true, area.Size.Y / 2);
        Paint.Surface(area, (int)(area.Size.Y / 2), default, 0, new(1, 1, 1, .16f), 1);
    }

    // The same bar on every page: the name of the game at the left, the pages that lie side by side on one capsule in the middle with the buttons that lead along them, and what leads back
    // at the right.
    private void Top()
    {
        const int size = 23;
        const float around = 28, high = 56;
        var name = HomeScreen.Name;
        if (!Entrance.Running && !Within) Paint.Logo(name.X, name.Y, name.Z, Palette.White);
        float upper = Title - high / 2 - 8;
        if (!Beside) Paint.Text(Name(Now), 400, Title, size + 3, Palette.White, 800, Painter.Name);
        else
        {
            float whole = 0;
            foreach (var page in Pages) whole += Painter.Width(Tab(page), size, Painter.Name) + 2 * around;
            float x = 800 - whole / 2;
            var bar = new Rect2(x, upper, whole, high);
            if (Screen.Covers) Paint.Surface(bar, (int)(high / 2), Palette.Rest);
            else Glass(bar);
            if (Prompts.Pad)
            {
                Paint.Key("LB", x - 18 - Painter.KeyWidth("LB"), upper + high / 2);
                Paint.Key("RB", x + whole + 18, upper + high / 2);
            }
            foreach (var page in Pages)
            {
                float wide = Painter.Width(Tab(page), size, Painter.Name) + 2 * around;
                tabs.Add((new(x, upper, wide, high), page));
                if (page == Now) Paint.Surface(new Rect2(x, upper, wide, high).Grow(-5), 23, Palette.Over);
                Paint.Text(Tab(page), x, Title, size, page == Now ? Palette.White : Palette.White with { A = .75f }, wide, Painter.Name);
                x += wide;
            }
        }
        // From the right edge inwards.
        float end = Screen.Right;
        leave = Add(Prompts.Menu("B"), Screen.Way);
        foreach (var (button, what) in Screen.More) Add(Prompts.Menu(button), what);

        Rect2 Add(string button, string what)
        {
            float w = Painter.HintWidth(button, what);
            Paint.Hint(button, what, end - w, upper + high / 2, Palette.White with { A = .8f });
            end -= w + 26;
            return new(end + 18, upper, w + 16, high);
        }
    }
    private Rect2 leave;

    private string Tab(Page page) => page switch
    {
        Page.Home or Page.Pause => "Match",
        Page.Squad => "Team",
        Page.Keys => "Controls",
        _ => page.ToString()
    };

    private static string Name(Page page) => page switch
    {
        Page.Online => "Online",
        Page.Room => "Match with a friend",
        Page.Squad => "Line-up",
        Page.Keys => "Controls",
        Page.Credits => "Credits and licences",
        _ => page.ToString()
    };

    // What the player should know, under the bar.
    private void Tell()
    {
        float w = Painter.Width(Notice, 21, Painter.Name) + 84, x = 800 - w / 2;
        Paint.Surface(new(x, Title + 44, w, 52), 26, Palette.Alert, 1);
        Paint.Icon(Icon.Warning, x + 34, Title + 69, 25, Palette.Night);
        Paint.Text(Notice, x + 58, Title + 77, 21, Palette.Night, 0, Painter.Name);
    }

    // A row as it is at rest, and as it comes forward under the cursor: white, a little larger, and with a shadow under it, as whatever has the focus does on a television. Under a mouse it only
    // gets lighter, because the pointer shows already where one is.
    private void Draw(Row row, int at)
    {
        if (row.Look is Look.Bare or Look.Tile || !Seeing(row.Area.Position.Y)) return;
        float up = Lift(at);
        bool on = at == Cursor, dark = on && !Pointing && up > .4f;
        var a = Pointing ? row.Area : row.Area.Grow(5 * up);
        float middle = a.GetCenter().Y;
        int round = row.Look == Look.Capsule ? (int)(a.Size.Y / 2) : 18;
        var rest = row.Look == Look.Capsule ? Palette.Rest : Palette.Fill;
        Paint.Surface(a, round, rest.Lerp(Pointing ? Palette.White with { A = .3f } : Palette.White, up), Pointing ? 0 : 1.5f * up);
        var (ink, quiet) = dark ? (Palette.Night, new Color(Palette.Night, .7f)) : (Palette.White, Palette.White with { A = .75f });
        if (row.Look == Look.Capsule)
        {
            // A value says what it is now, and how to change it.
            int type = a.Size.Y >= 60 ? Type : 22;
            if (row.Pick != null)
            {
                Paint.Text(row.Says, a.Position.X + 24, middle + type * .35f, type, ink, 0, Painter.Name);
                Paint.Choices(a.End.X - 26, middle, 6, quiet);
            }
            else Paint.Text(row.Reads, a.Position.X, middle + type * .35f, type, ink, a.Size.X, Painter.Name);
            return;
        }
        const float inner = 24;
        int size = a.Size.Y > 58 ? 25 : 21;
        Paint.Text(row.Reads, a.Position.X + inner, middle + size * .35f, size, ink, 0, Painter.Name);
        float right = a.End.X - inner;
        if (row.Says == "")
        {
            if (row.Act != null) Paint.Arrow(right - 6, middle, 1, 7, quiet);
            return;
        }
        if (row.Pick is { Level: false })
        {
            if (on)
            {
                Paint.Arrow(right - 4, middle, 1, 8, ink);
                Paint.Arrow(Back(row), middle, -1, 8, ink);
            }
            right -= 24;
        }
        Paint.Text(row.Says, right, middle + size * .35f, size, quiet, -1);
        if (row.Pick is not { Level: true } pick) return;
        Paint.Bar(row.Area.End.X - Track, middle - 3, Long, 6, pick.Share, ink, dark ? new(Palette.Night, .2f) : Palette.Track);
        if (on) Paint.Dot(row.Area.End.X - Track + Long * pick.Share, middle, 9, ink);
    }
}
