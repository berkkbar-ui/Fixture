namespace FootballSim.Tests;

// What the computer does about somebody who has the ball and stands still, and about passes that it could reach (tools/Lab/Feel.cs).
public class Pressing(ITestOutputHelper log)
{
    // Before: World Class challenged him within two seconds in 30 % of cases and let him keep the ball for half a minute in 40 %, 76 % if he shielded it.
    [Theory]
    [InlineData(1, false, 60, 6)]
    [InlineData(2, false, 75, 3)]
    [InlineData(3, false, 80, 3)]
    [InlineData(3, true, 68, 6)]
    public void WhoStandsStillIsChallengedAndLosesTheBall(int level, bool shield, double challenged, double kept)
    {
        // Nobody covers more than some eight metres in two seconds from a trot, so this is about men who have an opponent as near as that. From behind he goes round
        // the man first instead of through him, which takes another half second.
        var all = Feel.Stand(level, shield, 12).Where(r => r.Space < 8).ToArray();
        double soon = 100.0 * all.Count(r => r.Challenged <= 2.5) / all.Length, still = 100.0 * all.Count(r => r.Lost > 30) / all.Length;
        log.WriteLine($"level {level}, {(shield ? "shielding" : "doing nothing")}: {all.Length} times, challenged within 2.5 s {soon:F0} %, still on the ball after 30 s {still:F0} %");
        Assert.True(soon >= challenged, "he is left alone");
        Assert.True(still <= kept, "he keeps the ball for ever");
    }

    // Before: 43 % for a beginner, 38 % for a professional and 37 % at World Class, so the better the level the less they read.
    [Fact]
    public void WhatADefenderCanReachHeOftenTakesAndTheBetterTheLevelTheMore()
    {
        double Taken(int level)
        {
            var some = Feel.Passed(level, 24).Where(p => p.Reachable).ToArray();
            double share = 100.0 * some.Count(p => p.Taken) / some.Length;
            log.WriteLine($"level {level}: {share:F0} % of {some.Length} passes that a defender could get to first");
            return share;
        }
        double beginner = Taken(0), professional = Taken(2), best = Taken(3);
        Assert.True(professional >= 40 && best >= 48, "a pass that can be reached is let through");
        Assert.True(best > beginner + 12, "the level does not show");
    }

    // Everybody else settles the ball first.
    [Fact]
    public void WhoIsPlayedToForTheSakeOfAThirdManPlaysOnAtOnce()
    {
        (int Seen, double Usual, double Relayed) Watch(int level)
        {
            var times = Enumerable.Range(0, 16).AsParallel().Select(i =>
            {
                var m = new Match((uint)(i * 13 + 3), knockout: false) { Level = { [0] = level, [1] = level } };
                List<double> usual = [], relayed = [];
                int seen = 0, on = -1, played = -1, since = 0;
                bool relay = false;
                for (; m.State != Phase.Finished; m.Step())
                {
                    int all = m.Teams[0].Relays + m.Teams[1].Relays;
                    if (m.Carrier < 0) on = played = -1;
                    else if (m.Carrier != on && m.Carrier != played) { (on, since, relay) = (m.Carrier, m.Tick, all > seen); seen = all; }
                    else if (on >= 0 && m.Carrier == on && m.Players[on].Kicking(m.Tick)) { (relay ? relayed : usual).Add((m.Tick - since) * MathGame.Dt); (on, played) = (-1, on); }
                }
                return (seen, usual, relayed);
            }).ToArray();
            double Middle(IEnumerable<double> some) => some.Order().ToArray() is { Length: > 0 } a ? a[a.Length / 2] : 0;
            return (times.Sum(t => t.seen), Middle(times.SelectMany(t => t.usual)), Middle(times.SelectMany(t => t.relayed)));
        }
        var best = Watch(3);
        log.WriteLine($"World Class: {best.Seen / 16.0:F1} a match, the ball is played on after {best.Relayed:F2} s, otherwise after {best.Usual:F2} s");
        Assert.Equal(0, Watch(0).Seen);
        Assert.InRange(best.Seen / 16.0, 4, 40);
        Assert.True(best.Relayed < .85 * best.Usual, "he settles the ball although he knew what comes next");
    }
}
