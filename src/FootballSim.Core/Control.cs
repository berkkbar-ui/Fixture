using System;
using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    // One pending edge per controller, consumed on a valid contact or switch.
    public struct ActionBuffer
    {
        public const int Lifetime = 18;
        public Act Pending { get; private set; }
        public int Remaining { get; private set; }
        public void Queue(Act action)
        {
            Pending = action;
            Remaining = Lifetime;
        }

        // A kick stays pending until it is played, a word to a team-mate is heard at once.
        public Act Read(bool available)
        {
            if (Remaining == 0) return Act.None;
            var action = Pending;
            if (--Remaining == 0 || (available && action == Act.Switch)) Clear();
            return available ? action : Act.None;
        }

        public void Clear() => this = default;
    }

    public sealed partial class Match
    {
        // Last records touch attribution, Carrier tracks the player in possession (the ball may roll between touches).
        public int Carrier { get; private set; } = -1;

        // Whether the other side has the ball, or a pass along the grass is on its way to one of its men. A ball in the air or let go by a keeper is anybody's:
        // whoever is there heads it or shoots. Half a metre is the height of a knee.
        public bool Against(int team) => Carrier >= 0 ? Players[Carrier].Team != team
            : Receiver >= 0 && Receiver / 11 != team && Ball.H + Max(0, Ball.Lift) * Max(0, Ball.Lift) / (2 * Gravity) < .5f;

        // Scenario and test setup: hand the ball to a player where it lies.
        public void GiveBall(int id)
        {
            Carrier = id;
            Last = id;
            Receiver = passer = shooter = -1;
            setPiece = false;
            if (id >= 0) { Players[id].TouchTick = Tick; Selected[id / 11] = id; }
        }

        // Scenario and test setup: begin a set piece, a penalty or a shootout.
        public void Stage(Phase kind, int team, V spot)
        {
            if (kind is not (Phase.Penalty or Phase.Shootout)) { Restart(kind, team, spot); return; }
            State = kind;
            penaltyTeam = team;
            SetPenalty();
        }

        // Sets the ball loose as if Last had just played it, for staged situations. The keeper takes a shot for what it is.
        public void Release(Ball ball, bool shot = false)
        {
            Carrier = Receiver = passer = -1;
            setPiece = false;
            shooter = shot ? Last : -1;
            shotTick = Tick;
            Ball = ball;
        }

        // Individual dribble touches. The ball rolls freely between touches; each touch is made by the foot that is
        // swinging forward at that moment and sends the ball to where the player will be at the next touch.
        void Dribble(Player p, Command order)
        {
            float dist = Dist(Ball.P, p.P);
            // Heavy touch or the ball got away: possession is lost and the ball becomes loose.
            if (dist > (p.TouchKind == 2 ? 7.5f : 3.2f) || Ball.H > 2)
            {
                Carrier = -1;
                Ball.Step();
                Loose();
                return;
            }
            var thief = dist > .7f ? Poacher(p, dist) : null;
            if (thief != null)
            {
                Carrier = -1;
                Ball.Step();
                Receive(thief, orders[thief.Id], Human(thief));
                Teams[thief.Team].Interceptions++;
                return;
            }
            Ball.Step();
            p.Shield = Shielding(p, order.Jockey);
            // One that drops from his chest or thigh has to be down before a foot can take it along.
            if (Ball.H < Ankle) Tap(p, order);
        }

        // As high as this the inside of a boot still gets over a ball to take it along the ground, in metres.
        const float Ankle = .3f;

        // An opponent closer to a ball that has left the carrier's feet nicks it, the nearest of them if there are more.
        Player? Poacher(Player p, float dist)
        {
            Player? best = null;
            float near = Min(.2f, dist * dist);
            for (int i = 0; i < 22; i++)
            {
                var o = Players[i];
                if (o.SentOff || o.Team == p.Team || o.Cooldown > 0 || o.Slide != 0 || o.Kicking(Tick) || Ball.H > 1.5f) continue;
                float gap = V.DistanceSquared(o.P, Ball.P);
                if (gap < near) (near, best) = (gap, o);
            }
            return best;
        }

        // How hard the carrier shields the ball (0 to 1): of his own accord from an opponent close behind him, on purpose from
        // one on any side.
        float Shielding(Player p, bool wanted)
        {
            float shield = 0;
            for (int i = 0; i < 22; i++)
            {
                var opponent = Players[i];
                if (opponent.Team == p.Team || opponent.SentOff) continue;
                V gap = opponent.P - p.P;
                if (gap.LengthSquared() < 3.24f && (wanted || V.Dot(gap, p.Face) < -.22f))
                    shield = Max(shield, 1 - Len(gap) / 1.8f);
            }
            return shield;
        }

        // An opponent this near is one to keep the ball away from, in metres.
        const float Near = 3.2f;

        // For a second and a half after his first touch a man who gets no order holds the ball away from an opponent at his side, as any footballer would.
        bool Settling(Player p, Command order) => p.Id == Carrier && p.Contact is (Touch.Control or Touch.Chest) && Tick - p.LastAction < 180 && Len(order.Move) < .1f && Nearest(p, Near) != null;

        // Shielding on the spot he puts his body between the nearest opponent and the ball.
        void TurnAway(Player p, V move)
        {
            var foe = Nearest(p, Near);
            if (foe == null || Len(move) > .35f) return;
            V away = Unit(p.P - foe.P);
            // Half turned, so that he leans on him with a shoulder.
            float side = Cross2(p.Face, away) >= 0 ? -1 : 1;
            FaceTowards(p, Rotate(away, side * .5f), 5);
        }

        // The nearest opponent on his feet within a distance.
        Player? Nearest(Player p, float within)
        {
            Player? best = null;
            for (int i = (1 - p.Team) * 11; i < (1 - p.Team) * 11 + 11; i++)
            {
                var o = Players[i];
                // Somebody who runs at him counts as nearer than one who stands there.
                float d = Dist(o.P, p.P) - .6f * Max(0, V.Dot(o.Velocity - p.Velocity, Unit(p.P - o.P)));
                if (o.SentOff || o.Grounded(Tick) || d >= within) continue;
                within = d;
                best = o;
            }
            return best;
        }

        // Asked for a long touch: the next time his foot gets to the ball he pushes it that way.
        void KnockOn(Player p, V way)
        {
            if (Carrier != p.Id || p.Holding || setPiece) return;
            (p.PushUntil, p.PushWay) = (Tick + 48, way == default ? p.Face : Unit(way));
        }

        // How far a touch on the run strays.
        static float Loose(Player p) => Max(.02f, 1 - p.Rate(Stat.Dribbling));

        // Past an opponent or into space, to be run after.
        void Push(Player p)
        {
            V way = p.PushWay;
            p.PushUntil = -1;
            Ball.Play(Rotate(way, Loose(p) * (Rand() - .5f) * .3f) * Math.Clamp(7.5f + .65f * V.Dot(p.Velocity, way), 7.5f, 13));
            p.TouchTick = Tick;
            p.TouchFoot = TapFoot(p, Ball.P - p.P, Len(p.Velocity));
            p.TouchKind = 2;
            Teams[p.Team].Dribbles++;
        }

        // How far a foot is, in strides, from the last part of its swing, where it meets a ball in front of the body.
        // One that has landed carries him and counts as further off.
        static float OffSwing(Player p, int foot)
        {
            float phase = p.FootPhase(foot);
            return phase < .4f ? 3 * (phase + .1f) : Abs(phase - .9f);
        }

        // The touching foot: the one swinging forward, and of two alike the one on the ball's side.
        static int TapFoot(Player p, V rel, float speed)
        {
            int near = Cross2(p.Face, rel) > 0 ? 0 : 1;
            return speed < 1.2f || OffSwing(p, near) < OffSwing(p, 1 - near) + .06f ? near : 1 - near;
        }

        // Where a man on the ball will be after a time running a way: with the ball he does not get up to his full speed.
        static V Carried(Player p, V heading, float time, bool sprint, bool brisk = false) => p.Carried(heading, brisk ? p.Brisk : sprint ? p.Pace * .92f : Jog * .9f, time);

        // Touch the ball if it is due: it has fallen behind the lead the run needs, drifted wide, or the run changes.
        void Tap(Player p, Command order)
        {
            V rel = Ball.P - p.P;
            float dist = Len(rel), speed = Len(p.Velocity);
            if (Tick < p.PushUntil && dist < Leg && Tick - p.TouchTick >= 8) { Push(p); return; }
            V want = order.Move.LengthSquared() > .01f ? Unit(order.Move) : default;
            bool moving = want != default;
            bool close = order.Jockey || speed < 2.4f || p.Shield > .3f;
            V heading = moving ? want : speed > .5f ? Unit(p.Velocity) : p.Face;
            // Shielding on the spot the ball goes to the far side of the body.
            bool guard = false;
            if (order.Jockey && Len(order.Move) < .35f && Nearest(p, Near) is Player foe) (guard, heading) = (true, Unit(p.P - foe.P));
            // Under pressure the ball is kept nearer the boot: touches shorten as the nearest opponent closes in.
            float near = Max(0, 1 - (Space(p.Team, p.P) - 1) / 4);
            // At any speed the ball stays where the next step can play it another way. Further than that it goes only when he asks for it (see KnockOn).
            float lead = (close ? .45f : .46f + (order.Press ? .02f * speed : .032f * speed + .1f * Max(0, speed - Jog)) * (1 - .5f * near)) * (1 - .1f * p.Is(Stat.Dribbling));

            bool behind = V.Dot(rel, heading) < lead * (moving ? .7f : .4f) && speed > .6f;
            bool astray = Abs(Cross2(heading, rel)) > .42f;
            bool stopped = !moving && speed < .6f && dist > .62f;
            // Let go of the stick and the next foot takes the pace out of the ball.
            bool halt = !moving && !guard && speed > 1 && V.Dot(Ball.Velocity, heading) > speed * .8f;
            bool cut = moving && Ball.Velocity.LengthSquared() > .3f && V.Dot(Unit(Ball.Velocity), want) < .85f;
            bool due = guard && V.Dot(rel, heading) < .15f || behind || astray || stopped || cut || halt;
            if (!due || Tick - p.TouchTick < 8 || dist > Leg) return;
            // A runner touches the ball in his stride. Only a turn, or a ball about to be lost, cannot wait for the foot to come forward.
            bool urgent = guard || cut || stopped || halt || V.Dot(rel, heading) < .25f || Abs(Cross2(heading, rel)) > .6f || dist > .8f;
            if (speed > 1.5f && !urgent && Min(OffSwing(p, 0), OffSwing(p, 1)) > .1f) return;

            // The touch is weighted for where his legs will have carried him by the next one, so in a sharp turn the ball goes round with him.
            float along = Max(0, V.Dot(p.Velocity, heading));
            bool turning = moving && along < speed * .7f && speed > 1.5f;
            close |= turning;
            float pressure = Max(0, 1 - Space(p.Team, p.P) / 3.5f);
            float sloppy = Loose(p) * (.6f + pressure) * (order.Sprint && !order.Press ? 1.4f : .8f) * (Rand() - .5f) * .25f;
            float interval = turning ? .32f : close ? .34f : Math.Clamp(2 * StepLength(Max(speed, 1)) / Max(speed, 1), .3f, .5f) * (1 - .3f * near);
            // A man of poor feet needs a longer way round: the ball goes out wider of his turn.
            if (turning) lead += .3f * Loose(p) * speed / 5;
            V goal = halt ? p.P + p.Velocity * (interval * .8f) + heading * .5f : !moving && speed < .6f ? p.P + (guard ? heading * .5f : p.Face * .4f) : Carried(p, heading, moving ? interval : .1f, order.Sprint, order.Press) + heading * lead;
            V move = goal - Ball.P, way = Unit(move);
            Ball.Play(Rotate(way, sloppy) * Min(Ball.Push(Len(move), interval, way), 11));
            p.TouchTick = Tick;
            p.TouchFoot = TapFoot(p, rel, speed);
            p.TouchKind = close ? 0 : 1;
        }

        // Metres a second at which arms bring a ball to where they want it.
        const float Arms = 5;
        // Ticks before the boot meets it that a keeper lets the ball drop for a punt: it falls from his hands to his foot in a third of a second.
        const int LetGo = 40;

        // Where a throw-in is held on the way to the line, over the head while he looks for somebody, and behind it before it is thrown, in metres up.
        const float Waist = 1.05f, Overhead = 2.02f, Behind = 1.86f;
        // Ticks in which a throw-in comes forward from behind the head: .15 s.
        const int Forward = 18;

        // A keeper (or throw-in taker) holding the ball: in front of his chest or over his head, and forward again as he throws. His hands bring it there from
        // wherever they took it.
        void HoldBall(Player p)
        {
            bool throws = p.KickKind == Kick.Throw && p.Kicking(Tick), punts = p.KickKind == Kick.Punt && p.Kicking(Tick);
            int left = p.KickStrike - Tick;
            // Drawn back behind the head and brought forward, faster and faster until it leaves his hands, in one curve without a corner.
            float back = 1 - Math.Clamp((left - Forward) / (float)(WindUp(Kick.Throw, 0) - Forward), 0, 1), fore = 1 - Math.Clamp(left / (float)Forward, 0, 1);
            (back, fore) = (back * back * (3 - 2 * back), fore * fore);
            var (reach, height, arms) = p.Keeper ? (punts ? .45f : .28f, throws ? 1.6f : 1.05f, Arms)
                : throws ? (.06f - .23f * back + .49f * fore, Overhead + (Behind - Overhead) * back + (Overhead + .06f - Behind) * fore, 2 * Arms)
                : State == Phase.Play ? (.06f, Overhead, Lifting) : (.3f, Waist, Lifting);
            V place = p.P + p.Face * reach;
            Ball.P += p.Velocity * Dt + Limit(place - Ball.P, arms * Dt);
            if (punts && left < LetGo)
            {
                // Let go of, it falls.
                Ball.Lift -= Gravity * Dt;
                Ball.H = Max(R, Ball.H + Ball.Lift * Dt);
            }
            else
            {
                Ball.H += Math.Clamp(height - Ball.H, -arms * Dt, arms * Dt);
                Ball.Lift = 0;
            }
            Ball.Velocity = p.Velocity;
            Ball.Spin = Ball.Top = 0;
        }

        // Take the ball into the hands. A CPU keeper then looks up for the settle time plus a random part (ticks).
        void Catch(Player k, int settle, int random)
        {
            Teams[k.Team].Catches++;
            k.Holding = true;
            k.HoldTick = Tick;
            Carrier = k.Id;
            k.Decision = Tick + settle + (int)(Rand() * random);
            HoldBall(k);
        }

        // Ticks a keeper may hold the ball (six seconds).
        public const int HoldLimit = 720;

        void HoldStep(Player p, Command order, bool human)
        {
            // A human who has not released the ball has it punted upfield, started early enough to leave in time.
            // Every other release has a shorter wind-up, so a late press still beats the limit.
            if (human && p.Keeper && Tick - p.HoldTick >= HoldLimit - WindUp(Kick.Punt, 1))
                order = new Command { Action = Act.Shoot, Power = 1, Move = new V(Direction(p.Team), 0) };
            if (human && p.Keeper && order.Action == Act.Through)
            {
                // Down at his feet, to play on: he lets it fall in front of him.
                p.Holding = false;
                (Ball.Velocity, Ball.Lift) = (p.Velocity + p.Face * .9f, 0);
                p.TouchTick = Tick;
                return;
            }
            if (order.Action is >= Act.Pass and <= Act.Shoot)
            {
                RequestKick(p, order, human);
                if (p.Kicking(Tick)) { KickMotion(p, order); return; }
            }
            // Keepers may walk with the ball, throw-in takers a few steps along the line.
            if (!p.Keeper)
            {
                // Only a stick pushed along the line walks, any other one points at somebody.
                float step = human && Abs(order.Move.X) > 2.2f * Abs(order.Move.Y) ? order.Move.X * .26f : 0;
                order = new Command { Move = new V((p.P.X - spot.X) * step > 0 && Abs(p.P.X - spot.X) > 4 ? 0 : step, 0) };
            }
            order.Sprint = false;
            p.Move(order, Ball.P, p.Keeper);
            // Release within six seconds.
            if (!human && Tick >= p.Decision + 600) p.Decision = Tick;
        }

        // In possession the switch button sends the best-placed team-mate on a run in behind.
        void CallRun(int team)
        {
            int dir = Direction(team);
            float line = Line(team);
            Player? best = null;
            float bestScore = float.MinValue;
            for (int i = 0; i < 22; i++)
            {
                var q = Players[i];
                if (q.SentOff || q.Team != team || q.Keeper || q.Id == Carrier || q.RunUntil > Tick) continue;
                float ax = q.P.X * dir;
                float score = ax * .8f + Min(10, Space(team, q.P + new V(dir * 8, 0))) * 2 - Abs(q.P.Y) * .1f;
                if (score > bestScore) { bestScore = score; best = q; }
            }
            if (best == null) return;
            float y = Math.Clamp(best.P.Y * .7f, -24, 24);
            best.Dart(new V(dir * Min(End - 6, Max(line + 9, best.P.X * dir + 14)), y), Tick + 200);
            Teams[team].Runs++;
        }

        // For how many ticks the way somebody pointed still counts after his thumb has let go, and how long a diagonal on two keys outlives the first of them that comes up.
        // Stick and button are let go together, and nobody does that to the millisecond.
        const int Grace = 20, Roll = 7;

        // Follows the stick of whoever plays a team, so that a kick goes where he pointed and not where a stick was on its way back to the middle.
        void Point(int team, Command? input)
        {
            var side = sides[team];
            V now = input?.Move ?? default, was = side.Aim;
            float strong = Len(now);
            if (side.Handed != default && (strong < .35f || V.Dot(Unit(now), side.Handed) < .92f)) side.Handed = default;
            bool rolled = Abs(was.X) > .5f && Abs(was.Y) > .5f && strong > .9f && (now.Y == 0 && now.X * was.X > 0 || now.X == 0 && now.Y * was.Y > 0);
            bool fades = strong < .35f || strong < .75f * Len(was);
            if (input != null && was != default && Tick - side.AimTick < (rolled ? Roll : fades ? Grace : 0)) return;
            (side.Aim, side.AimTick) = (strong < .35f ? default : now, Tick);
        }

        // Whom a kick by a person is for, or -1 for one into space. The mark in the picture and the ball itself both ask here, so they cannot disagree.
        int Pick(Player p, Kick kind, V aim, float power, Act act, Assist assist)
        {
            if (assist == Assist.Manual || kind == Kick.Throw && act == Act.Through) return -1;
            int id = Choose(p, aim, true, power, act);
            if (id < 0) return -1;
            return kind is Kick.Pass or Kick.Through or Kick.Loft && !Meant(Players[id], aim, power, Airborne(kind)) ? -1 : id;
        }

        // Whom the man on the ball would find if he played it like this now. One who is already swinging has made up his mind.
        public int PreviewTarget(int id, V aim, float power = .34f, Assist assist = Assist.Assisted, Act act = Act.Pass)
        {
            if (id < 0 || id >= Players.Length || id != Carrier && id != Last) return -1;
            var p = Players[id];
            if (p.Kicking(Tick) && p.KickHuman) return p.KickAct == Act.Shoot ? -1 : p.KickTarget;
            return Pick(p, KindFor(act), aim, power, act, assist);
        }
    }
}
