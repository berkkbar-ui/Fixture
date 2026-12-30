using Godot;
using System;

// Forward and inverse kinematics of one footballer's skeleton in the body's frame, in metres.
internal sealed class Rig
{
    public Skeleton3D Skeleton => skeleton;
    private readonly Skeleton3D skeleton;
    // Per motion bone: joint offset from its parent in the T-pose.
    private readonly Vector3[] offset = new Vector3[Bone.Count];
    // Per skeleton bone: its global T-pose rotation and the inverse of its parent's.
    private readonly Quaternion[] tpose, inverseParent;
    private readonly int[] parent, driver;
    // S swing of an upper limb, T forearm twist, C calf twist, H half of an elbow or a knee, F finger, B its middle joint, J jaw, R turns with its motion bone.
    private readonly char[] kinds;
    // The side of a limb, or the hand of a finger, and which finger it is.
    private readonly int[] sides, fingers;
    private readonly Quaternion[] world;
    private readonly int hipsBone;
    public readonly Quaternion[] G = new Quaternion[Bone.Count];
    public readonly Vector3[] At = new Vector3[Bone.Count];
    public readonly float Thigh, Shin, Upper, Lower, AnkleHeight;
    // Scale of the hips' path from the body on which the clips were made to this one.
    public readonly float Fit;
    // Boot tip ahead of the toe joint, and palm beyond the wrist.
    private static readonly Vector3 ToeTip = new(0, -.004f, -.075f);
    private const float Palm = .090f;

    public Rig(Node model)
    {
        skeleton = (Skeleton3D)model.FindChildren("*", "Skeleton3D", true, false)[0];
        int n = skeleton.GetBoneCount();
        tpose = new Quaternion[n];
        inverseParent = new Quaternion[n];
        parent = new int[n];
        driver = new int[n];
        kinds = new char[n];
        (sides, fingers) = (new int[n], new int[n]);
        world = new Quaternion[n];
        var place = new Vector3[n];
        var player = (AnimationPlayer)model.FindChildren("*", "AnimationPlayer", true, false)[0];
        var clip = player.GetAnimation("TPose");
        var local = new Quaternion[n];
        for (int b = 0; b < n; b++) local[b] = skeleton.GetBoneRest(b).Basis.GetRotationQuaternion();
        for (int t = 0; t < clip.GetTrackCount(); t++)
            if (clip.TrackGetType(t) == Animation.TrackType.Rotation3D)
                local[skeleton.FindBone(clip.TrackGetPath(t).GetConcatenatedSubNames())] = (Quaternion)clip.TrackGetKeyValue(t, 0);
        player.QueueFree();
        for (int b = 0; b < n; b++)
        {
            int up = parent[b] = skeleton.GetBoneParent(b);
            if (up >= b) throw new InvalidOperationException("Bones must follow their parents");
            var before = up < 0 ? Quaternion.Identity : tpose[up];
            tpose[b] = (before * local[b]).Normalized();
            place[b] = (up < 0 ? Vector3.Zero : place[up]) + before * skeleton.GetBoneRest(b).Origin;
            inverseParent[b] = before.Inverse();
            string name = skeleton.GetBoneName(b);
            driver[b] = Driver(name);
            kinds[b] = name[..^1] is "Arm" or "Thigh" ? 'S' : name.StartsWith("Twist") ? 'T' : name.StartsWith("Calf") ? 'C' : name.StartsWith("Elbow") || name.StartsWith("Knee") ? 'H'
                : name.StartsWith("Finger") ? 'F' : name.StartsWith("Bend") ? 'B' : name == "Jaw" ? 'J' : 'R';
            bool finger = kinds[b] is 'F' or 'B';
            (sides[b], fingers[b]) = (name[finger ? ^2 : ^1] - '0', finger ? name[^1] - '0' : -1);
        }
        var index = new int[Bone.Count];
        for (int i = 0; i < Bone.Count; i++)
        {
            index[i] = skeleton.FindBone(Bone.Names[i]);
            if (index[i] < 0) throw new InvalidOperationException(Bone.Names[i]);
        }
        for (int i = 1; i < Bone.Count; i++) offset[i] = place[index[i]] - place[index[Bone.Parent[i]]];
        Thigh = offset[Bone.Leg(0)].Length();
        Shin = offset[Bone.Foot(0)].Length();
        Upper = offset[Bone.Fore(0)].Length();
        Lower = offset[Bone.Hand(0)].Length();
        hipsBone = index[Bone.Hips];
        AnkleHeight = skeleton.GetBoneGlobalRest(index[Bone.Foot(0)]).Origin.Y;
        Fit = (Thigh + Shin) / Motions.LegLength;
    }

    // Which motion bone turns a skeleton bone. The twist bones between them are solved in Write.
    private static int Driver(string name)
    {
        int side = name[^1] == '1' ? 1 : 0;
        if (name.StartsWith("Finger") || name.StartsWith("Bend")) return Bone.Hand(name[^2] - '0');
        return name[..^1] switch
        {
            "Biceps" => Bone.Arm(side),
            "Twist" or "Elbow" => Bone.Fore(side),
            "Quad" => Bone.Thigh(side),
            "Calf" or "Knee" => Bone.Leg(side),
            _ => name == "Jaw" ? Bone.Head : Array.IndexOf(Bone.Names, name)
        };
    }

    // In a gait a foot carries weight while it is low and moves back under the body as fast as the body moves on.
    // In the first steps from a standstill it does while it is low.
    public void FindSteps(MotionClip clip, Vector3 way)
    {
        if (clip.Weight.Length > 0) return;
        var pose = new Pose();
        var at = new Vector3[clip.Frames, 2];
        var height = new float[clip.Frames, 2];
        Span<float> lowest = [9, 9];
        for (int f = 0; f < clip.Frames; f++)
        {
            clip.Sample(clip.Loop ? f / (float)clip.Frames : clip.Start + f / clip.Rate, pose);
            Solve(pose);
            for (int i = 0; i < 2; i++)
            {
                at[f, i] = Ball(i);
                height[f, i] = Sole(i);
                lowest[i] = Math.Min(lowest[i], height[f, i]);
            }
        }
        float second = clip.Frames * clip.Speed / (2 * FootballSim.MathGame.StepLength(clip.Speed));
        var weight = new Vector2[clip.Frames];
        var paces = new float[clip.Frames, 2];
        for (int f = 0; f < clip.Frames; f++)
            for (int i = 0; i < 2; i++)
            {
                var pace = (at[(f + 1) % clip.Frames, i] - at[(f + clip.Frames - 1) % clip.Frames, i]) * (second / 2) + way * clip.Speed;
                paces[f, i] = new Vector2(pace.X, pace.Z).Length();
                if (height[f, i] < lowest[i] + .03f && new Vector2(pace.X, pace.Z).Length() < .4f + .3f * clip.Speed) weight[f][i] = 1;
            }
        // Whoever walks always has a foot on the ground: where neither seems to be, it is the slower one. The lower one may still be on its way to its place.
        if (clip.Loop && clip.Speed < 1.6f)
            for (int f = 0; f < clip.Frames; f++)
                if (weight[f] == Vector2.Zero) weight[f][paces[f, 0] <= paces[f, 1] ? 0 : 1] = 1;
        clip.Weight = weight;
    }

    // Global rotations and joint positions from a pose. The hips' height follows this body's legs.
    public void Solve(Pose pose)
    {
        G[0] = pose.Q[0];
        At[0] = new Vector3(pose.Hips.X, AnkleHeight + (pose.Hips.Y - Motions.Ankle) * Fit, pose.Hips.Z);
        for (int i = 1; i < Bone.Count; i++)
        {
            int up = Bone.Parent[i];
            G[i] = (G[up] * pose.Q[i]).Normalized();
            At[i] = At[up] + G[up] * offset[i];
        }
    }

    public void Move(Vector3 by)
    {
        for (int i = 0; i < Bone.Count; i++) At[i] += by;
    }

    // Turn a bone and everything that hangs from it.
    public void Turn(int bone, Quaternion by)
    {
        for (int i = bone; i < Bone.Count; i++)
        {
            if (!Below(i, bone)) continue;
            G[i] = (by * G[i]).Normalized();
            if (i != bone) At[i] = At[Bone.Parent[i]] + G[Bone.Parent[i]] * offset[i];
        }
    }

    // How a bone stands to the one that it hangs from, and the same given: what hangs from it goes along.
    public Quaternion Local(int bone) => (G[Bone.Parent[bone]].Inverse() * G[bone]).Normalized();
    public void Bend(int bone, Quaternion local) => Turn(bone, (G[Bone.Parent[bone]] * local * G[bone].Inverse()).Normalized());

    private static bool Below(int bone, int root)
    {
        while (bone > root) bone = Bone.Parent[bone];
        return bone == root;
    }

    private static Quaternion Between(Vector3 from, Vector3 to)
    {
        from = from.Normalized();
        to = to.Normalized();
        // Between two that are nearly opposite it comes out as much as a thousandth too long, and Godot turns nothing by such a rotation.
        return from.Dot(to) < -.9999f ? new Quaternion(Vector3.Up, Mathf.Pi) : new Quaternion(from, to).Normalized();
    }

    // Bring the end of a limb to a target: swing the whole limb towards it, then bend or stretch the hinge in its middle. The end bone keeps
    // its own global rotation. A nearly straight limb shows no plane of bending: there the joint points the way that anatomy lets it, given
    // in the frame of the upper bone.
    private void Reach(int upper, int lower, int end, Vector3 target, float a, float b, Vector3 hinge, float ease = .03f, Vector3 bend = default)
    {
        var root = At[upper];
        var d = target - root;
        if (d.IsZeroApprox()) return;
        // A limb eases into full stretch. If it hit the end of its reach at speed, the knee or elbow would snap straight.
        float r = Mathf.Max(d.Length(), Mathf.Abs(a - b) + .002f), whole = a + b, soft = whole * ease;
        if (r > whole - soft) r = whole - soft * Mathf.Exp(-(r - whole + soft) / soft);
        d = d.Normalized();
        var tip = At[lower] + G[lower] * offset[end] - root;
        var swing = Between(tip, d);
        var before = swing * (At[lower] - root);
        // The joint goes on bending the way it does, unless it is told which way.
        var pole = bend == default ? before + swing * (G[upper] * hinge) * .08f : bend;
        pole = (pole - d * d.Dot(pole)).Normalized();
        float x = (a * a - b * b + r * r) / (2 * r);
        var middle = d * x + pole * Mathf.Sqrt(Mathf.Max(0, a * a - x * x));
        G[upper] = (Between(before, middle) * swing * G[upper]).Normalized();
        G[lower] = (Between(swing * tip - before, d * r - middle) * swing * G[lower]).Normalized();
        At[lower] = root + middle;
        At[end] = root + d * r;
    }

    // Say where a foot is to be. The leg follows once, in ReachFoot, when everything has had its say: a leg that is solved again and
    // again near full stretch bends a little more each time.
    public void Put(int side, Vector3 ankle)
    {
        int foot = Bone.Foot(side);
        At[foot] = ankle;
        At[foot + 1] = ankle + G[foot] * offset[foot + 1];
    }

    // A leg that is left behind on the grass does not get longer: the heel comes up over the toes, which stay where they are, and brings the ankle within reach.
    // By how much, in radians, once the hip is further on by a way.
    public float HeelFor(int side, Vector3 ankle, Vector3 on, float ease)
    {
        int foot = Bone.Foot(side);
        Vector3 hip = At[Bone.Thigh(side)] + on, sole = G[foot] * offset[foot + 1], ball = ankle + sole;
        // As far as Reach goes without falling short.
        float most = (Thigh + Shin) * (1 - ease), least = 0, whole = .8f;
        if (ankle.DistanceTo(hip) <= most) return 0;
        // By halves to where the leg is just long enough.
        for (int i = 0; i < 9; i++)
        {
            float half = (least + whole) / 2;
            if ((ball - new Quaternion(Vector3.Right, -half) * sole).DistanceTo(hip) > most) least = half;
            else whole = half;
        }
        return whole;
    }

    // Raises the heel by an angle and returns where the ankle is then.
    public Vector3 RaiseHeel(int side, Vector3 ankle, float angle)
    {
        int foot = Bone.Foot(side);
        var (up, sole) = (new Quaternion(Vector3.Right, -angle), G[foot] * offset[foot + 1]);
        G[foot] = (up * G[foot]).Normalized();
        return ankle + sole - up * sole;
    }

    // How a foot stands on its shin, in degrees, see Athlete.Ankle.
    public (float Up, float Out, float Rolled) Ankle(int side)
    {
        int foot = Bone.Foot(side), way = side == 0 ? 1 : -1;
        var on = Local(foot);
        Vector3 ahead = on * Vector3.Forward, across = on * Vector3.Right;
        return (Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(ahead.Y, -1, 1))), Mathf.RadToDeg(Mathf.Atan2(-ahead.X, -ahead.Z)) * way, Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(across.Y, -1, 1))) * way);
    }

    // How far an ankle bends: the toes up and down, the foot out and in, and the sole in and out, in radians. What active men reach (Roaas and Andersson 1982; with weight on it a third more upwards).
    private const float AnkleUp = .69f, AnkleDown = .87f, FootOut = .44f, FootIn = .35f, SoleIn = .44f, SoleOut = .30f;

    // Brings a foot back to where its ankle can hold it. stands: how much of his weight is on it, 0 to 1. The ball of the foot stays where it is, and
    // the heel comes up. Under a foot that stands the toes stay on the grass. Returns how far the ankle has to move for that.
    public Vector3 Relax(int side, float stands)
    {
        int foot = Bone.Foot(side), way = side == 0 ? 1 : -1;
        var sole = G[foot] * offset[foot + 1];
        // Out of the shin: turned, then bent, then rolled.
        var on = new Basis(Local(foot).Normalized()).GetEuler(EulerOrder.Yxz);
        var held = new Vector3(Soft(on.X, -AnkleDown, AnkleUp), Soft(on.Y * way, -FootIn, FootOut) * way, Soft(on.Z * way, -SoleOut, SoleIn) * way);
        if (held.IsEqualApprox(on)) return Vector3.Zero;
        Quaternion toes = G[foot + 1], bent = Local(foot + 1);
        G[foot] = (G[Bone.Parent[foot]] * Basis.FromEuler(held, EulerOrder.Yxz).GetRotationQuaternion()).Normalized();
        // The toes stay on the grass under a heel that comes up.
        G[foot + 1] = Pose.Mix((G[foot] * bent).Normalized(), toes, stands);
        return sole - G[foot] * offset[foot + 1];

        // As it is for most of the way, and then ever slower towards the end.
        static float Soft(float angle, float least, float most)
        {
            float end = angle < 0 ? least : most, free = .85f * end, over = (angle - free) / (end - free);
            return over <= 0 ? angle : free + (end - free) * (1 - Mathf.Exp(-over));
        }
    }

    // Lays a foot flat by a share of the way, 0 to 1. Where it points stays as it is.
    public void Flatten(int side, float share)
    {
        int foot = Bone.Foot(side);
        G[foot] = Pose.Mix(G[foot], Twist(G[foot], Vector3.Up), share);
        G[foot + 1] = Pose.Mix(G[foot + 1], Twist(G[foot + 1], Vector3.Up), share);
        At[foot + 1] = At[foot] + G[foot] * offset[foot + 1];
    }

    // A calf meets the thigh when the knee is bent by some 130 degrees: no heel comes nearer to its hip than this, as a share of the leg.
    private const float Folded = .45f;

    public void ReachFoot(int side, Vector3 ankle, float ease)
    {
        int foot = Bone.Foot(side);
        Vector3 hip = At[Bone.Thigh(side)], away = ankle - hip;
        float least = Folded * (Thigh + Shin), far = away.Length();
        // From a little further on it closes in on that softly.
        if (far < least * 1.15f && far > .01f) ankle = hip + away / far * (least + least * .15f * Mathf.Exp((far - least * 1.15f) / (least * .15f)));
        Reach(Bone.Thigh(side), Bone.Leg(side), foot, ankle, Thigh, Shin, Vector3.Forward, ease);
        At[foot + 1] = At[foot] + G[foot] * offset[foot + 1];
    }

    public void ReachHand(int side, Vector3 wrist) =>
        Reach(Bone.Arm(side), Bone.Fore(side), Bone.Hand(side), wrist, Upper, Lower, Vector3.Back);

    // The same by a share of the way, 0 to 1. An arm that hangs straight would otherwise take a bend at the first touch.
    public void ReachHand(int side, Vector3 wrist, float share)
    {
        int upper = Bone.Arm(side), lower = Bone.Fore(side), hand = Bone.Hand(side);
        var (a, b) = (G[upper], G[lower]);
        ReachHand(side, wrist);
        (G[upper], G[lower]) = (Pose.Mix(a, G[upper], share), Pose.Mix(b, G[lower], share));
        At[lower] = At[upper] + G[upper] * offset[lower];
        At[hand] = At[lower] + G[lower] * offset[hand];
    }

    // A way for a wrist that does not lead through its own shoulder, where the arm would have to turn over in no time: it is kept out to the side and below.
    public Vector3 Clear(int side, Vector3 wrist)
    {
        var from = wrist - At[Bone.Arm(side)];
        float close = .5f * (Upper + Lower) - from.Length();
        return close <= 0 ? wrist : wrist + new Vector3(side == 0 ? -.75f : .75f, -.65f, .1f) * close;
    }

    // Lay a hand somewhere by a share of the way: where the wrist and the elbow go, where the fingers point and where the palm looks.
    // raise: the arm goes up past the front of the chest. The straight way from a hanging arm to one held high could just as well lead round the back.
    public void LayHand(int side, Vector3 wrist, Vector3 elbow, Vector3 fingers, Vector3 palm, float share, bool raise = false)
    {
        int upper = Bone.Arm(side), lower = Bone.Fore(side), hand = Bone.Hand(side);
        var (a, b) = (G[upper], G[lower]);
        // Always from the spread arm of the model: from one that swings beside the body there are two ways up, and it would jump from one to the other.
        (Quaternion Upper, Quaternion Lower) To(Vector3 place, Vector3 pole)
        {
            G[upper] = G[lower] = G[Bone.Chest];
            At[lower] = At[upper] + G[upper] * offset[lower];
            At[hand] = At[lower] + G[lower] * offset[hand];
            Reach(upper, lower, hand, place, Upper, Lower, Vector3.Back, .03f, pole);
            return (G[upper], G[lower]);
        }
        var goal = To(wrist, elbow);
        if (raise && share < 1)
        {
            float beside = side == 0 ? -1 : 1;
            var front = To(At[upper] + new Vector3(beside * .06f, -.10f, -.33f), new(beside, -.8f, .1f));
            (a, b) = (Along(a, front.Upper, share, ref ways[side, 0]), Along(b, front.Lower, share, ref ways[side, 1]));
            goal = (Along(front.Upper, goal.Upper, share, ref ways[side, 2]), Along(front.Lower, goal.Lower, share, ref ways[side, 3]));
        }
        (G[upper], G[lower]) = (Along(a, goal.Upper, share, ref ways[side, 4]), Along(b, goal.Lower, share, ref ways[side, 5]));
        At[lower] = At[upper] + G[upper] * offset[lower];
        At[hand] = At[lower] + G[lower] * offset[hand];
        // In the pose of the model the arms are spread and the palms look down.
        var x = fingers.Normalized();
        var y = -(palm - x * x.Dot(palm)).Normalized();
        if (side == 0) x = -x;
        G[hand] = Along(G[hand], new Basis(x, y, x.Cross(y)).GetRotationQuaternion(), share, ref ways[side, 6]);
    }

    // A share of the way from one rotation to another. The shorter way round is chosen once, when it begins, and kept: between two that are nearly opposite it changes from
    // moment to moment, and the arm would jump from one way to the other.
    private readonly Quaternion[,] ways = new Quaternion[2, 7];
    private static Quaternion Along(Quaternion from, Quaternion to, float share, ref Quaternion way)
    {
        var by = (to * Back(from)).Normalized();
        if (share < .01f ? by.W < 0 : by.Dot(way) < 0) by = -by;
        way = by;
        float half = Mathf.Acos(Mathf.Clamp(by.W, -1, 1)), sine = Mathf.Sin(half);
        if (sine < 1e-4f) return to;
        var axis = new Vector3(by.X, by.Y, by.Z) / sine;
        return (new Quaternion(axis.Normalized(), 2 * half * share) * from).Normalized();
    }

    public Vector3 Toe(int side) => At[Bone.Toe(side)] + G[Bone.Toe(side)] * ToeTip;
    public Vector3 Ball(int side) => At[Bone.Toe(side)];
    public Vector3 PalmAt(int side) => At[Bone.Hand(side)] + G[Bone.Hand(side)] * new Vector3(side == 0 ? -Palm : Palm, -.02f, 0);
    public Vector3 Forward(int bone) => G[bone] * Vector3.Forward;

    // Lowest point of a boot: heel or tip. blend: over how many metres the one takes over from the other. A boot that swings low over the grass and tips from its heel to
    // its toe would otherwise be lifted by the one at one moment and by the other at the next, and the knee would snap.
    public float Sole(int side, float blend = 0)
    {
        int foot = Bone.Foot(side);
        float heel = (At[foot] + G[foot] * new Vector3(0, -AnkleHeight, .045f)).Y;
        float tip = (At[foot + 1] + G[foot + 1] * new Vector3(0, -(AnkleHeight + offset[foot + 1].Y), -.075f)).Y;
        return (heel + tip - Mathf.Sqrt((heel - tip) * (heel - tip) + blend * blend)) / 2;
    }

    private static Quaternion Twist(Quaternion q, Vector3 axis)
    {
        float d = q.X * axis.X + q.Y * axis.Y + q.Z * axis.Z;
        var t = new Quaternion(axis.X * d, axis.Y * d, axis.Z * d, q.W);
        return t.LengthSquared() < 1e-6f ? Quaternion.Identity : t.Normalized();
    }

    // The opposite rotation. Unlike Inverse, it accepts the rounding error of a chain of products.
    private static Quaternion Back(Quaternion q) => new(-q.X, -q.Y, -q.Z, q.W);

    // Copy the solved pose to the skeleton. Limb twist is spread over the twist bones so that skin does not wring.
    public void Write(float curl, float spread, float jaw)
    {
        for (int b = 0; b < tpose.Length; b++)
        {
            int bone = driver[b], side = sides[b];
            var turn = G[bone];
            switch (kinds[b])
            {
                case 'S':  // swing of the upper arm or thigh without its twist
                {
                    var before = G[Bone.Parent[bone]];
                    var local = Back(before) * turn;
                    var axis = bone == Bone.Thigh(side) ? Vector3.Down : side == 0 ? Vector3.Left : Vector3.Right;
                    turn = before * (local * Back(Twist(local, axis)));
                    break;
                }
                case 'T':  // forearm: half of the hand's pronation
                {
                    var hand = Back(turn) * G[Bone.Hand(side)];
                    turn *= Pose.Mix(Quaternion.Identity, Twist(hand, side == 0 ? Vector3.Left : Vector3.Right), .5f);
                    break;
                }
                case 'C':  // calf: a third of the foot's yaw
                {
                    var foot = Back(turn) * G[Bone.Foot(side)];
                    turn *= Pose.Mix(Quaternion.Identity, Twist(foot, Vector3.Down), .33f);
                    break;
                }
                case 'H':  // between the two parts of the limb, so that the joint keeps its thickness
                {
                    var before = G[Bone.Parent[bone]];
                    turn = before * Pose.Mix(Quaternion.Identity, (Back(before) * turn).Normalized(), .5f);
                    break;
                }
                case 'F' or 'B':
                {
                    int finger = fingers[b];
                    // fist: how far the hand is from one at rest to a closed one.
                    float sign = side == 0 ? 1 : -1, fist = Mathf.Clamp((curl - .5f) / .3f, 0, 1), bend = kinds[b] == 'B' ? Mathf.Lerp(1.35f, 1.9f, fist) : 1;
                    // At rest each finger curls more than the one before it, from the index to the little finger, and they lie side by side. In a fist all are bent alike. A hand at rest
                    // bends about as much in the middle joints as in the knuckles, a fist nearly twice.
                    float much = curl * Mathf.Lerp(.38f + .17f * finger, .70f + .09f * finger, fist);
                    turn *= finger == 0 ? new Quaternion(Vector3.Up, sign * (.60f - Mathf.Max(spread, 0) * .86f)) * new Quaternion(Vector3.Back, sign * curl * .55f * bend)
                        : new Quaternion(Vector3.Back, sign * much * bend) * new Quaternion(Vector3.Up, sign * (2.5f - finger) * (kinds[b] == 'B' ? 0 : spread * .22f - .13f * (1 - Mathf.Clamp(spread * 4, 0, 1))));
                    break;
                }
                case 'J':
                    turn *= new Quaternion(Vector3.Right, -jaw);
                    break;
            }
            world[b] = turn * tpose[b];
            var up = parent[b] < 0 ? Quaternion.Identity : Back(world[parent[b]]);
            skeleton.SetBonePoseRotation(b, (up * world[b]).Normalized());
        }
        skeleton.SetBonePosePosition(hipsBone, At[0]);
    }
}
