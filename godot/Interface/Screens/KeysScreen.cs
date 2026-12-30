using Godot;
using System;
using System.Linq;

// Everything a button does. The parts of the game are at the left, and what belongs to the one under the cursor beside them, as it is called on what the player holds. The last part is the
// keys of the keyboard, which can be changed.
internal sealed class KeysScreen(Menu menu) : ListScreen(menu)
{
    private const float Half = (Right - From - 24) / 2, Key = 56;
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

    private int Binding => Menu.Cursor - Last - 2;
    protected override string[] Parts => [.. Guide.Sections.Select(s => s.Name), Keyboard];
    protected override void Do(int part) { }

    protected override void Fill()
    {
        if (Part < Last) return;
        Rows.Add(new(new(From, Top, Half, High), "Keys of", Look.Line, null, new(2, i => $"Player {i + 1}", () => side, i => side = i)));
        for (int i = 0; i < Settings.ButtonNames.Length; i++)
        {
            int button = i;
            Rows.Add(new(new(From + i / 10 * (Half + 24), Top + 70 + i % 10 * Key, Half, Key - 4), Settings.ButtonNames[i], Look.Line, () => { Listening = true; Menu.Say(""); },
                Value: () => Listening && Binding == button ? "press a key" : Prompts.Name(Menu.Settings.Side(side).Bindings[button])));
        }
    }

    public override bool Take(Key key, JoyButton pad)
    {
        if (!Listening) return base.Take(key, pad);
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
        base.Behind();
        if (Part == Last)
        {
            string say = Menu.Notice != "" ? Menu.Notice : Listening ? "Press the new key, or Escape to keep the old one." : "";
            Paint.Text(say, Right, Top + 34, 21, Menu.Notice != "" ? Palette.Alert : Listening ? Palette.White : Palette.Dim, -1);
            return;
        }
        var rows = Guide.Sections[Part].Rows;
        string[][] keys = [.. Array.ConvertAll(rows, row => Prompts.Parts(Prompts.Pad ? row.Key : Prompts.OnKeys(row.Key, Menu.Settings.Side(0))).ToArray())];
        float wide = 0;
        foreach (var pieces in keys) wide = Mathf.Max(wide, pieces.Sum(piece => Painter.KeyWidth(piece) + 4));
        // What they do stands in a column of its own.
        float line = Mathf.Min(Step, 680f / rows.Length), y = Top + High / 2, column = From + 24 + wide + 30;
        for (int i = 0; i < rows.Length; i++, y += line)
        {
            float x = From + 24;
            foreach (string piece in keys[i]) x += Paint.Key(piece, x, y) + 4;
            Paint.Fit(rows[i].What, column, y + 8, 24, Palette.White, Right - column, Painter.Body);
        }
    }
}
