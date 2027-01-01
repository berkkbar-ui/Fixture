using FootballSim;
using V = System.Numerics.Vector2;

// Whether a man does what the stick says, in metres and milliseconds. Every number here is about what somebody at the controls feels,
// measured over many phases of a stride and not in one tidy case.
internal static class Respond
{
    private const float Dt = MathGame.Dt;

    public static void Run(int size)
    {
        Console.WriteLine($"standing start: 5 m/s after {Start(false).Five * 1000:0} ms with the stick alone, {Start(true).Five * 1000:0} ms at a sprint, 10 m in {Start(true).Ten:0.00} s");
        foreach (bool ball in new[] { false, true })
            foreach (bool sprint in new[] { false, true })
                foreach (float turn in new[] { 45f, 90, 135, 180 })
                {
                    var all = Turns(turn, sprint, ball, size * 6);
                    Console.WriteLine($"{(ball ? "with the ball" : "without it   ")} {(sprint ? "sprint" : "jog   ")} {turn,3} degrees: runs on {Middle(all.Select(t => (double)t.Over)):0.0} m, at worst {all.Max(t => t.Over):0.0}; the new way after {Middle(all.Select(t => t.Time)) * 1000:0} ms, at worst {all.Max(t => t.Time) * 1000:0}"
                        + (ball ? $"; kept {100.0 * all.Count(t => t.Kept) / all.Length:0} %" : ""));
                }
        var kicks = Releases(size * 5);
        Console.WriteLine($"stick and button let go within 40 ms of each other, {kicks.Length} releases: another man than with both at once {100.0 * kicks.Count(k => k.Changed) / kicks.Length:0} %, marker differs after the tick {100.0 * kicks.Count(k => k.Misled) / kicks.Length:0.0} %, at contact {kicks.Count(k => k.AtContact == true)} of {kicks.Count(k => k.AtContact.HasValue)}, no kick {kicks.Count(k => !k.AtContact.HasValue)}");
        foreach (var assist in Enum.GetValues<Assist>())
        {
            double free = Freedom(assist, size * 4);
            Console.WriteLine($"{assist,-8} a pass is on its way to him and the stick points aside: he gets {100 * free:0} % as far that way as a man who is free");
        }
        Console.WriteLine($"a shot with everything manual lands {Middle(Pointed(size * 20)):0.0} m from where the stick points on the goal line");
        if (size < 6) return;
        var played = Matches(size * 8, 180);
        Console.WriteLine($"{played.Length} matches of two times three minutes, all clubs: goalless {100.0 * played.Count(p => p.Goals == 0) / played.Length:0} %, {played.Average(p => p.Goals):0.00} goals and {played.Average(p => p.Shots):0.0} shots each, "
            + $"longest time without a shot {Middle(played.Select(p => p.Drought)):0} s, over two minutes in {100.0 * played.Count(p => p.Drought > 120) / played.Length:0} %");
    }

    internal static double Middle(IEnumerable<double> some) { var all = some.Order().ToArray(); return all.Length == 0 ? 0 : all[all.Length / 2]; }

    // Home 9 in the middle of an empty pitch.
    internal static Match Alone(uint seed, bool ball = true)
    {
        var m = new Match(seed + 1);
        while (m.State != Phase.Play) m.Step(new Command { Skip = true });
        foreach (var q in m.Players)
            if (q.Id != 9) (q.P, q.Velocity) = (q.Keeper ? new V(m.Direction(q.Team) * -51, 0) : new V(q.Id * 2 - 44, q.Team == 0 ? 33 : -33), default);
        var p = m.Players[9];
        (p.P, p.Velocity, p.Face) = (new V(-20, 0), default, V.UnitX);
        m.Ball = new Ball { P = ball ? new V(-19.5f, 0) : new V(40, 30), H = MathGame.R };
        m.GiveBall(ball ? 9 : -1);
        m.Selected[0] = 9;
        return m;
    }

    // Keeps everybody else where he cannot matter.
    internal static void Clear(Match m, bool ball)
    {
        foreach (var q in m.Players)
            if (q.Id != 9) (q.P, q.Velocity) = (q.Keeper ? new V(m.Direction(q.Team) * -51, 0) : new V(q.Id * 2 - 44, q.Team == 0 ? 33 : -33), default);
        m.Selected[0] = 9;
        if (!ball) { m.Ball = new Ball { P = new V(45, -33.5f), H = MathGame.R }; }
    }

    internal static (double Five, double Ten) Start(bool sprint)
    {
        var m = Alone(3, false);
        var p = m.Players[9];
        double five = 0;
        for (int t = 1; t < 600; t++)
        {
            m.Step(new Command { Move = V.UnitX, Sprint = sprint });
            Clear(m, false);
            if (five == 0 && p.Velocity.Length() >= 5) five = t * Dt;
            if (p.P.X + 20 >= 10) return (five, t * Dt);
        }
        return (five, 99);
    }

    // Over: metres he goes on the old way after the stick has turned. Time: seconds until he runs within 25 degrees of the new one at half his pace.
    internal readonly record struct Bend(float Over, double Time, bool Kept);

    internal static Bend[] Turns(float degrees, bool sprint, bool ball, int times) => [.. Enumerable.Range(0, times).AsParallel().Select(i =>
    {
        var m = Alone((uint)i, ball);
        var p = m.Players[9];
        // Turned at any moment of a stride and between any two touches.
        int turn = 260 + i * 7 % 97;
        V old = V.UnitX, way = MathGame.Rotate(old, (i % 2 == 0 ? 1 : -1) * degrees * MathF.PI / 180);
        for (int t = 0; t < turn; t++) { m.Step(new Command { Move = old, Sprint = sprint }); Clear(m, ball); }
        float from = p.P.X, over = 0, pace = p.Velocity.Length();
        double time = -1;
        for (int t = 1; t < 480; t++)
        {
            m.Step(new Command { Move = way, Sprint = sprint });
            Clear(m, ball);
            // For a turn of less than a right angle, what he runs on is how far he is off the new line.
            over = Math.Max(over, degrees >= 90 ? p.P.X - from : Math.Abs(MathGame.Cross2(way, p.P - new V(from, 0))));
            if (time < 0 && V.Dot(p.Velocity, way) > MathF.Max(.5f * pace, .9f * p.Velocity.Length())) time = t * Dt;
        }
        return new Bend(over, time < 0 ? 4 : time, !ball || m.Carrier == 9);
    })];

    // The moment of a match from which a person passes.
    private static IEnumerable<Match> Carried(int seed)
    {
        var m = new Match((uint)(seed * 97 + 5), Lineup.Of(seed % 4), Lineup.Of(seed / 4 % 4), 240, false);
        for (int next = 0; m.State != Phase.Finished; m.Step())
        {
            if (m.Tick < next || m.State != Phase.Play || m.Placed || m.Carrier is < 1 or > 10) continue;
            var p = m.Players[m.Carrier];
            if (p.Kicking(m.Tick) || p.Tricking(m.Tick)) continue;
            next = m.Tick + 900;
            yield return m.Snapshot();
        }
    }

    // Changed: another man, or a way more than ten degrees off, than when stick and button are let go at once. Misled: the man marked in the picture as the button was let go is not the one.
    internal readonly record struct Kicked(bool Changed, bool Misled, bool? AtContact);

    internal static Kicked[] Releases(int matches) => [.. Enumerable.Range(0, matches).AsParallel().SelectMany(i => Carried(i).SelectMany((from, n) =>
    {
        float angle = (n * 5 + i) % 8 * MathF.PI / 4;
        V aim = MathGame.Rotate(V.UnitX, angle);
        int hold = 8 + (n * 7 + i) % 30;
        (int Man, V Way, int Shown, int Intended) Play(int stick)
        {
            var m = from.Snapshot();
            int shown = -1, man = m.Carrier, intended = -2;
            // A block in the same tick can already have cleared Receiver after Step.
            m.Contacted += e => { if (e.Player == man && !e.Save) intended = m.Receiver; };
            for (int t = 0; t < 120; t++)
            {
                var c = new Command { Move = t < hold + stick ? aim : default, Sprint = true };
                if (t < hold) (c.Action, c.Power) = (Act.Pass, (t + 1) / 72f);
                m.Step(c);
                if (m.State != Phase.Play || m.Teams[0].Attempts > from.Teams[0].Attempts) return (m.Receiver, MathGame.Unit(m.Ball.Velocity), shown, intended);
                // Before the kick starts the picture uses the stick, afterwards what the kick is going to do.
                if (m.Carrier == man) shown = Shown(m, man, t < hold + stick ? aim : default, (Math.Min(t, hold) + 1) / 72f);
            }
            return (-2, default, shown, intended);
        }
        var both = Play(0);
        if (both.Man == -2) return [];
        return new[] { -4, -2, -1, 1, 2, 4 }.Select(Play).Where(k => k.Man != -2).Select(k => new Kicked(k.Man != both.Man || V.Dot(k.Way, both.Way) < .985f, k.Shown != k.Man, k.Intended == -2 ? null : k.Shown != k.Intended));
    }))];

    private static int Shown(Match m, int man, V aim, float power) => m.PreviewTarget(man, aim, power);

    // A pass rolls to home 9 from the side and the stick points across its way. The share of the way a man makes who is not meant to get anything.
    internal static double Freedom(Assist assist, int times) => Enumerable.Range(0, times).AsParallel().Average(i =>
    {
        float Way(bool pass)
        {
            var m = Alone((uint)i, false);
            var p = m.Players[9];
            var from = m.Players[8];
            for (int t = 0; t < 90; t++)
            {
                m.Step(new Command { Move = default, Movement = assist });
                Clear(m, false);
            }
            p.P = new V(-10, 0);
            (from.P, from.Face) = (new V(-10, -18 - i % 6), V.UnitY);
            m.Ball = new Ball { P = from.P + new V(0, .5f), H = MathGame.R };
            m.GiveBall(8);
            for (int t = 0; t < 60 && m.Carrier == 8 && pass; t++) m.Step(new Command { Action = t == 0 ? Act.Pass : Act.None, Move = V.UnitY, Power = .4f, Movement = assist });
            if (!pass) m.GiveBall(-1);
            m.Selected[0] = 9;
            // He lets the stick go for a moment, then points aside.
            V start = p.P;
            for (int t = 0; t < 90; t++) { m.Selected[0] = 9; m.Step(new Command { Move = t < 6 ? default : V.UnitX, Movement = assist }); }
            return p.P.X - start.X;
        }
        return Way(true) / Way(false);
    });

    // Nobody in the way, everything manual: how far from the line of the stick the ball crosses the goal line.
    internal static double[] Pointed(int shots) => [.. Enumerable.Range(0, shots).AsParallel().Select(i =>
    {
        var m = Alone((uint)i);
        var p = m.Players[9];
        float x = 34 + i % 4 * 2, y = i % 9 - 4;
        (p.P, p.Face) = (new V(x, y), V.UnitX);
        m.Ball = new Ball { P = p.P + new V(.5f, 0), H = MathGame.R };
        m.GiveBall(9);
        // Somewhere between a metre outside one post and a metre outside the other.
        float want = -4.6f + i * 37 % 100 / 100f * 9.2f;
        V aim = MathGame.Unit(new V(MathGame.End, want) - m.Ball.P);
        for (int t = 0; t < 90 && m.Teams[0].Shots == 0; t++) m.Step(new Command { Move = aim, Assist = Assist.Manual, Action = t < 12 ? Act.Shoot : Act.None, Power = .4f + t * .01f });
        var b = m.Ball;
        V meant = b.P;
        while (b.P.X < MathGame.End - .3f && b.Velocity.X > 1) b.Step();
        return (double)MathF.Abs(b.P.Y - want);
    })];

    internal readonly record struct Played(int Goals, int Shots, double Drought);

    // All pairs of clubs, the computer on both sides.
    internal static Played[] Matches(int games, int half) => [.. Enumerable.Range(0, games).AsParallel().Select(i =>
    {
        var m = new Match((uint)(i * 97 + 11), Lineup.Of(i % 4), Lineup.Of((i % 4 + 1 + i / 4 % 3) % 4), half, false);
        int shots = 0, since = 0, longest = 0;
        while (m.State != Phase.Finished)
        {
            m.Step();
            if (m.State is Phase.Play) since++;
            int now = m.Teams[0].Shots + m.Teams[1].Shots;
            if (now > shots) (shots, since) = (now, 0);
            longest = Math.Max(longest, since);
        }
        return new Played(m.Teams[0].Goals + m.Teams[1].Goals, shots, longest * Dt);
    })];
}
