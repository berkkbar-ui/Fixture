using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    // Skill moves, and what a player at the controls adds to the basic orders: second thoughts about a kick, containing,
    // pressing and directional switching.
    public sealed partial class Match
    {
        public static int TrickTicks(Trick trick) => trick switch
        {
            Trick.Stepover => 54,
            Trick.Feint => 48,
            Trick.Drag => 54,
            Trick.Spin => 88,
            Trick.FakeShot => 48,
            _ => 0
        };

        // Share of the move after which the ball and the body leave on the new line.
        static float TurnPoint(Trick trick) => trick switch { Trick.Drag => .3f, Trick.Spin => .35f, _ => .5f };

        bool StartTrick(Player p, Command cmd)
        {
            if (Carrier != p.Id || p.Holding || p.Keeper || setPiece || Ball.H > R + .1f || Dist(Ball.P, p.P) > 1.35f || Tick - p.TrickTick < 66) return false;
            V face = p.Face, stick = cmd.Move == default ? default : Unit(cmd.Move);
            float side = Cross2(face, cmd.Look) >= 0 ? 1 : -1;
            // The angle of the way out from the facing: chosen with the left stick, within what each move allows.
            float wish = stick == default ? 0 : Turn(face, stick);
            float exit = cmd.Trick switch
            {
                Trick.Stepover => stick == default || Abs(wish) < .15f ? -side * .55f : Math.Clamp(wish, -1.1f, 1.1f),
                Trick.Feint => stick == default || Abs(wish) < .15f ? -side * .8f : Math.Clamp(wish, -1.3f, 1.3f),
                Trick.Drag => stick == default || Abs(wish) < 1.7f ? PI * .98f * side : wish,
                Trick.Spin => stick == default ? side * .4f : Math.Clamp(wish, -.8f, .8f),
                _ => stick == default ? -side * 1.2f : Math.Clamp(wish, -2.4f, 2.4f)
            };
            p.Trick = cmd.Trick;
            p.TrickTick = Tick;
            p.TrickFrom = face;
            p.TrickExit = Unit(Rotate(face, exit));
            p.TrickSpeed = Len(p.Velocity);
            p.KickFoot = side > 0 ? 0 : 1;
            p.IntentUntil = -1;
            Teams[p.Team].Dribbles++;
            TrickMotion(p);
            return true;
        }

        // Once the ball is on its way out of a move, whoever has something else in mind does that. The move does not have to be played to its end.
        bool CutsShort(Player p, Command order)
        {
            float past = (Tick - p.TrickTick) - TrickTicks(p.Trick) * TurnPoint(p.Trick);
            if (past < 9 || order.Action is < Act.Pass or > Act.Shoot && (past < 16 || Len(order.Move) < .3f || V.Dot(Unit(order.Move), p.TrickExit) > .8f)) return false;
            p.Trick = Trick.None;
            return true;
        }

        void TrickMotion(Player p)
        {
            int age = Tick - p.TrickTick, total = TrickTicks(p.Trick);
            if (Carrier != p.Id) { p.Trick = Trick.None; return; }
            float u = age / (float)total, turn = TurnPoint(p.Trick);
            bool leaving = u >= turn;
            float pace = p.Trick switch
            {
                Trick.Drag => leaving ? 2.6f + 2.4f * (u - turn) : .6f,
                Trick.FakeShot => leaving ? 4.2f : 1.6f,
                Trick.Spin => Math.Clamp(p.TrickSpeed * .85f, 2.4f, 5),
                // The burst out of a feint is the reward for it.
                _ => leaving ? Math.Clamp(p.TrickSpeed * 1.05f + 1.2f, 3.6f, p.Pace * .92f) : Math.Clamp(p.TrickSpeed * .8f, 1.2f, 4.6f)
            };
            V heading = leaving ? p.TrickExit : p.TrickFrom;
            p.Shove(Limit(heading * pace - p.Velocity, 16 * Dt));
            p.Force = default;
            if (leaving)
            {
                float angle = Turn(p.Face, heading);
                p.Face = Unit(Rotate(p.Face, Math.Clamp(angle, -10 * Dt, 10 * Dt)));
            }
            p.Shield = 0;
            p.Advance(Dt);
            p.Travel();
            p.Cooldown--;
            if (age == (int)(total * turn)) Deceive(p);
        }

        // The ball stays with the feet: before the turn ahead of the body, after it on the way out.
        void TrickBall(Player p)
        {
            if (Dist(Ball.P, p.P) > 1.6f) { Carrier = -1; p.Trick = Trick.None; Ball.Step(); Loose(); return; }
            float u = (Tick - p.TrickTick) / (float)TrickTicks(p.Trick);
            V lead = u >= TurnPoint(p.Trick) ? p.TrickExit * .58f : p.TrickFrom * .5f;
            const float soon = .1f;
            Ball.Step();
            V move = p.P + p.Velocity * soon + lead - Ball.P;
            // The ball rolls on by itself while the feet deceive. A sole or a toe corrects it when it would not be where he needs it a tenth of a second on.
            if (Tick - p.TouchTick < 10 && Tick != p.TrickTick || Dist(move, Ball.Velocity * soon) < .12f) return;
            V way = Unit(move);
            Ball.Play(way * Min(Ball.Push(Len(move), soon, way), 7.5f));
            (p.TouchTick, p.TouchKind, p.TouchFoot) = (Tick, 9, p.KickFoot);
        }

        // The man in front of him takes the body for the truth: for a moment he believes in the way that the move pretended to go, the more so the better the dribbler and the slower he
        // reacts himself. Then he sees where the ball really went. Shares by feel.
        void Deceive(Player p)
        {
            var side = sides[1 - p.Team];
            var foe = Players[side.Chaser];
            V gap = foe.P - p.P;
            if (side.SeenOf != p.Id || gap.LengthSquared() > 9 || V.Dot(gap, p.TrickFrom) < -.3f) return;
            float sold = Math.Clamp(.2f + .45f * p.Is(Stat.Dribbling) + (p.Has(Talent.Showman) ? .15f : 0) - .3f * foe.Is(Stat.Reactions) + .06f * (3 - Grade(foe.Team)), 0, 1);
            float away = Cross2(p.TrickFrom, p.TrickExit) >= 0 ? -1 : 1;
            side.Seen = Lerp(side.Seen, Unit(p.TrickFrom * .5f + Left(p.TrickFrom) * away) * Max(4.5f, p.TrickSpeed), sold);
            side.Sold = sold;
        }

        // Second thoughts during the backswing: the button pressed again keeps a shot down. Pass turns the kick into a fake.
        bool Restyle(Player p, Command order, int left, bool own)
        {
            // The last two ticks of the swing cannot be called back.
            if (left < 3) return false;
            if (p.KickAct == Act.Shoot && order.Style == Style.Low) p.KickStyle = Style.Low;
            if (order.Trick != Trick.FakeShot || p.KickKind is not (Kick.Shot or Kick.Cross or Kick.Loft) || !own || setPiece) return false;
            p.KickKind = Kick.None;
            p.TrickTick = -1000;
            return StartTrick(p, order);
        }

        // The orders of a defending human: contain, second-man press, calling the keeper out, and the jockeying stance.
        Command Defend(Player p, Command order)
        {
            int team = p.Team;
            p.Jockeying = order.Jockey && Carrier != p.Id && Dist(p.P, Ball.P) < 14;
            // Jockeying without a direction he keeps himself between the man on the ball and the goal.
            order.Contain |= p.Jockeying && order.Assist == Assist.Assisted && Len(order.Move) < .2f && Dist(p.P, Ball.P) < 7;
            if (Carrier < 0 || Players[Carrier].Team == team) return order;
            if (order.Rush) sides[team].CalledOut = Tick + 10;
            if (order.Press)
            {
                if (sides[team].PressUntil < Tick || sides[team].Pressing == p.Id) sides[team].Pressing = NearestMate(p, Players[Carrier].P);
                sides[team].PressUntil = Tick + 10;
            }
            return order.Contain && !p.Keeper ? Shadow(p, order) : order;
        }

        // Stay goal-side of the carrier, two metres off, facing the ball.
        Command Shadow(Player p, Command order)
        {
            var c = Players[Carrier];
            V own = new V(-Direction(p.Team) * End, 0);
            V spot = c.P + c.Velocity * .3f + Unit(own - c.P) * (1.9f - .5f * Math.Clamp(V.Dot(order.Move, Unit(c.P - p.P)), -1, 1));
            V gap = spot - p.P;
            float far = Len(gap);
            order.Move = Limit(gap * 1.6f, 1);
            order.Jockey = far < 3.2f;
            order.Sprint = order.Sprint || far > 5;
            p.Jockeying = far < 4;
            return order;
        }

        // The called second man runs at the carrier and jockeys once he is there.
        Command Close(Player p, Command order)
        {
            if (Carrier < 0 || Players[Carrier].Team == p.Team || p.Keeper) return order;
            var c = Players[Carrier];
            V gap = c.P + c.Velocity * .35f - p.P;
            float far = Len(gap);
            order.Move = Unit(gap);
            order.Sprint = far > 2.2f;
            // He goes in when his chances are good, like any other defender, and not by the clock.
            V soon = Ball.P + Ball.Velocity * (Lunge * Dt);
            if (p.Cooldown <= 0 && p.Slide == 0 && GoesIn(p, c, Dist(p.P + p.Velocity * (Lunge * Dt), soon), Dist(soon, c.P + c.Velocity * (Lunge * Dt)), Standing(c))) (order.Action, order.Sprint) = (Act.Tackle, false);
            return order;
        }

        int NearestMate(Player p, V spot)
        {
            int best = -1;
            float near = 1e9f;
            for (int i = p.Team * 11 + 1; i < p.Team * 11 + 11; i++)
            {
                var q = Players[i];
                float d = V.DistanceSquared(q.P, spot);
                if (q.SentOff || i == p.Id || d >= near) continue;
                near = d;
                best = i;
            }
            return best;
        }

        // The team-mate best in line with the right stick, seen from the player now under control.
        public int SwitchTowards(int team, V look)
        {
            V from = Players[Selected[team]].P, along = Unit(look);
            int best = Selected[team];
            float bestScore = float.MaxValue;
            for (int i = team * 11 + 1; i < team * 11 + 11; i++)
            {
                var q = Players[i];
                if (q.SentOff || i == Selected[team] || q.Grounded(Tick) || q.Kicking(Tick)) continue;
                V gap = q.P - from;
                float far = V.Dot(gap, along), off = Abs(Cross2(along, gap));
                if (far < .5f) continue;
                float score = far + off * 1.8f;
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best;
        }
    }
}
