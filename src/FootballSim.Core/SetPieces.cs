using System;
using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    // How the next dead ball is going to be played. Its taker shapes the first half, the defending side the second.
    public struct Routine
    {
        // Where the ball is meant to go: a point on the grass for a cross, on the goal line for a shot.
        public V Mark;
        // How high a shot crosses the goal line, in metres.
        public float High;
        // Where the run-up starts: its angle from straight behind the ball (positive to the left) and its length in metres.
        public float Angle, Back;
        // The order the taker is running up with. Its action is None while he waits.
        public Command Order;
        // How it is made to bend, from -1 (to the right) to 1 (to the left), and to dip, from 0 to 1. Both can be chosen until it is struck.
        public float Curl, Dip;
        // At a penalty: seconds for which the button has been held on at full power. It costs him his aim.
        public float Late;
        // At a penalty: the computer has chosen, for its own man or for somebody who waited too long. The stick no longer counts.
        public bool Planned;
        // The team-mate taken over by the taker's controller, who calls for the ball himself, and the one asked to come short.
        public int Caller, Short;

        // The wall: metres it has moved across and crept forward, and whether one man leaves it to charge the ball.
        public float Across, Creep;
        public bool Charge;

        public readonly bool Running => Order.Action != Act.None;
    }

    // Free kicks, corners, goal kicks and throw-ins from the placing of the ball to the strike.
    public sealed partial class Match
    {
        Routine routine;
        public ref readonly Routine Routine => ref routine;

        // A free kick near enough to shoot from: the mark lies on the goal line.
        public bool Shooting => Dead && restartKind == Phase.FreeKick && InRange(Last / 11, Ball.P);
        // A corner or wide free kick: the mark is where a cross comes down.
        public bool Crossing => Dead && (restartKind == Phase.Corner || restartKind == Phase.FreeKick && Ball.P.X * Direction(Last / 11) > 12 && !InRange(Last / 11, Ball.P));
        // A goal kick, or a free kick far from goal, that somebody at the controls takes: the mark is where a long ball comes down.
        public bool Long => Dead && restartKind is Phase.GoalKick or Phase.FreeKick && !Shooting && !Crossing && sides[Last / 11].Manned;
        bool Aimed => Shooting || Crossing || Long;
        // The taker comes from a few steps away. At a kick-off he stands over the ball, at a throw-in he holds it.
        bool RunsUp => setPiece && restartKind is Phase.Corner or Phase.FreeKick or Phase.GoalKick;

        bool InRange(int team, V spot) => Dist(spot, new V(Direction(team) * End, 0)) < 30 && Abs(spot.Y) < 20;

        // A new dead ball: aim somewhere sensible and choose the usual run-up.
        void Prepare(Player taker)
        {
            int dir = Direction(taker.Team);
            V b = Ball.P;
            float side = b.Y >= 0 ? 1 : -1;
            routine = new Routine { Caller = -1, Short = -1 };
            routine.Mark = Shooting ? new V(dir * End, 0) : Crossing ? new V(dir * (End - 8), -side * 1.5f) : b + new V(dir * 36, 0);
            (routine.High, routine.Dip) = (1.6f, .5f);
            // A right-footed player comes from the left. At a corner he goes round the flag.
            float inside = taker.Foot == 1 ? 1 : -1;
            routine.Curl = Crossing || Shooting ? inside * .6f : 0;
            bool outer = restartKind == Phase.Corner && (Left(Unit(routine.Mark - b)) * inside).X * dir > 0;
            routine.Angle = inside * (outer ? 1.15f : Shooting ? .6f : .5f);
            routine.Back = restartKind switch { Phase.Corner => 2.2f, Phase.GoalKick => 2.8f, _ => Shooting ? 2.9f : Crossing ? 2.4f : 1.3f };
            Stance(taker);
        }

        // Where the taker waits and which way he faces.
        void Stance(Player taker)
        {
            if (restartKind is Phase.KickOff or Phase.Throw)
            {
                takeFace = restartKind == Phase.Throw ? Unit(new V(Direction(taker.Team) * .6f, -Sign(spot.Y))) : Unit(new V(Direction(taker.Team), 0));
                // The ball sits at the contact point of his stronger foot, or in his hands.
                takeSpot = restartKind == Phase.Throw ? spot - takeFace * .25f : Ball.P - ContactPoint(default, takeFace, taker.Foot, Kick.Pass);
                return;
            }
            V way = Unit(routine.Mark - Ball.P);
            takeSpot = Ball.P - ContactPoint(default, way, taker.Foot, Kick.Shot) - Rotate(way, -routine.Angle) * routine.Back;
            takeFace = Unit(Ball.P - takeSpot);
        }

        // What the two controllers ask for while the ball is dead. Whatever is used up here is taken out of their commands.
        void Direct(ref Command? home, ref Command? away)
        {
            if (!Dead || restartKind is Phase.KickOff or Phase.Play) return;
            int team = Last / 11;
            ref var ours = ref (team == 0 ? ref home : ref away);
            ref var theirs = ref (team == 0 ? ref away : ref home);
            if (ours is Command c) ours = Arrange(team, c);
            if (theirs is Command d && Shooting) Wall(d);
            Stance(Players[Last]);
        }

        Command Arrange(int team, Command c)
        {
            var taker = Players[Last];
            if (routine.Running)
            {
                // On his way he still corrects his aim, with a steadier hand.
                if (routine.Caller < 0 && Aimed) Aim(c, .45f);
                // The kick starts on the press, so the hold still has to raise the power of the run-up already begun.
                if (c.Action == routine.Order.Action && c.Power > routine.Order.Power) routine.Order.Power = c.Power;
                // The button pressed again during the run-up keeps a cross down.
                if (c.Style is Style.Low or Style.Ground && routine.Order.Action == Act.Cross) routine.Order.Style = c.Style;
                else if (c.Action == routine.Order.Action) routine.Order.Style = c.Style;
                return c;
            }
            if (routine.Caller < 0 && Aimed) Aim(c, 1);
            if (c.Jockey && Crossing && routine.Short < 0) routine.Short = NearestMate(taker, Ball.P);
            if (!Placed) return c;
            if (c.Action == Act.Switch && restartKind != Phase.GoalKick)
            {
                routine.Caller = NextCaller(team);
                Selected[team] = routine.Caller >= 0 ? routine.Caller : Last;
                return c with { Action = Act.None };
            }
            // The man in the box calls for it.
            if (routine.Caller < 0 || c.Action is not (Act.Pass or Act.Loft or Act.Cross) || taker.Kicking(Tick)) return c;
            if (restartKind == Phase.Throw)
            {
                (taker.PlanTarget, taker.PlanDest, taker.PlanAct, taker.PlanPower) = (routine.Caller, Players[routine.Caller].P, c.Action, c.Power);
                RequestKick(taker, c, false);
            }
            else Begin(taker, c, true);
            return c with { Action = Act.None };
        }

        // A light push moves a mark slowly and a full one fast: half the way out is a quarter of the pace.
        static V Eased(V stick) => stick * Len(stick);

        // Metres a second for a stick pushed all the way: along the goal line and up, over the box, and over the whole pitch.
        const float AcrossGoal = 6, UpGoal = 2.4f, OverBox = 17, OverPitch = 30;

        // The left stick moves the mark, up at a shot and further away otherwise. The right one bends the ball to its side, and makes a shot dip or keeps it from dipping.
        void Aim(Command c, float hand)
        {
            int dir = Direction(Last / 11);
            V line = Unit(routine.Mark - Ball.P), push = Eased(c.Move) * (hand * Dt), spin = Eased(c.Look) * Dt;
            if (Shooting)
            {
                routine.Mark.Y = Math.Clamp(routine.Mark.Y + push.Y * AcrossGoal, -Post - 3, Post + 3);
                routine.High = Math.Clamp(routine.High + push.X * dir * UpGoal, .15f, 3.2f);
                routine.Dip = Math.Clamp(routine.Dip - V.Dot(line, spin) * 1.6f, 0, 1);
            }
            else if (Crossing)
            {
                V to = routine.Mark + push * OverBox;
                routine.Mark = new V(dir * Math.Clamp(to.X * dir, End - 24, End - 1), Math.Clamp(to.Y, -20, 20));
            }
            else
            {
                V to = routine.Mark + push * OverPitch - Ball.P;
                float far = Len(to);
                to = Ball.P + Unit(to) * Math.Clamp(far, 12, Reach(Players[Last]));
                routine.Mark = new V(Math.Clamp(to.X, 1 - End, End - 1), Math.Clamp(to.Y, 1 - Side, Side - 1));
            }
            routine.Curl = Math.Clamp(routine.Curl + Cross2(line, spin) * 1.6f, -1, 1);
        }

        // How far somebody kicks a ball that lies still, in metres.
        static float Reach(Player p) => 52 + 5 * p.Is(Stat.LongPassing);

        // The spin that a taker puts on for the bend that is asked of him: much with the inside of his foot, half as much with the outside.
        static float Swerve(Player p, int foot, float curl)
        {
            float inside = foot == 1 ? 1 : -1, wrap = curl * inside;
            return Bend(p) * inside * wrap * (wrap > 0 ? 62 : 32);
        }

        // Before a free kick at goal the defending side moves its wall across or forward, or sends a man out of it. The jump is
        // a matter of timing.
        void Wall(Command c)
        {
            if (c.Jockey || c.Sprint) routine.Across = Math.Clamp(routine.Across + (c.Jockey ? 1 : -1) * .9f * Dt, -1.6f, 1.6f);
            if (c.Press) routine.Creep = Min(routine.Creep + .35f * Dt, 1.3f);
            routine.Charge |= c.Contain;
            if (c.Rush) LeapWall(1);
        }

        // The referee waits for the wall to form.
        bool WallReady()
        {
            if (!Shooting) return true;
            for (int i = (1 - Last / 11) * 11 + 1; i < (1 - Last / 11) * 11 + 11; i++)
                if (InWall(Players[i]) && !Players[i].SentOff && Dist(Players[i].P, Players[i].Target) > .5f) return false;
            return true;
        }

        // The wall stands until the ball is past it. CPU walls jump. Whoever plays for himself jumps for himself.
        void HoldWall()
        {
            int team = 1 - Last / 11;
            for (int i = team * 11 + 1; i < team * 11 + 11; i++)
                if (InWall(Players[i])) (Players[i].FooledUntil, Players[i].FooledMove) = (Tick + 50, default);
            if (!sides[team].Manned) LeapWall(.8f, 14);
        }

        // Everyone in the wall goes up, except for the odd one who stays down.
        void LeapWall(float chance, int delay = 0)
        {
            int team = 1 - Last / 11;
            for (int i = team * 11 + 1; i < team * 11 + 11; i++)
            {
                var p = Players[i];
                if (InWall(p) && !p.SentOff && Tick - p.LeapTick > 90 && (chance >= 1 || Rand() < chance)) p.LeapTick = Tick + delay + (int)(Rand() * 7);
            }
        }

        public const int LeapTicks = 66;
        // How far the feet of a jumping player are off the ground.
        public static float Rise(Player p, int tick)
        {
            float u = (tick - p.LeapTick) / (LeapTicks * .5f) - 1;
            return u is < -1 or > 1 ? 0 : .44f * (1 - u * u);
        }

        // The next team-mate the controller can take over near where the ball will come down, or -1: back to the taker.
        int NextCaller(int team)
        {
            for (int i = routine.Caller < 0 ? team * 11 + 1 : routine.Caller + 1; i < team * 11 + 11; i++)
                if (i != Last && !Players[i].SentOff && Dist(Players[i].P, restartKind == Phase.Throw ? Ball.P : routine.Mark) < 13) return i;
            return -1;
        }

        // The taker's tick: wait at the start of the run-up for an order, then run up.
        void TakeSetPiece(Player p, Command order, bool human)
        {
            if (!routine.Running && order.Action is >= Act.Pass and <= Act.Shoot) Begin(p, order, human);
            if (routine.Running) RunUp(p);
            else Settle(p);
        }

        // The order is given. From here on only its bend and height can change.
        void Begin(Player p, Command order, bool human)
        {
            if ((Crossing || Long && human) && order.Action is Act.Loft or Act.Shoot || Shooting && order.Action == Act.Loft) order.Action = Act.Cross;
            // Nobody shoots from his own half.
            if (!Aimed && order.Action == Act.Shoot) order.Action = Act.Loft;
            if (Aimed && order.Action is Act.Pass or Act.Through)
            {
                // To the man who came short, otherwise to whoever is best placed that way.
                order.Action = Act.Pass;
                if (human) p.PlanTarget = routine.Short >= 0 ? routine.Short : Choose(p, order.Move == default && Long ? Unit(routine.Mark - Ball.P) : order.Move, true);
                if (p.PlanTarget >= 0) (p.PlanDest, p.PlanAct) = (Players[p.PlanTarget].P, Act.Pass);
            }
            if (Shooting && order.Action == Act.Cross) routine.Mark.X = Direction(p.Team) * (End - 9);
            p.KickHuman = human;
            if (!human) order.Power = p.PlanPower;
            routine.Order = order;
        }

        // The run-up: straight at the ball, faster for a shot than for a pass, ending in the backswing as he gets there.
        void RunUp(Player p)
        {
            ref var order = ref routine.Order;
            Kick kind = KindFor(order);
            bool straight = Aimed && order.Action is Act.Cross or Act.Shoot;
            V way = straight ? Unit(routine.Mark - Ball.P) : KickDirection(p, kind, order, p.KickHuman && !Aimed);
            V gap = Ball.P - ContactPoint(default, way, p.Foot, kind) - p.P;
            float far = Len(gap), pace = kind switch { Kick.Shot => 5.2f, Kick.Cross or Kick.Loft => 4.4f, _ => 3.2f };
            float speed = Max(1.5f, V.Dot(p.Velocity, Unit(gap)));
            int wind = WindUp(kind, order.Power, order.Style);
            if (far <= speed * wind * Dt)
            {
                bool human = p.KickHuman && !(Aimed && order.Action == Act.Pass);
                p.PlanPower = order.Power;
                StartKick(p, kind, order, human, Tick + wind);
                p.KickHuman = human;
                p.KickFoot = p.Foot;
                p.KickDir = way;
                KickMotion(p, order);
                return;
            }
            p.Velocity += Limit(Unit(gap) * pace - p.Velocity, 7.5f * Dt);
            FaceTowards(p, gap, 7);
            p.Advance(Dt);
            p.Travel();
        }

        // Small steps to the start of the run-up, wherever it has been moved to.
        void Settle(Player p)
        {
            V gap = takeSpot - p.P;
            p.Velocity += Limit(Limit(gap * 3, 1.7f) - p.Velocity, 9 * Dt);
            FaceTowards(p, takeFace, 5);
            p.Advance(Dt);
            p.Travel();
        }

        static void FaceTowards(Player p, V way, float rate)
        {
            float angle = Turn(p.Face, way);
            p.Face = Unit(Rotate(p.Face, Math.Clamp(angle, -rate * Dt, rate * Dt)));
        }

        // The share of a button's full charge in the power of a shot (see Controls), from 0 to 1.
        static float Held(float power) => Math.Clamp((power - .34f) / .66f, 0, 1);

        // A free kick at goal. The CPU works out the bend beforehand. A human aims the first metres and lets the bend do the rest.
        void ShootFreeKick(Player p, float composure)
        {
            CountShot(p, Kick.Shot, composure);
            float scatter = FreeKickScatter(p, p.KickPower, composure), up = (Rand() + Rand() - 1) * scatter;
            Ball = FreeKick(p, p.KickPower, p.KickStyle, (Rand() + Rand() + Rand() - 1.5f) * 1.3f * scatter, up);
            HoldWall();
            if (OnTarget(Direction(p.Team))) Teams[p.Team].ShotsOnTarget++;
        }

        // How far a free kick strays, in metres on the goal line. The harder it is struck, the further.
        float FreeKickScatter(Player p, float power, float composure) =>
            Dist(Ball.P, routine.Mark) * (.05f + .03f * Held(power)) * (1.6f - composure) * (1 - .15f * p.Is(Stat.FreeKicks)) * (p.Has(Talent.Specialist) ? .75f : 1);

        // The ball as it leaves the boot, straying by so much across and up.
        Ball FreeKick(Player p, float power, Style style, float across, float up)
        {
            var ball = Ball;
            power = Held(power);
            // With LB (or RB, as in open play) it is driven: hard, with little spin.
            bool driven = style is Style.Power or Style.Chip or Style.Driven;
            // It comes down where he aims, unless he puts more into it than he can keep down.
            float height = (style == Style.Low ? .2f : routine.High) + 5 * Max(0, power - Fullest) + up;
            ball.Spin = Swerve(p, p.Foot, routine.Curl) * (driven ? .2f : 1);
            ball.Top = driven ? 0 : 28 * routine.Dip;
            ball.Launch(new V(Direction(p.Team) * End, routine.Mark.Y + across), Max(R, height), driven ? 25 + 7 * power : 17 + 9 * power);
            return ball;
        }

        // The share of full power above which a dead ball rises over the mark.
        const float Fullest = .82f;

        // A free kick, a corner, a goal kick or a penalty as it would leave the taker's boot with this power, without what chance adds to it.
        // spread: how far across and up it may stray where it crosses the goal line. Nine out of ten stay within that ellipse.
        public Ball Preview(float power, Style style, out V spread)
        {
            var taker = Players[Last];
            spread = default;
            if (State is Phase.Penalty or Phase.Shootout) return PenaltyKick(taker, 0, 0, out spread);
            if (!Shooting)
            {
                var cross = Ball;
                Swing(ref cross, taker, taker.Foot, routine.Mark, power, style);
                return cross;
            }
            float scatter = FreeKickScatter(taker, power, Composed(taker, Kick.Shot) * taker.Rate(Stat.FreeKicks));
            spread = new V(1.35f, .85f) * scatter;
            return FreeKick(taker, power, style, 0, 0);
        }

        // A cross to the mark: looped, driven the longer the button was held, low, or along the ground.
        void Deliver(Player p, float composure, Phase origin)
        {
            int t = p.Team;
            float scatter = Dist(routine.Mark, Ball.P) * (.012f + .11f * Max(0, 1 - composure)) * (p.Has(Talent.Server) ? .7f : 1);
            float flight = Swing(ref Ball, p, p.KickFoot, routine.Mark + new V((Rand() + Rand() - 1) * scatter, (Rand() + Rand() - 1) * scatter), p.KickPower, p.KickStyle);
            // It is meant for whoever gets there first.
            int id = -1;
            float first = float.MaxValue;
            for (int i = t * 11 + 1; i < t * 11 + 11; i++)
            {
                var q = Players[i];
                float there = Arrive(q, routine.Mark, .6f, 0) - (i == routine.Caller ? .25f : 0);
                if (q.SentOff || i == p.Id || there >= first) continue;
                first = there;
                id = i;
            }
            if (origin != Phase.Corner) FlagOffside(p);
            Receiver = first < flight + .8f ? id : -1;
            Selected[t] = routine.Caller >= 0 ? routine.Caller : id;
            passer = p.Id;
            through = false;
            Teams[t].Attempts++;
            Teams[t].Crosses++;
            p.PlanTarget = -1;
        }

        // The ball on its way to a mark from a foot. Returns how long it takes.
        float Swing(ref Ball ball, Player p, int foot, V mark, float power, Style style)
        {
            float d = Dist(mark, ball.P);
            ball.Top = 0;
            ball.Spin = 0;
            if (style == Style.Ground)
            {
                float pace = Min(27, Launch(d, 7));
                ball.Velocity = Unit(mark - ball.P) * pace;
                ball.Lift = 0;
                return RollTime(pace, d);
            }
            ball.Spin = Swerve(p, foot, routine.Curl);
            return style switch
            {
                Style.Low => ball.Launch(mark, .7f, Min(28, Whip(d) * 1.12f)),
                Style.High => ball.Launch(mark, 1.85f, Min(28, Loft(d) * .92f)),
                Style.Power => ball.Launch(mark, 1.3f, Min(30, Whip(d) * 1.2f)),
                _ => ball.Launch(mark, 1.85f, Min(28, Loft(d) + (Whip(d) * 1.15f - Loft(d)) * power))
            };
        }

        // What the CPU does with a free kick in the other half or a corner.
        Command PlanSetPiece(Player p, Command c)
        {
            int dir = Direction(p.Team);
            V goal = new V(dir * End, 0), b = Ball.P;
            float distance = Dist(b, goal), side = b.Y >= 0 ? 1 : -1;
            p.PlanTarget = -1;
            if (Shooting && Rand() < Math.Clamp(1.75f - distance * .035f - Abs(b.Y) * .03f, .1f, 1))
            {
                // Over the wall at the near post, or round it into the far corner.
                bool near = Rand() < .55f;
                routine.Mark.Y = (near ? side : -side) * (Post - .45f - .6f * Rand());
                routine.High = near ? 2.05f : 1.65f;
                routine.Curl = (p.Foot == 1 ? 1 : -1) * (.6f + .15f * Rand());
                c.Action = p.PlanAct = Act.Shoot;
                c.Style = distance > 24 && Rand() < .5f ? Style.Driven : Style.Finesse;
                p.PlanPower = .34f + .66f * (.27f + .008f * distance);
                return c;
            }
            if (Rand() < .12f)
            {
                // Short, if somebody is free.
                int mate = NearestMate(p, b);
                if (mate >= 0 && Dist(Players[mate].P, b) < 18 && Space(p.Team, Players[mate].P) > 4)
                {
                    p.PlanTarget = mate;
                    c.Action = Act.Pass;
                    p.PlanPower = .3f;
                    return c;
                }
            }
            // To where one of those in the box is going to be.
            int pick = (int)(Rand() * 5);
            V spot = CornerRuns[pick];
            routine.Mark = new V(dir * (End - spot.X), side * spot.Y);
            c.Action = p.PlanAct = Act.Cross;
            c.Style = Rand() < .1f ? Style.Low : Style.Normal;
            p.PlanPower = .1f + .75f * Rand();
            return c;
        }

        // Places in metres from the goal line and across, on the side of the corner, for the ten outfield players from the
        // foremost back. The first list attacks the box. Of the defenders some hold a place, the others each follow one of the
        // attackers in the box.
        static readonly V[] CornerRuns =
            { new V(6.5f, 3.4f), new V(7.5f, -4.6f), new V(8.5f, .4f), new V(11.5f, -1.6f), new V(10, -8), new V(18, 3), new V(17, -9), new V(9.5f, -2.8f), new V(49, -8), new V(47, 9) };
        static readonly V[] CornerGuards = { new V(46, 3), new V(17, 1), default, default, default, default, default, default, new V(4.5f, 1.2f), new V(1.6f, 3.6f) };
        static readonly int[] CornerMarks = { -1, -1, 4, 3, 7, 2, 1, 0, -1, -1 };

        int Rank(Player p) => 10 - p.Spot;
        // Three or four men, picked from the front, stand in the wall.
        int WallSize => Dist(Ball.P, new V(Direction(Last / 11) * End, 0)) < 24 ? 4 : 3;
        bool InWall(Player p) => p.Team != Last / 11 && !p.Keeper && Rank(p) >= 1 && Rank(p) <= WallSize;

        // Set-piece places. Returns false when the ordinary shape applies.
        bool SetPlace(Player p, bool attack, out V place)
        {
            place = default;
            if (p.Keeper || p.Id == Last) return false;
            int role = Rank(p), dir = Direction(p.Team);
            float side = Ball.P.Y >= 0 ? 1 : -1;
            if (attack && p.Id == routine.Short)
            {
                place = Ball.P + Unit(new V(dir * (End - 14), 0) - Ball.P) * 7.5f;
                return true;
            }
            if (restartKind == Phase.Corner)
            {
                if (!attack && CornerMarks[role] >= 0)
                {
                    var man = InPlace(1 - p.Team, 10 - CornerMarks[role]);
                    if (man.Id == Last) man = Players[(1 - p.Team) * 11 + 5];
                    // Between him and the goal, with half an eye on the ball.
                    place = man.P + man.Velocity * .2f + Unit(new V(-dir * End, 0) - man.P) * .75f + Unit(Ball.P - man.P) * .3f;
                    return true;
                }
                V spot = (attack ? CornerRuns : CornerGuards)[role];
                // The attackers wait a few metres out and attack their spots as the ball is struck.
                float wait = attack && role != 5 && spot.X < 20 && !Players[Last].Kicking(Tick) ? 4.5f : 0;
                place = new V((attack ? dir : -dir) * (End - spot.X - wait), side * spot.Y);
                return true;
            }
            if (!Aimed) return false;
            float goal = (attack ? dir : -dir) * End;
            if (!attack)
            {
                if (!Shooting || !InWall(p)) return false;
                if (routine.Charge && role == 1)
                {
                    place = Ball.P + Unit(new V(goal, 0) - Ball.P) * (Players[Last].Kicking(Tick) ? 1 : 5);
                    return true;
                }
                // The wall covers the near post, shoulder to shoulder at ten yards.
                V line = Unit(new V(goal, side * Post * .55f) - Ball.P);
                place = Ball.P + line * (9.15f - routine.Creep) + Left(line) * ((role - 1 - (WallSize - 1) * .5f) * .56f + routine.Across);
                return true;
            }
            if (Crossing)
            {
                // They line up level with the last defender and break as the ball is struck.
                if (role > 5) return false;
                V spot = CornerRuns[role];
                float wait = Players[Last].Kicking(Tick) ? 0 : 7;
                place = new V(dir * Min(End - spot.X - wait, Line(p.Team) - .4f), side * spot.Y);
                return true;
            }
            if (role > 3) return false;
            // Clear of the shot, ready to follow it in.
            place = new V(goal - dir * 13.5f, side * (role == 3 ? 10 : -6.5f - 2.6f * role));
            return true;
        }

        // Opponents stay ten yards from a placed ball, two metres at a throw-in, and out of the box at a goal kick.
        float Distance => restartKind == Phase.Throw ? 2.5f : 9.15f - (Shooting ? routine.Creep : 0);

        V KeepOff(V target)
        {
            int own = -Direction(Last / 11);
            if (restartKind == Phase.GoalKick && target.X * own > 35 && Abs(target.Y) < 21) target.X = own * 35;
            if (Shooting && routine.Charge) return target;
            V gap = target - Ball.P;
            if (gap.LengthSquared() >= Distance * Distance) return target;
            V goal = new V(own * End, 0);
            return Ball.P + (gap.LengthSquared() < .04f ? -Unit(goal - Ball.P) : Unit(gap)) * Distance;
        }

        // A player at the controls cannot walk through the ten yards either.
        void StandOff(Player p)
        {
            if (!setPiece || p.Team == Last / 11 || p.Keeper || Shooting && routine.Charge && Rank(p) == 1) return;
            V gap = p.P - Ball.P;
            float room = Distance - .1f;
            if (gap.LengthSquared() < room * room && gap.LengthSquared() > .01f) p.P += Unit(gap) * Min(room - Len(gap), 3 * Dt);
        }
    }
}
