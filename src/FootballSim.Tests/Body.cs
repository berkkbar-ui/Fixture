using V = System.Numerics.Vector2;

namespace FootballSim.Tests;

// What a body can do. The limits are those of people, and none of them comes from this game: the slow side is what professionals do at least, the quick side what nobody has ever done.
// Between the two the game chooses to be quick, because somebody with a stick in his hand has to feel that he is answered (see Response.cs). docs/movement.md has the sources, the
// figures of the version before and what was changed here and why.
public class Body(ITestOutputHelper log)
{
    private const float Dt = MathGame.Dt, G = 9.81f;

    private static Player Runner(float speed = 0, int stats = 75)
    {
        var p = new Match(3).Players[4];
        if (stats != 75) p.Be(Enum.GetValues<Stat>().Where(s => s <= Stat.Jumping).Aggregate(p.Who, (who, stat) => who.With(stat, stats)), p.Place, p.Role);
        (p.P, p.Velocity, p.Face, p.Stamina) = (new V(-40, 0), V.UnitX * speed, V.UnitX, 1);
        return p;
    }

    private (float Ten, float Thirty, float Top, float Early, float Late) Sprint(int stats)
    {
        var p = Runner(0, stats);
        float ten = 0, thirty = 0, early = 0, late = 0, start = -1, top = 0;
        for (int i = 1; i <= 900; i++)
        {
            float before = p.Velocity.X;
            p.Move(new Command { Move = V.UnitX, Sprint = true }, new V(50, 0));
            // The clock starts with the first movement, as it does for the splits of sprinters once their reaction is taken off.
            if (start < 0 && p.Velocity.X > 0) start = (i - 1) * Dt;
            float push = (p.Velocity.X - before) / Dt, run = p.P.X + 40;
            top = Math.Max(top, p.Velocity.X);
            if (before < 3 && p.Velocity.X >= 3) early = push;
            if (before < 7 && p.Velocity.X >= 7) late = push;
            if (ten == 0 && run >= 10) ten = i * Dt - start;
            if (thirty == 0 && run >= 30) thirty = i * Dt - start;
        }
        log.WriteLine($"stats {stats}: 10 m in {ten:F2} s, 30 m in {thirty:F2} s, top speed {top:F2} m/s, push {early:F1} m/s2 at 3 m/s and {late:F1} at 7");
        return (ten, thirty, top, early, late);
    }

    // Usain Bolt ran the first 10 m of his world record in 1.74 s and 30 m in 3.64 s after his reaction (Berlin 2009). The fastest footballers reach 10.3 m/s. Not even a man who is 99 at everything beats that.
    // A usual professional needs no more than 2.25 s and 4.7 s. His top speed is not held here: 8.5 to 9.5 m/s in life and 8 for a man rated 75 in this game, as before.
    [Fact]
    public void NobodyOutrunsTheFastestMenThereHaveBeen()
    {
        var (best, usual) = (Sprint(99), Sprint(75));
        Assert.True(best.Ten > 1.74f && best.Thirty > 3.64f && best.Top < 10.3f, "faster than any man");
        Assert.True(usual.Ten < 2.25f && usual.Thirty < 4.7f, "slower than a professional");
        Assert.True(best.Ten < usual.Ten && best.Thirty < usual.Thirty);
    }

    // The force of a sprinter falls evenly with his speed and is gone at the top (Samozino 2016), so at 7 m/s hardly a third of the push of the first steps is left.
    [Fact]
    public void HisPushFadesAsHeGetsFaster()
    {
        var run = Sprint(75);
        Assert.InRange(run.Late, .15f * run.Early, .5f * run.Early);
    }

    // The CPU judges who gets to a ball first with the formula, so it has to agree with the legs.
    [Fact]
    public void ThePredictedRunIsTheRun()
    {
        foreach (float speed in new[] { 0f, 3, 7 })
        {
            var p = Runner(speed);
            for (int i = 1; i <= 360; i++)
            {
                p.Move(new Command { Move = V.UnitX, Sprint = true }, new V(50, 0));
                p.Stamina = 1;
                if (i % 60 != 0) continue;
                float run = p.P.X + 40;
                Assert.Equal(run, p.Reach(speed, i * Dt), .35f);
                Assert.Equal(i * Dt, p.RunTime(speed, p.Reach(speed, i * Dt)), .03f);
            }
        }
    }

    // Stopping takes him steps and not a wall: from a sprint at least two of them, and never more force than a body can take. Athletes who brake or cut as hard as they can push
    // sideways with up to about twice their weight at the peak of a step. Professionals usually need 4 to 6 m; this game lets go of the stick mean something sooner, and that is a
    // choice for the controls and not a measurement.
    [Fact]
    public void NobodyStopsDeadAndEverybodyStops()
    {
        foreach (float speed in new[] { 4f, 6, 8.5f })
        {
            var p = Runner(speed);
            float time = 0, peak = 0;
            for (; time < 3 && p.Velocity.X > .3f; time += Dt)
            {
                float before = p.Velocity.X;
                p.Move(default, new V(50, 0));
                peak = Math.Max(peak, (before - p.Velocity.X) / Dt);
            }
            float way = p.P.X + 40, step = MathGame.StepLength(speed);
            log.WriteLine($"stops from {speed} m/s in {time:F2} s and {way:F1} m, {way / step:F1} steps of a run, with {peak / G:F2} g at most");
            Assert.True(peak < 2 * G);
            if (speed > 8) Assert.True(way > 2 * .5f * step && way < 6.5f && time < 1.5f, "neither a wall nor a train");
        }
    }

    // The force that turns him is the same that brakes him: the faster the run, the wider the bend.
    [Fact]
    public void ABendGrowsWithTheSquareOfTheSpeed()
    {
        float Width(float speed)
        {
            var p = Runner(speed);
            for (int i = 0; i < 240 && p.Velocity.X > 0; i++)
            {
                var way = MathGame.Unit(p.Velocity);
                p.Move(new Command { Move = MathGame.Rotate(way, .25f) * (speed / p.Pace), Sprint = true }, p.P + way * 9);
            }
            return p.P.Y;
        }
        float slow = Width(4), fast = Width(8);
        log.WriteLine($"a quarter turn takes {slow:F1} m at 4 m/s and {fast:F1} m at 8 m/s");
        // With 2 g it would take 3.3 m at 8 m/s, and with the .7 g of a careful runner 9.3 m.
        Assert.InRange(fast, 3.3f, 9.3f);
        Assert.True(fast > slow * 2);
    }

    // In matches, whatever happens to them: nobody is pushed over the grass harder than with twice his weight.
    [Fact]
    public void NoOneEverPushesHarderThanABodyCan()
    {
        float most = 0;
        for (uint seed = 1; seed < 7; seed++)
        {
            // Every second match with men who are 99 at everything.
            var m = seed % 2 == 0 ? new Match(seed) : new Match(seed, Lineup.Of(0).Rated(99), Lineup.Of(1).Rated(99));
            var before = new V[22];
            for (int t = 0; t < 6000; t++)
            {
                for (int i = 0; i < 22; i++) before[i] = m.Players[i].Velocity;
                m.Step();
                if (m.State != Phase.Play) continue;
                foreach (var p in m.Players)
                {
                    bool free = m.Tick - p.KickStrike > 1 && !p.Tricking(m.Tick) && p.Slide == 0 && !p.Grounded(m.Tick) && m.Tick - p.StumbleTick > 60 && m.Tick - p.LungeTick > 60 && m.Tick - p.DiveTick > 200 && p.Brace == 0;
                    if (!free) continue;
                    most = Math.Max(most, (p.Velocity - before[p.Id]).Length() / Dt);
                }
            }
        }
        log.WriteLine($"hardest push in open play {most / G:F2} g");
        Assert.InRange(most, 6, 2 * G);
    }
}