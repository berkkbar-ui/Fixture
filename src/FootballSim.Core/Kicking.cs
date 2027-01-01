using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    // Timed strikes: shots, passes, headers and throws. A strike is requested, winds up for a known number of ticks and
    // launches the ball only if the ball is at the striking boot (head, hands) at the contact tick.
    public sealed partial class Match
    {
        static Kick KindFor(Act act) => act switch
        {
            Act.Shoot => Kick.Shot,
            Act.Through => Kick.Through,
            Act.Loft => Kick.Loft,
            Act.Cross => Kick.Cross,
            _ => Kick.Pass
        };

        // A through ball that is chipped flies like a loft and lands in the runner's path.
        static Kick KindFor(in Command c) => c.Action == Act.Through && c.Style is Style.Chip ? Kick.Loft : KindFor(c.Action);

        static Touch TouchFor(Kick k) => k switch
        {
            Kick.Shot or Kick.Volley or Kick.Punt => Touch.Laces,
            Kick.Header => Touch.Header,
            _ => Touch.Instep
        };

        // Foot choice: the angle decides. A ball beside him is played by the foot that is there, and one that has to go across his body to the left by the inside of the right foot, and the other
        // way round. The better foot has the say only where both would do: at a pass within some 8 degrees for a man with two good feet and 25 for one who has a single
        // one, and at a shot within 13 and 45, because the laces send a ball to either side alike.
        static int ChooseFoot(Player p, Kick kind, V face, V ballRel, V toTarget)
        {
            V to = Unit(toTarget);
            float across = Cross2(face, to), better = (p.Foot == 1 ? 1 : -1) * (.15f + .4f * (1 - p.WeakFoot)) * (kind is Kick.Shot or Kick.Volley ? 1.65f : 1);
            // Behind him it is all the way round, on whichever side.
            if (V.Dot(face, to) < 0) across = across < 0 ? -1 : 1;
            return better + across * 1.1f - Cross2(face, ballRel) * 3.2f >= 0 ? 1 : 0;
        }

        // Direction a strike will travel, chosen when it starts so the body can turn toward it.
        V KickDirection(Player p, Kick kind, Command cmd, bool human)
        {
            int dir = Direction(p.Team);
            if (kind is Kick.Shot or Kick.Volley || (kind == Kick.Header && cmd.Action == Act.Shoot))
                return Unit((human ? Sighted(p, cmd.Move, cmd.Assist) : p.PlanDest) - Ball.P);
            if (!human && p.PlanTarget >= 0) return Unit(p.PlanDest - Ball.P);
            if (kind == Kick.Punt) return Unit(new V(dir, 0));
            if (human)
            {
                int id = Pick(p, kind, cmd.Move, cmd.Power, cmd.Action, cmd.Assist);
                return id >= 0 ? Unit(Players[id].P - Ball.P) : cmd.Move == default ? p.Face : Unit(cmd.Move);
            }
            return p.Face;
        }

        void RequestKick(Player p, Command cmd, bool human)
        {
            if (p.Keeper && p.Slide > 0) return;
            bool own = Carrier == p.Id && Dist(p.P, Ball.P) < 2.4f;
            if (p.Id == spent) return;
            // Where he pointed when he let go stays with a kick that waits for the ball. One without any direction takes the next that comes.
            if (human) cmd.Move = p.IntentUntil >= Tick && p.Intent.Action == cmd.Action && p.Intent.Power == cmd.Power && p.Intent.Move != default ? p.Intent.Move : sides[p.Team].Aim;
            if (p.Cooldown > 0 && !own)
            {
                Remember(p, cmd, 40);
                return;
            }
            var asked = cmd;
            // From his own half nobody shoots: he clears it.
            if (human && cmd.Action == Act.Shoot && !p.Holding && Ball.P.X * Direction(p.Team) < -8) cmd = Clearance(cmd);
            Kick kind = KindFor(cmd);
            if (p.Holding) kind = kind is Kick.Shot or Kick.Loft or Kick.Cross ? (p.Keeper ? Kick.Punt : Kick.Throw) : Kick.Throw;
            if (own && (p.Holding || setPiece || Ball.H < Ankle && Dist(p.P, Ball.P) < Leg))
            {
                float power = human ? cmd.Power : p.PlanPower;
                int wind = WindUp(kind, power, cmd.Style);
                StartKick(p, kind, cmd, human, Tick + wind);
                p.Intent = asked;
                if (p.Holding || setPiece) return;
                p.KickStrike += ComeRound(p, wind);
                SetUp(p, p.KickStrike - Tick);
                return;
            }
            // One-touch: meet a ball that is on its way, if it can be reached with a full wind-up.
            if (Carrier >= 0 && !own && Players[Carrier].Team == p.Team) return;
            int minWind = kind == Kick.Shot ? 14 : 11;
            V aimDir = KickDirection(p, kind, cmd, human);
            int k = FindStrike(p, ref kind, minWind, aimDir == default ? p.Face : aimDir);
            if (k > 0)
            {
                bool incoming = Receiver == p.Id || (passer >= 0 && passer / 11 == p.Team);
                if (incoming && !own) Teams[p.Team].OneTouch++;
                StartKick(p, kind, cmd, human, Tick + k);
                p.Intent = asked;
            }
            else Remember(p, asked, Carrier == p.Id ? 100 : 50);
        }

        static Command Clearance(Command shot) => shot with { Action = Act.Loft, Style = Style.Driven, Power = Max(shot.Power, .75f) };

        // Power only rises while the button is down, so an order that asks for more than the last one comes from a button that is still held.
        static bool Held(Player p, Command cmd) => cmd.Action == p.Intent.Action && cmd.Power > p.Intent.Power;

        // A kick that cannot be played yet waits. Whoever still holds the button changes it, but once let go its time runs out.
        void Remember(Player p, Command cmd, int ticks)
        {
            if (p.IntentUntil >= Tick && p.Intent.Action == cmd.Action && !Held(p, cmd)) return;
            p.Intent = cmd;
            p.IntentUntil = Tick + ticks;
        }

        // Ticks more than a wind-up that he needs to come round far enough to play the ball where it is meant to go.
        int ComeRound(Player p, int wind) => (int)(Max(0, Abs(Turn(p.Face, p.KickDir)) - 1.4f - WindTurn * Dt * wind) / WindTurn / Dt);

        // From the top of the backswing to the ball: 25 ms for a pass, 75 ms for the full swing of a shot, a lob or a cross. That long he can still think
        // again after he has let go. Tuned by feel.
        static int Swing(Kick kind) => kind is Kick.Shot or Kick.Loft or Kick.Cross ? 9 : 3;

        // A foot is chosen in the first moments of the backswing, before the picture shows which.
        const int Choosing = 6;

        // While the button is down everything about the kick can change: where it goes, how it is struck and how hard. The leg waits at the top of the
        // backswing for the release. A ball on its way to him does not wait: it is played when it arrives.
        void Charge(Player p, Command order, bool own)
        {
            bool held = Held(p, order);
            V aim = sides[p.Team].Aim;
            // Let go of, it is settled. Only the direction may come a moment after a quick tap.
            if (!held && (p.KickAim != default || aim == default || p.KickKind == Kick.None)) return;
            if (!held) order = p.Intent;
            order.Move = aim;
            p.Intent = order;
            if (order.Action == Act.Shoot && p.KickAct == Act.Loft) order = Clearance(order);
            (p.KickPower, p.KickAim, p.KickStyle) = (order.Power, order.Move, order.Style);
            if (own && !p.Holding) p.KickKind = KindFor(order);
            p.KickGiveGo = order.GiveGo && p.KickKind is Kick.Pass or Kick.Through;
            Commit(p, order);
            if (Tick - p.KickStart <= Choosing && p.KickKind is not (Kick.Header or Kick.Throw)) p.KickFoot = ChooseFoot(p, p.KickKind, p.Face, Ball.P - p.P, p.KickDir);
            if (!own) return;
            int swing = Swing(p.KickKind), ready = Math.Max(Tick + swing, p.KickStart + WindUp(p.KickKind, p.KickPower, p.KickStyle));
            p.KickStrike = ready + (p.Holding || setPiece ? 0 : ComeRound(p, ready - Tick));
        }

        // First tick at which the ball can be met with the requested technique, or -1.
        int FindStrike(Player p, ref Kick kind, int minWind, V aimDir)
        {
            var b = Ball;
            float speed = Len(p.Velocity);
            for (int k = 1; k <= 78; k++)
            {
                b.Step();
                if (k < minWind) continue;
                Kick at = b.H > 1.3f ? Kick.Header : b.H > .36f ? Kick.Volley : kind;
                if (at == Kick.Header && b.H > 2.45f + .12f * p.Is(Stat.Jumping)) continue;
                // He does not commit to a ball for which his last steps cannot turn his run in time (see KickMotion). The body turns toward the strike direction at the wind-up turn rate (see KickMotion).
                float turnAngle = Turn(p.Face, aimDir);
                V face = Unit(Rotate(p.Face, Math.Clamp(turnAngle, -8 * Dt * k, 8 * Dt * k)));
                int foot = ChooseFoot(p, at, p.Face, Ball.P - p.P, aimDir);
                V need = b.P - ContactPoint(default, face, foot, at);
                float t = k * Dt, run = Dist(p.P, need);
                float can = p.Reach(speed, t) + .12f;
                if (run <= can && Dist(p.P + p.Velocity * t, need) <= .5f * Stretch * t * t + .16f)
                {
                    kind = at;
                    return k;
                }
            }
            return -1;
        }

        void StartKick(Player p, Kick kind, Command cmd, bool human, int strike)
        {
            if (!human)
            {
                cmd.Power = p.PlanPower;
                // The computer picks its place as it begins to swing, so its body gives that away like anybody's.
                if (kind is Kick.Shot or Kick.Volley || kind == Kick.Header && cmd.Action == Act.Shoot) p.PlanDest = Sight(p, kind);
            }
            p.KickPower = cmd.Power;
            p.KickKind = kind;
            p.KickStart = Tick;
            p.KickStrike = strike;
            p.KickAct = cmd.Action;
            p.KickHuman = human;
            p.KickAim = cmd.Move;
            p.KickAssist = cmd.Assist;
            p.KickGiveGo = human && cmd.GiveGo && kind is Kick.Pass or Kick.Through;
            p.KickStyle = cmd.Style;
            p.KickTarget = -1;
            if (human) Commit(p, cmd);
            else p.KickDir = KickDirection(p, kind, cmd, false) is var way && way == default ? p.Face : way;
            if (kind is Kick.Shot or Kick.Cross) p.KickFeint = Rand() - Rand();
            V rel = Ball.P - p.P;
            p.KickFoot = kind is Kick.Header or Kick.Throw ? p.Foot : ChooseFoot(p, kind, p.Face, rel, p.KickDir);
            (p.Intent, p.IntentUntil) = (cmd, -1);
        }

        // Settles whom a person's kick is for and which way the body has to turn for it.
        void Commit(Player p, in Command order)
        {
            bool shoots = p.KickKind is Kick.Shot or Kick.Volley || order.Action == Act.Shoot && p.KickKind != Kick.Loft;
            p.KickTarget = shoots ? -1 : Pick(p, p.KickKind, order.Move, order.Power, order.Action, order.Assist);
            V way = !shoots && p.KickTarget < 0 ? order.Move == default ? p.Face : Unit(order.Move) : KickDirection(p, p.KickKind, order, true);
            p.KickDir = way == default ? p.Face : way;
        }

        // How fast a man on the ball comes round as he swings, in radians a second.
        const float WindTurn = 11;

        // The last touch before a kick rolls the ball to where the standing leg will be beside it. From there on it is on its own, and the body goes to it.
        // A ball that no leg of his gets to he has to run to first.
        void SetUp(Player p, int ticks)
        {
            if (Dist(Ball.P, p.P) > Stretched) return;
            float time = ticks * Dt, angle = Turn(p.Face, p.KickDir), round = WindTurn * time;
            V face = Unit(Rotate(p.Face, Math.Clamp(angle, -round, round)));
            V move = ContactPoint(p.P + p.Velocity * (.85f * time), face, p.KickFoot, p.KickKind) - Ball.P, way = Unit(move);
            Ball.Play(way * Min(Ball.Push(Len(move), time, way), 11));
            Touched(p, Foot(p), 4);
        }

        // Ticks from one small touch to the next.
        const int Nudge = 10;

        // Whether the ball will not be where the boot can meet it in so many ticks, given how far he can still step towards it.
        bool Astray(Player p, int k)
        {
            float time = k * Dt, angle = Turn(p.Face, p.KickDir), round = WindTurn * time;
            V face = Unit(Rotate(p.Face, Math.Clamp(angle, -round, round))), need = Ball.After(k).P - ContactPoint(default, face, p.KickFoot, p.KickKind);
            return Dist(p.P + p.Velocity * time, need) > .5f * Stretch * time * time + .16f;
        }

        // Body during the wind-up: decelerate into the strike, turn toward its direction and plant beside the ball.
        void KickMotion(Player p, Command order)
        {
            int k = Math.Max(0, p.KickStrike - Tick);
            bool own = Carrier == p.Id;
            if (p.KickHuman && Restyle(p, order, k, own)) return;
            // Where a set piece goes and how it is struck was settled when its run-up began.
            if (p.KickHuman && RunsUp) p.KickPower = Max(p.KickPower, routine.Order.Power);
            else if (p.KickHuman && State == Phase.Play) Charge(p, order, own);
            k = Math.Max(0, p.KickStrike - Tick);
            // A longer backswing needs the ball a little further on: another small touch when it would not lie there by itself, no more often than in a dribble.
            if (own && !p.Holding && !setPiece && k > 0 && Tick - p.TouchTick >= Nudge && Astray(p, k)) SetUp(p, Math.Max(k, Nudge));
            if (!own && Carrier >= 0)
            {
                // Someone else took the ball: abandon the strike.
                p.KickKind = Kick.None;
                p.Cooldown = 12;
                Teams[p.Team].Whiffs++;
                p.Move(order, Ball.P);
                return;
            }
            float angle = Turn(p.Face, p.KickDir);
            float turn = Dt * (own ? WindTurn : 8f);
            p.Face = Unit(Rotate(p.Face, Math.Clamp(angle, -turn, turn)));
            if (p.Holding)
            {
                // Two slow steps with the ball in his hands.
                V want = p.Face * Min(1.6f, Len(p.Velocity));
                p.Shove(Limit(want - p.Velocity, Studs * Dt));
            }
            else
            {
                // Meet the ball: steer so the contact point coincides with the ball at the strike tick.
                var b = Ball.After(k);
                V face = Unit(Rotate(p.Face, Math.Clamp(angle, -turn * k, turn * k)));
                V need = b.P - (ContactPoint(default, face, p.KickFoot, p.KickKind));
                V want = Limit((need - p.P) / Max(1, k) / Dt, p.Pace);
                p.Shove(Limit(want - p.Velocity, Stretch * Dt));
            }
            p.Force = default;
            p.StepInto(p.KickFoot, k);
            p.Travel();
            p.Cooldown--;
        }

        void Strike(Player p)
        {
            var kind = p.KickKind;
            bool own = Carrier == p.Id;
            V contact = ContactPoint(p.P, p.Face, p.KickFoot, kind);
            float miss = Dist(Ball.P, contact);
            // His own ball is not quite there yet: a stutter step, and he waits for it.
            if (own && !p.Holding && !setPiece && miss > .3f && p.KickStrike - p.KickStart < 60) { p.KickStrike += 3; return; }
            bool height = kind switch
            {
                Kick.Header => Ball.H > 1.15f && Ball.H < 2.55f + .12f * p.Is(Stat.Jumping),
                Kick.Volley => Ball.H is > .2f and < 1.55f,
                Kick.Throw or Kick.Punt => p.Holding,
                _ => Ball.H < .5f
            };
            if (!p.Holding && (miss > (kind is Kick.Volley or Kick.Header ? .55f : .45f) || !height))
            {
                Log?.Invoke($"t{Tick} p{p.Id} MISS {kind} miss {miss:F2} ballH {Ball.H:F2} own {own} speed {Len(Ball.Velocity):F1} last {Last} carrier {Carrier}");
                // Swing and miss: the animation plays out without contact.
                p.KickKind = Kick.None;
                p.Cooldown = 16;
                Teams[p.Team].Whiffs++; Teams[p.Team].Misses++;
                return;
            }
            if (kind == Kick.Header && Outjumped(p))
            {
                p.KickKind = Kick.None;
                p.Cooldown = 16;
                return;
            }
            if ((offside & (1 << p.Id)) != 0)
            {
                p.KickKind = Kick.None;
                Tell(Moment.Offside, p.Id);
                Stop(1 - p.Team, Ball.P, false, OffsideStop);
                return;
            }
            // Physical contact: the boot (or head or hands) reaches the ball where it is.
            V strikeBall = Ball.P; float strikeH = Ball.H;
            LaunchBall(p, kind);
            float contactH = kind switch { Kick.Header => 1.75f, Kick.Throw or Kick.Punt => Ball.H, Kick.Volley => Ball.H, _ => R };
            Contacted?.Invoke(new ContactEvent(Tick, p.Id, kind, false, kind is Kick.Throw or Kick.Punt ? Ball.P : contact, contactH,
                strikeBall, strikeH, p.Face, Unit(Ball.Velocity), p.KickFoot));
            p.KickKind = Kick.None;
            p.KickResult = 0;
        }

        // What a man brings to a duel in the air: the leap, the timing, and the shoulders to make room for both.
        static float InTheAir(Player p) => .14f * p.Is(Stat.Jumping) + .06f * p.Is(Stat.Heading) + .06f * p.Is(Stat.Strength) + (p.Has(Talent.Tower) ? .15f : 0);

        // Two men go up for the same ball. That, and being on the side it comes from, decide who gets his head to it.
        bool Outjumped(Player p)
        {
            for (int i = (1 - p.Team) * 11 + 1; i < (1 - p.Team) * 11 + 11; i++)
            {
                var o = Players[i];
                if (o.KickKind != Kick.Header || o.KickStrike < Tick || o.KickStrike > Tick + 10 || V.DistanceSquared(o.P, p.P) > 1.4f) continue;
                // In front of a goal the defender faces the ball and the attacker has to find it on the run. Anywhere else nobody has that advantage, least of all for having
                // jumped a moment sooner.
                int dir = Direction(p.Team);
                float nearer = V.Dot(o.P - p.P, Unit(Ball.Velocity)), facing = InBox(p.P, dir) ? -.18f : InBox(p.P, -dir) ? .18f : 0;
                return Rand() > Math.Clamp(.5f + facing + InTheAir(p) - InTheAir(o) + .3f * nearer, .1f, .9f);
            }
            return false;
        }

        // The ball leaves the boot, head or hands: book-keeping common to every strike, then a shot or a pass.
        void LaunchBall(Player p, Kick kind)
        {
            int t = p.Team;
            var stats = Teams[t];
            if (passer >= 0 && passer != p.Id && passer / 11 == t) stats.Completed++;
            Carrier = -1;
            Last = p.Id;
            Receiver = passer = shooter = striker = -1;
            if (p.Keeper && kind is Kick.Throw or Kick.Punt) released = Tick + Reflex;
            offside = 0;
            var origin = restartKind;
            bool aimed = Aimed;
            spent = setPiece ? p.Id : -1;
            restartKind = Phase.Play;
            setPiece = false;
            p.Holding = false;
            Selected[t] = p.Id;
            sides[t].Lets = 0;
            sides[t].Handed = p.KickHuman ? Unit(sides[t].Aim) : default;
            p.LastAction = Tick;
            p.Contact = TouchFor(kind);
            p.Cooldown = FollowThrough(kind);
            p.Decision = Tick + 28 + (int)(Min(Space(t, p.P), 8) * 3);
            float composure = Composed(p, kind);
            if (aimed && kind == Kick.Shot) ShootFreeKick(p, composure * p.Rate(Stat.FreeKicks));
            else if (aimed && kind == Kick.Cross) Deliver(p, composure * p.Rate(origin == Phase.Corner ? Stat.Crossing : Stat.FreeKicks));
            else if (kind == Kick.Shot || kind is Kick.Volley or Kick.Header && p.KickAct == Act.Shoot)
                Shoot(p, kind, composure);
            else
                Send(p, kind, composure);
            if (steady && p.Id == watching) departure = (Ball, Receiver, shooter == p.Id);
            // A shot as well as a pass: who stands offside when it is struck may not put the rebound in.
            if (origin is not (Phase.Throw or Phase.Corner or Phase.GoalKick)) FlagOffside(p);
        }

        // How cleanly he can strike the ball here. What he makes of it depends on the kind of kick.
        float Composed(Player p, Kick kind)
        {
            float pressure = Max(0, 1 - Space(p.Team, p.P) / 4);
            bool weak = p.KickFoot != p.Foot && kind is not (Kick.Header or Kick.Throw);
            return p.Balance * (weak ? .78f + .22f * p.WeakFoot : 1)
                * (1 - (.34f - .25f * p.Is(Stat.Composure)) * pressure) * (kind == Kick.Volley ? .86f : kind == Kick.Header ? .82f : 1)
                * (1 - .1f * Len(p.Velocity) / 8);
        }

        // The books and the keeper's view of a shot as it leaves the boot.
        void CountShot(Player p, Kick kind, float composure)
        {
            RecordAttempt(p, kind, composure);
            shooter = p.Id;
            shotTick = Tick;
            Face(Players[(1 - p.Team) * 11]);
        }

        void RecordAttempt(Player p, Kick kind, float composure, V? origin = null)
        {
            V from = origin ?? Ball.P;
            int t = p.Team, dir = Direction(t);
            float distance = Dist(from, new V(dir * End, 0));
            var stats = Teams[t];
            stats.Shots++;
            // How often such a shot goes in, fitted to 13000 of them. The value by which the computer decides is a good deal lower from far out, because it knows no luck.
            float xg = Xg(from, t, composure);
            stats.Xg += kind == Kick.Header ? .43f * xg : Min(.95f, Min(3.9f * xg, .03f + 1.78f * xg));
            stats.ShotDistance += distance;
            if (InBox(from, dir)) stats.ShotsInBox++;
            if (distance > 20) stats.LongShots++;
            if (kind == Kick.Header) stats.Headers++;
            if (kind == Kick.Volley) stats.Volleys++;
            striker = p.Id;
        }

        // His standing for a shot of a kind from a distance, in steps from 75: finishing in the box, long shots from outside it.
        static float Marksman(Player p, Kick kind, float distance) => kind switch
        {
            Kick.Volley => 1.6f * p.Is(Stat.Volleys),
            Kick.Header => 1.6f * p.Is(Stat.Heading),
            _ => 1.25f * p.Is(Stat.Finishing) + (1.1f * p.Is(Stat.LongShots) - 1.25f * p.Is(Stat.Finishing)) * Math.Clamp((distance - 15) / 5, 0, 1)
        };

        // How exactly the computer points, where a person has his thumb: the usual miss, as a share of a full miss. What the foot then makes of it is the same for both.
        const float Thumb = .25f;

        // Where on the goal line a person aims. Manual: exactly along the stick, whatever is there. Assisted: up and down on the stick go from the way he faces to the corners.
        // Nobody chooses a corner for him.
        V Sighted(Player p, V aim, Assist assist)
        {
            float end = Direction(p.Team) * End;
            V way = aim == default || assist == Assist.Assisted ? p.Face : Unit(aim);
            // Turned away from the goal he plays it that way, unless he has help.
            bool goalward = way.X * end > .2f * End;
            float across = goalward ? Ball.P.Y + way.Y * (end - Ball.P.X) / way.X : 0;
            if (assist == Assist.Assisted)
            {
                float corner = Min(1, Abs(aim.Y) * 1.3f);
                return new V(end, Math.Clamp(across, -2, 2) * (1 - corner) + Sign(aim.Y) * corner * 2.7f);
            }
            if (!goalward) return Ball.P + way * 25;
            return new V(end, across);
        }

        void Shoot(Player p, Kick kind, float composure)
        {
            int t = p.Team, dir = Direction(t);
            V toGoal = new V(dir * End, 0) - Ball.P;
            float distance = Len(toGoal), eye = Marksman(p, kind, distance);
            composure *= Player.Rate(eye);
            CountShot(p, kind, composure);
            // From long range a shot at full pace gives accuracy away: about one in three is on target from 25 m.
            float beyond = Max(0, distance - 16), spread = (.7f + distance * .29f + .033f * beyond * beyond) * (1.65f - composure) * (1 - .19f * eye) * .36f;
            float error = Math.Clamp((Rand() + Rand() + Rand() - 1.5f) * 2 * spread, -Post * 2.2f, Post * 2.2f);
            float power = p.KickPower, coming = V.Dot(Ball.Velocity, Unit(toGoal));
            var shot = Technique(p, kind, distance, power, composure);
            // Every second one stays within this much of where it is meant to go.
            straying = new V(.67f, .15f) * (spread * shot.Error);
            float height = shot.Height + (Rand() + Rand() - 1) * spread * shot.Error * .55f;
            Ball.Spin = shot.Spin;
            Ball.Top = shot.Top;
            V target = p.KickHuman ? Sighted(p, p.KickAim, p.KickAssist) : p.PlanDest + new V(0, (Rand() + Rand() - 1) * 2.4f * Thumb * dir);
            target += Left(Unit(target - Ball.P)) * (error * shot.Error);
            // A header pressed down hits the ground a few steps in front of the line.
            if (kind == Kick.Header && p.KickStyle == Style.Low) (target, height) = (Lerp(Ball.P, target, Math.Clamp(1 - 2.5f / distance, .3f, 1)), R);
            // The run-up adds a little, and a ball that comes towards him springs back on top of that, up to what the hardest strikers reach: about 120 km/h, or 135
            // with a full backswing. A chip is only lifted.
            float speed = p.KickStyle == Style.Chip ? shot.Speed : kind == Kick.Header ? Off(Head, Skull, shot.Speed + .3f * Len(p.Velocity), coming)
                : Min(Off(Shank, Boots, shot.Speed / Ratio, coming) + .1f * Len(p.Velocity), p.KickStyle == Style.Power ? 37.5f : 33.5f);
            Ball.Launch(target, Max(R, height), Max(6, speed));
            TrackShot(dir);
        }

        // What strikes the ball: how much of the leg is behind the boot, 2.29 +- 0.19 kg in instep kicks, and how much of the body behind the forehead, about 5 kg with a stiff
        // neck; and what comes back of the speed with which they meet, 0.67 to 0.75 for the boot and 0.7 +- 0.11 for the head (docs/realism.md).
        const float Shank = 2.29f, Boots = .7f, Head = 5, Skull = .7f;
        // From the speed of the foot to that of a ball that lies still: 1.43, and 1.39 to 1.48 was measured.
        const float Ratio = Shank * (1 + Boots) / (Shank + Ball.Mass);

        // How fast a ball leaves something of a mass that hits it at a speed, both along the way it is sent, when it came along that way at another speed (below 0: towards it).
        static float Off(float mass, float e, float speed, float coming) => (mass * (1 + e) * speed + (Ball.Mass - e * mass) * coming) / (mass + Ball.Mass);

        readonly struct ShotShape
        {
            public readonly float Speed, Height, Spin, Top, Error;
            public ShotShape(float speed, float height, float spin, float top, float error)
            {
                Speed = speed; Height = height; Spin = spin; Top = top; Error = error;
            }
        }

        // How high a ball struck with this power crosses the goal line, for everybody alike: along the ground with a tap, under the bar with four fifths. With everything he has he
        // leans back, and from far out about every second one goes over. By feel.
        static float Rises(float power, float distance) => .25f + 1.3f * power + 5 * Max(0, power - .85f) * Min(1, distance / 18);

        // How each way of striking the ball leaves the boot: horizontal speed, height at the goal line, spin, and its share
        // of the usual error.
        ShotShape Technique(Player p, Kick kind, float distance, float power, float composure)
        {
            // The inside of the right foot bends the ball to the left, that of the left foot to the right.
            float inside = p.KickFoot == 1 ? Bend(p) : -Bend(p);
            float rises = Rises(power, distance), hard = 1 + .075f * p.Is(Stat.ShotPower);
            // Speed here is that of his forehead, not of the ball. Headed at goal: hard to place with a man climbing all over him. Pressed down it bounces in front of the line.
            if (kind == Kick.Header) return new ShotShape(5 + 2.5f * power, p.KickStyle == Style.Low ? R : .3f + 1.7f * power, 0, 0, Space(p.Team, p.P) < 1.2f ? 3 : 1.9f);
            if (kind == Kick.Volley) return new ShotShape((18 + 10 * power + 3 * composure) * hard, rises, 6 * inside, 12, 1.1f);
            return p.KickStyle switch
            {
                Style.Finesse => new ShotShape((15.5f + 7 * power + 3 * composure) * hard, rises + .2f, 50 * inside, 8, .68f * (1 - .08f * p.Is(Stat.Curve)) * (p.Has(Talent.Curler) ? .75f : 1)),
                Style.Low => new ShotShape((19 + 9 * power + 2 * composure) * hard, .18f, 4 * inside, 25, .9f),
                Style.Power => new ShotShape((24 + 9 * power + 2 * composure) * hard, rises + .1f, 0, 0, p.Has(Talent.Hammer) ? .95f : 1.35f),
                // Over the keeper and down under the bar.
                Style.Chip => new ShotShape(Math.Clamp(4.8f + distance * .40f + 2 * (power - .6f), 6, 13), .8f, 0, -30, .8f),
                _ => new ShotShape((16 + power * 10 + composure * 3) * hard, rises, 9 * inside, 10, 1)
            };
        }

        // How much a man bends the ball, as a share of the usual.
        static float Bend(Player p) => (1 + .4f * p.Is(Stat.Curve)) * (p.Has(Talent.Curler) ? 1.15f : 1);

        // Where the computer aims, which a person says with the stick.
        V Sight(Player p, Kick kind)
        {
            V goal = new V(Direction(p.Team) * End, 0);
            return goal + new V(0, ShotAim(p, kind, goal - Ball.P, Dist(goal, Ball.P)));
        }

        // The side of the goal that the keeper leaves open.
        float ShotAim(Player p, Kick kind, V toGoal, float distance)
        {
            var keeper = Players[(1 - p.Team) * 11];
            float corner = 3.05f;
            // Nobody aims beside the post when the goalkeeper is nowhere near: from three metres beside the way to the goal on he goes for less of the corner,
            // from seven on hardly for any of it. By feel.
            float along = Math.Clamp(V.Dot(keeper.P - Ball.P, toGoal) / (distance * distance), 0, 1), beside = Dist(keeper.P, Ball.P + toGoal * along);
            corner *= 1 - .65f * Math.Clamp((beside - 3) / 4, 0, 1);
            float aim = keeper.P.Y - Ball.P.Y * .12f > 0 ? -corner : corner;
            if (kind == Kick.Header) return aim;
            // Compare shooting corridors at the predicted time of interception.
            float best = float.NegativeInfinity;
            // Five places across the goal, not three: he can pick a post, a half or the middle.
            for (int lane = -2; lane <= 2; lane++)
            {
                float y = lane * 1.45f * Direction(p.Team);
                float value = Corridor(p.Team, toGoal + new V(0, y), distance) + .32f * Min(2, Abs(y - keeper.P.Y)) - .08f * Abs(y);
                // From a wide angle the far post is the longer way round the keeper.
                if (Abs(Ball.P.Y) > 8) value += .12f * Sign(y) * -Sign(Ball.P.Y);
                value += .04f * (Rand() - .5f);
                if (value > best) { best = value; aim = y; }
            }
            return aim;
        }

        // Clearance (at most 3 m) between a shot along the ray and the nearest defender who could step into it.
        float Corridor(int team, V ray, float distance)
        {
            float clearance = 3;
            for (int i = 0; i < 22; i++)
            {
                var defender = Players[i];
                if (defender.Team == team || defender.SentOff) continue;
                V rel = defender.P - Ball.P;
                float fraction = V.Dot(rel, ray) / Max(.01f, ray.LengthSquared());
                if (fraction <= 0 || fraction > 1) continue;
                V drift = defender.Velocity * Min(.28f, distance * fraction / 24);
                clearance = Min(clearance, Len(rel + drift - ray * fraction) - (defender.Keeper ? .8f : .36f));
            }
            return clearance;
        }

        void TrackShot(int dir)
        {
            onFrame = OnTarget(dir);
            if (onFrame) Teams[striker / 11].ShotsOnTarget++;
        }

        // Whether the flight crosses the goal mouth, including lift, drag and spin.
        bool OnTarget(int dir)
        {
            var probe = Ball;
            // A spinning rebound can briefly travel back out from a post,
            // then curl across the line. Follow it until the whole ball is out.
            for (int i = 0; i < 480; i++)
            {
                probe.Step();
                if (Abs(probe.P.X) > End + R) return dir * probe.P.X > 0 && probe.InMouth;
                if (Abs(probe.P.Y) > Side + R || probe.Velocity == default && probe.H <= R && probe.Lift <= 0) break;
            }
            return false;
        }

        static bool Airborne(Kick kind) => kind is Kick.Loft or Kick.Cross or Kick.Punt;

        // His standing for a pass of a kind over a distance, in steps from 75.
        static float Passer(Player p, Kick kind, float d)
        {
            if (kind == Kick.Header) return p.Is(Stat.Heading);
            if (kind == Kick.Cross) return p.Is(Stat.Crossing);
            if (kind is Kick.Throw or Kick.Punt) return p.Keeper ? p.Is(Stat.Distribution) : 0;
            float feet = p.Is(Stat.ShortPassing) + (p.Is(Stat.LongPassing) - p.Is(Stat.ShortPassing)) * Math.Clamp((d - 18) / 10, 0, 1);
            // Threading a ball takes an eye for the gap as much as a foot.
            return kind == Kick.Through ? .5f * (feet + p.Is(Stat.Vision)) : feet;
        }

        // The passing family: destination, technique and pace.
        void Send(Player p, Kick kind, float composure)
        {
            int t = p.Team;
            bool air = Airborne(kind);
            V dest = Destination(p, kind, out int id, out float pace);
            V delta = new V(Math.Clamp(dest.X, -End + .5f, End - .5f), Math.Clamp(dest.Y, -Side + .5f, Side - .5f)) - Ball.P;
            float d = Len(delta), feel = Passer(p, kind, d);
            composure *= Player.Rate(feel);
            // How fast it still is when it gets there, in m/s, by feel: a short pass is played softer than a long one, and one into empty space runs out soon after.
            // What nobody stops goes on for about 1.5 m for each of them.
            // Held longer than it takes to find that man, it comes to him harder; barely touched, softer.
            float firm = 1.5f + 2.5f * Math.Clamp(p.KickPower - Reaching(d, air), -.4f, .5f);
            float residual = id < 0 ? Runs : kind == Kick.Through ? 4.5f + firm : 5.4f + .13f * Min(d, 20) + firm;
            if (p.KickStyle == Style.Driven && !air) residual += kind == Kick.Through ? 2 : 3;
            float launch = kind switch
            {
                Kick.Throw => Max(7, Sqrt(d * Gravity * .9f)),
                Kick.Punt => Max(18, Sqrt(d * 10.5f)),
                Kick.Loft when id >= 0 && p.KickHuman && p.KickAct == Act.Through => ChipPace(Players[id], dest, d),
                Kick.Loft when p.KickStyle != Style.Driven => Loft(d) * (p.KickStyle == Style.High ? .9f : 1),
                Kick.Cross when p.KickStyle == Style.High => Loft(d),
                _ when air => Whip(d),
                _ => Launch(d, residual)
            };
            if (pace > 0) launch = pace;
            // The boot can only send the ball within about 90 degrees of where the body faces.
            // The outside of the boot and the heel help a little further round than a right angle.
            const float widest = 1.35f;
            bool boot = kind is not (Kick.Throw or Kick.Punt) && delta.LengthSquared() > .01f;
            float round = boot ? Abs(Turn(p.Face, delta)) : 0;
            // Whoever stands further round than that does not get it, so it is only laid off as far as the button was held, not hit across the pitch.
            if (!air && round > widest + .1f) launch = Min(launch, Launch(Held(p, kind), Runs));
            if (round > widest) composure *= .8f;
            float err = (Rand() + Rand() - 1) * (.13f + .6f * (1 - composure)) * .3f * (air ? 1.8f : 1);
            // A measured lob to a chosen man uses the inside of the boot. Keep the
            // effects of pressure, weak foot and long passing ability.
            if (kind == Kick.Loft && p.KickHuman && id >= 0 && p.KickStyle is Style.Normal or Style.Chip)
                err *= 1 - .5f * composure;
            if (p.KickStyle == Style.Driven) err *= 1.35f;
            err *= 1 - .19f * feel;
            if (kind == Kick.Cross && p.Has(Talent.Server) || kind != Kick.Cross && d > 23 && p.Has(Talent.Switcher)) err *= .65f;
            // Hands can hurry it too.
            if (kind is Kick.Throw or Kick.Punt && p.Keeper && p.KickStyle == Style.Driven) launch *= 1.3f;
            if (!p.KickHuman) err += (Rand() + Rand() - 1) * .2f * Thumb;
            V aimed = Rotate(delta, err);
            float off = Turn(p.Face, aimed);
            if (boot && Abs(off) > widest) aimed = Rotate(p.Face, Sign(off) * widest) * d;
            float reach = Len(aimed);
            Ball.Spin = Ball.Top = 0;
            if (kind == Kick.Header)
            {
                // Down to a team-mate's feet, or up and away.
                bool away = p.KickAct is Act.Loft or Act.Cross;
                Ball.Velocity = Unit(aimed) * (away ? 9 + 4 * Rand() : Math.Clamp(1.1f * reach, 6, 13));
                Ball.Lift = away ? 4.5f + 2 * Rand() : 1;
                if (away) id = -1;
            }
            else if (kind == Kick.Throw || kind == Kick.Punt || air)
            {
                // Backspin holds a lob up; a cross bends with the foot that struck it.
                if (air) Ball.Top = -22;
                if (kind == Kick.Cross) { Ball.Spin = (p.KickFoot == 1 ? 26 : -26) * Bend(p); Ball.Top = 0; }
                float height = kind switch { Kick.Cross => p.KickStyle switch { Style.Low => .6f, Style.High => 2.2f, _ => 1.7f }, Kick.Throw => .7f, Kick.Loft => .8f, _ => R };
                // The bouncing lob comes down early and runs on.
                if (kind == Kick.Loft && p.KickStyle == Style.Driven) { aimed *= .72f; reach *= .72f; height = R; Ball.Top = 0; }
                // A keeper's kick goes only as far as his leg sends it.
                Ball.Launch(Ball.P + aimed, height, Min(p.Keeper && kind != Kick.Throw ? 23.5f + 3.7f * p.Is(Stat.KickLength) : 28, launch * (1 + reach * .003f)));
            }
            else
            {
                Ball.Velocity = Unit(aimed) * Min(26, launch);
                Ball.Lift = 0;
            }

            through = kind == Kick.Through || p.KickAct == Act.Through;
            if (id >= 0) Receiver = Selected[t] = id;
            // Played into space: whoever gets there first is the next to steer.
            else Selected[t] = Fastest(p, Ball.P + Unit(delta) * Min(d, 30));
            passer = p.Id;
            var stats = Teams[t];
            stats.Attempts++;
            if (kind == Kick.Cross) stats.Crosses++;
            if (kind == Kick.Through) stats.Throughs++;
            if (p.KickGiveGo || !p.KickHuman && p.PlanAct == Act.Pass && giveGo == p.Id) StartGiveAndGo(p, p.KickStyle == Style.Driven && id >= 0 ? Players[id] : null);
            p.PlanTarget = -1;
        }

        // The team-mate who is first at a point and free to go there: not one who has begun a kick of his own accord.
        int Fastest(Player p, V spot)
        {
            int best = p.Id;
            float first = float.MaxValue;
            for (int i = p.Team * 11 + 1; i < p.Team * 11 + 11; i++)
            {
                if (i == p.Id || Players[i].SentOff || Players[i].Kicking(Tick) || Arrive(Players[i], spot, .6f, 0) is var there && there >= first) continue;
                (first, best) = (there, i);
            }
            return best;
        }

        // Metres a second that a ball played into space still has where it was sent: it lies still some four metres further on.
        const float Runs = 3;

        // Where a pass is meant to go, and to whom (-1 when it is played into space). pace: how fast it has to leave the boot for that, or 0 if that is up to the kind of kick.
        V Destination(Player p, Kick kind, out int id, out float pace)
        {
            pace = 0;
            int t = p.Team, dir = Direction(t);
            bool human = p.KickHuman, air = Airborne(kind);
            if (!human && p.PlanTarget >= 0 && p.PlanTarget / 11 == t && !Players[p.PlanTarget].SentOff)
            {
                id = p.PlanTarget;
                if (p.PlanAct == Act.Through || kind == Kick.Cross || Players[id].Keeper) return p.PlanDest;
                return Meeting(p, Players[id], air);
            }
            if (!human && kind == Kick.Header && p.KickAct == Act.Loft) { id = -1; return p.PlanDest; }
            if (!human && kind == Kick.Punt)
            {
                id = Choose(p, new V(dir, 0), false);
                return id >= 0 ? Players[id].P + new V(dir * 6, 0) : Ball.P + new V(dir * 45, 0);
            }
            V aim = p.KickAim == default ? p.Face : Unit(p.KickAim);
            // For a person that was settled as he let go of the button.
            id = human ? p.KickTarget : Choose(p, aim, false);
            if (id >= 0)
            {
                var q = Players[id];
                if (kind == Kick.Cross) return new V(dir * 44, Math.Clamp(q.P.Y, -6, 6));
                bool helped = human && p.KickAssist == Assist.Assisted && p.KickStyle is (Style.Normal or Style.Chip);
                if (helped && kind == Kick.Through)
                {
                    V lead = Lead(p, q, out pace);
                    // A marked man is found nearer his feet, where the other one can still get there.
                    if (Space(q.Team, q.P) < 1.5f) { lead = Lerp(lead, q.P + q.Velocity * .3f, .45f); pace = 0; }
                    return lead;
                }
                if (helped && kind == Kick.Loft) return Drop(p, q, p.KickAct == Act.Through);
                if (kind == Kick.Through || p.KickAct == Act.Through) return ThroughSpace(p, q, p.KickPower);
                return Meeting(p, q, air);
            }
            if (kind == Kick.Cross) return new V(dir * 44, Ball.P.Y * .2f);
            // Pass into space along the stick: the hold sets the distance.
            return Ball.P + aim * Held(p, kind);
        }

        // How long the button is held for a man at this distance: whoever is meant is chosen by the same measure (see Choose).
        static float Reaching(float distance, bool air) => Math.Clamp((distance - (air ? 14 : 6)) / 30, 0, 1);

        // How far into space a ball goes for as long as the button was held, in metres.
        static float Held(Player p, Kick kind) => kind switch
        {
            Kick.Throw => 8 + 16 * p.KickPower,
            Kick.Punt => 55,
            _ => Airborne(kind) ? 16 + 26 * p.KickPower : 9 + 23 * p.KickPower
        };

        void FlagOffside(Player p)
        {
            if (Practice) return;
            int dir = Direction(p.Team);
            float line = Line(p.Team);
            for (int i = 0; i < 22; i++)
            {
                var mate = Players[i];
                if (!mate.SentOff && mate.Team == p.Team && mate.Id != p.Id && mate.P.X * dir > line) offside |= 1 << mate.Id;
            }
        }

        // Give-and-go: the passer bursts forward for the return ball. With a driven pass he follows it instead, and comes to the side of whoever gets it.
        void StartGiveAndGo(Player p, Player? after)
        {
            int dir = Direction(p.Team);
            V goal = new V(p.P.X + dir * 16, p.P.Y * .7f);
            if (after != null) goal = after.P + new V(dir * 3, (p.P.Y >= after.P.Y ? 5 : -5));
            p.Dart(new V(dir * Math.Clamp(goal.X * dir, -End + 3, End - 6), Math.Clamp(goal.Y, -Side + 2, Side - 2)), Tick + 200);
            sides[p.Team].GiveGoFrom = p.Id;
            sides[p.Team].GiveGoUntil = Tick + 240;
            Teams[p.Team].GiveAndGo++;
        }
        int giveGo = -1;

    }
}
