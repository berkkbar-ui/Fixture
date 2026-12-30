using Godot;
using FootballSim;
using System;

// Where the weight goes: into a turn, against an opponent, away from a knock, onto a seat.
internal sealed partial class Athlete
{
    // Lean into turns, out of the feet. The angle whose tangent is the sideways acceleration over gravity would be the right one, and looks as if he fell over: he shows a third of it.
    private const float Leans = .35f;
    private void LeanBody(BodyFrame p)
    {
        float free = 1 - given;
        // The clips of a bend and of the first steps lean by themselves.
        float roll = Mathf.Clamp(p.Lean, -.42f, .42f) * Leans * free * (1 - .5f * bend * (1 - cutting)), pitch = Mathf.Clamp(p.Pitch, -.30f, .22f) * Leans * free * (1 - off);
        if (Mathf.Abs(roll) + Mathf.Abs(pitch) < .002f) return;
        TiltHips(new Quaternion(Vector3.Back, -roll) * new Quaternion(Vector3.Right, -pitch));
        // The trunk returns half of the way upright and the head stays level.
        rig.Turn(Bone.Chest, new Quaternion(Vector3.Back, roll * .35f));
        rig.Turn(Bone.Neck, new Quaternion(Vector3.Back, roll * .5f));
    }

    // The recordings of a bend and of a skid put both feet far out to one side, and he hangs over like a post that is about to fall. His feet come in under him until he leans by a few degrees.
    private const float Hangs = .04f;
    private float outside, outsideRate;
    private void StandUp(float dt, bool jump)
    {
        float free = walks ? 0 : Mathf.Max(1 - given, Ease(0, .5f, braking)) * (footless > 0 ? 0 : 1);
        float beyond = ((rig.At[Bone.Foot(0)].X + rig.At[Bone.Foot(1)].X) / 2 - (rig.At[Bone.Hips].X + rig.At[Bone.Neck].X) / 2) * free;
        if (jump) (outside, outsideRate) = (beyond, 0);
        else Spring(ref outside, ref outsideRate, beyond, 45, dt);
        float inwards = Hangs * MathF.Tanh(outside / Hangs) - outside;
        if (Mathf.Abs(inwards) < .001f) return;
        for (int i = 0; i < 2; i++) rig.Put(i, rig.At[Bone.Foot(i)] + Vector3.Right * inwards);
    }

    // Tip the body over its feet. A boot on the grass keeps its height and its angle and goes half of the way, one in the air goes with the body.
    private void TiltHips(Quaternion tilt)
    {
        Span<Vector3> ankle = [rig.At[Bone.Foot(0)], rig.At[Bone.Foot(1)]];
        Span<Quaternion> foot = [rig.G[Bone.Foot(0)], rig.G[Bone.Foot(1)]];
        Span<float> air = [Ease(.02f, .45f, rig.Sole(0)), Ease(.02f, .45f, rig.Sole(1))];
        rig.Move(tilt * rig.At[0] - rig.At[0]);
        rig.Turn(Bone.Hips, tilt);
        for (int i = 0; i < 2; i++)
        {
            Vector3 with = rig.At[Bone.Foot(i)], stay = new((with.X + ankle[i].X) * .5f, ankle[i].Y, (with.Z + ankle[i].Z) * .5f);
            rig.Put(i, stay.Lerp(with, air[i]));
            var now = rig.G[Bone.Foot(i)];
            rig.Turn(Bone.Foot(i), Pose.Mix(foot[i], now, air[i]) * Undo(now));
        }
    }

    // Tip the upper body over towards a direction, hips first. The head stays with its horizon.
    private void TipOver(Vector3 way, float hips, float chest)
    {
        var axis = Vector3.Up.Cross(way.Normalized());
        TiltHips(new Quaternion(axis, hips));
        rig.Turn(Bone.Chest, new Quaternion(axis, chest));
        rig.Turn(Bone.Neck, new Quaternion(axis, -.6f * (hips + chest)));
    }

    // With the ball at his feet: lower, the knees bent and the arms a little out, the more so near an opponent. Before a touch to one side the hips turn there first and the
    // shoulders follow. A man who is good at it sinks lower and swings more freely, one who is not stays stiff and upright.
    private void Carry(BodyFrame p, float dt, bool jump)
    {
        bool has = p.Carry && !p.Keeper && !p.Holding && p.Skill == Trick.None && (p.Age > .35f || p.Age < -.4f);
        float near = Mathf.Max(Ease(3, 1, distance), p.Shield), free = 1 - given;
        float side = has && p.Due < .12f && p.DueKind is 0 or 1 && p.Way != default ? Mathf.Clamp(Mathf.Atan2(p.Way.X, -p.Way.Z), -1.3f, 1.3f) : 0;
        if (jump) (settled, settledRate, swerve, swerveRate) = (has ? 1 : 0, 0, 0, 0);
        else
        {
            Spring(ref settled, ref settledRate, has ? 1 : 0, 9, dt);
            Spring(ref swerve, ref swerveRate, side, side == 0 ? 8 : 20, dt);
        }
        // The clip of the first steps is low and leans by itself.
        float w = settled * free * Ease(.4f, 2, p.Speed) * (1 - off);
        if (w < .01f && Mathf.Abs(swerve) < .01f) return;
        float loose = .6f + .8f * p.Craft;
        Span<Vector3> ankle = [rig.At[Bone.Foot(0)], rig.At[Bone.Foot(1)]];
        rig.Move(Vector3.Down * w * (.022f + .024f * near + .014f * p.Craft) * (1 - .5f * Ease(6, 8.5f, p.Speed)));
        for (int i = 0; i < 2; i++) rig.Put(i, ankle[i]);
        float turn = swerve * loose * free;
        TiltHips(new Quaternion(Vector3.Up, -.22f * turn) * new Quaternion(Vector3.Back, -.06f * turn) * new Quaternion(Vector3.Right, -w * (.03f + .05f * near)));
        rig.Turn(Bone.Chest, new Quaternion(Vector3.Up, .16f * turn) * new Quaternion(Vector3.Back, -.05f * turn));
        for (int i = 0; i < 2; i++)
        {
            float beside = i == 0 ? -1 : 1, reach = Mathf.Max(0, -beside * turn);
            rig.Turn(Bone.Arm(i), new Quaternion(Vector3.Back, beside * w * (.10f + .14f * near + .08f * loose) + beside * .30f * reach));
        }
    }
    // How far he has settled into that, and how far his body leads the next touch to one side.
    private float settled, settledRate, swerve, swerveRate;

    // Shoulder to shoulder: his weight goes into the opponent, wherever he is, and the arms keep him off.
    private void Shoulder(BodyFrame p)
    {
        var press = p.Brace * (1 - given);
        float w = press.Length();
        if (w < .02f) return;
        TipOver(press, .13f * w, .11f * w);
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1 : 1, beside = Mathf.Max(0, press.X * side), ahead = Mathf.Max(0, -press.Z), behind = Mathf.Max(0, press.Z);
            // The elbow goes out against a man at his side or back. Against one in front the hands go up, on either side of him.
            rig.Turn(Bone.Arm(i), new Quaternion(Vector3.Back, side * (.5f * beside + .45f * behind + .4f * ahead)) * new Quaternion(Vector3.Right, .4f * ahead - .3f * behind));
            rig.Turn(Bone.Fore(i), new Quaternion(Vector3.Right, .5f * beside + .6f * ahead));
        }
    }

    // A knock sends the body the way it came, further when he runs, and he catches himself a little past upright. His steps carry on.
    private void Reel(BodyFrame p)
    {
        float t = p.Stumble;
        if (t is < 0 or > .85f) return;
        float far = (Window(0, .12f, .17f, .5f, t) - .22f * Window(.4f, .56f, .6f, .85f, t)) * (1 - .8f * given);
        var way = p.Knock + Vector3.Forward * .5f * Ease(1, 5, p.Speed);
        if (way.LengthSquared() < .01f) return;
        TipOver(way, .24f * far, .26f * far);
    }

    // On the bench: the hips on the seat, the feet on the ground in front of it and the hands on the thighs.
    private void Sit(BodyFrame p, float dt, bool jump)
    {
        bool sits = p.Gesture == Gesture.Sit;
        seated = jump ? sits ? 1 : 0 : Mathf.MoveToward(seated, sits ? 1 : 0, dt * 2.5f);
        if (seated <= 0) return;
        float down = Ease(0, 1, seated), wide = .13f + id * 5 % 4 * .02f;
        rig.Turn(Bone.Spine, new Quaternion(Vector3.Right, -down * (.10f + id * 3 % 5 * .05f)));
        rig.Move(Vector3.Down * down * (rig.At[0].Y - .66f));
        for (int j = 0; j < 2; j++)
        {
            float side = j == 0 ? -1 : 1;
            rig.ReachFoot(j, rig.At[Bone.Foot(j)].Lerp(new(side * wide, rig.AnkleHeight, -.44f - (id + j) % 3 * .05f), down), 0);
            rig.ReachHand(j, rig.At[Bone.Hand(j)].Lerp(new(side * (wide + .04f), .74f, -.36f), down));
        }
        footless = 1;
    }
    private float seated;
}
