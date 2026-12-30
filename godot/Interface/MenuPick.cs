using Godot;
using System;

// Changing a value. Choosing its row opens it: a list of everything it can be. Only then do directions change anything, and the cursor stays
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
        if (pick.Count == 2)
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
        if (inside) Stand(Math.Clamp((int)((at.Y - area.Position.Y - Inside) / Option), 0, pick.Count - 1));
        if (!pressed) return;
        Sound(true);
        Set(pick, inside ? Picked : before);
    }

    private void Stand(int option)
    {
        if (option == Picked) return;
        Picked = option;
        Sound(false);
        Paint.Board.QueueRedraw();
    }

    // Where the list lies: over the row, with what is chosen now where it stood, but never beyond the page.
    private Rect2 Pane(Pick pick)
    {
        var row = Row!.Area;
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
