using Godot;
using System.Linq;

// The way to a match against a friend: open one, or enter the code of his. What comes after either is the page Room.
internal sealed class OnlineScreen(Menu menu) : Screen(menu)
{
    // One line of large letters in the middle, and under it what to do.
    private const float Line = 356, Deeds = 590, Letter = 176, Step = 200, From = 800 - (4 * Step + Letter) / 2, Tall = 190;
    // The letters for a gamepad, in rows of so many, and the one its cursor stands on.
    public const int Across = 12;
    private const float Cell = 58;
    private int cell;
    // The code of a match to join, letter by letter, and the letter that is being typed.
    private string code = new(' ', Online.Length);
    private int place;
    public bool Typing { get; private set; }
    private Online Online => Menu.Online;
    private bool Complete => !code.Contains(' ');

    public override void Opened() => Typing = false;
    // To open a match, which asks for nothing.
    public override int First => 3;

    public override void Build()
    {
        Rows.Add(new(new(From, Line, 4 * Step + Letter, Tall), "Code", Look.Bare, () => Type(System.Math.Max(code.IndexOf(' '), 0))));
        (string Name, string Label, System.Action Act)[] deeds = [("Join", "", Join), ("Paste", "Paste a code", () => { if (!Menu.Paste(DisplayServer.ClipboardGet())) Menu.Say("There is no code to paste. Copy it first, then come back here."); }), ("Open a match", "Open a match of your own", () => Go(() => Online.Open()))];
        float w = -Gap;
        foreach (var (name, label, _) in deeds) w += Painter.Width(label != "" ? label : name, Menu.Type, Painter.Name) + 60 + Gap;
        Capsules(800 - w / 2, Deeds, deeds);
    }

    private void Join()
    {
        if (Complete) Go(() => Online.Join(code));
        else Menu.Say($"A code has {Online.Length} letters and figures.");
    }

    // On to the page Room, unless there is something in the way.
    private void Go(System.Action begin)
    {
        begin();
        if (Online.Busy) Menu.Enter(Menu.Page.Room);
    }

    private void Type(int at)
    {
        (Typing, place) = (true, at);
        Menu.Say("");
        Menu.Point("Code");
    }

    // A code from the clipboard. Returns whether there was one.
    public bool Paste(string text)
    {
        text = text.Trim().ToUpperInvariant();
        if (text.Length != Online.Length || !text.All(Online.Letters.Contains)) return false;
        code = text;
        Finish();
        return true;
    }

    private void Finish()
    {
        Typing = false;
        Menu.Say("");
        Menu.Point("Join");
    }

    public override bool Take(Key key, JoyButton pad)
    {
        char typed = key is >= Key.Kp0 and <= Key.Kp9 ? (char)('0' + (key - Key.Kp0)) : key is >= Key.Key0 and <= Key.Z ? (char)key : ' ';
        // Whoever simply begins to type means the code.
        if (!Typing && Online.Letters.Contains(typed))
        {
            code = new(' ', Online.Length);
            Type(0);
        }
        if (!Typing) return false;
        if (Online.Letters.Contains(typed)) Write(typed);
        else if (pad == JoyButton.A) Write(Online.Letters[cell]);
        else if (key == Key.Left) place = System.Math.Max(place - 1, 0);
        else if (key == Key.Right) place = System.Math.Min(place + 1, Online.Length - 1);
        else if (key is Key.Up or Key.Down) Put(Online.Letters[code[place] == ' ' ? 0 : Turned(Online.Letters.IndexOf(code[place]), key == Key.Up ? 1 : -1, Online.Letters.Length)]);
        else if (key == Key.Backspace || pad == JoyButton.X)
        {
            if (code[place] == ' ') place = System.Math.Max(place - 1, 0);
            Put(' ');
        }
        else if (key == Key.Enter) { if (Complete) Finish(); else Typing = false; }
        else if (key == Key.Escape || pad == JoyButton.B) Typing = false;
        else
        {
            // Over the letters, and round from one end of a row or a column to the other.
            var (row, column, rows) = (cell / Across, cell % Across, (Online.Letters.Length + Across - 1) / Across);
            (row, column) = pad switch
            {
                JoyButton.DpadUp => (Turned(row, -1, rows), column), JoyButton.DpadDown => (Turned(row, 1, rows), column),
                JoyButton.DpadLeft => (row, Turned(column, -1, Across)), JoyButton.DpadRight => (row, Turned(column, 1, Across)), _ => (row, column)
            };
            cell = System.Math.Min(row * Across + column, Online.Letters.Length - 1);
        }
        return true;

        void Write(char c)
        {
            Put(c);
            if (place == Online.Length - 1 && Complete) Finish(); else place = System.Math.Min(place + 1, Online.Length - 1);
        }

        void Put(char c) => code = code[..place] + c + code[(place + 1)..];
    }

    public override void Behind(float depth)
    {
        Paint.Text("Play a friend", 200, 226, 64, Palette.White, 1200, Painter.Title);
        Paint.Text("Enter the code that you were sent, or open a match and send yours.", 200, 280, 25, Palette.Dim, 1200);
        string say = Menu.Notice != "" ? Menu.Notice : Online.Trouble;
        if (say != "") Tell(say, 800 - Painter.Width(say, 22, Painter.Name) / 2 - 28, 690);
        if (Typing && Prompts.Pad) return;
        Paint.Text("Online play runs over Epic Online Services. Epic sees your internet address and a made-up number for this device. Your friend does not see your address.", 100, 806, 19, Palette.Dim, 1400);
        Paint.Text("It works between Windows, Mac and Linux.", 100, 834, 19, Palette.Dim, 1400);
    }

    public override System.Collections.Generic.IEnumerable<(string, string)> More => Typing && Prompts.Pad ? [("X", "Delete")] : [];

    // The letters to choose from with a gamepad, under the code.
    private void Keypad()
    {
        const float w = Across * Cell + 32, x = 800 - w / 2, y = Line + Tall + 22;
        int rows = (Online.Letters.Length + Across - 1) / Across;
        Paint.Surface(new(x, y, w, rows * Cell + 32), 28, Palette.Raised, 1.4f);
        for (int i = 0; i < Online.Letters.Length; i++)
        {
            float cx = x + 16 + i % Across * Cell, cy = y + 16 + i / Across * Cell;
            if (i == cell) Paint.Surface(new Rect2(cx, cy, Cell, Cell).Grow(3), Painter.Corner, Palette.White, 1);
            Paint.Text(Online.Letters[i].ToString(), cx, cy + Cell / 2 + 10, 28, i == cell ? Palette.Night : Palette.White, Cell, Painter.Figures);
        }
    }

    public override void Over()
    {
        // The five places of the code.
        bool on = Menu.On(Rows[0]);
        for (int i = 0; i < Online.Length; i++)
        {
            float x = From + i * Step;
            bool here = Typing ? i == place : on;
            var area = new Rect2(x, Line, Letter, Tall);
            if (here) Paint.Surface(area.Grow(4), 26, Palette.White, 1.4f);
            else Paint.Surface(area, 22, Palette.Fill);
            Paint.Text(code[i].ToString(), x, Line + 146, 130, here ? Palette.Night : Palette.White, Letter, Painter.Figures);
        }
        if (Typing && Prompts.Pad) Keypad();
    }
}
