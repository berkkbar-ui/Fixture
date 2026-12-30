using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    // How a footballer moves. The stick says how he wants to be moving, and from the next tick on all the grip that he has goes into the difference between that and how he is
    // moving now, whichever way it points. Everything that is seen of it follows from there and never holds it up: his body turns with his way, his steps shorten and hurry
    // to put a foot where he pushes from, and he leans as far as he pushes.
    public sealed partial class Player
    {
        // What pushes him over the grass at this moment, in m/s².
        public V Force;
        // How fast that builds up, in m/s² a tick: for an ordinary man all of it within a fortieth of a second, which nobody feels in his thumb and everybody sees as weight. It lets go sooner.
        // Builds and FirstStep say how soon he answers. How long it takes him to finish what he has begun is up to Drive and Grip.
        const float Usual = 7, Eases = 14;
        // A heavy man needs up to a tenth of a second to get all of his weight behind a new direction, a light one hardly any. The first push goes the right way for all of them.
        float Builds => Build > 0 ? Usual / (1 + 4 * Build) : Usual * (1 - .4f * Build);
        // What the first step out of a stand has beyond the ones that follow, and the pace at which that is used up, in m/s. A keeper on his line has none of it: he stands
        // with his weight on both feet, ready for either side, and steps across instead of setting off.
        const float FirstStep = .35f, Under = 2.2f;
        bool SetsOff => !Keeper || Rushing;
        // What is left of his push to the side or backwards, as a share: a keeper keeps his hips to the ball and his feet apart, and steps.
        float Sideways => Keeper ? .5f : .66f;
        // How keenly he closes the last bit to the pace that he wants, per second.
        const float Keen = 14;
        // How much harder a foot that he plants on purpose holds than one he runs on. The most agile man there can be gets to twice his weight with it, and nobody to more.
        const float Hard = 1.42f;
        // Slower than this he turns on the spot and needs no foot planted for it, in m/s.
        const float Strolls = 2.4f;

        // Ticks left of a planted foot in a sharp turn, or below 0 until he can plant the next. CutWay is the turn in radians, left positive.
        public int Cut;
        public float CutWay;
        // The foot he pushes off with, chosen by his stride: see Footing.
        public int PlantFoot { get; private set; }
        public const int Plant = 26, Landing = 5;
        const int Between = -1;

        public void Move(Command input, V ball, bool carrying = false)
        {
            // With both triggers he keeps facing the ball, or the man in front of him, at a run.
            float top = input.Jockey ? input.Sprint ? 5.4f : 3.8f : input.Sprint ? Top : Jog;
            // Between a jog and a sprint he can run with the ball close to his boot.
            if (carrying) top = WithBall(input.Sprint, input.Press, input.Jockey);
            V desired = Limit(input.Move, 1) * top;
            // Getting up after a slide or dive: slow, heavy first steps.
            if (Down > 0) { Down--; desired *= .45f; }
            PlantAndCut(desired);
            V ask = Ask(Velocity, desired, Cut);
            Force += Limit(ask - Force, ask.LengthSquared() < Force.LengthSquared() ? Eases : Builds);
            Shove(Force * Dt);
            FaceUp(desired, ball, input.Jockey, carrying);
            float speed = Len(Velocity);
            Balance += Dt * 4 * (1 - .2f * Math.Clamp(Len(Force) / Studs - .5f, 0, 1) * speed / 8 - Balance);
            Advance(Dt);
            float spent = .022f * (1 - .2f * Is(Stat.Stamina)) * (Has(Talent.Engine) ? .75f : 1);
            // Standing about costs nothing.
            Fresh = Max(.4f, Fresh - Wear * speed * Dt * (speed > 6 ? 2 : speed < .3f ? 0 : 1));
            Stamina = Math.Clamp(Stamina + Dt * (speed > 6 ? -spent : speed < 3 ? .014f : .002f), 0, Fresh);
            if (!carrying) Shield = 0;
            Travel();
            Cooldown--;
            Brace = Max(0, Brace - 3 * Dt);
        }

        // How fast he runs with the ball: at a sprint, at a run with the ball close (brisk), shielding it, or at a jog.
        public float WithBall(bool sprint, bool brisk, bool jockey) =>
            jockey ? .8f * (sprint ? 5.4f : 3.8f) : brisk ? Jog + .5f * (.92f * Top - Jog) : sprint ? .92f * Top : .92f * Jog;

        // Changes his pace, and leans into it.
        public void Shove(V change)
        {
            Velocity += change;
            Lean += (change * (.016f / Dt) - Lean) * Dt * 14;
        }

        // What he asks of his legs, as far as they can give it. cut: the ticks left of a planted foot.
        V Ask(V velocity, V desired, int cut)
        {
            float speed = Len(velocity), firm = Balance * (.92f + .08f * Stamina);
            // The first push goes where he wants to go, so that he answers at once. After that he takes off pace, or he would be carried wide.
            V gap = Bending(velocity, desired, speed, cut > Plant - Quick ? Math.Clamp((Plant - cut) / (float)Quick, 0, 1) : 1) - velocity;
            float far = Len(gap);
            if (far < .0001f) return default;
            V way = gap / far, ask = way * Min(far * Keen, Grip * firm * (cut > 0 ? Hard : 1));
            // Speeding up is the work of his legs and fades as he gets faster. It is less for somebody who does not face that way yet.
            float push = Drive * firm * (Sideways + (1 - Sideways) * Max(0, V.Dot(Face, way))) * (1 + (SetsOff ? FirstStep - .15f * Build : 0) * Max(0, 1 - speed / Under)), ceiling = Ceiling;
            if (speed < .5f) return Limit(ask, push);
            V ahead = velocity / speed;
            float along = V.Dot(ask, ahead);
            return along > 0 ? ask + ahead * (Min(along, push * Max(0, 1 - speed * speed / (ceiling * ceiling))) - along) : ask;
        }

        // Through a sharp turn at speed he goes slower than out of it.
        static V Bending(V velocity, V desired, float speed, float share)
        {
            if (speed < 3) return desired;
            float off = Abs(Turn(velocity, desired));
            return desired * (1 - .58f * share * Math.Clamp((off - .5f) / .9f, 0, 1) * Math.Clamp((speed - 3) / 3, 0, 1));
        }

        void PlantAndCut(V desired)
        {
            if (Cut > 0) { if (--Cut == 0) Cut = Between; return; }
            if (Cut < 0) { Cut++; return; }
            float speed = Len(Velocity), wish = Len(desired);
            // A big turn takes more than one step, and each of them is planted.
            if (speed < Strolls || wish < 1.4f || V.Dot(Velocity, desired) > .92f * speed * wish) return;
            Cut = Plant;
            CutWay = Turn(Velocity, desired);
            PlantFoot = Footing();
        }

        // The foot that pushes him round: the one away from the turn, if it stands or can be down in time, and otherwise the one he is on.
        int Footing()
        {
            int outside = CutWay > 0 ? 1 : 0;
            float phase = FootPhase(outside);
            return phase < .22f || phase > .55f ? outside : 1 - outside;
        }

        // His body goes where he goes. In a turn his hips lead his way, by no more than hips can while he is running: at a sprint by a third of a right angle, at a jog by a whole one,
        // and he turns round freely once he has lost his pace. Whoever only adjusts his position keeps his body open to the ball.
        void FaceUp(V desired, V ball, bool jockey, bool carrying)
        {
            float speed = Len(Velocity), wish = Len(desired);
            V go = wish > .1f ? desired / wish : speed > 1 ? Velocity / speed : Face, look = Unit(ball - P);
            if (!jockey)
            {
                if (speed > Turns)
                {
                    V way = Velocity / speed;
                    float most = Leads(speed);
                    go = Rotate(way, Math.Clamp(Turn(way, go), -most, most));
                }
                float run = carrying ? 1 : Math.Clamp((Max(wish, speed) - 1.6f) / 1.6f, 0, 1);
                look = go * run + look * (1 - run);
            }
            if (look.LengthSquared() < .01f) return;
            float angle = Turn(Face, look), nimble = 1 + .15f * Is(Stat.Agility), rate = Dt * nimble * Max(8.5f, 16 - speed);
            Face = Unit(Rotate(Face, Math.Clamp(angle * 20 * nimble * Dt, -rate, rate)));
        }

        // Below this pace he can turn on the spot, in m/s.
        const float Turns = 1.2f;
        // Up to 4.5 m/s people shuffle sideways, and above that the legs would cross.
        static float Leads(float speed) => speed < 3 ? PI + (1.4f - PI) * Math.Clamp((speed - Turns) / (3 - Turns), 0, 1)
            : speed < 4.5f ? 1.4f - .45f * (speed - 3) / 1.5f : .95f - .42f * Math.Clamp((speed - 4.5f) / 3.5f, 0, 1);

        // Fatigue trims the sprint gradually: a spent player is slower, never unusable.
        public float Top => Pace * (.88f + .12f * Stamina);

        // The speed at which his legs have no force left to push with.
        float Ceiling => 1.008f * Top;

        // The logarithm of the hyperbolic cosine, which stays small where the cosine itself would not.
        static float LogCosh(float z) => z + Log((1 + Exp(-2 * z)) * .5f);
        // How far along that curve he is at a speed.
        float Along(float speed) => Math.Clamp(speed / Ceiling, 0, .97f) is var u && u > 0 ? .5f * Log((1 + u) / (1 - u)) : 0;

        // How far he runs flat out in a time, from a speed: the exact solution of a push that fades with the square of the speed.
        public float Reach(float speed, float time)
        {
            float top = Ceiling, from = Along(speed);
            return top * top / Drive * (LogCosh(from + Drive * time / top) - LogCosh(from));
        }

        // What Reach never exceeds, without its cost: at full pace from the start.
        public float AtMost(float speed, float time) => Max(speed, Ceiling) * time;

        // How long he needs for a distance from a speed: the same turned round. Running the other way he has to stop first.
        public float RunTime(float speed, float distance)
        {
            float stop = Max(0, -speed) / Studs;
            distance += .5f * Studs * stop * stop;
            float top = Ceiling, from = Along(speed), way = distance * Drive / (top * top) + LogCosh(from);
            return stop + (way + Log(1 + Sqrt(Max(0, 1 - Exp(-2 * way)))) - from) * top / Drive;
        }

        // Where he will be after a time if he runs a way from now on, at most this fast, and how fast he is then: his legs in steps of a sixtieth of a second.
        public V Carried(V heading, float top, float time, out V pace)
        {
            Span<V> end = stackalloc V[1];
            Carried(heading, top, time, end, out pace);
            return end[0];
        }

        // The same for several moments, each so long after the one before.
        public void Carried(V heading, float top, float each, Span<V> places, out V pace)
        {
            const float stride = 2 * Dt;
            V at = P, want = heading * top, force = Force;
            pace = Velocity;
            int planted = Cut > 0 ? Cut : Len(pace) > Strolls && V.Dot(pace, heading) < .86f * Len(pace) ? Plant : 0;
            for (int i = 0; i < places.Length; i++)
            {
                for (float t = 0; t < each; t += stride, planted -= 2)
                {
                    float step = Min(stride, each - t);
                    V ask = Ask(pace, want, planted);
                    force += Limit(ask - force, 2 * (ask.LengthSquared() < force.LengthSquared() ? Eases : Builds));
                    pace += force * step;
                    at += pace * step;
                }
                places[i] = at;
            }
        }

        // Cover the ground of one tick without leaving the pitch surround.
        // How far from the lines anybody goes, in metres.
        public const float Outside = 2.5f;
        public void Travel()
        {
            P += Velocity * Dt;
            P.X = Math.Clamp(P.X, -End - Outside, End + Outside);
            P.Y = Math.Clamp(P.Y, -Side - Outside, Side + Outside);
        }

        // Where he is in his stride, in radians, two steps to a turn, and how far he goes on in it in a tick.
        public float Stride, Turning;

        // Steps a second: longer steps the faster he goes, and short quick ones while he pushes hard to set off, stop or turn.
        float Cadence(float speed) => speed / (StepLength(speed) * (1 - .3f * Math.Clamp(Len(Force) / Studs - .25f, 0, 1)));

        // The foot that he needs at the ball, or -1, and the one that has played it in this swing and has to come down before it can again.
        public int Wants = -1, Spent = -1;

        // His steps go with his way: the phase of the gait advances so that footfalls match the ground covered (two steps per cycle).
        public void Advance(float dt)
        {
            int hurry = Wants;
            Wants = -1;
            float speed = Len(Velocity);
            if (speed < .25f && Len(Force) < 2)
            {
                // Settle into the nearest double-support phase while standing.
                float target = Stride < PI * .5f || Stride > PI * 1.5f ? (Stride > PI ? 2 * PI : 0) : PI;
                Stride += Math.Clamp(target - Stride, -dt * 3, dt * 3);
                Stride = (Stride + 2 * PI) % (2 * PI);
                Turning = 0;
                return;
            }
            float step = dt * PI * Max(1.6f, Cadence(speed));
            // The foot that he turns on is down when he needs it and carries him until he has pushed off: he hurries or stretches his steps a little for that.
            if (Cut > 0)
            {
                float carries = Lifts * Math.Clamp((Plant - Landing - Cut) / (float)(Plant - Landing), 0, 1), lacks = (carries - FootPhase(PlantFoot) + 1.5f) % 1 - .5f;
                step += 2 * PI * Math.Clamp(lacks * .03f, -.003f, .005f);
            }
            // One that he needs at the ball comes through sooner.
            else if (hurry >= 0 && FootPhase(hurry) is > .35f and < Ready) step += Hurries;
            Swing(step);
            if (Spent >= 0 && FootPhase(Spent) < Lifts) Spent = -1;
        }

        // On in his stride. Legs weigh something: they get faster and slower over several ticks, whatever he wants of them.
        void Swing(float wanted)
        {
            Turning += Math.Clamp(wanted - Turning, -Rushes, Rushes);
            Stride = (Stride + Turning + 2 * PI) % (2 * PI);
        }

        // His last steps before a kick: they come longer or shorter, so that the standing foot is down beside the ball and the other one goes through it at the tick of the strike.
        public void StepInto(int foot, int ticks)
        {
            float usual = Dt * .5f * Max(2.4f, Cadence(Len(Velocity))), left = ((Lands - .06f - FootPhase(foot)) % 1 + 1) % 1;
            if (ticks > 0 && left + 1 - usual * ticks < usual * ticks - left) left++;
            Swing(2 * PI * Math.Clamp(left / Math.Max(1, ticks), .55f * usual, 1.6f * usual));
        }

        // How much further on in his stride he can be in a tick when he hurries, in radians, and by how much that changes from one tick to the next at most. A run turns by .09: a third more is a hurried step, and
        // with twice as much his knees would have to turn faster than anybody's do. Quick: for how many ticks of a turn.
        const float Hurries = .03f, Rushes = .005f;
        const int Quick = 14;

        // Gait phase of one foot in [0, 1): 0 is its footfall, 0 to Lifts it carries him, then it swings.
        public float FootPhase(int foot) => ((Stride / (2 * PI) + (foot == 0 ? 0 : .5f)) % 1 + 1) % 1;

        // From where to where in its swing a foot can play a ball in front of him.
        public const float Lifts = .42f, Ready = .56f, Lands = .985f;

        // The foot that is free to play the ball now, or -1 for the moment in which one has just landed and the other is not yet through. Whoever hardly moves
        // can use either and takes the one nearer to the ball.
        public int FreeFoot(V ball)
        {
            if (Len(Velocity) < Turns) return Cross2(Face, ball - P) > 0 ? 0 : 1;
            for (int foot = 0; foot < 2; foot++) if (foot != Spent && FootPhase(foot) is >= Ready and <= Lands) return foot;
            return -1;
        }

        // The one that comes next.
        public int NextFoot => FootPhase(0) is > .35f and < Lands ? 0 : 1;

        // How long until a foot is well through its swing the next time, in seconds.
        public float UntilFree(int foot, float speed)
        {
            float rest = .8f - FootPhase(foot);
            if (rest < .12f) rest += 1;
            return rest * 2 / Max(1.6f, speed / StepLength(speed));
        }
    }
}
