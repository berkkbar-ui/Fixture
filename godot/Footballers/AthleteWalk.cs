using Godot;
using FootballSim;
using System;

// The steps of a man who walks. The recorded ones fit one pace and one direction each, and in a match he changes both with every step: his feet would hang in the air or slide. So at a walk every
// foot has steps of its own. It stays where it stands until the other one is down, and then swings to where his body is about to be. One foot is always on the grass.
internal sealed partial class Athlete
{
    // He walks below this pace, and runs once he is faster by the second figure while the same foot stands in his walk and in the recorded run, or by the third one whatever his feet do.
    private const float WalkPace = 2.8f, Fitting = .3f, Anyhow = 2;
    // How far before his hip a foot lands and how far behind it it leaves: a share of a step, but no more metres than his leg reaches with a flat foot. The share is more than half, so both feet
    // are down for a while.
    private const float Lead = .6f, Reaches = .31f;
    // How long a foot is on its way: so much of the time in which the other one carries him, in seconds between these two.
    private const float Swinging = 1.6f, Quickest = .24f, Slowest = .42f;
    // It lifts before it goes, and is there before it comes down: from which part of a step to which one it moves over the grass.
    private const float Goes = .1f, Arrives = .85f;
    // How far apart the middles of two boots are that pass each other.
    private const float Room = .17f;
    // How far a foot may be out of its place at rest before he takes another step, and between which two distances of both feet to one side of him the steps get quicker, by how much, in metres.
    private const float StrayRest = .17f, StrayLeast = .08f, StrayMost = .25f, StrayHurry = 3.5f;
    private bool walks;
    // How long it is since he began to walk or to run.
    private float changed = 9;
    // Where each foot is, on the grass, how fast it moves there, where its step began and where it leads.
    private readonly Vector3[] tread = new Vector3[2], treadRate = new Vector3[2], leaves = new Vector3[2], goal = new Vector3[2];
    // What is left of the pace that a foot had when he began to walk.
    private readonly Vector3[] rest = new Vector3[2], restRate = new Vector3[2];
    // How much of its step each foot has done, 1 while it stands, and how long the step takes. How high the sole is and was when the step began, and how flat the foot is laid.
    private readonly float[] step = [1, 1], span = new float[2], raise = new float[2], raised0 = new float[2], flat = new float[2];

    // How far a foot has to move aside for a place not to be on the other one, always to its own side.
    private Vector3 Around(Vector3 place, int foot)
    {
        var past = place - tread[1 - foot] with { Y = 0 };
        var aside = body.Here.Basis.X with { Y = 0 } * (foot == 0 ? -1 : 1);
        return aside * Mathf.Max(Room * (1 - Ease(.20f, .34f, Mathf.Abs(past.Dot(body.Here.Basis.Z)))) - past.Dot(aside), 0);
    }

    // Whether he walks, and where his feet are then.
    private bool Pace(BodyFrame p, float dt, bool jump)
    {
        changed += dt;
        bool free = !jump && dt > 0 && (stance < .3f || braking > 0) && footless == 0 && reaching[0] + reaching[1] <= 0 && (p.Contact == Touch.None || Mathf.Abs(p.Age) > .5f);
        bool fits = step[0] >= 1 && step[1] < 1 && pose.Weight.X > .5f || step[1] >= 1 && step[0] < 1 && pose.Weight.Y > .5f;
        if (!free || p.Speed > WalkPace + (!walks ? 0 : fits ? Fitting : Anyhow))
        {
            if (walks) (walks, changed) = (false, 0);
            for (int i = 0; i < 2; i++) flat[i] = jump ? 0 : Mathf.MoveToward(flat[i], 0, dt * 8);
            return false;
        }
        if (!walks)
        {
            (walks, changed) = (true, 0);
            bool Stands(int foot) => locked[foot] && hold[foot] > .6f;
            // Whatever stands goes on standing. If nothing does, the lower foot comes down where it is.
            int low = Stands(0) || Stands(1) ? -1 : soleWas[0] <= soleWas[1] ? 0 : 1;
            for (int i = 0; i < 2; i++)
            {
                (tread[i], leaves[i], raise[i], raised0[i]) = (trod[i], trod[i], soleWas[i], soleWas[i]);
                (step[i], span[i]) = (Stands(i) || i == low ? 1 : Goes, .26f);
                (rest[i], restRate[i]) = (Vector3.Zero, step[i] >= 1 ? Vector3.Zero : goingBy[i]);
            }
        }
        var way = new Vector3(-Mathf.Sin(p.Course), 0, -Mathf.Cos(p.Course));
        float fast = Mathf.Max(p.Speed, .6f), soon = (p.Speed + p.Soon) / 2, going = Ease(.1f, .5f, soon);
        float lead = Mathf.Min(Lead * MathGame.StepLength(fast), Reaches), swing = Mathf.Clamp(Swinging * lead / fast, Quickest, Slowest);
        Span<Vector3> home = stackalloc Vector3[2];
        Span<float> need = stackalloc float[2];
        float astray = 9;
        for (int i = 0; i < 2; i++)
        {
            // Under his hip and a little wider, or as he stands when he stands.
            var hip = rig.At[Bone.Thigh(i)];
            home[i] = body.ToGlobal(rig.Ball(i).Lerp(new(hip.X * 1.15f, 0, hip.Z - .07f), going)) with { Y = 0 };
            var off = home[i] - tread[i] with { Y = 0 };
            // It is time for a step at 1: when his hip has gone its way over the foot, or when the foot is out of place.
            float along = off.Dot(way);
            astray = Mathf.Min(astray, Mathf.Lerp(off.Length(), (off - way * along).Length(), going));
            need[i] = Mathf.Max(along / lead * going, off.Length() / Mathf.Lerp(StrayRest, lead + .08f, going));
            // Nor does he stay with one foot on the other.
            if (Around(tread[i], i).Length() > .05f) need[i] = Mathf.Max(need[i], 1 + (i == 0 ? .01f : 0));
        }
        // On a steady way he steps with the recorded walk, whose hips and arms he has: with the foot that carries nothing in it now.
        bool steady = beside < .3f && new Vector2(push, sway).Length() < .1f;
        int with = !steady ? -1 : pose.Weight.X > .6f && pose.Weight.Y < .35f ? 1 : pose.Weight.Y > .6f && pose.Weight.X < .35f ? 0 : -1;
        int next = with >= 0 && need[with] > .5f ? with : Mathf.Max(need[0], need[1]) < 1 ? -1 : need[0] > need[1] ? 0 : 1;
        if (step[0] >= 1 && step[1] >= 1 && next >= 0)
        {
            (step[next], span[next], leaves[next], raised0[next], rest[next], restRate[next]) = (0, swing, tread[next], raise[next], Vector3.Zero, Vector3.Zero);
        }
        for (int i = 0; i < 2; i++)
        {
            var was = tread[i];
            if (step[i] < 1)
            {
                // Up to two and a half times as quick if the other foot has to leave, and quicker still while he turns off beside his feet: until then he hangs over them like a post.
                step[i] = Mathf.Min(step[i] + dt / span[i] * (1 + (step[1 - i] < 1 ? 0 : Mathf.Clamp(5 * (need[1 - i] - 1), 0, 1.5f)) + StrayHurry * Ease(StrayLeast, StrayMost, astray)), 1);
                float t = step[i], over = Ease(Goes, Arrives, t);
                if (t < Arrives) goal[i] = home[i] + way * (soon * (1 - t) * span[i] + .9f * lead * going);
                if (t < Arrives) goal[i] += Around(goal[i], i);
                Spring(ref rest[i], ref restRate[i], Vector3.Zero, 20, dt);
                tread[i] = leaves[i].Lerp(goal[i], over) + rest[i];
                // Around the foot that stands and not through it, while it is off the ground.
                tread[i] += Around(tread[i], i) * Mathf.Sin(Mathf.Pi * t);
                raise[i] = raised0[i] * (1 - t) * (1 - t) + (.04f + .025f * p.Speed) * span[i] / .36f * Mathf.Sin(Mathf.Pi * t);
            }
            else raise[i] = Mathf.MoveToward(raise[i], 0, 5 * dt);
            treadRate[i] = step[i] >= 1 ? Vector3.Zero : (tread[i] - was) with { Y = 0 } / dt;
            flat[i] = Mathf.MoveToward(flat[i], step[i] < 1 ? .55f : 1, dt * 8);
        }
        return true;
    }
}
