using Godot;
using System;
using System.Collections.Generic;

// How a row looks. Line: one of a list, a name with its value at the end. Capsule: something to do, or a value, on a line with others. Tile: a value with a sign on a card, beside others. Bare: the
// page draws all of it.
internal enum Look { Line, Capsule, Tile, Bare }

// A value and everything it can be. Level: it goes from a lowest to a highest one and stops at both, where the others go round.
internal sealed record Pick(int Count, Func<int, string> Name, Func<int> Now, Action<int> Set, bool Level = false)
{
    public string Text => Name(Now());
    public float Share => Now() / (Count - 1f);

    public void Step(int by)
    {
        int now = Now(), to = Level ? Math.Clamp(now + by, 0, Count - 1) : (now + by + Count) % Count;
        if (to != now) Set(to);
    }
}

// Something the cursor can stand on. Act: what the main button does. Pick: a value, which left and right change in a list, and up and down on a tile. Label: what is written on it, if not its name. Turn: how its value goes on, if not simply to the next one.
internal sealed record Row(Rect2 Area, string Name, Look Look, Action? Act, Pick? Pick = null, Func<string>? Value = null, string Help = "", string Label = "", Action<int>? Turn = null)
{
    public string Reads => Label != "" ? Label : Name;

    public string Says => Pick?.Text ?? Value?.Invoke() ?? "";
}

// One page of the menus: its rows, and what it draws behind and over them.
internal abstract class Screen(Menu menu)
{
    // The grid of every page. A television may cut off its edges and is looked at from three metres: nothing stands close to them, and what is to be read is no smaller than 19 units, which are
    // 23 points of a full HD picture. See docs/design.md.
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
    // What other buttons do on this page.
    public virtual IEnumerable<(string Button, string What)> More => [];
    // How far a long page has to be moved up for the row under the cursor. What Behind draws stays where it is.
    public virtual float Scroll => 0;
    // What is behind the page, and what lies under its rows and over them.
    public virtual void Behind() { }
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

    // A list in the middle of a page.
    protected const float High = 52, Step = 56, Wide = 860, Edge = 800 - Wide / 2;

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

    // The picture gets darker behind the bar at the top, at the left, where a page says who plays whom, and from one height downwards.
    protected void Dusk(float below)
    {
        var all = Painter.All;
        Paint.Dusk(new(all.Position.X, 0, all.Size.X, 190), .55f, .55f, 0, 0);
        Paint.Dusk(new(all.Position, new(all.Size.X, -all.Position.Y)), .55f, .55f, .55f, .55f);
        Paint.Dusk(new(all.Position.X, below, all.Size.X, 900 - below), 0, 0, .94f, .94f);
        Paint.Dusk(new(all.Position.X, 900, all.Size.X, all.End.Y - 900), .94f, .94f, .94f, .94f);
        // In steps, so that no edge is seen where it begins and ends.
        const float from = 260, to = 980;
        Paint.Shade(all.Position.X, from, all.Position.Y, all.End.Y, Dark(0), Dark(0));
        for (int i = 0; i < 8; i++) Paint.Shade(Mathf.Lerp(from, to, i / 8f), Mathf.Lerp(from, to, (i + 1) / 8f), all.Position.Y, all.End.Y, Dark(i / 8f), Dark((i + 1) / 8f));

        static Color Dark(float share) => Palette.Night with { A = .86f * (1 - Mathf.SmoothStep(0, 1, share)) };
    }
}
