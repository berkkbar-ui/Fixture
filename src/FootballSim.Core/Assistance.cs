using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    // The help with passes that a person gets who plays Assisted. He points roughly at somebody, and the ball goes where that man reaches it before the
    // others, at the pace that suits. It cannot make room where there is none: a man who is marked, or behind an opponent, is as hard to find as ever.
    public sealed partial class Match
    {
        // Whether somebody at the buttons can mean this man: he stands within 50 degrees of where the stick points and not many times as far away as the button was
        // held for. Whoever is meant is lit up and gets the ball. If nobody is, it goes where the stick points and as far as the button says.
        bool Meant(Player q, V aim, float power, bool air) =>
            aim == default || V.Dot(Unit(q.P - Ball.P), Unit(aim)) >= .64f && Dist(q.P, Ball.P) < 10 + 2 * ((air ? 14 : 6) + 30 * power);

        // Where a man on the move and a pass played to him now meet: at his feet or a step or two to either side of them, wherever an opponent has the longest way.
        V Meeting(Player p, Player q, bool air)
        {
            // Never further ahead than he is sure to keep on running: a man at a sprint who thinks better of it leaves the ball to whoever comes the other way.
            V at = q.P;
            for (int i = 0; i < 2; i++) at = q.P + q.Velocity * Min(.8f, Dist(Ball.P, at) / (air ? 19 : 14.5f));
            at = Lerp(q.P + q.Velocity * .4f, at, .65f);
            if (air) return at;
            V across = Unit(at - Ball.P), best = at;
            float most = 0;
            for (int side = -2; side <= 2; side++)
            {
                V spot = at + new V(-across.Y, across.X) * (1.1f * side);
                float safe = PassSafety(p, spot, Launch(Dist(Ball.P, spot), 7), false, q.Id) - .025f * Abs(side);
                if (safe > most) (most, best) = (safe, spot);
            }
            return best;
        }

        // How many seconds the first opponent comes after the ball or after the receiver, whoever of the two is later. Nobody needs more than a second.
        float Ahead(Player q, V spot, float flight)
        {
            float mine = Max(flight, Arrive(q, spot, .6f, .1f)), first = mine + 1;
            for (int i = (1 - q.Team) * 11; i < (2 - q.Team) * 11; i++)
            {
                var o = Players[i];
                if (!o.SentOff) first = Min(first, Arrive(o, spot, o.Keeper ? 1.4f : .9f, .15f));
            }
            return first - mine;
        }

        // A high lob can give a defender time to recover. Flatten a longer chip
        // only as far as the receiver can run and has space for the harder touch.
        float ChipPace(Player q, V at, float d)
        {
            float normal = Loft(d);
            float room = Math.Clamp((Space(q.Team, q.P) - 1) / 4, 0, 1);
            float need = Math.Clamp(.5f - Ahead(q, at, d / (normal * Hang)), 0, 1);
            float firm = normal + (Whip(d) - normal) * .5f * need * room * Math.Clamp((d - 13) / 8, 0, 1);
            return Max(normal, Min(firm, d / ((Arrive(q, at, .6f, .1f) + .2f) * Hang)));
        }

        // Where a lofted ball comes down for him: around the place that his run takes him to, on the side away from the others. ahead: further on, over the
        // heads of the defence, for a through ball that is chipped.
        V Drop(Player p, Player q, bool ahead)
        {
            float hangs = Dist(Ball.P, q.P) / (Loft(Dist(Ball.P, q.P)) * Hang);
            V natural = q.P + q.Velocity * Min(1.3f, .7f * hangs), best = natural;
            if (ahead) natural = best = q.P + Unit(q.Velocity + new V(Direction(p.Team) * 3.5f, 0)) * (5 + 5 * p.KickPower);
            float most = float.MinValue;
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < (ring == 0 ? 1 : 8); i++)
                {
                    float turn = i * PI / 4;
                    V spot = natural + new V(Cos(turn), Sin(turn)) * (2.5f * ring * Direction(p.Team));
                    if (Abs(spot.X) > End - 4 || Abs(spot.Y) > Side - 3) continue;
                    float d = Dist(Ball.P, spot);
                    float launch = ahead ? ChipPace(q, spot, d) : Loft(d), flight = d / (launch * Hang), late = Max(0, Arrive(q, spot, .6f, .1f) - flight);
                    // Short chips can be headed clear halfway along their arc. Prefer
                    // a route around the defender when the extra height is unavailable.
                    float safe = PassSafety(p, spot, launch, true, q.Id);
                    if (flight < 1.45f) safe = Min(safe, PassSafety(p, spot, Launch(d, 7), false, q.Id));
                    float value = 2 * safe + .5f * Ahead(q, spot, flight) - 1.2f * late - .035f * ring;
                    if (value > most) (most, best) = (value, spot);
                }
            return best;
        }
        // The share of its first pace that a ball in the air keeps on average.
        const float Hang = .9f;

        // Where he can take a ball in the air: at the height of his chest or lower, not where it is still above his head.
        V Under(Player p)
        {
            var b = Ball;
            float speed = Len(p.Velocity);
            for (int k = 5; k <= 420; k += 5)
            {
                for (int i = 0; i < 5; i++) b.Step();
                if (b.H < 1.2f && Dist(p.P, b.P) <= p.Reach(speed, k * Dt) + .3f) break;
            }
            return b.P;
        }

        // Where a through ball goes for him, and how fast: into the grass ahead of him, so that he runs onto it before anybody else and can take it in his stride.
        V Lead(Player p, Player q, out float pace)
        {
            int dir = Direction(p.Team);
            V run = Unit(q.Velocity + new V(dir * 3.5f, 0)), best = q.P + run * 5;
            float top = float.MinValue;
            pace = Launch(Dist(Ball.P, best), 5);
            // How far ahead of him, in metres, by feel: a tap goes just in front of him, and only a long hold or a long ball far into space.
            float most = 5 + .3f * Dist(Ball.P, q.P) + 9 * p.KickPower;
            for (int far = 0; far < 6; far++)
                for (int side = -2; side <= 2; side++)
                {
                    V spot = q.P + Rotate(run, side * .4f) * Min(2 + 2.5f * far, most);
                    if (spot.X * dir > End - 4 || Abs(spot.Y) > Side - 1.5f) continue;
                    float d = Dist(Ball.P, spot);
                    for (int fast = 0; fast < 3; fast++)
                    {
                        float launch = Launch(d, 3 + 1.75f * fast);
                        if (!Meets(q, Unit(spot - Ball.P), launch, out V where, out float when, out float speed)) continue;
                        float value = 3 * PassSafety(p, where, launch, false, q.Id) + 1.3f * Ahead(q, where, when) - .2f * Max(0, speed - Easy) + 1.2f * Threat(where, p.Team)
                            + .012f * far * (1 + 2 * p.KickPower);
                        if (value > top) (top, best, pace) = (value, spot, launch);
                    }
                }
            return best;
        }

        // A rolling ball faster than this, in metres a second, begins to be hard to take: see Control.
        const float Easy = 8;

        // Where, when and how fast a ball rolls that he can get to first, if he can before it is out.
        bool Meets(Player q, V way, float launch, out V where, out float when, out float speed)
        {
            for (float s = 3; s < 60; s++)
            {
                where = Ball.P + way * s;
                when = RollTime(launch, s);
                if (float.IsInfinity(when) || Abs(where.X) > End - 1 || Abs(where.Y) > Side - 1) break;
                if (Arrive(q, where, .6f, .1f) > when) continue;
                speed = Arriving(launch, s);
                return true;
            }
            (where, when, speed) = (default, 0, 0);
            return false;
        }
    }
}
