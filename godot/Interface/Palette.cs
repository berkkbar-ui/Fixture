using Godot;
using System;

// The colours of the menus and of everything that is drawn over a match, and the measures they have to pass. The stadium gives the colour. It is darkened
// where white type stands on it, and figures and choices lie on light frosted glass, in ink for what is read and quiet for what stands beside it. The only
// tint is grass, which is the ground of the mark and of what is chosen. Other colours belong to the clubs, to cards and to figures that are good or bad. Text stands out from what is behind it by at least 4.5 to 1. Good and bad differ to every kind of colour vision,
// and a word, a number or a shape always says the same as the colour.
internal static class Palette
{
    public static readonly Color Paper = new("f5f5f7"), Ink = new("1d1d1f"), Quiet = new("55555a"), White = Colors.White, Soft = new("ffffffdb"), Grass = new("18763a"),
        // A sign over a match, a surface, what stands out from it, what a bar runs in, the line between two rows, and the ground of rows on a card.
        Panel = new("fffffff2"), Tile = new("ffffff"), Lifted = new("ececf0"), Rail = new("dcdce1"), Hair = new("0000001f"), Inlay = new("1d1d1f0f"),
        // What is good and what needs attention, the two cards, and mown grass where a pitch is drawn.
        Good = Grass, Amber = new("b93815"), Yellow = new("f5cb2e"), Hot = new("ff6a3d"), Red = new("d3222f"), Turf = new("2f7d46"), Mown = new("35884d");
    // How dark the glass over a whole page is, and how white a card of it: type stands out from the one even over white and from the other over black.
    public const float Page = .6f, Pane = .86f;
    // The rings and arrows of the first and the second player.
    public static readonly Color[] Markers = [new("ffe45c"), new("9fdcff")];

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
