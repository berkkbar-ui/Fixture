using Godot;
using System.Linq;

// The way to a match against a friend: open one, or enter the code of his. What comes after either is the page Room.
internal sealed class OnlineScreen(Menu menu) : Screen(menu)
{
    private const float Wide = (Right - Left - Gap) / 2, Second = Right - Wide, High = 392, Inner = 32, Line = Top + 136, Below = Top + High - 88 - Inner;
    private const float Letter = 84, Step = 92;
    // The letters for a gamepad, in rows of so many, and the one its cursor stands on.
    private const int Across = 8;
    private const float Cell = 62;
    private int cell;
    // The code of a match to join, letter by letter, and the letter that is being typed.
    private string code = new(' ', Online.Length);
    private int place;
    public bool Typing { get; private set; }
    private Online Online => Menu.Online;
    private bool Complete => !code.Contains(' ');

    public override void Opened() => Typing = false;
    public override bool Carded(Row row) => true;

    public override void Build()
    {
        Button(Left + Inner, Below, Wide - 2 * Inner, 88, "Open a match", () => Go(() => Online.Open()), true);
        Rows.Add(new(new(Second + Inner, Line, 4 * Step + Letter, 104), "Code", Look.Bare, () => Type(System.Math.Max(code.IndexOf(' '), 0))));
        Rows.Add(new(new(Second + Inner + 5 * Step + 8, Line, Wide - 2 * Inner - 5 * Step - 8, 104), "Paste", Look.Button, () => { if (!Menu.Paste(DisplayServer.ClipboardGet())) Menu.Say("There is no code to paste. Copy it first, then come back here."); }));
        Button(Second + Inner, Below, Wide - 2 * Inner, 88, "Join", Join, true);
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

    public override void Behind()
    {
        Part(Left, "Open a match", "You get a code. Send it to your friend, who enters it here.");
        Part(Second, "Join your friend", "Enter the code you were sent.");
        string say = Menu.Notice != "" ? Menu.Notice : Online.Trouble;
        if (say != "") Tell(say, Top + High + Gap);
        Paint.Text("Then you see each other's teams, and the match begins when both are ready. It works between Windows, Mac and Linux.", Left + 4, 652, 20, Palette.White);
        Paint.Text("Online play runs over Epic Online Services. Epic sees your internet address and a made-up number for this device.", Left + 4, 690, 18, Palette.Soft);
        Paint.Text("Your friend does not see your address.", Left + 4, 716, 18, Palette.Soft);
    }

    private void Part(float x, string name, string help)
    {
        Card(x, Top, Wide, High);
        Paint.Text(name, x + Inner, Top + 62, 34, Palette.Ink, 0, Painter.Name);
        Paint.Text(help, x + Inner, Top + 98, 20, Palette.Quiet);
    }

    public override System.Collections.Generic.IEnumerable<(string, string)> More => Typing && Prompts.Pad ? [("X", "Delete")] : [];

    // The letters to choose from with a gamepad, under the code.
    private void Keypad()
    {
        const float w = Across * Cell + 32, x = Second + Inner, y = Line + 116;
        int rows = (Online.Letters.Length + Across - 1) / Across;
        Paint.Surface(new(x, y, w, rows * Cell + 32), Painter.Corner, Palette.Paper, .5f);
        for (int i = 0; i < Online.Letters.Length; i++)
        {
            float cx = x + 16 + i % Across * Cell, cy = y + 16 + i / Across * Cell;
            if (i == cell) Paint.Surface(new(cx, cy, Cell, Cell), Painter.Corner - 6, Palette.Grass);
            Paint.Text(Online.Letters[i].ToString(), cx, cy + 41, 27, i == cell ? Palette.White : Palette.Ink, Cell, Painter.Figures);
        }
    }

    public override void Over()
    {
        // The five places of the code.
        var row = Rows[1];
        for (int i = 0; i < Online.Length; i++)
        {
            float x = row.Area.Position.X + i * Step, y = row.Area.Position.Y, h = row.Area.Size.Y;
            bool here = Typing ? i == place : Menu.On(row);
            Paint.Surface(new(x, y, Letter, h), Painter.Corner, here ? Palette.Lifted : new(Palette.Rail, .45f), 0, Palette.Ink, Typing && here ? 3 : 0);
            Paint.Text(code[i].ToString(), x, y + 74, 60, Palette.Ink, Letter, Painter.Figures);
            if (code[i] == ' ') Paint.Box(x + 26, y + 74, Letter - 52, 4, here ? Palette.Ink : Palette.Quiet);
        }
        if (Typing && Prompts.Pad) Keypad();
    }
}
