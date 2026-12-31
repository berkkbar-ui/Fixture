using V = System.Numerics.Vector2;

namespace FootballSim.Tests;

// The practice pitch: a man, two team-mates, a goalkeeper and as many balls as he wants.
public class Practices
{
    private static Match Pitch(uint seed = 5)
    {
        var m = new Match(seed, Lineup.Of(0), Lineup.Of(1), 180, false);
        m.Train();
        return m;
    }

    [Fact]
    public void ABallLiesAtYourFeetAndNobodyIsInTheWay()
    {
        for (uint seed = 1; seed <= 20; seed++)
        {
            var m = Pitch(seed);
            Assert.Equal((Phase.Play, 9, 9), (m.State, m.Carrier, m.Selected[0]));
            Assert.Equal([7, 9, 10, 11], m.Players.Where(p => !p.SentOff).Select(p => p.Id));
            Assert.True(V.Distance(m.Players[9].P, m.Ball.P) < .7f);
            Assert.InRange(MathGame.End - m.Ball.P.X * m.Direction(0), 24, 36);
        }
    }

    // Whatever somebody presses: no whistle, no clock, nobody tires, and no ball is ever gone for long.
    [Fact]
    public void NothingEndsIt()
    {
        Enumerable.Range(1, 12).AsParallel().ForAll(seed =>
        {
            var m = Pitch((uint)seed);
            var dice = new Random(seed);
            Command held = default;
            var told = new List<Moment>();
            m.Happened += e => told.Add(e.Kind);
            int away = 0, balls = 0, laid = m.Laid;
            for (int i = 0; i < 120 * 180; i++)
            {
                m.Step(Scenes.Hands(dice, ref held) with { Skip = seed % 3 == 0 && dice.Next(400) == 0 });
                Assert.True(m.State is Phase.Play or Phase.Goal, $"seed {seed}, tick {m.Tick}: {m.State}");
                Assert.True(float.IsFinite(m.Ball.P.X + m.Ball.P.Y + m.Ball.H) && m.Players.All(p => float.IsFinite(p.P.X + p.P.Y)));
                Assert.Equal((0, 4), (m.Clock, m.Players.Count(p => !p.SentOff)));
                Assert.InRange(m.Selected[0], 7, 10);
                if (m.Laid != laid) { balls++; laid = m.Laid; }
                away = m.State == Phase.Play && (Math.Abs(m.Ball.P.X) > MathGame.End + 1 || Math.Abs(m.Ball.P.Y) > MathGame.Side + 1) ? away + 1 : 0;
                Assert.True(away < 90, $"seed {seed}, tick {m.Tick}: the ball is gone");
            }
            Assert.True(balls > 5, $"only {balls} new balls in three minutes");
            Assert.DoesNotContain(told, k => k is Moment.Foul or Moment.Yellow or Moment.Red or Moment.Offside or Moment.Penalty or Moment.FullTime);
        });
    }

    [Fact]
    public void AGoalCountsAndTheNextBallComes()
    {
        var m = Pitch();
        m.Players[11].P = new V(0, 30);
        m.GiveBall(-1);
        (m.Last, m.Ball) = (9, new Ball { P = new V(m.Direction(0) * 51, 0), H = .3f, Velocity = new V(m.Direction(0) * 22, 0) });
        for (int i = 0; i < 30 && m.State == Phase.Play; i++) m.Step(new Command());
        Assert.Equal((Phase.Goal, 1), (m.State, m.Teams[0].Goals));
        int ticks = 0;
        for (; m.State == Phase.Goal && ticks < 1000; ticks++) m.Step(new Command());
        Assert.InRange(ticks, 120, 400);
        Assert.Equal((Phase.Play, 9), (m.State, m.Carrier));
    }

    // The celebration may be cut short in any tick, by a button or because nobody is at the controls for a moment, when a gamepad is pulled out and put back in. A match would go on with a kick-off by the other
    // side, which has nobody here but its keeper.
    [Fact]
    public void ACelebrationCutShortGivesTheNextBall()
    {
        for (uint seed = 1; seed <= 4; seed++)
            for (int wait = 0; wait < 300; wait += 7)
            {
                var m = Pitch(seed);
                m.Players[11].P = new V(0, 30);
                m.GiveBall(-1);
                (m.Last, m.Ball) = (9, new Ball { P = new V(m.Direction(0) * 51, 0), H = .3f, Velocity = new V(m.Direction(0) * 22, 0) });
                for (int i = 0; i < 30 && m.State == Phase.Play; i++) m.Step(new Command());
                for (int i = 0; i < wait; i++) m.Step(new Command());
                bool pulled = wait % 2 == 0;
                for (int i = 0; i < 700; i++) m.Step(pulled ? i < 3 ? null : new Command() : new Command { Skip = i % 9 == 0, Action = i % 9 == 4 ? Act.Pass : Act.None });
                Assert.True(m.State == Phase.Play || !pulled, $"seed {seed}, after {wait} ticks: no other ball");
                Assert.True(m.State is Phase.Play or Phase.Goal, $"seed {seed}, after {wait} ticks: {m.State}");
            }
    }

    // One press is enough at any time, also while a goal is celebrated.
    [Fact]
    public void AnotherBallIsOnePressAway()
    {
        var m = Pitch();
        for (int i = 0; i < 200; i++) m.Step(new Command { Move = V.UnitY, Sprint = true });
        int before = m.Laid;
        m.Step(new Command { Skip = true });
        Assert.True(m.Laid > before && m.Carrier == 9);
    }

    [Fact]
    public void TheKeeperGivesItBack()
    {
        var m = Pitch();
        m.GiveBall(11);
        m.Ball = m.Ball with { P = m.Players[11].P };
        m.Players[11].Holding = true;
        int before = m.Laid;
        for (int i = 0; i < 240 && m.Laid == before; i++) m.Step(new Command());
        Assert.True(m.Laid > before, "the keeper keeps the ball");
    }
}
