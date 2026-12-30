namespace FootballSim.Tests;

// Whole matches between computer teams, at the half lengths the menu offers: scoring, variety, shape and difficulty. That they are fair to both sides is proved in Fairness.
public class Realism(ITestOutputHelper log)
{
    private sealed record Result(Match Match, double Depth, double Width, double OffBall);

    private static readonly int[] Lengths = [180, 240, 300, 360];

    // A hundred and sixty matches of each length, played once for all tests that look at them.
    private static readonly Lazy<Result[][]> Season = new(() =>
        Lengths.Select((half, k) => Enumerable.Range(0, 160).AsParallel().AsOrdered().Select(i =>
            Play(new Match((uint)(i * 97 + 5 + k), Lineup.Of(i % 4), Lineup.Of((i / 4 + i) % 4), half, false))).ToArray()).ToArray());

    private static Result Play(Match m)
    {
        double depth = 0, width = 0, offBall = 0;
        int samples = 0;
        while (m.State != Phase.Finished)
        {
            m.Step();
            if (m.Tick % 120 != 0 || m.State != Phase.Play) continue;
            for (int t = 0; t < 2; t++)
            {
                var field = m.Players.Where(p => p.Team == t && !p.Keeper && !p.SentOff).ToArray();
                depth += field.Max(p => p.P.X) - field.Min(p => p.P.X);
                width += field.Max(p => p.P.Y) - field.Min(p => p.P.Y);
                offBall += field.Where(p => p.Id != m.Carrier).Average(p => p.Velocity.Length());
                samples++;
            }
        }
        return new Result(m, depth / samples, width / samples, offBall / samples);
    }

    private static int Goals(Match m) => m.Teams[0].Goals + m.Teams[1].Goals;

    // A match of twice five minutes brings as many goals as a real one, 2.8 in the big leagues of Europe, and every other length as many for each minute: 1.7, 2.2, 2.8 and 3.4. Up to
    // 0.5.1 the aim was one goal in six and a quarter minutes, .94 at the shortest length, and half of those matches ended without any. All matches together say how many it is, give
    // or take one in twelve, which no single length could. Each length by itself then has to agree with that.
    [Fact]
    public void GoalsGrowWithTheLengthOfTheHalves()
    {
        double Minutes(int k) => Lengths[k] / 30.0;
        var limits = new List<Action>();
        for (int k = 0; k < 4; k++)
        {
            var goals = Season.Value[k].Select(r => Goals(r.Match)).ToArray();
            var rate = Proof.Mean(goals.Select(g => g / Minutes(k)));
            log.WriteLine($"2 x {Lengths[k] / 60} minutes: {goals.Average():F2} goals, {rate} a minute, {Season.Value[k].Average(r => r.Match.Teams.Sum(t => t.Shots)):F1} shots, " +
                $"xG {Season.Value[k].Average(r => r.Match.Teams.Sum(t => t.Xg)):F2}, most {goals.Max()}, goalless {goals.Count(g => g == 0)}");
            int minutes = Lengths[k] / 60;
            limits.Add(() => Assert.True(rate.Low < Aim && rate.High > Aim, $"halves of {minutes} minutes do not bring the goals of the others: {rate} a minute"));
            limits.Add(() => Assert.True(goals.Max() <= 10, "absurd scoreline"));
        }
        var all = Proof.Ratio(Enumerable.Range(0, 4).SelectMany(k => Season.Value[k].Select(r => ((double)Goals(r.Match), Minutes(k)))));
        log.WriteLine($"together {all.Value:F4} +- {all.High - all.Value:F4} goals a minute");
        Proof.Each([.. limits, () => all.Within(.85 * Aim, 1.15 * Aim, "goals a minute")]);
    }

    private const double Aim = .28;

    // The value that is put on a chance is what comes of it: as many goals as the chances were worth, in all of them and from near and far.
    [Fact]
    public void TheWorthOfChancesIsWhatTheyBring()
    {
        var teams = Season.Value.SelectMany(r => r).SelectMany(r => r.Match.Teams).ToArray();
        var worth = Proof.Ratio(teams.Select(t => ((double)t.Goals, (double)t.Xg)));
        log.WriteLine($"{worth} goals for each that the chances were worth");
        worth.Within(.85, 1.15, "goals for each that the chances were worth");
    }

    [Fact]
    public void AttacksUseTheWholeGame()
    {
        var all = Season.Value.SelectMany(r => r).ToArray();
        var teams = all.SelectMany(r => r.Match.Teams).ToArray();
        double Each(Func<Stats, double> what) => teams.Sum(what) / all.Length;
        Proof Of(Func<Stats, double> some, Func<Stats, double> of) => Proof.Share(teams.Select(t => (some(t), of(t))));
        Proof box = Of(t => t.ShotsInBox, t => t.Shots), far = Of(t => t.LongShots, t => t.Shots), pass = Of(t => t.Completed, t => t.Attempts), target = Of(t => t.ShotsOnTarget, t => t.Shots);
        Proof slid = Of(t => t.SlidesWon, t => t.Slides), stood = Of(t => t.StandingWon, t => t.StandingTackles), booked = Of(t => t.Cards, t => t.Fouls);
        log.WriteLine($"a match: shots {Each(t => t.Shots):F1}, in the box {box} %, beyond 20 m {far} %, on target {target} %, passes {pass} %, crosses {Each(t => t.Crosses):F1}, through balls {Each(t => t.Throughs):F1}, " +
            $"runs {Each(t => t.Runs):F0}, slides won {slid} % of {Each(t => t.Slides):F1}, standing tackles won {stood} % of {Each(t => t.StandingTackles):F1}, fouls {Each(t => t.Fouls):F1}, {booked} % booked; " +
            $"depth {all.Average(r => r.Depth):F1} m, width {all.Average(r => r.Width):F1} m, off the ball {all.Average(r => r.OffBall):F2} m/s");
        // Real football, with its sources in docs/realism.md: 68 % of shots from inside the area, 79 to 84 % of passes arrive, and about every sixth foul is booked.
        Proof.Each(
            () => box.Within(60, 76, "of shots are from inside the area"),
            () => far.Within(10, 45, "of shots are from beyond 20 m"),
            () => pass.Within(78, 87, "of passes arrive"),
            () => booked.Within(8, 32, "of fouls are booked"),
            () => Assert.True(Each(t => t.Crosses) >= 2 && Each(t => t.Throughs) >= 2 && Each(t => t.Runs) >= 40, "variety"),
            // A slide is timed to reach the ball; a standing tackle is a duel that goes either way.
            () => Assert.True(Each(t => t.Slides) >= .5, "slides"),
            () => slid.Above(38, "of slides reach the ball"),
            () => stood.Within(40, 70, "of standing tackles are won"),
            () => Assert.InRange(all.Average(r => r.Depth), 22, 50),
            () => Assert.InRange(all.Average(r => r.Width), 38, 62),
            () => Assert.InRange(all.Average(r => r.OffBall), 1, 5));
    }

    // No formation may be the only right one: each of the six meets each other one, and none gets much more than its share of the chances. Chances and not goals, because
    // goals are so few that luck would hide a great deal.
    [Fact]
    public void NoFormationBreaksTheGame()
    {
        var pairs = (from a in Enum.GetValues<Shape>() from b in Enum.GetValues<Shape>() where a < b select (a, b)).ToArray();
        const int each = 48;
        var games = Enumerable.Range(0, pairs.Length * each).AsParallel().AsOrdered().Select(i =>
        {
            var (a, b) = pairs[i / each];
            var m = new Match((uint)(i * 61 + 3), a, b, 240, false);
            while (m.State != Phase.Finished) m.Step();
            return (a, b, One: (double)m.Teams[0].Xg, Other: (double)m.Teams[1].Xg);
        }).ToArray();
        var shares = Enum.GetValues<Shape>().Select(s => (Shape: s, Share: Proof.Share(games.Where(g => g.a == s || g.b == s).Select(g => (g.a == s ? g.One : g.Other, g.One + g.Other))))).ToArray();
        foreach (var (shape, share) in shares) log.WriteLine($"{shape}: {share} % of the chances in {(pairs.Length * 2 / 6) * each} matches");
        Assert.All(shares, s => s.Share.Within(40, 60, $"of the chances for {s.Shape}"));
    }

    [Fact]
    public void HigherDifficultyBeatsLower()
    {
        // Every level beats the one below it, and two levels apart it shows clearly.
        // The best two are the nearest to each other, so that it takes more matches to tell them apart. With 80 for the others the interval of 2 against 1 was as wide as the difference
        // itself (.22 +- .22 in 0.6.0), and luck decided.
        var limits = new List<Action>();
        foreach (var (high, low, edge) in new[] { (1, 0, 1), (2, 1, 1), (3, 2, 1), (2, 0, 1.25), (3, 1, 1.25), (3, 0, 2) })
        {
            var games = Enumerable.Range(0, low == 2 ? 240 : 160).AsParallel().Select(i =>
                Play(new Match((uint)(i * 131 + 9), halfSeconds: 360, knockout: false) { Level = { [i % 2] = high, [1 - i % 2] = low } }).Match).ToArray();
            Stats Of(Match m, int level) => m.Teams[m.Level[0] == level ? 0 : 1];
            var over = Proof.Excess([.. games.Select(m => ((double)Of(m, high).Xg, 1.0))], edge, [.. games.Select(m => ((double)Of(m, low).Xg, 1.0))]);
            log.WriteLine($"level {high} against {low}: goals {games.Sum(m => Of(m, high).Goals)} - {games.Sum(m => Of(m, low).Goals)}, chances worth {games.Average(m => Of(m, high).Xg):F2} - {games.Average(m => Of(m, low).Xg):F2} a match");
            limits.Add(() => over.Above(0, $"level {high} against {low}: what its chances are worth over {edge} times the other's"));
        }
        Proof.Each([.. limits]);
    }
}
