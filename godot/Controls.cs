using Godot;
using FootballSim;
using System;
using V = System.Numerics.Vector2;

// The buttons of one player, laid out like a gamepad. The order is that of the list of keys on the page Controls.
internal enum Button
{
    Pass, Shoot, Cross, Through, Switch, Press, Sprint, Shield, Up, Left, Down, Right, LookUp, LookLeft, LookDown, LookRight,
    TacticUp, TacticLeft, TacticDown, TacticRight
}

// Turns the buttons of one player into a Command per tick. The layout is the Classic one of the FIFA and FC series, which whoever has played one of them has
// in his thumbs. Guide in Interface lists all of it for the player.
internal sealed class Controls(bool away)
{
    public const int FullCharge = 54;
    private const int Count = 20;
    // In ticks: how long the right stick is given to settle on a direction, after how long a push to the side is held and no flick, up to when a shoulder button was
    // only tapped, how soon a button has to be pressed again to change a kick, and how long the tactics stay open.
    private const int Settled = 3, Lasting = 11, Tapped = 18, Again = 60, Open = 300;
    // As far out as this the right stick means it.
    private const float Push = .5f;
    private static readonly JoyButton[] PadButtons = [JoyButton.A, JoyButton.B, JoyButton.X, JoyButton.Y, JoyButton.LeftShoulder, JoyButton.RightShoulder];
    private static readonly JoyButton[] Cross = [JoyButton.DpadUp, JoyButton.DpadLeft, JoyButton.DpadDown, JoyButton.DpadRight];
    // What is behind each way of the D-pad, in the order up, left, down, right: the orders of the moment, the plans, and how bold the team is. Down has the
    // substitute that would help most.
    private static readonly Call[][] Calls =
        [[Call.Trap, Call.Hunt, Call.Swap, Call.Join], [Call.Counter, Call.Possession, Call.LongBall, Call.Pressure], [], [Call.None, Call.Calmer, Call.None, Call.Bolder]];
    // The home side plays on the letters, the away side on the number pad.
    public readonly Key[] Bindings = away
        ? [Key.Kp2, Key.Kp6, Key.Kp4, Key.Kp8, Key.Kp7, Key.Kp9, Key.Kp0, Key.KpPeriod, Key.Up, Key.Left, Key.Down, Key.Right, Key.Home, Key.Delete, Key.End, Key.Pagedown, Key.KpDivide, Key.KpMultiply, Key.KpSubtract, Key.KpAdd]
        : [Key.K, Key.L, Key.J, Key.I, Key.U, Key.O, Key.Shift, Key.Space, Key.W, Key.A, Key.S, Key.D, Key.T, Key.F, Key.G, Key.H, Key.Key1, Key.Key2, Key.Key3, Key.Key4];
    // tapped: pressed since the last tick. Whoever has let go again by the next one has pressed all the same, however few pictures there are.
    private readonly bool[] held = new bool[Count], before = new bool[Count], tapped = new bool[Count];
    private ActionBuffer buffer;
    private int charge, looking, repeat, pressing, pressed, calling, holding, open;
    private Act charging = Act.None;
    private Style style;
    private float released;
    private bool go, combined, strafing, alone, spent, fresh;
    private Button struck;
    private V pushed;
    private Call[]? page;
    public Assist Assist = Assist.Assisted;
    // The side it plays: online the first player may have the away side.
    public int Team = away ? 1 : 0;
    // Whether a gamepad was the last thing in this player's hands.
    public bool Gamepad { get; private set; }
    public float Power => charge / (float)FullCharge;
    // The kick that is being charged. Until there is one, a pass is what most people have in mind.
    public Act Meant => charging == Act.None ? Act.Pass : charging;
    public V Aim { get; private set; }
    // The shot being charged, as Send would give it. Power is .34 before the button is pressed.
    public Command Shot => charging == Act.Shoot || buffer.Pending == Act.Shoot
        ? new() { Power = .34f + .66f * (charging == Act.Shoot ? Power : released), Style = style } : new() { Power = .34f };
    // What the D-pad offers while one of its pages is open, and whether that is the substitute.
    public Call[]? Offer => page;
    public bool Subs => page is { Length: 0 };

    // Stands for the gamepads that are connected while the tests play without any.
    internal static Godot.Collections.Array<int>? Pretended;

    internal static JoyButton OnPad(Button b) => (int)b < PadButtons.Length ? PadButtons[(int)b] : b >= Button.TacticUp ? Cross[b - Button.TacticUp] : JoyButton.Invalid;

    // Which gamepad is this player's, or -1.
    internal int Pad(bool shared)
    {
        var ids = Pretended ?? Input.GetConnectedJoypads();
        // A single gamepad belongs to the away side when two play.
        if (ids.Count == 0 || shared && !away && ids.Count == 1) return -1;
        return ids[away && ids.Count > 1 ? 1 : 0];
    }

    // Where the stick or the cross of any gamepad points in the menus, as the button of the cross, and whether it is the stick. now: where it pointed until now. A stick
    // has to go out half its way to count and come back most of it to let go, and near a diagonal it stays with the way it had, so that a thumb that is not quite
    // straight does not wander off sideways. Shares of its way, by feel.
    internal static (JoyButton Way, bool Stick) Pointing(JoyButton now)
    {
        const float Out = .55f, Back = .3f, Clear = 1.7f;
        foreach (int pad in Pretended ?? Input.GetConnectedJoypads())
        {
            if (now != JoyButton.Invalid && Input.IsJoyButtonPressed(pad, now)) return (now, false);
            foreach (var button in Cross) if (Input.IsJoyButtonPressed(pad, button)) return (button, false);
            float x = Axis(pad, JoyAxis.LeftX), y = Axis(pad, JoyAxis.LeftY), wide = Mathf.Abs(x), high = Mathf.Abs(y);
            if (Mathf.Max(wide, high) < (now != JoyButton.Invalid ? Back : Out)) continue;
            bool was = now is JoyButton.DpadLeft or JoyButton.DpadRight, across = now == JoyButton.Invalid ? wide > high : was ? wide * Clear > high : wide > high * Clear;
            return (across ? x > 0 ? JoyButton.DpadRight : JoyButton.DpadLeft : y > 0 ? JoyButton.DpadDown : JoyButton.DpadUp, true);
        }
        return (JoyButton.Invalid, false);
    }

    private bool Held(Button b) => held[(int)b];
    private bool Pressed(Button b) => held[(int)b] && !before[(int)b];
    private bool Released(Button b) => !held[(int)b] && before[(int)b];

    private static float Axis(int pad, JoyAxis axis) => pad < 0 ? 0 : Input.GetJoyAxis(pad, axis);

    private static V Stick(int pad, JoyAxis x, JoyAxis y)
    {
        var stick = new V(Axis(pad, x), -Axis(pad, y));
        return stick.Length() < .18f ? default : stick;
    }

    public void Clear()
    {
        charge = looking = pressing = calling = holding = 0;
        repeat = Again;
        charging = Act.None;
        buffer.Clear();
        page = null;
        Array.Clear(tapped);
        go = alone = spent = false;
        Gamepad = Prompts.Pad;
        // A button still down from a menu counts neither as pressed nor, once it is let go, as released.
        fresh = combined = true;
    }

    // The ball has been played: whatever was still pending for it is dropped.
    public void Played(Touch touch)
    {
        if (touch is not (Touch.Laces or Touch.Instep or Touch.Header or Touch.Tackle)) return;
        charge = 0;
        charging = Act.None;
        spent = false;
        buffer.Clear();
    }

    // A key or a button of a gamepad has just gone down.
    public void Tap(Key key, JoyButton button, int device, bool shared)
    {
        for (int i = 0; i < Count; i++) tapped[i] |= key != Key.None && key == Bindings[i] || button != JoyButton.Invalid && button == OnPad((Button)i) && device == Pad(shared);
    }

    // shared: two people play on this machine. steer turns the stick when the camera stands behind a set piece.
    public Command Read(bool shared, Match match, Func<V, V>? steer = null)
    {
        int pad = Pad(shared), team = Team;
        held.CopyTo(before, 0);
        bool keys = false, buttons = Axis(pad, JoyAxis.TriggerRight) > .4f || Axis(pad, JoyAxis.TriggerLeft) > .4f || Stick(pad, JoyAxis.LeftX, JoyAxis.LeftY) != default;
        for (int i = 0; i < Count; i++)
        {
            var button = OnPad((Button)i);
            bool key = Input.IsKeyPressed(Bindings[i]), pressed = pad >= 0 && button != JoyButton.Invalid && Input.IsJoyButtonPressed(pad, button);
            held[i] = key || pressed || tapped[i];
            tapped[i] = false;
            keys |= key;
            buttons |= pressed;
        }
        if (keys != buttons) Gamepad = buttons;
        held[(int)Button.Sprint] |= Axis(pad, JoyAxis.TriggerRight) > .4f;
        held[(int)Button.Shield] |= Axis(pad, JoyAxis.TriggerLeft) > .4f;
        if (fresh) held.CopyTo(before, 0);
        fresh = false;
        float Key(Button b) => Held(b) ? 1 : 0;
        V move = MathGame.Limit(Stick(pad, JoyAxis.LeftX, JoyAxis.LeftY) + new V(Key(Button.Right) - Key(Button.Left), Key(Button.Up) - Key(Button.Down)), 1);
        V right = MathGame.Limit(Stick(pad, JoyAxis.RightX, JoyAxis.RightY)
            + new V(Key(Button.LookRight) - Key(Button.LookLeft), Key(Button.LookUp) - Key(Button.LookDown)), 1);
        if (steer != null) (move, right) = (steer(move), steer(right));
        Aim = move;
        repeat++;
        pressing = Held(Button.Press) ? pressing + 1 : 0;
        calling = Held(Button.Switch) ? calling + 1 : 0;
        holding = Held(Button.Shoot) ? holding + 1 : 0;
        var order = new Command { Move = move, Sprint = Held(Button.Sprint), Jockey = Held(Button.Shield), Assist = Assist };
        Tactics(ref order, match);
        // Nobody but the taker and the wall has anything to do while the ball is dead.
        bool dead = match.State is Phase.Throw or Phase.Corner or Phase.GoalKick or Phase.FreeKick || match.Placed, ours = match.Last / 11 == team;
        bool penalty = match.State is Phase.Penalty or Phase.Shootout;
        // While the ball is out of play, sprint and pass bring on the substitute that the picture offers.
        if (match.Halted && Held(Button.Sprint) && Pressed(Button.Pass) && match.Fresher(team) is (>= 0 and var tired, var bench))
        {
            Bring(ref order, match, tired, bench);
            return order;
        }
        if (match.State != Phase.Play && !dead && !penalty)
        {
            // The same button that confirms in the menus cuts a stoppage short.
            order.Skip = Pressed(Button.Pass);
            return order;
        }
        if (Pressed(Button.Switch)) combined = false;
        // The run-up and the keeper's dive follow the right stick itself.
        if (dead && ours || penalty) order.Look = right;
        if (penalty)
        {
            if (match.PenaltyTeam == team) FromSpot(ref order, match);
            return order;
        }
        bool defending = dead ? !ours : match.Against(team);
        if (defending) Defend(ref order, right, dead);
        else if (match.State == Phase.Play)
        {
            Strike(ref order, match, Button.Pass, Button.Through);
            if (!dead) Attack(ref order, right, match, team);
            if (Released(Button.Switch) && !combined) buffer.Queue(Act.Switch);
        }
        return Send(order, match.State == Phase.Play);
    }

    // Each way of the D-pad opens a page, and the next press chooses from it.
    private void Tactics(ref Command order, Match match)
    {
        if (page != null && --open <= 0) page = null;
        for (int i = 0; i < 4; i++)
        {
            if (!Pressed(Button.TacticUp + i)) continue;
            var (now, side) = (page, match.Fresher(Team));
            page = null;
            if (now == null)
            {
                if (i != 2 || side.Id >= 0) (page, open) = (Calls[i], Open);
            }
            else if (now.Length > 0) order.Call = now[i];
            else if (i == 2 && side.Id >= 0) Bring(ref order, match, side.Id, side.Bench);
            return;
        }
    }

    private static void Bring(ref Command order, Match match, int tired, int bench)
    {
        var change = Match.Bring(bench, match.Players[tired]);
        (order.Call, order.Power) = (change.Call, change.Power);
    }

    private void Defend(ref Command order, V right, bool dead)
    {
        charging = Act.None;
        charge = 0;
        order.Contain = Held(Button.Pass);
        order.Press = Held(Button.Press);
        order.Rush = dead ? Pressed(Button.Through) : Held(Button.Through);
        order.Pull = holding > 14;
        if (Pressed(Button.Switch)) buffer.Queue(Act.Switch);
        if (Pushed(right, Settled, out _))
        {
            order.Look = pushed;
            buffer.Queue(Act.Switch);
        }
        if (dead) return;
        if (Pressed(Button.Shoot)) buffer.Queue(Act.Tackle);
        if (Pressed(Button.Cross)) buffer.Queue(Act.Slide);
        // With RB he goes in hard.
        if (buffer.Pending is Act.Tackle or Act.Slide) style = Held(Button.Press) ? Style.Power : Style.Normal;
    }

    // The kick buttons: which kick, how it is modified, and how hard.
    private void Strike(ref Command order, Match match, Button first, Button last)
    {
        var self = match.Players[match.Selected[Team]];
        bool lb = Held(Button.Switch), rb = Held(Button.Press);
        for (var b = first; b <= last; b++)
        {
            if (!Pressed(b)) continue;
            if (lb) combined = true;
            var under = self.Kicking(match.Tick) ? self.KickAct : charging;
            if (b == Button.Pass && under is Act.Shoot or Act.Cross or Act.Loft && match.State == Phase.Play && !match.Placed)
            {
                // Pass during another kick: that one was a bluff.
                charging = Act.None;
                charge = 0;
                buffer.Clear();
                order.Trick = Trick.FakeShot;
                order.Look = order.Move;
                return;
            }
            // The same button once more: a shot stays low, a cross goes along the ground and a through ball is dinked.
            if (b == Button.Shoot && (under == Act.Shoot || buffer.Pending == Act.Shoot) || b == struck && repeat < Again && b is Button.Cross or Button.Through)
            {
                order.Style = style = b == Button.Cross ? Style.Ground : Style.Low;
                repeat = Again;
                continue;
            }
            bool wide = Crossing(match, self);
            (struck, repeat) = (b, 0);
            buffer.Clear();
            charge = 0;
            charging = b switch { Button.Shoot => Act.Shoot, Button.Through => Act.Through, Button.Cross => wide ? Act.Cross : Act.Loft, _ => Act.Pass };
            style = Style.Normal;
            go = false;
        }
        if (charging == Act.None)
        {
            if (buffer.Remaining == 0) charge = 0;
            return;
        }
        // The shoulder buttons count at any time while the kick is charged.
        if (lb) combined = true;
        if ((lb || rb) && (style is not (Style.Low or Style.Ground) || charging == Act.Cross && style == Style.Low))
            style = charging switch
            {
                Act.Shoot => lb && rb ? Style.Power : lb ? Style.Chip : Style.Finesse,
                Act.Through => lb && rb ? Style.Power : lb ? Style.Chip : Style.Driven,
                Act.Cross => lb && rb ? Style.Power : lb ? Style.High : Style.Low,
                Act.Loft => lb && rb ? Style.Power : lb ? Style.High : Style.Driven,
                _ => rb ? Style.Driven : style
            };
        go |= charging == Act.Pass && lb;
        var button = charging switch { Act.Shoot => Button.Shoot, Act.Through => Button.Through, Act.Pass => Button.Pass, _ => Button.Cross };
        // The backswing starts on the press. As long as the button is down the match goes on changing the kick after these orders.
        ++charge;
        released = Power;
        buffer.Queue(charging);
        if (charge < FullCharge && Held(button)) return;
        charging = Act.None;
    }

    // A penalty: the press starts the run-up, on which the power grows for as long as the button is held. Held on beyond that it spoils the aim.
    // Pressed once more it keeps the ball down.
    private void FromSpot(ref Command order, Match match)
    {
        if (Pressed(Button.Shoot))
        {
            if (spent) order.Style = Style.Low;
            else (charging, charge, style) = (Act.Shoot, 0, Style.Normal);
        }
        if (charging != Act.Shoot) return;
        bool lb = Held(Button.Switch), rb = Held(Button.Press);
        if (lb || rb) style = lb && rb ? Style.Power : lb ? Style.Chip : Style.Finesse;
        if (match.Routine.Running) charge = Math.Min(charge + 1, FullCharge);
        (order.Action, order.Power, order.Style) = (Act.Shoot, .34f + .66f * Power, style);
        if (Held(Button.Shoot)) return;
        charging = Act.None;
        spent = true;
    }

    private void Attack(ref Command order, V right, Match match, int team)
    {
        var self = match.Players[match.Selected[team]];
        bool lb = Held(Button.Switch), idle = charging == Act.None && buffer.Remaining == 0, his = match.Carrier == self.Id;
        // RB by itself: tapped it asks for support. Held it lets a pass run on, or keeps the ball close at a run.
        order.Press = pressing > (his ? 6 : 12) && idle && (his ? order.Move != default : match.Carrier < 0);
        if (Pressed(Button.Press)) alone = true;
        alone &= idle;
        if (Released(Button.Press) && alone && his && pressed < Tapped) buffer.Queue(Act.Support);
        pressed = pressing;
        // LB by itself: tapped it sends somebody on a run. Held he moves with his face to where he looks now.
        strafing = his && calling > Tapped && (strafing || !combined);
        combined |= strafing;
        if (strafing) order.Jockey = order.Sprint = true;
        // LB makes a turn of a flick, RT or RB a long touch. Only a push to the side has to show first whether it is held.
        bool far = Held(Button.Sprint) || Held(Button.Press), turn = lb && !far;
        V way = right.Length() > Push ? MathGame.Unit(right) : pushed;
        float along = V.Dot(way, self.Face), across = MathGame.Cross2(self.Face, way);
        bool aside = !far && !turn && Math.Abs(across) > Math.Abs(along);
        if (!Pushed(right, aside ? Lasting : Settled, out bool held) || !his) return;
        combined |= lb;
        alone = false;
        order.Look = way;
        order.Trick = turn ? Trick.Spin : far ? Trick.Knock : aside ? held ? Trick.Roll : Trick.Feint : along > 0 ? Trick.Stepover : Trick.Drag;
    }

    // The right stick acts as soon as it has settled on a direction, or once it has been held out for so many ticks where that makes a difference, and then not
    // again before it has been back in the middle.
    private bool Pushed(V stick, int wait, out bool lasting)
    {
        lasting = false;
        if (stick.Length() <= Push)
        {
            bool flick = looking > 0;
            looking = 0;
            return flick;
        }
        pushed = MathGame.Unit(stick);
        if (looking < 0 || ++looking < wait) return false;
        looking = -1;
        return lasting = true;
    }

    // Where the lob button crosses: wide in the last third, and out by the touchline somewhat earlier.
    private static bool Crossing(Match match, Player p) => p.P.X * match.Direction(p.Team) is var x && Math.Abs(p.P.Y) is var y && (x > 22 && y > 12 || x > 8 && y > 18);

    private Command Send(Command order, bool ready = true)
    {
        order.Action = buffer.Read(ready);
        if (order.Action == Act.None) return order;
        order.Power = order.Action == Act.Shoot ? .34f + .66f * released : released;
        if (order.Action is Act.Pass or Act.Through or Act.Loft or Act.Cross or Act.Shoot or Act.Tackle or Act.Slide) order.Style = style;
        order.GiveGo = order.Action == Act.Pass && go;
        return order;
    }
}
