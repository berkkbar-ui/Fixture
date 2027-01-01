using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    public enum Act
    {
        None,
        Pass,
        Through,
        Loft,
        Cross,
        Shoot,
        Tackle,
        Switch,
        Slide
    }

    // How a kick button is modified. Shots: finesse, low, power or chip. Passes: driven, and a through ball chipped. Crosses: low or high.
    public enum Style : byte
    {
        Normal,
        Finesse,
        Low,
        Power,
        Chip,
        Driven,
        // A cross that hangs, for a man to climb to.
        High
    }

    // Skill moves on the ball (see Skills.cs).
    public enum Trick : byte
    {
        None,
        Stepover,
        Feint,
        Drag,
        Spin,
        FakeShot,
        // Pushes the ball a long way ahead to run after it.
        Knock
    }

    public enum Touch
    {
        None,
        Control,
        Instep,
        Laces,
        Header,
        Chest,
        Tackle,
        Block,
        Save
    }

    // The physical technique of a timed strike. Every kind has a wind-up, a contact tick and a follow-through.
    public enum Kick
    {
        None,
        Pass,
        Through,
        Loft,
        Cross,
        Shot,
        Volley,
        Header,
        Throw,
        Punt
    }

    public enum Phase
    {
        KickOff,
        Play,
        Throw,
        Corner,
        GoalKick,
        FreeKick,
        Goal,
        // Whistle blown for a foul: the free kick or penalty follows.
        Stopped,
        Interval,
        Shootout,
        Penalty,
        Finished
    }

    public enum Shape
    {
        FourThreeThree,
        FourFourTwo,
        ThreeFiveTwo,
        FourTwoThreeOne,
        FiveThreeTwo,
        ThreeFourThree
    }

    // Help with passes and shots: Assisted picks the receiver from the stick, Manual sends the ball exactly where the stick points, as far as the button is held.
    public enum Assist : byte
    {
        Assisted,
        Manual
    }

    public struct Command
    {
        public V Move;
        public Act Action;
        // Jockey shields the ball in possession.
        public bool Sprint, Jockey;
        public float Power;
        public Assist Assist, Movement;
        // Local practice only. Never sent in a match.
        public PracticeAction Practice;
        public Style Style;
        public Trick Trick;
        // Right stick: side of a skill move, or the direction in which to look for the next player to control.
        public V Look;
        // Held in defence: contain the carrier, send a second man to press, call the keeper out. Press held by the man on the ball is a run with close control.
        public bool Contain, Press, Rush;
        // A pass and move: the passer runs on for the return ball.
        public bool GiveGo;
        // Orders to the whole side (see Coaching.cs).
        public Call Call;
        // Cut a stoppage short. It ends once everyone at the controls has asked for it.
        public bool Skip;
    }

    public static class MathGame
    {
        public const float Dt = 1f / 120, Jog = 5.4f, R = .11f, End = 52.5f, Side = 34, Post = 3.66f, Bar = 2.44f;
        // FIFA posts and bar are 12 cm tubes; centres sit one radius outside the 7.32 x 2.44 m mouth.
        public const float Tube = .06f, Gravity = 9.81f;
        // What the legs can do, in m/s². PushOff is what he sets off with, and it fades to nothing at top speed. Studs is what holds him when he brakes or bends his run. Stretch
        // is the last step or two into a strike or a challenge. They lie above what is measured on professionals over a whole sprint or stop (7.8 and 9), because with those a man needs
        // .8 s to a run and .4 s to show a new direction, which feels like ice under a thumb. What holds is the limit of the human body: nobody here beats the fastest man over
        // ten metres, and no foot holds more than two body weights (see Body.cs in the tests).
        public const float PushOff = 9, Studs = 12.4f, Stretch = 15;
        public static float Len(V v) => Sqrt(v.X * v.X + v.Y * v.Y);
        public static float Dist(V a, V b) => Len(a - b);
        public static V Unit(V v) => v.LengthSquared() < .00001f ? default : v / Len(v);
        public static V Limit(V v, float m) => v.LengthSquared() > m * m ? Unit(v) * m : v;
        public static V Rotate(V v, float a)
        {
            SinCos(a, out float s, out float c);
            return new V(v.X * c - v.Y * s, v.Y * c + v.X * s);
        }
        public static V Left(V face) => new V(-face.Y, face.X);
        public static float Cross2(V a, V b) => a.X * b.Y - a.Y * b.X;
        // The angle from one direction to another, left positive. Exactly backwards is to the left for everybody: the zero that is added takes the sign off a zero, which would
        // otherwise send a man round one way or the other depending on the end that he plays towards.
        public static float Turn(V from, V to) => DetMath.Atan2(Cross2(from, to) + 0f, V.Dot(from, to));
        // System.Numerics' own Lerp uses FMA where the CPU has it, which changes the last bit and
        // makes seeded matches drift between machines. Use this one in the simulation instead.
        public static V Lerp(V a, V b, float t) => a * (1 - t) + b * t;
        // How fast a ball has to leave the boot along the ground to arrive after a distance with a speed (all in metres and seconds), how long it is on its way
        // (infinity when it stops short), how fast it still is there, and how far it gets in a time. See Pitch.
        public static float Launch(float d, float residual) => Min(26, Pitch.Launch(d, residual));
        public static float RollTime(float s, float d) => Pitch.Time(s, d);
        public static float Arriving(float s, float d) => Pitch.Speed(s, d);
        public static float Roll(float s, float t) => Pitch.Way(s, t);
        // Forward speed of a lofted pass over a distance: it leaves the boot at about 30 degrees and hangs over the opponents
        // in between. Whipped crosses and driven balls fly flatter.
        public static float Loft(float d) => Min(28, Max(10, Sqrt(d * 8.4f)));
        public static float Whip(float d) => Max(11, Sqrt(d * 12));
        // Step length of a running footballer (metres per footfall). Cadence = speed / step.
        // The presentation authors its locomotion clips with exactly this relation so stance feet do not skate.
        public static float StepLength(float speed) => Math.Clamp(.55f + .19f * speed, .6f, 2.1f);

        // Body-frame contact geometry shared by the simulation and the animation clips.
        // At the strike the ball centre sits KickReach ahead of the pelvis and KickSide toward the kicking foot.
        public const float KickReach = .34f, KickSide = .11f, PlantSide = .19f;
        public static V ContactPoint(V p, V face, int foot, Kick kind)
        {
            float reach = kind switch { Kick.Header => .16f, Kick.Volley => .52f, Kick.Throw => .3f, Kick.Punt => .45f, _ => KickReach };
            float side = kind is Kick.Header or Kick.Throw ? 0 : kind == Kick.Volley ? .2f : KickSide;
            return p + face * reach + Left(face) * (foot == 0 ? side : -side);
        }

        // Wind-up length in ticks (120 Hz) from the start of the backswing to boot-ball contact.
        public static int WindUp(Kick kind, float power, Style style) =>
            WindUp(kind, power) + (style == Style.Power && kind == Kick.Shot ? 30 : 0);

        public static int WindUp(Kick kind, float power) => kind switch
        {
            Kick.Pass => 14 + (int)(4 * power),
            Kick.Through => 15 + (int)(4 * power),
            Kick.Loft => 20,
            Kick.Cross => 22,
            Kick.Shot => 20 + (int)(7 * power),
            Kick.Volley => 18,
            Kick.Header => 14,
            Kick.Throw => 36,
            Kick.Punt => 44,
            _ => 20
        };

        // Follow-through ticks after contact during which the kicker cannot play the ball again.
        public static int FollowThrough(Kick kind) => kind switch
        {
            Kick.Pass or Kick.Through => 30,
            Kick.Shot or Kick.Volley => 46,
            Kick.Header => 40,
            Kick.Throw => 30,
            Kick.Punt => 50,
            _ => 38
        };
    }

    // The ball in flight, bouncing, sliding and rolling. A size 5 ball: 0.43 kg, 11 cm radius, a thin shell (moment of inertia 2/3 m R²), in air of 1.2 kg/m³,
    // so a force coefficient C gives C · Air · v² of acceleration.
    public struct Ball
    {
        public const float Mass = .43f;
        // Half the air's density times the ball's cross-section, by its mass: 1/m.
        const float Air = .053f;
        // Grass. Friction where the ball slips on it, without unit: no source gives it for a kicked football, so 0.42 is by
        // feel, and what other balls have on turf lies between 0.3 and 0.6. Rolling resistance in m/s²: FIFA's test
        // lets a ball that rolls down from one metre stop after 4 to 10 m, which leaves 0.6 to 1.4 beside the drag.
        const float Slide = .42f, Resistance = 1.15f;

        public V P, Velocity;
        public float H, Lift;
        // Rotation in rad/s: about the vertical (positive bends the path to its left) and topspin (negative is backspin).
        public float Spin, Top;

        // The drag crisis: the airflow round a football turns turbulent as it gets faster and drag drops to little more than a third.
        // Wind tunnels put the end of the drop at a Reynolds number of 2.2-3.0 · 10^5, 15 to 21 m/s.
        static float DragCoefficient(float v)
        {
            float x = Math.Clamp((v - 10) / 8, 0, 1);
            return .45f - .28f * x * x * (3 - 2 * x);
        }

        // How fast a ball loses its spin to the air, for every metre that it flies: the torque grows with the pace and with the spin. Baseballs and golf balls in wind tunnels, scaled to the
        // size, the mass and the moment of inertia of a football, give it 20 s at 25 m/s until a third is left (docs/realism.md).
        const float Fades = .0019f;

        // One tick of free flight, without the ground. The lift coefficient of a spinning ball equals the spin parameter Rω/v
        // until it saturates, whatever the axis, and the lift costs drag: filmed free kicks have 0.23-0.29 of lift and 0.25-0.30 of drag.
        void Fly()
        {
            float s = Len(Velocity), v = Sqrt(s * s + Lift * Lift), spin = Sqrt(Spin * Spin + Top * Top), rose = Lift, keeps = 1 - Fades * v * Dt;
            V before = Velocity;
            float lift = Min(R * spin, .33f * v), force = spin > .01f ? Air * lift / spin : 0;
            float drag = Air * (DragCoefficient(v) * v + .4f * lift), side = force * Spin, dip = force * Top;
            V along = s > .01f ? Velocity / s : default;
            Velocity += Dt * (new V(-Velocity.Y, Velocity.X) * side - drag * Velocity + along * (dip * Lift));
            Lift -= Dt * (Gravity + drag * Lift + dip * s);
            // Moved on by the mean of both paces, which is exact for a steady pull. With the last one alone a shot came down 4 cm early after a second.
            H += (rose + Lift) * (Dt * .5f);
            P += (before + Velocity) * (Dt * .5f);
            Spin *= keeps;
            Top *= keeps;
        }

        // One tick on the grass. A ball that does not turn as fast as it runs slips: friction brakes it and makes it turn, or drives it on if it turns faster, until
        // it rolls. A thin shell that began without any rotation keeps 3/5 of its speed. After that only the grass that it presses down and the air brake it.
        void Ground()
        {
            float s = Len(Velocity), slip = s - Top * R, air = Air * DragCoefficient(s) * s * s * Dt, most = Slide * Gravity * Dt, next;
            if (Abs(slip) * .4f > most)
            {
                float change = Sign(slip) * most;
                next = Max(0, s - change - air);
                Top += 1.5f * change / R;
            }
            else
            {
                next = Max(0, s - .4f * slip - Resistance * Dt - air);
                Top = next / R;
            }
            P += Velocity * (Dt * .5f * (1 + next / Max(.00001f, s)));
            Velocity *= next / Max(.00001f, s);
            Spin *= .98f;
        }

        // It hits something heavy that does not move, whose surface points along (n, up): post, bar, turf or a body that has set itself. Newton's law of impact
        // with a restitution e turns the speed into it round; friction, at most μ times that push, takes the slip out of the point of contact and
        // turns the ball. Two fifths of the slip as a change of speed end it, for a thin shell.
        void Hit(V n, float up, float e, float friction)
        {
            float into = V.Dot(Velocity, n) + Lift * up;
            if (into >= 0) return;
            float push = -(1 + e) * into, s = Len(Velocity);
            V ahead = s > .01f ? Velocity / s : default, axis = Left(ahead) * Top;
            // How the point of contact moves: the ball's own way, and its rotation (axis, Spin) crossed with the way there, -R (n, up).
            V slip = Velocity - n * into - new V(axis.Y * up - Spin * n.Y, Spin * n.X - axis.X * up) * R;
            float rise = Lift - up * into - (axis.X * n.Y - axis.Y * n.X) * R;
            float fast = Sqrt(slip.LengthSquared() + rise * rise), rub = fast < .0001f ? 0 : -Min(friction * push, .4f * fast) / fast;
            V along = slip * rub;
            float lifted = rise * rub;
            Velocity += n * push + along;
            Lift += up * push + lifted;
            // The same friction as a torque: 1/(2/3 R²) times the way there crossed with it.
            float turn = -1.5f / R;
            V rolled = axis + new V(n.Y * lifted - up * along.Y, up * along.X - n.X * lifted) * turn;
            Spin += (n.X * along.Y - n.Y * along.X) * turn;
            Top = V.Dot(rolled, Left(Unit(Velocity)));
        }

        // Good turf returns 0.6 of the speed of a two-metre drop, and less of a harder landing. A ball that hardly bounces any more stays down.
        void Bounce()
        {
            float impact = -Lift;
            H = R;
            Hit(default, 1, impact > .9f ? Max(.45f, .68f - .012f * impact) : 0, Slide);
            if (impact <= .9f) Lift = 0;
            Spin *= .7f;
        }

        public void Step()
        {
            if (H <= R && Lift <= 0) Ground();
            else
            {
                Fly();
                if (H <= R) Bounce();
            }

            // Collide with the post and bar tubes, not the inner mouth edges.
            float hit = R + Tube, x = Abs(P.X) - End;
            float postY = Post + Tube, yPost = Abs(P.Y) - postY;
            float barH = Bar + Tube, zBar = H - barH;
            float dPost = x * x + yPost * yPost, dBar = x * x + zBar * zBar;
            bool hitPost = dPost < hit * hit && H < Bar + Tube + R;
            bool hitBar = dBar < hit * hit && Abs(P.Y) < postY + Tube;
            if (!hitPost && !hitBar) return;
            // A football on steel: FIFA's balls come back up 1.25 to 1.55 m of a two-metre drop, which is 0.8 of the speed, and a hard shot flattens more and loses more.
            const float Steel = .7f, Paint = .4f;
            bool bar = hitBar && (!hitPost || dBar < dPost);
            float far = Sqrt(Max(.0000001f, bar ? dBar : dPost));
            Hit(new V(Sign(P.X) * x, bar ? 0 : Sign(P.Y) * yPost) / far, bar ? zBar / far : 0, Steel, Paint);
        }

        // A body in the way, with its surface towards n and moving itself: what stands still for the ball is the body.
        public void Meet(V n, float up, V moving, float e, float friction)
        {
            Velocity -= moving;
            Hit(n, up, e, friction);
            Velocity += moving;
        }

        // Struck or touched so that it moves on like this. What rotation it had is left over only as far as it fits the new way, and the boot takes some of that.
        public void Play(V velocity, float lift = 0)
        {
            float s = Len(Velocity);
            V ahead = s > .01f ? Velocity / s : default;
            Top *= .6f * V.Dot(ahead, Unit(velocity));
            Spin *= .5f;
            Velocity = velocity;
            Lift = lift;
        }

        // How fast it has to be sent off to be a distance further on after a time, on the ground: a push along the grass slides first and rolls then.
        public readonly float Push(float d, float t, V way)
        {
            const float brake = Slide * Gravity;
            float s = Len(Velocity), turns = s > .01f ? Top * R * .6f * V.Dot(Velocity / s, way) : 0, speed = d / t;
            for (int i = 0; i < 4; i++)
            {
                float slip = speed - turns, slides = Min(t, .4f * Abs(slip) / brake), rolls = t - slides, change = Sign(slip) * brake;
                float got = speed * t - .5f * change * slides * slides - change * slides * rolls - .5f * (Resistance + Air * .45f * speed * speed) * rolls * rolls;
                speed = Max(0, speed + (d - got) / (.8f * t));
            }
            return speed;
        }

        // Launch at a horizontal speed so that the flight, with the spin already set, passes through a point. Returns the
        // flight time. Each round flies the ball and corrects the direction and the lift by what it missed. Aimed straight, it
        // sets off towards the point and the spin carries it away from there.
        public float Launch(V target, float height, float speed, bool straight = false)
        {
            V to = target - P;
            float d = Max(.5f, Len(to)), time = d / (speed * .92f), turn = 0;
            float lift = (height - H + .5f * Gravity * time * time) / time;
            V axis = to / d;
            for (int round = 0; round < 4; round++)
            {
                var b = this;
                b.Velocity = Rotate(axis, turn) * speed;
                b.Lift = lift;
                int ticks = 0;
                float along = 0, before = 0;
                while (along < d && ticks < 480)
                {
                    before = along;
                    b.Fly();
                    ticks++;
                    along = V.Dot(b.P - P, axis);
                }
                time = Max(.05f, (ticks - Math.Clamp((along - d) / Max(.001f, along - before), 0, 1)) * Dt);
                if (!straight) turn -= Cross2(axis, b.P - P) / Max(d, along);
                lift += (height - b.H) / time;
            }
            Velocity = Rotate(axis, turn) * speed;
            Lift = lift;
            return time;
        }

        // Inside the goal frame, wherever the ball is along the pitch.
        // Straight on at this pace to a goal line close ahead.
        public readonly Ball Carried(float line)
        {
            var there = this;
            float rest = Abs(Velocity.X) > 1 ? (line - P.X) / Velocity.X : 0;
            there.P += Velocity * rest;
            there.H = Max(R, H + Lift * rest);
            return there;
        }

        public bool InMouth => Abs(P.Y) < Post - R && H < Bar - R;

        // Ballistic prediction without mutating the ball.
        public readonly Ball After(int ticks) => Course.Of(this, Math.Max(0, ticks))[^1];
    }

    // What becomes of a ball that is played along the grass without spin, worked out once by the ball itself: how fast it has been on average up to every half metre,
    // and how fast it is there, for every half metre a second of its first speed. The matches ask for this all the time.
    static class Pitch
    {
        const float Step = .5f;
        const int Speeds = 81, Ways = 181;
        static readonly float[] mean = new float[Speeds * Ways], left = new float[Speeds * Ways];

        static Pitch()
        {
            for (int i = 0; i < Speeds; i++)
            {
                var b = new Ball { H = R, Velocity = new V(i * Step, 0) };
                mean[i * Ways] = left[i * Ways] = i * Step;
                int next = 1;
                for (int tick = 1; tick < 2400 && next < Ways; tick++)
                {
                    float before = b.P.X, fast = b.Velocity.X;
                    b.Step();
                    if (b.Velocity.X <= 0) break;
                    while (next < Ways && b.P.X >= next * Step)
                    {
                        float part = (next * Step - before) / Max(.00001f, b.P.X - before);
                        mean[i * Ways + next] = next * Step / ((tick - 1 + part) * Dt);
                        left[i * Ways + next] = fast + (b.Velocity.X - fast) * part;
                        next++;
                    }
                }
            }
        }

        static float Read(float[] table, float s, float d)
        {
            float a = Math.Clamp(s / Step, 0, Speeds - 1.001f), b = Math.Clamp(d / Step, 0, Ways - 1.001f);
            int i = (int)a, j = (int)b, at = i * Ways + j;
            a -= i; b -= j;
            return (table[at] * (1 - b) + table[at + 1] * b) * (1 - a) + (table[at + Ways] * (1 - b) + table[at + Ways + 1] * b) * a;
        }

        public static float Speed(float s, float d) => Read(left, s, d);

        public static float Time(float s, float d)
        {
            if (d <= 0) return 0;
            float fast = Read(mean, s, d);
            return fast < .3f || d >= (Ways - 1) * Step ? float.PositiveInfinity : d / fast;
        }

        public static float Launch(float d, float residual)
        {
            float low = residual, high = (Speeds - 1) * Step;
            for (int i = 0; i < 12; i++)
            {
                float middle = (low + high) * .5f;
                if (Speed(middle, d) < residual) low = middle; else high = middle;
            }
            return (low + high) * .5f;
        }

        public static float Way(float s, float t)
        {
            float low = 0, high = Min(s * t, (Ways - 1) * Step);
            for (int i = 0; i < 14; i++)
            {
                float middle = (low + high) * .5f, fast = Read(mean, s, middle);
                if (fast > 0 && middle <= fast * t) low = middle; else high = middle;
            }
            return low;
        }
    }
}
