using Godot;
using FootballSim;
using System;

// A foot that carries weight stays where it has landed. The lock sits at the ball of the foot, so that the heel can lift.
internal sealed partial class Athlete
{
    private readonly Vector3[] foothold = new Vector3[2], drift = new Vector3[2], ballWas = new Vector3[2];
    private readonly bool[] locked = new bool[2], stepping = new bool[2];
    // How far each foot is held to the ground, 0 to 1, and how high it clears the grass otherwise.
    private readonly float[] hold = new float[2], holdRate = new float[2], clearance = new float[2], clearRate = new float[2];
    // Where each sole was drawn last, and how high, and how fast it moves over the pitch: one that goes somewhere is lifted, not dragged.
    private readonly Vector3[] trod = new Vector3[2];
    private readonly float[] skim = new float[2], soleWas = new float[2];
    // How much of his weight is on each foot, as far as its ankle and its toes show it.
    private readonly float[] loads = new float[2], loadRate = new float[2];
    private readonly Vector3[] goingBy = new Vector3[2];
    private readonly Vector3[] settling = new Vector3[2], settleRate = new Vector3[2];
    // How far each heel has come up over its toes, in radians, because the body has gone on ahead of it, and how many seconds that takes.
    private readonly float[] heel = new float[2], heelRate = new float[2];
    private const float HeelLead = .055f;
    // What each leg keeps of its length at full stretch, as a share, and what one does that swings or stands unevenly: near it a knee has to turn many times faster than the
    // foot moves. In a cut the leg he stands on is bent as well. A foot on its way to the ball gets there, and the standing leg of a kick stretches.
    private readonly float[] spare = new float[2], spareRate = new float[2];
    private const float FreeLeg = .19f, StandingLeg = .10f;
    // In one-off moves a foot stays where it lands while its ankle is this close to standing height and slower than this.
    // A foothold further than LockReach from where the clip has the foot is given up for a new step.
    private const float LockHeight = .055f, LockSpeed = 1.6f, LockReach = .28f;

    // Seconds from the decision to turn to the push-off.
    private const float CutTime = Player.Plant / 120f;
    // How much of a sharp turn shows in the rest of the body, 0 to 1.
    private float cutting, cuttingRate;

    // The larger of a height and nought, without a corner.
    // Far above it is the height itself, whose exponential is more than a number holds: a boot that a stutter had 70 cm in the ground threw the whole man out of the world.
    private static float Floor(float height, float soft) => height > 20 * soft ? height : soft * Mathf.Log(1 + Mathf.Exp(height / soft));

    // Whether a foot that stays where it is would hang in the air, however low the hips can go.
    private bool OutOfReach(int side, Vector3 ball, Vector3 place)
    {
        var hip = rig.At[Bone.Thigh(side)];
        var ankle = rig.At[Bone.Foot(side)] + body.Here.Basis.Inverse() * (place - ball);
        float flat = new Vector2(ankle.X - hip.X, ankle.Z - hip.Z).Length(), leg = rig.Thigh + rig.Shin, height = hip.Y - .09f - ankle.Y + rig.Sole(side);
        return flat * flat + height * height > leg * leg;
    }

    // How far he has settled on straight legs, 0 to 1.
    private float relaxed;

    // Hold each standing foot at the spot where it landed. The lock sits at the ball of the foot, so the heel can lift.
    private Vector3 weight, weightRate;
    // How fast a boot goes over the grass at most, in m/s, and how far one that stands may be from where his gait has it, in metres.
    private const float Fastest = 14, Astride = .9f;
    // How far apart the middles of two boots are when he runs, as long as neither is that far ahead of the other, in metres.
    private const float Abreast = .20f, Level = .28f, Clear = .45f;

    // How far a foot in the air has to move to its own side for the place under it not to be on the other foot.
    private Vector3 Aside(Vector3 place, int foot)
    {
        var past = (place - trod[1 - foot]) with { Y = 0 };
        var side = body.Here.Basis.X with { Y = 0 } * (foot == 0 ? -1 : 1);
        return side * Mathf.Max(Abreast * (1 - Ease(Level, Clear, Mathf.Abs(past.Dot(body.Here.Basis.Z)))) - past.Dot(side), 0);
    }

    private void Plant(BodyFrame p, float dt, bool jump)
    {
        Span<Vector3> target = stackalloc Vector3[2];
        float drop = 0;
        // How much shorter than its full length a leg stays: a share of .055 is a knee bent by 38 degrees, from where a runner's
        // leg eases on towards 20, .008 is 15 degrees, for one who walks, and a man who has come to rest straightens his all but 10. A leg near its full length snaps when its foot moves, so the faster he goes, the more is left.
        bool rests = p.Speed < .2f;
        relaxed = jump ? rests ? 1 : 0 : Mathf.MoveToward(relaxed, rests ? 1 : 0, dt * (rests ? 1.2f : 5));
        float give = Mathf.Lerp(Mathf.Lerp(.008f, .055f, Ease(1.2f, 2.6f, p.Speed)), .0035f, Ease(0, 1, relaxed));
        // Whoever sets off, brakes, cuts or steps aside swings his legs less evenly than in a steady run: they stay a little shorter and are lifted more gently.
        float uneven = Mathf.Max(Mathf.Max(cutting, braking), Ease(.1f, .4f, new Vector2(push, sway).Length()));
        // At a walk the foot that stands is on the grass, whatever that takes: 0. A runner's may leave it a moment early: 1.
        float brisk = Ease(1.7f, 2.8f, p.Speed);
        // Where a gait has a boot in the ground, the whole man comes up with it: lifting the boot alone would fold the knee he stands on.
        rig.Move(Vector3.Up * (Floor(-Mathf.Min(rig.Sole(0), rig.Sole(1)), .008f) * (1 - Ease(0, .3f, stance))));
        // At a walk his feet have steps of their own, see AthleteWalk.cs.
        bool paced = Pace(p, dt, jump);
        // And his weight is over them: the hips go to where his feet are, to the side at a walk and any way at rest or in a step to the side.
        var above = Vector3.Zero;
        if (paced)
        {
            var between = body.ToLocal((tread[0] + tread[1]) / 2) - (rig.At[Bone.Thigh(0)] + rig.At[Bone.Thigh(1)]) / 2 + Vector3.Forward * .03f;
            var course = body.Here.Basis.Inverse() * new Vector3(-Mathf.Sin(p.Course), 0, -Mathf.Cos(p.Course));
            between.Y = 0;
            above = (between - course * between.Dot(course) * Ease(.1f, .8f, p.Speed) * (1 - beside));
            above = above.LimitLength(.2f);
        }
        if (jump) (weight, weightRate) = (above, Vector3.Zero);
        else Spring(ref weight, ref weightRate, above, 25, dt);
        rig.Move(weight);
        for (int i = 0; i < 2; i++)
        {
            if (flat[i] > 0) rig.Flatten(i, flat[i]);
            // The standing foot of a kick stays behind on the grass while the body goes on over it.
            var stay = i != p.Foot && p.Contact is Touch.Instep or Touch.Laces ? Standing(p) : Vector3.Zero;
            var ankle = rig.At[Bone.Foot(i)] + stay;
            var ground = body.ToGlobal(rig.Ball(i) + stay);
            var glide = jump || dt <= 0 ? Vector3.Zero : ((ground - ballWas[i]) with { Y = 0 }) / dt;
            // No boot is faster, whatever a hiccup of the computer says.
            glide = glide.LimitLength(Fastest);
            float pace = jump || dt <= 0 ? 9 : glide.Length(), sole = rig.Sole(i);
            ballWas[i] = ground;
            // The gait knows which foot carries the weight. In a one-off move it is the low and slow one.
            bool loaded = stance < .3f ? pose.Weight[i] > (locked[i] ? .35f : .6f)
                : ankle.Y < rig.AnkleHeight + LockHeight && sole < .03f && pace < LockSpeed + (locked[i] ? 1.2f : 0) + p.Speed * .12f + 3 * braking;
            // The foot that he plants for a sharp turn comes down nearer to its place and stays there until it has pushed him off, however far his body goes over it.
            bool plants = i == p.CutFoot && p.Cut < CutTime && !jump;
            var spot = plants ? ((p.CutAt - ground) with { Y = 0 }).LimitLength(.3f) : Vector3.Zero;
            // It comes down beside the foot that stands, on its own side, and never on it.
            if (!plants && !paced && !jump) spot += Aside(ground, i) * (1 - stance);
            loaded |= plants && locked[i];
            if (jump || footless > 0 || reaching[i] > 0) loaded = false;
            if (!loaded || drift[i].Length() < .05f) stepping[i] = false;
            if (loaded && !locked[i] && !stepping[i]) foothold[i] = ground + drift[i];
            var off = (foothold[i] - ground) with { Y = 0 };
            // Too far off, or behind him at the full stretch of his leg: time for a step.
            // At a walk he does not give up one foot while the other is in the air.
            stepping[i] |= loaded && (locked[1 - i] || p.Speed > 2.2f || off.Length() > .45f) && (off.Length() > (plants ? .5f : LockReach) || locked[i] && OutOfReach(i, ground, foothold[i]));
            bool fresh = !locked[i];
            locked[i] = loaded && !stepping[i];
            // A standing foot touches the grass, a moving one clears it, and boots never cut into the pitch. All of this eases in and out:
            // a foot that is held or let go at once would jerk the knee.
            float clear = stepping[i] ? .06f : Mathf.Max(.02f * (1 - Ease(0, .3f, stance)), Mathf.Max(.045f * Ease(0, .25f, braking), footless > 0 ? 0 : .015f * Ease(.6f, 2.5f, skim[i])));
            // Who breaks into a run lifts the foot that he has stood on before it goes.
            bool sets = !paced && changed < .12f && !locked[i];
            if (sets) clear = Mathf.Max(clear, .05f);
            // In the first picture after a cut nothing has happened yet: whoever stands or walks has his foot on the grass already. Lifted to be on the safe side it would fold his knees.
            bool down = p.Speed < .3f || p.Speed < 2.5f && pose.Weight[i] > .5f;
            if (jump) (drift[i], driftRate[i], hold[i], holdRate[i], clearance[i], clearRate[i]) = (Vector3.Zero, Vector3.Zero, down && footless == 0 && stance < .3f ? 1 : 0, 0, clear, 0);
            else
            {
                if (!locked[i]) Spring(ref drift[i], ref driftRate[i], spot, 20, dt);
                else if (dt > 0)
                {
                    // It comes to rest within three hundredths of a second and then does not move at all.
                    if (fresh) (settling[i], settleRate[i]) = (Vector3.Zero, glide + driftRate[i]);
                    else Spring(ref settling[i], ref settleRate[i], Vector3.Zero, 115, dt);
                    var next = (off + settling[i]).LimitLength(Astride);
                    driftRate[i] = ((next - drift[i]) / dt).LimitLength(Fastest);
                    drift[i] = next;
                }
                Spring(ref hold[i], ref holdRate[i], locked[i] ? 1 : 0, sets ? 120 : 60, dt);
                Spring(ref clearance[i], ref clearRate[i], clear, sets ? 60 : 30, dt);
            }
            if (paced)
            {
                locked[i] = step[i] >= 1;
                stepping[i] = false;
                foothold[i] = tread[i];
                (drift[i], driftRate[i], settling[i], settleRate[i]) = ((tread[i] - ground) with { Y = 0 }, treadRate[i] - glide, Vector3.Zero, Vector3.Zero);
                (hold[i], holdRate[i], clearance[i], clearRate[i]) = (locked[i] ? 1 : 0, 0, raise[i], 0);
            }
            float free = 1 - reaching[i];
            target[i] = ankle + body.Here.Basis.Inverse() * drift[i] * free + Vector3.Up * Mathf.Lerp(Floor(clearance[i] * free - rig.Sole(i, .03f + .07f * uneven), .015f + .01f * uneven), sole < 0 ? -sole : -sole * Mathf.Exp(-150 * sole * sole), hold[i] * free);
            if (paced) target[i] = ankle + body.Here.Basis.Inverse() * drift[i] + Vector3.Up * (raise[i] - sole);
            reaching[i] = jump ? 0 : Mathf.MoveToward(reaching[i], 0, 8 * dt);
            if (footless == 0)
            {
                // Sink the hips when a planted foot would be out of reach. At a walk the heel makes up for some of it.
                var hip = rig.At[Bone.Thigh(i)];
                float flat = new Vector2(target[i].X - hip.X, target[i].Z - hip.Z).Length(), leg = (rig.Thigh + rig.Shin) * (1 - Mathf.Lerp(spare[i], give / 2, brisk));
                if (locked[i] && flat < leg) drop = Mathf.Max(drop, hip.Y - target[i].Y - Mathf.Sqrt(leg * leg - flat * flat) - (paced ? .02f : 0));
            }
        }
        if (jump) sink = sinkRate = 0;
        else Spring(ref sink, ref sinkRate, Mathf.Clamp(drop, 0, .09f + .08f * cutting + (paced ? .06f : .03f * (1 - brisk))), Mathf.Lerp(50, 30, brisk), dt);
        rig.Move(Vector3.Down * sink);
        for (int i = 0; i < 2; i++)
        {
            // In a run the heel begins to rise before the leg has run out, because it takes that long.
            if (jump) (spare[i], spareRate[i]) = (give, 0);
            else Spring(ref spare[i], ref spareRate[i], paced ? give : Mathf.Max(give, (locked[i] ? StandingLeg * cutting : FreeLeg * uneven * (1 - reaching[i])) * Mathf.Lerp(.3f * Ease(.3f, 1, p.Speed), 1, brisk)), 22, dt);
            float rise = locked[i] ? rig.HeelFor(i, target[i], body.Here.Basis.Inverse() * new Vector3(-Mathf.Sin(p.Course), 0, -Mathf.Cos(p.Course)) * (p.Speed * HeelLead * Ease(5, 8, p.Speed)), spare[i] * (1 - brisk)) : 0;
            if (jump) (heel[i], heelRate[i]) = (0, 0);
            else Spring(ref heel[i], ref heelRate[i], rise, 2 / HeelLead, dt);
            var wanted = heel[i] > .001f ? rig.RaiseHeel(i, target[i], heel[i]) : target[i];
            if (!wanted.IsFinite())
            {
                lost = true;
                wanted = rig.At[Bone.Foot(i)];
                (drift[i], driftRate[i], settling[i], settleRate[i], spare[i], spareRate[i], locked[i], walks) = (Vector3.Zero, Vector3.Zero, Vector3.Zero, Vector3.Zero, give, 0, false, false);
            }
            rig.ReachFoot(i, wanted, spare[i]);
            var tip = rig.Toe(i);
            // No ankle bends as far as a shin can lean over a flat foot. The heel comes up instead, which lets the shin stand up a little: a few times to and fro finds the place where both fit.
            if (jump) (loads[i], loadRate[i]) = (locked[i] ? 1 : 0, 0);
            else Spring(ref loads[i], ref loadRate[i], locked[i] ? 1 : 0, 25, dt);
            for (int again = 0; again < 4; again++)
            {
                float stands = Mathf.Clamp(loads[i], 0, 1);
                // Always from where the foot is wanted, and not from where it came to: near its full stretch a leg would bend a little more each time.
                wanted += rig.Relax(i, stands);
                rig.ReachFoot(i, wanted + Vector3.Up * Floor(-rig.Sole(i), .004f) * (1 - stands), spare[i]);
                // Toes that are on their way to the ball stay on it, and the ankle goes where it has to for that.
                wanted += (tip - rig.Toe(i)) * reaching[i];
            }
            var at = body.ToGlobal(rig.Ball(i));
            skim[i] = jump || dt <= 0 ? 0 : new Vector2(at.X - trod[i].X, at.Z - trod[i].Z).Length() / dt;
            goingBy[i] = jump || dt <= 0 ? Vector3.Zero : ((at - trod[i]) with { Y = 0 } / dt).LimitLength(Fastest);
            trod[i] = at;
            soleWas[i] = rig.Sole(i);
        }
        // Between two steps of a walk neither foot may carry him for a moment, and he would hang in the air. So all of him comes down until a sole that rests is on the grass. One that is on its
        // way somewhere stays above it, or it would drag.
        float over = .09f;
        for (int i = 0; i < 2; i++) over = Mathf.Min(over, Mathf.Max(rig.Sole(i) - .008f, 0) + .09f * Ease(.5f, 1.1f, skim[i]) * (rig.Sole(i) > .012f ? 1 : 0));
        over = footless > 0 || p.Contact != Touch.None && Mathf.Abs(p.Age) < .5f || over >= .09f ? 0 : over * (1 - brisk);
        if (jump) (hang, hangRate) = (over, 0);
        else Spring(ref hang, ref hangRate, over, 45, dt);
        // Never so far that a boot goes into the ground.
        rig.Move(Vector3.Down * Mathf.Clamp(hang, 0, Mathf.Max(Mathf.Min(rig.Sole(0), rig.Sole(1)), 0)));
    }
    // How far he has come down for that.
    private float hang, hangRate;

    // How far a standing foot on the grass is from where the clip has it, which knows nothing of the player's speed.
    private Vector3 Standing(BodyFrame p)
    {
        float t = p.Age, lead = Mathf.Min(p.Duration, .24f), w = Window(-lead, -.4f * lead, .05f, .2f, t);
        if (w <= 0 || p.Speed < .1f) return Vector3.Zero;
        float course = Mathf.AngleDifference(heading, p.Course), reach = .4f / p.Speed;
        return new Vector3(-Mathf.Sin(course), 0, -Mathf.Cos(course)) * p.Speed * w * Mathf.Clamp(-.03f - t, -reach, reach);
    }
}
