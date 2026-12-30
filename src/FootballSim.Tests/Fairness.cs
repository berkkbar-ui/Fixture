namespace FootballSim.Tests;

// Nobody has an advantage from where he stands on the team sheet or from the end that he plays towards. This is proved and not measured: the same dice are thrown in two
// matches in which only that is different, and every tick of the one has to be the mirror image of the other, to the last bit. No sample is large enough to show as much.
public class Fairness(ITestOutputHelper log)
{
    // Two matches from the kick-off of extra time on, where the clock says the same to the coaches in both halves. swap: the clubs change places on the team sheet, and
    // everybody stands where he stood. turn: each club keeps its place and plays towards the other end, and the pitch is turned by half a circle.
    private static (Match One, Match Other) Pair(uint seed, bool swap, int a, int b)
    {
        // The halves of extra time last a third of this.
        const int half = 900;
        Match Begin(Lineup home, Lineup away, int period, int first)
        {
            var m = new Match(seed, home, away, half) { Period = period };
            Scenes.Invoke(m, "Kickoff", first);
            return m;
        }
        var one = Begin(Lineup.Of(a), Lineup.Of(b), 2, 0);
        return (one, swap ? Begin(Lineup.Of(b), Lineup.Of(a), 3, 1) : Begin(Lineup.Of(a), Lineup.Of(b), 3, 0));
    }

    // What is different between the two, or null.
    private static string? Apart(Match one, Match other, bool swap)
    {
        int Id(int id) => id < 0 || !swap ? id : (id + 11) % 22;
        float turn = swap ? 1 : -1;
        if (one.State != other.State) return $"{one.State} and {other.State}";
        if (Id(one.Carrier) != other.Carrier) return $"the ball is with {one.Carrier} and with {Id(other.Carrier)}";
        if (one.Ball.P != other.Ball.P * turn || one.Ball.H != other.Ball.H) return $"the ball is at {one.Ball.P} and at {other.Ball.P * turn}";
        for (int i = 0; i < 22; i++)
        {
            Player p = one.Players[i], q = other.Players[Id(i)];
            if (p.P != q.P * turn) return $"{i} ({p.Place}) stands at {p.P} and at {q.P * turn}";
            if (p.Target != q.Target * turn) return $"{i} ({p.Place}) is on his way to {p.Target} and to {q.Target * turn}";
        }
        return null;
    }

    // The benches and the boards stand on one side of the pitch only, so a ball that has gone into touch comes back at another moment, and a man
    // who comes on does so from the same side of the picture in both. There the comparison of the two ends stops. (Pair 122 found the second one: number 18 came on at the halfway line, 33 m to the same side.)
    [Theory]
    [InlineData(true, 24)]
    [InlineData(false, 160)]
    public void TheSameDiceGiveTheMirroredMatch(bool swap, int pairs)
    {
        var all = Enumerable.Range(1, pairs).AsParallel().AsOrdered().Select(seed =>
        {
            var (one, other) = Pair((uint)seed * 7919, swap, seed % 4, (seed / 4 + seed) % 4);
            int start = one.Tick, dead = 0;
            string? apart = null;
            bool changed = false;
            one.Happened += e => changed |= e.Kind == Moment.Change;
            var before = one.State;
            while (apart == null)
            {
                one.Step();
                other.Step();
                // What follows the end of this half is another thing in each of the two.
                if (one.State == Phase.Interval || !swap && (changed || one.State == Phase.Throw)) break;
                apart = Apart(one, other, swap);
                if (one.State != before && one.State is not Phase.Play) dead |= 1 << (int)one.State;
                before = one.State;
            }
            return (Seed: seed, Ticks: one.Tick - start, Dead: dead, Apart: apart);
        }).ToArray();
        log.WriteLine($"{pairs} pairs, {all.Sum(p => p.Ticks) * MathGame.Dt / 60:F0} minutes, the same to the last bit but for {all.Count(p => p.Apart != null)}");
        foreach (var p in all.Where(p => p.Apart != null)) log.WriteLine($"  {p.Seed}, after {p.Ticks} ticks: {p.Apart}");
        Assert.DoesNotContain(all, p => p.Apart != null);
        // It would prove little if nothing had happened in them.
        int seen = all.Aggregate(0, (sum, p) => sum | p.Dead);
        Assert.All([Phase.Goal, Phase.Corner, Phase.GoalKick, Phase.FreeKick, Phase.Stopped], kind => Assert.True((seen >> (int)kind & 1) != 0, $"no {kind} in any of them"));
    }
}
