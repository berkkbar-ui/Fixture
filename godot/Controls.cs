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
    // In ticks: how long the right stick is given to settle on a direction, and how long the orders stay open.
    private const int Settled = 3, Open = 300;
    // As far out as this the right stick means it.
    private const float Push = .5f;
    private static readonly JoyButton[] PadButtons = [JoyButton.A, JoyButton.B, JoyButton.X, JoyButton.Y, JoyButton.LeftShoulder, JoyButton.RightShoulder];
    private static readonly JoyButton[] Cross = [JoyButton.DpadUp, JoyButton.DpadLeft, JoyButton.DpadDown, JoyButton.DpadRight];
    // What the D-pad offers once it has been pushed up, for up, left, down and right.
    private static readonly Call[] Calls = [Call.Trap, Call.Hunt, Call.Swap, Call.Join];
    // The home side plays on the letters, the away side on the number pad. These are places on the keyboard, named after what an American one has there: a layout moves the letters
    // about and has signs where others have digits (French), and while Shift is held or without Num Lock the number pad has arrows, which are keys of the same player.
    public readonly Key[] Bindings = away
        ? [Key.Kp2, Key.Kp6, Key.Kp4, Key.Kp8, Key.Kp7, Key.Kp9, Key.Kp0, Key.KpPeriod, Key.Up, Key.Left, Key.Down, Key.Right, Key.Home, Key.Delete, Key.End, Key.Pagedown, Key.KpDivide, Key.KpMultiply, Key.KpSubtract, Key.KpAdd]
        : [Key.K, Key.L, Key.J, Key.I, Key.U, Key.O, Key.Shift, Key.Space, Key.W, Key.A, Key.S, Key.D, Key.T, Key.F, Key.G, Key.H, Key.Key1, Key.Key2, Key.Key3, Key.Key4];
    // tapped: pressed since the last tick. Whoever has let go again by the next one has pressed all the same, however few pictures there are.
    private readonly bool[] held = new bool[Count], before = new bool[Count], tapped = new bool[Count];
    private ActionBuffer buffer;
    private int charge, looking, open;
    private Act charging = Act.None;
    private Style style;
    private float released;
    private bool go, combined, fresh;
    private V pushed;
    private Call[]? page;
    public Assist Assist, Movement;
    // The side it plays: online the first player may have the away side.
    public int Team = away ? 1 : 0;
    // Whether a gamepad was the last thing in this player's hands.
    public bool Gamepad { get; private set; }
    public float Power => charge / (float)FullCharge;
    // The kick that is being charged. Until there is one, a pass is what most people have in mind.
    public Act Meant => charging != Act.None ? charging : buffer.Pending is Act.Pass or Act.Through or Act.Loft or Act.Cross or Act.Shoot ? buffer.Pending : Act.Pass;
    public Style Technique => style;
    public V Aim { get; private set; }
    // The shot being charged, as Send would give it. Power is .34 before the button is pressed.
    public Command Shot => charging == Act.Shoot || buffer.Pending == Act.Shoot
        ? new() { Power = .34f + .66f * (charging == Act.Shoot ? Power : released), Style = style } : new() { Power = .34f };
    // What the D-pad offers while one of its pages is open. The page of the substitute is empty.
    public Call[]? Offer => page;

    // Stands for the gamepads that are connected while the tests play without any.
    internal static Godot.Collections.Array<int>? Pretended;

    internal static JoyButton OnPad(Button b) => (int)b < PadButtons.Length ? PadButtons[(int)b] : b >= Button.TacticUp ? Cross[b - Button.TacticUp] : JoyButton.Invalid;

    // What a key says and where it lies. The menus go by the first, a match by the second. Enter on the number pad is Enter, and a digit is one wherever a layout puts it.
    internal static (Key Says, Key Lies) Pressed(InputEvent e)
    {
        if (e is not InputEventKey k) return (Key.None, Key.None);
        var lies = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
        return (k.Keycode == Key.KpEnter ? Key.Enter : k.Unicode is >= '0' and <= '9' && k.Keycode is not (>= Key.Kp0 and <= Key.Kp9) ? (Key)k.Unicode : k.Keycode, lies);
    }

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
        // From rest to the edge without a jump: past the middle, where a stick never quite rests, he walks, and a little before the edge, which a worn one no longer reaches, he goes all out.
        const float rest = .16f, edge = .94f, walk = .2f;
        var stick = new V(Axis(pad, x), -Axis(pad, y));
        float far = stick.Length();
        return far < rest ? default : stick / far * Math.Min(1, walk + (1 - walk) * (far - rest) / (edge - rest));
    }

    public void Clear()
    {
        charge = looking = 0;
        charging = Act.None;
        buffer.Clear();
        page = null;
        Array.Clear(tapped);
        go = false;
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
        buffer.Clear();
    }

    // A key, by its place, or a button of a gamepad has just gone down.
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
            bool key = Input.IsPhysicalKeyPressed(Bindings[i]), pressed = pad >= 0 && button != JoyButton.Invalid && Input.IsJoyButtonPressed(pad, button);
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
        var order = new Command { Move = move, Sprint = Held(Button.Sprint), Jockey = Held(Button.Shield), Assist = Assist, Movement = Movement };
        Tactics(ref order, match);
        // Nobody but the taker and the wall has anything to do while the ball is dead.
        bool dead = match.State is Phase.Throw or Phase.Corner or Phase.GoalKick or Phase.FreeKick || match.Placed, ours = match.Last / 11 == team;
        bool penalty = match.State is Phase.Penalty or Phase.Shootout;
        if (match.State != Phase.Play && !dead && !penalty)
        {
            // The same button that confirms in the menus cuts a stoppage short.
            order.Skip = Pressed(Button.Pass);
            return order;
        }
        if (Pressed(Button.Switch)) combined = false;
        // The keeper's dive follows the right stick itself.
        if (penalty) order.Look = right;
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
            // LB tapped by itself sends somebody on a run.
            if (Released(Button.Switch) && !combined) buffer.Queue(Act.Switch);
        }
        return Send(order, match.State == Phase.Play);
    }

    // The D-pad: left and right make the team more careful or bolder at once. Up offers four orders and down the substitute who would help most, for the next press.
    private void Tactics(ref Command order, Match match)
    {
        // On the practice pitch there is nobody to give orders to: down asks for another ball.
        if (match.Practice)
        {
            order.Skip = Pressed(Button.TacticDown);
            order.Practice = Pressed(Button.TacticUp) ? PracticeAction.Next
                : Pressed(Button.TacticRight) ? PracticeAction.Pressure
                : Pressed(Button.TacticLeft) ? PracticeAction.Repeat : PracticeAction.None;
            return;
        }
        if (page != null && --open <= 0) page = null;
        for (int i = 0; i < 4; i++)
        {
            if (!Pressed(Button.TacticUp + i)) continue;
            var (now, side) = (page, match.Fresher(Team));
            page = null;
            if (now is { Length: > 0 }) order.Call = now[i];
            else if (i is 1 or 3) order.Call = i == 1 ? Call.Calmer : Call.Bolder;
            else if (i == 0) (page, open) = (Calls, Open);
            else if (side.Id >= 0)
            {
                // While play stands he is on offer already.
                if (now == null && !match.Halted) (page, open) = ([], Open);
                else
                {
                    var change = Match.Bring(side.Bench, match.Players[side.Id]);
                    (order.Call, order.Power) = (change.Call, change.Power);
                }
            }
            return;
        }
    }

    private void Defend(ref Command order, V right, bool dead)
    {
        charging = Act.None;
        charge = 0;
        order.Contain = Held(Button.Pass);
        order.Press = Held(Button.Press);
        order.Rush = dead ? Pressed(Button.Through) : Held(Button.Through);
        if (Pressed(Button.Switch)) buffer.Queue(Act.Switch);
        if (Pushed(right))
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
            // The same button once more: the shot stays low.
            if (b == Button.Shoot && (under == Act.Shoot || buffer.Pending == Act.Shoot))
            {
                order.Style = style = Style.Low;
                continue;
            }
            bool wide = Crossing(match, self);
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
        // The shoulder buttons count at any time while the kick is charged: LB lifts the ball, RB drives it. At a shot RB curls it and both together put everything behind it.
        if (lb) combined = true;
        if (lb || rb && charging != Act.Shoot || rb && style != Style.Low)
            style = charging switch
            {
                Act.Shoot => lb && rb ? Style.Power : lb ? Style.Chip : Style.Finesse,
                Act.Through => lb ? Style.Chip : Style.Driven,
                Act.Cross => lb ? Style.High : Style.Low,
                Act.Loft => lb ? Style.High : Style.Driven,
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

    // A penalty: the press starts the run-up, on which the power grows for as long as the button is held.
    private void FromSpot(ref Command order, Match match)
    {
        if (Pressed(Button.Shoot) && !match.Routine.Running) (charging, charge, style) = (Act.Shoot, 0, Style.Normal);
        if (charging != Act.Shoot) return;
        bool lb = Held(Button.Switch), rb = Held(Button.Press);
        if (lb || rb) style = lb && rb ? Style.Power : lb ? Style.Chip : Style.Finesse;
        if (match.Routine.Running) charge = Math.Min(charge + 1, FullCharge);
        (order.Action, order.Power, order.Style) = (Act.Shoot, .34f + .66f * Power, style);
        if (!Held(Button.Shoot)) charging = Act.None;
    }

    private void Attack(ref Command order, V right, Match match, int team)
    {
        var self = match.Players[match.Selected[team]];
        if (match.Carrier != self.Id)
        {
            if (match.Carrier < 0 && charging == Act.None && buffer.Remaining == 0 && Pushed(right))
            {
                order.Look = pushed;
                buffer.Queue(Act.Switch);
            }
            return;
        }
        bool lb = Held(Button.Switch), far = Held(Button.Sprint) || Held(Button.Press);
        // RB held keeps the ball close at a run.
        order.Press = Held(Button.Press) && charging == Act.None && buffer.Remaining == 0 && order.Move != default;
        if (!Pushed(right)) return;
        // LB makes a turn of a flick, RT or RB a long touch.
        combined |= lb;
        order.Look = right.Length() > Push ? MathGame.Unit(right) : pushed;
        float along = V.Dot(order.Look, self.Face), across = MathGame.Cross2(self.Face, order.Look);
        order.Trick = far ? Trick.Knock : lb ? Trick.Spin : Math.Abs(across) > Math.Abs(along) ? Trick.Feint : along > 0 ? Trick.Stepover : Trick.Drag;
    }

    // The right stick acts as soon as it has settled on a direction, and then not again before it has been back in the middle.
    private bool Pushed(V stick)
    {
        if (stick.Length() <= Push)
        {
            bool flick = looking > 0;
            looking = 0;
            return flick;
        }
        pushed = MathGame.Unit(stick);
        if (looking < 0 || ++looking < Settled) return false;
        looking = -1;
        return true;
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
