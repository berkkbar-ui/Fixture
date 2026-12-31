using Godot;
using FootballSim;
using System;
using System.Collections.Generic;
using System.Linq;

// --mash=SEED: somebody who presses anything, anywhere, at any time: keys, a gamepad that comes and goes, the mouse, in every menu, scene and stage of a match, while the window loses its place in
// front. The other checks know what they want. This one finds what nobody thought of: every error of the game or the engine fails it. --pictures=N says how long.
internal sealed class Mash : Checks
{
    private static readonly Key[] Moves = [Key.Up, Key.Down, Key.Left, Key.Right, Key.Enter, Key.Enter, Key.Enter, Key.Escape, Key.Tab, Key.Space, Key.R, Key.F, Key.V, Key.Backspace, Key.B, Key.Key7, Key.KpEnter, Key.F11];
    private static readonly JoyButton[] Buttons = [JoyButton.A, JoyButton.A, JoyButton.A, JoyButton.B, JoyButton.X, JoyButton.Y, JoyButton.Start, JoyButton.LeftShoulder, JoyButton.RightShoulder, JoyButton.DpadUp, JoyButton.DpadDown, JoyButton.DpadLeft, JoyButton.DpadRight];
    private readonly Random dice;
    private readonly int length;
    private readonly HashSet<Key> down = [];
    private readonly HashSet<JoyButton> held = [];
    private readonly SortedDictionary<string, int> seen = [];
    private readonly Queue<string> latest = new();
    private int picture, matches;
    private bool over;

    public Mash(Game game, string seed) : base(game)
    {
        dice = new Random(int.TryParse(seed, out int n) ? n : 1);
        length = int.TryParse(Game.Option("--pictures"), out int asked) ? asked : 6000;
        game.audio.Stop();
        // Nobody leaves, and nothing outside of the game is opened.
        game.menu.Close = () => { };
        var match = game.fixture;
        (match.TwoPlayers, match.Half, match.Level, match.Hour) = (dice.Next(3) == 0, 0, dice.Next(Fixture.Levels.Length), dice.Next(3));
        game.settings.Decided.On = dice.Next(3) > 0;
        int club = dice.Next(Club.All.Length);
        match.Send(0, Lineup.Of(club));
        match.Send(1, Lineup.Of((club + 1 + dice.Next(Club.All.Length - 1)) % Club.All.Length));
        game.Apply();
        // Every third time he begins on the practice pitch.
        if (dice.Next(3) == 0) game.Train((uint)dice.Next()); else game.Prepare((uint)dice.Next());
    }

    public override void Frame()
    {
        if (over) return;
        // A machine without a screen has no clipboard either.
        while (Game.Errors!.Seen.TryPeek(out string? error) && error.StartsWith("Clipboard is not supported")) Game.Errors.Seen.TryDequeue(out _);
        string where = Game.stage == Game.Stage.Live ? $"{(Game.match.Practice ? "Practice, " : "")}{Game.match.State}{(Game.director.Replaying ? ", replay" : "")}" : $"{Game.stage}, {Game.menu.Now}";
        seen[where] = seen.GetValueOrDefault(where) + 1;
        if (!Game.Errors.Seen.IsEmpty || ++picture > length)
        {
            over = true;
            GD.Print($"{(Game.Errors.Seen.IsEmpty ? "PASS" : "FAIL")} {picture} pictures, {matches} matches to the end, tick {Game.match.Tick} of the last. Seen: {string.Join("; ", seen.Select(s => $"{s.Key} {s.Value}"))}");
            if (!Game.Errors.Seen.IsEmpty) GD.Print($"What came before in {where}: {string.Join(" ", latest)}");
            Finish(true);
            return;
        }
        // Now and then a match goes on by itself for a while, or nobody would ever see its end.
        if (Game.stage == Game.Stage.Live && dice.Next(250) == 0)
            for (int i = dice.Next(12000); i > 0 && Game.match.State != Phase.Finished; i--) Game.Step(dice.Next(2) == 0 ? default(Command) : null, null);
        if (Game.stage == Game.Stage.Result && where != before) matches++;
        before = where;
        for (int n = dice.Next(4); n > 0; n--) Act();
    }
    private string before = "";

    private void Act()
    {
        bool menu = Game.menu.Now != Menu.Page.None;
        switch (dice.Next(menu ? 40 : 60))
        {
            case 0: Say("mouse"); Mouse(false); break;
            case 1 or 2 when menu: Say("click"); Mouse(true); break;
            case 3: Say("wheel"); Send(new InputEventMouseButton { ButtonIndex = dice.Next(2) == 0 ? MouseButton.WheelUp : MouseButton.WheelDown, Pressed = true, Position = At() }); break;
            case 4 when dice.Next(4) == 0: Say("focus"); Game._Notification((int)(dice.Next(2) == 0 ? Node.NotificationApplicationFocusOut : Node.NotificationApplicationFocusIn)); break;
            case 5 when dice.Next(6) == 0: Say("plug"); Controls.Pretended = dice.Next(3) switch { 0 => null, 1 => [0], _ => [0, 1] }; Game.Plugged(0, dice.Next(2) == 0); break;
            case < 14:
                var button = Buttons[dice.Next(Buttons.Length)];
                Say($"{button}");
                if (Game.menu.RowName == "Show the log file") break;
                Send(new InputEventJoypadButton { ButtonIndex = button, Pressed = held.Add(button) || !held.Remove(button), Device = dice.Next(2) });
                break;
            case < 18: Say("stick"); Send(new InputEventJoypadMotion { Axis = (JoyAxis)dice.Next(6), AxisValue = dice.Next(3) - 1 + (dice.NextSingle() - .5f) * .4f, Device = dice.Next(2) }); break;
            case < 34 when menu: Hit(Moves[dice.Next(Moves.Length)]); break;
            default:
                // Escape and Start are rare, or he would sit in the menu all the time.
                var side = dice.Next(3) == 0 ? Game.away : Game.home;
                Hit(dice.Next(150) == 0 ? Key.Escape : dice.Next(60) == 0 ? Moves[dice.Next(Moves.Length)] : side.Bindings[dice.Next(side.Bindings.Length)]);
                break;
        }
        Input.FlushBufferedEvents();
    }

    private void Hit(Key key)
    {
        if (key == Key.Enter && Game.menu.RowName == "Show the log file") return;
        bool on = down.Add(key) || !down.Remove(key);
        Say($"{(on ? "" : "-")}{key}");
        Send(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = on, ShiftPressed = down.Contains(Key.Shift) });
    }

    private Vector2 At() => new(dice.Next(1600), dice.Next(900));

    private void Mouse(bool click)
    {
        var at = At();
        Send(new InputEventMouseMotion { Position = at });
        if (!click || Game.menu.RowName == "Show the log file") return;
        Send(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = at });
        Send(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = at });
    }

    private static void Send(InputEvent e) => Input.ParseInputEvent(e);

    private void Say(string what)
    {
        latest.Enqueue(what);
        if (latest.Count > 40) latest.Dequeue();
    }
}
