using Godot;
using System;
using System.Linq;

// Everything a button does. The parts of the game are the list on the right, and what belongs to the one under the cursor is on the left, as it is called on what the player holds. The last
// one opens the keys of the keyboard, which can be changed.
internal sealed class KeysScreen(Menu menu) : ListScreen(menu)
{
    private const float Half = (Right - Left - 32) / 2, Key = 60;
    private const string Keyboard = "Keyboard";
    private static int Last => Guide.Sections.Length;
    // Whose keys.
    private int side;
    // Whether the row under the cursor waits for a key.
    public bool Listening { get; private set; }

    public override void Opened()
    {
        base.Opened();
        (side, Listening) = (0, false);
    }

    private int Binding => Menu.Cursor - 1;

    public override void Build()
    {
        if (Part < 0)
        {
            for (int i = 0; i <= Last; i++) Rows.Add(new(Place(i), i < Last ? Guide.Sections[i].Name : Keyboard, Look.Line, i < Last ? () => { } : () => Enter(Last)));
            return;
        }
        Rows.Add(new(new(Left, 122, Half, 54), "Keys of", Look.Line, null, new(2, i => $"Player {i + 1}", () => side, i => side = i)));
        for (int i = 0; i < Settings.ButtonNames.Length; i++)
        {
            int button = i;
            Rows.Add(new(new(Left + i / 10 * (Half + 32), 190 + i % 10 * Key, Half, Key - 8), Settings.ButtonNames[i], Look.Line, () => { Listening = true; Menu.Say(""); },
                Value: () => Listening && Binding == button ? "press a key" : Prompts.Name(Menu.Settings.Side(side).Bindings[button])));
        }
    }

    public override bool Back()
    {
        if (Part < 0) return false;
        Part = -1;
        Menu.Renew(Keyboard);
        return true;
    }

    public override bool Take(Key key, JoyButton pad)
    {
        if (!Listening) return false;
        if (key == Godot.Key.Escape || pad == JoyButton.B) Listening = false;
        else if (key != Godot.Key.None)
        {
            string? taken = Menu.Settings.Bind(side, Binding, key);
            Menu.Say(taken == null ? "" : $"{Prompts.Name(key)} is used by {taken}");
            if (taken != null) return true;
            Listening = false;
            Menu.Settings.Save();
        }
        return true;
    }

    public override void Behind()
    {
        if (Part >= 0)
        {
            string say = Menu.Notice != "" ? Menu.Notice : Listening ? "Press the new key, or Escape to keep the old one." : "Choose what to change, then press the new key.";
            Paint.Text(say, Right, 156, 22, Menu.Notice != "" ? Palette.Alert : Listening ? Palette.White : Palette.Dim, -1);
            return;
        }
        if (Menu.Cursor >= Last)
        {
            Portrait(Icon.Pad, Keyboard, "Every key of both players, and how to change it.");
            return;
        }
        var rows = Guide.Sections[Menu.Cursor].Rows;
        string[][] keys = [.. Array.ConvertAll(rows, row => Prompts.Parts(Prompts.Pad ? row.Key : Prompts.OnKeys(row.Key, Menu.Settings.Side(0))).ToArray())];
        float wide = 0;
        foreach (var pieces in keys) wide = Mathf.Max(wide, pieces.Sum(piece => Painter.KeyWidth(piece) + 4));
        // As many as there are, evenly about the middle, and what they do in a column of its own.
        float line = Mathf.Min(62, 660f / rows.Length), y = Top + 340 - rows.Length * line / 2, column = Left + wide + 30;
        for (int i = 0; i < rows.Length; i++, y += line)
        {
            float x = Left;
            foreach (string piece in keys[i]) x += Paint.Key(piece, x, y) + 4;
            Paint.Fit(rows[i].What, column, y + 8, 24, Palette.White, From - 60 - column, Painter.Body);
        }
    }
}
