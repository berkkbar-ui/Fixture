using Godot;
using FootballSim;
using System;

// Boots and hands meet the ball where the simulation plays it, and the eyes follow it.
internal sealed partial class Athlete
{
    // How many seconds before a touch the boot sets out for the ball.
    private const float Notice = .15f;
    // Seconds in which a keeper brings a caught ball in to his chest.
    private const float Hug = .28f;
    private Vector3 carry, carryRate;     // how far the hips are carried after a boot that the leg alone would not bring to the ball
    private readonly Vector3[] pull = new Vector3[2], pullRate = new Vector3[2], driftRate = new Vector3[2];     // how far each boot is off its clip
    private readonly bool[] pulled = new bool[2];
    // How far each boot is turned from its clip for a touch, out and up, and which way it has just sent the ball.
    private readonly Vector3[] twist = new Vector3[2], twistRate = new Vector3[2], sent = new Vector3[2];
    private readonly Vector3[] plain = new Vector3[2];    // the toes as the clip has them

    // How firmly his hands are at a ball, which one that was, and how far they still are from where it is now.
    private float grasp;
    private Vector3 graspedAt, astray, astrayRate;
    // How far each hand is drawn off its own way for it.
    private readonly Vector3[] drawn = new Vector3[2], drawnRate = new Vector3[2];

    private void ReachBall(BodyFrame p, Vector3 promised, float dt, bool jump)
    {
        // The boot meets the ball where the simulation plays it: in a dribble and at a first touch, in a kick and in a tackle.
        bool tackles = (p.Contact == Touch.Tackle && !p.Slide && p.Age > -.11f || p.Contact == Touch.Block && p.Age > -.12f) && p.Age <= .004f;
        if (!tackles && p.Due < Notice && p.DueKind != 9 && p.Meet.Y < .8f && busy < .6f)
            Boot(p.DueFoot, p.Meet, promised - plain[p.DueFoot], p.Due, dt, p.DueKind == 3 ? default : p.Way);
        if (p.Contact is Touch.Instep or Touch.Laces && p.Kick is not (Kick.Throw or Kick.Header) && p.Age is > -Notice and <= .004f)
        {
            // The nearer the strike, the more it counts where the boot is and the less where the clip should have taken it: a short swing starts in another pose.
            var clip = KickClip(p);
            var strike = StrikeOf(clip, p.Foot == 0) + Vector3.Back * MathGame.R;
            Boot(p.Foot, body.ToLocal(p.Target), (strike + Towards(p, StrikeOf(clip, p.Foot == 0), .42f) - shift - plain[p.Foot]) * Ease(0, .05f, -p.Age), -p.Age, dt);
        }
        if (tackles)
        {
            var to = body.ToLocal(p.Target);
            if (to.Z < -.2f && to.Y < .7f && to.LengthSquared() < 1.7f) Boot(p.Foot, to, Vector3.Zero, Mathf.Max(-p.Age, 0), dt);
        }
        if (p.Rests) Rest(body.ToLocal(p.Target), dt);
        else resting = -1;
        // In a jump the hands go up before the ball is in them.
        float grip = p.Contact == Touch.Save && p.Dive == 0 && p.Slide ? Mathf.Max(p.Grip, Window(-.17f, -.03f, .06f, .3f, p.Age - Stretch)) : p.Grip;
        int hands = grip > p.Grip ? 3 : p.Hands;
        Held = null;
        // From one ball to the next, and to one that nobody saw coming, the arms go as fast as arms do.
        // A ball that he has thrown is no longer his: his arms swing out and do not run after it.
        if (p.Kick == Kick.Throw && p.Age >= 0) grasp = grip = 0;
        bool fresh = jump || grasp <= 0;
        grasp = jump ? grip : Mathf.MoveToward(grasp, grip, 12 * dt);
        if (fresh) (astray, astrayRate) = (Vector3.Zero, Vector3.Zero);
        else if (p.Target.DistanceTo(graspedAt) > .4f) astray += graspedAt - p.Target;
        else Spring(ref astray, ref astrayRate, Vector3.Zero, 20, dt);
        graspedAt = p.Target;
        grip = grasp;
        for (int j = 0; j < 2; j++)
        {
            if (grip > 0 && (hands & (1 << j)) != 0) continue;
            if (jump) drawn[j] = drawnRate[j] = Vector3.Zero;
            else Spring(ref drawn[j], ref drawnRate[j], Vector3.Zero, 16, dt);
            if (drawn[j].LengthSquared() > 1e-6f) rig.ReachHand(j, rig.Clear(j, rig.At[Bone.Hand(j)] + drawn[j]));
        }
        if (grip <= 0 || hands == 0) return;
        var ball = body.ToLocal(p.Target + astray);
        if (p.Keeper && p.Holding)
        {
            // The ball gives way into his arms and stays there, standing or lying, until he sets about releasing it.
            float mine = Ease(0, Hug, p.Held) * (p.Kick is Kick.Throw or Kick.Punt && p.Age < 0 ? Ease(.1f, .4f, -p.Age) : 1);
            ball = ball.Lerp((rig.PalmAt(0) + rig.PalmAt(1)) / 2, mine);
            Held = body.ToGlobal(ball);
        }
        int near = hands == 1 ? 0 : hands == 2 ? 1 : ball.X < rig.At[0].X ? 0 : 1;
        if (p.Kick != Kick.Throw && (!p.Holding || p.Stoop > 0 || p.Keeper && p.Held < Hug))
        {
            // Carry the body the part of the way that the arms cannot stretch.
            var d = ball - rig.At[Bone.Arm(near)];
            float beyond = d.Length() - (rig.Upper + rig.Lower + .04f);
            if (beyond > 0) rig.Move(d.Normalized() * Mathf.Min(beyond, .7f) * grip);
        }
        // Palms sit on the ball's surface, one at each side.
        for (int j = 0; j < 2; j++)
        {
            if ((hands & (1 << j)) == 0) continue;
            var palm = rig.PalmAt(j);
            // The side from which it comes, which fades where the palm passes over the ball.
            var from = (palm - ball).LimitLength(.25f) / .25f;
            var side = rig.G[Bone.Chest] * (j == 0 ? Vector3.Left : Vector3.Right);
            var surface = ball + (from * .5f + side + rig.G[Bone.Chest] * Vector3.Back * .4f).Normalized() * (MathGame.R + .015f);
            var draw = (surface - palm) * grip;
            (drawn[j], drawnRate[j]) = (draw, jump || dt <= 0 ? Vector3.Zero : ((draw - drawn[j]) / dt).LimitLength(4));
            var wrist = rig.At[Bone.Hand(j)] + draw;
            rig.ReachHand(j, grip < 1 || astray.LengthSquared() > .01f ? rig.Clear(j, wrist) : wrist);
        }
    }

    // Bring a boot to the ball within the time left, as evenly as that allows. on: how far the clip will have taken it by then. way: where it sends
    // the ball, and with it which part of the boot meets it. Without one it is the tip that gets there first.
    private void Boot(int side, Vector3 ball, Vector3 on, float left, float dt, Vector3 way = default)
    {
        Vector3 to;
        if (way == default)
        {
            var toe = rig.Toe(side) + on;
            var from = toe - ball;
            from.Z = Mathf.Max(from.Z, .04f);
            from.Y = Mathf.Clamp(from.Y, -.03f, .05f);
            to = ball + from.Normalized() * MathGame.R / body.Size - toe;
            Spring(ref twist[side], ref twistRate[side], Vector3.Zero, 18, dt);
        }
        else
        {
            // Across himself he plays it with the inside of the foot, outwards with the outside and straight on with the laces, the toes a little in and down.
            float beside = side == 0 ? -1 : 1, angle = Mathf.Atan2(way.X, -way.Z) * beside;
            float inside = Ease(.2f, .6f, -angle), outside = Ease(.25f, .7f, angle), laces = 1 - inside - outside;
            float turn = inside * Mathf.Clamp(Mathf.Pi / 2 + angle, -.5f, .95f) - outside * Mathf.Clamp(Mathf.Pi / 2 - angle, -.35f, .55f) - laces * .14f;
            // The place on the boot, from the ankle: outwards, up and back.
            var part = inside * new Vector3(-.05f, -.04f, -.09f) + outside * new Vector3(.05f, -.05f, -.13f) + laces * new Vector3(.01f, -.03f, -.17f);
            var foot = rig.Forward(Bone.Foot(side));
            float now = Mathf.Atan2(foot.X, -foot.Z), down = -.42f * laces - .16f * outside;
            Arrive(ref twist[side], ref twistRate[side], new Vector3(Mathf.Clamp(Mathf.AngleDifference(now, turn * beside), -.9f, .9f), Mathf.Clamp(down - Mathf.Asin(Mathf.Clamp(foot.Y, -1, 1)), -.5f, .5f), 0), left, dt);
            var place = new Basis(Vector3.Up, -turn * beside) * (part with { X = part.X * beside });
            to = ball - way * MathGame.R / body.Size - place - rig.At[Bone.Foot(side)] - on;
            sent[side] = way;
        }
        to = to.LimitLength(.45f);
        // Carry the hips the part of the way that the leg cannot stretch.
        Vector3 hip = rig.At[Bone.Thigh(side)], reach = rig.At[Bone.Foot(side)] + on + to - hip;
        float beyond = reach.Length() - (rig.Thigh + rig.Shin) * .97f;
        Arrive(ref pull[side], ref pullRate[side], to, left, dt);
        Arrive(ref carry, ref carryRate, beyond > 0 ? reach.Normalized() * Mathf.Min(beyond, .14f) : Vector3.Zero, left, dt);
        pulled[side] = true;
        reaching[side] = Mathf.Max(reaching[side], 1 - left / Notice);
    }

    // With time on the ball he puts a sole on it: the foot goes up and over, and the toes stay a little higher than the heel. The other leg carries him.
    private int resting = -1;     // the foot that does it
    private void Rest(Vector3 ball, float dt)
    {
        if (resting < 0) resting = ball.X < 0 ? 0 : 1;
        int side = resting;
        // The ball of the foot, a boot's thickness above the top of the ball and a little behind it.
        var to = ball + new Vector3(0, (MathGame.R + .035f) / body.Size, .025f) - rig.Ball(side);
        // Up first, then forward.
        float up = Ease(.02f, .14f, pull[side].Y);
        Spring(ref pull[side], ref pullRate[side], new Vector3(to.X * up, to.Y + .03f * (1 - up), to.Z * up).LimitLength(.6f), 9, dt);
        Spring(ref twist[side], ref twistRate[side], new Vector3(0, .22f, 0), 9, dt);
        // He stands on the other leg, his weight over it.
        Spring(ref carry, ref carryRate, new Vector3(side == 0 ? .035f : -.035f, 0, .02f), 7, dt);
        pulled[side] = true;
        reaching[side] = 1;
    }

    // Move something so that it is there, and at rest, when the time is up.
    private static void Arrive(ref Vector3 at, ref Vector3 rate, Vector3 to, float left, float dt)
    {
        if (dt <= 0) return;
        // What turns out different at the last moment is not made up for in one jump.
        float all = Mathf.Max(left + dt, .02f);
        Vector3 push = (6 * (to - at) - 4 * all * rate) / (all * all), ease = (6 * all * rate - 12 * (to - at)) / (all * all * all);
        at += rate * dt + push * (dt * dt / 2) + ease * (dt * dt * dt / 6);
        rate += push * dt + ease * (dt * dt / 2);
    }

    // Where the clips will have the toe when the ball is touched.
    private Vector3 Promised(BodyFrame p)
    {
        SampleForward(p.Speed, p.Stride / Mathf.Tau + p.Due * p.Speed / (2 * MathGame.StepLength(p.Speed)), layer);
        if (p.DueKind == 3)
        {
            Trap.Sample(0, other, p.DueFoot == 0);
            layer.Blend(other, 1 - Ease(2, 4.5f, p.Speed));
        }
        rig.Solve(layer);
        return rig.Toe(p.DueFoot);
    }

    // Move the feet by what the ball asks of them. Once it is played the boot follows through and swings back into the clip.
    private void Swing(float dt, bool jump)
    {
        bool asked = pulled[0] || pulled[1];
        for (int i = 0; i < 2; i++)
        {
            if (jump) pull[i] = pullRate[i] = twist[i] = twistRate[i] = sent[i] = Vector3.Zero;
            else if (!pulled[i])
            {
                // It follows the ball for a moment.
                pullRate[i] += sent[i] * 1.5f;
                sent[i] = Vector3.Zero;
                Spring(ref pull[i], ref pullRate[i], Vector3.Zero, 22, dt);
                Spring(ref twist[i], ref twistRate[i], Vector3.Zero, 18, dt);
            }
            pulled[i] = false;
            reaching[i] = Mathf.Max(reaching[i], Ease(.03f, .12f, pull[i].Length()));
        }
        if (jump) carry = carryRate = Vector3.Zero;
        else if (!asked) Spring(ref carry, ref carryRate, Vector3.Zero, 22, dt);
        Span<Vector3> ankle = [rig.At[Bone.Foot(0)], rig.At[Bone.Foot(1)]];
        if (carry.IsZeroApprox() && pull[0].IsZeroApprox() && pull[1].IsZeroApprox() && twist[0].IsZeroApprox() && twist[1].IsZeroApprox()) return;
        rig.Move(carry);
        for (int i = 0; i < 2; i++)
        {
            // Knee and foot turn together, out of the hip.
            if (twist[i].LengthSquared() > 1e-5f)
            {
                rig.Turn(Bone.Thigh(i), new Quaternion((rig.At[Bone.Thigh(i)] - rig.At[Bone.Foot(i)]).Normalized(), -.45f * twist[i].X));
                // About the axis across his body: the foot's own is lost where it points straight down.
                rig.Turn(Bone.Foot(i), new Quaternion(Vector3.Up, -.55f * twist[i].X) * new Quaternion(Vector3.Right, twist[i].Y));
            }
            rig.Put(i, ankle[i] + pull[i]);
        }
    }

    // The card and the flag in the hand of an official.
    private void Carried(BodyFrame p)
    {
        bool card = p.Gesture is Gesture.YellowCard or Gesture.RedCard;
        if (prop == null) return;
        if (id == 22)
        {
            prop.Visible = card && raised > .5f;
            if (card) ((StandardMaterial3D)prop.MaterialOverride).AlbedoColor = p.Gesture == Gesture.RedCard ? new Color("d81e2c") : new Color("f6d21c");
        }
        // The card stands above the fist, the flag at the end of its short stick.
        var up = rig.G[Bone.Hand(1)] * Vector3.Right;
        var turn = id == 22 ? Basis.Identity : new Basis(new Quaternion(Vector3.Up, up.Normalized()));
        prop.Basis = turn;
        prop.Position = rig.PalmAt(1) + (id == 22 ? up * .06f : turn * new Vector3(.15f, .27f, 0));
    }

    // Eyes on the ball: turn the head from where the clip points it, as far as a neck goes.
    private void Look(BodyFrame p)
    {
        if (watch <= .01f) return;
        var forward = rig.Forward(Bone.Head);
        float yaw = Mathf.Atan2(-forward.X, -forward.Z), pitch = Mathf.Asin(Mathf.Clamp(forward.Y, -1, 1));
        float turn = Mathf.Clamp(Mathf.AngleDifference(yaw, p.Gaze), -1, 1), nod = Mathf.Clamp(p.Nod - pitch, -.6f, .7f);
        for (int k = 0; k < 2; k++)
        {
            float share = (k == 0 ? .4f : .6f) * watch;
            var axis = rig.G[Bone.Neck + k] * Vector3.Right;
            rig.Turn(Bone.Neck + k, new Quaternion(Vector3.Up, turn * share) * new Quaternion(axis.Normalized(), nod * share));
        }
    }
}
