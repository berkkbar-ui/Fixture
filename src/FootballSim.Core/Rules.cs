using V = System.Numerics.Vector2;
using static FootballSim.DetMath;
using static FootballSim.MathGame;

namespace FootballSim
{
    // Fouls and cards.
    public sealed partial class Match
    {
        // A slider who takes man before ball is penalised; the ball-first challenge is legal and the carrier goes down.
        bool Foul()
        {
            int first = First;
            for (int k = 0; k < 22; k++)
            {
                var p = Players[InTurn(first, k)];
                // His leg has to be out before it can take anybody's.
                if (p.Slide <= 0 || SlideTicks - p.Slide < Launch || p.Keeper || p.SentOff) continue;
                int victimId = Carrier >= 0 ? Carrier : (Last / 11 != p.Team && Dist(Players[Last].P, Ball.P) < 2 ? Last : -1);
                if (victimId < 0) continue;
                var victim = Players[victimId];
                if (victim.Team == p.Team || victim.FallTick > Tick - 60) continue;
                // The sliding boot reaches ahead of the body; the body sweeps through the carrier's standing leg.
                V legs = p.P + p.Face * .55f;
                if (V.DistanceSquared(legs, victim.P) > .62f * .62f && V.DistanceSquared(p.P, victim.P) > .55f * .55f) continue;
                if (p.KickResult == 1)
                {
                    // Ball won first: the carrier is upended without a foul.
                    BringDown(victim);
                    continue;
                }
                if (Award(p, victim)) return true;
            }
            return false;
        }

        // The leg that is taken from under him costs a runner some of his pace, the grass takes the rest: see Lie.
        void BringDown(Player p)
        {
            p.FallTick = Tick;
            p.Velocity *= .75f;
        }

        // Laws of the Game 2025/26, Law 12, as far as the match knows what they ask about. A careless foul is only a free kick, a reckless one, which disregards the
        // danger to the opponent, is a caution, and one that endangers him is a sending-off. What endangers him is how hard he is hit, that is how much
        // faster than him the other one comes, and whether he can see it coming: not that somebody runs, which everybody does.
        // Denying an obvious goal-scoring opportunity is a sending-off, or a caution where the penalty restores it or play goes on. Stopping a promising
        // attack is a caution, and so is the fourth foul of one man. A slide from behind is judged like anything else: most of them are late and no more than that. Until 0.5.0
        // each one was booked, which made two fouls in three a card, where real referees book about one in six (docs/realism.md).
        // Metres a second at which one man runs into the other: a man standing still who is run down at a jog from behind (5.4 m/s) is well above the first, and one who is caught at
        // the pace of a walk below it. Set so that about every seventh foul is booked, as in real leagues.
        const float RecklessBehind = 3.1f, RecklessAhead = 6, Violent = 6.8f;
        const int Persistent = 4;

        // Ticks that play stands still: the whistle and the arm for a foul, the assistant's flag as well for offside, and longer while somebody is booked.
        const int FoulStop = 170, OffsideStop = 200, CardStop = 420;
        // Somebody was booked while play went on, and the card has not been shown yet.
        bool cardOwed;

        // How long after the time added on the referee still waits for a good moment to blow, in ticks.
        const int Patience = 15 * 120;

        // Law 7: a half ends when its time and what was added are over, but a penalty is always taken first. And like his real colleagues the referee does not
        // blow while a shot is in the air, during an attack in front of the goal, or before a corner or a free kick there has been taken.
        bool TimeIsUp()
        {
            int over = Clock - Duration - Added;
            if (over < 0 || State == Phase.Stopped && nextPenalty) return false;
            if (over >= Patience) return true;
            if (State == Phase.Play && shooter >= 0 && Tick - shotTick < 300) return false;
            bool stopped = State == Phase.Stopped;
            int team = stopped ? nextTeam : Carrier >= 0 ? Carrier / 11 : Last / 11;
            bool near = (stopped ? nextSpot : Ball.P).X * Direction(team) > End - 32;
            return !near || State is Phase.Throw or Phase.GoalKick or Phase.KickOff;
        }

        // How many opponents other than the keeper and the fouler could still come between a man and the goal.
        int Between(Player victim, Player fouler)
        {
            int dir = Direction(victim.Team), count = 0;
            for (int i = (1 - victim.Team) * 11 + 1; i < (1 - victim.Team) * 11 + 11; i++)
            {
                var o = Players[i];
                if (o == fouler || o.SentOff || o.Down > 0) continue;
                // Level with him counts if he is near enough to get there.
                float ahead = (o.P.X - victim.P.X) * dir;
                if (ahead > -1 && Abs(o.P.Y - victim.P.Y * (1 - Math.Clamp(ahead / 30, 0, 1))) < 6 + .35f * Max(0, ahead)) count++;
            }
            return count;
        }

        // What a foul takes away: 2 an obvious chance to score, 1 a promising attack, 0 neither.
        int Denied(Player victim, Player fouler)
        {
            int dir = Direction(victim.Team);
            float left = Dist(victim.P, new V(dir * End, 0));
            if (victim.Velocity.X * dir < 2.5f || Dist(Ball.P, victim.P) > 2.5f || left > 42) return 0;
            int between = Between(victim, fouler);
            return between == 0 && left < 30 && Abs(victim.P.Y) < 20 ? 2 : between <= 1 ? 1 : 0;
        }

        // Law 5: play goes on when that is worth more to him than the free kick. So he has the ball, runs at the goal with grass ahead of him, and most of the other side is
        // behind him or out of his way. Up to 0.6.1 it was enough that he ran, and two fouls in three were waved on, most of them for nothing.
        bool Promises(Player victim, Player fouler) => Carrier == victim.Id && Dist(Ball.P, victim.P) < 2.5f && victim.Velocity.X * Direction(victim.Team) > 3
            && Space(victim.Team, victim.P + victim.Face * 4) > 3 && Between(victim, fouler) <= Few;
        const int Few = 3;

        // For how many ticks the referee waits to see what becomes of it, and how much nearer to the goal it has to have come before that to be worth the foul, in metres. Law 5 says "a few seconds".
        const int Ripens = 300;
        const float Gained = 15;

        // Whether play stops after all, because the side that was fouled has got nothing out of it. A shot is what it was for, whatever becomes of that.
        bool CallBack(bool lost)
        {
            if (Tick >= advantageEnd) return false;
            if (shotTick >= advantageEnd - Ripens || !lost && Carrier >= 0 && (Ball.P.X - foulSpot.X) * Direction(advantageTeam) > Gained) { advantageEnd = 0; return false; }
            if (!lost) return false;
            Tell(Moment.Foul, foulBy);
            Stop(advantageTeam, foulSpot, false, FoulStop);
            return true;
        }

        // Returns whether play stopped. When advantage is played the victim runs on and the tick continues.
        bool Award(Player p, Player victim)
        {
            if (Practice) return false;
            Teams[p.Team].Fouls++;
            bool slide = p.Slide > 0;
            int booked = p.Bookings;
            if (slide) Teams[p.Team].SlideFouls++; else Teams[p.Team].TripFouls++;
            p.Slide = 0;
            p.Cooldown = 60;
            p.Down = 40;
            Moment call = Moment.Foul;
            // How fast he comes into him, and not how fast the two go past each other.
            float force = V.Dot(p.Velocity - victim.Velocity, Unit(victim.P - p.P));
            bool box = InBox(victim.P, Direction(victim.Team)), behind = V.Dot(p.Face, victim.Face) > .35f;
            // Violence is never let run on.
            bool violent = slide && behind && force > Violent;
            bool goesOn = !box && !violent && Promises(victim, p);
            int denied = Denied(victim, p);
            p.Offences++;
            if (violent || denied == 2 && !box && !goesOn) p.Bookings = 2;
            else if (force > (behind ? RecklessBehind : RecklessAhead) || denied == 2 || denied == 1 && !box && !goesOn || p.Offences == Persistent) p.Bookings++;
            Log?.Invoke($"t{Tick} p{p.Id} FOUL on {victim.Id} {(slide ? "slide" : "standing")} {(behind ? "from behind" : "from ahead")} at {force:F1} m/s denied {denied} box {box} advantage {goesOn} offence {p.Offences} booked {p.Bookings - booked}");
            if (p.Bookings > booked)
            {
                Teams[p.Team].Cards++;
                call = p.SentOff ? Moment.Red : Moment.Yellow;
                if (p.SentOff) Selected[p.Team] = NextSwitch(p.Team);
            }
            if (goesOn)
            {
                (advantageEnd, advantageTeam, foulSpot, foulBy) = (Tick + Ripens, victim.Team, victim.P, p.Id);
                // Play goes on, but the card counts, and the referee shows it as soon as the ball is dead.
                if (call == Moment.Foul) return false;
                cardOwed = true;
                Tell(call, p.Id, victim.Id);
                return false;
            }
            BringDown(victim);
            Tell(call, p.Id, victim.Id);
            Stop(victim.Team, victim.P, box, call == Moment.Foul ? box ? 300 : FoulStop : CardStop);
            return true;
        }
    }
}
