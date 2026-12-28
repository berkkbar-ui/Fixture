using Godot;
using FootballSim;
using System;
using System.Collections.Generic;
using System.Linq;
using V = System.Numerics.Vector2;

// Every row of the tables in docs/guide.md, on the keyboard and on a gamepad.
internal sealed partial class Scenarios
{
    private void Buttons()
    {
        foreach (bool gamepad in new[] { false, true })
        {
            GD.Print(gamepad ? "Buttons of the gamepad" : "Keys");
            Controls.Pretended = gamepad ? [0] : null;
            Resumed();
            WithTheBall();
            Changed();
            Defending();
            DeadBall();
            FromTheSpot();
            Breaks();
        }
        Controls.Pretended = null;
        Once();
    }

    // Each press plays the ball once, through the game itself and not only the match: whoever receives it waits for a press of his own.
    private void Once()
    {
        foreach (var button in new[] { Button.Pass, Button.Through, Button.Cross })
        {
            int passes = 0, again = 0, others = 0;
            for (uint seed = 1; seed <= 4; seed++)
            {
                Game.Prepare(seed);
                m = Game.match;
                Hold(Game.home);
                Game.home.Clear();
                // Ticks since the press, below 0 while nobody has pressed, and the kicks since then.
                int since = -1, kicks = 0, had = 0, from = -1;
                Button way = Button.Right;
                m.Contacted += e =>
                {
                    if (e.Save || e.Kind == Kick.None || e.Player > 10 || since < 0) return;
                    if (++kicks == 1) { passes++; from = e.Player; }
                    else if (m.Players[e.Player].KickHuman) again++;
                    else others++;
                };
                for (int i = 0; i < 9000; i++)
                {
                    bool ours = m.State == Phase.Play && !m.Placed && m.Carrier is > 0 and < 11 && m.Carrier == m.Selected[0];
                    had = ours ? had + 1 : 0;
                    if (since < 0 ? had > 40 : since > 240 || m.State != Phase.Play || m.Carrier > 10)
                    {
                        since = since < 0 ? 0 : -1;
                        (kicks, had) = (0, 0);
                        way = new[] { Button.Up, Button.Right, Button.Down, Button.Left }[i / 7 % 4];
                    }
                    // A tap, with the direction held a little longer.
                    Hold(Game.home, since is >= 0 and < 9 ? [way, button] : since is >= 0 and < 20 ? [way] : []);
                    Game.Step(Game.home.Read(false, m), null);
                    if (since >= 0) since++;
                }
            }
            Hold(Game.home);
            Check(passes > 10 && again + others == 0, $"{button}: {passes} presses, {again} times the next man played it on with the same press, {others} times by himself");
        }
    }

    private readonly Controls side = new(false);

    // Presses the buttons step by step and returns the orders of each tick. The match itself stands by, or plays along.
    private List<Command> Press(bool along, params (int Ticks, Button[] Held)[] steps)
    {
        var orders = new List<Command>();
        foreach (var (ticks, held) in steps)
        {
            Hold(side, held);
            for (int i = 0; i < ticks; i++)
            {
                var c = side.Read(false, m);
                orders.Add(c);
                m.Step(along ? c : default(Command));
            }
        }
        return orders;
    }

    private void Ready()
    {
        Hold(side);
        side.Clear();
        if (side.Read(false, m) is not { Action: Act.None, Trick: Trick.None }) throw new InvalidOperationException("An order without a button");
    }

    // Back from the menu: what was pressed there means nothing in the match, neither while it is held nor when it is let go.
    private void Resumed()
    {
        foreach (Button[] held in new Button[][] { [], [Button.Pass], [Button.Shoot], [Button.Switch], [Button.Press], [Button.Switch, Button.Press] })
        {
            Arena();
            Hold(side, held);
            side.Clear();
            var orders = Press(false, (6, held), (6, []));
            Check(orders.All(o => o.Action == Act.None && o.Trick == Trick.None), $"after a pause with {(held.Length == 0 ? "nothing" : string.Join(" and ", held))} held: {string.Join(" ", orders.Select(o => o.Action).Where(a => a != Act.None).DefaultIfEmpty())}");
        }
    }

    private void WithTheBall()
    {
        List<Command> Sequence(params (int Ticks, Button[] Held)[] steps)
        {
            Arena();
            Ready();
            return Press(false, [.. steps, (8, [])]);
        }
        List<Command> Play(int hold, params Button[] held) => Sequence((hold, held));
        // The order given, and the style in which it was finally asked for.
        void Gives(string what, List<Command> orders, Act act, Style style = Style.Normal, Trick trick = Trick.None)
        {
            var c = orders.Find(o => o.Action != Act.None || o.Trick != Trick.None);
            var last = orders.LastOrDefault(o => o.Style != Style.Normal).Style;
            Check(c.Action == act && last == style && c.Trick == trick, $"{what}: {c.Action} {last} {c.Trick}");
        }
        Check(Play(6, Button.Up)[3].Move.Y > .9f && Play(6, Button.Down)[3].Move.Y < -.9f && Play(6, Button.Left)[3].Move.X < -.9f && Play(6, Button.Right)[3].Move.X > .9f, "left stick: moves in four directions");
        Check(Play(6, Button.Sprint)[3].Sprint && Play(6, Button.Shield)[3].Jockey, "RT sprints, LT shields");
        Gives("A", Play(6, Button.Pass), Act.Pass);
        Gives("B", Play(6, Button.Shoot), Act.Shoot);
        Gives("X", Play(6, Button.Cross), Act.Loft);
        Gives("Y", Play(6, Button.Through), Act.Through);
        Gives("LB", Play(6, Button.Switch), Act.Switch);
        float Hard(int hold) => Play(hold, Button.Shoot).Where(o => o.Action == Act.Shoot).Max(o => o.Power);
        Check(Hard(Controls.FullCharge) > .98f && Hard(6) < .5f, $"holding longer shoots harder ({Hard(6):F2}, {Hard(Controls.FullCharge):F2})");
        Check(Play(6, Button.Pass).FindIndex(o => o.Action == Act.Pass) <= 1, "a pass starts on the press, not on the release");
        Arena();
        Hold(Game.home);
        Game.home.Clear();
        Game.home.Read(false, m);
        Hold(Game.home, Button.Pass);
        Hold(Game.home);
        Check(Enumerable.Range(0, 3).Any(_ => Game.home.Read(false, m).Action == Act.Pass), "a tap that is over before the next tick still passes");
        Check(Play(6, Button.Switch, Button.Pass).Exists(o => o.GiveGo && o.Action == Act.Pass), "LB + A runs on for the return");
        Gives("RB + A", Play(6, Button.Press, Button.Pass), Act.Pass, Style.Driven);
        Gives("RB + X", Play(6, Button.Press, Button.Cross), Act.Loft, Style.Driven);
        Gives("RB + Y", Play(6, Button.Press, Button.Through), Act.Through, Style.Driven);
        Gives("LB + X", Play(6, Button.Switch, Button.Cross), Act.Loft, Style.High);
        Gives("LB + Y", Play(6, Button.Switch, Button.Through), Act.Through, Style.Chip);
        Gives("LB + RB + Y", Play(6, Button.Switch, Button.Press, Button.Through), Act.Through, Style.Power);
        Gives("LB + RB + X", Play(6, Button.Switch, Button.Press, Button.Cross), Act.Loft, Style.Power);
        Gives("Y twice", Sequence((6, [Button.Through]), (1, []), (3, [Button.Through])), Act.Through, Style.Low);
        // Out on the wing the same button crosses.
        List<Command> Wide(params (int Ticks, Button[] Held)[] steps)
        {
            Arena();
            var p = m.Players[9];
            (p.P, m.Ball) = (new V(34, 24), new Ball { P = new V(34.5f, 24), H = MathGame.R });
            m.GiveBall(9);
            Ready();
            return Press(false, [.. steps, (8, [])]);
        }
        Gives("X on the wing", Wide((6, [Button.Cross])), Act.Cross);
        Gives("RB + X on the wing", Wide((6, [Button.Press, Button.Cross])), Act.Cross, Style.Low);
        Gives("LB + X on the wing", Wide((6, [Button.Switch, Button.Cross])), Act.Cross, Style.High);
        Gives("X twice on the wing", Wide((6, [Button.Cross]), (1, []), (3, [Button.Cross])), Act.Cross, Style.Ground);
        Gives("RB + B", Play(6, Button.Press, Button.Shoot), Act.Shoot, Style.Finesse);
        Gives("LB + B", Play(6, Button.Switch, Button.Shoot), Act.Shoot, Style.Chip);
        Gives("LB + RB + B", Play(6, Button.Switch, Button.Press, Button.Shoot), Act.Shoot, Style.Power);
        Gives("B then B", Sequence((6, [Button.Shoot]), (1, []), (3, [Button.Shoot])), Act.Shoot, Style.Low);
        Gives("RB + B then B", Sequence((6, [Button.Press, Button.Shoot]), (1, [Button.Press]), (3, [Button.Press, Button.Shoot])), Act.Shoot, Style.Low);
        // The order for the shot or the cross goes out with the press; A during that backswing is still the fake.
        Check(Sequence((6, [Button.Shoot]), (4, [Button.Shoot, Button.Pass])).Exists(o => o.Trick == Trick.FakeShot), "B then A: FakeShot");
        Check(Sequence((6, [Button.Switch, Button.Cross]), (4, [Button.Cross, Button.Pass])).Exists(o => o.Trick == Trick.FakeShot), "X then A: FakeShot");
        Gives("right stick flicked sideways", Play(6, Button.LookUp), Act.None, trick: Trick.Feint);
        Gives("right stick held sideways", Play(40, Button.LookUp), Act.None, trick: Trick.Roll);
        Gives("right stick up", Play(6, Button.LookRight), Act.None, trick: Trick.Stepover);
        Gives("right stick down", Play(6, Button.LookLeft), Act.None, trick: Trick.Drag);
        Gives("LB + right stick", Play(6, Button.Switch, Button.LookUp), Act.None, trick: Trick.Spin);
        Gives("RT + right stick", Play(6, Button.Sprint, Button.LookRight), Act.None, trick: Trick.Knock);
        Gives("RB tapped", Play(6, Button.Press), Act.Support);
        // The ball on its way to him.
        Arena();
        m.Players[9].P = new V(10, 0);
        m.Ball = new Ball { P = V.Zero, H = MathGame.R, Velocity = new V(14, 0) };
        m.GiveBall(9);
        m.Step(new Command { Action = Act.Pass, Power = .5f });
        Ready();
        for (int i = 0; i < 90 && m.Carrier >= 0; i++) m.Step(default(Command));
        Check(m.Carrier < 0 && Press(false, (20, [Button.Press]))[^1].Press, "RB held as the ball arrives lets it run");
        // The D-pad: every way opens a page, and the next press chooses from it.
        Button[] ways = [Button.TacticUp, Button.TacticLeft, Button.TacticDown, Button.TacticRight];
        Call Asked(params Button[] taps) => Sequence([.. taps.SelectMany(t => new (int, Button[])[] { (2, [t]), (2, []) })]).Find(o => o.Call != Call.None).Call;
        var up = ways.Select(w => Asked(Button.TacticUp, w)).ToArray();
        var left = ways.Select(w => Asked(Button.TacticLeft, w)).ToArray();
        Check(up.SequenceEqual([Call.Trap, Call.Hunt, Call.Swap, Call.Join]), $"D-pad up: {string.Join(", ", up)}");
        Check(left.SequenceEqual([Call.Counter, Call.Possession, Call.LongBall, Call.Pressure]), $"D-pad left: {string.Join(", ", left)}");
        Check(Asked(Button.TacticRight, Button.TacticLeft) == Call.Calmer && Asked(Button.TacticRight, Button.TacticRight) == Call.Bolder, "D-pad right: more cautious, more attacking");
        // A tired man makes room for the best on the bench.
        Arena();
        Ready();
        Check(Press(false, (2, [Button.TacticDown]), (2, []), (2, [Button.TacticDown]), (2, [])).Exists(o => o.Call != Call.None) == (m.Fresher(0).Id >= 0), "D-pad down twice brings on a substitute, if one is due");
    }

    private void Defending()
    {
        // An opponent brings the ball towards the man at the controls.
        void Meet()
        {
            Arena();
            var (p, opponent) = (m.Players[m.Selected[0]], m.Players[20]);
            (opponent.P, opponent.Face, opponent.Velocity) = (p.P + new V(6, 0), -V.UnitX, new V(-3, 0));
            (p.Face, p.Velocity) = (V.UnitX, new V(4, 0));
            m.Ball = new Ball { P = opponent.P - V.UnitX * .6f, H = MathGame.R, Velocity = opponent.Velocity };
            m.GiveBall(20);
        }
        List<Command> Defend(params (int Ticks, Button[] Held)[] steps)
        {
            Meet();
            Ready();
            return Press(false, [.. steps, (3, [])]);
        }
        bool Holds(Func<Command, bool> what, params Button[] held) => what(Defend((4, held))[2]);
        Check(Holds(c => c.Contain, Button.Pass) && Holds(c => c.Press, Button.Press) && Holds(c => c.Rush, Button.Through) && Holds(c => c.Jockey, Button.Shield) && Holds(c => c.Sprint, Button.Sprint),
            "A contains, RB sends a second man, Y calls the keeper, LT jockeys, RT sprints");
        Check(Defend((3, [Button.Shoot])).Exists(c => c.Action == Act.Tackle), "B tackles");
        // The other side has just passed: the ball is travelling and nobody is the carrier.
        Meet();
        Ready();
        m.Players[21].P = m.Players[20].P + new V(0, 14);
        m.Step(new Command(), new Command { Action = Act.Pass, Power = .4f, Move = V.UnitY });
        for (int i = 0; i < 40 && m.Carrier >= 0; i++) m.Step(new Command(), new Command());
        Check(m.Carrier < 0 && Press(false, (3, [Button.Shoot])).Exists(c => c.Action == Act.Tackle), "B still tackles while their pass is travelling");
        Check(!Press(false, (3, [Button.Shoot])).Exists(c => c.Action == Act.Shoot), "B does not shoot while their pass is travelling");
        Check(Defend((22, [Button.Shoot]))[^4].Pull && !Defend((3, [Button.Shoot])).Exists(c => c.Pull), "B held pulls the shirt, B tapped does not");
        Check(Defend((2, [Button.Switch])).Exists(c => c.Action == Act.Switch), "LB changes the player");
        Check(Defend((6, [Button.LookUp])).Exists(c => c.Action == Act.Switch && c.Look.Y > .9f), "the right stick changes to the player that way");
        // With the match playing along: he slides, and the second press gets him up sooner.
        int Lying(bool again)
        {
            Meet();
            Ready();
            int who = m.Selected[0];
            bool Down() => m.Players[who].Slide > 0 || m.Players[who].Grounded(m.Tick);
            Press(true, (2, [Button.Cross]), (30, []));
            Check(Down(), "X slides");
            int ticks = 0;
            for (; ticks < 400 && Down(); ticks++) Press(true, (1, again && ticks < 2 ? [Button.Cross] : []));
            return ticks;
        }
        int slow = Lying(false), quick = Lying(true);
        Check(quick < slow - 10, $"X again gets him up early, after {quick} ticks instead of {slow}");
    }

    // What a kick becomes that is changed while its button is down, with the match playing along: a shot from 18 metres with nobody near.
    private void Changed()
    {
        (Style Style, V Aim, float Power, bool Fake, int Ticks) Kicked(int hold, Button kick, V at, params (int From, int To, Button Key)[] more)
        {
            Arena();
            foreach (var other in m.Players) if (other.Id != 9) (other.P, other.Velocity) = (Park(other.Id), default);
            var p = m.Players[9];
            (p.P, p.Velocity, p.Face, m.Ball) = (at, new V(4, 0), V.UnitX, new Ball { P = at + new V(.5f, 0), H = MathGame.R, Velocity = new V(4, 0) });
            m.GiveBall(9);
            Ready();
            for (int t = 0; t < hold + 60; t++)
            {
                Hold(side, [.. more.Where(k => t >= k.From && t < k.To).Select(k => k.Key), .. t < hold ? new[] { kick } : []]);
                m.Step(side.Read(false, m), default(Command));
                if (p.Trick == Trick.FakeShot) return (default, default, 0, true, t);
                if (p.LastAction == m.Tick) return (p.KickStyle, p.KickAim, p.KickPower, false, t - hold);
            }
            return (default, default, 0, false, 999);
        }
        V box = new(34, 0), middle = new(0, 0);
        foreach (int hold in new[] { 6, 12, 24, 40 })
        {
            int late = hold / 2;
            var placed = Kicked(hold, Button.Shoot, box, (0, 99, Button.Right), (late, 99, Button.Up));
            Check(placed.Aim.Y > .5f, $"held {hold} ticks, a direction added after {late} counts for the shot: {placed.Aim}");
            var turned = Kicked(hold, Button.Pass, middle, (0, late, Button.Right), (late, 99, Button.Up));
            Check(turned.Aim.Y > .9f && MathF.Abs(turned.Aim.X) < .1f, $"held {hold} ticks, a pass goes where the stick points at the end: {turned.Aim}");
            Check(Kicked(hold, Button.Shoot, box, (late, hold, Button.Press)).Style == Style.Finesse, $"held {hold} ticks, RB after {late} makes it a finesse shot");
            Check(Kicked(hold, Button.Shoot, box, (hold + 2, hold + 6, Button.Shoot)).Style == Style.Low, $"held {hold} ticks, B again keeps it low");
            Check(Kicked(hold, Button.Shoot, box, (hold + 2, hold + 6, Button.Pass)).Fake, $"held {hold} ticks, A turns it into a fake");
            var (pass, shot) = (Kicked(hold, Button.Pass, middle), Kicked(hold, Button.Shoot, box));
            Check(pass.Ticks <= Math.Max(4, 20 - hold) && shot.Ticks <= Math.Max(11, 28 - hold), $"held {hold} ticks, the pass leaves {pass.Ticks} and the shot {shot.Ticks} ticks after the release");
        }

        // A ball that nobody has. The keeper has parried it, or it comes down out of the air: it can be shot, crossed and passed first time.
        Act Pressed(Button button) => Press(false, (3, [button])).Select(o => o.Action).FirstOrDefault(a => a != Act.None);
        foreach (var (button, act) in new[] { (Button.Shoot, Act.Shoot), (Button.Pass, Act.Pass), (Button.Through, Act.Through) })
        {
            Arena();
            m.GiveBall(11);
            m.Release(new Ball { P = new(40, 0), H = MathGame.R, Velocity = new(-3, 1) });
            Ready();
            Check(Pressed(button) == act, $"{button} plays a ball the keeper has let go");
            Arena();
            var foe = m.Players[20];
            m.Ball = new Ball { P = foe.P + .5f * foe.Face, H = MathGame.R };
            m.GiveBall(20);
            m.Step(default(Command), new Command { Action = Act.Loft, Power = .6f, Move = foe.Face });
            for (int i = 0; i < 90 && m.Carrier >= 0; i++) m.Step(default(Command), new Command());
            Ready();
            Check(m.Carrier < 0 && m.Ball.Lift > 3 && Pressed(button) == act, $"{button} plays a high ball of the other side");
        }
    }

    private void DeadBall()
    {
        void Place(Phase kind, V spot, int team = 0)
        {
            Arena();
            m.Stage(kind, team, spot);
            Ready();
            for (int i = 0; i < 2000 && !m.Placed; i++) Press(true, (1, []));
        }
        V near = new(30, 5), wide = new(36, 24);
        Place(Phase.FreeKick, near);
        var before = m.Routine;
        Press(true, (30, [Button.Up]));
        Check(m.Routine.Mark.Y > before.Mark.Y + .5f, "free kick: the left stick aims");
        Press(true, (30, [Button.LookUp]), (30, [Button.LookLeft]));
        Check(Math.Abs(m.Routine.Curl - before.Curl) > .1f && Math.Abs(m.Routine.Dip - before.Dip) > .1f, "the right stick bends it and lets it dip");
        float high = m.Routine.High;
        Press(true, (30, [Button.Right]));
        Check(m.Routine.High > high + .2f, "away from the taker is higher");
        // Before the ball is gone the order is kept with the taker, who runs up.
        Command Taken(Phase kind, V spot, params Button[] held)
        {
            Place(kind, spot);
            Press(true, (8, held), (4, []));
            return m.Routine.Order;
        }
        var (shot, hard) = (Taken(Phase.FreeKick, near, Button.Shoot), Taken(Phase.FreeKick, near, Button.Switch, Button.Shoot));
        Check(shot.Action == Act.Shoot && shot.Style == Style.Normal && hard.Action == Act.Shoot && hard.Style != Style.Normal, $"B shoots, LB + B shoots hard ({hard.Style})");
        float bend = m.Routine.Curl, aim = m.Routine.Mark.Y;
        Press(true, (12, [Button.Up, Button.LookUp]));
        Check(m.Routine.Running && Math.Abs(m.Routine.Curl - bend) > .1f && m.Routine.Mark.Y > aim + .1f, "both sticks still count during the run-up");
        // A goal kick is aimed like a cross, all over the pitch.
        Place(Phase.GoalKick, new(-47, 5));
        var (long1, far) = (m.Long, m.Routine.Mark);
        Press(true, (40, [Button.Down]));
        var moved = m.Routine.Mark;
        Press(true, (8, [Button.Cross]), (4, []));
        Check(long1 && moved.Y < far.Y - 4 && m.Routine.Order.Action == Act.Cross, "goal kick: the left stick moves the mark, X sends it there");
        foreach (var kind in new[] { Phase.FreeKick, Phase.Corner })
        {
            V spot = kind == Phase.Corner ? new(MathGame.End - .45f, 33.55f) : wide;
            string name = kind == Phase.Corner ? "corner" : "wide free kick";
            Check(Taken(kind, spot, Button.Cross).Action is Act.Cross or Act.Loft && Taken(kind, spot, Button.Pass).Action == Act.Pass, $"{name}: X crosses, A plays it short");
            Place(kind, spot);
            Press(true, (4, [Button.Shield]));
            bool called = m.Routine.Short >= 0;
            Press(true, (3, [Button.Switch]), (4, []));
            Check(called && m.Routine.Caller >= 0 && m.Selected[0] == m.Routine.Caller, $"{name}: LT calls a man short, LB takes over a man in the box");
        }

        // The other side's free kick: the wall.
        Place(Phase.FreeKick, -near, 1);
        Press(true, (20, [Button.Shield]));
        float left = m.Routine.Across;
        Press(true, (40, [Button.Sprint]));
        Check(left > .05f && m.Routine.Across < left - .1f, "wall: LT and RT move it sideways");
        Press(true, (30, [Button.Press]));
        Check(m.Routine.Creep > .05f, "RB creeps forward");
        Press(true, (2, [Button.Pass]));
        Check(m.Routine.Charge, "A sends a man out");
        Press(true, (2, [Button.Through]));
        float leap = 0;
        for (int i = 0; i < 60; i++)
        {
            Press(true, (1, []));
            for (int k = 1; k < 11; k++) leap = Math.Max(leap, Match.Rise(m.Players[k], m.Tick));
        }
        Check(leap > .2f, $"Y jumps ({leap:F2} m)");
    }

    private void FromTheSpot()
    {
        void Place(int team)
        {
            Arena();
            m.Stage(Phase.Penalty, team, default);
            Ready();
            Press(true, (70, []));
        }
        Place(0);
        var before = m.Routine;
        Press(true, (30, [Button.LookUp]), (30, [Button.LookLeft]));
        Check(Math.Abs(m.Routine.Angle - before.Angle) > .1f && Math.Abs(m.Routine.Back - before.Back) > .2f, "penalty: the right stick chooses the run-up");
        // How long he takes to the ball.
        int Reaches(params Button[] pace)
        {
            Place(0);
            Press(true, (10, [Button.Right]));
            Press(true, (6, [.. pace, Button.Shoot]));
            for (int i = 0; i < 700; i++)
            {
                if (m.Ball.Velocity.X > 5) return i;
                Press(true, (1, pace));
            }
            return 999;
        }
        int walk = Reaches(), slow = Reaches(Button.Shield), quick = Reaches(Button.Sprint);
        Check(walk < 700 && slow > walk + 5 && quick < walk - 5, $"B starts it and shoots, LT slows it, RT speeds it up ({walk}, {slow}, {quick} ticks)");
        Place(0);
        Press(true, (1, [Button.Shoot]), (12, [Button.Shoot, Button.Up]));
        Check(m.Routine.Mark.Y > .2f, "the left stick aims, also on the way");
        // The keeper.
        Place(1);
        var keeper = m.Players[0];
        float place = keeper.P.Y;
        Press(true, (40, [Button.Up]));
        Check(keeper.P.Y > place + .1f, "the keeper moves with the left stick");
        bool dived = false;
        for (int i = 0; i < 1500 && !dived && m.State == Phase.Penalty; i++)
        {
            Press(true, (1, [Button.LookUp]));
            dived = keeper.DiveTick > m.Tick - 60 && keeper.DiveTick > 0;
        }
        Check(dived, "and dives with the right one");
    }

    // What ends a scene and what stops a match goes through the game itself.
    private void Breaks()
    {
        Arena();
        m.Stage(Phase.Corner, 0, new(MathGame.End - .45f, 33.55f));
        bool pad = Controls.Pretended != null;
        Game.Prepare(7);
        Game.Enter(Game.Stage.Live);
        Game.GetViewport().PushInput(pad ? new InputEventJoypadButton { ButtonIndex = JoyButton.Start, Pressed = true } : new InputEventKey { Keycode = Key.Escape, Pressed = true });
        Check(Game.stage == Game.Stage.Paused, pad ? "Start pauses" : "Escape pauses");
        m = Game.match;
        while (m.State != Phase.Interval) m.Step(default(Command), null);
        Ready();
        int rest = m.Break;
        Press(true, (3, []), (3, [Button.Pass]));
        Check(m.State != Phase.Interval || m.Break < rest - 100, "A cuts a break short");
        Hold(side);
        Game.Enter(Game.Stage.Menu);
    }
}
