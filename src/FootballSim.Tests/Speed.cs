namespace FootballSim.Tests;

// What a tick costs that can be measured on any machine alike. Time is left to "tools/Lab -- speed" and to the game's own --cost and --pace.
public class Speed(ITestOutputHelper log)
{
    // Garbage of the match would be collected in the middle of a picture. 0.36 bytes a tick are what goals, whistles and substitutions need.
    [Fact]
    public void AMatchLeavesNoGarbage()
    {
        // The first one fills the tables that are made once.
        Play(1);
        double each = Enumerable.Range(2, 3).Select(seed => Play((uint)seed)).Max();
        log.WriteLine($"{each:F2} bytes a tick at most");
        Assert.InRange(each, 0, 2);
    }

    private static double Play(uint seed)
    {
        var m = new Match(seed, halfSeconds: 180, knockout: false);
        long before = GC.GetAllocatedBytesForCurrentThread();
        while (m.State != Phase.Finished) m.Step();
        return (GC.GetAllocatedBytesForCurrentThread() - before) / (double)m.Tick;
    }
}
