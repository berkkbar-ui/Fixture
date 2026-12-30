using Godot;
using System;
using System.Collections.Generic;

// How a row looks: a line with its value at the end, a tile with its value under the name, a button, the one thing most people came for, one of the
// words in the bar of the first page, or nothing, because the page draws it.
internal enum Look { Line, Tile, Button, Main, Item, Bare }

// A value and everything it can be. Level: it goes from a lowest to a highest one and is moved along a bar, where the others are chosen from a list.
internal sealed record Pick(int Count, Func<int, string> Name, Func<int> Now, Action<int> Set, bool Level = false)
{
    public string Text => Name(Now());
    public float Share => Now() / (Count - 1f);
}

// Something the cursor can stand on. Act: what choosing it does. A row with a Pick instead lets the player change that value.
internal sealed record Row(Rect2 Area, string Name, Look Look, Action? Act, Pick? Pick = null, Func<string>? Value = null, string Help = "")
{
    public string Says => Pick?.Text ?? Value?.Invoke() ?? "";
}

// One page of the menus: its rows, and what it draws behind and over them.
internal abstract class Screen(Menu menu)
{
    // The grid of every page: its edges, where its body begins and ends, and the space between large tiles. Rows touch.
    public const float Right = 1536;
    protected const float Left = 64, Top = 148, Bottom = 796, Gap = 16;
    protected readonly Menu Menu = menu;
    protected Painter Paint => Menu.Paint;
    protected Fixture Fixture => Menu.Fixture;
    public readonly List<Row> Rows = [];

    // Fill in the rows. Called when the page opens and whenever what it offers has changed.
    public abstract void Build();
    // The row on which the cursor begins.
    public virtual int First => 0;
    // Whether the whole picture behind the page is out of focus, as behind dark glass. Otherwise it is only darker at the edges, where something is written on it.
    public virtual bool Frosted => true;
    public virtual void Dim()
    {
        var (all, below) = (Painter.All, Painter.All.End.Y - 900);
        Paint.Dusk(new(all.Position, new(all.Size.X, -all.Position.Y)), .7f, .7f, .7f, .7f);
        Paint.Dusk(new(all.Position.X, 0, all.Size.X, 260), .7f, .7f, 0, 0);
        Paint.Dusk(new(all.Position.X, 560, all.Size.X, 340), 0, 0, .75f, .75f);
        Paint.Dusk(new(all.Position.X, 900, all.Size.X, below), .75f, .75f, .75f, .75f);
    }
    // Whether the page draws its rows itself, in every state that they can be in.
    public virtual bool Calm => false;
    // Whether the page draws the top of the screen itself.
    public virtual bool Whole => false;
    // What other buttons do on this page, for the line at the bottom.
    public virtual IEnumerable<(string Button, string What)> More => [];
    // Whether a row stands on glass already.
    public virtual bool Carded(Row row) => false;
    protected void Card(float x, float y, float w, float h, int radius = Painter.Round) => Paint.Glass(new(x, y, w, h), radius);
    // How round the corners are of a row that the page draws itself.
    public virtual int Rounding(Row row) => Painter.Corner;
    public virtual void Behind() { }
    public virtual void Over() { }
    public virtual void Opened() { }
    // The cursor stands on another row.
    public virtual void Moved() { }
    // A page may keep an event for itself, and may have something of its own to go back from.
    public virtual bool Take(Key key, JoyButton pad) => false;
    public virtual bool Back() => false;
    // Whether something of the page's own has changed since it was drawn.
    public virtual bool Stale() => false;

    protected void Button(float x, float y, float w, float h, string name, Action act, bool main = false, string help = "") =>
        Rows.Add(new(new(x, y, w, h), name, main ? Look.Main : Look.Button, act, Help: help));
    protected void Choice(float x, float y, float w, float h, string name, Pick pick, Look look = Look.Line, string help = "") =>
        Rows.Add(new(new(x, y, w, h), name, look, null, pick, Help: help));
    protected static int Turned(int value, int by, int count) => (value + by + count) % count;

    // A word across the page that has to be seen.
    protected void Tell(string say, float y)
    {
        Paint.Box(Left, y, Right - Left, 48, Palette.Alert, Painter.Pill);
        Paint.Text(say, Left, y + 31, 20, Palette.Night, Right - Left);
    }

    // The name of a group of rows.
    protected void Heading(string name, float x, float y) => Paint.Label(name, x + 4, y + 24, 19, Palette.White);
}
