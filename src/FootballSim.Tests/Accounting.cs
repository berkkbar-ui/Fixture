using static FootballSim.Tests.Scenes;
using V = System.Numerics.Vector2;

namespace FootballSim.Tests;

public class Accounting
{
    private static Match Flight(bool shot, float across = 0)
    {
        var m = Scene(583, 40, 0);
        m.GiveBall(9);
        m.Release(new Ball { P = new(40, 0), H = .4f, Velocity = new(18, across) }, shot);
        return m;
    }

    private static void Gloves(Match m, bool hold) => Invoke(m, "Save", m.Players[11], hold, m.Ball.P, m.Ball.H);

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 10)]
    public void AClaimOrWideBallIsNotASave(bool shot, float across)
    {
        var m = Flight(shot, across);
        // The keeper sees danger even from a misplaced cross.
        Invoke(m, "KeeperReact", m.Players[11]);
        Gloves(m, true);
        Assert.Equal(m.Tick, m.Players[11].SaveTick);
        Assert.Equal((shot ? 1 : 0, 0, 0), (m.Teams[0].Shots, m.Teams[0].ShotsOnTarget, m.Teams[1].Saves));
    }

    [Fact]
    public void ADeflectedShotHasOneAuthorAndOneSaveEvenAfterAParry()
    {
        var m = Flight(true);
        var saved = new List<Incident>();
        m.Happened += saved.Add;
        var before = m.Snapshot();
        m.Last = 14;
        m.Players[14].Contact = Touch.Block;
        Gloves(m, false);
        m.Ball = before.Ball;
        Gloves(m, true);
        Assert.Equal((1, 1, 1), (m.Teams[0].Shots, m.Teams[0].ShotsOnTarget, m.Teams[1].Saves));
        Assert.Equal(new Incident(m.Tick, Moment.Save, 11, 9), Assert.Single(saved));
        m.Restore(before);
        m.Ball.Velocity = V.UnitY * 10;
        Gloves(m, true);
        Assert.Equal(0, m.Teams[1].Saves);
        m.Restore(before);
        Gloves(m, true);
        Assert.Equal(1, m.Teams[1].Saves);
    }

    [Fact]
    public void AGloveOnTheWayIntoTheNetIsNotASave()
    {
        // A fingertip lift from this close still leaves the ball below the bar
        // when it crosses the line. There was a touch and no stop.
        var m = Scene(7, 41, 0);
        m.Players[11].P = new(51.5f, 0);
        m.GiveBall(9);
        m.Release(new Ball { P = new(52.60f, 0), H = 1.97f, Velocity = new(24, 0) }, true);
        var incidents = new List<Incident>();
        m.Happened += incidents.Add;
        Gloves(m, false);
        Assert.Equal(m.Tick, m.Players[11].SaveTick);
        for (int i = 0; i < 10 && m.State == Phase.Play; i++) m.Step();
        Assert.Equal((1, 1, 0), (m.Teams[0].Goals, m.Teams[0].ShotsOnTarget, m.Teams[1].Saves));
        Assert.DoesNotContain(incidents, e => e.Kind == Moment.Save);
    }

    [Theory]
    [InlineData(6022, 1, 360, 7108, 7119)]
    [InlineData(12514, 0, 180, 33499, 33579)]
    public void AWellSetPalmTurnsTheShotAway(int seed, int away, int length, int contact, int until)
    {
        bool longMatch = seed == 6022;
        var m = longMatch ? new Match((uint)seed, Lineup.Of(2), Lineup.Of(away), length, false)
            : new MatchSetup((uint)seed, Lineup.Of(1), Lineup.Of(away), length, false, 2, 2).Kickoff();
        while (m.Tick < contact - 1) m.Step();
        int goals = m.Teams[0].Goals, saves = m.Teams[1].Saves;
        while (m.Tick < until) m.Step();
        Assert.Equal(contact, m.Players[11].SaveTick);
        Assert.Equal((goals, saves + 1), (m.Teams[0].Goals, m.Teams[1].Saves));
    }

    [Theory]
    [InlineData(13096, 16842, 17039, 1)] // Post, then spin back into the net.
    [InlineData(19595, 30002, 30073, 0)] // Header towards the far corner.
    [InlineData(2814, 16031, 16444, 1)] // A free kick delivered into the box goes straight in.
    public void TheWholeFlightCounts(int seed, int contact, int goal, int team)
    {
        int i = (seed - 1) / 97, h = i % 4, a = (h + 1 + i / 4 % 3) % 4;
        var m = new MatchSetup((uint)seed, Lineup.Of(h), Lineup.Of(a), 180, false, 2, 2).Kickoff();
        while (m.Tick < contact - 1) m.Step();
        var before = m.Teams[team].Copy();
        int saves = m.Teams[1 - team].Saves;
        while (m.Tick < goal) m.Step();
        var after = m.Teams[team];
        Assert.Equal(before.Goals + 1, after.Goals);
        Assert.Equal(saves, m.Teams[1 - team].Saves);
        Assert.Equal(before.Shots + 1, after.Shots);
        Assert.Equal(before.ShotsOnTarget + 1, after.ShotsOnTarget);
        if (seed == 19595) Assert.Equal(before.Headers + 1, after.Headers);
        if (seed == 2814) Assert.InRange(after.ShotDistance - before.ShotDistance, 34, 35);
    }

    [Fact]
    public void AGoalKickOffATeammateIsAnOwnGoalWithoutAnOpposingShot()
    {
        // The deflection from player 6 on a goal kick in seed 4366.
        // Start just after contact, so unrelated saves cannot change the play.
        var m = Scene(4366, 0, 0);
        m.GiveBall(6);
        m.Players[6].Contact = Touch.Block;
        m.Release(new Ball { P = new(-52.59f, -.5f), H = .4f, Velocity = new(-6, 0) });
        var before = m.Teams[1].Copy();
        for (int i = 0; i < 10 && m.State == Phase.Play; i++) m.Step();
        Assert.Equal(6, m.Last);
        Assert.Equal(Touch.Block, m.Players[6].Contact);
        var after = m.Teams[1];
        Assert.Equal(before.Goals + 1, after.Goals);
        Assert.Equal((before.Shots, before.ShotsOnTarget), (after.Shots, after.ShotsOnTarget));
    }

    [Fact]
    public void ANodAtGoalAfterACrossIsAnAttemptButAClearanceIsNot()
    {
        // Like 583 at t29355, the receiver has not queued a kick.
        var m = Flight(false);
        m.Ball = new Ball { P = new(48, 0), H = 1.6f, Velocity = new(-5, 0), Lift = -4 };
        var p = m.Players[5];
        p.Velocity = new(3, 0);
        Invoke(m, "NodOn", p);
        Assert.Equal((1, 1, 1), (m.Teams[0].Shots, m.Teams[0].Headers, m.Teams[0].ShotsOnTarget));
        Gloves(m, true);
        Assert.Equal(1, m.Teams[1].Saves);
        Invoke(m, "NodOn", m.Players[14]);
        Assert.Equal(0, m.Teams[1].Shots);
    }
}
