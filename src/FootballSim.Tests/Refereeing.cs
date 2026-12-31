using static FootballSim.Tests.Scenes;
using V = System.Numerics.Vector2;

namespace FootballSim.Tests;

// Fouls, advantage, penalties, offside, goals and restarts.
public class Refereeing
{
    static readonly Command Run = new() { Move = V.UnitX };

    // Home 9 carries the ball toward +X at the given speed with away 12 sliding through him from behind.
    // The slide is past the ages at which the boot can win the ball, so the first step is always a foul.
    // closing: how much faster than him the slider is.
    static Match SlideFoul(float x, float speed, float closing = 0)
    {
        var m = new Match { State = Phase.Play };
        foreach (var p in m.Players) { p.P = new V(p.Id * 2 - 42, p.Team == 0 ? 31 : -31); p.Velocity = default; }
        var victim = m.Players[9];
        victim.P = new V(x, 0); victim.Face = V.UnitX; victim.Velocity = V.UnitX * speed;
        var slider = m.Players[12];
        slider.P = new V(x - .7f, 0); slider.Face = V.UnitX; slider.Velocity = V.UnitX * (speed + closing); slider.Slide = 15;
        m.Ball = new Ball { P = new V(x + .9f, 0), H = MathGame.R, Velocity = V.UnitX * speed };
        m.GiveBall(9);
        return m;
    }

    // Law 8. With halves of three minutes every second of waiting would be a quarter of a minute on the clock.
    [Fact]
    public void TheClockStartsWhenTheBallIsKicked()
    {
        var m = new Match(3);
        for (int i = 0; i < 600; i++) m.Step(new Command());
        Assert.True(m.Placed);
        Assert.Equal(0, m.Clock);
        Assert.Equal(0, m.Added);
        for (int i = 0; i < 600 && m.Placed; i++) m.Step(new Command { Action = Act.Pass, Power = .3f, Move = -V.UnitX });
        for (int i = 0; i < 60; i++) m.Step(new Command());
        Assert.InRange(m.Clock, 55, 61);
    }

    [Fact]
    public void AdvantageIsPlayedForAVictimRunningAtGoal()
    {
        var m = SlideFoul(0, 5, 5);
        var victim = m.Players[9];
        float ball = m.Ball.P.X;
        var told = new List<Moment>();
        m.Happened += e => told.Add(e.Kind);
        m.Step(Run);
        Assert.Equal(1, m.Teams[1].Fouls);
        // He comes into him from behind at 5 m/s, which is a booking, and everybody hears of it although play goes on.
        Assert.Equal(1, m.Players[12].Bookings);
        Assert.Equal([Moment.Yellow], told);
        Assert.Equal(Phase.Play, m.State);
        Assert.True(m.Advantage);
        Assert.Equal(9, m.Carrier);
        Assert.True(victim.Velocity.X > 4.5f, $"victim slowed to {victim.Velocity.X:F2} m/s");
        Assert.True(victim.FallTick < 0, "victim was knocked down");
        Assert.True(m.Ball.P.X > ball + .02f, "the rest of the tick must still move the ball");

        // Nobody on the other team plays the ball: after a few seconds it is over and the match goes on.
        for (int i = 0; i < 200; i++) m.Step(Run);
        Assert.True(m.Advantage, "the referee has already made up his mind after 1.7 s");
        for (int i = 0; i < 100; i++) m.Step(Run);
        Assert.False(m.Advantage);
        Assert.Equal(Phase.Play, m.State);
        m.GiveBall(13);
        m.Step();
        Assert.Equal(Phase.Play, m.State);
    }

    [Fact]
    public void PlayReturnsForTheFreeKickWhenTheOtherTeamTouchesTheBall()
    {
        var m = SlideFoul(0, 5);
        m.Step(Run);
        for (int i = 0; i < 20; i++) m.Step(Run);
        Assert.True(m.Advantage);
        Assert.True(m.Ball.P.X > 1.2f);
        m.GiveBall(13);
        m.Step(Run);
        Whistle(m);
        Assert.Equal(Phase.FreeKick, m.State);
        Assert.False(m.Advantage);
        Assert.Equal(0, m.Last / 11);
        Assert.InRange(m.Ball.P.X, -.1f, .1f);
    }

    // An advantage that comes to nothing a little later, or that he runs out of play with, was none.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlayReturnsAlsoAfterTwoSecondsAndWhenTheBallGoesOut(bool dribblesOut)
    {
        var m = SlideFoul(0, 5);
        m.Step(Run);
        for (int i = 0; i < 230; i++) m.Step(Run);
        Assert.True(m.Advantage);
        m.GiveBall(dribblesOut ? -1 : 13);
        if (dribblesOut) (m.Last, m.Ball) = (9, new Ball { P = new V(12, MathGame.Side), H = MathGame.R, Velocity = new V(0, 6) });
        for (int i = 0; i < 30 && m.State == Phase.Play; i++) m.Step(Run);
        Whistle(m);
        Assert.Equal(Phase.FreeKick, m.State);
        Assert.Equal(0, m.Last / 11);
        Assert.InRange(m.Ball.P.X, -.1f, .1f);
    }

    // A shot is all that an advantage can bring. If the keeper has it afterwards nobody goes back to the foul.
    [Fact]
    public void AShotUsesTheAdvantageUp()
    {
        var m = SlideFoul(20, 5);
        m.Step(Run);
        Assert.True(m.Advantage);
        int shots = m.Teams[0].Shots;
        for (int i = 0; i < 120 && m.Teams[0].Shots == shots; i++) m.Step(new Command { Move = V.UnitX, Action = i == 0 ? Act.Shoot : Act.None, Power = .6f });
        Assert.True(m.Teams[0].Shots > shots);
        m.Step(Run);
        Assert.False(m.Advantage);
        Assert.Equal(Phase.Play, m.State);
    }

    // With most of the other side still in front of him the free kick is worth more than running on.
    [Fact]
    public void NobodyIsWavedOnIntoACrowd()
    {
        var m = SlideFoul(-10, 5);
        for (int i = 0; i < 5; i++) m.Players[13 + i].P = new V(8 + 4 * i, 4 * (i % 3) - 4);
        m.Step(Run);
        Assert.False(m.Advantage);
        Whistle(m);
        Assert.Equal(Phase.FreeKick, m.State);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(2f)]
    public void ASlowVictimGetsTheFreeKickAtOnce(float speed)
    {
        var m = SlideFoul(0, speed);
        m.Step(Run);
        Whistle(m);
        Assert.Equal(Phase.FreeKick, m.State);
        Assert.False(m.Advantage);
        Assert.Equal(0, m.Last / 11);
    }

    [Fact]
    public void AFoulInTheBoxIsAPenaltyEvenAtSpeedAndEndsAnyAdvantage()
    {
        var m = SlideFoul(34, 5);
        m.Step(Run);
        Assert.True(m.Advantage);
        for (int i = 0; i < 60 && m.Players[9].P.X < 36.5f; i++) m.Step(Run);
        Assert.True(m.Advantage);
        var slider = m.Players[13];
        slider.P = m.Players[9].P - new V(.7f, 0); slider.Face = V.UnitX; slider.Velocity = m.Players[9].Velocity; slider.Slide = 15;
        m.Step(Run);
        Whistle(m);
        Assert.Equal(Phase.Penalty, m.State);
        Assert.Equal(0, m.PenaltyTeam);
        Assert.False(m.Advantage, "an old advantage must not interrupt play after the penalty");
    }

    // An away player lunges through the back of home 9 and misses the ball.
    static Match StandingFoul(float speed, int id = 12)
    {
        for (uint seed = 1; seed <= 40; seed++)
        {
            var m = new Match(seed) { State = Phase.Play, Tick = 500 };
            foreach (var p in m.Players) { p.P = new V(p.Id * 2 - 42, p.Team == 0 ? 31 : -31); p.Velocity = default; }
            var victim = m.Players[9];
            victim.P = default; victim.Face = V.UnitX;
            var tackler = m.Players[id];
            tackler.P = new V(-.8f, 0); tackler.Face = V.UnitX; tackler.Velocity = V.UnitX * speed;
            m.Ball = new Ball { P = new V(.9f, 0), H = MathGame.R };
            m.GiveBall(9);
            (tackler.LungeTick, tackler.LungeAt) = (m.Tick + 1 - Match.Lunge, m.Ball.P);
            m.Step(new Command());
            if (m.Teams[1].Fouls == 0) continue;
            Assert.Equal(1, m.Teams[1].TripFouls);
            Whistle(m);
            Assert.Equal(Phase.FreeKick, m.State);
            return m;
        }
        throw new InvalidOperationException("no lunge was a foul");
    }

    [Fact]
    public void AStandingFoulAtJockeyingSpeedIsNotBooked() => Assert.Equal(0, StandingFoul(2.4f).Players[12].Bookings);

    [Fact]
    public void AStandingFoulAtARunIsBooked() => Assert.Equal(1, StandingFoul(4.5f).Players[12].Bookings);

    // Players resolve in order, so a foul by the last one must end the tick as well.
    [Theory]
    [InlineData(12)]
    [InlineData(21)]
    public void TheFreeKickIsUntouchedUntilItIsTaken(int tackler)
    {
        var m = StandingFoul(2.4f, tackler);
        Assert.Equal(-1, m.Carrier);
        Assert.Equal(V.Zero, m.Ball.Velocity);
    }

    // Law 12: careless is a free kick, reckless a caution and excessive force a sending-off. That he slid and came from behind is not enough by itself.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(3, 0)]
    [InlineData(5, 1)]
    [InlineData(8, 2)]
    public void ASlideFromBehindIsJudgedByHowHardItHits(float closing, int bookings)
    {
        var m = SlideFoul(0, 0, closing);
        m.Step(Run);
        Assert.Equal(1, m.Teams[1].SlideFouls);
        Assert.Equal(bookings, m.Players[12].Bookings);
    }

    [Theory]
    [InlineData(36, Phase.Penalty)]
    [InlineData(35, Phase.FreeKick)]
    public void BoxDecision(float x, Phase result)
    {
        var m = new Match() { State = Phase.Play }; var p = m.Players[9]; p.P = new V(x, 0);
        m.Ball = new Ball { P = p.P, H = .11f };
        Invoke(m, "Receive", p, new Command(), true);
        m.Players[12].Slide = 15; m.Players[12].P = p.P - new V(.7f, 0); m.Players[12].Face = V.UnitX;
        Invoke(m, "Foul");
        Whistle(m);
        Assert.Equal(result, m.State);
    }

    [Fact]
    public void HumanMustShoot()
    {
        var m = new Match { State = Phase.Shootout }; Invoke(m, "SetPenalty");
        for (int i = 0; i < 500; i++) m.Step(new Command());
        Assert.Equal(0, m.Teams[0].Kicks); Assert.Equal(V.Zero, m.Ball.Velocity);
        // The order starts the run-up, at the end of which the boot meets the ball.
        m.Step(new Command { Action = Act.Shoot });
        for (int i = 0; i < 240 && m.Ball.Velocity.X <= 0; i++) m.Step(new Command());
        Assert.True(m.Ball.Velocity.X > 0);
    }

    [Theory]
    [InlineData(Phase.Play, true)]
    [InlineData(Phase.Throw, false)]
    [InlineData(Phase.GoalKick, false)]
    [InlineData(Phase.Corner, false)]
    public void OffsideThirdRunner(Phase origin, bool whistle)
    {
        var m = new Match(); Invoke(m, "Restart", origin, 0, V.Zero); m.State = Phase.Play;
        foreach (var p in m.Players) p.P = new V(10, p.Id);
        m.Players[9].P = V.Zero; m.Players[7].P = new V(7, 0); m.Players[10].P = new V(30, 0);
        var passer = m.Players[9];
        m.GiveBall(9);
        passer.KickHuman = true; passer.KickAim = V.UnitX; passer.KickPower = .34f; passer.KickAssist = Assist.Assisted;
        Invoke(m, "LaunchBall", passer, Kick.Pass);
        Assert.NotEqual(10, m.Receiver);
        Invoke(m, "Receive", m.Players[10], new Command(), true);
        Assert.Equal(whistle, m.State == Phase.Stopped);
        if (!whistle) return;
        // Everybody has time to see the flag before the kick is given.
        Assert.True(m.Break * MathGame.Dt >= 1.5f, "play does not stand still");
        Whistle(m);
        Assert.Equal(Phase.FreeKick, m.State);
        Assert.Equal(1, m.Last / 11);
    }

    // Law 11: whoever stands offside when a team-mate shoots gains an advantage if the ball comes back to him from the frame, from the goalkeeper or off an opponent's body.
    // An opponent who plays it because he wants to starts anew.
    [Theory]
    [InlineData("post", true)]
    [InlineData("save", true)]
    [InlineData("deflection", true)]
    [InlineData("clearance", false)]
    [InlineData("catch", false)]
    public void WhoWasOffsideAtTheShotMayNotPutInTheRebound(string back, bool whistle)
    {
        var m = new Match { State = Phase.Play };
        Invoke(m, "Restart", Phase.Play, 0, V.Zero);
        foreach (var p in m.Players) p.P = new V(10, p.Id);
        var (shooter, poacher, defender, keeper) = (m.Players[9], m.Players[10], m.Players[14], m.Players[11]);
        (shooter.P, shooter.Face, poacher.P, defender.P, keeper.P) = (new V(36, 0), V.UnitX, new V(47, 3), new V(40, 1), new V(51, 0));
        m.Ball = new Ball { P = new V(36.3f, 0), H = MathGame.R };
        m.GiveBall(9);
        (shooter.KickAct, shooter.KickHuman, shooter.KickAim, shooter.KickPower) = (Act.Shoot, true, V.UnitX, .5f);
        Invoke(m, "LaunchBall", shooter, Kick.Shot);
        m.Tick += 60;
        if (back is "save" or "catch") Invoke(m, "Save", keeper, back == "catch", m.Ball.P, 1f);
        if (back is "deflection" or "clearance")
        {
            m.Ball.Velocity = new V(back == "deflection" ? 24 : 4, 0);
            Invoke(m, "Receive", defender, new Command(), false);
            Assert.Equal(back == "deflection" ? Touch.Block : Touch.Control, defender.Contact);
        }
        Invoke(m, "Receive", poacher, new Command(), true);
        Assert.Equal(whistle, m.State == Phase.Stopped);
    }

    // Laws 8, 13, 15 and 16: he may not play it to himself.
    [Theory]
    [InlineData(Phase.KickOff)]
    [InlineData(Phase.FreeKick)]
    [InlineData(Phase.Throw)]
    [InlineData(Phase.GoalKick)]
    public void WhoTakesADeadBallDoesNotPlayItTwice(Phase kind)
    {
        var m = new Match(5);
        var spot = kind switch { Phase.Throw => new V(0, 34), Phase.GoalKick => new V(-47, 5), _ => V.Zero };
        m.Stage(kind, 0, spot);
        int taker = m.Last;
        for (int i = 0; i < 2000 && !m.Placed; i++) m.Step(new Command(), new Command());
        // Everybody else is far away, and he runs after his own little pass.
        foreach (var p in m.Players) if (p.Id != taker) (p.P, p.Velocity) = (new V(-20 + 3 * (p.Id % 11), p.Id < 11 ? -30 : -33), default);
        V way = kind == Phase.Throw ? -V.UnitY : V.UnitX;
        for (int i = 0; i < 400 && m.Placed; i++) m.Step(new Command { Action = i == 0 ? Act.Pass : Act.None, Move = way, Assist = Assist.Manual }, new Command());
        Assert.False(m.Placed);
        int reached = 0;
        for (int i = 0; i < 360 && m.Last == taker && m.State == Phase.Play; i++)
        {
            m.Selected[0] = taker;
            V to = m.Ball.P - m.Players[taker].P;
            m.Step(new Command { Move = MathGame.Unit(to), Sprint = true }, new Command());
            if (to.Length() < .5f) reached++;
            Assert.NotEqual(taker, m.Carrier);
        }
        Assert.True(reached > 0, "he never got to the ball, so nothing was shown");
    }

    // Law 10. Whoever goes first has an advantage, so a coin decides.
    [Fact]
    public void ACoinDecidesWhoBeginsAShootout()
    {
        int home = Enumerable.Range(1, 400).AsParallel().Count(seed =>
        {
            var m = new Match((uint)seed * 7919) { Period = 3, State = Phase.Play };
            Invoke(m, "EndPeriod");
            Assert.Equal(Phase.Shootout, m.State);
            return m.PenaltyTeam == 0;
        });
        // Four standard errors of a fair coin.
        Assert.InRange(home, 160, 240);
    }

    // A match with the time and what was added used up, but for a tick.
    static Match LastSecond(Action<Match> situation)
    {
        var m = Scene(5, 0, 0);
        m.Clock = 240 * 120 + m.Added - 1;
        situation(m);
        m.Step(new Command());
        return m;
    }

    // Before: the whistle went on the very tick, with a shot in the air or in the middle of an attack in one of five halves, and a penalty given then was never taken.
    [Fact]
    public void TheWhistleForTheEndOfAHalfWaitsForTheRightMoment()
    {
        var midfield = LastSecond(m => m.GiveBall(9));
        midfield.Step(new Command());
        Assert.Equal(Phase.Interval, midfield.State);

        // A shot on its way goes in, and it counts.
        var shot = LastSecond(m =>
        {
            m.GiveBall(9);
            m.Players[9].P = new V(40, 0);
            m.Ball = new Ball { P = new V(40.5f, 0), H = MathGame.R };
            m.Players[11].P = new V(51, 20);
            m.Step(new Command { Action = Act.Shoot, Power = .5f });
            for (int i = 0; i < 90 && m.Carrier >= 0; i++) { m.Clock = 240 * 120 + m.Added - 2; m.Step(new Command()); }
        });
        for (int i = 0; i < 240 && shot.State == Phase.Play; i++) shot.Step(new Command());
        Assert.Equal(Phase.Goal, shot.State);

        // An attack near the goal is played out, but not for ever.
        var attack = LastSecond(m => { m.GiveBall(9); m.Players[9].P = new V(35, 20); m.Ball = new Ball { P = new V(35.4f, 20), H = MathGame.R }; });
        int left = 0;
        for (; left < 3000 && attack.State == Phase.Play; left++) attack.Step(new Command { Jockey = true });
        Assert.InRange(left, 60, 15 * 120 + 5);

        var penalty = LastSecond(m => Invoke(m, "Stop", 0, new V(42, 0), true, 60));
        for (int i = 0; i < 80 && penalty.State == Phase.Stopped; i++) penalty.Step(new Command());
        Assert.Equal(Phase.Penalty, penalty.State);
    }

    [Fact]
    public void ACardGivenDuringAnAdvantageIsShownBeforePlayGoesOn()
    {
        var m = SlideFoul(0, 5, 5);
        m.Step(Run);
        Assert.Equal(1, m.Players[12].Bookings);
        Assert.Equal(Phase.Play, m.State);
        // Until the advantage is over: before that he would go back to the foul.
        for (int i = 0; m.Advantage && i < 400; i++) m.Step(Run);
        m.Ball = new Ball { P = new V(10, 33.9f), Velocity = new V(0, 12), H = MathGame.R };
        m.GiveBall(-1);
        m.Last = 9;
        for (int i = 0; i < 20 && m.State == Phase.Play; i++) m.Step(Run);
        Assert.Equal(Phase.Throw, m.State);
        Assert.True(m.Break * MathGame.Dt > 3, "nobody sees the card");
    }

    [Fact]
    public void OwnGoal()
    {
        var m = new Match { State = Phase.Play, Last = 12, Ball = new Ball { P = new V(52.6f, 0), H = .11f, Velocity = new V(20, 0) } };
        m.Step(); Assert.True(m.OwnGoal); Assert.Equal(0, m.ScoringTeam); Assert.Equal(1, m.Teams[0].Goals);
    }

    [Fact] public void PeriodTitles() { Assert.Equal("Extra time", new Match { Period = 1 }.IntervalTitle); Assert.Equal("Extra time, half time", new Match { Period = 2 }.IntervalTitle); }

    [Theory]
    [InlineData(52.55f, 0, 9, Phase.Goal)]
    [InlineData(52.55f, 9, 9, Phase.GoalKick)]
    [InlineData(52.55f, 9, 12, Phase.Corner)]
    [InlineData(0, 34.1f, 9, Phase.Throw)]
    public void Restarts(float x, float y, int last, Phase expected)
    {
        var m = Scene(33, 1, 2);
        m.Last = last;
        m.Ball = new Ball
        {
            P = new V(x, y),
            Velocity = new V(14, 7),
            H = .11f
        };
        m.Step();
        Assert.Equal(expected, m.State);
        if (expected == Phase.Goal)
        {
            Assert.Equal(1, m.Teams[0].Goals);
            for (int i = 0; i < Match.GoalBreak - 1; i++)
            {
                m.Step();
                Assert.InRange(m.Ball.P.X, 52.6f, 54.3f);
            }

            m.Step();
            Assert.Equal(Phase.KickOff, m.State);
            Assert.Equal(1, m.Last / 11);
        }
    }

    [Fact]
    public void ShootoutAndReplay()
    {
        var m = new Match(12, halfSeconds: 3);
        var replay = new Match(12, halfSeconds: 3);
        for (int i = 0; i < 30000 && m.State != Phase.Finished; i++)
        {
            m.Step();
            replay.Step();
            Assert.Equal(m.Ball.P, replay.Ball.P);
        }

        Assert.Equal(Phase.Finished, m.State);
        Assert.Equal(3, m.Period);
        Assert.NotEqual(m.Teams[0].Penalties, m.Teams[1].Penalties);
    }
}
