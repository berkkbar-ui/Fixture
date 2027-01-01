using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    // What somebody at the controls means, where his thumb alone does not say it. Everything here only chooses where a man runs, with the same legs as everybody. Whether he gets there
    // first, and what becomes of the ball when he does, is left to the match. Whoever has switched the help off is taken at his word.
    public sealed partial class Match
    {
        // Ticks for which he has to hold sprint and point clear of a pass before his man lets it go: a seventh of a second, more than a slip of the thumb.
        const int Lets = 18;

        // The man a pass is for. Whoever has played it wants two things: that he gets it, and what he does then. While the ball is still on its way the stick already says the second, so
        // it does not take him off the ball. Of all the places where he can meet it he goes to the one that suits the stick best, and his first touch goes on from there.
        Command Meet(Player p, Command order)
        {
            var side = sides[p.Team];
            if (order.Movement == Assist.Manual) return order;
            V stick = Len(order.Move) < .3f ? default : order.Move;
            // Once he has let it go it stays gone, until he slows down or turns to it: another place further along its way does not call him back.
            if (side.Lets > Lets)
            {
                if (order.Sprint && Len(stick) > .8f && V.Dot(stick, Unit(Ball.P - p.P)) < .5f) return order;
                side.Lets = 0;
            }
            if (!Meeting(p, stick, side.Handed != default ? .35f : 1, order.Sprint, out V spot, out float when)) return order;
            V to = spot - p.P;
            // He leaves it who sprints away from where he could have it, or, standing beside its line already, further away from that. Running on with the ball is no way to leave it.
            V line = Unit(Ball.Velocity);
            float off = Cross2(line, p.P - Ball.P);
            bool clear = order.Sprint && side.Handed == default && Len(stick) > .8f && when > .3f
                && (Abs(off) > 1 && V.Dot(stick, Left(line) * Sign(off)) > .6f || V.Dot(stick, Unit(to)) < -.1f && V.Dot(stick, line) < .35f);
            side.Lets = clear ? side.Lets + 1 : 0;
            if (side.Lets > Lets) return order;
            // Spend spare travel time on the requested side step. As the margin shrinks,
            // brake and come back onto the line. A held passing direction is not a new run.
            float spare = when - p.RunTime(V.Dot(p.Velocity, Unit(to)), Max(0, Len(to) - .3f));
            if (stick != default && side.Handed == default && spare > .35f)
                to += (stick - line * V.Dot(stick, line)) * Min(1.25f, 2.5f * (spare - .35f));
            float far = Len(to), pace = spare > .35f ? Max(Jog, far / Max(.1f, when - .1f)) : p.Pace;
            // With time in hand he comes to a stop on his spot and waits there. In a hurry he runs through it.
            order.Move = far < (spare > .2f ? .15f : .06f) ? default : to / far * Min(1, Min(pace, (spare > .2f ? Settles : 11) * far) / p.Top);
            (order.Sprint, order.Jockey) = (true, false);
            return order;
        }

        // How fast he closes the last bit to a spot on which he is to stand, per second: slower than his legs change his pace, or he would sway about it.
        const float Settles = 4;

        // Where he can meet the ball, and in how many seconds. It is worth a little to be there soon and to have a short way, much to be there before an opponent, and most to go where
        // the stick points. weight: how much that counts.
        bool Meeting(Player p, V stick, float weight, bool sprint, out V spot, out float when)
        {
            const int stride = 5, most = 330;
            (spot, when) = (p.P, 0);
            float best = float.MinValue;
            // He looks up every fourth tick, and at once when the ball goes another way or the stick does. In between he keeps to the place that he has chosen.
            int left = p.MeetsAt - Tick;
            if (Tick % 4 != 0 && left > 4 && V.DistanceSquared(stick, p.MeetsStick) < .01f)
            {
                var there = Ball.After(left);
                if (V.DistanceSquared(there.P, p.MeetsSpot) < .0004f) { (spot, when) = (there.P, left * Dt); return true; }
            }
            var way = Course.Of(Ball, most);
            // The nearest opponents are the only ones who can matter.
            Span<int> near = stackalloc int[3];
            Nearest(p.Team, Ball.P + Ball.Velocity * .4f, near);
            for (int k = stride; k <= most; k += stride)
            {
                ref readonly var b = ref way[k];
                if (Abs(b.P.X) > End || Abs(b.P.Y) > Side) break;
                if (b.H > 1.25f) continue;
                float t = k * Dt;
                if (Dist(p.P, b.P) > p.AtMost(Len(p.Velocity), t) + .5f) continue;
                V run = b.P - p.P;
                float value = -.75f * t - .1f * Len(run) + weight * (sprint ? .34f : .24f) * V.Dot(run, stick)
                    // One that hops about his knees or has all but stopped is a worse one to take.
                    - .25f * Math.Clamp((b.H - .3f) / .5f, 0, 1) - .3f * Max(0, 3 - Len(b.Velocity))
                    // He stays with the place that he has set out for, unless another one is clearly better. Whoever thinks again at every step is late everywhere.
                    + (Math.Abs(Tick + k - p.MeetsAt) < stride ? .3f : 0);
                // Who is there first takes long to work out and can only make it worse.
                if (value <= best || Arrive(p, b.P, .45f, 0) > t) continue;
                float first = 9;
                foreach (int o in near) if (o >= 0) first = Min(first, Arrive(Players[o], b.P, .8f, .1f));
                value -= 2.5f * Max(0, .35f - (first - t));
                if (value <= best) continue;
                (best, spot, when) = (value, b.P, t);
            }
            (p.MeetsAt, p.MeetsSpot, p.MeetsStick) = (best > float.MinValue ? Tick + (int)(when / Dt + .5f) : -1000, spot, stick);
            return best > float.MinValue;
        }

        // The opponents nearest to a point, -1 where there are no more.
        void Nearest(int team, V at, Span<int> found)
        {
            Span<float> far = stackalloc float[found.Length];
            far.Fill(float.MaxValue);
            found.Fill(-1);
            for (int i = (1 - team) * 11; i < (2 - team) * 11; i++)
            {
                if (Players[i].SentOff) continue;
                float d = V.DistanceSquared(Players[i].P, at);
                for (int k = 0; k < far.Length; k++)
                {
                    if (d >= far[k]) continue;
                    for (int j = far.Length - 1; j > k; j--) (far[j], found[j]) = (far[j - 1], found[j - 1]);
                    (far[k], found[k]) = (d, i);
                    break;
                }
            }
        }

        // A ball that is nobody's, or an opponent's pass, and somebody who runs roughly at it means to get it: his run is bent to where he does. The further off his thumb points, the less.
        Command Hunt(Player p, Command order)
        {
            if (order.Movement == Assist.Manual || order.Jockey || Len(order.Move) < .5f || Dist(p.P, Ball.P) > 16 || p.Cooldown > 12) return order;
            if (!Meeting(p, order.Move, .5f, order.Sprint, out V spot, out _)) return order;
            V to = spot - p.P, stick = Unit(order.Move);
            float far = Len(to);
            if (far < .15f) return order;
            float sure = Math.Clamp((V.Dot(to / far, stick) - .64f) / .24f, 0, 1);
            order.Move = Limit(Unit(Lerp(stick, to / far, .85f * sure)) * Len(order.Move), 1);
            return order;
        }

        // Ticks over which a man whom somebody has just taken over goes from what he was doing to what the stick says. It pointed for the last one, and pushed in the same moment it would
        // send this one the wrong way.
        const int Takes = 26;

        Command TakeOver(Player p, Command order)
        {
            int since = Tick - sides[p.Team].TakenAt;
            if (since >= Takes || p.Id == Carrier || p.Id == Receiver || order.Action != Act.None) return order;
            var own = Bot(p);
            float mine = since / (float)Takes;
            // As soon as he points another way than when the change came, he means this man.
            V was = sides[p.Team].TakenStick;
            if (V.Dot(Unit(order.Move), Unit(was)) < .85f && order.Move != default) return order;
            order.Move = Limit(Lerp(own.Move * (own.Sprint ? 1 : Jog / p.Top), order.Move * (order.Sprint ? 1 : Jog / p.Top), mine * mine), 1);
            order.Sprint = true;
            return order;
        }

        // Somebody else is under control from now on.
        void Select(int team, int id)
        {
            if (Selected[team] == id) return;
            Selected[team] = id;
            (sides[team].TakenAt, sides[team].TakenStick) = (Tick, sides[team].Aim);
        }

        // The player a switch press takes over: whoever can be in the way of the man on the ball first, on the side of his own goal, or first at a ball that is nobody's.
        // Never the one he has already, and never the keeper.
        public int NextSwitch(int team)
        {
            int own = -Direction(team), best = -1;
            float first = float.MaxValue;
            var carrier = Carrier >= 0 && Carrier / 11 != team ? Players[Carrier] : null;
            V at = carrier != null ? carrier.P + carrier.Velocity * .5f + new V(own * 2.2f, 0) : Ball.After(60).P;
            for (int i = team * 11 + 1; i < team * 11 + 11; i++)
            {
                var q = Players[i];
                if (q.SentOff || i == Selected[team] || q.Grounded(Tick) || q.Kicking(Tick)) continue;
                float there = Arrive(q, at, .5f, 0) + (carrier != null && (q.P.X - carrier.P.X) * own < -.5f ? .7f : 0);
                if (there < first) (first, best) = (there, i);
            }
            return best >= 0 ? best : Selected[team];
        }

        // When the ball has gone to the others, or is nobody's, and his man is out of it while another one is at hand, control goes over by itself. Whoever has just chosen for himself keeps his choice.
        void Follow(int team)
        {
            var side = sides[team];
            if (!side.Manned || Receiver >= 0 && Receiver == Selected[team] || Tick < side.ManualUntil || Tick - side.TakenAt < 60 || Dead) return;
            var mine = Players[Selected[team]];
            int next = side.Chaser;
            // Nobody is handed a man who has begun a kick of his own accord: he could not do anything about it.
            if (next < 0 || next == mine.Id || next / 11 != team || Players[next].Keeper || Players[next].Kicking(Tick)) return;
            float now = Arrive(mine, Ball.P, 1, 0), then = Arrive(Players[next], Ball.P, 1, 0);
            if (!mine.SentOff && !mine.Grounded(Tick) && (now <= then + .9f || now <= 1.3f)) return;
            Select(team, next);
            side.FollowedAt = Tick;
        }

        // For so many ticks after control has gone over by itself a press of the switch button still means the man he had before: his thumb was already on its way. It has what it
        // asked for, and must not send him on to the next man.
        const int Crosses = 30;
        bool Crossed(int team) => Tick - sides[team].FollowedAt < Crosses;
    }
}
