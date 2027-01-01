using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    public sealed class Stats
    {
        public Stats Copy() => (Stats)MemberwiseClone();
        public int Goals, Attempts, Completed, Shots, Saves, Possession, Penalties, Kicks, RushTicks, Blocks, Fouls, Tackles, Dives;
        public float Xg;
        // Shot locations and technique.
        public int ShotsInBox, ShotsOnTarget, LongShots, Headers, Volleys;
        public float ShotDistance;
        // Build-up.
        public int Crosses, Throughs, OneTouch, GiveAndGo, Relays, Runs, Interceptions, Whiffs, Dribbles, FirstTouches, Misses, Dispossessed;
        // Which kicks of a shootout went in: one bit for each, the first one lowest.
        public uint Converted;
        // Tackles: slides and their ball contact, standing tackles and the balls they won.
        public int Slides, SlidesWon, StandingTackles, StandingWon, Catches, Parries, SlideFouls, TripFouls;
        // Cautions and sendings-off for fouls.
        public int Cards;
    }

    // What one team is up to, besides its score.
    sealed class TeamState
    {
        public TeamState Copy()
        {
            var copy = (TeamState)MemberwiseClone();
            copy.Waiting = (ValueTuple<int, int>[])Waiting.Clone();
            return copy;
        }
        // Someone is at the controls of this team this tick and steers its selected player. Skipping: has asked to cut the stoppage short.
        public bool Manned, Skipping;
        // The way the stick has last clearly pointed and since when, and the way it pointed when a pass went off, until it moves (see Point).
        public System.Numerics.Vector2 Aim, Handed;
        public int AimTick;
        // Whom he took over when, and where the stick pointed then. Lets: for how many ticks he has pointed clear of a pass (see Intent.cs).
        public System.Numerics.Vector2 TakenStick;
        public int TakenAt = -1000, FollowedAt = -1000, Lets;
        // The players pressing and covering, and until when the player keeps a selection he made himself.
        public int Chaser, Cover, ManualUntil;
        // Since when the presser has been within reach of the man on the ball, or -1, and who that is.
        public int Engaged = -1, EngagedWith = -1;
        // Which way and how fast the defenders take the man on the ball to be running: they see a change of it only after a moment.
        public System.Numerics.Vector2 Seen, SeenAt;
        public int SeenOf = -1;
        // How far they are still taken in by his feint, from 0 to 1.
        public float Sold;
        // Who is to play the ball on at once, because the man who passes to him has seen the third man, or -1.
        public int Relay = -1;
        // Ticks before which no new run or overlap is planned.
        public int NextRun, NextOverlap;
        public int GiveGoFrom = -1, GiveGoUntil;
        // The team-mate called to press, until when, and until when the keeper is called out.
        public int Pressing = -1, PressUntil = -1, CalledOut = -1;
        // What it has been told to do (see Coaching.cs).
        public int Mentality, TrapUntil = -1, HuntUntil = -1;
        public Call Plan;
        public bool Swapped, Joined;
        // The formation it plays now, the changes that wait for the ball to be out of play, how many have been made and who has gone off, by shirt number.
        public Shape Shape;
        public (int Id, int Bench)[] Waiting = [];
        public int Changes;
        public uint Gone;
    }

    public sealed partial class Match
    {
        public Player[] Players = new Player[22];
        public Stats[] Teams =
        {
            new Stats(),
            new Stats()
        };
        public int[] Selected =
        {
            9,
            20
        };
        // Who plays where. A person's team starts with its club's plan, like the computer's.
        readonly (Lineup Home, Lineup Away) lineups;
        public Lineup Lineup(int team) => team == 0 ? lineups.Home : lineups.Away;
        TeamState[] sides = { new TeamState(), new TeamState() };
        Command[] orders = new Command[22];
        bool Human(Player p) => sides[p.Team].Manned && p.Id == Selected[p.Team];
        // Whose turn comes first when everybody acts in the same tick: the side that had the ball last, and never the home side for being the first on the team sheet.
        // Somebody has to be first, and a side that always were would win every close thing. The tests swap the sides and ask for the same match (see Fairness).
        int First => Last / 11;
        static int InTurn(int first, int k) => (first * 11 + k) % 22;
        readonly int half;
        readonly bool knockout;
        // CPU difficulty per team: 0 Beginner, 1 Amateur, 2 Professional (baseline), 3 World Class.
        // A level is how well a side understands football: which team-mates a man sees, how well he judges whether a pass gets through, where he stands
        // without the ball and what he dares. How fast he reacts, runs and kicks is the same on all of them.
        public int[] Level = { 2, 2 };
        // How much a level counts for where it acts by degrees.
        static readonly float[] Grades = { .3f, 1, 2, 3.6f };
        float Grade(int team) => Grades[Level[team]];
        uint seed;
        public int Tick, Period, Clock, Added, Last, Receiver = -1;
        public int Direction(int team) => (team + Period) % 2 == 0 ? 1 : -1;
        public Ball Ball;
        public Phase State;
        public int Remaining => Duration + Added - Clock;

        int Duration => Period < 2 ? half : half / 3;
        public float Minute => (Period < 2 ? 45 * Period : 90 + 15 * (Period - 2)) + Clock * 45f / half;

        // The side ahead on goals, then on penalties, or -1.
        public int Winner
        {
            get
            {
                int lead = Teams[0].Goals - Teams[1].Goals;
                if (lead == 0) lead = Teams[0].Penalties - Teams[1].Penalties;
                return lead > 0 ? 0 : lead < 0 ? 1 : -1;
            }
        }
        public int ScoringTeam => 1 - conceding;
        public bool Advantage => advantageEnd > Tick;
        public bool OwnGoal => State == Phase.Goal && Last / 11 == conceding;
        public string IntervalTitle => Period switch { 1 => "Extra time", 2 => "Extra time, half time", _ => "Half time" };
        int advantageEnd, advantageTeam, foulBy;
        V foulSpot;
        Phase restartKind;
        int conceding;
        bool through, setPiece;
        // offside: who was in an offside position when a man of his own side last played the ball, one bit for each. He may not touch it before somebody else has played it.
        int pause, passer = -1, shooter = -1, offside = 0;
        // Who has just taken a dead ball, or -1. Laws 8, 10 and 13 to 17: he may not touch it again until it has touched somebody else.
        int spent = -1;
        // The team that had the ball last, and since when.
        int holders, turnover = -10000;
        // For a few seconds after winning the ball a team breaks forward, and after losing it high up a team hunts to win it back.
        bool Breaking(int team) => holders == team && Tick - turnover < (sides[team].Plan switch { Call.Counter => 1200, Call.Possession => 300, _ => 840 }) && Ball.P.X * Direction(team) < 25;
        // The world class go for the ball wherever it is but in front of their own goal. Those below them do so only for a while after they have lost it, and beginners never. Metres from the middle.
        const float Hunts = -12;
        bool Hunting(int team) => holders != team && (InForce(team, Call.Hunt) || sides[team].Plan == Call.Pressure && Ball.P.X * Direction(team) > -10
            || Level[team] == 3 && Ball.P.X * Direction(team) > Hunts
            || Level[team] > 0 && Tick - turnover < (420 + 60 * Grade(team)) * (sides[team].Plan == Call.Counter ? .5f : 1) && Ball.P.X * Direction(team) > -5);
        // The tick of the latest shot strike and the team that took it (for keepers and statistics).
        int shotTick = -1000;
        public int ShotTick => shotTick;
        // Who gets the goal when his shot goes in off somebody.
        int striker = -1;
        // A reaction (shooter) can be to any loose ball. Only a live attempt on goal can earn one save.
        bool onFrame;
        // Nobody may interfere with a keeper letting go of the ball: opponents cannot touch it before this tick.
        int released = -1000;

        float Rand()
        {
            if (steady) return .5f;
            // PCG RXS-M-XS. The scrambling keeps matches of neighbouring seeds from running alike.
            unchecked
            {
                seed = seed * 747796405 + 2891336453;
                uint x = (seed >> (int)(seed >> 28) + 4 ^ seed) * 277803737;
                return ((x >> 22 ^ x) >> 8) / 16777216f;
            }
        }

        // Every physical contact with the ball (boot, head, hands) as it happens: tests and the presentation
        // use it to check and to synchronise contact. Not part of the simulation state.
        public event Action<ContactEvent>? Contacted;
        // Goals, cards and the like, for sound and pictures. Not part of the simulation state either.
        public event Action<Incident>? Happened;
        void Tell(Moment kind, int player = -1, int other = -1) => Happened?.Invoke(new Incident(Tick, kind, player, other));
        // Ordinary men on both sides, for tests and trials.
        public Match(uint seed = 1, Shape a = 0, Shape b = 0, int halfSeconds = 240, bool knockout = true)
            : this(seed, FootballSim.Lineup.Plain(0, a), FootballSim.Lineup.Plain(1, b), halfSeconds, knockout) { }

        public Match(uint seed, Lineup home, Lineup away, int halfSeconds = 240, bool knockout = true)
        {
            this.seed = seed;
            half = halfSeconds * 120;
            this.knockout = knockout;
            lineups = (home, away);
            for (int i = 0; i < 22; i++)
            {
                var side = Lineup(i / 11);
                Players[i] = new Player { Id = i, Spot = i % 11 };
                Enter(Players[i], side.Players[i % 11], side.Position(i % 11), side.Roles[i % 11]);
            }
            for (int t = 0; t < 2; t++) (sides[t].Plan, sides[t].Shape) = (Lineup(t).Plan, Lineup(t).Shape);

            Kickoff();
        }

        V Slot(Player p)
        {
            var place = Positions.Of(sides[p.Team].Shape)[p.Spot];
            return new V(place.X, place.Y);
        }

        // Formation row: 0 defence, 1 midfield, 2 attack.
        int Row(Player p) => p.Keeper ? -1 : Station(p).X < -7 ? 0 : Station(p).X > 7 ? 2 : 1;

        public void Step(Command? home = null, Command? away = null)
        {
            if (State == Phase.Finished) return;
            Tick++;
            RollOn();
            sides[0].Manned = home.HasValue;
            sides[1].Manned = away.HasValue;
            Point(0, home);
            Point(1, away);
            HearSkips(home, away);
            Hear(0, home ?? default);
            Hear(1, away ?? default);
            if (State is Phase.KickOff or Phase.Throw or Phase.GoalKick or Phase.Corner or Phase.FreeKick or Phase.Interval) for (int t = 0; t < 2; t++) Substitute(t);
            if (Practice && (Drill(home?.Skip ?? false, home?.Practice ?? PracticeAction.None) || State == Phase.Goal)) return;
            if (State is Phase.Shootout or Phase.Penalty) { Penalty(home, away); return; }
            // The clock stops for the interval and while a goal is celebrated and replayed.
            if (State == Phase.Interval) { Rest(); return; }
            if (State == Phase.Goal) { Celebrate(); return; }
            if (TimeIsUp()) { EndPeriod(); return; }
            // Law 8: a half begins when the ball is kicked, and not when they stand ready.
            if ((Clock > 0 || !Dead) && !Practice) Clock++;
            if (State != Phase.Play) { Resume(home, away); return; }

            // A restart is over once its taker no longer has the ball.
            if (setPiece && Carrier < 0) setPiece = false;
            Teams[Last / 11].Possession++;
            if (Carrier >= 0 && Carrier / 11 != holders) (holders, turnover) = (Carrier / 11, Tick);
            int first = First;
            Watch(0);
            Watch(1);
            if (Tick % 10 == 0 || pause == 0) PlanTeams();
            else
                for (int i = 0; i < 22; i++) Players[i].Target += Players[i].Drift;
            // Whoever reads a pass sets out on the tick he has read it, not with the next plan.
            if (Carrier < 0 && Receiver >= 0 && Tick - Players[Last].LastAction == Reading) StepIn(1 - Receiver / 11);

            Direct(ref home, ref away);
            Switch(0, home);
            Switch(1, away);
            for (int k = 0; k < 22; k++)
                if (Players[InTurn(first, k)] is { SentOff: false } p) Play(p, home, away);

            Separate();
            if (CallBack(Last / 11 != advantageTeam)) return;
            if (Foul() || !ResolveTouches()) return;
            MoveBall();
            if (State == Phase.Play) CheckLines();
        }

        // Both teams think. Between two plans a target that moves steadily moves on, so that nobody runs in jerks.
        void PlanTeams()
        {
            Span<V> before = stackalloc V[22];
            for (int i = 0; i < 22; i++) before[i] = Players[i].Target;
            int first = First;
            Think(first);
            Think(1 - first);
            pause = -1;
            for (int i = 0; i < 22; i++)
            {
                var p = Players[i];
                V step = p.Target == before[i] ? default : p.Target - p.Planned;
                // A new idea is a jump, not movement.
                p.Drift = (step - p.Shift).LengthSquared() < .04f ? step / 10 : default;
                p.Shift = step;
                p.Planned = p.Target;
            }
        }

        void Switch(int team, Command? input)
        {
            if (input?.Action != Act.Switch) return;
            // In possession the switch button calls a team-mate's run instead of changing player.
            V look = input.Value.Look;
            if (RunsUp && team == Last / 11) return;
            if (Carrier >= 0 && Carrier == Selected[team] && Players[Carrier].Team == team)
            {
                CallRun(team);
                return;
            }
            if (look != default) Select(team, SwitchTowards(team, look));
            else if (!Crossed(team)) Select(team, NextSwitch(team));
            (sides[team].ManualUntil, sides[team].FollowedAt) = (Tick + 240, -1000);
        }

        // The order a player follows this tick: the controller's for the selected player, otherwise the CPU's.
        Command Order(Player p, Command? input, bool human)
        {
            var order = input ?? Bot(p);
            if (order.Action == Act.Switch) order.Action = Act.None;
            if (human) order = Defend(p, order);
            else if (p.Id == sides[p.Team].Pressing && Tick <= sides[p.Team].PressUntil) order = Close(p, order);
            if (!human && p.WallUntil > Tick) order = default;
            // A pass pressed before the ball arrives stays pending for a one-touch strike, until its own time is up.
            if (human && order.Action == Act.None && p.IntentUntil >= Tick)
            {
                (order.Action, order.Power, order.Style, order.GiveGo, order.Assist) = (p.Intent.Action, p.Intent.Power, p.Intent.Style, p.Intent.GiveGo, p.Intent.Assist);
            }
            return order;
        }

        // One player's tick: carry on with a slide, strike or hold, start a new action, or run.
        void Play(Player p, Command? home, Command? away)
        {
            // The wall belongs to the team plan until the free kick has been struck.
            bool human = Human(p) && !(Shooting && p.Team != Last / 11) && !(Overdue && p.Id == Carrier);
            var order = orders[p.Id] = Order(p, human ? (p.Team == 0 ? home : away) : null, human);

            // On a side that a person steers it is up to him.
            if (p.Slide > 0 && ((p.Team == 0 ? home : away) != null ? order.Action == Act.Slide : p.KickResult == 0 && Dist(p.P, Ball.P) > 2)) GetUp(p);
            if (p.Slide > 0) { SlideStep(p); return; }
            if (p.Grounded(Tick)) { Lie(p); return; }
            if (p.Kicking(Tick)) { KickMotion(p, order); return; }
            if (p.KickKind != Kick.None && Tick > p.KickStrike) p.KickKind = Kick.None;
            if (p.Tricking(Tick) && !(human && CutsShort(p, order))) { TrickMotion(p); return; }
            if (order.Trick == Trick.Knock) KnockOn(p, order.Look);
            else if (order.Trick != Trick.None && StartTrick(p, order)) return;
            if (p.Holding && p.Id == Carrier) { HoldStep(p, order, human); return; }
            if (RunsUp && p.Id == Carrier) { TakeSetPiece(p, order, human); return; }
            if (p.Keeper && p.Cooldown <= 0) KeeperReact(p);
            if (p.Slide > 0) { SlideStep(p); return; }

            if (order.Action is >= Act.Pass and <= Act.Shoot)
                RequestKick(p, order, human);
            else if (order.Action is Act.Tackle or Act.Slide && !p.Keeper && Carrier != p.Id)
                StartTackle(p, order);
            if (p.Slide > 0 || p.Kicking(Tick)) return;

            // At a kick-off he waits over the ball.
            if (setPiece && p.Id == Carrier) { order.Move = default; order.Sprint = false; }
            // The step or two before a tackle lead to where the ball will be, round the other man if he is in the way.
            if (p.LungeTick > Tick)
            {
                V chase = Unit((Carrier >= 0 && Hidden(p, Players[Carrier]) ? Around(p, Players[Carrier]) + Players[Carrier].Velocity * .15f : Ball.After(p.LungeTick + Lunge - Tick).P) - p.P);
                order.Move = human && Len(order.Move) > .2f ? Unit(order.Move * .7f + chase * .3f) : chase;
                // Nobody sets a foot down for the ball at full tilt into another man: he shortens his last steps.
                (order.Sprint, order.Jockey) = (Carrier < 0 || Len(p.Velocity - Players[Carrier].Velocity) < 3.5f, false);
            }
            else if (p.LungeTick > Tick - 14 && p.LungeTick > 0) order.Move *= .3f;
            if (p.Id == Carrier && !p.Holding && !setPiece)
            {
                bool halts = Len(order.Move) < .1f;
                order.Move = Gather(p, order.Move, p.IntentUntil >= Tick, order.Sprint);
                // He runs to a ball that is too far ahead for what he means to do with it.
                if ((p.IntentUntil >= Tick || halts) && Dist(p.P, Ball.P) > (halts ? 1.1f : .85f)) (order.Sprint, order.Jockey) = (true, false);
            }
            if (human && Carrier < 0 && !setPiece) order = Receiver == p.Id ? Meet(p, order) : Hunt(p, order);
            else if (human && Carrier != p.Id && Carrier / 11 != p.Team) order = TakeOver(p, order);
            if (human && !setPiece) Settle(p, ref order);
            p.Move(order, Ball.P, p.Id == Carrier);
            if (order.Jockey && p.Id == Carrier && !setPiece) TurnAway(p, order.Move);
            // Sprint without a direction stops the ball dead and turns him to the goal.
            else if (human && order.Sprint && order.Move == default && p.Id == Carrier && !setPiece) FaceTowards(p, new V(Direction(p.Team) * End, 0) - p.P, 7);
            StandOff(p);
            if (p.Rushing) Teams[p.Team].RushTicks++;
        }

        // While the ball is within reach he goes exactly where he wants, and his next touch takes it there. A longer touch he has to run down first: his legs go to it, but
        // the stick keeps a say, and whoever points away from a ball that is well ahead of him leaves it. Once he has asked for a kick the stick only says where that goes, and
        // he runs to the ball to play it.
        const int Leaves = 90;
        // How much faster than the ball he goes after it then, in m/s.
        const float Fetches = 3;
        // From this distance on he does: a boot still gets to a ball that is nearer, in metres.
        const float Lunges = 1.02f;
        V Gather(Player p, V move, bool kicks, bool sprint)
        {
            V toBall = Ball.P + (Ball.Velocity - p.Velocity) * .1f - p.P;
            float gap = Len(toBall), wish = Len(move);
            if (gap <= Leg) return move;
            if (kicks && gap > Stretched) return toBall / gap;
            bool away = wish > .3f && V.Dot(move, toBall) < 0;
            // One that he has pushed on for somebody to run after, or has not had at his feet for a while, he may leave.
            if (away && gap > 1.8f && (p.TouchKind == 2 || Tick - p.TouchTick > Leaves)) return move;
            // In a sharp turn it is still rolling the old way, and he cannot turn with a ball that he does not have. So he goes after it, faster than it rolls, and does so in full while
            // it is still within a stretched leg. If he only did beyond that, the two wishes would balance just out of reach, and he would follow it for seconds.
            if (away) return Lerp(move, Limit((Ball.Velocity + toBall / gap * Fetches) / p.WithBall(sprint, false, false), 1), Math.Clamp((gap - Lunges) / (Stretched - .02f - Lunges), 0, 1));
            if (gap <= Stretched) return move;
            float w = Math.Clamp((gap - Stretched) / .6f, 0, .7f), pace = Max(wish, .8f);
            return Limit(move * (1 - w) + toBall / gap * (w * pace), 1);
        }

        // Timed events that fall on this tick: boot-ball contact and standing-tackle lunges.
        // Returns whether play goes on.
        bool ResolveTouches()
        {
            int first = First;
            // Of a kick and a tackle that arrive in the same tick the kick is first: the ball is gone before the other boot is through.
            for (int k = 0; k < 22; k++)
            {
                var p = Players[InTurn(first, k)];
                if (p.SentOff || p.KickKind == Kick.None || p.KickStrike != Tick) continue;
                Strike(p);
                if (State != Phase.Play) return false;
            }
            for (int k = 0; k < 22; k++)
            {
                var p = Players[InTurn(first, k)];
                if (p.SentOff) continue;
                if (p.LungeTick > 0 && Tick >= p.LungeTick && Tick <= p.LungeTick + Lunge - Committed) p.LungeAt = Expects(p, p.LungeTick + Lunge - Tick).P;
                if (p.LungeTick > 0 && p.LungeTick + Lunge == Tick) ResolveLunge(p);
                if (State != Phase.Play) return false;
            }
            return true;
        }

        void MoveBall()
        {
            if (Carrier < 0)
            {
                Ball.Step();
                Loose();
                return;
            }
            var c = Players[Carrier];
            if (c.Holding) HoldBall(c);
            else if (c.Kicking(Tick) && !setPiece) Ball.Step();
            else if (c.Tricking(Tick)) TrickBall(c);
            else if (setPiece) { Ball.Top = 0; Ball.Velocity = default; Ball.Lift = 0; Ball.H = R; }
            else Dribble(c, orders[c.Id]);
        }

        // Goals, goal kicks, corners and throw-ins.
        void CheckLines()
        {
            // A ball held in a keeper's hands or a thrower's hands is never out of play.
            if (Carrier >= 0 && Players[Carrier].Holding)
            {
                var h = Players[Carrier];
                // A keeper with his heels over the line steps back out from there.
                float over = Sign(h.P.X), back = Max(0, h.Velocity.X * over) + 3;
                if (h.Keeper && Abs(h.P.X) > End - .5f) h.P.X = over * Max(End - .5f, Abs(h.P.X) - back * Dt);
                return;
            }
            // On the practice pitch only a goal counts. What is out is out, and the next ball comes soon.
            if (Practice && !(Abs(Ball.P.X) > End + R && Ball.InMouth)) return;
            float end = Sign(Ball.P.X), side = Sign(Ball.P.Y);
            if (Abs(Ball.P.X) > End + R)
            {
                int attacking = Direction(0) == end ? 0 : 1;
                if (Ball.InMouth)
                {
                    Carrier = -1;
                    Score(attacking);
                }
                else if (Last / 11 == attacking)
                {
                    if (attacking == advantageTeam && CallBack(true)) return;
                    if (striker == Last) Tell(Moment.Miss, striker);
                    // From the corner of the six-yard box on the side where it went out.
                    Restart(Phase.GoalKick, 1 - attacking, new V(47 * end, Ball.P.Y > 0 ? 5 : -5));
                }
                else
                    // Inside the quarter circle.
                    Restart(Phase.Corner, attacking, new V((End - .45f) * end, Ball.P.Y > 0 ? Side - .45f : .45f - Side));
            }
            else if (Abs(Ball.P.Y) > Side + R && !(Last / 11 == advantageTeam && CallBack(true)))
                Restart(Phase.Throw, 1 - Last / 11, new V(Ball.P.X, side * 34));
        }

        void Score(int team)
        {
            // A delivery from a restart that scores untouched was also a shot.
            // Use the restart spot for distance and xG. A block ends this case.
            if (spent >= 0 && spent == passer && spent == Last && spent / 11 == team)
            {
                var taker = Players[spent];
                RecordAttempt(taker, Kick.Shot, taker.Rate(Stat.FreeKicks), spot);
                Teams[team].ShotsOnTarget++;
            }
            Teams[team].Goals++;
            conceding = 1 - team;
            if (striker >= 0 && striker / 11 == team && Players[Last].Contact is Touch.Save or Touch.Block) Last = striker;
            State = Phase.Goal;
            pause = GoalBreak;
            Tell(Moment.Goal, Last);
        }

        public static bool InBox(V spot, int attack) => spot.X * attack >= 36 && Abs(spot.Y) <= 20.16f;
        bool Hands(Player p) => p.Keeper && p.P.X * Direction(p.Team) < -36 && Abs(p.P.Y) < 20.16f;

    }

    public enum Moment : byte { KickOff, Goal, Save, Miss, Foul, Yellow, Red, Penalty, Offside, Corner, HalfTime, FullTime, Change }

    // Something worth telling the audience: who did it and, for a foul, who suffered it. A change: who came on, and the number that went off.
    public readonly record struct Incident(int Tick, Moment Kind, int Player, int Other);

    public readonly struct ContactEvent
    {
        public readonly int Tick, Player, Foot;
        public readonly Kick Kind;
        public readonly bool Save;
        public readonly V Point, Ball, Face, Direction;
        public readonly float PointHeight, BallHeight;
        public ContactEvent(int tick, int player, Kick kind, bool save, V point, float pointHeight, V ball, float ballHeight, V face, V direction, int foot)
        {
            Tick = tick; Player = player; Kind = kind; Save = save; Point = point; PointHeight = pointHeight;
            Ball = ball; BallHeight = ballHeight; Face = face; Direction = direction; Foot = foot;
        }
        public float Gap => DetMath.Sqrt(V.DistanceSquared(Point, Ball) + (PointHeight - BallHeight) * (PointHeight - BallHeight));
    }
}
