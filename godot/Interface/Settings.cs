using Godot;
using FootballSim;
using System;
using System.Linq;
using System.Text.RegularExpressions;

// One thing the player can change. It is a whole number from 0 to below Count, and Text is how the menu shows it.
internal sealed class Setting(string name, string help, string key, int usual, int count, Func<int, string> text)
{
    public string Name => name;
    public string Help => help;
    public int Count => count;
    public string Text => text(Value);
    public string Named(int value) => text(value);
    public int Value = usual;
    // What it is before anybody has changed it. The picture's depends on the machine.
    public int Usual = usual;
    // Whether it has a lowest and a highest value, and no names.
    public bool Level { get; private init; }
    // What one step is in the file.
    private float Unit { get; init; } = 1;

    public bool On { get => Value > 0; set => Value = value ? 1 : 0; }
    public float Share => Value / (count - 1f);

    public static Setting Choice(string name, string help, string key, int usual, string[] choices) => new(name, help, key, usual, choices.Length, i => choices[i]);
    public static Setting Switch(string name, string help, string key, bool usual) => new(name, help, key, usual ? 1 : 0, 2, i => i > 0 ? "On" : "Off");
    public static Setting Steps(string name, string help, string key) => new(name, help, key, 5, 11, i => i.ToString()) { Level = true };
    public static Setting Volume(string name, string help, string key, int usual) => new(name, help, key, usual, 11, i => $"{i * 10} %") { Level = true, Unit = .1f };

    // From the file, which anybody can edit.
    public void Read(ConfigFile file)
    {
        var saved = file.GetValue("game", key, Usual * Unit);
        int value = Unit < 1 ? Math.Clamp(Mathf.RoundToInt(saved.AsSingle() / Unit), 0, count - 1) : saved.AsInt32();
        Value = value >= 0 && value < count ? value : Usual;
    }

    public void Write(ConfigFile file) => file.SetValue("game", key, Unit < 1 ? Value * Unit : Value);
}

// What the player can change, and where it is kept.
internal sealed class Settings
{
    public static readonly string[] Qualities = ["Low", "Medium", "High", "Ultra"];
    public readonly Setting
        Quality = Setting.Choice("Picture quality", "Shadows, light and edges. Choose a lower one if the picture is not smooth.", "quality", 2, Qualities),
        Points = Setting.Choice("Resolution", "How sharp the stadium is drawn. Automatic lowers it while your graphics card cannot keep up, and the quality if that is not enough.", "points", 0, Resolution.Names),
        Full = Setting.Switch("Full screen", "Fill the whole screen, or play in a window. F11 changes it at any time.", "full", true),
        Sync = Setting.Switch("Vertical sync", "Wait for the screen before each picture. Without it buttons react a little sooner, but the picture can tear.", "sync", true),
        Meter = Setting.Switch("Show frame rate", "Pictures per second, in the top right corner during a match.", "meter", false),
        Camera = Setting.Choice("Camera", "Where the match is seen from.", "camera", 0, BroadcastCamera.Names),
        Height = Setting.Steps("Camera height", "Higher shows more of the pitch between the players.", "height"),
        Zoom = Setting.Steps("Camera zoom", "Closer shows more of the players and less of the pitch.", "zoom"),
        Shake = Setting.Switch("Camera shake", "A jolt of the camera at a power shot. Turn it off if it makes you feel unwell.", "shake", true),
        Display = Setting.Choice("Match display", "Balanced shows what helps at the moment. Minimal leaves the score and what stands on the grass.", "display", 1, ["Everything", "Balanced", "Minimal"]),
        Mark = Setting.Choice("Player marker", "The colour of your ring and arrow. A second player gets one that is easy to tell from it.", "mark", 0, Palette.Marks),
        Guide = Setting.Switch("Aiming guide", "Shows where a kick goes while you hold it, and where a set piece is aimed. Without it you go by the strength and your eye.", "guide", false),
        Signs = Setting.Choice("Button symbols", "How the buttons of your gamepad are shown. Automatic goes by the one that is plugged in.", "signs", 0, ["Automatic", "Xbox", "PlayStation"]),
        Rumble = Setting.Switch("Vibration", "The gamepad shakes at shots, tackles, the post and goals.", "rumble", true),
        Crowd = Setting.Volume("Crowd", "How loud the supporters are.", "crowd", 8),
        Effects = Setting.Volume("Effects", "How loud the ball, the players and the menus are.", "effects", 8),
        Whistle = Setting.Volume("Whistle", "How loud the referee's whistle is.", "whistle", 7),
        Decided = Setting.Choice("If the scores are level", "What happens after ninety minutes without a winner. Online there is always one.", "decided", 0, ["A draw", "Extra time and penalties"]),
        Movement = Setting.Choice("Help reaching the ball", "On, your player meets passes and loose balls. Sprint away to leave a pass. Off, you steer the whole run.", "movement", 0, ["On", "Off"]),
        Assist = Setting.Choice("Help with passes and shots", "On, the ball goes to the team-mate who is lit up, and shots stay near the goal. Off, it goes exactly where you aim.", "help", 0, ["On", "Off"]);
    // As the page of settings groups them.
    public readonly (string Name, Setting[] Settings)[] Groups;
    private readonly Setting[] all;
    private readonly Controls home, away;
    public static readonly string[] ButtonNames = ["Pass / contain", "Shoot / standing tackle", "Lob, cross / slide tackle", "Through / keeper", "Run / switch",
        "Finesse / press", "Sprint", "Shield / jockey", "Move up", "Move left", "Move down", "Move right", "Skill up", "Skill left", "Skill down", "Skill right",
        "Orders / up", "Calmer / left", "Substitute / down", "Bolder / right"];
    public string Path = "user://match.cfg";
    private readonly ConfigFile file = new();
    // Whether this is a test, which always begins with the same match and picture, in a window of its own.
    public static readonly bool Tested = OS.GetCmdlineUserArgs().Length > 0;

    public Settings(Controls home, Controls away)
    {
        (this.home, this.away) = (home, away);
        Quality.Usual = Suited();
        Groups = [("Picture", [Quality, Points, Full, Sync, Meter]), ("Sound", [Crowd, Effects, Whistle]), ("Camera and gamepad", [Camera, Height, Zoom, Shake, Rumble, Signs]), ("Match", [Display, Mark, Guide, Assist, Movement, Decided])];
        all = [.. Groups.SelectMany(g => g.Settings)];
    }

    public Controls Side(int side) => side == 0 ? home : away;

    // The picture quality to begin with: high on a graphics card, medium on what comes with the processor, low without either and with the simple renderer.
    private static int Suited() => Tested ? 2 : Shaders.Simple ? 0 : RenderingServer.GetVideoAdapterType() switch
    {
        RenderingDevice.DeviceType.DiscreteGpu => 2,
        RenderingDevice.DeviceType.IntegratedGpu => 1,
        _ => 0
    };

    public void Load()
    {
        // At the first start there is none, unless the game was here before it was called Fixture: then they lie in the folder of its old name.
        var read = Open(Path);
        if (read == Error.FileNotFound && !Tested) read = Open(OS.GetUserDataDir().GetBaseDir().PathJoin("Football Kick Off").PathJoin(Path.GetFile()));
        if (read is not (Error.Ok or Error.FileNotFound)) GD.PushWarning($"The settings in {Path} could not be read and begin anew: {read}");
        Carry(file);
        foreach (var setting in all) setting.Read(file);
        for (int side = 0; side < 2; side++)
            for (int i = 0; i < ButtonNames.Length; i++)
                if (file.GetValue(Section(side), ((Button)i).ToString(), 0).AsInt64() is > 0 and <= (long)KeyModifierMask.CodeMask and var key) Side(side).Bindings[i] = (Key)key;
        if (!file.GetValue("game", Placed, false).AsBool() && Prompts.Layouts) Place(DisplayServer.KeyboardGetKeycodeFromPhysical);
    }

    // Whether the keys in the file are places on the keyboard. Up to 0.6.1 they were what the layout made of them.
    private const string Placed = "places";
    private static readonly Key[] Movable = [.. Enumerable.Range((int)Key.Space + 1, (int)(Key.Asciitilde - Key.Space)).Select(k => (Key)k)];

    // Moves keys of the player's own choice from an older version to where they lie. says: what the layout has in a place. The usual ones stay where they are meant to be.
    // If two buttons end up on one key, all of them begin anew.
    internal void Place(Func<Key, Key> says)
    {
        Controls[] sides = [home, away], usual = [new(false), new(true)];
        for (int side = 0; side < 2; side++)
            for (int i = 0; i < ButtonNames.Length; i++)
            {
                var key = sides[side].Bindings[i];
                if (key == usual[side].Bindings[i] || says(key) == key) continue;
                if (Array.Find(Movable, k => says(k) == key) is not Key.None and var lies) sides[side].Bindings[i] = lies;
            }
        if (home.Bindings.Concat(away.Bindings).Distinct().Count() == 2 * ButtonNames.Length) return;
        for (int side = 0; side < 2; side++) usual[side].Bindings.CopyTo(sides[side].Bindings, 0);
    }

    // Godot builds whatever a settings file describes, also objects with programs in them, which then run. Somebody who is given the settings of another one must not get that. So only
    // the lines that this game writes are read: the name of a group, and a name with numbers, a yes or a no.
    private static readonly Regex Ours = new(@"\A(\[[A-Za-z0-9 ]{1,40}\]|[A-Za-z0-9_]{1,40}=(true|false|-?[0-9.]{1,24}|Packed(Byte|Int32)Array\([0-9, ]{0,200}\)))?\z", RegexOptions.CultureInvariant);
    private const ulong Largest = 1 << 16;

    private Error Open(string path)
    {
        file.Clear();
        if (!FileAccess.FileExists(path)) return Error.FileNotFound;
        using var opened = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        if (opened == null) return FileAccess.GetOpenError();
        if (opened.GetLength() > Largest) return Error.FileCorrupt;
        string[] lines = opened.GetBuffer((long)opened.GetLength()).GetStringFromUtf8().Split('\n', StringSplitOptions.TrimEntries), known = [.. lines.Where(l => Ours.IsMatch(l))];
        if (known.Length < lines.Length) GD.PushWarning($"{lines.Length - known.Length} lines in {path} are not from this game and are left out.");
        return file.Parse(string.Join('\n', known));
    }

    // Up to 0.5.0 the help had three steps under another key: assisted, semi and manual. Only manual was without any help.
    private static void Carry(ConfigFile file)
    {
        if (file.HasSectionKey("game", "assist") && !file.HasSectionKey("game", "help")) file.SetValue("game", "help", file.GetValue("game", "assist").AsInt32() == 2 ? 1 : 0);
        if (file.HasSectionKey("game", "assist")) file.EraseSectionKey("game", "assist");
    }

    public void Save()
    {
        foreach (var setting in all) setting.Write(file);
        file.SetValue("game", Placed, true);
        for (int side = 0; side < 2; side++)
            for (int i = 0; i < ButtonNames.Length; i++)
                file.SetValue(Section(side), ((Button)i).ToString(), (long)Side(side).Bindings[i]);
        Keep();
    }

    private void Keep()
    {
        var written = file.Save(Path);
        if (written != Error.Ok) GD.PushError($"The settings could not be saved in {Path}: {written}");
    }

    // Everything but the keys as it was in the beginning.
    public void Restore()
    {
        foreach (var setting in all) setting.Value = setting.Usual;
    }

    private static string Section(int side) => side == 0 ? "home buttons" : "away buttons";

    // Binds a key unless either side already uses it. Returns who does, or null when the key was free or already here.
    public string? Bind(int side, int button, Key key)
    {
        for (int s = 0; s < 2; s++)
        {
            int used = Array.IndexOf(Side(s).Bindings, key);
            if (used >= 0 && (s != side || used != button)) return $"player {s + 1}, {ButtonNames[used].ToLowerInvariant()}";
        }
        Side(side).Bindings[button] = key;
        return null;
    }

    // The match that was chosen last, and every club as it was last sent out. A line-up is kept as shirt numbers and roles, so that it takes on the
    // stats of a newer version.
    public void Recall(Fixture fixture)
    {
        fixture.TwoPlayers = file.GetValue("match", "two", false).AsBool();
        fixture.Half = Whole("match", "half", fixture.Half, Fixture.HalfMinutes.Length);
        fixture.Level = Whole("match", "level", fixture.Level, Fixture.Levels.Length);
        fixture.Hour = Whole("match", "hour", fixture.Hour, Stadium.HourNames.Length);
        for (int club = 0; club < Club.All.Length; club++)
        {
            string section = Club.All[club].File;
            if (!file.HasSection(section)) continue;
            var team = Lineup.Of(club);
            var squad = Squads.Clubs[club].Players;
            team = Lineup.Of(club, (Shape)Whole(section, "shape", (int)team.Shape, Fixture.Shapes.Length)).With(Eleven.Plans[Whole(section, "plan", Array.IndexOf(Eleven.Plans, team.Plan), Eleven.Plans.Length)]);
            var numbers = file.GetValue(section, "players", Array.Empty<int>()).AsInt32Array();
            var roles = file.GetValue(section, "roles", Array.Empty<int>()).AsInt32Array();
            // Eleven different men of this club with a goalkeeper in goal, or else its usual ones.
            if (numbers.Distinct().Count() == 11 && numbers.All(n => n >= 1 && n <= squad.Length) && Enumerable.Range(0, 11).All(i => squad[numbers[i] - 1].Keeper == (i == 0)))
                for (int place = 0; place < 11; place++) team = team.With(place, squad[numbers[place] - 1]);
            for (int place = 0; place < Math.Min(roles.Length, 11); place++)
                if (Roles.Of(Positions.Line(team.Position(place))).Contains((Role)roles[place])) team = team.With(place, (Role)roles[place]);
            fixture.Keep(team);
        }
        for (int t = 0; t < 2; t++) fixture.Send(t, fixture.Known(Whole("match", t == 0 ? "home" : "away", t, Club.All.Length)));
        if (fixture.Teams[0].Club == fixture.Teams[1].Club) fixture.Send(1, fixture.Known(Club.Unlike(fixture.Teams[0].Club)));
    }

    // A whole number from the file, or the usual one.
    private int Whole(string section, string name, int usual, int count)
    {
        int value = file.GetValue(section, name, usual).AsInt32();
        return value >= 0 && value < count ? value : usual;
    }

    public void Remember(Fixture fixture)
    {
        file.SetValue("match", "two", fixture.TwoPlayers);
        file.SetValue("match", "half", fixture.Half);
        file.SetValue("match", "level", fixture.Level);
        file.SetValue("match", "hour", fixture.Hour);
        for (int t = 0; t < 2; t++)
        {
            // As it was last sent out: the side that waits for a local match may still have the same club as it was before.
            var team = fixture.Known(fixture.Teams[t].Club);
            string section = Club.All[team.Club].File;
            file.SetValue("match", t == 0 ? "home" : "away", team.Club);
            // What nobody has changed is not written down, so that a newer version can send out another eleven.
            if (team.Equals(Lineup.Of(team.Club)))
            {
                if (file.HasSection(section)) file.EraseSection(section);
                continue;
            }
            file.SetValue(section, "shape", (int)team.Shape);
            file.SetValue(section, "plan", Array.IndexOf(Eleven.Plans, team.Plan));
            file.SetValue(section, "players", team.Players.ToArray().Select(p => p.Number).ToArray());
            file.SetValue(section, "roles", team.Roles.ToArray().Select(r => (int)r).ToArray());
        }
        Keep();
    }

    private bool opened;
    private void Open()
    {
        RenderingServer.FramePostDraw -= Open;
        opened = true;
        Fill();
    }

    private void Fill()
    {
        if (Full.On != (DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen)) DisplayServer.WindowSetMode(Full.On ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
    }

    public void Apply(Viewport view, Resolution points, Stadium stadium, Touchline line, Director director, Hud hud, StadiumAudio audio)
    {
        if (!Tested)
        {
            if (opened) Fill();
            // While the game loads nothing is drawn, and the picture of the start would stand small in the middle of a black screen. So the window grows with the first page.
            else RenderingServer.FramePostDraw += Open;
        }
        int quality = Quality.Value;
        view.Msaa3D = quality switch { 0 => Shaders.Simple ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Disabled, 3 => Viewport.Msaa.Msaa4X, _ => Viewport.Msaa.Msaa2X };
        if (!Shaders.Simple) view.ScreenSpaceAA = quality == 0 ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Smaa;
        points.Set(Points.Value, quality == 0 ? .77f : 1, quality);
        // Boards, faces and the crowd keep their detail further away.
        view.TextureMipmapBias = quality == 0 ? 0 : -.35f;
        // Coarser bodies may be off by this many pixels before a finer one is drawn.
        view.MeshLodThreshold = quality == 0 ? 2 : 1;
        RenderingServer.DirectionalShadowAtlasSetSize(quality < 2 ? 2048 : 4096, true);
        // Light that shines through skin. It takes three more passes over the picture, for something that only shows from close by.
        if (!Shaders.Simple) RenderingServer.SubSurfaceScatteringSetQuality(quality < 2 ? RenderingServer.SubSurfaceScatteringQuality.Disabled : RenderingServer.SubSurfaceScatteringQuality.Low);
        DisplayServer.WindowSetVsyncMode(Sync.On ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        Prompts.Choose(Signs.Value);
        hud.Meter = Meter.On;
        hud.Display = (Hud.Shows)Display.Value;
        stadium.Detail = quality;
        line.Full = quality > 0;
        director.Focus = quality > 0;
        director.Shakes = Shake.On;
        audio.Rumble.On = Rumble.On;
        (director.Broadcast.View, director.Broadcast.Height, director.Broadcast.Zoom) = (Camera.Value, Height.Value, Zoom.Value);
        home.Movement = away.Movement = (FootballSim.Assist)Movement.Value;
        home.Assist = away.Assist = (FootballSim.Assist)Assist.Value;
        (audio.Crowd, audio.Effects, audio.Referee) = (Crowd.Share, Effects.Share, Whistle.Share);
    }
}
