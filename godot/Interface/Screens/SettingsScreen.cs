using Godot;

// The parts of the settings in a list, and each opens the list of its own settings, with a word about the one under the cursor.
internal sealed class SettingsScreen(Menu menu) : ListScreen(menu)
{
    private static readonly Sign[] signs = [Icon.Picture, Icon.Sound, Icon.Camera, Icon.Ball];
    private static readonly string[] words = ["How much is drawn, and how sharp.", "How loud everything is.", "Where the match is seen from, and what the gamepad does.", "What is shown during a match, and how much help you get."];

    public override void Build()
    {
        var groups = Menu.Settings.Groups;
        if (Part >= 0)
        {
            var settings = groups[Part].Settings;
            for (int i = 0; i < settings.Length; i++)
            {
                var setting = settings[i];
                Rows.Add(new(Place(i), setting.Name, Look.Line, null, new(setting.Count, setting.Named, () => setting.Value, to => Change(() => setting.Value = to), setting.Level), Help: setting.Help));
            }
            return;
        }
        int at = 0;
        for (int g = 0; g < groups.Length; g++)
        {
            int to = g;
            Add(groups[g].Name, words[g], () => Enter(to));
        }
        Add("Controls", "What every button does, and which keys do it.", () => Menu.Enter(Menu.Page.Keys));
        Add("Restore defaults", "Every setting as it was in the beginning. Your keys stay as they are.", () => Change(Menu.Settings.Restore));
        Add("Credits and licences", "Whose work is in the game.", () => Menu.Enter(Menu.Page.Credits));
        Add("Show the log file", "What the game writes down as it runs. It helps if something went wrong.", () => OS.ShellOpen(ProjectSettings.GlobalizePath("user://logs")));

        void Add(string name, string help, System.Action act) => Rows.Add(new(Place(at++), name, Look.Line, act, Help: help));
    }

    public override bool Back()
    {
        if (Part < 0) return false;
        string from = Menu.Settings.Groups[Part].Name;
        Part = -1;
        Menu.Renew(from);
        return true;
    }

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

    public override void Behind(float depth)
    {
        if (Menu.Row is not Row row) return;
        int sign = Part >= 0 ? Part : Menu.Cursor;
        Portrait(sign < signs.Length ? signs[sign] : row.Name switch { "Controls" => Icon.Pad, "Restore defaults" => Icon.Again, _ => Icon.Page }, Part >= 0 ? Menu.Settings.Groups[Part].Name : row.Name, row.Help);
    }
}
