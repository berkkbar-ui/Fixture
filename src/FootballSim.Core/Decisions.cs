using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    // What each CPU player does with and around the ball.
    public sealed partial class Match
    {
        // Receives one line per CPU decision and missed kick, for debugging (see tools/Lab).
        public Action<string>? Log;

        Command Bot(Player p)
        {
            V delta = p.Target - p.P;
            bool attack = PossessionTeam == p.Team, chasing = p.Id == sides[p.Team].Chaser;
            bool hurry = chasing && !attack || p.Keeper || p.RunUntil > Tick || !attack && InForce(p.Team, Call.Trap) && Row(p) == 0 || p.Haste;
            // Forward with the attack he goes quickly, everywhere else he takes his time, most of all when the others have the ball in front of the block.
            // Once his side has the ball in the other half nobody strolls: whoever arrives late there is no help to it.
            float soon = !attack ? (Row(p) == 0 ? 2.6f : 4.6f) - 1.4f * p.Is(Stat.Marking) : delta.X * Direction(p.Team) > 0 && Ball.P.X * Direction(p.Team) > -10 ? 1.2f : 3;
            var c = hurry ? Go(p, delta, p.Drift / Dt, true, p.Keeper ? 6 : 4)
                : attack && Ball.P.X * Direction(p.Team) > 0 ? Go(p, delta, p.Drift / Dt, false, 4) : Drift(p, delta, p.Drift / Dt, soon);
            // A keeper who watches a shot goes across in small steps, always ready to push off. Nobody dives out of a sprint.
            if (p.Keeper && shooter >= 0 && !p.Rushing) (c.Sprint, c.Jockey) = (false, true);
            if (p.Id == Carrier) return Carry(p, c);
            // Until the dead ball is struck nobody presses: they hold the ten yards and their places.
            if (setPiece) return c;
            bool pending = p.IntentUntil >= Tick;
            // Ball chasers and receivers run to the earliest point where they can meet the ball.
            if (Carrier < 0 && !p.Keeper && (p.Id == Receiver || chasing && (Receiver < 0 || Receiver / 11 != p.Team)) && p.Cooldown <= 0)
            {
                // A through ball is run onto: the receiver keeps going and meets it ahead of him, not by coming back.
                V meet = Intercept(p, out float when, p.Id == Receiver && through && attack ? Direction(p.Team) : 0);
                V to = meet - p.P;
                c = Go(p, to, default, Len(to) > 2.5f || when > .6f || !attack, 16);
                if (!pending && !attack && !ClearBox(p, ref c) && Reaches(p)) c.Action = Act.Tackle;
                if (!pending && (!attack || p.Id != Receiver)) return !attack && c.Action == Act.None ? ChaseDown(p, c) : c;
            }
            if (pending)
            {
                var order = p.Intent;
                order.Move = c.Move;
                return order;
            }
            if (p.Keeper) return c;
            if (attack) return Carrier < 0 && Receiver == p.Id ? MeetCross(p, c) : c;
            if (Carrier >= 0) return p.Cooldown <= 0 && p.Slide == 0 ? Challenge(p, c, Players[Carrier]) : c;
            if (ClearBox(p, ref c)) return c;
            if (p.Cooldown <= 0 && p.Slide == 0 && Reaches(p)) c.Action = Act.Tackle;
            return c;
        }

        // A pass that is about to go by just out of his stride: he throws a leg out at it. That is a lunge like any other, with the same reach and the same
        // price if it misses.
        bool Reaches(Player p)
        {
            if (passer < 0 || passer / 11 == p.Team || Ball.H > .5f || Tick - p.LungeTick < 60 || Dist(Ball.P, p.P) > 4 || Tick - Players[Last].LastAction < Reading - Lunge) return false;
            var b = Ball.After(Lunge);
            V to = b.P - p.P - p.Velocity * (Lunge * Dt);
            float far = Len(to);
            // Nearer than that he takes it in his stride, and while it still comes towards him he waits.
            return far > .65f && far < Boot + Dares(p.Team) && b.H < .5f && V.Dot(to, p.Face) > .3f * far && V.Dot(b.Velocity - p.Velocity, to) > -1
                && Rand() < .1f + .12f * Grade(p.Team);
        }

        // How much further out he throws a leg at a pass than it is comfortable, in metres: whoever reads the game goes for the ones he only just gets.
        float Dares(int team) => Level[team] switch { 0 => -.45f, 1 => -.35f, _ => -.25f };

        // A high ball coming down in his own box is headed away, by whoever can get to it. A low one is struck away first time by
        // the nearest when an opponent is there too.
        bool ClearBox(Player p, ref Command c)
        {
            bool high = Ball.H > .5f || Ball.Lift > 1;
            if (p.Cooldown > 0 || p.Slide > 0 || !high && Len(Ball.Velocity) < 8 || Tick - Players[Last].LastAction < Reflex) return false;
            int dir = Direction(p.Team);
            if (Dist(Ball.P + Ball.Velocity * .3f, p.P) > 4.5f) return false;
            var arrive = Ball.After(high ? 36 : 22);
            float space = Space(p.Team, arrive.P);
            if (!InBox(arrive.P, -dir) || (high ? arrive.H is < 1 or > 4 : space > 2.2f) || Dist(arrive.P, p.P) > (high ? 3 : Min(1.8f, Space(1 - p.Team, arrive.P) + .01f))) return false;
            c.Action = Act.Loft;
            p.PlanTarget = -1;
            // Away from the middle, back towards the side it came from unless that is where the danger is. Pressed beside his goal and with his
            // back to the pitch he can only put it behind.
            float side = p.P.Y >= 0 ? 1 : -1;
            bool behind = space < 2.2f && p.Face.X * dir < -.1f && Abs(arrive.P.Y) > Post + 1 && arrive.P.X * dir < -End + 12;
            p.PlanDest = behind ? new V(-dir * (End + 9), p.P.Y + side * 5) : p.P + new V(dir * 20, side * 11);
            p.PlanAct = Act.Loft;
            p.PlanPower = .7f;
            return true;
        }

        // Keep up with a place in the team without hurry: walk when it is near, jog when it is further, run when it is far. soon: how many seconds he takes
        // over the way there. Nobody shuffles about for half a metre.
        static Command Drift(Player p, V way, V flow, float soon)
        {
            float far = Len(way);
            V go = Limit(flow, 1.2f) + way / soon * Math.Clamp((far - .4f) / .8f, 0, 1);
            float speed = Len(go);
            if (speed < .5f) go = default;
            return new Command { Move = Limit(go, p.Pace) / p.Pace, Sprint = true };
        }

        // Run to a point, which may be moving, and stop on it: he closes on it at a speed he can still brake from in the distance
        // left. Going for the ball he brakes late. Without hurry a player jogs, and opens up to a sprint as the way gets longer.
        static Command Go(Player p, V way, V flow, bool hurry, float brake = 4)
        {
            float far = Len(way), most = hurry ? p.Pace : Jog + (p.Pace - Jog) * Math.Clamp((far - 4) / 3, 0, 1);
            V close = far < .02f ? default : way / far * Min(brake * far, Sqrt(1.6f * Studs * far));
            return new Command { Move = Limit(flow + close, most) / p.Pace, Sprint = true };
        }

        // A ball in the air is attacked in the box and headed on when an opponent is there too. With time, it is brought down.
        Command MeetCross(Player p, Command c)
        {
            if (p.Cooldown > 0 || p.Kicking(Tick) || Ball.H <= .5f && Ball.Lift <= 1) return c;
            if (Dist(Ball.P + Ball.Velocity * .25f, p.P) > 4.5f) return c;
            var arrive = Ball.After(30);
            if (Dist(arrive.P, p.P) >= 3.2f || arrive.H <= .4f) return c;
            // Headed at goal from no further than the penalty spot or so: beyond it a header has neither pace nor aim.
            if (Quality(End - arrive.P.X * Direction(p.Team), Abs(arrive.P.Y), 1) > .27f)
            {
                c.Action = Act.Shoot;
                p.PlanPower = Rand();
                return c;
            }
            if (Space(p.Team, arrive.P) > 1.6f) return c;
            c.Action = Act.Pass;
            p.PlanPower = Reaching(8, false);
            p.PlanTarget = Choose(p, new V(Direction(p.Team), 0), false);
            if (p.PlanTarget >= 0) p.PlanDest = Players[p.PlanTarget].P;
            return c;
        }

        // The presser jockeys at arm's length while the carrier runs and goes in when his chances are good. Whoever only stands there he does not wait for.
        Command Challenge(Player p, Command c, Player carrier)
        {
            const float soon = Lunge * Dt;
            float toBall = Dist(p.P, Ball.P);
            bool chasing = p.Id == sides[p.Team].Chaser;
            // He stands off side-on while the carrier is slow or comes straight at him; from one who is running past him he turns and runs.
            float pace = Len(carrier.Velocity), standing = Standing(carrier);
            if (chasing && standing < .5f && Dist(p.P, carrier.P) < 3.2f && (pace < 3.8f || pace < 6.5f && V.Dot(carrier.Velocity, Unit(p.P - carrier.P)) > .85f * pace))
            {
                c.Jockey = true;
                c.Sprint = false;
            }
            // Taken in by a feint he has his weight on the wrong foot: he goes along with it, and cannot go in before he has seen through it.
            float sold = chasing ? sides[p.Team].Sold : 0;
            if (sold > .1f)
            {
                c.Move = Lerp(c.Move, Unit(sides[p.Team].Seen), sold);
                if (sold > .2f) return c;
            }
            // Whoever has just seen his own man lose the ball needs a moment to go from attack to defence.
            if (Tick - turnover < 2 * Awareness) return c;
            V bp = Ball.P + Ball.Velocity * soon;
            float exposed = Dist(bp, carrier.P + carrier.Velocity * soon);
            // From behind in his own box he stays on his feet: a mistimed tackle there is a penalty.
            if (InBox(carrier.P, Direction(carrier.Team)) && V.Dot(p.Face, carrier.Face) > .1f) return c;
            // The long backswing of a power shot leaves the ball to whoever sees it in time and is close enough.
            if (SeesKick(p, carrier) && carrier.KickKind == Kick.Shot && carrier.KickStyle == Style.Power && toBall < 3.5f)
            {
                (c.Move, c.Jockey, c.Sprint) = (Unit(bp - p.P), false, true);
                if (Dist(p.P + p.Velocity * soon, bp) < 1.15f && carrier.KickStrike - Tick > Lunge) (c.Action, c.Sprint) = (Act.Tackle, false);
                return c;
            }
            if ((chasing || p.Id == sides[p.Team].Cover) && GoesIn(p, carrier, Dist(p.P + p.Velocity * soon, bp), exposed, standing))
            {
                c.Action = Act.Tackle;
                c.Sprint = false;
                return c;
            }
            if (Smothers(p, carrier, out V across) && Rand() < .28f + .10f * Grade(p.Team) + .25f * p.Is(Stat.Aggression)) return Lunging(p, c, across);
            // Last-ditch slide: only when the boot will reach the ball's predicted position before the carrier's next touch.
            if (Len(p.Velocity) > 3.6f && toBall is > 1.6f and < 6f && exposed > 0.58f && Slide(p, out V aim, out _))
            {
                bool danger = carrier.P.X * Direction(carrier.Team) > 15 || V.Dot(carrier.P - p.P, new V(-Direction(p.Team), 0)) > 0;
                if (danger && Rand() < .1f + .03f * Grade(p.Team) + .03f * p.Is(Stat.Aggression)) return Lunging(p, c, aim);
            }
            return c;
        }

        // Whether he puts his foot in at this tick, when the ball will be so far from him and so far from its carrier (exposed), who stands more or less (0 to 1).
        bool GoesIn(Player p, Player carrier, float far, float exposed, float standing)
        {
            // One who runs past him is out of reach in a moment: he goes in at once, with a longer step.
            bool past = Across(carrier) > 3.5f && V.Dot(p.P - carrier.P, sides[p.Team].Seen) > 0 || Len(carrier.Velocity) > 4.5f && V.Dot(p.P - carrier.P, Unit(carrier.Velocity)) < 1.4f && Abs(Cross2(p.P - carrier.P, Unit(carrier.Velocity))) > .53f;
            if (far >= (past ? 2.1f : 1.25f)) return false;
            StepIn(p, out bool reached);
            if (!reached) return false;
            // The better his chances the sooner, and the longer he has waited the less he asks for. Twice to eight times a second he makes up his mind.
            // Somebody who stands and hides the ball gives him no better chance by being waited for: he pokes at it round the body.
            float bored = Impatience(p.Team), ask = .75f - .4f * Max(standing, .4f * bored) - .15f * standing * (bored + carrier.Shield);
            // Face to face with somebody who keeps the ball close he bides his time and gives ground, until a touch runs too far.
            ask += .30f * Math.Clamp(.3f + V.Dot(Unit(p.P - carrier.P), Unit(carrier.Velocity)), 0, 1) * (1 - standing) * Math.Clamp((.8f - exposed) / .3f, 0, 1);
            if (Duel(p, carrier) <= ask) return false;
            float rate = (.008f + .003f * Grade(p.Team)) * (1 + 1.4f * p.Is(Stat.Aggression));
            // Within shooting range nobody can wait for the swing, because it is over before he has seen it: he goes in on the guess that a shot is coming.
            if (carrier.P.X * Direction(carrier.Team) > 25) rate *= 6;
            // That somebody stands shows only after a moment: he may just have taken the ball.
            float still = standing * (.15f + .85f * bored);
            if (still > 0) rate = Max(rate, still * (.015f + .011f * Grade(p.Team) * Grade(p.Team)) * (1 + .9f * p.Is(Stat.Aggression)));
            rate *= exposed > .7f ? 6 : past ? 90 : 1;
            // A leg that finds the other man's instead of the ball is a free kick. He knows it, and mostly he leaves it.
            if (still < .5f && Reckons(p, carrier) > Trip && Duel(p, carrier) < Clean) rate *= .5f * (1 + .7f * p.Is(Stat.Aggression));
            return Rand() < rate;
        }

        // Ticks that the computer's players need to react to what somebody does: 0.22 s, on every level.
        const int Awareness = 26;

        // Whether a defender has had the time to see that the other one is about to kick.
        bool SeesKick(Player p, Player carrier) => carrier.Kicking(Tick) && Tick - carrier.SwingStart >= Awareness - 4 * p.Is(Stat.Reactions);

        // Where he thinks the ball will go. The body of the kicker deceives a beginner by up to 23 degrees and the best by up to 11.
        V ReadKick(Player p, Player carrier) => Rotate(carrier.KickDir, carrier.KickFeint * (.42f - .06f * Grade(p.Team)));

        // Throwing himself in front of a shot or a cross: his boot must cross the line of the ball just as it comes past.
        bool Smothers(Player p, Player carrier, out V aim)
        {
            aim = default;
            if (!SeesKick(p, carrier) || carrier.KickKind is not (Kick.Shot or Kick.Cross) || carrier.P.X * Direction(carrier.Team) < 25) return false;
            V to = Ball.P + ReadKick(p, carrier) * 1.6f - p.P;
            float t = (carrier.KickStrike - Tick + 9) * Dt, v0 = Max(Len(p.Velocity) * 1.1f, 7);
            aim = Unit(to);
            return V.Dot(aim, p.Face) > .3f && Abs(Len(to) - .92f - v0 * (1 - Exp(-1.1f * t)) / 1.1f) < .4f;
        }

        // Two men run for a loose ball. Whoever cannot be sure of being first on foot, and is with an outstretched leg, throws himself at it.
        Command ChaseDown(Player p, Command c)
        {
            if (Len(p.Velocity) <= 4.5f || Ball.H >= .4f || Dist(p.P, Ball.P) is < 1.6f or > 6 || sides[1 - p.Team].Chaser < 0 || !Slide(p, out V aim, out float when)) return c;
            V there = Ball.After((int)(when / Dt)).P;
            var rival = Players[sides[1 - p.Team].Chaser];
            float his = Arrive(rival, there, .5f, 0);
            // As with every other choice good sides see it sooner.
            return his < Arrive(p, there, .5f, 0) + .05f && his > when + .08f && his < when + .6f && Rand() < .10f * Grade(p.Team) ? Lunging(p, c, aim) : c;
        }

        static Command Lunging(Player p, Command c, V aim)
        {
            p.Face = aim;
            c.Action = Act.Slide;
            c.Sprint = true;
            c.Move = aim;
            return c;
        }

        // Earliest reachable point on the ball's path (where the boot meets it), and the time to get there.
        V Intercept(Player p, out float when, int forward = 0)
        {
            var b = Ball;
            float speed = Len(p.Velocity);
            for (int k = 0; k <= 150; k += 5)
            {
                b = Ball.After(k);
                float t = k * Dt, most = p.AtMost(speed, t) + .46f;
                // Most men are too far away even so, and to work it out exactly costs more.
                if (b.H > 2.2f || V.DistanceSquared(p.P, b.P) > most * most) continue;
                if (forward != 0 && (b.P.X - p.P.X) * forward < -.3f && Len(b.Velocity) > 2.5f) continue;
                float can = p.Reach(speed, t) + .45f;
                if (Dist(p.P, b.P) <= can)
                {
                    when = t;
                    return b.P - Unit(b.P - p.P) * .35f;
                }
            }
            when = 1.25f;
            return b.P;
        }

        // Predictive slide: the leading boot (0.92 m ahead of the hip) must meet the ball's predicted position.
        bool Slide(Player p, out V aim, out float when)
        {
            (aim, when) = (default, 0);
            float v0 = Max(Len(p.Velocity) * 1.1f, 7);
            // Only within the part of the slide where the boot sweeps the ground (ages 3 to 42).
            var way = Course.Of(Ball, 39);
            for (int k = 6; k <= 39; k++)
            {
                var b = way[k];
                float t = k * Dt;
                float travel = v0 * (1 - Exp(-1.1f * t)) / 1.1f;
                V to = b.P - p.P;
                float need = Len(to) - .92f;
                if (Abs(need - travel) < .25f && V.Dot(Unit(to), p.Face) > .85f && b.H < .4f)
                {
                    // Never through the carrier's body: the ball must be nearer than him along the line.
                    if (Carrier >= 0)
                    {
                        var c = Players[Carrier];
                        if (SeesKick(p, c) && c.KickStrike <= Tick + k + 2) return false;
                        V predicted = c.P + c.Velocity * t;
                        if (Dist(predicted, b.P) < .55f) continue;
                        float along = V.Dot(c.P - p.P, Unit(to));
                        if (along < Len(to) - .2f && Abs(Cross2(Unit(to), c.P - p.P)) < .55f) return false;
                        // ...and the boot must arrive before the carrier can play his next touch.
                        float reach = (Dist(c.P, b.P) - .7f) / Max(Len(c.Velocity), 2.5f);
                        if (reach < t + 0.06f) continue;
                    }
                    (aim, when) = (Unit(to), t);
                    return true;
                }
            }
            return false;
        }

        // The best option found so far for a CPU carrier. The best value of each kind is kept for the decision log.
        struct Plan
        {
            public Act Action;
            public V Point;
            // Nothing better on: keep the ball rather than go somewhere with it.
            public bool Hold;
            public int Target;
            public float Power, Value, Shot, Pass, Through, Cross, Dribble, Safe, Sure;

            public void Offer(ref float kind, float value, Act action, V point, int target, float power)
            {
                kind = Max(kind, value);
                if (value <= Value) return;
                Value = value;
                Action = action;
                Point = point;
                Target = target;
                Power = power;
                Sure = Safe;
            }
        }

        // Judgement varies from choice to choice, less at higher difficulty.
        float Jitter(int team) => 1 + Level[team] switch { 0 => .76f, 1 => .58f, 2 => .4f, _ => .02f } * (Rand() - .5f);

        // How long he looks before he makes up his mind, as a share of what a professional takes. It is no reaction: those are the same on every level.
        float Ponders(int team) => Level[team] switch { 0 => 1.8f, 1 => 1.6f, _ => 1 };

        // Vision: whether the man on the ball is aware of somebody there. Beginners play to whoever is near and in front of them, professionals miss a man behind them, and the best know where
        // everybody is.
        bool Sees(Player p, V there)
        {
            var (far, across) = Level[p.Team] switch { 0 => (17f, .35f), 1 => (26f, -.1f), 2 => (36f, -.5f), _ => (999f, -1f) };
            return Dist(p.P, there) < far && V.Dot(p.Face, Unit(there - p.P)) >= across;
        }

        // How safe he takes a pass to be. Whoever knows less about the game does not see the man who is going to step into it.
        float Trusts(int team, float safe) => safe + (1 - safe) * Level[team] switch { 0 => .6f, 1 => .3f, 2 => .12f, _ => 0 };

        // Composure: how much a man lets it get to him that he is closed down, from 0 to 1. The world class play on as if nobody were there. Whoever loses his nerve is
        // afraid of losing the ball, looks for the safe way out or simply gets rid of it.
        float Nerves(Player p) => p.Felt * Level[p.Team] switch { 0 => 1, 1 => .6f, 2 => .2f, _ => 0 };

        // How many times worse than it is losing the ball looks to him. A cool head is not a careless one: the best are not rushed, but they know what a ball costs that is lost with
        // somebody on them. Without that World Class had the ball less than Professional and gave away more passes.
        // Whoever is played to for the sake of a third man has weighed it before the ball came.
        float Fear(Player p) => 1 + 4 * (Level[p.Team] == 3 ? sides[p.Team].Relay == p.Id ? 0 : .6f * p.Felt : Nerves(p));

        // How close somebody is on him, from 0 to 1.
        float Pressure(Player p) => Max(0, 1 - Space(p.Team, p.P) / 4);

        // The computer's man on the ball notices whoever closes him down after a while, whoever that is, and sooner on a higher level.
        void Feel(Player p) => p.Felt += (Pressure(p) - p.Felt) * Dt / (Awareness * Dt * (1.2f - .15f * p.Is(Stat.Reactions)));

        // The CPU carrier compares shooting, passing, crossing and dribbling by the value each is likely to produce.
        Command Carry(Player p, Command c)
        {
            Feel(p);
            if (p.Kicking(Tick)) return c;
            if (p.Keeper && !p.Holding)
            {
                // The ball at a keeper's feet is played on, and hoofed only when somebody is already on him.
                if (Space(p.Team, p.P) < 6) return Hoof(p, c);
                p.Decision = Math.Min(p.Decision, Tick + 45);
            }
            // With somebody at the controls of his team, the taker waits for the call.
            if (setPiece && (routine.Running || sides[p.Team].Manned && !Overdue)) return c;
            if (Tick < p.Decision)
            {
                if (p.Holding || setPiece) return c;
                c.Move = Limit((p.Target - p.P) * 1.5f, p.Holds && Space(p.Team, p.P) > 4 ? .45f : 1);
                c.Sprint = !p.Holds && !setPiece && p.TouchKind != 3;
                c.Jockey = p.Holds && p.Shield > .3f;
                return c;
            }
            if (Shooting || Crossing) return PlanSetPiece(p, c);
            float pressure = p.Felt;
            var plan = Decide(p, pressure);
            // Trapped deep in his own half with nothing on: up the pitch with it.
            if (plan.Hold && pressure > .35f && Ball.P.X * Direction(p.Team) < -26) return Hoof(p, c);
            if (Nerves(p) > .3f && !p.Keeper && Ball.P.X * Direction(p.Team) < 0 && plan.Action != Act.Shoot && Rand() < .5f * Nerves(p)) return Hoof(p, c);
            p.PlanTarget = plan.Target;
            p.PlanDest = plan.Point;
            p.PlanAct = plan.Action;
            p.PlanPower = plan.Power;
            giveGo = plan.Action == Act.Pass && plan.Target >= 0 && Ball.P.X * Direction(p.Team) > 10 && Rand() < .3f ? p.Id : -1;
            // After a touch he looks up before he plays again, unless somebody is on him.
            p.Decision = Tick + (int)(Ponders(p.Team) * (13 + Rand() * 6));
            if (plan.Action == Act.None)
            {
                p.Target = plan.Point;
                // Committed to a carry: keep going for a few strides before reconsidering.
                p.Decision += (int)(Ponders(p.Team) * (10 + Math.Min(Space(p.Team, p.P), 6) * 5));
                float room = Space(p.Team, plan.Point);
                c.Move = Limit(plan.Point - p.P, plan.Hold && pressure == 0 ? .45f : 1);
                // Into open grass he runs, and past the last man as well.
                c.Sprint = !plan.Hold && (room > 2.5f || pressure > .3f);
                c.Jockey = plan.Hold && pressure > .5f;
                p.Holds = plan.Hold;
                if (!plan.Hold) TakeOn(p, ref c, plan.Point);
                return c;
            }
            if (plan.Action == Act.Shoot && !p.Holding) c.Style = ShotStyle(p, pressure);
            c.Action = p.Holding && plan.Action is Act.Loft or Act.Cross ? Act.Shoot : plan.Action;
            c.Power = plan.Power;
            c.Move = Unit(plan.Point - p.P);
            return c;
        }

        // Get rid of it: long and high, to whoever is furthest from trouble upfield.
        Command Hoof(Player p, Command c)
        {
            int dir = Direction(p.Team);
            float best = float.MinValue;
            for (int i = p.Team * 11 + 1; i < p.Team * 11 + 11; i++)
            {
                var q = Players[i];
                float far = Dist(q.P, p.P), score = Min(Space(p.Team, q.P), 8) + .25f * (q.P.X - p.P.X) * dir - .1f * Abs(q.P.Y);
                if (q.SentOff || far is < 18 or > 38 || score <= best) continue;
                best = score;
                p.PlanTarget = i;
                p.PlanDest = q.P;
            }
            if (best == float.MinValue) { p.PlanTarget = -1; p.PlanDest = p.P + new V(dir * 32, 0); }
            p.PlanAct = c.Action = Act.Loft;
            p.PlanPower = c.Power = .8f;
            c.Move = Unit(p.PlanDest - p.P);
            return c;
        }

        // A defender in the way: beat him with a move, more often the better the level and the footwork.
        void TakeOn(Player p, ref Command c, V way)
        {
            if (Level[p.Team] == 0 || Tick - p.TrickTick < 240) return;
            Player? foe = null;
            float near = 2.7f;
            for (int i = (1 - p.Team) * 11 + 1; i < (1 - p.Team) * 11 + 11; i++)
            {
                var o = Players[i];
                float d = Dist(o.P, p.P);
                if (o.SentOff || o.Grounded(Tick) || d >= near) continue;
                near = d;
                foe = o;
            }
            if (foe == null || Rand() > .12f + .07f * Grade(p.Team) + .05f * p.Is(Stat.Dribbling) + (p.Has(Talent.Showman) ? .12f : 0)) return;
            V gap = Unit(foe.P - p.P), forward = new V(Direction(p.Team), 0);
            float ahead = V.Dot(gap, p.Face);
            if (ahead > .55f && near > 1.1f)
            {
                // Go past him on the side with more room, after pretending to go the other way.
                float left = Space(p.Team, p.P + Rotate(p.Face, .9f) * 4), right = Space(p.Team, p.P + Rotate(p.Face, -.9f) * 4);
                float side = left >= right ? 1 : -1;
                bool goalward = V.Dot(p.Face, forward) > -.2f;
                c.Move = Rotate(p.Face, side * .85f);
                c.Look = Rotate(p.Face, -side * 1.5f);
                float pick = Rand();
                c.Trick = !goalward ? Trick.Drag : InBox(Ball.P, Direction(p.Team)) && pick < .4f ? Trick.FakeShot : pick < .45f ? Trick.Stepover : Trick.Feint;
            }
            else if (ahead < .2f && near < 1.5f && V.Dot(p.Face, forward) < .3f)
            {
                // Back to goal with a man on him: roll him.
                c.Move = way == default ? forward : Unit(way - p.P);
                c.Look = Left(p.Face) * (Cross2(p.Face, gap) > 0 ? -1 : 1);
                c.Trick = Trick.Spin;
            }
        }

        // How to strike: over a keeper who has come out, curled into the far corner, driven low from close by, or with full power.
        Style ShotStyle(Player p, float pressure)
        {
            int dir = Direction(p.Team);
            V goal = new V(dir * End, 0);
            var keeper = Players[(1 - p.Team) * 11];
            float distance = Dist(Ball.P, goal), off = Dist(keeper.P, goal), room = Dist(keeper.P, Ball.P);
            if (Level[p.Team] == 0 || Ball.H > .4f) return Style.Normal;
            if (off > 4.5f && room is > 3 and < 11 && distance > 9 && Rand() < .55f) return Style.Chip;
            // The foot whose inside bends the ball in from this side.
            bool opens = Abs(Ball.P.Y) > 3 && Ball.P.Y * dir > 0 == (p.Foot == 1);
            if (distance is > 13 and < 25 && opens && pressure < .5f && Rand() < (p.Has(Talent.Curler) ? .85f : .6f)) return Style.Finesse;
            if (distance > (p.Has(Talent.Hammer) ? 17 : 21) && pressure < .4f && Rand() < (p.Has(Talent.Hammer) ? .75f : .45f)) return Style.Power;
            return distance < 14 && Rand() < .4f ? Style.Low : Style.Normal;
        }

        Plan Decide(Player p, float pressure)
        {
            int dir = Direction(p.Team);
            V forward = new V(dir, 0);
            var plan = new Plan
            {
                Point = p.P + forward * 2,
                Target = -1,
                Power = .5f,
                Shot = -1,
                Pass = -1,
                Through = -1,
                Cross = -1,
                Dribble = -1,
                Value = float.MinValue
            };
            bool restart = restartKind is Phase.Throw or Phase.Corner or Phase.GoalKick;
            if (!p.Holding && !restart) ConsiderShot(ref plan, p, pressure);

            // Passes to feet, into space ahead of runners, and crosses into the box.
            float line = Line(p.Team);
            bool wide = Abs(Ball.P.Y) > 12 && Ball.P.X * dir > 26;
            // What he does not see he cannot play. The man next to him he always sees.
            float blind = Math.Clamp(.2f - .18f * p.Is(Stat.Vision), 0, .6f);
            for (int i = p.Team * 11 + 1; i < p.Team * 11 + 11; i++)
            {
                var q = Players[i];
                if (q.SentOff || q.Id == p.Id) continue;
                bool missed = Rand() < blind;
                if (!restart && !Sees(p, q.P)) continue;
                if (missed && V.DistanceSquared(p.P, q.P) > 144) continue;
                // Never play a ball across the face of your own goal.
                if (q.P.X * dir < -38 && Abs(q.P.Y) < 22) continue;
                float d = Dist(Ball.P, q.P + q.Velocity * .5f);
                if (d < 4 || d > 55) continue;
                // From where he stands the passer cannot tell a step from level.
                if (restart || q.P.X * dir <= line + 1)
                {
                    ConsiderPass(ref plan, p, q);
                    if (!p.Holding && !missed) ConsiderThrough(ref plan, p, q);
                }
                if (wide && !p.Holding) ConsiderCross(ref plan, p, q);
            }

            // Pressed in his own half, he can always go back to the keeper if the way is clear.
            var back = Players[p.Team * 11];
            if (!p.Keeper && !setPiece && pressure > .35f && Ball.P.X * dir < 0 && Space(p.Team, back.P) > 12 && Dist(back.P, Ball.P) < 28) ConsiderPass(ref plan, p, back);
            if (!p.Holding && !setPiece && !p.Keeper) ConsiderDribble(ref plan, p, pressure);
            sides[p.Team].Relay = -1;
            if (plan.Action == Act.Pass && Level[p.Team] > 0 && !p.Keeper && !setPiece) Combine(p, plan);
            if ((setPiece || p.Keeper && !p.Holding) && plan.Action == Act.None)
            {
                // A restart must be taken, and a keeper does not dribble: play the safest pass.
                plan.Action = Act.Pass;
                plan.Target = Choose(p, forward, false);
                if (plan.Target >= 0) plan.Point = Players[plan.Target].P;
            }
            if (p.Holding && plan.Action == Act.None && Tick >= p.Decision + 200) { plan.Action = Act.Shoot; plan.Target = -1; }
            Log?.Invoke($"t{Tick} p{p.Id} at ({Ball.P.X:F0},{Ball.P.Y:F0}) press {pressure:F2} -> {plan.Action} {plan.Target} value {plan.Value:F3} | shot {plan.Shot:F3} pass {plan.Pass:F3} through {plan.Through:F3} cross {plan.Cross:F3} dribble {plan.Dribble:F3} safe {plan.Sure:F2}");
            return plan;
        }

        // Two passes thought of at once: he sees whom the man he plays to could find, and that is worth more than the pass itself. So the one between plays on
        // without settling first, and the third man is on his way before the second pass. A beginner sees the next man and no further.
        void Combine(Player p, in Plan plan)
        {
            // Tuned by what it brings: with less asked for they hurry passes that lead nowhere.
            const float better = 1.3f;
            float first = Threat(plan.Point, p.Team) * Room(plan.Point, p.Team) + Gain(p.Team, plan.Point);
            if (Onward(p, plan.Target, plan.Point, out int third) <= first * better || third < 0) return;
            sides[p.Team].Relay = plan.Target;
            var runner = Players[third];
            int dir = Direction(p.Team);
            if (runner.RunUntil < Tick && runner.P.X * dir > plan.Point.X * dir) runner.Dart(runner.P + new V(dir * 10, 0), Tick + 150);
            Teams[p.Team].Relays++;
        }

        // Shooting: the value is the expected goal from here.
        void ConsiderShot(ref Plan plan, Player p, float pressure)
        {
            int dir = Direction(p.Team);
            float distance = Dist(Ball.P, new V(dir * End, 0));
            if (distance >= 31) return;
            // With his back to the goal he comes round first, rather than shooting across his body.
            if (V.Dot(p.Face, Unit(new V(dir * End, 0) - Ball.P)) < .2f) return;
            float xg = Xg(Ball.P, p.Team, Player.Rate(Marksman(p, Ball.H > .4f ? Kick.Volley : Kick.Shot, distance)) * (1 - .3f * pressure));
            // Inside the box a shot is rarely wrong: the alternatives are crowded and the chance is gone in a moment.
            // From the edge of the box and a little beyond it a good strike is a fair end of an attack, and what comes back off the keeper is another chance.
            float value = xg * (InBox(Ball.P, dir) ? 3.6f : distance < 26 ? 2.9f : 1.9f) * Jitter(p.Team) - (1 - xg) * Loss;
            // A clear chance close in is always taken.
            if (xg > .3f) value = Max(value, xg * 2f);
            // Recycle a screened speculative attempt if the defenders have closed the lane.
            if (distance > 22 && xg < .035f && pressure < .75f) value *= .5f;
            // Close in he places it; from further out he hits it harder, up to where it begins to rise. Nobody lets go of the button to the hundredth.
            float power = Math.Clamp(.5f + distance * .0155f, 0, .86f) + (Rand() + Rand() - 1) * .22f * Thumb;
            plan.Offer(ref plan.Shot, value, Act.Shoot, plan.Point, -1, power);
        }

        // What giving the ball away costs beyond the ground lost: the rest of the move. What a high ball, which takes longer to control and gives everybody
        // time to get there, and a through ball that does not go behind anybody are worth less than one to feet.
        const float Loss = .004f, HighBall = .015f, Pointless = .02f;

        // Ground gained counts for itself, and more in a short match, which leaves no time to build up patiently.
        // A side that counters or plays it long values it more, one that keeps the ball less.
        float Gain(int team, V dest) => .0026f * (dest.X - Ball.P.X) * Direction(team)
            * (sides[team].Plan switch { Call.LongBall => 1.35f, Call.Counter => 1.15f, Call.Possession => .75f, _ => 1 } + .08f * sides[team].Mentality);

        // The gain if the ball arrives, less what the other side gains if it does not.
        float PassValue(Player p, V dest, float safe, float risk) =>
            safe * (Threat(dest, p.Team) * Room(dest, p.Team) + Gain(p.Team, dest)) - (1 - safe) * (Threat(Ball.P, 1 - p.Team) * risk + Loss) * Fear(p);

        void ConsiderPass(ref Plan plan, Player p, Player q)
        {
            int dir = Direction(p.Team);
            V feet = q.P + q.Velocity * .5f;
            if (q.Keeper)
            {
                // Back to the keeper: outside the posts, where a bad ball does no harm.
                feet.Y = (Ball.P.Y > 0 ? 1 : -1) * (Post + 2.5f);
                if (Abs(Ball.P.Y) < Post + 4) return;
            }
            float d = Dist(Ball.P, feet);
            bool air = d > 32 || p.Holding;
            float safe = Trusts(p.Team, PassSafety(p, feet, air ? Loft(d) : Launch(d, 6), air, q.Id));
            plan.Safe = safe;
            float value = PassValue(p, feet, safe, .35f) * Jitter(p.Team) - (air ? HighBall : 0);
            // A long ball gives the other side time to get there, so it needs a reason.
            if (d > 28 && Max(0, 1 - Space(p.Team, p.P) / 4) < .4f) value *= .55f;
            // A ball behind his body needs a turn first, and a runner who is already going is easier to find.
            float face = V.Dot(p.Face, Unit(feet - Ball.P));
            if (face < -.15f) value *= .38f + .18f * p.Is(Stat.Vision);
            else if (face < .35f) value *= .72f;
            // A cutback trades ground for a central shot. Judge the receiver's
            // angle and the lane instead of penalising it as a backwards pass.
            if (!air && Ball.P.X * dir > 38 && Abs(Ball.P.Y) > 9 && feet.X * dir < Ball.P.X * dir
                && InBox(feet, dir) && Abs(feet.Y) < 9 && face > -.3f)
                value += safe * Quality(End - feet.X * dir, Abs(feet.Y), q.Rate(Stat.Finishing)) * Room(feet, p.Team);
            // A pass towards his own line that runs on a few metres is a corner.
            if ((feet + Unit(feet - Ball.P) * 9).X * dir < -End) value -= .015f;
            if (sides[p.Team].GiveGoFrom == q.Id && Tick < sides[p.Team].GiveGoUntil) value += .02f;
            // To a man who is coming towards the ball, a softer pass; to one running on, a firmer one.
            float pace = Math.Clamp(Reaching(d, air) + .03f * Math.Clamp(V.Dot(q.Velocity, Unit(feet - Ball.P)), -4, 4), 0, 1);
            plan.Offer(ref plan.Pass, value, air && !p.Holding ? Act.Loft : Act.Pass, feet, q.Id, pace);
        }

        // Through ball into the space behind the last defender, for a man who is already running onto it.
        void ConsiderThrough(ref Plan plan, Player p, Player q)
        {
            int dir = Direction(p.Team);
            V forward = new V(dir, 0);
            bool running = q.RunUntil > Tick || V.Dot(q.Velocity, forward) > 4.6f;
            // A runner starting level with the passer can still reach a ball played ahead of both.
            if (!running || q.P.X * dir < Ball.P.X * dir - 2) return;
            if (V.Dot(p.Face, forward) < -.05f) return;
            // From deep in his own half he keeps it, unless the side is breaking.
            if (Ball.P.X * dir < -18 && sides[p.Team].Plan is not (Call.Counter or Call.LongBall)) return;
            float line = Line(p.Team);
            for (int lead = 5; lead <= 13; lead += 4)
            {
                V space = q.P + Unit(q.Velocity + forward * 4) * lead;
                space.X = dir * Min(space.X * dir, End - 6);
                space.Y = Math.Clamp(space.Y, -Side + 2, Side - 2);
                // The ball has to go past the last defender, not into the space in front of him.
                if (space.X * dir < line - 3) continue;
                float d = Dist(Ball.P, space);
                if (d < 6 || d > 32) continue;
                float pace = Launch(d, 6), rolls = RollTime(pace, d);
                if (Arrive(q, space, .8f, 0) > rolls + .32f || space.X * dir < Ball.P.X * dir + 3) continue;
                bool behind = space.X * dir > line - 1;
                // Nobody in the way is half of it: the other half is that his man is there before theirs.
                float safe = Trusts(p.Team, PassSafety(p, space, pace, false, q.Id)) * (1 - .8f / (1 + Exp(7 * Ahead(q, space, rolls))));
                if (safe < (behind ? .27f : .38f)) continue;
                plan.Safe = safe;
                float value = PassValue(p, space, safe, .52f) * Jitter(p.Team) - (behind ? 0 : Pointless);
                // A man who can take it at his feet is given it there, unless the run is clearly on.
                if (Space(p.Team, q.P) > 4 && Dist(Ball.P, q.P) < 14) value *= .86f;
                plan.Offer(ref plan.Through, value, Act.Through, space, q.Id, Reaching(d, false));
            }
        }

        // Cross for a team-mate attacking the box. Two men who go up for it are nothing unusual: that is what a cross is, and about every third one falls to the side that played it.
        void ConsiderCross(ref Plan plan, Player p, Player q)
        {
            int dir = Direction(p.Team);
            V spot = q.Target;
            if (!InBox(spot, dir) || Abs(spot.Y) >= 9) return;
            float d = Dist(Ball.P, spot), flight = d / (Whip(d) * Hang), mine = Max(flight, Arrive(q, spot, .7f, 0)), theirs = 9, close = 9;
            for (int i = (1 - p.Team) * 11; i < (2 - p.Team) * 11; i++)
            {
                var o = Players[i];
                if (o.SentOff) continue;
                theirs = Min(theirs, Max(flight, Arrive(o, spot, o.Keeper ? 1.7f : .8f, .15f)) - .12f * (InTheAir(q) - InTheAir(o)));
                // Somebody right in front of his foot blocks it.
                V rel = o.P - Ball.P;
                if (V.Dot(rel, spot - Ball.P) > 0 && Abs(Cross2(rel, Unit(spot - Ball.P))) < .5f) close = Min(close, Len(rel));
            }
            // A pass is late when he is.
            float gets = .8f / (1 + Exp(-4 * (theirs - mine))) * (close < 1.4f ? .45f : 1) * (mine > flight + .5f ? .3f : 1);
            float header = Quality(Max(.5f, End - spot.X * dir), Abs(spot.Y), 1) * .40f;
            plan.Safe = gets;
            float value = (gets * header * 1.3f - (1 - gets) * Loss) * Jitter(p.Team);
            plan.Offer(ref plan.Cross, value, Act.Cross, spot, q.Id, .6f);
        }

        // How a run with the ball comes off, from 0 to 1, when he sets out this way now. Those near him see it a moment after it has begun and have their own pace to turn round: that,
        // and not a trick, is how a man gets past another. there: where he is by the end of it.
        float Beats(Player p, V way, float top, ReadOnlySpan<int> foes, out V there)
        {
            float keep = 1;
            Span<V> run = stackalloc V[Looks];
            p.Carried(way, top, Look, run, out _);
            there = run[^1];
            Span<float> margin = stackalloc float[foes.Length];
            margin.Fill(9);
            for (int i = 1; i <= Looks; i++)
            {
                float t = i * Look;
                for (int k = 0; k < foes.Length; k++)
                {
                    if (foes[k] < 0) continue;
                    var o = Players[foes[k]];
                    // He goes on as he was until he has seen it.
                    const float seen = Awareness * Dt;
                    V from = o.P + o.Velocity * Min(t, seen), to = run[i - 1] + way * .4f - from;
                    float far = Max(0, Len(to) - .75f), left = Max(0, t - seen);
                    float needs = far <= 0 ? 0 : o.RunTime(V.Dot(o.Velocity, to) / Max(.1f, Len(to)), far);
                    margin[k] = Min(margin[k], needs - left);
                }
            }
            foreach (float m in margin) keep *= 1 - .6f / (1 + Exp(m * 7));
            if (Abs(there.X) > End - .8f || Abs(there.Y) > Side - .8f) keep *= .25f;
            return keep * (.74f + .26f * p.Rate(Stat.Dribbling));
        }
        // How often and how far apart he looks ahead: a little over a second in all.
        const int Looks = 4;
        const float Look = .28f;

        // Running with the ball in any direction, or just keeping it: past the opponent, across him or back.
        void ConsiderDribble(ref Plan plan, Player p, float pressure)
        {
            int dir = Direction(p.Team);
            V forward = new V(dir, 0), goal = new V(dir * End, 0), safest = p.P;
            float best = -1, sure = 0, eye = Player.Rate(Marksman(p, Kick.Shot, Dist(Ball.P, goal))), top = p.WithBall(true, false, false);
            Span<int> foes = stackalloc int[4];
            Nearest(p.Team, p.P + p.Velocity * .3f, foes);
            for (int k = 0; k < foes.Length; k++) if (foes[k] >= 0 && Dist(Players[foes[k]].P, p.P) > 11) foes[k] = -1;
            for (int i = 0; i < 16; i++)
            {
                V way = Rotate(forward, i * PI / 8);
                float keep = Beats(p, way, top, foes, out V point), ahead = V.Dot(way, forward);
                // Carrying is slower than a pass: the defence recovers while it happens, so its gain is discounted. In front of the goal a step to the side is worth the shot that
                // it opens.
                float gain = Threat(point, p.Team) * .8f, opens = End - point.X * dir < 25 && Abs(point.Y) < 18 ? 1.7f * Xg(point, p.Team, eye) : 0;
                float value = (keep * (.35f + .65f * keep) * (Max(gain, opens) + 1.25f * Gain(p.Team, point)) - (1 - keep) * (Threat(p.P, 1 - p.Team) * .35f + Loss) * Fear(p)) * Jitter(p.Team);
                plan.Safe = keep;
                plan.Offer(ref plan.Dribble, value, Act.None, p.P + way * 5.5f, -1, plan.Power);
                // Turning round takes time, and the ball is exposed meanwhile. Nor is there any safety near his own goal line.
                float ease = keep + .06f * ahead + .08f * V.Dot(way, p.Face) - Max(0, -30 - point.X * dir) * .03f;
                if (ease <= best) continue;
                best = ease; sure = keep; safest = p.P + way * 5.5f;
            }
            // Holding the ball is worth less the nearer the goal: the defence is setting itself, so act while the chance is there.
            float held = sure * Threat(Ball.P, p.Team) * (1 - .75f * pressure) * .15f - (1 - sure) * Loss * Fear(p);
            if (held <= plan.Value) return;
            plan.Safe = sure;
            plan.Offer(ref plan.Dribble, held, Act.None, safest, -1, plan.Power);
            plan.Hold = true;
        }
    }
}
