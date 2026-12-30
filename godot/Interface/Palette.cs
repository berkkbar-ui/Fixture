using Godot;
using System;

// The colours of the menus and of everything that is drawn over a match, and the measures they have to pass. docs/design.md says how they are used. The room is dark and has no colour of
// its own. What is read is White, what stands beside it Dim, and what one can do now is white with type in Night. All other colour belongs to the clubs: their crests, their kits and plain
// blocks and rules of it, never mixed and never as a glow. Cards, warnings and too much strength are the exceptions. Text stands out from what is behind it by at least 4.5 to 1. Good and
// bad differ to every kind of colour vision, and a word, a number or a shape always says the same as the colour.
internal static class Palette
{
    public static readonly Color White = Colors.White, Dim = new(1, 1, 1, .62f), Night = new("0b0b0d"), Ink = new("1d1d1f"),
        // A page from its upper edge down to its lower one, and the strip of a score.
        High = new("202024"), Low = Night, Strip = new("f4f4f6"),
        // A surface on a page, the main button before the cursor stands on it, a row under the mouse, what a bar runs in, and the line between two rows.
        Fill = new(1, 1, 1, .08f), Rest = new(1, 1, 1, .16f), Over = new(1, 1, 1, .2f), Track = new(1, 1, 1, .2f), Hair = new(1, 1, 1, .12f),
        // What a card over the match lets through, and a list that opens over a page.
        Veil = new("0b0b0ddb"), Raised = new("2c2c30"),
        // What needs attention, what is good, the two cards, too much, and grass where a pitch is drawn.
        Alert = new("ff6253"), Plus = new("93efab"), Yellow = new("ffd60a"), Hot = new("ff453a"), Red = new("e0202e"), Turf = new("1d4a32"), Mown = new("215338");
    // How much of the match shows behind a page over it.
    public const float Page = .8f;

    // The rings and arrows of the two sides as they are now, what the first player can choose for his, and what the second one has then: the two can always be told apart.
    public static readonly Color[] Markers = [new("ffd60a"), new("9fdcff")];
    public static readonly string[] Marks = ["Yellow", "White", "Light blue"];
    public static readonly Color[] Choice = [new("ffd60a"), new("ffffff"), new("9fdcff")], Second = [new("9fdcff"), new("ffb000"), new("ffd60a")];

    // Linear light as eyes without the cones for red, for green and for blue see it (Machado, Oliveira and Fernandes 2009). First the usual three.
    private static readonly Basis[] Eyes =
    [
        Basis.Identity,
        new(.152286f, 1.052583f, -.204868f, .114503f, .786281f, .099216f, -.003882f, -.048116f, 1.051998f),
        new(.367322f, .860646f, -.227968f, .280085f, .672501f, .047413f, -.011820f, .042940f, .968881f),
        new(1.255528f, -.076749f, -.178779f, -.078411f, .930809f, .147602f, .004733f, .691367f, .303900f)
    ];

    // White or ink, whichever stands out more from a colour.
    public static Color On(Color ground) => Contrast(Colors.White, ground) > Contrast(Ink, ground) ? Colors.White : Ink;

    // From 1 to 21, as WCAG defines it.
    public static float Contrast(Color a, Color b)
    {
        float one = Light(a), two = Light(b);
        return (Mathf.Max(one, two) + .05f) / (Mathf.Min(one, two) + .05f);

        static float Light(Color c) => Linear(c).Dot(new(.2126f, .7152f, .0722f));
    }

    // How different two colours look to whoever sees the least difference between them. The distance is that of OKLab: black and white are 1 apart.
    public static float Apart(Color a, Color b)
    {
        float least = 1;
        foreach (var eye in Eyes) least = Mathf.Min(least, Lab(eye * Linear(a)).DistanceTo(Lab(eye * Linear(b))));
        return least;
    }

    private static Vector3 Linear(Color c)
    {
        c = c.SrgbToLinear();
        return new(c.R, c.G, c.B);
    }

    private static readonly Basis Cones = new(.4122214708f, .5363325363f, .0514459929f, .2119034982f, .6806995451f, .1073969566f, .0883024619f, .2817188376f, .6299787005f),
        Axes = new(.2104542553f, .7936177850f, -.0040720468f, 1.9779984951f, -2.4285922050f, .4505937099f, .0259040371f, .7827717662f, -.8086757660f);

    private static Vector3 Lab(Vector3 light)
    {
        var c = Cones * light.Clamp(Vector3.Zero, Vector3.One);
        return Axes * new Vector3(MathF.Cbrt(c.X), MathF.Cbrt(c.Y), MathF.Cbrt(c.Z));
    }
}
