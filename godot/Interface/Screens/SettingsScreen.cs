using Godot;

// Every setting in one list that moves along with the cursor, under a heading for each part. Only the main button opens a value and confirms it, so scrolling changes nothing. Under the list stands a word about the one under the cursor.
internal sealed class SettingsScreen(Menu menu) : Screen(menu)
{
    private const float Wide = 860, Edge = 800 - Wide / 2, High = 60, Step = 66;
    private readonly System.Collections.Generic.List<(string Name, float Y)> heads = [];
    private float end;

    public override void Build()
    {
        heads.Clear();
        end = Top - 26;
        foreach (var (name, settings) in Menu.Settings.Groups)
        {
            Head(name);
            foreach (var setting in settings) Add(setting.Name, null, new(setting.Count, setting.Named, () => setting.Value, to => Change(() => setting.Value = to), setting.Level), setting.Help);
        }
        Head("The game");
        Add("Controls", () => Menu.Enter(Menu.Page.Keys));
        Add("Restore defaults", () =>
        {
            Change(Menu.Settings.Restore);
            Menu.Say("Every setting is as it was in the beginning");
        });
        Add("Credits and licences", () => Menu.Enter(Menu.Page.Credits));
        Add("Show the log file", () => OS.ShellOpen(ProjectSettings.GlobalizePath("user://logs")));

        void Head(string name)
        {
            heads.Add((name, end + 34));
            end += 50;
        }

        void Add(string name, System.Action? act, Pick? pick = null, string help = "")
        {
            Rows.Add(new(new(Edge, end, Wide, High), name, Look.Line, act, pick, Help: help));
            end += Step;
        }
    }

    public override float Scroll => Mathf.Clamp(Menu.Row!.Area.Position.Y - 420, 0, Mathf.Max(0, end - 800));

    public override void Body()
    {
        foreach (var (name, y) in heads) if (Menu.Seeing(y)) Paint.Text(name, Edge + 24, y, 21, Palette.Dim, 0, Painter.Name);
    }

    public override void Behind() => Paint.Text(Menu.Row!.Help, 40, 874, 21, Palette.Dim, 1520);

    // Save a setting if it moved, and put it to work.
    private void Change(System.Action change)
    {
        var before = Now();
        change();
        if (Now() == before) return;
        Menu.Settings.Save();
        Menu.Applied();

        int Now()
        {
            var hash = new System.HashCode();
            foreach (var (_, group) in Menu.Settings.Groups)
                foreach (var setting in group) hash.Add(setting.Value);
            return hash.ToHashCode();
        }
    }
}
