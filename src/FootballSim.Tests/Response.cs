using static FootballSim.Tests.Scenes;
using V = System.Numerics.Vector2;

namespace FootballSim.Tests;

// What somebody with a stick in his hand feels. Two different questions, asked apart: whether he is answered at once, which is about the game, and how long it takes until the turn is
// made, which is about bodies. The figures in the comments that begin with "0.5.1" are the same measurement on the version before; none of these limits may ever be slower than they.
public class Response(ITestOutputHelper log)
{
    private const float Dt = MathGame.Dt, G = 9.81f;
    private const int Times = 48;

    private readonly record struct Turned(float Next, float Tenth, int NewWay, float Over, float Off, int Touches, bool Kept, float Pace);

    // Home 9 alone on the pitch runs, and the stick turns at any moment of his stride.
    private static Turned[] Turn(float degrees, bool sprint, bool ball) => [.. Enumerable.Range(0, Times).AsParallel().AsOrdered().Select(i =>
    {
        var m = Lone((uint)i, ball);
        var p = m.Players[9];
        V old = V.UnitX, way = MathGame.Rotate(old, (i % 2 == 0 ? 1 : -1) * degrees * MathF.PI / 180);
        for (int t = 0; t < 240 + i * 7 % 97; t++) { m.Step(new Command { Move = old, Sprint = sprint }); Aside(m, ball); }
        V from = p.P, was = p.Velocity;
        float next = 0, tenth = 0, over = 0, off = 0, pace = was.Length();
        int newWay = 999, touches = 0, last = p.TouchTick;
        for (int t = 1; t <= 180; t++)
        {
            m.Step(new Command { Move = way, Sprint = sprint });
            Aside(m, ball);
            float gained = V.Dot(p.Velocity - was, way), speed = p.Velocity.Length();
            // The force builds up over a few ticks: the next one already has to push the right way.
            if (t == 2) next = gained;
            if (t == 12) tenth = gained;
            if (newWay == 999 && V.Dot(p.Velocity, way) - V.Dot(was, way) >= 1) newWay = t;
            over = Math.Max(over, V.Dot(p.P - from, old));
            if (speed > 4.5f) off = Math.Max(off, Angle(p.Face, p.Velocity));
            if (p.TouchTick != last) { last = p.TouchTick; if (t <= 90) touches++; }
        }
        return new Turned(next, tenth, newWay, over, off, touches, !ball || m.Carrier == 9, pace);
    })];

    private static float Angle(V a, V b) => MathF.Abs(MathF.Atan2(MathGame.Cross2(a, b), V.Dot(a, b))) * 180 / MathF.PI;

    private static Match Lone(uint seed, bool ball)
    {
        var m = new Match(seed + 1);
        while (m.State != Phase.Play) m.Step(new Command { Skip = true });
        Aside(m, ball);
        var p = m.Players[9];
        (p.P, p.Velocity, p.Face) = (new V(-20, 0), default, V.UnitX);
        if (ball) m.Ball = new Ball { P = new V(-19.5f, 0), H = MathGame.R };
        m.GiveBall(ball ? 9 : -1);
        m.Selected[0] = 9;
        return m;
    }

    private static void Aside(Match m, bool ball)
    {
        foreach (var q in m.Players)
            if (q.Id != 9) (q.P, q.Velocity) = (q.Keeper ? new V(m.Direction(q.Team) * -51, 0) : new V(q.Id * 2 - 44, q.Team == 0 ? 33 : -33), default);
        m.Selected[0] = 9;
        if (!ball) m.Ball = new Ball { P = new V(45, -33.5f), H = MathGame.R };
    }

    // The answer. 0.5.1 with the ball at a sprint, 90 degrees: 417 ms until he ran 1 m/s the new way.
    [Theory]
    [InlineData(45, false, false)] [InlineData(90, false, false)] [InlineData(135, false, false)] [InlineData(180, false, false)]
    [InlineData(45, true, false)] [InlineData(90, true, false)] [InlineData(135, true, false)] [InlineData(180, true, false)]
    [InlineData(45, false, true)] [InlineData(90, false, true)] [InlineData(135, false, true)] [InlineData(180, false, true)]
    [InlineData(45, true, true)] [InlineData(90, true, true)] [InlineData(135, true, true)] [InlineData(180, true, true)]
    public void TheStickIsAnsweredAtOnce(float degrees, bool sprint, bool ball)
    {
        var all = Turn(degrees, sprint, ball);
        float slowest = all.Max(t => t.NewWay) * Dt * 1000, least = all.Min(t => t.Tenth);
        log.WriteLine($"{degrees} degrees, {(sprint ? "sprint" : "jog")}, {(ball ? "with the ball" : "without")}: 1 m/s the new way after {slowest:F0} ms at worst, at least {least:F2} m/s within a tenth of a second");
        Assert.All(all, t => Assert.True(t.Next > 0, "the first push goes another way than the stick"));
        // Whoever only bends his run by half a right angle asks for less than 1 m/s across at a jog.
        if (degrees >= 90) Assert.True(slowest <= 150, $"{slowest:F0} ms");
        // Nobody sees or feels what comes within a tenth of a second as a delay.
        Assert.True(least > .35f, $"only {least:F2} m/s after 100 ms");
    }

    // The turn itself. A man who pushes with one and a half times his weight all the way needs v^2 / 3g to lose the old direction, and gets a twentieth of a second on top to begin.
    // 0.5.1 ran on 3.3 m.
    [Theory]
    [InlineData(90, false)] [InlineData(90, true)] [InlineData(135, true)] [InlineData(180, true)]
    public void HeIsNotCarriedWideOfTheTurn(float degrees, bool sprint)
    {
        var all = Turn(degrees, sprint, true);
        double over = Middle(all.Select(t => (double)t.Over)), pace = Middle(all.Select(t => (double)t.Pace)), may = pace * pace / (3 * G) + .05 * pace;
        log.WriteLine($"{degrees} degrees, {(sprint ? "sprint" : "jog")}: {over:F2} m from {pace:F1} m/s, a body can do {may:F2} m");
        // Half a metre is the step that he has already begun.
        Assert.True(over < may + .5, $"{over:F2} m");
        // And he does not turn on a coin either: with more than twice his weight nobody pushes.
        Assert.True(over > pace * pace / (4 * G) * .5, "no legs could do that");
        Assert.True(all.All(t => t.Kept), "the ball was lost with nobody near");
    }

    // Hips turn about 45 degrees out of the way of a run at most. In 0.5.1 he ran one way and faced another, 83 degrees apart.
    [Fact]
    public void HeRunsWhereHeFaces()
    {
        foreach (bool ball in new[] { false, true })
            foreach (float degrees in new[] { 45f, 90, 135, 180 })
            {
                var all = Turn(degrees, true, ball);
                log.WriteLine($"{degrees} degrees {(ball ? "with" : "without")} the ball: hips at most {all.Max(t => t.Off):F0} degrees off his way above 4.5 m/s");
                Assert.True(all.Max(t => t.Off) <= 60);
            }
    }

    // A step takes a fifth of a second and one foot plays the ball once in it: in three quarters of a second no more than four touches, and one for the foot that was just coming.
    // 0.5.1 tapped it ten times.
    [Fact]
    public void ATurnIsMadeOfStepsAndNotOfTaps()
    {
        foreach (float degrees in new[] { 45f, 90, 135, 180 })
        {
            var all = Turn(degrees, true, true);
            log.WriteLine($"{degrees} degrees: {Middle(all.Select(t => (double)t.Touches))} touches, {all.Max(t => t.Touches)} at most");
            Assert.True(all.Max(t => t.Touches) <= 5);
        }
    }

    // In whole matches: on a run the ball is only ever played by a foot that is off the ground, and by each foot once until it has come down again. The touch that lays it ready for a
    // kick is counted apart: it comes when the button does, from whichever foot is nearer to it, and not when a step would suit it. That is a known weakness.
    [Fact]
    public void OnlyAFootInTheAirPlaysTheBallAndOnlyOnceInAStep()
    {
        int touches = 0, planted = 0, twice = 0, ready = 0;
        for (uint seed = 5; seed < 9; seed++)
        {
            var m = new Match(seed, halfSeconds: 120);
            var (last, foot, landed) = (new int[22], new int[22], new bool[22]);
            while (m.State != Phase.Finished)
            {
                m.Step();
                foreach (var q in m.Players) if (q.FootPhase(foot[q.Id]) < .4f) landed[q.Id] = true;
                if (m.Carrier < 0 || m.State != Phase.Play) continue;
                var p = m.Players[m.Carrier];
                // What a move, a first touch and a tackle do with the ball has rules of its own.
                if (p.TouchTick == m.Tick && p.TouchKind == 4) ready++;
                if (p.TouchTick != m.Tick || p.TouchKind is 3 or 4 or 9 || p.Velocity.Length() < 2) { if (p.TouchTick == m.Tick) (last[p.Id], landed[p.Id]) = (0, true); continue; }
                touches++;
                if (p.FootPhase(p.TouchFoot) < Player.Lifts) planted++;
                if (last[p.Id] > 0 && foot[p.Id] == p.TouchFoot && !landed[p.Id] && m.Tick - last[p.Id] < 40) twice++;
                (last[p.Id], foot[p.Id], landed[p.Id]) = (m.Tick, p.TouchFoot, false);
            }
        }
        log.WriteLine($"{touches} touches on the run, {planted} by a foot on the ground, {twice} a second one in the same step; {ready} lay it ready for a kick");
        Assert.True(touches > 300);
        Assert.Equal(0, planted);
        Assert.Equal(0, twice);
    }

    // A pass from 12 to 24 m, and the stick already says where he wants to go next. He gets it whichever way that is. 0.5.1 let every one of them go by if the stick pointed away early.
    [Fact]
    public void AReceiverGetsTheBallWhereverTheStickPoints()
    {
        const int each = 24;
        int all = 0, got = 0;
        for (int way = 0; way < 8; way++)
        {
            V stick = MathGame.Rotate(V.UnitX, way * MathF.PI / 4);
            int his = Enumerable.Range(0, each).AsParallel().Count(i => Pass(i, _ => new Command { Move = stick }).Got);
            log.WriteLine($"stick at {way * 45} degrees: {his} of {each}");
            (all, got) = (all + each, got + his);
        }
        Assert.True(got >= .98 * all, $"{got} of {all}");
    }

    // While he waits for it he stands still or comes to it. He does not sway about his spot.
    [Fact]
    public void AReceiverDoesNotFidget()
    {
        int turns = 0;
        for (int i = 0; i < 24; i++)
        {
            V was = default;
            Pass(i, p =>
            {
                // Each time he goes another way than he has just gone, at more than a stroll.
                if (p.Velocity.Length() > .8f && was != default && V.Dot(p.Velocity, was) < 0) turns++;
                if (p.Velocity.Length() > .8f) was = p.Velocity;
                return new Command();
            });
        }
        log.WriteLine($"{turns} changes of mind in 24 passes");
        // One of them can be right: a step back to run onto it.
        Assert.True(turns <= 24, $"{turns}");
    }

    // But the help never takes the stick out of his hand: whoever sprints clear of the ball and means it runs where he points, well before the ball is there.
    [Fact]
    public void WhoeverMeansToLeaveItLeavesIt()
    {
        int left = Enumerable.Range(0, 48).AsParallel().Count(i =>
        {
            // Away from the line of the pass, on the side on which he stands. Along with the ball would be a run onto it.
            V away = new(0, i % 2 * 2 - 1);
            var (_, p, start) = Pass(i, _ => new Command { Move = away, Sprint = true }, 100, away.Y * (2 + i % 3 * .5f));
            return p.Velocity.Y * away.Y > 4;
        });
        log.WriteLine($"{left} of 48 run clear within {100 * Dt:F2} s");
        Assert.True(left >= 45);
    }

    // Home 8 passes to home 9, who then gets these orders. Got: whether he has the ball in the end.
    // aside: he has moved so far off the line in the meantime.
    private static (bool Got, Player Man, V Start) Pass(int i, Func<Player, Command> then, int ticks = 360, float aside = 0)
    {
        var m = new Match((uint)(i + 1));
        while (m.State != Phase.Play) m.Step(new Command { Skip = true });
        // The other side stands deep enough that nobody is offside.
        foreach (var q in m.Players) (q.P, q.Velocity) = (q.Keeper ? new V(m.Direction(q.Team) * -51, 0) : new V(q.Team == 0 ? q.Id * 2 - 44 : q.Id + 14, q.Team == 0 ? 33 : -33), default);
        var (from, to) = (m.Players[8], m.Players[9]);
        float far = 12 + i % 5 * 3;
        (from.P, from.Face, to.P, to.Face) = (new V(-14, 0), V.UnitX, new V(-14 + far, i % 7 - 3), -V.UnitX);
        m.Ball = new Ball { P = from.P + new V(.5f, 0), H = MathGame.R };
        m.GiveBall(8);
        m.Selected[0] = 8;
        V aim = MathGame.Unit(to.P - from.P);
        for (int t = 0; t < 60 && m.Carrier == 8; t++) m.Step(new Command { Action = t == 0 ? Act.Pass : Act.None, Move = aim, Power = .4f }, new Command());
        Assert.Equal(9, m.Receiver);
        to.P.Y += aside;
        V start = to.P;
        for (int t = 0; t < ticks; t++)
        {
            m.Step(then(to), new Command());
            if (m.Carrier == 9) return (true, to, start);
        }
        return (false, to, start);
    }

    // Control goes over to a better placed man by itself. A press of the button that was already on its way then must not send him on to the next one, and a second press does.
    [Fact]
    public void APressThatCrossesWithAnAutomaticSwitchKeepsTheMan()
    {
        var m = Carrier(21, new V(-20, 0));
        m.Ball = new Ball { P = new V(30, 10), H = MathGame.R };
        m.GiveBall(-1);
        int before = m.Selected[0];
        for (int t = 0; t < 60 && m.Selected[0] == before; t++) m.Step(new Command(), new Command());
        int given = m.Selected[0];
        Assert.NotEqual(before, given);
        for (int t = 0; t < 10; t++) m.Step(new Command(), new Command());
        m.Step(new Command { Action = Act.Switch }, new Command());
        Assert.Equal(given, m.Selected[0]);
        for (int t = 0; t < 10; t++) m.Step(new Command(), new Command());
        m.Step(new Command { Action = Act.Switch }, new Command());
        Assert.NotEqual(given, m.Selected[0]);
    }

    // What the man under control does is what somebody has asked for. Control never comes by itself to one who is already in the middle of a kick that nobody ordered.
    [Fact]
    public void NobodyIsHandedAKickThatHeDidNotOrder()
    {
        int handed = 0, switches = 0;
        for (uint seed = 1; seed <= 8; seed++)
        {
            var m = new Match(seed, Lineup.Of((int)seed % 4), Lineup.Of((int)(seed + 1) % 4), 120, false);
            while (m.State != Phase.Finished)
            {
                int before = m.Selected[0];
                m.Step(new Command(), null);
                var p = m.Players[m.Selected[0]];
                if (p.Id == before || m.State != Phase.Play) continue;
                switches++;
                // Whoever has just played the ball is under control for having touched it.
                if (m.Carrier < 0 && p.LastAction != m.Tick && p.Kicking(m.Tick) && !p.KickHuman) handed++;
            }
        }
        log.WriteLine($"{switches} changes of control, {handed} to a man who was kicking already");
        Assert.True(switches > 100);
        Assert.Equal(0, handed);
    }

    private static double Middle(IEnumerable<double> some) { var all = some.Order().ToArray(); return all[all.Length / 2]; }

    // The ball has just left his foot the old way as the stick turns. He fetches it and turns with it. In 0.6.0 one turn in eighty, and at a jog one in sixteen of the sharp ones, ended in him
    // following the ball for as long as it rolled, four seconds and nine metres, a step behind it.
    [Fact]
    public void HeNeverFollowsABallThatHeCannotTurnWith()
    {
        foreach (bool sprint in new[] { false, true })
            foreach (float degrees in new[] { 90f, 135, 180 })
            {
                var all = Respond.Turns(degrees, sprint, true, 240);
                log.WriteLine($"{degrees} degrees {(sprint ? "at a sprint" : "at a jog")}: the new way after {all.Max(t => t.Time):F2} s and {all.Max(t => t.Over):F1} m at worst");
                Assert.All(all, t => Assert.True(t.Time < 1.4 && t.Over < 4, $"{t.Time:F2} s, {t.Over:F1} m on the old way"));
                Assert.All(all, t => Assert.True(t.Kept));
            }
    }

    // The same thumb on the same empty pitch with three men of the game: who it is has to be felt, and none of them may feel slow to answer. In 0.6.0 no two of these figures were
    // more than a tenth apart.
    [Fact]
    public void AWingerAMidfielderAndACentreBackFeelLikeThree()
    {
        var (winger, midfielder, back) = (Men.Find("Duquesne"), Men.Find("Serradell"), Men.Find("Zawadzki"));
        double Turns(Profile who) => Men.Median(24, i => Men.Turn(who, i, true).Half);
        double Ball(Profile who) => Men.Median(24, i => Men.Far(who, i, true).Most);
        double Lean(Profile who) => Men.Median(24, i => Men.Lean(who, i));
        log.WriteLine($"half his pace the new way after {Turns(winger):F3}, {Turns(midfielder):F3} and {Turns(back):F3} s; the ball at most {Ball(winger):F2}, {Ball(midfielder):F2} and {Ball(back):F2} m off; pushes an ordinary man {Lean(winger):F2}, {Lean(midfielder):F2} and {Lean(back):F2} m");
        Assert.True(Turns(back) > 1.15 * Turns(winger), "the centre-back turns like the winger");
        Assert.True(Turns(back) < .6, "the centre-back does not turn");
        Assert.True(Ball(back) > 1.15 * Ball(midfielder), "the centre-back has the ball as close as the midfielder");
        Assert.True(Lean(back) > .15 && Lean(winger) < -.15 && Lean(midfielder) > Lean(winger) + .1, "leaning on each other they are all the same");
    }
}
