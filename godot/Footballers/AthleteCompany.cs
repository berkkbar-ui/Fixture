using System.Linq;
using Godot;

// Whoever is next to him: an arm around a team-mate in joy, and room for the elbows of everybody else.
internal sealed partial class Athlete
{
    private Athlete? next, second;    // the two who are nearest to him, and how far away the first is
    private float distance;
    private bool glad;
    private readonly float[] clasp = new float[2];      // how far each hand is on a team-mate's shoulder, and where that is
    private readonly Vector3[] hug = new Vector3[2];
    private readonly Vector3[] room = new Vector3[2], roomRate = new Vector3[2];    // how far each hand gives way to the man beside him
    private Vector3 aside, asideRate, gaveHips, gaveNeck;   // and how far his shoulders do, and with them his hips and his neck

    private void Meet(Athlete[] all)
    {
        (next, second, distance) = (null, null, 9);
        float further = 9;
        for (int i = 0; i < all.Length; i++)
        {
            var other = all[i];
            float gap = other == this || !other.body.Visible ? 9 : other.body.Position.DistanceTo(body.Position);
            if (gap < distance) (second, further, next, distance) = (next, distance, other, gap);
            else if (gap < further) (second, further) = (other, gap);
        }
    }

    // Around the scorer a hand goes to the shoulder of the man beside him.
    private void Embrace(BodyFrame p, float dt, bool jump)
    {
        for (int j = 0; j < 2; j++)
        {
            float want = 0;
            if (p.Cheer >= 0 && next is { glad: true } mate)
            {
                var there = body.ToLocal(mate.body.Position);
                float side = j == 0 ? -there.X : there.X;
                want = Ease(1.5f, 1.1f, distance) * Ease(-.1f, .25f, side / Mathf.Max(distance, .01f)) * Ease(4, 1.5f, p.Speed);
                int shoulder = mate.body.ToLocal(body.Position).X < 0 ? 0 : 1;
                var place = body.ToLocal(mate.body.ToGlobal(mate.rig.At[Bone.Arm(shoulder)])) + Vector3.Up * .1f;
                hug[j] = clasp[j] < .02f ? place : hug[j].Lerp(place, 1 - Mathf.Exp(-12 * dt));
            }
            clasp[j] = jump ? want : Mathf.MoveToward(clasp[j], want, 2.5f * dt);
            if (clasp[j] > 0) rig.ReachHand(j, rig.At[Bone.Hand(j)].Lerp(hug[j], Ease(0, 1, clasp[j])));
        }
    }

    // Nobody runs through anybody. The match keeps men 60 cm apart on the ground, but a stride, a lean and a push carry a trunk up to 50 cm away from there, and two who
    // do that towards each other would be in the same place. Each straightens up, over his feet, by half of what is missing.
    private void KeepApart(float dt, bool jump)
    {
        var push = Beside(next) + Beside(second);
        if (jump) (aside, asideRate) = (push, Vector3.Zero);
        else Spring(ref aside, ref asideRate, push, 36, dt);
        Vector3 hips = rig.At[Bone.Hips], neck = rig.At[Bone.Neck];
        float far = aside.Length();
        if (far > .001f) TiltHips(new Quaternion(Vector3.Up.Cross(aside / far), far / Shoulders));
        (gaveHips, gaveNeck) = (rig.At[Bone.Hips] - hips, rig.At[Bone.Neck] - neck);
    }

    // The height at which two men who run into each other touch first, in metres.
    private const float Shoulders = 1.3f;

    // How far his shoulders have to go for his trunk to stay out of another one, both upright.
    private Vector3 Beside(Athlete? man)
    {
        // From the middle of one trunk to that of the other when they touch, in metres: 24 cm is the depth of a man's chest, and a shirt. No more than a lean of 17 degrees.
        const float thick = .28f, most = .4f;
        if (man == null || man.body.Position.DistanceTo(body.Position) >= 1.4f) return default;
        // Where he would be if he did not give way himself.
        var trunk = man.Trunk;
        var turned = man.body.Basis;
        Vector3 low = body.ToLocal(trunk.Low - turned * man.gaveHips), high = body.ToLocal(trunk.High - turned * man.gaveNeck), hips = rig.At[Bone.Hips], neck = rig.At[Bone.Neck];
        float upright = Ease(.6f, .85f, (high - low).Normalized().Y) * Ease(.6f, .85f, (neck - hips).Normalized().Y), far = 0;
        // Away from where the other one stands, also when the two have already changed sides.
        var way = -body.ToLocal(man.body.Position) with { Y = 0 };
        if (upright <= 0 || way.IsZeroApprox()) return default;
        way = way.Normalized();
        // Two who lean across each other touch higher or lower once they have moved a little, so again from there. Three times are enough for a centimetre.
        for (int i = 0; i < 3; i++)
        {
            Vector3 less = way * (far * hips.Y / Shoulders), more = way * (far * neck.Y / Shoulders);
            var near = Geometry3D.GetClosestPointsBetweenSegments(hips + less, neck + more, low, high);
            var gap = (near[0] - near[1]) with { Y = 0 };
            float along = gap.Dot(way), across = (gap - way * along).Length();
            if (across < thick) far += Mathf.Max(0, Mathf.Sqrt(thick * thick - across * across) - along);
        }
        return way * Mathf.Min(far / 2, most) * upright;
    }

    // No arm goes through the men beside him: where it would, it gives way to the surface of a trunk, as softly as an arm that is pushed.
    private readonly float[] apart = [1, 1];
    private readonly Vector3[] kept = new Vector3[2], keptRate = new Vector3[2];
    private void MakeRoom(float dt, bool jump, bool own)
    {
        for (int j = 0; j < 2; j++)
        {
            var push = Away(next, j);
            var other = Away(second, j);
            // Between two men he gives way to the one he is deeper in, and to the other as far as that does not undo it.
            if (other.LengthSquared() > push.LengthSquared()) (push, other) = (other, push);
            if (push != Vector3.Zero) push += other - push.Normalized() * Mathf.Min(0, other.Dot(push.Normalized()));
            if (jump) (room[j], roomRate[j]) = (push, Vector3.Zero);
            else Spring(ref room[j], ref roomRate[j], push, 32, dt);
            // Nor through himself, unless he puts his hands on his own body. That follows from his pose alone and needs next to no time. A hand that is moved turns its forearm as well, which takes some of it away again: so by more than it is deep.
            var aside = room[j];
            if (own) apart[j] = jump ? 0 : Mathf.MoveToward(apart[j], 0, dt * 5);
            else apart[j] = jump ? 1 : Mathf.MoveToward(apart[j], 1, dt * 5);
            var clear = Inside(j, out _) * apart[j];
            if (jump) (kept[j], keptRate[j]) = (clear, Vector3.Zero);
            else Spring(ref kept[j], ref keptRate[j], clear, 100, dt);
            aside += kept[j] * 1.7f;
            float deep = aside.Length();
            if (deep > .0005f) rig.ReachHand(j, rig.Clear(j, rig.At[Bone.Hand(j)] + aside), Ease(0, .03f, deep));
        }
    }

    // By how much a joint of a leg changes its pace from one hundred-and-twentieth of a second to the next at most, in radians a second.
    // The steps of a walk are planned for the leg they have, and need more of it for a moment where they begin and end.
    private const float Jerks = 9, Steps = 16;

    // Whatever has moved an arm by now, or a leg that swings, it weighs something. Where a gesture, a man beside him or a bend that turns over would throw a joint of it from one picture to the next, the joint
    // goes on as it was turning and gives in within a tenth of a second: what Smooth does for the clips, for all that comes after them. Not for hands that have to be in one
    // place, on the ball or, in a gesture, on his own body. Nor for a foot that carries him, comes down or is about to play the ball: what is left there goes at once.
    private void Weigh(float dt, bool jump, bool busyHands)
    {
        if (dt <= 0 && !jump) return;
        for (int k = 0; k < arms.Length; k++)
        {
            // Three joints of each arm and of each leg, and then the toes.
            int side = k < 12 ? k / 3 % 2 : k - 12;
            bool leg = k >= 6, lands = leg && (locked[side] || walks || rig.Sole(side) < .05f), held = leg ? lands || reaching[side] > .6f || footless > 0 : busyHands;
            float stiff = !held ? 30 : lands ? 130 : 60;
            int bone = k >= 12 ? Bone.Toe(side) : (leg ? Bone.Thigh(side) : Bone.Arm(side)) + k % 3;
            var arm = arms[k];
            var asked = rig.Local(bone);
            var turn = jump ? Vector3.Zero : Angle(asked * Undo(arm.Asked)) / dt;
            bool thrown = !jump && !held && !arm.Thrown && (turn - arm.AskedPace).Length() > 14;
            if (jump || held && !leg) (arm.Off, arm.OffRate) = (Vector3.Zero, Vector3.Zero);
            else if (thrown) (arm.Off, arm.OffRate) = (Angle(Turned(arm.Pace * dt) * arm.Shown * Undo(asked)), Vector3.Zero);
            else
            {
                // One picture later the new pace is known.
                if (arm.Thrown) arm.OffRate = (arm.Pace - turn).LimitLength(30);
                Spring(ref arm.Off, ref arm.OffRate, Vector3.Zero, stiff, dt);
            }
            var shown = (Turned(arm.Off) * asked).Normalized();
            if (leg && !jump)
            {
                // A foot that is held to the grass or to the ball asks its knee for any pace from one picture to the next. No knee does that: it changes its pace by so much at most, and what is
                // left over is made up in the next few pictures, while the boot is off its place by a centimetre or two.
                var change = Angle(shown * Undo(arm.Shown)) / dt - arm.Pace;
                float most = (walks ? Steps : Jerks) * dt * 120;
                if (change.LengthSquared() > most * most)
                {
                    var pace = arm.Pace + change.LimitLength(most);
                    shown = (Turned(pace * dt) * arm.Shown).Normalized();
                    (arm.Off, arm.OffRate) = (Angle(shown * Undo(asked)), pace - turn);
                }
            }
            arm.Pace = jump ? Vector3.Zero : Angle(shown * Undo(arm.Shown)) / dt;
            (arm.Asked, arm.AskedPace, arm.Shown, arm.Thrown) = (asked, turn, shown, thrown);
            if (!arm.Off.IsZeroApprox()) rig.Bend(bone, shown);
        }
    }

    // A joint of an arm or a leg: how it is asked to stand and how it is shown, both with the pace at which that turns, and what is left of the difference.
    private sealed class Joined
    {
        public Quaternion Asked = Quaternion.Identity, Shown = Quaternion.Identity;
        public Vector3 AskedPace, Pace, Off, OffRate;
        public bool Thrown;
    }
    private readonly Joined[] arms = [.. Enumerable.Range(0, 14).Select(_ => new Joined())];

    // How far his hands are closed, 0 to 1, as they are in a run.
    private float fist;

    // How far a hand has to move for it and the forearm to stay out of his own trunk, hips and thighs with the clothes over them, and how deep they are inside.
    private Vector3 Inside(int j, out float deepest)
    {
        // Half widths and depths of a man of 1.80 m in his shirt and shorts, and half of a forearm or a hand.
        const float arm = .030f, belly = .150f, back = .135f;
        float size = (rig.Thigh + rig.Shin) / .881f;
        Vector3 push = default, elbow = rig.At[Bone.Fore(j)], wrist = rig.At[Bone.Hand(j)], tip = wrist + (rig.PalmAt(j) - wrist) * Mathf.Lerp(1.75f, 1.15f, fist);
        Vector3 low = rig.At[Bone.Hips] - rig.G[Bone.Hips] * new Vector3(0, .06f, 0) * size, up = rig.At[Bone.Chest] - low;
        var turned = rig.G[Bone.Spine].Inverse();
        deepest = 0;
        float sum = 0;
        for (float part = .3f; part <= 1.65f; part += .15f)
        {
            var at = part <= 1 ? elbow.Lerp(wrist, part) : wrist.Lerp(tip, (part - 1) / .65f);
            // The trunk is an oval, narrower at the waist.
            float along = (at - low).Dot(up) / up.LengthSquared();
            if (along is > -.1f and < 1.1f)
            {
                var off = turned * (at - low - up * along);
                float wide = (Mathf.Lerp(.175f, .150f, Ease(0, .5f, along)) + .025f * Ease(.5f, 1, along) + arm) * size, thick = (off.Z < 0 ? belly : back) * size;
                float far = new Vector2(off.X / wide, off.Z / thick).Length();
                if (far < 1) Push(rig.G[Bone.Spine] * new Vector3(off.X / wide, 0, off.Z / thick).Normalized(), (1 - far) * Mathf.Lerp(wide, thick, Mathf.Abs(off.Z) / Mathf.Max(new Vector2(off.X, off.Z).Length(), .001f)) * Ease(-.1f, .05f, along) * Ease(1.1f, .95f, along), part, ref deepest);
            }
            for (int leg = 0; leg < 2; leg++)
            {
                Vector3 hip = rig.At[Bone.Thigh(leg)], bone = rig.At[Bone.Leg(leg)] - hip;
                float down = (at - hip).Dot(bone) / bone.LengthSquared();
                if (down is < 0 or > 1) continue;
                var off = at - hip - bone * down;
                float round = (Mathf.Lerp(.110f, .070f, down) + arm) * size, gap = off.Length();
                if (gap < round && gap > .005f) Push(off / gap, (round - gap) * Ease(0, .1f, down), part, ref deepest);
            }
        }
        return sum > 1e-12f ? push / sum : Vector3.Zero;

        void Push(Vector3 way, float much, float part, ref float deepest)
        {
            deepest = Mathf.Max(deepest, much);
            // Halfway up the forearm the hand has to move further to make the same room.
            much /= Mathf.Clamp(part, .5f, 1);
            // The deepest places count most, and one takes over from the other without a jump.
            push += way * much * much * much * much;
            sum += much * much * much;
        }
    }

    // How far a hand has to move for the forearm to stay out of somebody's trunk.
    private Vector3 Away(Athlete? man, int j)
    {
        // Half a trunk and an arm, in metres, and some more because the arm of a runner swings on while it gives way. By feel.
        const float thick = .3f;
        if (man == null || man.body.Position.DistanceTo(body.Position) >= 1.4f) return default;
        var trunk = man.Trunk;
        Vector3 low = body.ToLocal(trunk.Low), up = body.ToLocal(trunk.High) - low, push = default;
        for (float part = .25f; part <= 1; part += .25f)
        {
            var at = rig.At[Bone.Fore(j)].Lerp(rig.PalmAt(j), part);
            float along = (at - low).Dot(up) / up.LengthSquared();
            var off = at - low - up * along;
            float gap = off.Length(), inside = (thick - gap) * Ease(-.15f, .05f, along) * Ease(1.25f, 1.05f, along);
            // Halfway up the forearm the hand has to move further to make the same room.
            inside /= Mathf.Max(part, .5f);
            if (inside > push.Length()) push = (gap > .01f ? off / gap : -low.Normalized()) * inside;
        }
        return push;
    }
}
