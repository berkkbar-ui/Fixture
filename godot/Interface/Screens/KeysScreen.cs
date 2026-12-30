using Godot;
using System;
using System.Linq;

// Everything a button does, one part of the game after the other: left and right turn to the next one, and under it stands each button as it is called on what the player holds. The last two
// are the keys of the keyboard, which can be changed.
internal sealed class KeysScreen(Menu menu) : Screen(menu)
{
    // The part that is seen, and whose keys if it is one of the last two.
    private int section;
    private int Whose => section - Guide.Sections.Length;
    private static string Named(int i) => i < Guide.Sections.Length ? Guide.Sections[i].Name : $"Keys of player {i - Guide.Sections.Length + 1}";
    // Whether the row under the cursor waits for a key.
    public bool Listening { get; private set; }

    public override void Opened()
    {
        (section, Listening) = (0, false);
    }

    private int Binding => Menu.Cursor - 1;

    public override void Build()
    {
        Rows.Add(new(new(Edge, Top - 20, Wide, High), "Controls", Look.Line, null, new(Guide.Sections.Length + 2, Named, () => section, i =>
        {
            section = i;
            Menu.Renew("Controls");
        })));
        if (Whose < 0) return;
        // All twenty in one list.
        const float each = 31;
        for (int i = 0; i < Settings.ButtonNames.Length; i++)
        {
            int button = i;
            Rows.Add(new(new(Edge, Top + 42 + i * each, Wide, each - 2), Settings.ButtonNames[i], Look.Line, () => { Listening = true; Menu.Say(""); },
                Value: () => Listening && Binding == button ? "press a key" : Prompts.Name(Menu.Settings.Side(Whose).Bindings[button])));
        }
    }

    public override bool Take(Key key, JoyButton pad)
    {
        if (!Listening) return false;
        if (key == Godot.Key.Escape || pad == JoyButton.B) Listening = false;
        else if (key != Godot.Key.None)
        {
            string? taken = Menu.Settings.Bind(Whose, Binding, key);
            Menu.Say(taken == null ? "" : $"{Prompts.Name(key)} is used by {taken}");
            if (taken != null) return true;
            Listening = false;
            Menu.Settings.Save();
        }
        return true;
    }

    public override void Behind()
    {
        if (Whose >= 0)
        {
            string say = Menu.Notice != "" ? Menu.Notice : Listening ? "Press the new key, or Escape to keep the old one." : "";
            Paint.Text(say, Edge, Bottom + 26, 21, Menu.Notice != "" ? Palette.Alert : Palette.White, Wide);
            return;
        }
        var rows = Guide.Sections[section].Rows;
        string[][] keys = [.. Array.ConvertAll(rows, row => Prompts.Parts(Prompts.Pad ? row.Key : Prompts.OnKeys(row.Key, Menu.Settings.Side(0))).ToArray())];
        float wide = 0;
        foreach (var pieces in keys) wide = Mathf.Max(wide, pieces.Sum(piece => Painter.KeyWidth(piece) + 4));
        // What they do stands in a column of its own.
        float line = Mathf.Min(Step, 640f / rows.Length), y = Top + 86, column = Edge + 24 + wide + 30;
        for (int i = 0; i < rows.Length; i++, y += line)
        {
            float x = Edge + 24;
            foreach (string piece in keys[i]) x += Paint.Key(piece, x, y) + 4;
            Paint.Fit(rows[i].What, column, y + 8, 24, Palette.White, Edge + Wide - column, Painter.Body);
        }
    }
}
