using Godot;
using System;

// The colours of the menus and of everything that is drawn over a match, and the measures they have to pass. docs/design.md says how they are used. Every page and every sign over a
// match is night, lit by the colours of the two clubs. What is read is White, and what stands beside it Dim. Lime is for one thing on a page: what most people came for, or what is
// live. White under the cursor, with type in Night. Other colours belong to the clubs, to cards and to figures that are good or bad. Text stands out from what is behind it by at least
// 4.5 to 1. Good and bad differ to every kind of colour vision, and a word, a number or a shape always says the same as the colour.
internal static class Palette
{
    public static readonly Color White = Colors.White, Dim = new(1, 1, 1, .66f), Night = new("111214"), Ink = new("1d1d1f"),
        // The main button, and the same while it is pressed. A card under the cursor while it is pressed.
        Lime = new("c8f233"), Pressed = new("a9cf22"), Press = new("cfd0d4"),
        // A surface on a page, one under the mouse, what a bar runs in, and the line between two rows.
        Fill = new(1, 1, 1, .08f), Over = new(1, 1, 1, .2f), Track = new(1, 1, 1, .2f), Hair = new(1, 1, 1, .1f),
        // What a card over the match lets through, a surface with the stadium behind it, and a list that opens over a page.
        Veil = new("111214d6"), Shade = new("111214f0"), Raised = new("2a2b2f"),
        // What needs attention, what is good, the two cards, too much, and mown grass where a pitch is drawn.
        Alert = new("ff7a55"), Plus = new("a6ecb0"), Yellow = new("f5cb2e"), Amber = new("b93815"), Hot = new("ff6a3d"), Red = new("d3222f"), Turf = new("1f5a39"), Mown = new("24653f");
    // The colour of a team as light on the night: as bright as white type and what is Dim beside it can bear.
    public static Color Glow(Color shirt, float most = .05f)
    {
        var c = shirt.SrgbToLinear();
        float light = c.R * .2126f + c.G * .7152f + c.B * .0722f, much = Mathf.Min(1, most / Mathf.Max(light, 1e-3f));
        return new Color(c.R * much, c.G * much, c.B * much).LinearToSrgb();
    }
    // How much of the match shows behind a page over it.
    public const float Page = .78f;
    // The rings and arrows of the two sides as they are now, what the first player can choose for his, and what the second one has then: the two can always be told apart.
    public static readonly Color[] Markers = [new("ffe45c"), new("9fdcff")];
    public static readonly string[] Marks = ["Yellow", "White", "Light blue"];
    public static readonly Color[] Choice = [new("ffe45c"), new("ffffff"), new("9fdcff")], Second = [new("9fdcff"), new("ffb000"), new("ffe45c")];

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
