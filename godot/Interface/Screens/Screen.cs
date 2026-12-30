using Godot;
using System;
using System.Collections.Generic;

// How a row looks. Line: one of a list, a name with its value at the end. Button: something to do, or a value to step through, beside others. Bare: the page draws all of it.
internal enum Look { Line, Button, Bare }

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

// Something the cursor can stand on. Act: what the main button does. Pick: what left and right change. Turn: how they do it, if not simply to the next one.
internal sealed record Row(Rect2 Area, string Name, Look Look, Action? Act, Pick? Pick = null, Func<string>? Value = null, string Help = "", Action<int>? Turn = null)
{
    public string Says => Pick?.Text ?? Value?.Invoke() ?? "";
}

// One page of the menus: its rows, and what it draws behind and over them.
internal abstract class Screen(Menu menu)
{
    // The grid of every page. A television may cut off its edges and is looked at from three metres: nothing stands close to them, and what is to be read is no smaller than 19 units, which are
    // 23 points of a full HD picture. See docs/design.md.
    public const float Left = 68, Right = 1532;
    protected const float Top = 150, Bottom = 850;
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
    // The list that a row belongs to. Up and down stay in it.
    public virtual int List(int row) => 0;
    // What other buttons do on this page.
    public virtual IEnumerable<(string Button, string What)> More => [];
    // What is behind the page, and what lies over its rows.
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

    // A list on the left: every page that lies over a picture has one.
    protected const float Wide = 540, High = 52, Step = 56;
    protected void Entry(float y, string name, Action? act, Pick? pick = null) => Rows.Add(new(new(Left, y, Wide, High), name, Look.Line, act, pick));

    // What most people came for.
    protected void Primary(float y, string name, Action act) => Rows.Add(new(new(Left, y, Painter.Width(name, Menu.Type, Painter.Name) + 88, Menu.High), name, Look.Button, act));

    protected static int Turned(int value, int by, int count) => (value + by + count) % count;

    // A word that has to be seen.
    protected void Tell(string say, float x, float y)
    {
        float w = Painter.Width(say, 22, Painter.Name) + 48;
        Paint.Surface(new(x, y, w, 48), Painter.Corner, Palette.Alert);
        Paint.Text(say, x, y + 32, 22, Palette.Night, w, Painter.Name);
    }

    // The picture gets darker behind the bar at the top and at the left, where the lists are.
    protected void Dusk()
    {
        var all = Painter.All;
        Paint.Dusk(new(all.Position.X, 0, all.Size.X, 190), .7f, .7f, 0, 0);
        Paint.Dusk(new(all.Position, new(all.Size.X, -all.Position.Y)), .7f, .7f, .7f, .7f);
        // In steps, so that no edge is seen where it begins and ends.
        const float from = 260, to = 940;
        Paint.Shade(all.Position.X, from, all.Position.Y, all.End.Y, Dark(0), Dark(0));
        for (int i = 0; i < 8; i++) Paint.Shade(Mathf.Lerp(from, to, i / 8f), Mathf.Lerp(from, to, (i + 1) / 8f), all.Position.Y, all.End.Y, Dark(i / 8f), Dark((i + 1) / 8f));

        static Color Dark(float share) => Palette.Night with { A = .86f * (1 - Mathf.SmoothStep(0, 1, share)) };
    }
}

// The parts of a page in a list at the left, and what belongs to the one under the cursor beside it. The main button or right leads into it, and the way back out again.
internal abstract class ListScreen(Menu menu) : Screen(menu)
{
    private const float Narrow = 380;
    protected const float From = Left + Narrow + 80;
    // The part that is seen, and how many there are.
    protected int Part { get; private set; }
    private int parts;
    protected bool Inside => Menu.Cursor >= parts;

    public override void Opened() => Part = 0;
    public override int First => Part;
    public override int List(int row) => row < parts ? 0 : 1;

    // The names of the parts, the rows of the one that is seen, and what a part does that has none.
    protected abstract string[] Parts { get; }
    protected abstract void Fill();
    protected abstract void Do(int part);

    public sealed override void Build()
    {
        var names = Parts;
        parts = names.Length;
        for (int i = 0; i < parts; i++)
        {
            int part = i;
            Rows.Add(new(new(Left, Top + i * Step, Narrow, High), names[i], Look.Line, () => Enter(part)));
        }
        Fill();
    }

    protected Rect2 Place(int i) => new(From, Top + i * Step, Right - From, High);

    private void Enter(int part)
    {
        if (part != Part)
        {
            Part = part;
            Menu.Renew(Menu.RowName);
        }
        if (Rows.Count > parts) Menu.Hover(parts); else Do(part);
    }

    public override void Moved()
    {
        // The mouse passes over others on its way across: it has to press.
        if (Inside || Menu.Pointing || Menu.Cursor == Part) return;
        Part = Menu.Cursor;
        Menu.Renew(Menu.RowName);
    }

    public override bool Take(Key key, JoyButton pad)
    {
        if (Inside || key != Key.Right && pad != JoyButton.DpadRight) return false;
        if (Rows.Count > parts) Menu.Hover(parts);
        return true;
    }

    public override bool Back()
    {
        if (!Inside) return false;
        Menu.Hover(Part);
        return true;
    }

    public override void Behind()
    {
        if (Inside || Menu.Cursor != Part) Paint.Surface(Rows[Part].Area, Painter.Corner, Palette.Fill);
        if (Menu.Row!.Help != "") Paint.Text(Menu.Row.Help, From + 24, Bottom - 8, 21, Palette.Dim);
    }
}
