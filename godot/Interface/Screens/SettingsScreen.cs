using Godot;

// Every setting in its group, with a word about the one under the cursor.
internal sealed class SettingsScreen(Menu menu) : Screen(menu)
{
    private const float Wide = (Right - Left - Gap) / 2, High = 49, Head = 36;

    public override void Build()
    {
        var settings = Menu.Settings;
        for (int g = 0; g < settings.Groups.Length; g++)
        {
            float x = Column(g), y = Line(g) + Head;
            foreach (var setting in settings.Groups[g].Settings)
            {
                Choice(x, y, Wide, High, setting.Name, new(setting.Count, setting.Named, () => setting.Value, i => Change(() => setting.Value = i), setting.Level), Look.Line, setting.Help);
                y += High;
            }
            if (g < settings.Groups.Length - 1) continue;
            Add("Controls", "Which key does what, and which button on a gamepad.", () => Menu.Enter(Menu.Page.Keys));
            Add("Restore defaults", "Everything on this page as it was in the beginning. Your keys stay as they are.", () => Change(settings.Restore));
            Add("Credits and licences", "Whose work is in the game.", () => Menu.Enter(Menu.Page.Credits));
            Add("Show the log file", "What the game writes down as it runs. It helps if something went wrong.", () => OS.ShellOpen(ProjectSettings.GlobalizePath("user://logs")));

            void Add(string name, string help, System.Action act)
            {
                Rows.Add(new(new(x, y, Wide, High), name, Look.Button, act, Help: help));
                y += High;
            }
        }
    }

    private static float Column(int group) => group % 2 == 0 ? Left : Right - Wide;
    // The two in a column follow each other at the same distance, however long the upper one is.
    private float Line(int group) => group < 2 ? Top : Top + Head + Menu.Settings.Groups[group - 2].Settings.Length * High + 26;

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

    public override void Behind()
    {
        for (int g = 0; g < Menu.Settings.Groups.Length; g++) Heading(Menu.Settings.Groups[g].Name, Column(g), Line(g));
        if (Menu.Row is { Help: not "" } row) Paint.Text(row.Help, Left + 4, Bottom - 16, 19, Palette.Soft);
    }
}
