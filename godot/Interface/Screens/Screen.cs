using Godot;
using System;
using System.Collections.Generic;

// How a row looks: a line with its value at the end, a tile with its value under the name, a button, the one thing most people came for, one of the few
// large words of the first page, or nothing, because the page draws it.
internal enum Look { Line, Tile, Button, Main, Item, Bare }

// Something the cursor can stand on. Act: what choosing it does. Turn: what left and right do; a row with only that is a choice.
internal sealed record Row(Rect2 Area, string Name, Look Look, Action? Act, Action<int>? Turn = null, Func<string>? Value = null, string Help = "", Func<float>? Share = null);

// One page of the menus: its rows, and what it draws behind and over them.
internal abstract class Screen(Menu menu)
{
    // The grid of every page: its edges, where its body begins and ends, and the space between large tiles and between rows.
    protected const float Left = 64, Right = 1536, Top = 148, Bottom = 796, Gap = 16, Space = 7;
    protected readonly Menu Menu = menu;
    protected Painter Paint => Menu.Paint;
    protected Fixture Fixture => Menu.Fixture;
    public readonly List<Row> Rows = [];

    // Fill in the rows. Called when the page opens and whenever what it offers has changed.
    public abstract void Build();
    // The row on which the cursor begins.
    public virtual int First => 0;
    // How much of the picture behind the page is covered. 1: it cannot be seen.
    public virtual float Cover => 1;
    // Whether the page draws the top of the screen itself.
    public virtual bool Whole => false;
    // Whether the line at the bottom has a ground of its own, and where it ends on the right.
    public virtual bool Banded => true;
    public virtual float Edge => Right;
    // What other buttons do on this page, for the line at the bottom.
    public virtual IEnumerable<(string Button, string What)> More => [];
    // Whether a row stands on a white card, where a white one would not be seen.
    public virtual bool Carded(Row row) => false;
    // How round the corners are of a row that the page draws itself.
    public virtual int Rounding(Row row) => Painter.Corner;
    public virtual void Behind() { }
    public virtual void Over() { }
    public virtual void Opened() { }
    // A page may keep an event for itself, and may have something of its own to go back from.
    public virtual bool Take(Key key, JoyButton pad) => false;
    public virtual bool Back() => false;
    // Whether something of the page's own has changed since it was drawn.
    public virtual bool Stale() => false;

    protected void Button(float x, float y, float w, float h, string name, Action act, bool main = false, string help = "") =>
        Rows.Add(new(new(x, y, w, h), name, main ? Look.Main : Look.Button, act, Help: help));
    protected void Choice(float x, float y, float w, float h, string name, Func<string> value, Action<int> turn, Look look = Look.Line, string help = "", Func<float>? share = null) =>
        Rows.Add(new(new(x, y, w, h), name, look, null, turn, value, help, share));
    protected static int Turned(int value, int by, int count) => (value + by + count) % count;

    // A word across the page that has to be seen.
    protected void Tell(string say, float y)
    {
        Paint.Box(Left, y, Right - Left, 48, Palette.Amber, Painter.Corner);
        Paint.Text(say, Left, y + 31, 20, Palette.Paper, Right - Left);
    }

    // The name of a group of rows.
    protected void Heading(string name, float x, float y) => Paint.Label(name, x + 2, y + 24, 19, Palette.Ink);
}
