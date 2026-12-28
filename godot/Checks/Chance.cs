using Godot;
using FootballSim;
using System;
using System.Collections.Generic;
using System.Linq;

// Somebody who presses anything, in menus and in play, for 20 000 pictures: whatever the game reports as an error ends the run and fails it. The other checks set up what
// somebody has thought of, this one what nobody has. Another number behind --chance= is another order of buttons: even with a gamepad, odd with the keyboard.
internal sealed class Chance : Checks
{
    private const int Pictures = 20000;
    private static readonly Key[] Keys = [Key.Up, Key.Down, Key.Left, Key.Right, Key.Enter, Key.Enter, Key.Enter, Key.Escape, Key.Tab, Key.R, Key.F, Key.Space];
    private static readonly JoyButton[] Pads =
        [JoyButton.A, JoyButton.B, JoyButton.X, JoyButton.Y, JoyButton.Start, JoyButton.LeftShoulder, JoyButton.RightShoulder, JoyButton.DpadUp, JoyButton.DpadDown, JoyButton.DpadLeft, JoyButton.DpadRight];
    private readonly Random dice;
    private readonly bool pad;
    private readonly Dictionary<string, int> seen = [];
    private int pictures;

    public Chance(Game game, string seed) : base(game)
    {
        int number = int.Parse(seed);
        (dice, pad) = (new Random(number), number % 2 == 0);
        if (pad) Controls.Pretended = [0];
        game.menu.Close = () => { };
    }

    public override void Frame()
    {
        // Without a screen there is no clipboard.
        while (Game.Errors!.Seen.TryPeek(out string? said) && said.Contains("Clipboard is not supported")) Game.Errors.Seen.TryDequeue(out _);
        bool menu = Game.menu.Now != Menu.Page.None;
        string where = menu ? Game.menu.Now.ToString() : Game.match.State.ToString();
        seen[where] = seen.GetValueOrDefault(where) + 1;
        if (++pictures >= Pictures || !Game.Errors.Seen.IsEmpty)
        {
            GD.Print($"{pictures} pictures: {string.Join(", ", seen.OrderByDescending(s => s.Value).Select(s => $"{s.Key} {s.Value}"))}");
            Finish(true);
            return;
        }
        if (dice.Next(menu ? 3 : 700) == 0) Press();
        if (menu) return;
        if (dice.Next(8) == 0) Hold(Game.home, [.. Enum.GetValues<Button>().Where(_ => dice.Next(6) == 0)]);
        // Now and then it is almost the end of the half, so that a run sees whole matches.
        if (dice.Next(4000) == 0 && Game.match.State == Phase.Play) Game.match.Clock = Math.Max(Game.match.Clock, Game.match.Clock + Game.match.Remaining - 100);
    }

    private void Press()
    {
        // That one opens a window of the system.
        if (Game.menu.RowName == "Show the log file")
        {
            Game.menu.Input(Key.Up, JoyButton.Invalid);
            return;
        }
        var at = new Vector2(dice.Next(1600), dice.Next(900));
        InputEvent pressed = dice.Next(4) == 0 ? new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = dice.Next(5) == 0 ? MouseButton.Right : MouseButton.Left, Pressed = true }
            : pad ? new InputEventJoypadButton { ButtonIndex = Pads[dice.Next(Pads.Length)], Pressed = true }
            : new InputEventKey { Keycode = Keys[dice.Next(Keys.Length)], Pressed = true };
        Game.GetViewport().PushInput(pressed);
    }
}
