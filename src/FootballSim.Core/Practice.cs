using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    public enum PracticeAction : byte { None, Next, Pressure, Repeat }
    public enum Exercise : byte { Free, Receive, Turn, Pass }

    // The practice pitch: one man with somebody at the controls, two team-mates to pass to and a goalkeeper to beat. No clock or fouls, with an optional defender. Everything else is the match itself, so what
    // is learned here holds there. It is never played over a line, and a match that is no practice never comes here.
    public sealed partial class Match
    {
        public bool Practice { get; private set; }
        // The tick in which the latest ball was laid down, for the camera and the tape: everybody stands somewhere else from then on.
        public int Laid { get; private set; } = -1000;
        // You, who begins with the ball, and the men to your left and right.
        const int Pupil = 9, Leftwards = 7, Rightwards = 10;
        // For how long the ball is out, a goal is enjoyed and the keeper has the ball before the next one lies there, in ticks.
        const int OutFor = 70, GladFor = 260, KeptFor = 110;
        int over;
        public Exercise Lesson { get; private set; }
        public bool PressureOn { get; private set; }
        V start;

        // Before the first tick: everybody else goes in.
        public void Train()
        {
            Practice = true;
            foreach (var p in Players)
                if (p.Id is not (Pupil or Leftwards or Rightwards or 11)) (p.Bookings, p.P) = (2, new V(0, -Side - Player.Outside));
            Lay();
        }

        // Another ball, some way in front of the goal and each time a little elsewhere.
        void Lay(bool repeat = false)
        {
            int dir = Direction(0);
            if (!repeat) start = Lesson == Exercise.Free
                ? new V(dir * (End - 25 - 9 * Rand()), 22 * (Rand() - .5f))
                : new V(dir * (End - 26), 0);
            V at = start;
            var marker = Players[13];
            marker.Bookings = PressureOn ? 0 : 2;
            if (!PressureOn) marker.P = new V(0, -Side - Player.Outside);
            sides[0].Handed = sides[0].Aim = default;
            sides[0].Lets = 0;
            foreach (var p in Players)
            {
                if (p.SentOff) continue;
                ClearActions(p);
                (p.FallTick, p.StumbleTick, p.LungeTick, p.Cooldown, p.Velocity, p.Force) = (-1000, -1000, -1000, 0, default, default);
                (p.Fresh, p.Stamina) = (1, 1);
                (p.MeetsAt, p.Decision, p.LastAction, p.DiveFor) = (-1000, 0, -1000, -1000);
                (p.Drift, p.Felt, p.Shield) = (default, 0, 0);
                p.P = p.Id switch
                {
                    11 => new V(dir * (End - 1.5f), 0),
                    13 => at + new V(4 * dir, 1),
                    // A short outlet and a longer diagonal beyond the defender.
                    Leftwards when Lesson == Exercise.Pass => at + new V(dir, 8 * dir),
                    Rightwards when Lesson == Exercise.Pass => at + new V(14 * dir, -12 * dir),
                    Leftwards when Lesson == Exercise.Turn => at + new V(-11 * dir, 3),
                    Leftwards when Lesson == Exercise.Receive => at + new V(-3 * dir, 12),
                    Leftwards => at + new V(4 * dir, 13 * dir),
                    Rightwards => at + new V(4 * dir, -13 * dir),
                    _ => at - new V(.5f * dir, 0)
                };
                p.P.Y = Math.Clamp(p.P.Y, -Side + 3, Side - 3);
                p.Face = new V(p.Team == 0 ? dir : -dir, 0);
                p.Target = p.P;
            }
            State = restartKind = Phase.Play;
            Ball = new Ball { P = at, H = R };
            (offside, advantageEnd, pause, over, spent, striker) = (0, 0, 0, 0, -1, -1);
            GiveBall(Pupil);
            if (Lesson is Exercise.Receive or Exercise.Turn)
            {
                var server = Players[Leftwards];
                V way = Unit(at - server.P);
                server.Face = way;
                Players[Pupil].Face = -way;
                Ball.P = server.P + way * .5f;
                Ball.Velocity = way * Launch(Dist(Ball.P, at), 5);
                Carrier = -1;
                Last = passer = server.Id;
                server.LastAction = Tick;
                server.Contact = Touch.Instep;
                Receiver = Pupil;
                through = false;
                Teams[0].Attempts++;
            }
            Laid = Tick;
        }

        // After every tick of play. Returns whether a new ball lies there.
        bool Drill(bool again, PracticeAction action)
        {
            if (action != PracticeAction.None)
            {
                if (action == PracticeAction.Next)
                {
                    Lesson = (Exercise)(((int)Lesson + 1) % 4);
                    Teams[0].Completed = Teams[0].Attempts = 0;
                }
                if (action == PracticeAction.Pressure) PressureOn = !PressureOn;
                Lay(action != PracticeAction.Next);
                return true;
            }
            bool goal = State == Phase.Goal, outside = Abs(Ball.P.X) > End + R || Abs(Ball.P.Y) > Side + R, kept = Carrier >= 11;
            if (goal) Celebrate();
            over = goal || outside || kept ? over + 1 : 0;
            if (!again && over < (goal ? GladFor : outside ? OutFor : KeptFor)) return false;
            Lay();
            return true;
        }
    }
}
