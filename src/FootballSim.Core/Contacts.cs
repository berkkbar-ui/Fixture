using System;
using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    // Ball reception: who reaches a loose ball, and what the first contact does to it.
    public sealed partial class Match
    {
        // Nobody reacts to a ball within a fifth of a second of the strike: until then it can only run into an opponent's body.
        const int Reflex = 24;
        const float Body = .36f;
        bool TooSoon(Player p) => Last >= 0 && p.Team != Last / 11 && Tick - Players[Last].LastAction < Reflex && Players[Last].Contact is Touch.Instep or Touch.Laces or Touch.Header;

        // How much further than others a man gets a foot to a pass that is not meant for him.
        static float Steal(Player p) => .36f * p.Is(Stat.Interceptions) + (p.Has(Talent.Reader) ? .1f : 0);

        // Loose ball: the nearest player who can legally play it brings it under control, heads, chests or blocks it.
        void Loose()
        {
            int hit = -1;
            float best = float.MaxValue;
            for (int i = 0; i < 22; i++)
            {
                var p = Players[i];
                if (p.SentOff || p.Cooldown > 0 || p.Slide > 0 || p.Kicking(Tick) || Tick < released && p.Team != Last / 11) continue;
                // A dummy: the man it was meant for lets it run.
                if (p.Id == Receiver && orders[i].Press && Human(p))
                {
                    if (V.DistanceSquared(p.P, Ball.P) < 1) (Receiver, p.Cooldown) = (-1, 45);
                    continue;
                }
                if (p.Id == Last && Tick - p.LastAction < 30 && p.Contact != Touch.Control && p.Contact != Touch.Chest) continue;
                float d = V.DistanceSquared(p.P, Ball.P);
                bool hands = Hands(p);
                // Standing hands: generous for slow balls, tight for a struck shot the keeper has to react to.
                float reach = hands ? (p.Rushing ? 1.3f : Len(Ball.Velocity) > 16 ? ArmsLength(p) : 1.0f) : p.Id == Receiver ? .78f : TooSoon(p) ? Body : .66f + (passer >= 0 && passer / 11 != p.Team ? Steal(p) + (Human(p) ? .16f : 0) : 0);
                float top = hands ? 2.15f : 1.95f;
                float rise = Rise(p, Tick);
                // A shot at head height only hits who stands in its way. One under a jumping wall goes through.
                if (shooter >= 0 && !hands && Len(Ball.Velocity) > 12 && (Ball.H > 1 || rise > 0)) reach = Body + .04f;
                if (rise > R && Ball.H < rise) continue;
                top += rise;
                // With nobody near him, the receiver lets a high ball drop to chest or foot.
                if (p.Id == Receiver && !hands && Ball.Lift < 0 && Space(p.Team, p.P) > 2) top = 1.45f;
                if (Ball.H > top || d > reach * reach || d >= best) continue;
                best = d;
                hit = p.Id;
            }
            if (hit < 0) return;
            var r = Players[hit];
            // With time to spare he lets the ball come to his foot instead of stretching for it.
            V gap = Ball.P - r.P;
            if (!r.Keeper && Ball.H < .5f && V.Dot(gap, gap) > .3f && V.Dot(gap, Ball.Velocity - r.Velocity) < 0 && Space(r.Team, Ball.P) > 1.5f) return;
            Receive(r, orders[hit], Human(r));
        }

        void Receive(Player p, Command cmd, bool human)
        {
            int t = p.Team;
            if ((offside & (1 << p.Id)) != 0)
            {
                Tell(Moment.Offside, p.Id);
                Stop(1 - t, Ball.P, false, OffsideStop);
                return;
            }
            var stats = Teams[t];
            float speed = Len(Ball.Velocity);
            bool hands = Hands(p) && (Last / 11 != t || shooter >= 0);
            offside = 0;
            restartKind = Phase.Play;
            Selected[t] = p.Id;
            if (hands)
            {
                if (passer >= 0) stats.Interceptions++;
                Gather(p, speed);
                return;
            }
            bool fresh = Last != p.Id, struck = TooSoon(p);
            // Hit hard past him, a shot or an opponent's cross.
            bool shot = shooter >= 0 || passer >= 0 && passer / 11 != t && Players[passer].KickKind == Kick.Cross;
            if (passer >= 0 && passer != p.Id && passer / 11 == t) stats.Completed++;
            else if (passer >= 0 && passer / 11 != t) stats.Interceptions++;
            // A pass that a person has read stays at his player's foot.
            bool stolen = human && passer >= 0 && passer / 11 != t;
            Last = p.Id;
            Receiver = passer = shooter = -1;
            p.LastAction = Tick;
            // Time on the ball: a receiver in space settles and looks up before choosing; a pressed one acts quickly.
            if (fresh) p.Decision = Tick + (human ? 0 : (int)((14 + 10 * (3 - Grade(t)) + Rand() * 22) * (1 - .15f * p.Is(Stat.Reactions)) + Math.Min(Space(t, p.P), 8) * 7));
            // A person closing him down is seen and answered; the lower the level, the longer that takes. The choice itself is unchanged.
            if (fresh && !human && PressedByAPerson(p) is int seen && seen > 0) { p.PressTick = Tick; p.Decision += seen; }
            // He knew before the ball came what he would do with it.
            if (fresh && !human && sides[t].Relay == p.Id && PressedByAPerson(p) == 0) p.Decision = Tick + 4 + 4 * (3 - (int)Grade(t));
            if (fresh && (struck && speed > 6 || speed > (shot ? 12 : stolen ? 23 : 18))) Block(p, shot);
            else if (Ball.H > 1.55f) NodOn(p, speed);
            else Control(p, cmd, human, speed, stolen ? .8f : .2f);
        }

        // What a man's body gives back of the speed at which a ball hits it, and its friction with a shirt or a boot: soft, and set for nothing. Tuned by feel, between the 0.7
        // that is measured at the forehead and the boot and the nothing of a chest that gives way.
        const float Flesh = .4f, Cloth = .4f;

        // A fast ball into a body is a block, not a controlled touch. A shot or a cross often only glances off him and runs on.
        void Block(Player p, bool shot)
        {
            p.Contact = Touch.Block;
            p.Cooldown = 22;
            Teams[p.Team].Blocks++;
            // Which way the shin, the thigh or the hip that it hits is turned: squarely against the ball, or nearly along its way.
            float slant = shot && Rand() < .75f ? (Rand() < .5f ? -1 : 1) * (.75f + .5f * Rand()) : (Rand() - .5f) * 1.1f;
            Ball.Meet(Rotate(-Unit(Ball.Velocity - p.Velocity), slant), .35f * Rand(), p.Velocity, Flesh, Cloth);
        }

        // Unplanned header: nod it on toward the attacking direction or away from goal. The forehead gives back 0.7 of the speed (standing headers: 0.7 +- 0.11), and he
        // meets the ball with a small nod.
        void NodOn(Player p, float speed)
        {
            p.Contact = Touch.Header;
            p.Cooldown = 30;
            V away = Unit(new V(Direction(p.Team) * 2, (Rand() - .5f) * 2));
            // He turns his forehead halfway between where the ball comes from and where it is to go.
            V brow = Unit(away - .8f * Unit(Ball.Velocity));
            Ball.Meet(brow == default ? away : brow, .35f, p.Velocity + away * (1.5f + Rand()), .7f, Cloth);
            Ball.Lift = Max(Ball.Lift, 1.5f + Rand());
        }

        // First touch: cushion it, or push it into space along the stick. Pressure and pace make it heavier. The foot, thigh or chest is where the ball is, and only
        // changes how it moves on: from the chest it drops.
        // worst: how good the touch is at least, from 0 to 1.
        void Control(Player p, Command cmd, bool human, float speed, float worst)
        {
            float pressure = Max(0, 1 - Space(p.Team, p.P) / 4);
            V intent = human ? cmd.Move : FirstTouchDirection(p);
            bool push = intent.LengthSquared() > .1f;
            // Without a word from the buttons he takes it to the side where an opponent within reach is not.
            V along = push ? Unit(intent) : Nearest(p, 2.2f) is Player foe ? Unit(p.Face + Unit(p.P - foe.P)) : p.Face;
            float quality = Math.Clamp((p.Rate(Stat.BallControl) + .05f * p.Is(Stat.BallControl)) * (1 - (.45f - .1f * p.Is(Stat.Composure)) * pressure) * (1 - Max(0, speed - 10) / 30) * (Ball.H > .5f ? .85f : 1), worst, 1);
            // Left dead at his feet, or pushed as far ahead as he can follow: further at a sprint than from standing.
            bool sprint = human && cmd.Sprint;
            // A ball that he takes with his chest or thigh is on its way down for longer than one at his foot waits.
            bool air = Ball.H > Ankle;
            float falls = Sqrt(2 * Max(0, Ball.H - R) / Gravity);
            float time = air ? falls + .12f : push ? .42f : .3f, pace = Max(0, V.Dot(p.Velocity, along));
            V aim = push ? Carried(p, along, time, sprint) + along * (.42f + (sprint ? .08f : .04f) * pace) : p.P + p.Velocity * .3f + along * .45f;
            V move = aim - Ball.P, way = Unit(move);
            float sloppy = (1 - quality) * (Rand() - .5f) * 1.6f;
            // What the foot fails to absorb stays in the ball, more the faster it came: it springs a little this way or that.
            V came = Ball.Velocity - p.Velocity, spring = new V(Rand() - .5f, Rand() - .5f) * (.5f * (1 - quality) * Len(came));
            float send = air ? Len(move) / time : Ball.Push(Len(move), time, way);
            Ball.Play(Limit(Rotate(way, sloppy) * send * (1 + (1 - quality) * (Rand() - .3f)) + spring, 12), air ? Math.Clamp(-.12f * Ball.Lift, 0, 1.2f) : 0);
            p.Contact = Ball.H > .84f ? Touch.Chest : Touch.Control;
            Carrier = p.Id;
            p.Target = p.P + (push ? along : new V(Direction(p.Team), 0)) * 2;
            p.TouchTick = Tick;
            p.TouchKind = 3;
            p.TouchFoot = TapFoot(p, Ball.P - p.P, Len(p.Velocity));
            p.Cooldown = 6;
            Teams[p.Team].FirstTouches++;
        }

        // Where a CPU receiver sends the first touch: forward into space if open, away from the nearest opponent otherwise.
        V FirstTouchDirection(Player p)
        {
            int dir = Direction(p.Team);
            V forward = new V(dir, 0);
            float open = Space(p.Team, p.P + forward * 4);
            if (open > 4) return forward;
            V away = default;
            for (int i = 0; i < 22; i++)
            {
                var o = Players[i];
                if (!o.SentOff && o.Team != p.Team && V.DistanceSquared(o.P, p.P) < 25)
                    away += Unit(p.P - o.P);
            }
            if (away == default) return default;
            away = Unit(away + forward * .5f);
            // Never cushion the ball back toward your own goal mouth.
            if (p.P.X * dir < -30 && away.X * dir < .2f) away = Unit(new V(dir * .4f, Sign(p.P.Y + .01f)));
            return away;
        }
    }
}
