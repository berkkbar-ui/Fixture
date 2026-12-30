using V = System.Numerics.Vector2;

namespace FootballSim.Tests;

// The ball in the air, on the turf and against the goal frame.
public class Flight(ITestOutputHelper log)
{
    [Fact]
    public void RollAndFlight()
    {
        var b = new Ball
        {
            Velocity = V.UnitX * 12,
            H = .11f
        };
        for (int i = 0; i < 240; i++)
            b.Step();
        Assert.InRange(Math.Abs(b.P.X - MathGame.Roll(12, 2)), 0, .05f);
        b.Lift = 6;
        b.Spin = 25;
        bool bounce = false;
        for (int i = 0; i < 240; i++)
        {
            float before = b.Lift;
            b.Step();
            bounce |= before < 0 && b.Lift > 0;
        }

        Assert.True(bounce && b.P.Y > 0);
    }

    [Fact]
    public void GoalFrameUsesPostAndBarTubeCentres()
    {
        var inside = new Ball { P = new V(52.3f, MathGame.Post - MathGame.R - .01f), H = MathGame.R, Velocity = V.UnitX * 20 };
        for (int i = 0; i < 4; i++) inside.Step();
        Assert.True(inside.Velocity.X > 0, "a ball fully inside the post should not strike the tube");

        var post = new Ball { P = new V(52.3f, MathGame.Post + MathGame.Tube), H = 1.2f, Velocity = V.UnitX * 20 };
        for (int i = 0; i < 4; i++) post.Step();
        Assert.True(post.Velocity.X < 0, "a ball on the post axis should rebound");

        var under = new Ball { P = new V(52.3f, 0), H = MathGame.Bar - MathGame.R - .01f, Lift = 0, Velocity = V.UnitX * 20 };
        for (int i = 0; i < 4; i++) under.Step();
        Assert.True(under.Velocity.X > 0, "a ball fully under the bar should not strike the tube");

        var bar = new Ball { P = new V(52.3f, 0), H = MathGame.Bar + MathGame.Tube, Lift = 0, Velocity = V.UnitX * 20 };
        for (int i = 0; i < 4; i++) bar.Step();
        Assert.True(bar.Velocity.X < 0 || bar.Lift > 0, "a ball on the bar axis should rebound");
    }

    // A ball that is kicked without spin slides until friction has made it turn as fast as it runs. A thin shell then has three fifths of its speed left, whatever the
    // friction is. Before, it rolled from the first tick on.
    [Theory]
    [InlineData(8f)]
    [InlineData(16f)]
    public void AKickedBallSlidesFirstAndRollsThen(float speed)
    {
        var b = new Ball { H = MathGame.R, Velocity = V.UnitX * speed };
        b.Step();
        Assert.True(b.Top * MathGame.R < .1f * speed, "it slips at first");
        int ticks = 1;
        for (; ticks < 600 && b.Velocity.X - b.Top * MathGame.R > .05f; ticks++) b.Step();
        Assert.InRange(ticks * MathGame.Dt, .06f * speed, .12f * speed);
        // The air takes a little more than that, and more of a faster ball.
        Assert.InRange(b.Velocity.X, .45f * speed, .6f * speed);
    }

    // FIFA's roll test with the rotation that a ball has when it comes off the ramp.
    [Fact]
    public void ABallThatIsAlreadyTurningRollsOnAsFarAsOnGoodTurf()
    {
        float fast = MathF.Sqrt(2 * MathGame.Gravity / (1 + 2f / 3));
        var roll = new Ball { H = MathGame.R, Velocity = V.UnitX * fast, Top = fast / MathGame.R };
        for (int i = 0; i < 1200; i++) roll.Step();
        Assert.InRange(roll.P.X, 4, 10);
    }

    // Drag coefficient of one tick of level flight.
    private static float Drag(float speed, float spin = 0)
    {
        var b = new Ball { H = 5, Velocity = V.UnitX * speed, Spin = spin };
        b.Step();
        return (speed - b.Velocity.Length()) / MathGame.Dt / (.5f * 1.2f * MathF.PI * .11f * .11f / .43f * speed * speed);
    }

    // Wind tunnels give about 0.43 to 0.47 for a slow football and 0.15 to 0.18 for a fast one. The drop ends at a Reynolds
    // number of 2.2 to 3.0 x 10^5, which is 15 to 21 m/s in air of 20 degrees.
    [Fact]
    public void DragFallsAtTheMeasuredSpeed()
    {
        Assert.InRange(Drag(6), .43f, .48f);
        Assert.InRange(Drag(25), .15f, .185f);
        Assert.InRange(Drag(21), .15f, .185f);
        Assert.True(Drag(13) > 1.3f * Drag(21), "at 13 m/s the drop has not ended");
    }

    // Filmed free kicks that curl have a drag coefficient of 0.25 to 0.30 and a lift coefficient of 0.23 to 0.29 (Bray and Kerwin).
    [Fact]
    public void ACurlingBallFeelsMoreDragAndALiftAsFilmed()
    {
        const float speed = 25, spin = 60;
        var b = new Ball { H = 5, Velocity = V.UnitX * speed, Spin = spin };
        b.Step();
        float lift = b.Velocity.Y / MathGame.Dt / (.5f * 1.2f * MathF.PI * .11f * .11f / .43f * speed * speed);
        Assert.InRange(lift, .23f, .29f);
        Assert.InRange(Drag(speed, spin), .25f, .30f);
    }

    // The same forces, worked out apart from the game in double precision and with sixteen steps of fourth order to every tick of it: where the ball is after a second and a half does
    // not depend on how the game adds up its ticks. The equations are those of docs/realism.md.
    [Theory]
    [InlineData(28f, 6f, 45f, 0f)]
    [InlineData(17f, 11f, 0f, -40f)]
    [InlineData(24f, 7f, -70f, 30f)]
    public void TheFlightIsTheSolutionOfItsEquations(float speed, float lift, float side, float top)
    {
        const double g = 9.81, air = .5 * 1.2 * Math.PI * .11 * .11 / .43, fades = .0019;
        // x, y, height, their speeds, sidespin and topspin.
        double[] s = [0, 0, 20, speed, 0, lift, side, top];
        double[] Rate(double[] q)
        {
            double flat = Math.Sqrt(q[3] * q[3] + q[4] * q[4]), v = Math.Sqrt(flat * flat + q[5] * q[5]), spin = Math.Sqrt(q[6] * q[6] + q[7] * q[7]);
            double x = Math.Clamp((v - 10) / 8, 0, 1), lifts = Math.Min(.11 * spin, .33 * v), force = air * lifts / spin, drag = air * ((.45 - .28 * x * x * (3 - 2 * x)) * v + .4 * lifts);
            double dip = force * q[7], bend = force * q[6];
            return [q[3], q[4], q[5], -q[4] * bend - drag * q[3] + q[3] / flat * dip * q[5], q[3] * bend - drag * q[4] + q[4] / flat * dip * q[5], -g - drag * q[5] - dip * flat, -fades * v * q[6], -fades * v * q[7]];
        }
        const double h = 1 / 1920.0;
        double[] On(double[] q, double[] by, double much) => [.. q.Zip(by, (a, b) => a + b * much)];
        for (int i = 0; i < 1.5 / h; i++)
        {
            double[] a = Rate(s), b = Rate(On(s, a, h / 2)), c = Rate(On(s, b, h / 2)), d = Rate(On(s, c, h));
            s = [.. s.Select((q, k) => q + h / 6 * (a[k] + 2 * b[k] + 2 * c[k] + d[k]))];
        }
        var ball = new Ball { H = 20, Velocity = V.UnitX * speed, Lift = lift, Spin = side, Top = top };
        for (int i = 0; i < 180; i++) ball.Step();
        double off = Math.Sqrt(Math.Pow(ball.P.X - s[0], 2) + Math.Pow(ball.P.Y - s[1], 2) + Math.Pow(ball.H - s[2], 2));
        log.WriteLine($"{speed} m/s, sidespin {side}, topspin {top}: {off * 100:F1} cm off after 1.5 s");
        Assert.True(off < .05, $"{off * 100:F1} cm off");
    }

    // Sidespin and topspin are one rotation: together they cannot lift more than a ball can be lifted.
    [Fact]
    public void SpinAboutTwoAxesAddsUpAsAVector()
    {
        float Force(float side, float top)
        {
            var b = new Ball { H = 5, Velocity = V.UnitX * 20, Spin = side, Top = top };
            b.Step();
            return new V(b.Velocity.Y, b.Lift + MathGame.Gravity * MathGame.Dt).Length();
        }
        Assert.Equal(Force(90, 0), Force(63.64f, 63.64f), .002f);
        Assert.Equal(Force(150, 0), Force(150, 150), .003f);
    }

    // FIFA's turf test: a ball that rolls down from one metre comes to rest 4 to 10 m on, and one dropped from 2 m comes back up 0.6 to 1 m.
    [Fact]
    public void TurfPassesTheRollAndTheReboundTest()
    {
        // It has turned all the way down the ramp, so it comes onto the grass rolling.
        float speed = MathF.Sqrt(2 * MathGame.Gravity / (1 + 2f / 3));
        var roll = new Ball { H = MathGame.R, Velocity = V.UnitX * speed, Top = speed / MathGame.R };
        for (int i = 0; i < 1200; i++) roll.Step();
        Assert.InRange(roll.P.X, 4, 10);

        var drop = new Ball { H = 2 + MathGame.R };
        float top = 0;
        bool up = false;
        for (int i = 0; i < 200; i++)
        {
            float before = drop.Lift;
            drop.Step();
            if (up && drop.Lift <= 0) break;
            up |= before < 0 && drop.Lift > 0;
            if (up) top = Math.Max(top, drop.H - MathGame.R);
        }
        Assert.InRange(top, .6f, 1);
    }
}
