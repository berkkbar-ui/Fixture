using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    // Standing lunges, slides and body contact.
    public sealed partial class Match
    {
        // Ticks from a standing-tackle lunge to the moment the boot arrives.
        public const int Lunge = 14;
        // For the last of them the boot goes where it was sent: up to then he can still follow the ball with it, as people correct a reach for about a tenth of a second before it ends.
        const int Committed = 5;
        // Outfield slide duration. Keepers dive for DiveTicks instead.
        public const int SlideTicks = 58;
        // The first of them, in which he goes down and gets his leg out.
        const int Launch = 6;

        // How far in front of him the boot of a standing tackle comes down at most, and how far it wins the ball round there.
        const float Boot = 1.3f, Sweep = .45f;
        // How far a boot comes down from where it was meant to at most, in metres, for a man who stands, and how much better or worse than it looked his claim to the ball turns out to be.
        const float Wild = .3f, Untimely = .12f;
        // Nor does anybody time it to the hundredth of a second: a ball that is on its own way is this much further on or not there yet, in s. At somebody's foot it comes at the beat
        // of his steps, and that can be read.
        // At most: two draws together make a standard deviation of 25 ms, what people manage who meet a moving ball with a whole step.
        const float Timing = .06f;
        // A hard one goes this much further in, and has the other man off his feet sooner: with the ball if it gets there and without it if it does not.
        const float Harder = .16f;

        // Two different things that never turn into each other: the standing tackle, with a step or two towards the ball if it is a little too far
        // away, and the slide.
        void StartTackle(Player p, Command order)
        {
            if (p.Cooldown > 0 || Tick - p.LungeTick < Lunge + 22 || p.Kicking(Tick)) return;
            // Law 12: a goalkeeper with the ball in his hands may not be challenged for it.
            if (order.Action == Act.Tackle && Carrier >= 0 && Players[Carrier].Holding) return;
            float d = Dist(p.P, Ball.P);
            p.TackleTick = Tick;
            p.TackleHard = order.Style == Style.Power;
            Teams[p.Team].Tackles++;
            if (order.Action == Act.Slide)
            {
                // Assisted slide: steer toward where the ball will be when the boot arrives, within 25 degrees.
                float speed = Max(Len(p.Velocity) * 1.1f, p.TackleHard ? 8 : 7f);
                float arrive = Math.Clamp((d - .92f) / speed, .05f, .5f);
                V pred = Ball.P + Ball.Velocity * arrive;
                V aim = Unit(pred - p.P);
                // A CPU slider has already lined up on its own interception point (move and face agree): keep it.
                bool planned = order.Move != default && V.Dot(Unit(order.Move), p.Face) > .995f;
                if (!planned && V.Dot(aim, p.Face) > .9f) p.Face = aim;
                p.Slide = SlideTicks;
                p.SlidePace = speed;
                p.Cooldown = 0;
                p.KickResult = 0;
                Teams[p.Team].Slides++;
                return;
            }
            p.LungeTick = Tick + StepIn(p, out _);
            p.LungeFoot = Cross2(p.Face, Ball.P - p.P) > 0 ? 0 : 1;
            V to = Unit(Ball.P + Ball.Velocity * (Lunge * Dt) - p.P);
            if (to != default && V.Dot(to, p.Face) > 0) p.Face = Unit(Lerp(p.Face, to, .7f));
            // A leg thrown out at a pass is not a tackle.
            if (Carrier >= 0) Teams[p.Team].StandingTackles++;
        }

        // The ticks he runs at the ball before his boot goes out, none when it is within reach, and whether he will get there. If not they bring him as near as he comes.
        int StepIn(Player p, out bool reached)
        {
            const int longest = 30;
            // Half a metre and more further if he has to go round the other man's body.
            float round = Carrier >= 0 && Players[Carrier].Team != p.Team && Hidden(p, Players[Carrier]) ? .6f : 0, nearest = float.MaxValue;
            int best = 0;
            for (int n = 0; n <= longest; n += 2)
            {
                var at = Expects(p, n + Lunge);
                if (at.H >= .6f || V.Dot(Unit(at.P - p.P), p.Face) <= .1f) continue;
                // From where his own run takes him he gets as much further as his studs allow, and no faster than he runs.
                float time = (n + Lunge) * Dt;
                V drift = p.Velocity * time, way = Limit(drift + Limit(at.P - p.P - drift, .5f * MathGame.PushOff * time * time), Max(Len(p.Velocity), 5) * time);
                float gap = Dist(at.P, p.P + way) + round - Boot - Sweep * .2f;
                if (gap < nearest - .05f) (nearest, best) = (gap, n);
                if (gap <= 0) break;
            }
            reached = nearest <= 0;
            return best;
        }

        // For so many ticks, a fifth of a second, nobody answers what he did not expect: the time from the eye to the muscle.
        const int Surprise = 24;

        // Where he takes the ball to be in some ticks. Somebody whom a feint has taken in goes for where the move pretended to take it, and a ball that has just been
        // pushed on is for a moment still where it would have been.
        Ball Expects(Player p, int ticks)
        {
            int ago = Tick - pushed;
            var at = ago < Sooner(p, Surprise) ? unpushed.After(ago + ticks) : Ball.After(ticks);
            var side = sides[p.Team];
            if (Carrier >= 0 && side.SeenOf == Carrier && side.Chaser == p.Id && !Human(p)) at.P += (side.Seen - Players[Carrier].Velocity) * (Min(1, 2 * side.Sold) * ticks * Dt);
            return at;
        }

        // Where his boot comes down, seen from him: where he sent it, as far as a leg goes and not much further round than he faces. The ball may have gone elsewhere at the last moment.
        static V Planted(Player p)
        {
            V to = p.LungeAt - p.P;
            float round = Math.Clamp(Turn(p.Face, Unit(to)), -.7f, .7f);
            return Rotate(p.Face, round) * Math.Clamp(Len(to), .15f, Longest(p));
        }

        static float Longest(Player p) => Boot + (p.TackleHard ? Harder : 0);

        // The lunging boot arrives. What comes of it follows from where the boot, the ball and the two bodies are at this tick, and from nothing else: a boot that gets
        // to the ball cleanly takes it, one that gets there together with the other man's makes it squirt away, and one that does not finds his leg or the air.
        void ResolveLunge(Player p)
        {
            // Nobody sets a boot down to the centimetre, least of all at a run, and nobody meets the ball exactly as he meant to. It is the same for everybody, and less for a good tackler.
            Player? c = Carrier >= 0 ? Players[Carrier] : null;
            // From in front he has the ball in plain sight, from behind he reaches round a body for it.
            float sight = c == null ? 0 : V.Dot(Unit(p.P - c.P), c.Face);
            float wild = (Wild + .07f * Len(p.Velocity) + (c == null || c.TouchKind == 2 ? Timing * Len(Ball.Velocity - (c?.Velocity ?? default)) : 0)) * (1 - .2f * sight) * (1 - .18f * p.Is(Stat.StandingTackle));
            V step = Planted(p) + new V(Rand() + Rand() - 1, Rand() + Rand() - 1) * (wild * Direction(p.Team));
            // However far off it is, his leg does not get any longer: what lies beyond it he stretches for in vain, and comes down as much too short.
            float needs = Len(step), has = Longest(p);
            V sent = p.P + step;
            if (needs > has) step *= Max(.15f, 2 * has - needs) / needs;
            V foot = p.P + step;
            if (c != null && c.Team == p.Team) return;
            float sweep = Sweep + .05f * p.Is(Stat.StandingTackle), off = Dist(foot, Ball.P);
            bool there = Ball.H < .6f && off < sweep && c is not { Holding: true } && p.Id != spent;
            float met = !there ? 0 : c == null ? 1 : Duel(p, c) + (Rand() + Rand() - 1) * Untimely + .1f * (1 - 1.4f * off / sweep) + (p.TackleHard ? .06f : 0);
            if (met > Contested)
            {
                // The other one may have let the ball go while the boot was on its way.
                if (c != null || p.TackleTick <= Players[Last].LastAction) Teams[p.Team].StandingWon++;
                else if (passer >= 0 && passer / 11 != p.Team) Teams[p.Team].Interceptions++;
                float hit = c == null ? 0 : Len(p.Velocity - c.Velocity);
                WinBall(p, c);
                p.TackleMet = met;
                if (c != null && met < Clean)
                {
                    // Both boots are on it. It goes where the harder of the two sends it, off to the side of both, and both have to find their feet again.
                    V push = p.Face * (1 + .25f * p.Is(Stat.Strength)) - c.Face * (1 + .25f * c.Is(Stat.Strength)), aside = Left(p.Face) * Sign(Cross2(p.Face, Ball.P - foot) + .001f);
                    Ball.Play(Limit(push * 2 + aside * 2.6f + (p.Velocity + c.Velocity) * .35f, 7), .4f + .12f * hit);
                    Stagger(c, p.Face, .75f, 34);
                    p.Cooldown = Math.Max(p.Cooldown, Sooner(p, 22));
                    return;
                }
                Selected[p.Team] = p.Id;
                if (Dist(p.P, Ball.P) < 1.4f)
                {
                    // Block tackle: the ball stays with the tackler, who comes away with it while the other one is still falling into where it was.
                    Carrier = p.Id;
                    offside = 0;
                    if (c != null)
                    {
                        // He puts his weight behind the ball, which stops him, and goes on with it.
                        V way = Past(p, c);
                        p.Velocity = way * Min(Len(p.Velocity), 4.2f);
                        Ball.Play(p.Velocity + way * 1.2f);
                        Stagger(c, p.Face, .6f, Robbed);
                    }
                    else Ball.Play(p.Velocity + p.Face * .6f);
                    p.TouchTick = Tick; p.TouchKind = 3; p.TouchFoot = p.LungeFoot;
                    p.Cooldown = 10;
                }
                else
                {
                    // At full stretch he can only poke it away: to the side where his own men are nearer than the others.
                    Ball.Play(Clear(p) * (3.5f + .3f * Len(p.Velocity)));
                    if (c != null) Stagger(c, p.Face, .6f, Robbed);
                    p.Cooldown = 12;
                }
                return;
            }
            // Missed: his weight is on the front foot, and whoever goes past him now has him beaten.
            p.TackleMet = 0;
            p.Cooldown = Sooner(p, p.TackleHard ? 44 : 26);
            p.Down = Sooner(p, p.TackleHard ? 34 : 18);
            // Whom he hits is where he put his weight. One that came down short has none behind it.
            if (c != null && Dist(sent, c.P) < .5f && Reckons(p, c) > Trip) Award(p, c);
        }

        // From how good a claim on a boot has its share of the ball, and from which on the ball is his alone.
        const float Contested = .5f, Clean = .55f;

        // Ticks in which the man who has lost the ball gets his weight back and turns after it. By feel.
        const int Robbed = 130;

        // How badly a boot that misses the ball takes the other man's leg: from behind and at speed it brings him down, from in front it only brushes him. Above Trip the referee blows.
        const float Trip = .35f;
        float Reckons(Player p, Player c) => (1 - .2f * p.Is(Stat.StandingTackle)) * (.05f + (p.TackleHard ? .1f : 0) + .2f * V.Dot(c.Face, p.Face) + .055f * Len(p.Velocity - c.Velocity));

        // Where the winner of a tackle takes the ball: where he wants to go, but round the other man and not into him.
        V Past(Player p, Player c)
        {
            V foe = Unit(c.P - Ball.P), way = orders[p.Id].Move == default ? p.Face : Unit(orders[p.Id].Move);
            float across = Cross2(foe, way), side = Abs(across) > .1f ? Sign(across) : p.LungeFoot == 0 ? 1 : -1;
            return V.Dot(foe, way) < .2f ? way : Rotate(foe, side * 1.35f);
        }

        // Which way a tackler pokes the ball: his foot can send it anywhere but straight back past his own standing leg.
        V Clear(Player p)
        {
            V best = p.Face;
            float most = float.MinValue;
            for (int i = -4; i <= 4; i++)
            {
                V way = Rotate(p.Face, i * PI / 6);
                V to = Ball.P + way * 4;
                float free = Min(Space(p.Team, to), 6) - .5f * Min(Space(1 - p.Team, to), 8) + 1.5f * V.Dot(way, p.Face);
                if (free <= most) continue;
                (most, best) = (free, way);
            }
            return best;
        }

        // Knocked off his stride by a challenge: kept is what is left of his pace, and it takes him so long to get his weight back over his feet.
        void Stagger(Player p, V push, float kept, int ticks)
        {
            p.StumbleTick = Tick;
            p.StumbleDir = push;
            p.Velocity *= kept;
            p.Cooldown = Math.Max(p.Cooldown, (int)(ticks * (1 - .15f * p.Is(Stat.Balance))));
        }

        // Ticks until he is ready again after a challenge: fewer the quicker he reacts.
        static int Sooner(Player p, int ticks) => (int)(ticks * (1 - .15f * p.Is(Stat.Reactions)));

        // What two men who are equally good have of a ball that lies between two touches of one of them. By feel, from what a person wins.
        const float Even = .55f;

        // How good a boot's claim to a ball that it reaches is, from Contested on enough to take it: better the further the ball is from its carrier's foot, best between two of his touches, and
        // the more squarely he is met and the better the tackler, worse against a body in the way, a stronger man or better feet.
        float Duel(Player p, Player c)
        {
            // Whoever comes from the side on which the ball lies meets it first, whichever way the other one faces.
            V from = Unit(p.P - c.P);
            float exposed = Dist(Ball.P, c.P), front = V.Dot(from, exposed > .15f ? Unit(Ball.P - c.P) : c.Face);
            // A body shields the ball only from whoever has it in front of him: hardly from the side, and not at all from where the ball is.
            // Nobody can put his body in the way and run at the same time: at a sprint little of it is left.
            float covered = c.Shield * Math.Clamp(.6f - V.Dot(from, Unit(Ball.P - c.P)), 0, 1) * (1 - .75f * Math.Clamp((Len(c.Velocity) - 2.5f) / 3.5f, 0, 1));
            // At a run the ball is out in front of him every other step, and somebody beside him gets a boot to it more easily than from a man who stands.
            float beside = 1.05f * Math.Clamp((Len(c.Velocity) - 5) / 2, 0, 1) * Max(0, 1 - 1.4f * Abs(front));
            // While it is still at the foot that has just touched it the ball is as good as held.
            float held = Tick - c.TouchTick < 8 ? .08f : 0;
            // A ball that nobody moves is there for the taking, and it takes no great tackler.
            float idle = Standing(c), still = .06f * idle;
            // A leg drawn back for a kick cannot guard it, until it has come down again.
            float drawn = c.Kicking(Tick) ? .2f * Math.Clamp((c.KickStrike - Tick - 6) / 16f, 0, 1) : 0;
            // Somebody who is just going past the other way cannot be stopped as easily as one who runs straight at the boot. What counts is how they move against each other: for a man
            // who runs beside him at the same pace he hardly moves at all.
            V flies = c.Velocity - p.Velocity;
            float at = V.Dot(Unit(flies), Unit(p.P - c.P)), quick = Math.Clamp((Len(at > .8f ? c.Velocity : flies) - 3) / 3, 0, 1);
            float past = quick * (at > .8f ? -.6f * (at - .8f) : .12f * Math.Clamp(.8f - at, 0, 1));
            return Even - past + .66f * (Min(exposed, 1.1f) - .55f) + (front > 0 ? .4f : 0) * front + beside + drawn + still - held - (c.Has(Talent.Oak) ? .54f : .36f) * covered
                + .13f * (1 - .7f * idle) * p.Is(Stat.StandingTackle) - .05f * c.Is(Stat.Dribbling) - .02f * c.Is(Stat.BallControl) + .05f * (p.Is(Stat.Strength) - c.Is(Stat.Strength));
        }

        void SlideStep(Player p)
        {
            if (p.Keeper) { DiveStep(p); return; }
            p.Slide--;
            // He throws himself into it within the first steps and then the grass takes his pace.
            if (SlideTicks - p.Slide <= Launch) p.Velocity = Lerp(p.Velocity, p.Face * p.SlidePace, 1f / (Launch + 1 - (SlideTicks - p.Slide)));
            else p.Velocity *= 1 - 1.1f * Dt;
            p.Travel();
            p.Stride = (p.Stride + Dt * 4) % (2 * PI);
            int age = SlideTicks - p.Slide;
            if (p.KickResult == 0 && age >= 3 && age <= 42 && Ball.H < .45f && State == Phase.Play && p.Id != spent)
            {
                // The leading boot sweeps along the ground ahead of the hip.
                V leg = p.P + p.Face * .92f;
                V hip = p.P + p.Face * .3f;
                float sweep = .5f + .05f * p.Is(Stat.SlidingTackle) + (p.Has(Talent.Sweeper) ? .08f : 0);
                if (Dist(leg, Ball.P) < sweep || Dist(hip, Ball.P) < sweep - .05f)
                {
                    p.KickResult = 1;
                    Teams[p.Team].SlidesWon++;
                    var loser = Carrier >= 0 && Players[Carrier].Team != p.Team ? Players[Carrier] : null;
                    WinBall(p, loser);
                    if (loser != null) Stagger(loser, p.Face, .8f, 40);
                    // It leaves the boot the way it was struck: off the toe to the side it lies on, and the best of them hook it back towards themselves.
                    float aside = Cross2(p.Face, Ball.P - leg);
                    Ball.Play(p.Face * (p.Has(Talent.Sweeper) ? Len(p.Velocity) * .5f : Len(p.Velocity) * .65f + 1.5f) + Left(p.Face) * (aside * 7), .5f);
                }
            }
            // Whoever has got the ball is up again sooner than whoever has missed it.
            if (p.Slide == 0) (p.Cooldown, p.Down) = p.KickResult == 1 ? (Sooner(p, 34), Sooner(p, 30)) : (Sooner(p, 52), Sooner(p, 46));
            else if (p.Cooldown > 0) p.Cooldown--;
        }

        // A second press gets a slider who missed back on his feet sooner. The computer does it when it sees that the ball has gone.
        void GetUp(Player p)
        {
            if (p.Keeper || p.Slide <= 0 || SlideTicks - p.Slide < 34) return;
            p.Slide = 0;
            p.Cooldown = Sooner(p, 30);
            p.Down = Sooner(p, 26);
        }

        // A tackler's touch takes the ball off its carrier, if it has one, and leaves it loose.
        void WinBall(Player p, Player? loser)
        {
            if (loser != null)
            {
                // The dispossessed player cannot trap the ball again in the same tick.
                loser.Cooldown = Math.Max(loser.Cooldown, 14);
                if (loser.Kicking(Tick))
                {
                    loser.KickKind = Kick.None;
                    Teams[loser.Team].Whiffs++;
                    Teams[loser.Team].Dispossessed++;
                }
            }
            Carrier = passer = shooter = striker = Receiver = spent = -1;
            Last = p.Id;
            p.LastAction = Tick;
            p.Contact = Touch.Tackle;
        }

        // How much of a push a player withstands: his strength, more so while he shields the ball with his feet set.
        // Set for the challenge, a defender pushes harder too, and so does whoever likes a fight.
        float Might(Player p) => (1 + .21f * p.Is(Stat.Strength) + .18f * p.Build + (p.Id == Carrier ? 0 : .04f * p.Is(Stat.Aggression)))
            * (1 + (p.Has(Talent.Oak) ? 1.1f : .7f) * p.Shield + (p.Jockeying ? .2f : 0)) * (Tick - p.StumbleTick < 60 || p.Grounded(Tick) ? .5f : 1);

        // Bodies cannot overlap: whoever has more might gives less ground. Opponents who meet lean on each other, and a hard
        // knock staggers the one who takes more of it and may shake the ball loose.
        // through: whom all others let pass, or nobody.
        void Separate(Player? through = null)
        {
            int first = First;
            for (int i = 0; i < 21; i++)
            {
                var a = Players[InTurn(first, i)];
                if (a.SentOff || a == through) continue;
                for (int j = i + 1; j < 22; j++)
                {
                    var b = Players[InTurn(first, j)];
                    V diff = a.P - b.P;
                    if (diff.LengthSquared() >= .36f || b.SentOff || b == through) continue;
                    float gap = Len(diff), ma = Might(a), mb = Might(b), share = mb / (ma + mb);
                    V n = gap < .001f ? new V(1, 0) : diff / gap;
                    a.P += n * ((.6f - gap) * share);
                    b.P -= n * ((.6f - gap) * (1 - share));
                    if (a.Team == b.Team || a.Slide > 0 || b.Slide > 0) continue;
                    a.Brace = b.Brace = 1;
                    a.BraceSide = Cross2(a.Face, -n);
                    b.BraceSide = Cross2(b.Face, n);
                    float closing = V.Dot(b.Velocity - a.Velocity, n);
                    if (closing <= 0) continue;
                    // The momentum into each other is spent, each taking the share his opponent's might deals him.
                    a.Velocity += n * (closing * .8f * share);
                    b.Velocity -= n * (closing * .8f * (1 - share));
                    Knock(a, b, n, closing * share);
                    Knock(b, a, -n, closing * (1 - share));
                }
            }
        }

        void Knock(Player p, Player by, V push, float impact)
        {
            if (impact < 1.7f * (1 + .2f * p.Is(Stat.Balance)) || Tick - p.StumbleTick < 60) return;
            p.StumbleTick = Tick;
            p.StumbleDir = push;
            p.Velocity *= .7f;
            // Hit hard enough he cannot stay with the ball.
            if (p.Id != Carrier || p.Holding || impact < 3.6f * (1 + .12f * p.Is(Stat.Balance)) * (1 + .4f * p.Shield)) return;
            Carrier = -1;
            Ball.Velocity += push * 1.5f + by.Velocity * .3f;
        }
    }
}
