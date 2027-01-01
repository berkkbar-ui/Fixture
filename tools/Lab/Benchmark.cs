using FootballSim;

// 0..47 for investigation, 48..143 for independent validation. Count time in play
// including the two ends of the match. Compare the entire sequence of changes.
internal static class Benchmark
{
    public static void Run(int first, int count)
    {
        Console.WriteLine("i,seed,home,away,hg,ag,hs,as,ht,at,hsv,asv,xg,droughtTicks,same,homeSubs,awaySubs,checksum");
        foreach (string row in Enumerable.Range(first, count).AsParallel().AsOrdered().Select(Play))
            Console.WriteLine(row);
    }

    private static string Play(int i)
    {
        int home = i % 4, away = (home + 1 + i / 4 % 3) % 4, seed = 1 + 97 * i;
        var m = new MatchSetup((uint)seed, Lineup.Of(home), Lineup.Of(away), 180, false, 2, 2).Kickoff();
        List<int>[] changes = [[], []];
        m.Happened += e => { if (e.Kind == Moment.Change) changes[e.Player / 11].Add(e.Tick); };
        var x = m.Teams[0];
        var y = m.Teams[1];
        int shots = 0, longest = 0, gap = 0;
        while (m.State != Phase.Finished)
        {
            m.Step();
            if (m.State == Phase.Play) gap++;
            if (shots != x.Shots + y.Shots) (shots, gap) = (x.Shots + y.Shots, 0);
            longest = Math.Max(longest, gap);
        }
        return FormattableString.Invariant($"{i},{seed},{home},{away},{x.Goals},{y.Goals},{x.Shots},{y.Shots},{x.ShotsOnTarget},{y.ShotsOnTarget},{x.Saves},{y.Saves},{x.Xg + y.Xg:F3},{longest},{changes[0].SequenceEqual(changes[1])},{string.Join(' ', changes[0])},{string.Join(' ', changes[1])},{m.Checksum():x8}");
    }
}
