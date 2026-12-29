using System.Runtime.InteropServices;

namespace FootballSim
{
    // The way of a ball that nobody touches. In a single tick a dozen men ask where it will be, and in the next one it is only a step further along the same way. So each step is worked
    // out once, and none before somebody has asked for it. It follows from the ball alone, to the last bit, and is no part of the match: another machine finds the same.
    static class Course
    {
        sealed class Known
        {
            // One ball after each tick. Now is where it was when somebody last asked, Until as far as it is known.
            public readonly Ball[] At = new Ball[1024];
            public int Now, Until;
        }
        // Matches are played on several threads at once. The picture lets a copy of the match run ahead and goes on with the match itself, so the last two balls are kept.
        [ThreadStatic] static Known? known, other;

        // Tick by tick from now to so many ticks on, at most four seconds. Good until somebody asks for another ball.
        public static ReadOnlySpan<Ball> Of(in Ball ball, int ticks)
        {
            var k = known ??= new();
            if (!Follows(k, ball))
            {
                (known, other) = (other ?? new(), k);
                k = known;
                if (!Follows(k, ball)) (k.At[0], k.Now, k.Until) = (ball, 0, 0);
            }
            var at = k.At;
            if (k.Now + ticks >= at.Length)
            {
                Array.Copy(at, k.Now, at, 0, k.Until - k.Now + 1);
                (k.Now, k.Until) = (0, k.Until - k.Now);
            }
            for (; k.Until < k.Now + ticks; k.Until++)
            {
                at[k.Until + 1] = at[k.Until];
                at[k.Until + 1].Step();
            }
            return at.AsSpan(k.Now, ticks + 1);
        }

        // Whether this is the ball where it was last, or a tick later.
        static bool Follows(Known k, in Ball ball)
        {
            if (Same(k.At[k.Now], ball)) return true;
            if (k.Now == k.Until || !Same(k.At[k.Now + 1], ball)) return false;
            k.Now++;
            return true;
        }

        // Bit by bit: a zero has a sign, and it can make a difference.
        static bool Same(in Ball one, in Ball other) => MemoryMarshal.AsBytes(new ReadOnlySpan<Ball>(in one)).SequenceEqual(MemoryMarshal.AsBytes(new ReadOnlySpan<Ball>(in other)));
    }
}
