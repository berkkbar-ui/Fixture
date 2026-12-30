using Godot;
using System.Linq;

// The parts of the settings at the left and the settings of one of them beside it, with a word about the one under the cursor.
internal sealed class SettingsScreen(Menu menu) : ListScreen(menu)
{
    // What the parts are called that are not settings.
    private const string Keys = "Controls", Restore = "Restore defaults", Credits = "Credits and licences", Log = "Show the log file";
    protected override string[] Parts => [.. Menu.Settings.Groups.Select(g => g.Name), Keys, Restore, Credits, Log];

    protected override void Fill()
    {
        if (Part >= Menu.Settings.Groups.Length) return;
        var settings = Menu.Settings.Groups[Part].Settings;
        for (int i = 0; i < settings.Length; i++)
        {
            var setting = settings[i];
            Rows.Add(new(Place(i), setting.Name, Look.Line, null, new(setting.Count, setting.Named, () => setting.Value, to => Change(() => setting.Value = to), setting.Level), Help: setting.Help));
        }
    }

    protected override void Do(int part)
    {
        switch (Parts[part])
        {
            case Keys: Menu.Enter(Menu.Page.Keys); break;
            case Restore: Change(Menu.Settings.Restore); Menu.Say("Every setting is as it was in the beginning"); break;
            case Credits: Menu.Enter(Menu.Page.Credits); break;
            default: OS.ShellOpen(ProjectSettings.GlobalizePath("user://logs")); break;
        }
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
}
