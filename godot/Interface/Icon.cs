using Godot;
using System;
using System.Linq;

// A sign as lines on a square of 24 units.
internal sealed record Sign(params Vector2[][] Lines);

// The signs that the game uses, by what they mean here. They are those of Lucide (ISC License), whose lines are all two units wide and round at their ends.
internal static class Icon
{
    public static readonly Sign Up = new([new(5, 12), new(12, 5), new(19, 12)], [new(12, 19), new(12, 5)]), Down = new([new(5, 12), new(12, 19), new(19, 12)], [new(12, 5), new(12, 19)]),
        Left = new([new(12, 5), new(5, 12), new(12, 19)], [new(19, 12), new(5, 12)]), Right = new([new(12, 5), new(19, 12), new(12, 19)], [new(5, 12), new(19, 12)]),
        Wait = new(Arc(12, 12, 10, 0, 360), [new(12, 6), new(12, 12), new(16, 14)]),
        Warning = new([.. Arc(12, 4.5f, 2, 210, 330), .. Arc(20, 19, 2, 330, 450), .. Arc(4, 19, 2, 90, 210), Arc(12, 4.5f, 2, 210, 330)[0]], [new(12, 9), new(12, 13)], [new(12, 17), new(12.01f, 17)]),
        Online = new(Arc(12, 12, 10, 0, 360), [new(2, 12), new(22, 12)], [.. Arc(26.5f, 12, 17.6f, 145.4f, 214.6f)], [.. Arc(-2.5f, 12, 17.6f, -34.6f, 34.6f)]),
        Team = new([.. Arc(12, 2, 4, 180, 0), new(20.4f, 3.5f), .. Arc(19.75f, 5.35f, 2, -70, 10), new(21.1f, 9.2f), new(20.15f, 10), new(18, 10), .. Arc(16, 20, 2, 0, 90), .. Arc(8, 20, 2, 90, 180), new(6, 10), new(3.85f, 10), new(2.9f, 9.2f), .. Arc(4.25f, 5.35f, 2, 170, 250), new(8, 2)]),
        Settings = new([new(21, 4), new(14, 4)], [new(10, 4), new(3, 4)], [new(21, 12), new(12, 12)], [new(8, 12), new(3, 12)], [new(21, 20), new(16, 20)], [new(12, 20), new(3, 20)], [new(14, 2), new(14, 6)], [new(8, 10), new(8, 14)], [new(16, 18), new(16, 22)]),
        Again = new([.. Arc(12, 12, 9, 180, -137)], [new(3, 3), new(3, 8), new(8, 8)]);

    // Points of a circle from one angle to another in degrees, clockwise from the right.
    private static Vector2[] Arc(float x, float y, float radius, float from, float to) =>
        [.. Enumerable.Range(0, 33).Select(i => Mathf.DegToRad(Mathf.Lerp(from, to, i / 32f))).Select(a => new Vector2(x + radius * MathF.Cos(a), y + radius * MathF.Sin(a)))];
}
