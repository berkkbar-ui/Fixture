using V = System.Numerics.Vector2;

namespace FootballSim.Tests;

public class Receiving
{
    [Fact]
    public void TheFirstTouchFollowsTheStickAndItsStrength()
    {
        static float Across(float strength)
        {
            var m = Scenes.Scene(7, 0, 0);
            m.Ball.Velocity = -V.UnitX * 5;
            Scenes.Invoke(m, "Control", m.Players[9], new Command { Move = strength * V.UnitY }, true, 5f);
            Assert.Equal(9, m.Carrier);
            return m.Ball.Velocity.Y;
        }
        Assert.True(Across(-1) < Across(-.4f) && Across(-.4f) < 0);
        Assert.True(Across(1) > Across(.4f) && Across(.4f) > 0);
    }

    [Fact]
    public void TheRightStickSkipsAFallenPlayerAndOneStillSwinging()
    {
        var m = Scenes.Scene(7, 0, 0);
        m.Selected[0] = 9;
        m.Players[8].P = new V(3, 0);
        m.Players[7].P = new V(5, 0);
        m.Players[6].P = new V(8, 0);
        Assert.Equal(8, m.SwitchTowards(0, V.UnitX));
        m.Players[8].FallTick = m.Tick;
        Assert.Equal(7, m.SwitchTowards(0, V.UnitX));
        m.Players[7].KickKind = Kick.Pass;
        m.Players[7].KickStrike = m.Tick + 3;
        Assert.Equal(6, m.SwitchTowards(0, V.UnitX));
    }

    [Fact]
    public void ANewDirectionSpendsSomeOfTheTimeBeforeThePassArrives()
    {
        Assert.True(Respond.Freedom(Assist.Assisted, 12) > .35);
        Assert.True(Respond.Freedom(Assist.Manual, 12) > .85);
    }

    [Theory]
    [InlineData(Assist.Manual, Assist.Assisted, 1f)]
    [InlineData(Assist.Assisted, Assist.Manual, .6f)]
    public void SimultaneousInputSurvivesPrediction(Assist aim, Assist movement, float strength)
    {
        var c = new Command { Assist = aim, Movement = movement, Move = new V(strength, -.5f), Look = V.UnitY,
            Action = Act.Through, Sprint = true, Style = Style.Chip };
        var bits = Wire.Pack(c);
        foreach (var order in new[] { Wire.Unpack(bits), Wire.Unpack(Wire.Held(bits)) })
        {
            Assert.Equal((aim, movement, true, V.UnitY), (order.Assist, order.Movement, order.Sprint, order.Look));
            Assert.InRange(V.Distance(c.Move, order.Move), 0, .006f);
        }
        Assert.Equal((Act.Through, Style.Chip), (Wire.Unpack(bits).Action, Wire.Unpack(bits).Style));
        Assert.Equal(Act.None, Wire.Unpack(Wire.Held(bits)).Action);
    }

    [Theory]
    [InlineData(Act.Through, Style.Chip)]
    [InlineData(Act.Loft, Style.Normal)]
    public void TheMarkerMatchesTheBallLeavingTheBoot(Act action, Style style)
    {
        foreach (int rating in new[] { 60, 90 })
        foreach (float pressure in new[] { 1.8f, 9f })
        {
            var home = Lineup.Plain(0);
            home = home.With(9, home.Players[9].With(Stat.LongPassing, rating));
            var m = new Match(27, home, Lineup.Plain(1)) { State = Phase.Play, Tick = 1200 };
            foreach (var p in m.Players) p.P = new(-40 + p.Id * 2, p.Team == 0 ? 30 : -30);
            m.Players[11].P = new(51, 0);
            m.Players[12].P = new(38, 0);
            m.Players[14].P = new(0, pressure);
            m.Players[9].P = default;
            m.Players[9].Face = V.UnitX;
            m.Players[10].P = new(24, 3);
            m.Ball = new Ball { P = new(.4f, 0), H = MathGame.R };
            m.GiveBall(9);
            var c = new Command { Action = action, Style = style, Power = .55f, Move = V.UnitX };
            int marked = m.PreviewTarget(9, c.Move, c.Power, c.Assist, action, style), actual = -1;
            Assert.Equal(10, marked);
            m.Contacted += e => { if (e.Player == 9) actual = m.Receiver; };
            m.Step(c);
            for (int i = 0; i < 70 && actual < 0; i++) m.Step(new Command());
            Assert.Equal(marked, actual);
        }
    }

    [Fact]
    public void ABlockOnTheStrikeTickKeepsTheIntendedReceiverInThePreview()
    {
        var m = Scenes.Carrier(11, V.Zero);
        var p = m.Players[9];
        m.Step(new Command { Move = V.UnitX, Action = Act.Pass, Power = .4f }, new Command());
        for (int i = 0; i < 80 && p.KickStrike > m.Tick + 1; i++) m.Step(new Command(), new Command());
        Assert.Equal(m.Tick + 1, p.KickStrike);
        // An opponent steps right into the path between commitment and contact.
        m.Players[14].P = m.Ball.P + V.UnitX * .19f;
        m.Players[14].Velocity = default;
        m.Selected[1] = 14;
        var copy = m.Snapshot();
        var preview = m.Foretell(copy, 0, default, new Ball[240], out int count);
        int atContact = -1;
        m.Contacted += e => { if (e.Player == 9) atContact = m.Receiver; };
        m.Step(new Command(), new Command());
        Assert.True(atContact >= 0);
        Assert.Equal(14, m.Last);
        Assert.Equal(-1, m.Receiver);
        Assert.Equal(atContact, preview?.For);
        Assert.True(count > 0);
    }

    [Fact]
    public void APassThatHasStoppedAtAStrikersFeetCanBePickedUp()
    {
        // Seed 7, six-minute halves. The striker stops 37 cm from an untargeted
        // pass. His reach to intercept a moving ball is only 15 cm.
        var m = new Match(7, Lineup.Of(0), Lineup.Of(1), 360, false) { State = Phase.Play, Tick = 33000, Last = 4 };
        m.Ball = new Ball { P = new V(-51.137f, 24.681f), H = MathGame.R };
        m.Players[20].P = m.Ball.P + new V(.133f, -.342f);
        typeof(Match).GetField("passer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(m, 4);
        for (int i = 0; i < 30 && m.Carrier < 0; i++) m.Step(new Command());
        Assert.Equal(20, m.Carrier);
    }

    [Fact]
    public void DrillsCanBeRepeatedWithAndWithoutAMarker()
    {
        var m = new Match();
        m.Train();
        foreach (var drill in new[] { Exercise.Receive, Exercise.Turn, Exercise.Pass, Exercise.Free })
        {
            m.Step(new Command { Practice = PracticeAction.Next });
            Assert.Equal(drill, m.Lesson);
            var start = m.Snapshot();
            if (drill is Exercise.Receive or Exercise.Turn)
            {
                Assert.Equal(9, m.Receiver);
                for (int i = 0; i < 240 && m.Carrier == -1; i++) m.Step(new Command());
                Assert.Equal(9, m.Carrier);
            }
            if (drill == Exercise.Pass)
            {
                Assert.Equal((0, 0), (m.Teams[0].Completed, m.Teams[0].Attempts));
                m.Step(new Command { Action = Act.Pass, Move = V.UnitY, Power = .15f });
                for (int i = 0; i < 240 && m.Carrier != 7; i++) m.Step(new Command());
                Assert.Equal(7, m.Carrier);
                Assert.Equal((1, 1), (m.Teams[0].Completed, m.Teams[0].Attempts));
            }
            m.Step(new Command { Practice = PracticeAction.Pressure });
            Assert.False(m.Players[13].SentOff);
            for (int i = 0; i < 80; i++) m.Step(new Command { Move = V.UnitY });
            m.Step(new Command { Practice = PracticeAction.Repeat });
            Assert.Equal(start.Ball.P, m.Ball.P);
            Assert.Equal(start.Ball.Velocity, m.Ball.Velocity);
            Assert.Equal(start.Players[9].P, m.Players[9].P);
            m.Restore(start);
            Assert.Equal(start.Checksum(), m.Checksum());
            Assert.True(m.Players[13].SentOff);
        }
    }
}
