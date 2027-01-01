using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    // Goalkeeping. Between shots he narrows the angle, sweeps behind his defence, comes for crosses and closes down a lone
    // attacker. When one is struck he reads it after a reaction time, then stands, jumps or dives to meet it with his hands.
    // Every save records where the hands met the ball, so that the picture can put them there.
    public sealed partial class Match
    {
        public const int DiveTicks = 42;
        // Hands stay inside these heights: rolling on the turf, and fingertips over the bar.
        const float LowHands = .15f, HighHands = 2.5f, JumpHands = 2.75f;

        // Ticks from the strike to the first movement: 0.2 s, longer if he was still moving when it came. Close to the striker he does not wait to read the
        // ball: he goes by the foot that comes through, the closer the more, and spreads himself.
        int ReactionTicks(Player k) => (int)((26 - 6 * k.Is(Stat.Reading) - (k.Has(Talent.Cat) && Ball.Lift < 3 ? 3 : 0))
            * Math.Clamp(.08f * keeperGap, .3f, 1) + Min(4, keeperPace) * 2);

        // The keeper's speed and his distance from the ball at the latest strike at his goal, and how many metres he is wrong about where it goes: nobody reads a shot exactly,
        // and whoever knows less about the game misreads it by more. He starts just as soon and moves just as fast.
        // The faster it is, the more: this is at 25 m/s, and as he first sees it. Set so that they stop what they stopped before they could stand still so soon.
        float keeperPace, keeperGap, keeperSlip;
        // The longer he can watch the ball the better he knows, so a shot from far out has to be a good one: this share of his mistake stays, and of the rest a third after so many ticks.
        const float Watching = 36;
        float Misjudged(Player k)
        {
            float stays = Level[k.Team] switch { 0 => .8f, 1 => .6f, _ => .5f };
            return keeperSlip * (stays + (1 - stays) * Exp(-(Tick - shotTick - ReactionTicks(k)) / Watching));
        }

        void Face(Player k)
        {
            keeperPace = Len(k.Velocity);
            keeperGap = Dist(k.P, Ball.P);
            keeperSlip = (Rand() + Rand() - 1) * (1 - .15f * k.Is(Stat.Reading)) * Level[k.Team] switch { 0 => 2.45f, 1 => 1.9f, 2 => 1.02f, _ => .62f };
        }

        // How far his hands can be from his hips along the dive, by its age in ticks: 1.4 m at full stretch for a man of 1.88 m. They go no further than to the ball.
        static float DiveReach(Player k, int age) => .4f + Math.Clamp(age / 24f, 0, 1) * (2 - Math.Clamp(age / 24f, 0, 1)) * (1 + .11f * k.Is(Stat.Reach));
        public static float DiveHandHeight(Player k, int age) =>
            1.25f + (Math.Clamp(k.DiveH, LowHands, k.DiveDir == default ? JumpHands : HighHands) - 1.25f) * Math.Clamp(age / 18f, 0, 1);
        public static V DiveHands(Player k, int age) => k.P + (k.DiveDir == default ? k.Face * .2f : k.DiveDir * Max(Min(DiveReach(k, age), .35f), DiveReach(k, age) - k.DiveShort));

        // Where to stand, thought over with the rest of the team every tenth tick.
        void Guard(Player k, V goal, bool attack, V lead)
        {
            int team = k.Team, dir = Direction(team);
            V b = Ball.P;
            float dist = Dist(goal, b), depth = End + b.X * dir;
            k.Rushing = false;
            var foe = Carrier >= 0 && Carrier / 11 != team ? Players[Carrier] : null;
            if (shooter >= 0 && b.X * dir < 0 && Ball.Velocity.X * dir < 0 && Tick - shotTick < 240)
            {
                // Hold until the shot has been read. After that KeeperReact has the say.
                if (Tick - shotTick < ReactionTicks(k)) k.Target = k.P;
                return;
            }
            if (!attack && Struck(k))
            {
                k.Target = k.P;
                return;
            }
            // On the line that halves the angle to the posts, further out the further the ball is. A beginner stays on his goal line, where he has more to cover.
            V angle = Unit(Unit(b - goal - new V(0, Post)) + Unit(b - goal + new V(0, Post)));
            float off = dist > 38 ? Min(3.6f + (dist - 38) * .35f, 15) : Math.Clamp(dist * Level[team] switch { 0 => .04f, 1 => .09f, 2 => .15f, _ => .2f }, .4f, 3.8f);
            // With the ball far away a keeper who plays off his line covers the space behind a high defence.
            if (k.Role == Role.OffHisLine && dist > 38) off = Min(off * 1.5f, 22);
            // A poor judge of angles strays from that line towards the middle of the goal, where he feels safe.
            float stray = Math.Clamp(Level[team] switch { 0 => .4f, 1 => .24f, 2 => .1f, _ => 0 } - .115f * k.Is(Stat.Angles), 0, .5f);
            k.Target = goal + Unit(angle * (1 - stray) + new V(dir * stray, 0)) * (off * (1 - stray));
            // The near post is his when the ball is beside the goal.
            if (depth < 7 && Abs(b.Y) > 6) k.Target = new V(-dir * (End - .8f), Sign(b.Y) * (Post - .8f));
            if (Dead) return;
            if (attack)
            {
                if (Receiver == k.Id) k.Target = ReceivePoint(k, Len(Ball.Velocity));
                else if (Carrier < 0 && Last / 11 == team && dist < 15) k.Target = lead;
                return;
            }
            if (Tick <= sides[team].CalledOut && dist < 34)
            {
                k.Rushing = true;
                k.Target = lead;
            }
            else if (Carrier < 0 && shooter < 0 && Claimable(k, goal, out V meet))
            {
                k.Rushing = true;
                k.Target = meet;
            }
            else if (foe != null && dist < 23 && Alone(foe, goal))
            {
                // Close him down and stand tall two strides away, but no further out than he can still guard the goal from:
                // nearer the line when the attacker has a team-mate to square it to. The less a keeper knows of angles, the sooner he stops on the way.
                float brave = Min(dist - 2.4f, Outlet(foe, goal) ? 4.5f : 9) * Level[team] switch { 0 => .3f, 1 => .5f, _ => .75f };
                k.Rushing = Dist(k.P, goal) < brave - 1;
                k.Target = Dist(k.P, b) > 2.4f ? goal + Unit(b - goal) * brave : k.P;
            }
        }

        // Somebody draws his leg back to shoot at him.
        bool Struck(Player k) => Carrier >= 0 && Carrier / 11 != k.Team && Players[Carrier] is var foe && foe.Kicking(Tick) && foe.KickKind is Kick.Shot or Kick.Volley or Kick.Header
            && Dist(new V(-Direction(k.Team) * End, 0), Ball.P) < 32;

        // The first point on the ball's way at which he gets his hands to it before any opponent plays it.
        bool Claimable(Player k, V goal, out V meet)
        {
            int team = k.Team;
            var b = Ball;
            meet = default;
            for (int tick = 0; tick <= 200; tick += 8)
            {
                if (tick > 0) for (int j = 0; j < 8; j++) b.Step();
                if (Abs(b.P.X) > End) return false;
                float range = b.H > 1 ? 6 + 1.5f * Grade(team) + 2 * k.Is(Stat.Command) : k.Role == Role.OffHisLine ? 21 : 17;
                if (b.H > JumpHands || Dist(b.P, goal) > range || Abs(b.P.Y) > 19) continue;
                float mine = Arrive(k, b.P, .8f, .05f), when = tick * Dt;
                if (mine > when) continue;
                for (int i = (1 - team) * 11 + 1; i < (1 - team) * 11 + 11; i++)
                {
                    var o = Players[i];
                    if (!o.SentOff && b.H < 2.3f && Arrive(o, b.P, .6f, .1f) < Max(when, mine) + .12f) return false;
                }
                meet = b.P;
                return true;
            }
            return false;
        }

        // Somebody else near the goal who is free to finish.
        bool Outlet(Player foe, V goal)
        {
            for (int i = foe.Team * 11 + 1; i < foe.Team * 11 + 11; i++)
            {
                var q = Players[i];
                if (i != foe.Id && !q.SentOff && Dist(q.P, goal) < 20 && Abs(q.P.Y) < 14 && Space(foe.Team, q.P) > 1.8f) return true;
            }
            return false;
        }

        // Clean through: no defender is in the way or about to be.
        bool Alone(Player foe, V goal)
        {
            V way = goal - foe.P;
            float far = Len(way);
            way /= Max(.1f, far);
            for (int i = (1 - foe.Team) * 11 + 1; i < (1 - foe.Team) * 11 + 11; i++)
            {
                var d = Players[i];
                V gap = d.P + d.Velocity * .3f - foe.P;
                float along = V.Dot(gap, way);
                if (!d.SentOff && along > -.5f && along < far && Abs(Cross2(way, gap)) < 1.2f + along * .3f) return false;
            }
            return true;
        }

        // Every tick on his feet: go down at an attacker's boots, or answer a shot.
        void KeeperReact(Player k)
        {
            int g = -Direction(k.Team);
            if (shooter < 0 && Carrier < 0 && Tick % 4 == 0 && Goalbound(g))
            {
                // A deflection or a stray touch is as good as a shot.
                shooter = Last;
                shotTick = Tick;
                Face(k);
            }
            if (shooter < 0)
            {
                // He sets his feet for a strike that is coming.
                if (Struck(k)) k.Target = k.P;
                Smother(k);
                return;
            }
            if (Ball.Velocity.X * g < 0 || Last != shooter || k.DiveFor == shotTick || Tick - shotTick < ReactionTicks(k)) return;
            // Where the ball passes him.
            var b = Ball;
            int t = 0;
            while (t < 150 && (b.P.X - k.P.X) * g < 0) { b.Step(); t++; }
            if (t >= 150) { k.DiveFor = shotTick; return; }
            float slip = Misjudged(k) * Min(1.3f, Len(Ball.Velocity) / 25), seems = b.P.Y - g * slip, across = seems - k.P.Y;
            // Clearly wide or high: watch it go.
            var e = b;
            for (int u = 0; u < 90 && Abs(e.P.X) < End; u++) e.Step();
            if ((Abs(e.P.Y) > Post + .35f || e.H > Bar + .3f) && Abs(across) > .9f) { k.DiveFor = shotTick; return; }
            bool central = Abs(across) < .45f, high = b.H > 1.95f;
            // Too early to leave the ground: the hands should be at full stretch as the ball arrives. For a far corner he goes sooner.
            if (t > (central ? 24 : Math.Clamp(15 * Abs(across), 30, 40)) && (!central || high))
            {
                // Meanwhile he moves across to where it will come, and back under one that is dropping behind him.
                k.Target = new V(b.H > 2.4f ? g * (End - .6f) : k.P.X, Math.Clamp(seems, -Post, Post));
                return;
            }
            k.DiveFor = shotTick;
            if (central && !high)
            {
                // Step behind it: the hands and body do the rest (see Loose).
                k.Target = new V(k.P.X, seems);
                return;
            }
            k.Face = new V(-g, 0);
            if (central)
            {
                k.Velocity *= .3f;
                GoDown(k, default, b.H, 30);
                return;
            }
            // Pushing off takes a third of a second: with less than that a part of it never gets into the ground.
            float need = Max(0, Abs(across) - DiveReach(k, t) * .85f);
            float push = Math.Clamp(need / Max(t * Dt, .12f) + .35f, 1.5f, PushOff(k) * Math.Clamp(t / 40f, .6f, 1));
            k.Velocity = new V(k.Velocity.X * .3f, Sign(across) * push);
            GoDown(k, new V(0, Sign(across)), b.H + .5f * slip, DiveTicks);
            // His hands go to the ball and no further.
            k.DiveShort = Max(0, DiveReach(k, t) - Max(.35f, Abs(across) - Abs(k.Velocity.Y) * (1 - Exp(-Drags * t * Dt)) / Drags));
        }

        // Whether a loose ball left alone goes into the goal at this end within a second and a half.
        bool Goalbound(int end)
        {
            if (Ball.Velocity.X * end < 3 || Ball.P.X * end < 25) return false;
            // A team-mate's pass is his to take with his feet.
            if (Direction(Last / 11) != end && Players[Last].Contact == Touch.Instep) return false;
            var b = Ball;
            for (int i = 0; i < 180; i++)
            {
                b.Step();
                if (b.P.X * end >= End) return b.InMouth || Abs(b.P.Y) < Post && b.H < Bar;
            }
            return false;
        }

        // Spread himself at the feet of an attacker whose ball has run a little too far.
        void Smother(Player k)
        {
            if (Last / 11 == k.Team || Ball.H > .6f || !Hands(k)) return;
            V to = Ball.P + Ball.Velocity * .1f - k.P;
            float far = Len(to);
            if (far is < .7f or > 1.9f) return;
            bool loose = Carrier < 0;
            float exposed = loose ? 9 : Dist(Ball.P, Players[Carrier].P);
            if (loose ? Space(k.Team, Ball.P) > 2.5f : exposed < .55f || Rand() > .05f + .05f * Grade(k.Team)) return;
            V way = to / far;
            // On his side, chest towards the attacker.
            V chest = Left(way);
            k.Face = chest.X * Direction(k.Team) >= 0 ? chest : -chest;
            k.Velocity = way * 3;
            GoDown(k, way, .15f, DiveTicks);
        }

        // What a second takes of the speed of a man in a dive, as a share.
        const float Drags = 2.4f;

        // How fast he pushes himself off sideways, in m/s.
        static float PushOff(Player k) => 3.8f * (1 + .27f * k.Is(Stat.Spring));

        void GoDown(Player k, V way, float height, int ticks)
        {
            k.DiveShort = 0;
            k.Slide = ticks;
            k.DiveTick = Tick;
            k.DiveDir = way;
            k.DiveH = height;
            k.TackleTick = -1000;
            Teams[k.Team].Dives++;
        }

        void DiveStep(Player k)
        {
            k.Slide--;
            int age = Tick - k.DiveTick;
            bool jump = k.DiveDir == default;
            k.Velocity *= 1 - Drags * Dt;
            // The netting stops him. Whoever stands deeper than that already stays where he is.
            float deep = Max(End + 1, Abs(k.P.X)), wide = Max(Side, Abs(k.P.Y));
            k.P += k.Velocity * Dt;
            k.P.X = Math.Clamp(k.P.X, -deep, deep);
            k.P.Y = Math.Clamp(k.P.Y, -wide, wide);
            if (k.Slide == 0) { k.Cooldown = jump ? 6 : (int)(30 * (1 - .3f * k.Is(Stat.Recovery))); k.Down = jump ? 0 : (int)(40 * (1 - .3f * k.Is(Stat.Recovery))); return; }
            if (State is not (Phase.Play or Phase.Penalty or Phase.Shootout) || Last == k.Id || Carrier >= 0 && Carrier / 11 == k.Team || Carrier >= 0 && Players[Carrier].Holding) return;
            V hands = DiveHands(k, age);
            float height = DiveHandHeight(k, age);
            // Hands, forearms and shoulders stop what comes between the fingertips and the chest.
            V arm = hands - k.P;
            float along = Math.Clamp(V.Dot(Ball.P - k.P, arm) / Max(.01f, arm.LengthSquared()), .3f, 1);
            V at = k.P + arm * along;
            float level = height + (Min(height, .9f) - height) * (1 - along);
            if (V.DistanceSquared(at, Ball.P) >= .28f * .28f || Abs(Ball.H - level) >= .45f) return;
            float speed = Len(Ball.Velocity), stretch = jump ? .2f : Math.Clamp(Dist(Ball.P, k.P) / 1.8f, 0, 1);
            bool hold = speed < 20.3f + 3 * k.Is(Stat.Catching) && stretch < .65f && Rand() < .8f + .12f * k.Is(Stat.Catching);
            Save(k, hold, at, level);
        }

        // How far to the side a standing keeper gets his hands to a shot: hardly at all before he has read it, and an arm's length a sixth of a second after.
        float ArmsLength(Player k) => .45f + .35f * Math.Clamp((Tick - shotTick - ReactionTicks(k)) / 20f, 0, 1);

        // A standing keeper takes the ball in both hands, unless it is struck too hard or there is a crowd around him.
        void Gather(Player k, float speed)
        {
            int crowd = 0;
            for (int i = (1 - k.Team) * 11 + 1; i < (1 - k.Team) * 11 + 11; i++)
                if (!Players[i].SentOff && V.DistanceSquared(Players[i].P, k.P) < 2.6f) crowd++;
            bool hold = (speed < 22 + 5 * k.Is(Stat.Catching) || Rand() < .4f) && (Ball.H < 1.3f || crowd < 2);
            Save(k, hold, k.P + Limit(Ball.P - k.P, .95f), Math.Clamp(Ball.H, .2f, 2.3f));
        }

        // The hands are on the ball: caught, or pushed away from goal towards the nearer side.
        void Save(Player k, bool hold, V hands, float height)
        {
            var stats = Teams[k.Team];
            Contacted?.Invoke(new ContactEvent(Tick, k.Id, Kick.None, true, hands, height, Ball.P, Ball.H, k.Face, Unit(Ball.Velocity), -1));
            int g = -Direction(k.Team);
            bool threat = striker >= 0 && striker / 11 != k.Team && onFrame && OnTarget(g);
            k.SaveTick = k.LastAction = Tick;
            k.Contact = Touch.Save;
            k.SaveX = Ball.P.X;
            k.SaveY = Ball.P.Y;
            k.SaveH = Ball.H;
            k.SaveCatch = hold;
            float lateral = Cross2(k.Face, Ball.P - k.P);
            k.SaveHands = hold || Abs(lateral) < 1.1f ? 3 : lateral > 0 ? 1 : 2;
            Last = k.Id;
            Carrier = shooter = passer = Receiver = spent = -1;
            if (hold)
            {
                offside = 0;
                k.Cooldown = 0;
                Catch(k, 150, 110);
            }
            else Parry(k, g);
            // A touch that still leaves the ball going in has stopped nothing.
            // A second touch can save it, but gathering a successful parry cannot.
            onFrame = threat && !hold && OnTarget(g);
            if (threat && !onFrame)
            {
                stats.Saves++;
                Tell(Moment.Save, k.Id, striker);
            }
        }

        void Parry(Player k, int g)
        {
            Teams[k.Team].Parries++;
            k.Cooldown = Math.Max(k.Cooldown, 18);
            if (Ball.H > 1.95f && (k.P.X * g > End - 2.5f) && Rand() < .7f)
            {
                // Fingertips over the bar.
                Ball.Play(new V(g * 2.5f, Ball.Velocity.Y * .3f), 4.4f);
                return;
            }
            float side = Abs(Ball.P.Y - k.P.Y) > .1f ? Sign(Ball.P.Y - k.P.Y) : Rand() < .5f ? g : -g;
            // Turned round the post when he is near his line, otherwise out to the side.
            float ahead = k.P.X * g > End - 5 && Abs(Ball.P.Y) > 1.2f && Rand() < .6f + .2f * k.Is(Stat.Parrying) ? -.7f : (.3f + .6f * Rand()) * (1 - .5f * k.Is(Stat.Parrying));
            // A parry turns a hard shot into a slower ball. Set the palm against
            // the incoming velocity, with the side the keeper pushes towards
            // contributing less to the impact normal than the shot itself.
            V to = Unit(new V(-g * ahead, side));
            V palm = Unit(.65f * to - Unit(Ball.Velocity));
            Ball.Meet(palm == default ? to : palm, .12f, to * 3.5f, Flesh, Cloth);
            Ball.Lift = Max(Ball.Lift, Ball.H > 1.4f ? 3.5f + Rand() : 1.5f + 2 * Rand());
        }
    }
}
