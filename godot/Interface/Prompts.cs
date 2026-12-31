using System.Linq;
using Godot;
using System.Collections.Generic;
using System.Text.RegularExpressions;

// What to call a button on whatever the player holds. The game names buttons as a gamepad has them: "A", "LB+B", "LT / RT", "X, X" for twice, "L" and "R" for the sticks and
// "D up" for a way of the D-pad.
internal static partial class Prompts
{
    // Whether the menus were last moved with a gamepad, and whether its buttons have the signs of a PlayStation.
    public static bool Pad = Input.GetConnectedJoypads().Count > 0;
    public static bool Signs { get; private set; }
    private static readonly Dictionary<string, string[]> known = [];
    private static readonly Dictionary<Key, string> names = [];
    private static readonly Dictionary<(string Button, int Bind), string> spoken = [];

    [GeneratedRegex("[LRD] (up|left|down|right)|LB|RB|LT|RT|[ABXYLR]")]
    private static partial Regex Buttons();

    // wanted: 0 by what is plugged in, 1 the letters, 2 the signs.
    public static void Choose(int wanted) => Signs = wanted == 2 || wanted == 0 && Input.GetConnectedJoypads() is { Count: > 0 } pads && Playstation(Input.GetJoyName(pads[0]));

    private static bool Playstation(string name) => name.Contains("PS") || name.Contains("Sony") || name.Contains("Dual") || name.Contains("PlayStation") || name == "Wireless Controller";

    // The same button on the keyboard of whoever plays this side, unless a gamepad is in his hands.
    public static string Of(string button, Controls who) => who.Gamepad ? button : OnKeys(button, who);

    public static string OnKeys(string button, Controls who)
    {
        int bind = 0;
        for (int i = 0; i < who.Bindings.Length; i++) bind = bind * 31 + (int)who.Bindings[i];
        if (spoken.TryGetValue((button, bind), out var said)) return said;
        return spoken[(button, bind)] = Buttons().Replace(button, m => Keys(m.Value, who));
    }

    // A button of the menus.
    public static string Menu(string button) => Pad ? button : Typed + button switch { "A" => "Enter", "B" => "Esc", "X" => "R", "Y" => "F", _ => button };

    // Stands before the name of a key on a keyboard, which has letters that a gamepad has as well.
    public const char Typed = '\u2060';

    // The faces of a gamepad are round, and so are its buttons here.
    public static bool Round(string part) => part is "A" or "B" or "X" or "Y";

    // And they have the colours that players know them by.
    public static Color Face(string part) => Signs ? part switch { "A" => new("8fb7ff"), "B" => new("ff8580"), "X" => new("f3a3d3"), _ => new("6fe3b4") }
        : part switch { "A" => new("7ed957"), "B" => new("ff7a70"), "X" => new("6fc0ff"), _ => new("ffd84d") };

    // What is written on the others.
    public static string Word(string part) => !Signs ? part : part switch { "LB" => "L1", "RB" => "R1", "LT" => "L2", "RT" => "R2", _ => part };

    // What is written on the key in this place of the player's keyboard. Letters and signs are where its layout has them, and all others have the same name everywhere.
    public static string Name(Key key)
    {
        if (names.TryGetValue(key, out var said)) return said;
        bool moves = key is > Key.Space and < Key.Special and not (>= Key.Key0 and <= Key.Key9);
        return names[key] = OS.GetKeycodeString(moves && Layouts ? DisplayServer.KeyboardGetLabelFromPhysical(key) : key).Replace("Kp ", "Num ");
    }

    // Without a window there is no keyboard to ask.
    internal static readonly bool Layouts = DisplayServer.GetName() != "headless";

    // The player may have changed the layout while he was in another window.
    public static void Forget()
    {
        names.Clear();
        spoken.Clear();
    }

    // The caps of a combination, and the signs between them.
    public static string[] Parts(string button)
    {
        if (!known.TryGetValue(button, out var parts)) known[button] = parts = Regex.Split(button, @"\s*([+/,])\s*");
        return parts;
    }

    private static string Keys(string button, Controls who)
    {
        return button switch
        {
            "A" => One(Button.Pass),
            "B" => One(Button.Shoot),
            "X" => One(Button.Cross),
            "Y" => One(Button.Through),
            "LB" => One(Button.Switch),
            "RB" => One(Button.Press),
            "LT" => One(Button.Shield),
            "RT" => One(Button.Sprint),
            "L" => Four(Button.Up),
            "R" => Four(Button.LookUp),
            _ => One((button[0] switch { 'L' => Button.Up, 'R' => Button.LookUp, _ => Button.TacticUp }) + (button[2..] switch { "up" => 0, "left" => 1, "down" => 2, _ => 3 }))
        };

        string One(Button b) => Typed + Name(who.Bindings[(int)b]);
        // Four letters make one word. The arrows and other long names are known by their first.
        string Four(Button first)
        {
            string one = Name(who.Bindings[(int)first]), all = one + string.Concat(Enumerable.Range(1, 3).Select(i => Name(who.Bindings[(int)first + i])));
            return Typed + (all.Length == 4 ? all : one == "Up" ? "Arrows" : $"{one}...");
        }
    }
}
