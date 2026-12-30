using FootballSim;
using V = System.Numerics.Vector2;

// Whether three footballers feel like three footballers: the same thumb on the same empty pitch, with a winger, a midfielder and a centre-back of the game under it.
internal static class Men
{
    private const float Dt = MathGame.Dt;
    internal static readonly (string Name, Position Place)[] Three = [("Duquesne", Position.RW), ("Serradell", Position.CM), ("Zawadzki", Position.CB)];

    public static void Run(int size)
    {
        Console.WriteLine($"{"",-46}{string.Join("", Three.Select(m => $"{m.Name,12}"))}{"ordinary",12}");
        Line("standing start: 1 m/s after, ms", w => Median(size, i => Start(w, i, false, .0f, 1)) * 1000, "0");
        Line("5 m at a sprint, s", w => Median(size, i => Start(w, i, true, 5, 0)), "0.00");
        Line("30 m at a sprint, s", w => Median(size, i => Start(w, i, true, 30, 0)), "0.00");
        Line("stops from a sprint after, m", w => Median(size, i => Stop(w, i)), "0.00");
        foreach (bool ball in new[] { false, true })
        {
            Line($"right angle at a sprint{(ball ? ", ball" : "")}: carried on, m", w => Median(size, i => Turn(w, i, ball).Over), "0.00");
            Line($"right angle at a sprint{(ball ? ", ball" : "")}: half his pace, ms", w => Median(size, i => Turn(w, i, ball).Half) * 1000, "0");
        }
        Line("full push after the stick has turned, ms", w => Median(size, i => Push(w, i)) * 1000, "0");
        Line("ball from his hips at a jog, m", w => Median(size, i => Far(w, i, false).Mean), "0.00");
        Line("ball from his hips at a sprint, m", w => Median(size, i => Far(w, i, true).Mean), "0.00");
        Line("the same, furthest", w => Median(size, i => Far(w, i, true).Most), "0.00");
        Line("touches in 10 m at a sprint", w => Enumerable.Range(0, size).Average(i => Far(w, i, true).Touches), "0.0");
        Line("shoulder to shoulder for 1 s: pushes him, m", w => Median(size, i => Lean(w, i)), "0.00");

        void Line(string what, Func<Profile, double> of, string format) =>
            Console.WriteLine($"{what,-46}{string.Join("", Three.Select(m => Find(m.Name)).Append(Profile.Plain(9, Position.CM)).Select(w => $"{of(w).ToString(format),12}"))}");
    }

    internal static Profile Find(string name)
    {
        foreach (var club in Squads.Clubs)
            for (int i = 0; i < club.Names.Length; i++) if (club.Names[i] == name) return club.Players[i];
        throw new ArgumentException(name);
    }

    internal static double Median(int size, Func<int, double> of) => Respond.Middle(Enumerable.Range(0, size).AsParallel().Select(of));

    private static (Match, Player) Alone(Profile who, int seed, bool ball)
    {
        var m = Respond.Alone((uint)seed, ball);
        m.Players[9].Be(who, who.Main, default);
        return (m, m.Players[9]);
    }

    private static void Step(Match m, Command c, bool ball)
    {
        m.Step(c);
        Respond.Clear(m, ball);
    }

    private static double Start(Profile who, int seed, bool sprint, float metres, float speed)
    {
        var (m, p) = Alone(who, seed, false);
        for (int t = 1; t < 900; t++)
        {
            Step(m, new Command { Move = V.UnitX, Sprint = sprint }, false);
            if (speed > 0 ? p.Velocity.Length() >= speed : p.P.X + 20 >= metres) return t * Dt;
        }
        return 99;
    }

    private static (Match, Player) Running(Profile who, int seed, bool ball, bool sprint = true)
    {
        var (m, p) = Alone(who, seed, ball);
        for (int t = 0; t < 280 + seed * 7 % 97; t++) Step(m, new Command { Move = V.UnitX, Sprint = sprint }, ball);
        return (m, p);
    }

    private static double Stop(Profile who, int seed)
    {
        var (m, p) = Running(who, seed, false);
        float from = p.P.X;
        for (int t = 0; t < 240; t++) Step(m, default, false);
        return p.P.X - from;
    }

    internal static (double Over, double Half) Turn(Profile who, int seed, bool ball)
    {
        var (m, p) = Running(who, seed, ball);
        float from = p.P.X, over = 0, pace = p.Velocity.Length();
        double half = 9;
        V way = seed % 2 == 0 ? V.UnitY : -V.UnitY;
        for (int t = 1; t < 240; t++)
        {
            Step(m, new Command { Move = way, Sprint = true }, ball);
            over = Math.Max(over, p.P.X - from);
            if (half == 9 && V.Dot(p.Velocity, way) > .5f * pace) half = t * Dt;
        }
        return (over, half);
    }

    // How long his body takes to put nine tenths of all it has into a new direction: what is felt as weight.
    private static double Push(Profile who, int seed)
    {
        var (m, p) = Running(who, seed, false, false);
        float most = 0;
        var pushes = new float[60];
        for (int t = 0; t < pushes.Length; t++)
        {
            Step(m, new Command { Move = -V.UnitX }, false);
            most = Math.Max(most, pushes[t] = p.Force.Length());
        }
        return (Array.FindIndex(pushes, f => f > .9f * most) + 1) * Dt;
    }

    internal static (double Mean, double Most, int Touches) Far(Profile who, int seed, bool sprint)
    {
        var (m, p) = Running(who, seed, true, sprint);
        float from = p.P.X, sum = 0, most = 0;
        int ticks = 0, touches = 0, last = p.TouchTick;
        while (p.P.X < from + 10 && ticks < 600)
        {
            Step(m, new Command { Move = V.UnitX, Sprint = sprint }, true);
            float far = V.Distance(p.P, m.Ball.P);
            (sum, most, ticks) = (sum + far, Math.Max(most, far), ticks + 1);
            if (p.TouchTick != last) (last, touches) = (p.TouchTick, touches + 1);
        }
        return (sum / ticks, most, touches);
    }

    // An ordinary man runs beside him and both lean on each other: how far the other one gives way.
    internal static double Lean(Profile who, int seed)
    {
        var (m, p) = Running(who, seed, false, false);
        var o = m.Players[20];
        o.Be(Profile.Plain(9, Position.CM), Position.CM, default);
        V at = p.P + new V(0, .62f);
        (o.P, o.Velocity) = (at, p.Velocity);
        float line = p.P.Y + .31f;
        for (int t = 0; t < 120; t++)
        {
            m.Selected[1] = 20;
            m.Step(new Command { Move = MathGame.Unit(new V(1, .5f)) }, new Command { Move = MathGame.Unit(new V(1, -.5f)) });
            var (keep, pace) = (o.P, o.Velocity);
            Respond.Clear(m, false);
            (o.P, o.Velocity) = (keep, pace);
        }
        return (p.P.Y + o.P.Y) / 2 - line;
    }
}
