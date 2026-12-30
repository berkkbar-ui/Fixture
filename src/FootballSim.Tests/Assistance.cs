using static FootballSim.Tests.Scenes;
using V = System.Numerics.Vector2;

namespace FootballSim.Tests;

// The help with passes, in some thousand moments of real matches that somebody with the eight directions of a keyboard plays on (tools/Lab/Passes.cs). Two classes take a part of the
// passes each, so that two machines can share the work: the dice are the same as if one played them all.
public abstract class Helped
{
    private protected readonly ITestOutputHelper log;
    private readonly Lazy<Passes.Result[]> played;

    private protected Helped(ITestOutputHelper log, Lazy<Passes.Result[]> played) => (this.log, this.played) = (log, played);

    // Which passes each of the two looks at.
    private protected static Lazy<Passes.Result[]> Play(bool open) => new(() => Passes.Measure(192, 0, (what, kind) => what == "open" ? open : !open && kind != "pass"));

    private protected Passes.Result[] Some(string what, string kind)
    {
        Passes.Result[] some = [.. played.Value.Where(r => r.Case == what && r.Kind == kind)];
        log.WriteLine($"{what} {kind}: {some.Length} passes, his {Share(some, r => r.End == Passes.End.Him)} %, an opponent's {Share(some, r => r.End == Passes.End.Opponent)} %");
        return some;
    }

    // The part of them, in percent, of which something is true, with the matches they come from as witnesses.
    private protected static Proof Share(IEnumerable<Passes.Result> some, Func<Passes.Result, bool> what) =>
        Proof.Share(some.GroupBy(r => r.Match).Select(m => ((double)m.Count(what), (double)m.Count())));

    private protected static Proof Mean(IEnumerable<Passes.Result> some, Func<Passes.Result, double> what) =>
        Proof.Ratio(some.GroupBy(r => r.Match).Select(m => (m.Sum(what), (double)m.Count())));
}

// What the help does not do: make room, or find a man for a ball that is pointed at nobody.
public class AssistanceLimits(ITestOutputHelper output) : Helped(output, played)
{
    private static readonly Lazy<Passes.Result[]> played = Play(open: false);

    [Theory]
    [InlineData("through", 46)]
    [InlineData("chipped", 46)]
    [InlineData("loft", 43)]
    public void WhatIsPointedAtNobodyFails(string kind, double his) =>
        Share(Some("wide", kind), r => r.End == Passes.End.Him).Below(his, "a ball that is pointed at nobody finds somebody all the same");

    [Theory]
    [InlineData("marked", "through", 40)]
    [InlineData("marked", "chipped", 32)]
    [InlineData("marked", "loft", 25)]
    [InlineData("blocked", "through", 43)]
    public void HelpMakesNoRoomWhereThereIsNone(string what, string kind, double his) =>
        Share(Some(what, kind), r => r.End == Passes.End.Him).Below(his, "a man who is marked, or behind an opponent, gets it");
}

// What it does.
public class Assistance(ITestOutputHelper output) : Helped(output, played)
{
    private static readonly Lazy<Passes.Result[]> played = Play(open: true);

    // The man who is lit up gets a pass to his feet nearly always. Balls into space and into the air are won or lost by who gets there first, and defenders are as quick as attackers.
    [Theory]
    [InlineData("pass", 10, 88)]
    [InlineData("through", 25, 68)]
    [InlineData("chipped", 35, 48)]
    [InlineData("loft", 20, 72)]
    public void AnOpenManGetsWhatIsPointedRoughlyAtHim(string kind, double lost, double his)
    {
        var some = Some("open", kind);
        var meant = Share(some.Where(r => r.Chosen), r => r.End == Passes.End.Him);
        log.WriteLine($"of those meant for him he gets {meant} %");
        Share(some, r => r.End == Passes.End.Opponent).Below(lost, "goes to the other side");
        meant.Above(his, "he gets what is meant for him");
    }

    [Theory]
    [InlineData("through", 9, 78)]
    [InlineData("loft", 9, 84)]
    public void WhatArrivesIsNoHarderToControl(string kind, double speed, double kept)
    {
        var his = Some("open", kind).Where(r => r.End == Passes.End.Him).ToArray();
        var (pace, fast, away, stays) = (Mean(his, r => r.Speed), Share(his, r => r.Speed > 12), Mean(his, r => r.Away), Share(his, r => r.Kept));
        log.WriteLine($"{pace} m/s, {fast} % fast, {away} m off him, kept {stays} %");
        Proof.Each(
            () => pace.Below(speed, "metres a second as he takes it"),
            () => fast.Below(3, "come like a shot"),
            () => away.Below(.62, "metres off him after his first touch"),
            () => stays.Above(kept, "is kept"));
    }

    [Theory]
    [InlineData(Act.Pass)]
    [InlineData(Act.Through)]
    [InlineData(Act.Loft)]
    public void TheMarkOnTheScreenIsTheManWhoGetsIt(Act act)
    {
        foreach (var mate in Mates)
        {
            var m = Carrier(11, V.Zero);
            var stick = V.Normalize(mate);
            int marked = m.PreviewTarget(9, stick, .4f, Assist.Assisted, act);
            for (int i = 0; i < 60 && m.Receiver < 0; i++) m.Step(new Command { Action = i == 0 ? act : Act.None, Power = .4f, Move = stick }, new Command());
            Assert.Equal(marked, m.Receiver);
        }
    }
}
