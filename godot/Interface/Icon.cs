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
        Picture = new([new(5, 4), new(19, 4), .. Arc(19, 6, 2, -90, 0), new(21, 15), .. Arc(19, 15, 2, 0, 90), new(5, 17), .. Arc(5, 15, 2, 90, 180), new(3, 6), .. Arc(5, 6, 2, 180, 270)], [new(8, 21), new(16, 21)], [new(12, 17), new(12, 21)]),
        Sound = new([new(11, 5), new(6, 9), new(3, 9), new(3, 15), new(6, 15), new(11, 19), new(11, 5)], [.. Arc(12, 12, 5, -45, 45)], [.. Arc(12, 12, 9, -45, 45)]),
        Camera = new([new(4, 6), new(14, 6), .. Arc(14, 8, 2, -90, 0), new(16, 16), .. Arc(14, 16, 2, 0, 90), new(4, 18), .. Arc(4, 16, 2, 90, 180), new(2, 8), .. Arc(4, 8, 2, 180, 270)], [new(16, 13), new(22, 17), new(22, 7), new(16, 11)]),
        Ball = new(Arc(12, 12, 10, 0, 360), [new(12, 7.5f), new(16.3f, 10.6f), new(14.6f, 15.6f), new(9.4f, 15.6f), new(7.7f, 10.6f), new(12, 7.5f)], [new(12, 7.5f), new(12, 2)], [new(16.3f, 10.6f), new(21.5f, 8.9f)], [new(14.6f, 15.6f), new(17.9f, 20.1f)], [new(9.4f, 15.6f), new(6.1f, 20.1f)], [new(7.7f, 10.6f), new(2.5f, 8.9f)]),
        Pad = new([new(8, 6), new(16, 6), .. Arc(16, 12, 6, -90, 90), new(8, 18), .. Arc(8, 12, 6, 90, 270)], [new(6, 12), new(10, 12)], [new(8, 10), new(8, 14)], [new(15, 13), new(15.01f, 13)], [new(18, 11), new(18.01f, 11)]),
        Page = new([new(6, 2), new(14, 2), new(20, 8), new(20, 20), .. Arc(18, 20, 2, 0, 90), new(6, 22), .. Arc(6, 20, 2, 90, 180), new(4, 4), .. Arc(6, 4, 2, 180, 270)], [new(14, 2), new(14, 8), new(20, 8)], [new(8, 13), new(16, 13)], [new(8, 17), new(16, 17)]),
        Bars = new([new(5, 20), new(5, 15)], [new(12, 20), new(12, 10)], [new(19, 20), new(19, 4)]),
        Sun = new([Arc(12, 12, 4, 0, 360), .. Rays(12, 12, 0, 8)]),
        Dawn = new([Arc(12, 18, 4, 180, 360), .. Rays(12, 18, 4, 5), [new(2, 22), new(22, 22)]]),
        Moon = new([.. Arc(12, 12, 9, 0, 270), .. Arc(16.5f, 7.5f, 6.364f, 225, 45)]),
        Again = new([.. Arc(12, 12, 9, 180, -137)], [new(3, 3), new(3, 8), new(8, 8)]);

    // The light around a sun: so many eighths of a circle from one on.
    private static Vector2[][] Rays(float x, float y, int first, int count) =>
        [.. Enumerable.Range(first, count).Select(i => Vector2.FromAngle(i * Mathf.Pi / 4)).Select(way => new[] { new Vector2(x, y) + way * 8, new Vector2(x, y) + way * 10 })];

    // Points of a circle from one angle to another in degrees, clockwise from the right.
    private static Vector2[] Arc(float x, float y, float radius, float from, float to) =>
        [.. Enumerable.Range(0, 33).Select(i => Mathf.DegToRad(Mathf.Lerp(from, to, i / 32f))).Select(a => new Vector2(x + radius * MathF.Cos(a), y + radius * MathF.Sin(a)))];
}
