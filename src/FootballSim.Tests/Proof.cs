namespace FootballSim.Tests;

// What a sample proves. Whatever is counted in matches wobbles by chance, so a figure that has just got inside its limits says little: with other dice it lies outside. Here a limit
// holds only if it holds for everything that chance leaves possible around the figure. A test that has seen too little fails like one that has seen something wrong, and the two say
// so in different words. That makes a limit stricter without moving it, and it takes away what makes tests worthless: trying until a figure happens to fit.
public readonly record struct Proof(double Value, double Error)
{
    // In standard errors: of a hundred samples one lies further off than this, to one side or the other.
    private const double Far = 2.58;
    public double Low => Value - Far * Error;
    public double High => Value + Far * Error;

    // The mean of things that know nothing of each other: matches, or shots that are each taken in a scene of their own.
    public static Proof Mean(IEnumerable<double> some)
    {
        double[] all = [.. some];
        double mean = all.Average();
        return new(mean, Math.Sqrt(all.Sum(x => (x - mean) * (x - mean)) / (all.Length - 1) / all.Length));
    }

    public static Proof Share(IEnumerable<bool> some) => Mean(some.Select(b => b ? 100.0 : 0));

    // So many of so many, in percent, counted over matches. What happens in one match hangs together, so it is the matches that are independent and not the passes in them:
    // to take each pass for a witness of its own would make the error look smaller than it is.
    public static Proof Share(IEnumerable<(double Of, double All)> matches) => 100 * Ratio(matches);

    public static Proof Ratio(IEnumerable<(double Of, double All)> matches)
    {
        (double Of, double All)[] all = [.. matches];
        double whole = all.Sum(m => m.All), ratio = all.Sum(m => m.Of) / whole;
        return new(ratio, Math.Sqrt(all.Sum(m => (m.Of - ratio * m.All) * (m.Of - ratio * m.All)) * all.Length / (all.Length - 1)) / whole);
    }

    // How far one ratio lies over so many times another when both were measured with the same dice, witness by witness. What luck does to both alike falls out, so this sees
    // more in the same sample than two errors that are added up.
    public static Proof Excess((double Of, double All)[] one, double times, (double Of, double All)[] other)
    {
        double wholeOne = one.Sum(m => m.All), wholeOther = other.Sum(m => m.All), a = one.Sum(m => m.Of) / wholeOne, b = other.Sum(m => m.Of) / wholeOther;
        double Off(int i) => (one[i].Of - a * one[i].All) / wholeOne - times * (other[i].Of - b * other[i].All) / wholeOther;
        double square = Enumerable.Range(0, one.Length).Sum(i => Off(i) * Off(i));
        return new(a - times * b, one.Length > 1 ? Math.Sqrt(square * one.Length / (one.Length - 1)) : 0);
    }

    public static Proof operator *(double by, Proof a) => new(by * a.Value, Math.Abs(by) * a.Error);
    public static Proof operator -(Proof a, Proof b) => new(a.Value - b.Value, Math.Sqrt(a.Error * a.Error + b.Error * b.Error));
    public static Proof operator /(Proof a, Proof b)
    {
        double ratio = a.Value / b.Value, one = a.Error / a.Value, other = b.Error / b.Value;
        return new(ratio, Math.Abs(ratio) * Math.Sqrt(one * one + other * other));
    }

    public void Within(double low, double high, string what) { Above(low, what); Below(high, what); }

    public void Above(double limit, string what) =>
        Assert.True(Low > limit, $"{what}: {this} has to be above {limit:0.##}. {(Value <= limit ? "It is not." : "It may be, but this does not prove it.")}");

    public void Below(double limit, string what) =>
        Assert.True(High < limit, $"{what}: {this} has to be below {limit:0.##}. {(Value >= limit ? "It is not." : "It may be, but this does not prove it.")}");

    // Looks at every one of several limits, so that the first that does not hold hides none of the others. tools/known.py takes the message apart at " | ".
    public static void Each(params Action[] limits)
    {
        var wrong = new List<string>();
        foreach (var limit in limits)
            try { limit(); }
            catch (Xunit.Sdk.XunitException e) { wrong.Add(e.Message.ReplaceLineEndings(" ")); }
        if (wrong.Count > 0) Assert.Fail(string.Join(" | ", wrong));
    }

    // The figure and how far off it can be.
    public override string ToString() => $"{Value:0.##} +- {Far * Error:0.##}";
}

// The measure itself has to be right, or everything that relies on it is worth nothing.
public class Proofs(ITestOutputHelper log)
{
    // Coins of a known kind: out of a hundred samples about one may leave the true value outside.
    [Fact]
    public void TheTruthLiesInsideNinetyNineTimesInAHundred()
    {
        const int samples = 4000;
        const double truth = .3;
        int outside = 0, clustered = 0, naive = 0;
        for (int i = 0; i < samples; i++)
        {
            var dice = new Random(i);
            var coins = Proof.Share(Enumerable.Range(0, 400).Select(_ => dice.NextDouble() < truth));
            if (coins.Low > 100 * truth || coins.High < 100 * truth) outside++;
            // Matches with ten passes each that mostly go the same way.
            var matches = Enumerable.Range(0, 120).Select(_ => { double mood = dice.NextDouble() < truth ? .8 : .2 * truth / (1 - truth); return ((double)Enumerable.Range(0, 10).Count(_ => dice.NextDouble() < mood), 10.0); }).ToArray();
            double mean = 100 * (truth * .8 + (1 - truth) * .2 * truth / (1 - truth));
            var share = Proof.Share(matches);
            if (share.Low > mean || share.High < mean) clustered++;
            var each = Proof.Share(matches.SelectMany(m => Enumerable.Range(0, 10).Select(k => k < m.Item1)));
            if (each.Low > mean || each.High < mean) naive++;
        }
        log.WriteLine($"the truth lies outside in {100.0 * outside / samples:F1} % of samples of coins and {100.0 * clustered / samples:F1} % of samples of matches; with every pass for itself it would be {100.0 * naive / samples:F1} %");
        Assert.InRange(100.0 * outside / samples, .4, 2);
        Assert.InRange(100.0 * clustered / samples, .4, 2.5);
        Assert.True(naive > 5 * clustered);
    }

    [Fact]
    public void ALimitThatIsMetByLuckIsNotMet()
    {
        var few = Proof.Share(Enumerable.Range(0, 40).Select(i => i % 4 != 0));
        Assert.Equal(75, few.Value, .001);
        Assert.Contains("does not prove it", Record(() => few.Above(70, "x")));
        Assert.Contains("It is not", Record(() => few.Above(80, "x")));
        Proof.Share(Enumerable.Range(0, 4000).Select(i => i % 4 != 0)).Within(72, 78, "x");
    }

    [Fact]
    public void TheFirstLimitThatFailsHidesNoOther()
    {
        var half = Proof.Share(Enumerable.Range(0, 4000).Select(i => i % 2 == 0));
        string said = Record(() => Proof.Each(() => half.Above(60, "one"), () => half.Above(40, "two"), () => half.Below(30, "three")));
        Assert.Equal(["one", "three"], said.Split(" | ").Select(s => s.Split(':')[0]));
        Proof.Each(() => half.Above(40, "two"));
    }

    private static string Record(Action what)
    {
        try { what(); }
        catch (Exception e) { return e.Message; }
        return "";
    }
}
