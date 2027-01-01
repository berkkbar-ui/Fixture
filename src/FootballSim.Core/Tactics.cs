using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    // Team play off the ball: pressing, runs, support, marking and the shape in between.
    public sealed partial class Match
    {
        int PossessionTeam => Carrier >= 0 ? Carrier / 11 : Last / 11;

        // Team shape, planned every tenth tick: who presses and covers, who runs, and where everyone else stands.
        void Think(int team)
        {
            int dir = Direction(team);
            V goal = new V(-dir * End, 0), b = Ball.P;
            bool attack = PossessionTeam == team;
            float line = Line(team), speed = Len(Ball.Velocity);
            Coach(team);
            V lead = b + Unit(Ball.Velocity) * Roll(speed, .38f);
            // Whoever knows little of the game runs to where the other side's pass is, and not to where it will be.
            V chased = attack || Level[team] >= 2 ? lead : b + Unit(Ball.Velocity) * Roll(speed, Level[team] == 0 ? .24f : .32f);
            PickPressers(team, chased, speed);
            Engage(team);
            if (!attack || Carrier < 0 && Receiver < 0) Follow(team);
            var carrier = Carrier >= 0 ? Players[Carrier] : Dead ? Players[Last] : null;
            if (attack && carrier != null && !Dead)
            {
                PlanRun(carrier, line);
                PlanOverlap(carrier);
            }

            Span<int> marks = stackalloc int[11];
            if (!attack) PickMarks(team, marks);
            int supports = 0;
            for (int i = team * 11; i < team * 11 + 11; i++)
            {
                var p = Players[i];
                if (p.SentOff || i == Carrier || Dead && i == Last) continue;
                if (p.Keeper) Guard(p, goal, attack, lead);
                else if (Dead && SetPlace(p, attack, out V place)) p.Target = place;
                else if (i == Receiver) p.Target = ReceivePoint(p, speed);
                else if (i == sides[team].Chaser && Carrier < 0 && !Dead && (!attack || Receiver < 0)) p.Target = chased;
                else if (attack) p.Target = AttackPoint(p, carrier, line, ref supports);
                else p.Target = DefendPoint(p, carrier, goal, lead, marks[i - team * 11]);
                p.Haste = Hastens(p, attack, marks[i - team * 11]);
                // Whoever does not know his place is never quite where he should be.
                if (p.Strange > 0 && !p.Keeper && !Dead && i != Receiver && i != sides[team].Chaser)
                    p.Target += new V(Sin(Tick * .0031f + 1.7f * (i % 11)), Sin(Tick * .0043f + 2.9f * (i % 11))) * (5 * p.Strange * dir);
                if (Dead && !attack && !p.Keeper) p.Target = KeepOff(p.Target);
            }
        }

        // Who runs as fast as he can to where he belongs: whoever has the ball behind him while the others attack, whose man is getting away, who covers
        // the one at the ball, and who goes along when his side breaks.
        bool Hastens(Player p, bool attack, int mark)
        {
            int dir = Direction(p.Team);
            if (Dead || p.Keeper) return false;
            // In the other half midfielders and forwards sprint to get into the attack, or whoever has the ball is alone up there.
            if (attack) return Row(p) >= 1 && (Breaking(p.Team) || Ball.P.X * dir > 5 && (p.Target.X - p.P.X) * dir > 3);
            if (p.Id == sides[p.Team].Cover) return true;
            // The back line drops as fast as the ball comes.
            if (Row(p) == 0 && Ball.P.X * dir < 5 && (p.P.X - p.Target.X) * dir > 1.5f) return true;
            if (mark >= 0 && Bursting(Players[mark]) && Dist(Players[mark].P, Ball.P) < 35) return true;
            // Near his own goal a good marker does not leave his man a yard, a poor one notices late that he has.
            if (mark >= 0 && Players[mark].P.X * dir < -20 && Dist(p.P, p.Target) > 1.9f - 1.2f * p.Is(Stat.Marking)) return true;
            return (p.P.X - Ball.P.X) * dir > 3 && Dist(p.P, p.Target) > 6 && Last >= 0 && Len(Players[Last].Velocity) > 4;
        }

        // Whether he plays his position in a certain way. Somebody lost in it has enough to do with the position itself.
        static bool Plays(Player p, Role role) => p.Role == role && p.Strange < .5f;

        // How gladly a man runs in behind, in metres of open space he would forgo for it.
        static float Eager(Player p) => 4 * p.Is(Stat.Movement) - 4 * p.Strange + (p.Strange >= .5f ? 0 : p.Role switch
        {
            Role.Runner => 2.5f, Role.Attacks or Role.CutsInside => 1, Role.TracksBack => -1.5f, Role.Target or Role.Link => -3, _ => 0
        });

        // How soon a defender can be where a man running with the ball will be by then. Whoever trails him never is.
        static float Confront(Player p, Player carrier)
        {
            float there = 0;
            for (float t = 0; t < 2; t += .2f)
            {
                there = Arrive(p, carrier.P + carrier.Velocity * t, 1, 0);
                if (there <= t + .2f) return there;
            }
            return 2 + there;
        }

        // What it costs, in seconds, to pull a man out of the back line for a ball far in front of it: a midfielder goes there if one is nearly as close. By feel.
        float Leaving(Player p) => Row(p) == 0 && (Ball.P.X - Zone(p).X) * Direction(p.Team) > 12 ? .6f : 0;

        // The two outfield players nearest a loose ball become chaser and cover. Against a man on the ball it is the two who can
        // confront him first, and the one already at it stays at it unless somebody is clearly better placed.
        void PickPressers(int team, V lead, float speed)
        {
            float first = 99999, second = 99999;
            int before = sides[team].Chaser;
            for (int i = team * 11 + 1; i < team * 11 + 11; i++)
            {
                var p = Players[i];
                if (p.SentOff || i == spent) continue;
                float d = i == Receiver ? -2
                    : i == Carrier || i == Last && speed < 10 && Dist(p.P, Ball.P) < 2.4f ? -1
                    : Carrier >= 0 && Carrier / 11 != team ? Confront(p, Players[Carrier]) - (i == before ? .15f : 0) + Leaving(p)
                    : V.DistanceSquared(p.P + p.Velocity * .16f, lead);
                if (d < first)
                {
                    if (Free(sides[team].Chaser)) (second, sides[team].Cover) = (first, sides[team].Chaser);
                    sides[team].Chaser = i;
                    first = d;
                }
                else if (d < second && Free(i))
                {
                    second = d;
                    sides[team].Cover = i;
                }
            }
            if (Carrier < 0 && !Dead && Receiver >= 0 && Receiver / 11 != team && Tick - Players[Last].LastAction >= Reading) StepIn(team);

            // Nobody leaves a back line that is stepping up together.
            bool Free(int who) => who < 0 || Row(Players[who]) != 0 || !InForce(team, Call.Trap);
        }

        // Ticks until the computer's defenders set out for a pass, on every level: people need about a fifth of a second to answer what they see.
        const int Reading = 28;

        void Engage(int team)
        {
            var side = sides[team];
            if (Carrier < 0 || Carrier / 11 == team || Players[Carrier].Holding || Dist(Players[side.Chaser].P, Players[Carrier].P) > 3) side.Engaged = -1;
            else if (side.Engaged < 0 || side.EngagedWith != Carrier) (side.Engaged, side.EngagedWith) = (Tick, Carrier);
        }

        // Nobody answers a change of direction at once. What a defender goes by follows what the other one does over about the time that he needs to react, and that
        // is what a feint, a sudden stop and a burst of speed live on.
        void Watch(int team)
        {
            var side = sides[team];
            if (Carrier < 0 || Carrier / 11 == team) { side.SeenOf = -1; return; }
            var c = Players[Carrier];
            if (side.SeenOf != Carrier) (side.Seen, side.SeenAt, side.Sold) = (c.Velocity, c.P, 0);
            // He sees where the man was a moment ago and thinks him on along the way that he took him to be going.
            // Taken in by a feint he goes on believing it for longer.
            float lag = (1 - .8f * side.Sold) / (1.1f * Awareness);
            side.Sold *= 1 - 1f / Awareness;
            side.Seen += (c.Velocity - side.Seen) * lag;
            side.SeenAt += side.Seen * Dt + (c.P - side.SeenAt) * lag;
            side.SeenOf = Carrier;
        }

        // How far the presser is through with waiting for the other one's mistake, from 0 to 1: one second and a quarter at the lowest level, a third at the highest.
        float Impatience(int team) => sides[team].Engaged < 0 ? 0 : Math.Clamp((Tick - sides[team].Engaged) / (160 - 33 * Grade(team)), 0, 1);

        // Whether a man on the ball is as good as standing: 1 below walking pace, 0 from a slow jog on. There is nothing to wait for with him.
        static float Standing(Player carrier) => Math.Clamp((2.8f - Len(carrier.Velocity)) / 1.6f, 0, 1);

        // Whether the body of the man on the ball is between a player and the ball.
        bool Hidden(Player p, Player carrier)
        {
            const float shoulder = .75f;
            V way = Unit(Ball.P - p.P), body = carrier.P - p.P;
            float along = V.Dot(body, way);
            return along > 0 && along < Dist(Ball.P, p.P) && Abs(Cross2(way, body)) < shoulder;
        }

        // Up to the ball, and round the body of its carrier if that is in the way.
        V Around(Player p, Player carrier)
        {
            const float step = .95f, arm = .55f;
            V way = Unit(Ball.P - p.P);
            return Hidden(p, carrier) ? carrier.P + Left(way) * (Cross2(way, carrier.P - p.P) > 0 ? -step : step) : Ball.P - way * arm;
        }

        // Reading a pass: the defender who can get to its path before the receiver does steps in and goes for it.
        void StepIn(int team)
        {
            // Two and a half seconds ahead: longer than nearly every pass along the ground takes.
            const int stride = 6, strides = 50;
            // Reading the lane is what a level is about: the less somebody knows of the game, the more obvious it must be that he gets there first, in seconds.
            float sure = Level[team] switch { 0 => 2.6f, 1 => .75f, 2 => .56f, _ => -.3f };
            var b = Ball;
            var to = Players[Receiver];
            for (int k = 0; k < strides; k++)
            {
                float t = k * stride * Dt;
                if (b.H < 1.3f)
                {
                    int best = -1;
                    float first = t;
                    for (int i = team * 11 + 1; i < team * 11 + 11; i++)
                    {
                        var p = Players[i];
                        if (p.SentOff || p.Cooldown > 20 || p.Slide > 0) continue;
                        // Nobody runs faster than ten metres a second: most are ruled out without the exact sum.
                        if (Dist(p.P, b.P) * .1f > first + .06f) continue;
                        float there = Arrive(p, b.P, .6f + .25f * p.Is(Stat.Interceptions), Max(0, .12f - .17f * p.Is(Stat.Interceptions) - (p.Has(Talent.Reader) ? .06f : 0)) + .3f * p.Strange) + sure;
                        if (there < first) { first = there; best = i; }
                    }
                    if (best >= 0)
                    {
                        if (best != sides[team].Chaser) { sides[team].Cover = sides[team].Chaser; sides[team].Chaser = best; }
                        return;
                    }
                    if (Arrive(to, b.P, .8f, 0) <= t) return;
                }
                for (int i = 0; i < stride; i++) b.Step();
            }
        }

        // Plan one run in behind per think when the carrier can play forward.
        void PlanRun(Player carrier, float line)
        {
            int team = carrier.Team, dir = Direction(team), runners = 0;
            float bx = Ball.P.X * dir;
            for (int i = team * 11; i < team * 11 + 11; i++)
                if (Players[i].RunUntil > Tick) runners++;
            bool breaking = Breaking(team);
            if (runners >= (breaking || sides[team].Mentality > 0 || bx > 15 ? 3 : 2) || bx <= -30 || V.Dot(carrier.Face, new V(dir, 0)) <= .2f
                || Tick < sides[team].NextRun || Rand() >= (.32f + .06f * Grade(team)) * 2.2f * (breaking ? 2 : 1)) return;
            Player? runner = null;
            float bestGap = 3, across = 0;
            for (int i = team * 11 + 1; i < team * 11 + 11; i++)
            {
                var q = Players[i];
                if (q.SentOff || i == Carrier || q.RunUntil > Tick || Row(q) == 0 || Plays(q, Role.Holds)) continue;
                float ax = q.P.X * dir;
                if (ax < bx - 5 || ax > line + .5f) continue;
                float eager = Eager(q);
                // A diagonal run needs an earlier start. A late reader is more
                // likely to offer a short pass than to spot a lane two gaps over.
                float acrossCost = .55f + Max(0, -q.Is(Stat.Movement)) * 1.5f;
                // The hole in the back line that is easiest to reach from where he is.
                for (int k = -2; k <= 2; k++)
                {
                    float y = Math.Clamp(q.P.Y + 5.5f * k * dir, -26, 26), gap = Space(team, new V(dir * (line + 5), y)) - acrossCost * Math.Abs(k) + eager;
                    if (gap > bestGap) { bestGap = gap; runner = q; across = y; }
                }
            }
            if (runner == null) return;
            Send(runner, new V(dir * Min(End - 7, line + 10), across * .85f), breaking);
            sides[team].NextRun = Tick + (int)((breaking ? 30 : bx > 15 ? 45 : 65) * (1 - .25f * sides[team].Mentality) * (sides[team].Plan switch { Call.Possession => 1.3f, Call.LongBall => .75f, _ => 1 }));
            Teams[team].Runs++;
        }

        // Send a man on a run. A clever one does not always go straight there: he may show for the ball first and then spin away
        // behind his marker, or hold his run on the line and go a moment later.
        void Send(Player p, V goal, bool direct)
        {
            int dir = Direction(p.Team);
            float kind = direct || Level[p.Team] == 0 ? 0 : Rand();
            // Not everyone waits for the ball to be played. Good movers do more often.
            p.Dart(goal, Tick + 170, Rand() < .5f - .2f * p.Is(Stat.Movement) ? 1.2f * Rand() : -.3f);
            if (kind < .5f) return;
            V first = kind < .8f ? p.P + Unit(Ball.P - p.P) * 4 : new V(dir * (Line(p.Team) - .6f), Lerp(p.P, goal, .35f).Y);
            p.RunTarget = first;
            p.RunTurn = Tick + (kind < .8f ? 48 : 62);
            p.RunUntil += p.RunTurn - Tick;
        }

        // Overlap: the full-back on the ball side goes outside a wide carrier in the attacking half.
        void PlanOverlap(Player carrier)
        {
            int team = carrier.Team, dir = Direction(team);
            float bx = Ball.P.X * dir;
            if (Abs(carrier.P.Y) <= 15 || bx <= -5 || Tick < sides[team].NextOverlap || Rand() >= .25f) return;
            for (int i = team * 11 + 1; i < team * 11 + 11; i++)
            {
                var q = Players[i];
                float y = Station(q).Y;
                if (q.SentOff || Row(q) != 0 || Abs(y) <= 15 || Sign(y * dir) != Sign(carrier.P.Y) || q.RunUntil >= Tick || !Plays(q, Role.Overlaps)) continue;
                // Give a full-back time to get around his winger, but do not send
                // him into an occupied channel or past a winger already on the line.
                V outside = new V(dir * Min(End - 6, bx + 11), Sign(carrier.P.Y) * Min(31, Abs(carrier.P.Y) + 6));
                if (Abs(carrier.P.Y) > 28 || Space(team, outside) < 3) continue;
                sides[team].NextOverlap = Tick + 480;
                q.Dart(outside, Tick + (int)Math.Clamp(120 * Arrive(q, outside, 1, 0), 180, 420));
                Teams[team].Runs++;
                return;
            }
        }

        // Where the intended receiver meets a pass: along its line on the ground, under it in the air.
        V ReceivePoint(Player p, float speed)
        {
            V b = Ball.P;
            if (Ball.H > R)
                return b + Ball.Velocity * Max(.2f, (Ball.Lift + Sqrt(Max(0, Ball.Lift * Ball.Lift + 2 * Gravity * (Ball.H - 1)))) / Gravity);
            V axis = Unit(Ball.Velocity);
            float along = V.Dot(p.P - b, axis);
            return b + axis * Max(0, Min(along + (through ? 4 : -1), Roll(speed, 3)));
        }

        V AttackPoint(Player p, Player? carrier, float line, ref int supports)
        {
            int team = p.Team, dir = Direction(team), row = Row(p);
            V b = Ball.P, slot = Station(p);
            float bx = b.X * dir, bold = sides[team].Mentality;
            var plan = sides[team].Plan;
            if (p.RunUntil > Tick)
            {
                if (p.RunTurn >= 0 && Tick >= p.RunTurn) (p.RunTarget, p.RunTurn) = (p.RunNext, -1);
                V run = p.RunTarget;
                // Hold the line until the ball is played.
                if (run.X * dir > line + p.Early && Last != p.Id) run.X = dir * (line + p.Early);
                if (Dist(p.P, p.RunTarget) < 1.5f && p.RunTurn < 0) p.RunUntil = -1;
                return run;
            }
            // In possession the team steps up: forwards play on the last defender's shoulder,
            // midfield level with or just behind the ball, the back line about 25 m behind it.
            bool wide = Abs(slot.Y) > 16;
            float x = bx * .66f + slot.X * 1.05f + 3 + 2.4f * bold;
            if (row == 2) x = Max(x, line - (Abs(slot.Y) < 6 ? 1.2f : 3.5f));
            if (row == 1) x = Max(x, bx - 3 + 1.5f * bold);
            // A bold side sends its full-backs up as well.
            if (row == 0) x = Max(x, Min(bx - 26 + (wide ? 6 : 2) * bold, 5 + (wide ? 5 : 1) * Max(0, bold)));
            if (row >= 1 && Breaking(team)) x += 5;
            if (wide && row >= 1 && slot.Y * dir * b.Y > 0) x += 8;
            float y = slot.Y * dir * (wide ? 1.2f : 1.05f) + .3f * b.Y;
            if (p.Strange < .5f) (x, y) = Interpret(p, x, y, slot.Y * dir, bx, line);
            x = Math.Clamp(x, -43, Min(48, line - .6f));
            V target = new V(dir * x, Math.Clamp(y, -31, 31));
            if (carrier != null && Abs(b.Y) > 13 && bx > 18)
            {
                // Box arrivals for the cross: near post, far post, the penalty spot and the edge of the box, and whoever plays on the other wing comes in behind them all.
                float s = Sign(b.Y);
                // On the ball side leave a return lane behind the winger. A second
                // runner on the same post merely brings another marker there.
                if (bx > 35 && row == 1 && !wide && slot.Y * dir * s >= 0 && !Plays(p, Role.Holds))
                    target = new V(dir * Min(line - .5f, bx - 6), s * 7);
                else if (row == 2 && slot.Y * dir * s >= 0) target = new V(dir * Min(line - .3f, 47), s * 2.5f);
                else if (row == 2) target = new V(dir * Min(line - .3f, 46), -s * 3.5f);
                else if (row == 1 && Abs(slot.Y) < 15 && !Plays(p, Role.Holds)) target = Plays(p, Role.Attacks) ? new V(dir * Min(line - .3f, 41), -s) : new V(dir * Min(line - .3f, slot.Y * dir * s >= 0 ? 34 : 41), s * (slot.Y * dir * s >= 0 ? 5 : -1));
                else if (row == 1 && wide && slot.Y * dir * s < 0) target = new V(dir * Min(line - .3f, 43), -s * 8);
            }
            // With the ball in front of the box the far winger comes in to the far post and a midfielder to its edge, so that there is somebody to find.
            else if (carrier != null && bx > 20 && row >= 1 && wide && slot.Y * dir * b.Y <= 0) target = new V(dir * Min(line - .4f, 44), Sign(slot.Y * dir) * 9);
            else if (carrier != null && (row >= 1 ? supports < (plan == Call.Possession ? 3 : 2) && Dist(p.P, b) < 22 : supports < 1 && Dist(p.P, b) < 18))
            {
                target = Support(p, carrier, line, target);
                supports++;
            }
            return sides[team].GiveGoFrom == p.Id && Tick < sides[team].GiveGoUntil ? p.RunTarget : target;
        }

        // What a man's role makes of his place while his team has the ball. side: the middle of his place across the pitch.
        (float X, float Y) Interpret(Player p, float x, float y, float side, float bx, float line) => p.Role switch
        {
            // Beside the holding man, one more to pass to and one more to come through the middle.
            Role.StepsUp => (Max(x, Min(bx - 13, 12)), .55f * y),
            Role.StaysHome => (x - 6, y),
            Role.Overlaps => (x + 6, y),
            Role.TucksIn => (x + 9, .45f * side + .3f * Ball.P.Y),
            Role.Holds => (Min(x, bx - 11), .8f * y),
            Role.Attacks => (Max(x, Min(bx + 7, line - 5)), y),
            // With the ball on the far side he comes in a little: nobody finds him out there.
            Role.HugsTheLine => (x, Sign(side) * (Ball.P.Y * side < -100 ? 22 : 30)),
            Role.CutsInside when bx > 0 => (x, .5f * side + .3f * Ball.P.Y),
            Role.TracksBack => (x - 5, y),
            Role.Target => (Max(x, line - .8f), .5f * side + .15f * Ball.P.Y),
            Role.Link => (Min(x, Max(line - 10, bx + 5)), y),
            _ => (x, y)
        };

        // How far up the pitch, in metres from his place, he waits while the others have the ball.
        static float Idle(Player p) => p.Strange >= .5f ? 0 : p.Role switch
        {
            Role.TracksBack => -6, Role.HugsTheLine or Role.CutsInside or Role.Runner => 2, Role.Link => -5, Role.Holds => -2, Role.Attacks => 3, _ => 0
        };

        // How fast he runs across the way to the goal that he attacks, in m/s.
        float Across(Player carrier) => Abs(Cross2(sides[1 - carrier.Team].Seen, Unit(new V(Direction(carrier.Team) * End, 0) - carrier.P)));

        // The share of that distance which he gives up for somebody who runs across at 5 m/s or more. By feel.
        const float Aside = .62f;

        // Defending: press, cover, then a compact block with goal-side marking.
        V DefendPoint(Player p, Player? carrier, V goal, V lead, int marked)
        {
            int team = p.Team, dir = Direction(team);
            V b = Ball.P;
            float bx = b.X * dir;
            if (p.Id == sides[team].Chaser)
            {
                // A keeper with the ball in his hands is left alone.
                if (carrier is { Holding: true, Keeper: true }) return carrier.P + new V(-dir * 11, 0);
                V threat = carrier != null ? sides[team].SeenAt + sides[team].Seen * Math.Clamp(Dist(p.P, carrier.P) / 12, .3f, .9f) : lead;
                if (carrier == null) return threat;
                // One who runs at the goal is held up at arm's length, on the way to it. One who runs across shows his side, and he gets close to him: whoever
                // only escorts him lets him choose where to go. One who stands is gone for.
                float across = Across(carrier), length = bx < -22 || Hunting(team) ? 1 : Math.Clamp(1.35f - .3f * p.Is(Stat.Aggression), 1, 1.8f);
                // He backs off early enough to have the runner's pace when that one gets to him. Until then he loses the ground that it takes to get up to it. Beginners let him come.
                float closing = Max(0, V.Dot(sides[team].Seen - p.Velocity, Unit(p.P - carrier.P)));
                length += Min(closing * closing / (2 * MathGame.PushOff), 3) * Level[team] switch { 0 => .1f, 1 => .25f, _ => .35f };
                V hold = threat + Unit(goal - threat) * (length * (1 - Aside * Math.Clamp((across - 2) / 3, 0, 1)));
                return Lerp(hold, Around(p, carrier), Standing(carrier));
            }
            bool hunting = Hunting(team);
            // Two men on one who stands: the second comes from the other side, where the first one's opponent cannot shield the ball as well.
            bool pair = carrier is { Holding: false } && Level[team] > 0 && Standing(carrier) > .5f && sides[team].Engaged >= 0;
            if (p.Id == sides[team].Cover && (bx < 25 || pair))
            {
                var presser = Players[sides[team].Chaser];
                if (pair) return carrier!.P + Unit(carrier.P - presser.P) * .95f;
                // The second man shuts the way out behind the first.
                if (hunting && carrier != null) return carrier.P + Unit(carrier.P - presser.P) * 2.4f;
                return presser.P + Unit(goal - presser.P) * 4.5f + new V(0, -Sign(b.Y) * 1.5f);
            }
            V zone = Zone(p);
            if (marked < 0 || InForce(team, Call.Trap) && Row(p) == 0) return zone;
            var mark = Players[marked];
            // Goal-side and a step off: tight near goal or on a runner, zonal in midfield.
            float own = mark.P.X * dir;
            float gap = (own < -30 ? 1.4f : own < -15 ? 2.1f : hunting ? 2.2f : 3.4f) * (1 - .5f * p.Is(Stat.Marking)) * (Plays(p, Role.StepsOut) ? .65f : 1);
            V goalSide = mark.P + mark.Velocity * (.25f + .18f * p.Is(Stat.Marking)) + Unit(goal - mark.P) * gap + Unit(b - mark.P) * .6f;
            float w = Bursting(mark) ? .84f : own < -30 ? .8f : own < -10 ? .7f : .4f;
            w += .3f * p.Is(Stat.Marking) - .35f * p.Strange + (Plays(p, Role.StepsOut) ? .15f : 0);
            if (Dist(mark.P, b) > 30) w *= .4f;
            V at = Lerp(zone, goalSide, Math.Clamp(w + Level[team] switch { 0 => -.7f, 1 => -.6f, 2 => 0, _ => .06f }, 0, .9f));
            // The back line holds its height: nobody lets a forward who stands on his shoulder push him back into his own goal. Only a run in behind is gone along with.
            if (Row(p) == 0 && !Bursting(mark)) at.X = dir * Max(at.X * dir, zone.X * dir - 2);
            return at;
        }

        // Running in behind, by plan or by pace toward the other goal.
        bool Bursting(Player p) => p.RunUntil > Tick || V.Dot(p.Velocity, new V(Direction(p.Team), 0)) > 4;

        // Where a defender stands with nobody to mark: the shape moves with the ball and narrows towards it. The wide men of a
        // front three come back beside the midfield, so that the team defends with eight or nine.
        V Zone(Player p)
        {
            int dir = Direction(p.Team);
            V slot = Station(p);
            var side = sides[p.Team];
            float bx = Ball.P.X * dir, step = 1.8f * side.Mentality + (Hunting(p.Team) ? 5 : 0);
            // A side that counters lets the others come as far as the middle.
            if (side.Plan == Call.Counter) step -= 4 * Math.Clamp(bx / 25, 0, 1);
            // The line steps up together, to leave whoever is behind it offside.
            if (InForce(p.Team, Call.Trap) && Row(p) == 0) step += 10;
            if (Row(p) == 2 && Abs(slot.Y) > 12) slot.X -= 5 * Math.Clamp((18 - bx) / 18, 0, 1);
            // The back line stands some 20 m behind a ball in the middle of the pitch and just inside its own area when the ball is in front of that. The others close up to it.
            float x = Row(p) == 0 ? Max(-42, bx * .68f - 21 + step + (slot.X + 20) * .5f + Idle(p)) : Math.Clamp(bx * .66f + slot.X - 9 + step + Idle(p), -41, 30);
            // The back line keeps the gaps between its men small.
            return new V(dir * x, Math.Clamp(slot.Y * dir * (Row(p) == 0 ? .58f : .8f) + .35f * Ball.P.Y, -30, 30));
        }

        // Share out the attackers, the most dangerous pairing first, so that no two defenders follow the same man.
        void PickMarks(int team, Span<int> mark)
        {
            mark.Fill(-1);
            Span<V> zone = stackalloc V[11];
            for (int i = 1; i < 11; i++) zone[i] = Zone(Players[team * 11 + i]);
            int dir = Direction(team), taken = 0;
            for (int round = 0; round < 10; round++)
            {
                int who = -1, whom = -1;
                float bestRisk = 0;
                for (int j = (1 - team) * 11 + 1; j < (1 - team) * 11 + 11; j++)
                {
                    var a = Players[j];
                    if (a.SentOff || j == Carrier || (taken & (1 << j)) != 0) continue;
                    float danger = Math.Clamp((a.P.X * -dir + End) / (2 * End), 0, 1);
                    for (int i = 1; i < 11; i++)
                    {
                        int id = team * 11 + i;
                        if (mark[i] >= 0 || Players[id].SentOff || id == sides[team].Chaser || id == sides[team].Cover) continue;
                        float far = Dist(a.P, zone[i]);
                        float risk = (Bursting(a) ? 1.6f : 1) * (1 + 2 * danger) / (2 + far);
                        if (far > 18 || risk <= bestRisk) continue;
                        bestRisk = risk;
                        who = i;
                        whom = j;
                    }
                }
                if (who < 0) return;
                mark[who] = whom;
                taken |= 1 << whom;
            }
        }

        // A support position: an angle off the carrier with a clear lane and space around it.
        V Support(Player p, Player carrier, float line, V fallback)
        {
            int dir = Direction(p.Team);
            V best = fallback;
            float bestScore = float.MinValue;
            for (int i = 0; i < 9; i++)
            {
                float a = (i - 4) * .38f;
                for (int r = 0; r < 2; r++)
                {
                    float dist = 9 + 6 * r;
                    V spot = carrier.P + Rotate(new V(dir, 0), a) * dist;
                    if (Abs(spot.Y) > Side - 2 || Abs(spot.X) > End - 3 || spot.X * dir > line - .5f) continue;
                    float lane = 9;
                    for (int n = 0; n < 22; n++)
                    {
                        var o = Players[n];
                        if (o.SentOff || o.Team == p.Team) continue;
                        V rel = o.P - carrier.P, path = spot - carrier.P;
                        float t = Math.Clamp(V.Dot(rel, path) / path.LengthSquared(), 0, 1);
                        lane = Min(lane, Dist(o.P, carrier.P + path * t));
                    }
                    float score = Min(lane, 5) * 1.5f + Min(Space(p.Team, spot), 7) + (spot.X - carrier.P.X) * dir * .25f - Dist(p.P, spot) * .25f;
                    if (score > bestScore) { bestScore = score; best = spot; }
                }
            }
            return best;
        }
    }
}
