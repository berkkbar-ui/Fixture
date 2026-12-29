using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    // The ball behind the lines. It rolls and flies on until something stops it, and whoever takes a throw-in goes to get it, or one of the spare balls that lie ready on small cones along the pitch.
    public sealed partial class Match
    {
        // Where the boards stand, in metres from the middle, how high they are, and how far those behind the goals reach to either side. On the near side the benches take their place.
        // As built in tools/blender/venue.py.
        const float BoardsAside = 37.6f, BoardsBehind = 56.9f, BoardsHigh = .98f, BoardsReach = 30;
        // The spare balls: so many on each side, so far apart and so far from the middle. How high a ball lies on its cone.
        public const int Spares = 16;
        const float Apart = 13, Beside = 36;
        public const float Cone = .11f;
        // The netting of a goal: how far it reaches back, and what it leaves of the speed of a ball.
        const float Deep = 1.9f, Netting = .15f;
        // Ticks for which the picture stays with a ball that has gone out. A new one is put down after that, while the picture shows somebody's face, or taken from its cone.
        const int Away = 66;
        // Ticks after which one of the children behind the boards has taken it away.
        const int Cleared = 1800;
        // How far from the throw-in its taker still goes after the ball, and what a pair of arms can reach, in metres.
        const float Fetch = 6, Grasp = .62f;
        // Metres a second at which he lifts it from the ground.
        const float Lifting = 2.3f;

        // The ball that went out, and since when. wanted: the taker is after it, so that it is still the one that is played with.
        Ball stray;
        int strayed = -10000;
        bool wanted, lost;
        // The spare ball in use, or -1.
        int spare = -1;

        bool Gone => Tick - strayed < Away;
        // The ball as it is to be seen, and the one that nobody wants any more.
        public Ball Seen => wanted || Gone ? stray : Ball;
        public Ball? Left => spare >= 0 && !lost && !Gone && Tick - strayed < Cleared ? stray : null;
        // Whose place on its cone is empty.
        public int Spare => Gone ? -1 : spare;
        public static V SpareSpot(int i) => new V((i % (Spares / 2) - (Spares / 2 - 1) * .5f) * Apart, i < Spares / 2 ? Beside : -Beside);

        void Stray(Phase state, Ball from)
        {
            (stray, strayed, wanted, lost, spare) = (from, Tick, false, false, -1);
            if (state != Phase.Throw) return;
            // Does it stay near enough for the taker to go after it, and where he can get to?
            var end = stray;
            bool gone = false;
            for (int i = 0; i < 480 && !gone && (Len(end.Velocity) > .2f || end.H > R + .02f); i++) RollOn(ref end, ref gone);
            wanted = !gone && Dist(end.P, spot) < Fetch && Abs(end.P.X) < End + Player.Outside + .3f && Abs(end.P.Y) < Side + Player.Outside + .3f;
            if (!wanted) TakeSpare();
        }

        // The nearest of the balls beside the pitch instead of the one that went out.
        void TakeSpare()
        {
            wanted = false;
            float near = float.MaxValue;
            for (int i = 0; i < Spares; i++)
            {
                float d = Dist(SpareSpot(i), spot);
                if (d < near) (near, spare) = (d, i);
            }
            Ball = new Ball { P = SpareSpot(spare), H = R + Cone };
        }

        void RollOn() { if (!lost && Tick - strayed < Cleared) RollOn(ref stray, ref lost); }

        // One tick of a ball that is out of play.
        static void RollOn(ref Ball ball, ref bool lost)
        {
            if (lost) return;
            V before = ball.P;
            ball.Step();
            float x = Abs(ball.P.X), y = Abs(ball.P.Y);
            // The outside of a net gives way and lets it drop.
            if (y < Post + R && x > End && x < End + Deep && ball.H < Bar + R)
            {
                bool roof = ball.H - ball.Lift * Dt >= Bar + R;
                if (roof) (ball.H, ball.Lift, ball.Velocity) = (Bar + R, Max(0, -ball.Lift * Netting), ball.Velocity * .98f + new V(Sign(ball.P.X) * .06f, 0));
                else (ball.P, ball.Velocity) = (before, ball.Velocity * -Netting);
            }
            bool boards = ball.P.Y > BoardsAside && x < 51.6f || x > BoardsBehind && y < BoardsReach || ball.P.Y < -BoardsAside;
            if (!boards) { lost = x > BoardsBehind + 1 || y > BoardsAside + 1; return; }
            // Over them it is in the stand.
            if (ball.H > BoardsHigh && ball.P.Y > -BoardsAside) { lost = ball.H > 3 || x > BoardsBehind + .6f || y > BoardsAside + .6f; return; }
            if (ball.P.Y < -BoardsAside && ball.H > 2) { lost = true; return; }
            V n = x > BoardsBehind ? new V(-Sign(ball.P.X), 0) : new V(0, -Sign(ball.P.Y));
            ball.P = before;
            ball.Meet(n, 0, default, .45f, .4f);
        }

        // The taker of a throw-in goes to the ball and picks it up. Returns whether he has it.
        bool PickUp(Player p)
        {
            if (p.Holding) return true;
            var ball = wanted ? stray : Ball;
            V to = ball.P + ball.Velocity * Min(.8f, Dist(ball.P, p.P) / 7), gap = to - p.P;
            float far = Len(gap);
            if (Dist(ball.P, p.P) < Grasp && ball.H < 1.5f && !(Gone && !wanted))
            {
                Ball = ball;
                if (wanted) (wanted, strayed) = (false, -10000);
                p.Holding = true;
                p.HoldTick = Tick;
                return true;
            }
            // He gets down to it as he arrives.
            p.Move(new Command { Move = far < .1f ? default : Unit(gap) * Math.Clamp(far * .55f, .22f, 1), Sprint = far > 3.5f }, ball.P);
            return false;
        }

        // How far he is down on the ball that he picks up, from 0 to 1: a hand's breadth from it with straight legs would be thin air.
        public float Stoop(Player p)
        {
            if (restartKind != Phase.Throw || p.Id != Last || State != Phase.Throw || p.Keeper) return 0;
            var ball = Seen;
            float low = Math.Clamp((1.05f - ball.H) / .8f, 0, 1);
            return low * (p.Holding ? 1 : Math.Clamp((1.5f - Dist(ball.P, p.P)) / .85f, 0, 1));
        }
    }
}
