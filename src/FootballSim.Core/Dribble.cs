using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    // Running with the ball. It rolls free all the time, and only a foot changes that: one that is swinging, that can get to it, and that has a reason to. The reason is always the
    // same: left alone, the ball would not be where the next step can play it. So a straight run takes a touch every other step, a turn takes one at once, and nobody taps at a
    // ball that already goes where he wants it.
    public sealed partial class Match
    {
        // As far as this from his hips a man gets a foot to the ball in his stride, and as far as this at a stretch, in metres.
        const float Leg = .95f, Stretched = 1.15f;
        // Ticks between two touches: no step is shorter, and on the spot he takes his time.
        const int Paced = 16, Fiddles = 26;

        void Dribble(Player p, Command order)
        {
            float dist = Dist(Ball.P, p.P);
            // Heavy touch or the ball got away: possession is lost and the ball becomes loose.
            if (dist > (p.TouchKind == 2 ? 7.5f : 3.2f) || Ball.H > 2)
            {
                Carrier = -1;
                Ball.Step();
                Loose();
                return;
            }
            var thief = dist > .7f ? Poacher(p, dist) : null;
            if (thief != null)
            {
                Carrier = -1;
                Ball.Step();
                Receive(thief, orders[thief.Id], Human(thief));
                Teams[thief.Team].Interceptions++;
                return;
            }
            Ball.Step();
            p.Shield = Shielding(p, order.Jockey);
            // One that drops from his chest or thigh has to be down before a foot can take it along.
            if (Ball.H < Ankle) Tap(p, order);
        }

        // Asked for a long touch: the next time his foot gets to the ball he pushes it that way.
        void KnockOn(Player p, V way)
        {
            if (Carrier != p.Id || p.Holding || setPiece) return;
            (p.PushUntil, p.PushWay) = (Tick + 48, way == default ? p.Face : Unit(way));
        }

        // How far a touch on the run strays.
        static float Loose(Player p) => Max(.02f, 1 - p.Rate(Stat.Dribbling));

        // Seconds after which he is to have caught up with a ball that he has pushed on, if nobody is in the way: some eight metres at a run.
        const float Chase = 1.2f;
        // Where the ball was going before the last push, and when that was. It comes out of nothing, unlike the touches of a run, which have a beat.
        Ball unpushed;
        int pushed = -1000;

        // Past an opponent or into space, to be run after: as hard as his own legs can follow.
        void Push(Player p, int foot)
        {
            V way = p.PushWay, meets = p.Carried(way, p.Top, Chase, out _) + way * Leg;
            p.PushUntil = -1;
            (unpushed, pushed) = (Ball, Tick);
            float pace = Ball.Push(Len(meets - Ball.P), Chase, way);
            Ball.Play(Rotate(way, Loose(p) * (Rand() - .5f) * .3f) * Math.Clamp(pace, Len(p.Velocity) + 5, 15));
            Touched(p, foot, 2);
            Teams[p.Team].Dribbles++;
        }

        void Touched(Player p, int foot, int kind) => (p.TouchTick, p.TouchFoot, p.TouchKind, p.Spent) = (Tick, foot, kind, foot);

        // The foot that plays a ball which will not wait: the free one, or else the next.
        int Foot(Player p) => p.FreeFoot(Ball.P) is var free && free >= 0 ? free : p.NextFoot;

        // Where a man on the ball will be after a time running a way.
        static V Carried(Player p, V heading, float time, bool sprint, bool brisk = false) => p.Carried(heading, p.WithBall(sprint, brisk, false), time, out _);

        // By how much a step in his stats shortens the way that he lets the ball run ahead of him: good feet have it on a string, a centre-back pushes it on and goes after it.
        const float Closer = .3f;

        void Tap(Player p, Command order)
        {
            V rel = Ball.P - p.P;
            float dist = Len(rel), speed = Len(p.Velocity), wish = Min(1, Len(order.Move));
            if (Tick - p.TouchTick < (speed < Slow ? Fiddles : Paced) || dist > Stretched) return;
            int foot = p.FreeFoot(Ball.P);
            if (Tick < p.PushUntil)
            {
                if (foot >= 0) Push(p, foot); else p.Wants = p.NextFoot;
                return;
            }
            bool moving = wish > .1f, guard = false;
            V heading = moving ? order.Move / Len(order.Move) : speed > .5f ? p.Velocity / speed : p.Face;
            // Shielding on the spot the ball goes to the far side of the body.
            if (order.Jockey && wish < .35f && Nearest(p, Near) is Player foe) (guard, moving, heading) = (true, false, Unit(p.P - foe.P));

            // Under pressure the ball is kept nearer the boot, at a sprint it runs a little further out. Never further than his next step gets to.
            float near = Max(0, 1 - (Space(p.Team, p.P) - 1) / 4), top = moving ? p.WithBall(order.Sprint, order.Press, order.Jockey) * wish : 0;
            float lead = (order.Jockey || speed < Slow ? .46f : .5f + (order.Press ? .008f : .022f) * (speed - Slow)) * (1 - .22f * near) * (1 - Closer * p.Feet);

            // The next step in which he could play it, and where he and the ball are by then if he lets it be.
            int next = foot >= 0 && speed >= Slow ? 1 - foot : p.NextFoot;
            float soon = speed < Slow && !moving ? .25f : Math.Clamp(p.UntilFree(next, Max(speed, .6f * top)), .16f, .36f);
            V body = p.Carried(heading, top, soon, out V pace), left = Ball.After((int)(soon / Dt)).P - body;
            float ahead = V.Dot(left, heading), aside = Abs(Cross2(heading, left));
            bool rests = !moving && !guard && Len(pace) < .5f;
            bool good = guard ? ahead > .2f && aside < .3f && ahead < .7f
                : rests ? Len(left) < .62f && Len(Ball.Velocity) < .6f
                : ahead > .55f * lead && ahead < Leg + .08f && aside < .3f;
            if (good) return;

            // On a run that goes straight on he takes it in his stride, with the leg well through. A turn takes the first foot that is free.
            float along = V.Dot(p.Velocity, heading);
            bool turning = moving && along < .8f * speed && speed > Slow, urgent = turning || !moving || aside > .45f || ahead < .1f || dist > Leg;
            if (foot < 0) { p.Wants = p.NextFoot; return; }
            if (!urgent && speed > Slow && p.FootPhase(foot) < .7f) return;

            // It is weighted for where his legs will have carried him by the time he plays it again: the next step in a turn or a crowd, the one after that on an open run.
            bool close = turning || !moving || near > .4f || speed < 3.4f;
            float time = close ? soon : Math.Clamp(soon + StepLength(speed) / Max(speed, 1), .3f, .56f);
            // A man of poor feet needs a longer way round: the ball goes out wider of his turn.
            if (turning) lead += .25f * Loose(p) * speed / 5;
            V goal = (time == soon ? body : p.Carried(heading, top, time, out _)) + heading * (rests ? .42f : lead);
            // Turning right round he drags it past himself and not through his legs.
            if (turning && along < -.4f * speed) goal += Left(heading) * ((foot == 0 ? -1 : 1) * .16f);
            float pressure = Max(0, 1 - Space(p.Team, p.P) / 3.5f), sloppy = Loose(p) * (.6f + pressure) * (order.Sprint && !order.Press ? 1.4f : .8f) * (Rand() - .5f) * .25f;
            V move = goal - Ball.P, way = Unit(move);
            Ball.Play(Rotate(way, sloppy) * Min(Ball.Push(Len(move), time, way), 11));
            Touched(p, foot, close ? 0 : 1);
        }

        // Below this pace he shuffles round the ball and uses whichever foot is nearer, in m/s.
        const float Slow = 1.2f;
    }
}
