using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    // Where the kick that somebody is holding would go if he let go of it now. The match itself plays it out on a copy, so what the picture shows and what the ball does
    // come from the same lines. The usual miss is left out and told instead.
    public sealed partial class Match
    {
        // What the copy found: the man it is for or -1, whether it is a shot, where the ball comes down, reaches its man or crosses the goal line, and there how far it may
        // stray to the side and up in metres.
        public readonly record struct Kicked(int For, bool Shot, bool Air, Ball End, V Stray);

        // Chance held in the middle: nobody misses, nobody is lucky.
        bool steady;
        // Only used by the preview copy. A block can replace both Last and
        // Receiver before the step that includes the strike has ended.
        int watching;
        (Ball Ball, int Target, bool Shot)? departure;
        V straying;

        // ahead: a copy of this match to play on, changed by this. stick: where he points at present. way: the ball at every tick from the strike on, to be filled. count: how many
        // of them were.
        public Kicked? Foretell(Match ahead, int team, V stick, Span<Ball> way, out int count)
        {
            count = 0;
            int id = Selected[team];
            if (State != Phase.Play || !Players[id].Kicking(Tick) || !Players[id].KickHuman) return null;
            ahead.Restore(this);
            ahead.steady = true;
            ahead.watching = id;
            ahead.departure = null;
            // The backswing takes a third of a second, and a ball that has to be put right first or is still on its way to him a little more.
            const int longest = 80;
            Command mine = new() { Move = stick }, other = new();
            for (int i = 0; ahead.departure == null; i++)
            {
                if (i == longest || ahead.State != Phase.Play || !ahead.Players[id].Kicking(ahead.Tick)) return null;
                ahead.Step(team == 0 ? mine : other, team == 0 ? other : mine);
            }
            var (ball, target, shot) = ahead.departure.Value;
            int dir = Direction(team);
            bool air = ball.H > R + .02f || ball.Lift > .5f;
            for (float last = float.MaxValue; count < way.Length && Len(ball.Velocity) > 2.5f; ball.Step())
            {
                way[count++] = ball;
                // A shot up to just before the goal line, where it could strike a post and come back.
                if (shot ? ball.P.X * dir > End - .4f : Abs(ball.P.X) > End || Abs(ball.P.Y) > Side) break;
                if (shot) continue;
                if (air) { if (count > 10 && ball.H <= R + .02f) break; }
                else if (target >= 0)
                {
                    // Along the ground it ends where it is nearest to the man it is for.
                    float off = Dist(ball.P, Soon(ahead, target, count));
                    if (off > last) break;
                    last = off;
                }
            }
            return new Kicked(target, shot, air, shot ? ball.Carried(dir * End) : ball, shot ? ahead.straying : default);

            static V Soon(Match m, int who, int ticks) => m.Players[who].P + m.Players[who].Velocity * Min(ticks * Dt, 1);
        }
    }
}
