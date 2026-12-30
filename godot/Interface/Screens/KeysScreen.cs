using Godot;

// Everything a button does, one part of the game after another, as it is called on what the player holds. The keys of a keyboard can be changed.
internal sealed class KeysScreen(Menu menu) : Screen(menu)
{
    private const float Aside = 296, From = Left + Aside + Gap, Wide = (Right - From - 2 * Inner) / 2, High = 52, Inner = 12, Line = 49;
    private const string Keyboard = "Keyboard";
    private static readonly int Parts = Guide.Sections.Length;
    // Which part is shown, the keyboard after all others, and whose keys.
    private int part, side;
    // Whether the row under the cursor waits for a key.
    public bool Listening { get; private set; }
    public override bool Carded(Row row) => row.Area.Position.X >= From;

    public override void Opened() => (part, side, Listening) = (0, 0, false);
    private int Binding => Menu.Cursor - Parts - 2;

    public override void Build()
    {
        for (int i = 0; i <= Parts; i++)
        {
            int to = i;
            Button(Left, Top + i * High, Aside, High, i < Parts ? Guide.Sections[i].Name : Keyboard, () => { if (to == Parts) Menu.Point("Keys of"); });
        }
        if (part < Parts) return;
        Choice(From + Inner, Top + Inner, 2 * Wide, High, "Keys of", new(2, i => $"Player {i + 1}", () => side, i => side = i));
        for (int i = 0; i < Settings.ButtonNames.Length; i++)
        {
            int button = i;
            Rows.Add(new(new(From + Inner + i / 10 * Wide, Top + Inner + High + 12 + i % 10 * High, Wide, High), Settings.ButtonNames[i], Look.Line, () => { Listening = true; Menu.Say(""); },
                Value: () => Listening && Binding == button ? "press a key" : Prompts.Name(Menu.Settings.Side(side).Bindings[button])));
        }
    }

    // The part follows the cursor down the list.
    public override void Moved()
    {
        if (Menu.Cursor > Parts || Menu.Cursor == part) return;
        part = Menu.Cursor;
        Menu.Renew(Menu.RowName);
    }

    public override bool Take(Key key, JoyButton pad)
    {
        if (!Listening) return false;
        if (key == Key.Escape || pad == JoyButton.B) Listening = false;
        else if (key != Key.None)
        {
            string? taken = Menu.Settings.Bind(side, Binding, key);
            Menu.Say(taken == null ? "" : $"{Prompts.Name(key)} is used by {taken}");
            if (taken != null) return true;
            Listening = false;
            Menu.Settings.Save();
        }
        return true;
    }

    // From the keys back to the list of the parts.
    public override bool Back()
    {
        if (Menu.Cursor <= Parts) return false;
        Menu.Point(Keyboard);
        return true;
    }

    public override void Behind() => Card(From, Top, Right - From, Bottom - Top);

    public override void Over()
    {
        if (part == Parts)
        {
            float y = Bottom - 26;
            if (Menu.Notice != "") Paint.Text(Menu.Notice, From + Inner, y, 19, Palette.Alert, 2 * Wide);
            else if (Listening) Paint.Text("Press the new key, or Escape to keep the old one", From + Inner, y, 19, Palette.White, 2 * Wide);
            return;
        }
        var rows = Guide.Sections[part].Rows;
        for (int i = 0; i < rows.Length; i++)
        {
            float x = From + 36, y = Top + 34 + (i + .5f) * Line;
            foreach (string piece in Prompts.Parts(Prompts.Pad ? rows[i].Key : Prompts.OnKeys(rows[i].Key, Menu.Settings.Side(0)))) x += Paint.Key(piece, x, y) + 4;
            Paint.Text(rows[i].What, From + 260, y + 7, 21, Palette.White);
        }
    }
}
