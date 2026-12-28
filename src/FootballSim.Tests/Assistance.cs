using static FootballSim.Tests.Scenes;
using V = System.Numerics.Vector2;

namespace FootballSim.Tests;

// The help with passes, in some thousand moments of real matches that somebody with the eight directions of a keyboard plays on (tools/Lab/Passes.cs).
public class Assistance(ITestOutputHelper log)
{
    // Eight matches hold 529 through balls to an open man, and by chance alone a share of them is off by two points either way. In 24 it is one.
    private static readonly Lazy<Passes.Result[]> played = new(() => Passes.Measure(24, 0));

    private Passes.Result[] Some(string what, string kind)
    {
        Passes.Result[] some = [.. played.Value.Where(r => r.Case == what && r.Kind == kind)];
        log.WriteLine($"{what} {kind}: {some.Length} passes, his {Passes.Share(some, r => r.End == Passes.End.Him):F1} %, an opponent's {Passes.Share(some, r => r.End == Passes.End.Opponent):F1} %");
        return some;
    }

    // The man who is lit up gets a pass to his feet nearly always. Balls into space and into the air are won or lost by who gets there first, and defenders are as quick as attackers.
    [Theory]
    [InlineData("pass", 12, 86)]
    [InlineData("through", 40, 58)]
    [InlineData("chipped", 35, 48)]
    [InlineData("loft", 25, 62)]
    public void AnOpenManGetsWhatIsPointedRoughlyAtHim(string kind, double lost, double his)
    {
        var some = Some("open", kind);
        Assert.True(Passes.Share(some, r => r.End == Passes.End.Opponent) < lost, "too many go to the other side");
        Assert.True(Passes.Share(some.Where(r => r.Chosen), r => r.End == Passes.End.Him) > his, "he should get what is meant for him");
    }

    [Theory]
    [InlineData("through", 30)]
    [InlineData("chipped", 30)]
    [InlineData("loft", 30)]
    public void WhatIsPointedAtNobodyFails(string kind, double his) =>
        Assert.True(Passes.Share(Some("wide", kind), r => r.End == Passes.End.Him) < his, "a ball that is pointed at nobody goes where it is pointed");

    [Theory]
    [InlineData("marked", "through", 40)]
    [InlineData("marked", "chipped", 32)]
    [InlineData("marked", "loft", 25)]
    [InlineData("blocked", "through", 43)]
    public void HelpMakesNoRoomWhereThereIsNone(string what, string kind, double his) =>
        Assert.True(Passes.Share(Some(what, kind), r => r.End == Passes.End.Him) < his, "a man who is marked, or behind an opponent, should stay hard to find");

    [Theory]
    [InlineData("through", 9, 68)]
    [InlineData("loft", 11, 68)]
    public void WhatArrivesIsNoHarderToControl(string kind, double speed, double kept)
    {
        var his = Some("open", kind).Where(r => r.End == Passes.End.Him).ToArray();
        log.WriteLine($"{his.Average(r => r.Speed):F1} m/s, {Passes.Share(his, r => r.Speed > 12):F1} % fast, {his.Average(r => r.Away):F2} m off him, kept {Passes.Share(his, r => r.Kept):F1} %");
        Assert.True(his.Average(r => r.Speed) < speed && Passes.Share(his, r => r.Speed > 12) < 25, "he should not have to stop a shot");
        Assert.True(his.Average(r => r.Away) < .7 && Passes.Share(his, r => r.Kept) > kept, "his first touch should keep it near him");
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
