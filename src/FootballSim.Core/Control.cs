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
            striker = -1;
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
            striker = -1;
            if (shot && Last >= 0)
            {
                RecordAttempt(Players[Last], Kick.Shot, 1);
                TrackShot(Direction(Last / 11));
            }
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

        // For a second and a half after his first touch a man who gets no order does what any footballer would with an opponent on his way: he puts his body between him and the ball and
        // steps away from him with it. An idle thumb means that somebody has not decided yet, and not that he wants to lose the ball. The first word from the stick ends it.
        // From this far off he sees one coming, in metres, and this is the share of a run with the ball shielded at which he goes.
        const float Coming = 6, Backs = .35f;
        void Settle(Player p, ref Command order)
        {
            if (p.Id != Carrier || p.Contact is not (Touch.Control or Touch.Chest) || Tick - p.LastAction >= 180 || Len(order.Move) >= .1f || order.Sprint || Nearest(p, Coming) is not Player foe) return;
            order.Jockey = true;
            order.Move = Unit(p.P - foe.P) * (Backs * Math.Clamp((Coming - Dist(p.P, foe.P)) / 2, 0, 1));
            // The ball and the shield follow the same order as his legs.
            orders[p.Id] = order;
        }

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
            int id = Choose(p, aim, true, power, act, kind == Kick.Loft && act == Act.Through);
            if (id < 0) return -1;
            return kind is Kick.Pass or Kick.Through or Kick.Loft && !Meant(Players[id], aim, power, Airborne(kind)) ? -1 : id;
        }

        // Whom the man on the ball would find if he played it like this now. One who is already swinging has made up his mind.
        public int PreviewTarget(int id, V aim, float power = .34f, Assist assist = Assist.Assisted, Act act = Act.Pass, Style style = Style.Normal)
        {
            if (id < 0 || id >= Players.Length || id != Carrier && id != Last) return -1;
            var p = Players[id];
            if (p.Kicking(Tick) && p.KickHuman) return p.KickAct == Act.Shoot ? -1 : p.KickTarget;
            if (act == Act.Shoot) return -1;
            return Pick(p, KindFor(new Command { Action = act, Style = style }), aim, power, act, assist);
        }
    }
}
