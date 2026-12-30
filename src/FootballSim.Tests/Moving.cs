using System.Reflection;
using V = System.Numerics.Vector2;

namespace FootballSim.Tests;

// Nobody and no ball gets anywhere except by moving. Where something in the way of a rule would be easier to solve by putting a man in his place, the match would be a lie for that
// moment, and whoever watches sees it. Only while the picture cuts away do men stand somewhere else from one tick to the next: at a kick-off, at penalties and for a substitute.
public class Moving(ITestOutputHelper log)
{
    // Nobody runs as fast as this, and no keeper pushes himself off as fast, in metres a tick.
    private const float Step = 12 * MathGame.Dt, Shot = 60 * MathGame.Dt;

    [Fact]
    public void NobodyAndNoBallIsEverPutSomewhere()
    {
        const int matches = 80;
        var wrong = Enumerable.Range(1, matches).AsParallel().AsOrdered().SelectMany(Jumps).ToArray();
        Assert.True(wrong.Length == 0, $"{wrong.Length} in {matches} matches: {string.Join("; ", wrong.Take(20))}");
    }

    private static List<string> Jumps(int seed)
    {
        var m = new Match((uint)seed * 7919, Lineup.Of(seed % 4), Lineup.Of((seed / 4 + seed + 1) % 4), 180, knockout: seed % 4 == 0);
        var found = new List<string>();
        var stood = new V[22];
        // In every second match somebody presses whatever he likes, which leads to places where the computer never gets.
        var dice = new Random(seed);
        Command held = default;
        while (m.State != Phase.Finished)
        {
            for (int i = 0; i < 22; i++) stood[i] = m.Players[i].P;
            var (ball, before, carrier) = (m.Ball, m.State, m.Carrier);
            m.Step(seed % 2 == 0 ? Scenes.Hands(dice, ref held) : null);
            void Wrong(string what) => found.Add($"match {seed}, tick {m.Tick}, {before} to {m.State}: {what}");
            bool cut = m.State is Phase.KickOff or Phase.Penalty or Phase.Shootout or Phase.Interval or Phase.Finished || before is Phase.Penalty or Phase.Shootout;
            if (cut) continue;
            foreach (var p in m.Players)
                if (V.Distance(p.P, stood[p.Id]) > Step && !Fresh(p)) Wrong($"{p.Id} ({p.Place}) gets from {stood[p.Id]} to {p.P}");
            if (before != Phase.Play || m.State != Phase.Play) continue;
            if (V.Distance(m.Ball.P, ball.P) > Shot) Wrong($"the ball gets from {ball.P} to {m.Ball.P}");
            float near = m.Players.Where(p => !p.SentOff).Min(p => V.Distance(p.P, m.Ball.P));
            // The posts and the netting turn it as well.
            if (V.Distance(m.Ball.Velocity, ball.Velocity) > .6f && near > 2.2f && MathF.Abs(m.Ball.Lift - ball.Lift) < .3f && MathF.Abs(m.Ball.P.X) < MathGame.End - .5f)
                Wrong($"the ball turns with the nearest man {near:F1} m away");
            if (m.Carrier >= 0 && m.Carrier != carrier && V.Distance(m.Players[m.Carrier].P, m.Ball.P) is > 1.6f and var far) Wrong($"{m.Carrier} has the ball from {far:F1} m away");
        }
        return found;
    }

    // The ball has come to lie where no man gets to. Nobody is put in place for that: after a while he takes one of the balls beside the pitch.
    [Fact]
    public void ATakerWhoCannotGetAtTheBallTakesAnotherOne()
    {
        var m = Scenes.UnderWay();
        Scenes.Invoke(m, "Restart", Phase.Throw, 0, new V(20, MathGame.Side));
        void Set(string field, object value) => typeof(Match).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(m, value);
        Set("stray", new Ball { P = new V(24, 45), H = MathGame.R });
        Set("wanted", true);
        int ticks = 0;
        for (; m.State != Phase.Play && ticks < 4000; ticks++)
        {
            var stood = m.Players.Select(p => p.P).ToArray();
            m.Step();
            foreach (var p in m.Players.Where(p => !Fresh(p))) Assert.True(V.Distance(p.P, stood[p.Id]) <= Step, $"{p.Id} gets from {stood[p.Id]} to {p.P}");
        }
        log.WriteLine($"he throws after {ticks / 120} s");
        Assert.Equal(Phase.Play, m.State);
        Assert.InRange(ticks, 1200, 3000);
        Assert.True(m.Players[m.Last].Holding && V.Distance(m.Ball.P, m.Players[m.Last].P) < .7f && V.Distance(m.Ball.P, new V(20, MathGame.Side)) < 1.5f, $"the ball is at {m.Ball.P}");
    }

    // Somebody who has just come on, over the halfway line at the side of the benches.
    private static bool Fresh(Player p) => V.Distance(p.P, new V(0, -33)) < 8;
}
