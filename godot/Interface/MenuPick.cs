using Godot;
using System;

// Changing a value. Choosing its row opens it: a list of everything it can be, or a bar to move along. Only then do directions change anything, and the cursor stays
// where it is until the player has chosen or gone back. What has just two values is simply switched over.
internal sealed partial class Menu
{
    private const float Option = 56, Inside = 10;
    // Whether the value of the row under the cursor is open, which option the list stands on, and the first one that is seen.
    public bool Picking { get; private set; }
    public int Picked { get; private set; }
    private int before;

    private void Open(Pick pick)
    {
        if (pick.Count == 2 && !pick.Level)
        {
            Set(pick, 1 - pick.Now());
            return;
        }
        (Picking, Picked, before) = (true, pick.Now(), pick.Now());
    }

    // Choosing may change the rows of the page, so the row is not asked for anything afterwards.
    private void Set(Pick pick, int value)
    {
        Picking = false;
        if (value != pick.Now()) pick.Set(value);
        Paint.Board.QueueRedraw();
    }

    private bool Choosing(Key key, JoyButton pad)
    {
        var pick = Row!.Pick!;
        if (key is Key.Enter or Key.Space || pad == JoyButton.A)
        {
            Sound(true);
            Set(pick, Picked);
        }
        else if (key == Key.Escape || pad == JoyButton.B)
        {
            Sound(true);
            Set(pick, before);
        }
        else
        {
            int way = key is Key.Down or Key.Right || pad is JoyButton.DpadDown or JoyButton.DpadRight ? 1 : key is Key.Up or Key.Left || pad is JoyButton.DpadUp or JoyButton.DpadLeft ? -1 : 0;
            // On a bar up is more.
            if (pick.Level && (key is Key.Up or Key.Down || pad is JoyButton.DpadUp or JoyButton.DpadDown)) way = -way;
            Stand(Math.Clamp(Picked + way, 0, pick.Count - 1));
        }
        return true;
    }

    // With the mouse: over an option, on it, or beside the list, which closes it.
    private void Choosing(Vector2 at, bool pressed)
    {
        var pick = Row!.Pick!;
        var area = Pane(pick);
        bool inside = area.HasPoint(at);
        if (inside && pick.Level) { if (pressed) Stand(Mathf.RoundToInt(Mathf.Clamp((at.X - area.Position.X - 24) / (area.Size.X - 48), 0, 1) * (pick.Count - 1))); }
        else if (inside) Stand(Math.Clamp((int)((at.Y - area.Position.Y - Inside) / Option), 0, pick.Count - 1));
        if (!pressed || inside && pick.Level) return;
        Sound(true);
        Set(pick, inside || pick.Level ? Picked : before);
    }

    private void Stand(int option)
    {
        if (option == Picked) return;
        Picked = option;
        Sound(false);
        // What can be heard or seen at once changes at once.
        if (Row!.Pick!.Level) Row.Pick.Set(option);
        Paint.Board.QueueRedraw();
    }

    // Where the list lies: over the row, with what is chosen now where it stood, but never beyond the page.
    private Rect2 Pane(Pick pick)
    {
        var row = Row!.Area;
        row.Position -= new Vector2(0, moved);
        if (pick.Level) return new(row.Position.X, row.Position.Y - 6, row.Size.X, row.Size.Y + 12);
        float w = 0;
        for (int i = 0; i < pick.Count; i++) w = Mathf.Max(w, Painter.Width(pick.Name(i), 24, Painter.Name) + 104);
        float h = pick.Count * Option + 2 * Inside, right = row.End.X;
        w = Mathf.Clamp(w, Mathf.Min(row.Size.X, 300), 460);
        float x = row.Size.X > w * 1.5f ? right - w : row.GetCenter().X - w / 2;
        float y = row.GetCenter().Y - Inside - (before + .5f) * Option;
        return new(Mathf.Clamp(x, 40, 1560 - w), Mathf.Clamp(y, 40, Mathf.Max(40, 826 - h)), w, h);
    }

    // The open value over everything else, which steps back.
    private void Offer()
    {
        var pick = Row!.Pick!;
        var all = Painter.All;
        Paint.Dusk(all, .42f, .42f, .42f, .42f);
        var area = Pane(pick);
        Paint.Surface(area, 26, Palette.Raised, 1.6f);
        if (pick.Level)
        {
            float middle = area.GetCenter().Y, from = area.Position.X + 24, wide = area.Size.X - 48;
            Paint.Text(Row.Name, from, middle + 7, 19, Palette.White, 0, Painter.Name);
            Paint.Text(pick.Name(Picked), from + wide, middle + 7, 21, Palette.White, -1, Painter.Figures);
            Paint.Bar(from + wide - 330, middle - 4, 240, 8, Picked / (pick.Count - 1f), Palette.White);
            Paint.Dot(from + wide - 330 + 240 * Picked / (pick.Count - 1f), middle, 11, Palette.White);
            return;
        }
        for (int i = 0; i < pick.Count; i++)
        {
            float x = area.Position.X + Inside, y = area.Position.Y + Inside + i * Option, w = area.Size.X - 2 * Inside;
            bool on = i == Picked;
            if (on) Paint.Surface(new(x, y, w, Option), 17, Palette.White);
            if (i == before) Paint.Tick(x + 24, y + Option / 2, 8, on ? Palette.Night : Palette.White);
            Paint.Fit(pick.Name(i), x + 48, y + Option / 2 + 8, 24, on ? Palette.Night : Palette.White, w - 64, on || i == before ? Painter.Name : Painter.Body);
        }
    }
}
