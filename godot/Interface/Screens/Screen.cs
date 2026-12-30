using Godot;
using System;
using System.Collections.Generic;

// How a row looks. Line: one of a list, a name with its value at the end. Capsule: something to do, or a value to change, on a line with others. Tile: a picture of what is chosen, which the page
// draws. Bare: the page draws all of it.
internal enum Look { Line, Capsule, Tile, Bare }

// A value and everything it can be. Level: it goes from a lowest to a highest one and is moved along a bar, where the others are chosen from a list.
internal sealed record Pick(int Count, Func<int, string> Name, Func<int> Now, Action<int> Set, bool Level = false)
{
    public string Text => Name(Now());
    public float Share => Now() / (Count - 1f);
}

// Something the cursor can stand on. Act: what choosing it does. A row with a Pick instead lets the player change that value. Label: what is written on it, if not its name.
internal sealed record Row(Rect2 Area, string Name, Look Look, Action? Act, Pick? Pick = null, Func<string>? Value = null, string Help = "", string Label = "")
{
    public string Says => Pick?.Text ?? Value?.Invoke() ?? "";
    public string Reads => Label != "" ? Label : Name;
}

// One page of the menus: its rows, and what it draws behind and over them. The picture fills the screen, and what can be done floats on it.
internal abstract class Screen(Menu menu)
{
    // The grid of every page. A television may cut off its edges and is looked at from three metres: nothing stands closer to them than Apple asks for on its own, and what is to be read is
    // no smaller than 19 units, which are 23 points of a full HD picture. See docs/design.md.
    public const float Left = 68, Right = 1532;
    protected const float Top = 150, Bottom = 850, Gap = 16;
    protected readonly Menu Menu = menu;
    protected Painter Paint => Menu.Paint;
    protected Fixture Fixture => Menu.Fixture;
    public readonly List<Row> Rows = [];

    // Fill in the rows. Called when the page opens and whenever what it offers has changed.
    public abstract void Build();
    // The row on which the cursor begins.
    public virtual int First => 0;
    // Whether the page covers everything behind it. Otherwise the stadium or the match is seen.
    public virtual bool Covers => true;
    // How far the page has to be moved up for the row under the cursor, in units. What Behind draws stays where it is.
    public virtual float Scroll => 0;
    // What other buttons do on this page.
    public virtual IEnumerable<(string Button, string What)> More => [];
    // depth: how far the page has been moved away from its beginning, 0 to 1.
    public virtual void Behind(float depth) { }
    // What moves with the rows, under them and over them.
    public virtual void Body() { }
    public virtual void Over() { }
    public virtual void Opened() { }
    // The cursor stands on another row.
    public virtual void Moved() { }
    // A page may keep an event for itself, and may have something of its own to go back from.
    public virtual bool Take(Key key, JoyButton pad) => false;
    public virtual bool Back() => false;
    // Whether something of the page's own has changed since it was drawn.
    public virtual bool Stale() => false;

    // Things to do on one line, each as wide as its name asks for. Returns where the line ends.
    protected float Capsules(float x, float y, params (string Name, string Label, Action Act)[] all)
    {
        foreach (var (name, label, act) in all)
        {
            float w = Painter.Width(label != "" ? label : name, Menu.Type, Painter.Name) + 60;
            Rows.Add(new(new(x, y, w, Menu.High), name, Look.Capsule, act, Label: label));
            x += w + Gap;
        }
        return x;
    }

    protected static int Turned(int value, int by, int count) => (value + by + count) % count;

    // A word that has to be seen.
    protected void Tell(string say, float x, float y)
    {
        float w = Painter.Width(say, 22, Painter.Name) + 56;
        Paint.Surface(new(x, y, w, 50), 25, Palette.Alert);
        Paint.Text(say, x, y + 33, 22, Palette.Night, w, Painter.Name);
    }

    // The stadium gets darker below and behind the bar at the top, and everywhere once the page has been moved on to what lies under its first view.
    protected void Dusk(float depth, float from = 330)
    {
        var all = Painter.All;
        Paint.Dusk(new(all.Position.X, 0, all.Size.X, 190), .55f, .55f, 0, 0);
        Paint.Dusk(new(all.Position, new(all.Size.X, -all.Position.Y)), .55f, .55f, .55f, .55f);
        Paint.Dusk(new(all.Position.X, from, all.Size.X, 900 - from), 0, 0, .94f, .94f);
        Paint.Dusk(new(all.Position.X, 900, all.Size.X, all.End.Y - 900), .94f, .94f, .94f, .94f);
        if (depth <= 0) return;
        Paint.Fade = depth;
        Paint.Card(Paint.Seen, Palette.Night with { A = .74f }, true, 0);
        Paint.Fade = 1;
    }
}

// A list on the right, and on the left a large sign with a word about what the cursor stands on. Choosing one of the list opens a list of its own in the same place.
internal abstract class ListScreen(Menu menu) : Screen(menu)
{
    protected const float From = 800, High = 64, Step = 72;
    // The part that is open, or -1 for the list of all of them.
    protected int Part = -1;

    public override void Opened() => Part = -1;

    protected void Enter(int part)
    {
        Part = part;
        Menu.Renew();
    }

    protected Rect2 Place(int i) => new(From, Top + i * Step, Right - From, High);

    protected void Portrait(Sign sign, string name, string word)
    {
        const float middle = 400;
        Paint.Icon(sign, middle, 330, 190, Palette.White);
        Paint.Text(name, middle - 330, 508, 46, Palette.White, 660, Painter.Title);
        float y = 556;
        foreach (string line in Painter.Lines(word, 23, 540))
        {
            Paint.Text(line, middle - 330, y, 23, Palette.Dim, 660);
            y += 34;
        }
    }
}
