using Godot;
using System;

// What the recordings do not have. They are of rested men, and of thinner ones.
internal sealed partial class Athlete
{
    // A tired man's trunk sinks over his hips, his shoulders come forward, his arms get heavy and his head goes down when nothing happens near him.
    private void Bear(BodyFrame p)
    {
        float worn = Ease(.25f, .75f, p.Tired) * (p.Holding || p.Keeper ? 0 : 1), slow = 1 - Ease(2, 6, p.Speed);
        if (worn < .01f) return;
        Add(Bone.Spine, new Vector3(-.05f, 0, 0) * worn);
        Add(Bone.Ribs, new Vector3(-.05f, 0, 0) * worn);
        Add(Bone.Chest, new Vector3(-.06f, 0, 0) * worn);
        Add(Bone.Neck, new Vector3(.10f - .12f * slow, 0, 0) * worn);
        for (int i = 0; i < 2; i++) Add(Bone.Clav(i), new Vector3(0, i == 0 ? -.10f : .10f, 0) * worn);

        // Turned in the frame of the bone that it hangs from, by an angle about each axis: x backwards, y to the left, z to the left side.
        void Add(int bone, Vector3 by) => pose.Q[bone] = (Turned(by) * pose.Q[bone]).Normalized();
    }

    // His trunk stands upright over his hips: what a recording or a bend leans it further than this, in radians, is taken back, to the side and forwards, at rest and at a sprint.
    private const float SideRest = .02f, SideRun = .06f, AheadRest = .07f, AheadRun = .24f;
    private void Straighten(BodyFrame p)
    {
        // In a skid as well, which is a recording like that of a tackle but leaves him on his feet.
        float free = Mathf.Max((1 - busy) * (1 - given), Ease(0, .5f, braking)), run = Ease(1, 6.5f, p.Speed);
        if (free < .01f || p.Keeper && p.Dive != 0) return;
        // The hips first, over feet that stay where they are.
        Vector3 left = rig.At[Bone.Foot(0)], right = rig.At[Bone.Foot(1)];
        Straight(Bone.Hips, HipsAslant, free);
        rig.Put(0, left);
        rig.Put(1, right);
        var up = rig.At[Bone.Neck] - rig.At[Bone.Hips];
        if (up.Y < .2f) return;
        float side = Mathf.Atan2(up.X, up.Y), ahead = Mathf.Atan2(-up.Z, up.Y), most = Mathf.Lerp(SideRest, SideRun, run), far = Mathf.Lerp(AheadRest, AheadRun, run);
        // Softly, so that no edge shows where it begins.
        float roll = side - most * MathF.Tanh(side / most), pitch = Mathf.Max(ahead, 0) is var on ? on - far * MathF.Tanh(on / far) : 0;
        rig.Turn(Bone.Spine, new Quaternion(Vector3.Back, roll * free) * new Quaternion(Vector3.Right, pitch * free));
        Straight(Bone.Chest, ShouldersAslant, free);
    }

    // How far hips, shoulders and head may be aslant, in radians. A man who runs carries his eyes level.
    private const float HipsAslant = .06f, ShouldersAslant = .07f, HeadAslant = .035f;

    // How far a neck leans to a side and forwards at most, in radians.
    private const float NeckAside = .05f, NeckAhead = .25f;

    // A neck stands under its head. Where he looks to the side or down it would otherwise hang over with a level head on it, as if it were broken. The head keeps the way it faces.
    private void LiftNeck(float share)
    {
        var up = rig.At[Bone.Head] - rig.At[Bone.Neck];
        if (share < .01f || up.Y < .03f) return;
        float side = Mathf.Atan2(up.X, up.Y), ahead = Mathf.Atan2(-up.Z, up.Y);
        side = NeckAside * MathF.Tanh(side / NeckAside);
        if (ahead > 0) ahead = NeckAhead * MathF.Tanh(ahead / NeckAhead);
        var to = new Vector3(Mathf.Tan(side), 1, -Mathf.Tan(ahead)).Normalized();
        var faces = rig.G[Bone.Head];
        rig.Turn(Bone.Neck, Quaternion.Identity.Slerp(new Quaternion(up.Normalized(), to), share).Normalized());
        rig.Turn(Bone.Head, (faces * rig.G[Bone.Head].Inverse()).Normalized());
    }

    // Turns a part of him about the way it faces until one side is hardly lower than the other.
    private void Straight(int bone, float most, float share)
    {
        var across = rig.G[bone] * Vector3.Right;
        float roll = Mathf.Asin(Mathf.Clamp(across.Y, -1, 1)), kept = most * MathF.Tanh(roll / most);
        var flat = across with { Y = 0 };
        if (flat.LengthSquared() < .1f) return;
        var to = flat.Normalized() * Mathf.Cos(kept) + Vector3.Up * Mathf.Sin(kept);
        rig.Turn(bone, Quaternion.Identity.Slerp(new Quaternion(across.Normalized(), to.Normalized()), share).Normalized());
    }

    // How far out an upper arm hangs at rest, in radians, and how close an elbow and a wrist come to the middle of the body, in metres for a man of 1.80 m: beside the thigh and the shorts over it.
    private const float ArmOut = .10f, ElbowOut = .235f, WristOut = .245f;

    // The men who were recorded wore markers on their hips and thighs and kept their arms away from them. Without anything to do an arm hangs down: the whole of it turns in about the
    // shoulder, and the elbow bends in front of him and not out to the side.
    private readonly float[] droop = new float[4], droopRate = new float[4];
    private void Hang(BodyFrame p, float dt, bool jump)
    {
        float idle = (1 - Ease(1.2f, 2.6f, p.Speed)) * (1 - busy) * (p.Keeper ? 1 - Ease(0, 1, ready) : 1);
        if (p.Holding || p.Gesture != Gesture.None || p.Cheer >= 0) idle = 0;
        for (int i = 0; i < 2; i++)
        {
            float way = i == 0 ? -1 : 1;
            // The upper arm first, and then the forearm as far as the wrist stays beside the thigh. Only of an arm that hangs all the way down, and not of one that he holds before him.
            var down = rig.At[Bone.Fore(i)] - rig.At[Bone.Arm(i)];
            var low = rig.At[Bone.Hand(i)] - rig.At[Bone.Fore(i)];
            float hangs = idle * Ease(-.02f, -.18f, down.Y) * Ease(-.04f, -.18f, low.Y);
            // The elbow stays outside of his ribs, whichever way he leans.
            float ribs = Mathf.Atan2(ElbowOut * rig.Shin / .432f - (rig.At[Bone.Arm(i)].X - rig.At[Bone.Ribs].X) * way, Mathf.Max(-down.Y, .05f));
            In(i, Bone.Arm(i), Mathf.Max(Mathf.Atan2(down.X * way, Mathf.Max(-down.Y, .05f)) - Mathf.Max(ArmOut, ribs), 0) * hangs);
            low = rig.At[Bone.Hand(i)] - rig.At[Bone.Fore(i)];
            float splay = Mathf.Atan2(low.X * way, Mathf.Max(-low.Y, .05f)), least = Mathf.Max(Mathf.Atan2(WristOut * rig.Shin / .432f - rig.At[Bone.Fore(i)].X * way, Mathf.Max(-low.Y, .05f)), -.05f);
            In(2 + i, Bone.Fore(i), (splay - Mathf.Clamp(splay, least, Mathf.Max(least, .06f))) * hangs);

            void In(int k, int bone, float angle)
            {
                if (jump) (droop[k], droopRate[k]) = (angle, 0);
                else Spring(ref droop[k], ref droopRate[k], angle, 14, dt);
                rig.Turn(bone, new Quaternion(Vector3.Back, -way * droop[k]));
            }
        }
    }
}
