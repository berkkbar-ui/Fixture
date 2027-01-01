namespace FootballSim
{
    // Everything two machines must agree on before a match. The same setup and the same commands give the same match, bit for bit.
    public readonly record struct MatchSetup(uint Seed, Lineup Home, Lineup Away, int HalfSeconds, bool Knockout, int HomeLevel, int AwayLevel)
    {
        public Match Kickoff()
        {
            var m = new Match(Seed, Home, Away, HalfSeconds, Knockout);
            m.Level[0] = HomeLevel;
            m.Level[1] = AwayLevel;
            return m;
        }
    }

    // Copying a match, and telling two copies apart.
    public sealed partial class Match
    {
        // An independent copy without listeners.
        public Match Snapshot()
        {
            var m = (Match)MemberwiseClone();
            m.Players = Array.ConvertAll(Players, p => p.Copy());
            m.Teams = Array.ConvertAll(Teams, t => t.Copy());
            m.sides = Array.ConvertAll(sides, s => s.Copy());
            m.Selected = (int[])Selected.Clone();
            m.Level = (int[])Level.Clone();
            m.orders = (Command[])orders.Clone();
            m.Contacted = null;
            m.Happened = null;
            m.Log = null;
            return m;
        }

        // Put this match, which was set up alike, into the state of another. Its listeners stay.
        public void Restore(Match from)
        {
            for (int i = 0; i < 22; i++) Players[i] = from.Players[i].Copy();
            for (int i = 0; i < 2; i++)
            {
                Teams[i] = from.Teams[i].Copy();
                sides[i] = from.sides[i].Copy();
            }
            from.Selected.CopyTo(Selected, 0);
            from.Level.CopyTo(Level, 0);
            from.orders.CopyTo(orders, 0);
            (seed, Tick, Period, Clock, Added, State, Ball) = (from.seed, from.Tick, from.Period, from.Clock, from.Added, from.State, from.Ball);
            (Carrier, Last, Receiver, passer, shooter, giveGo, spent) = (from.Carrier, from.Last, from.Receiver, from.passer, from.shooter, from.giveGo, from.spent);
            (holders, turnover, offside, through, conceding) = (from.holders, from.turnover, from.offside, from.through, from.conceding);
            (shotTick, striker, released, keeperPace, keeperGap, keeperSlip) = (from.shotTick, from.striker, from.released, from.keeperPace, from.keeperGap, from.keeperSlip);
            onFrame = from.onFrame;
            (Practice, Laid, Lesson, PressureOn, over, start) = (from.Practice, from.Laid, from.Lesson, from.PressureOn, from.over, from.start);
            (advantageEnd, advantageTeam, foulSpot, foulBy, cardOwed) = (from.advantageEnd, from.advantageTeam, from.foulSpot, from.foulBy, from.cardOwed);
            (pause, placed, setPiece, restartKind, takeSpot, takeFace) = (from.pause, from.placed, from.setPiece, from.restartKind, from.takeSpot, from.takeFace);
            (nextTeam, nextSpot, nextPenalty) = (from.nextTeam, from.nextSpot, from.nextPenalty);
            (routine, spot, penaltyTeam, duel, flight, straying) = (from.routine, from.spot, from.penaltyTeam, from.duel, from.flight, from.straying);
            (stray, strayed, wanted, lost, spare) = (from.stray, from.strayed, from.wanted, from.lost, from.spare);
            (unpushed, pushed) = (from.unpushed, from.pushed);
        }

        // Two copies of a match that differ anywhere soon differ here: every random draw and every collision feeds into it.
        public uint Checksum()
        {
            uint sum = 2166136261;
            void Add(int bits) => sum = unchecked((sum ^ (uint)bits) * 16777619);
            void Real(float value) => Add(BitConverter.SingleToInt32Bits(value));
            Add((int)seed);
            Add(Tick);
            Add((int)State);
            Add(Carrier);
            Add(striker);
            Add(onFrame ? 1 : 0);
            if (Practice)
            {
                Add(Laid); Add((int)Lesson); Add(PressureOn ? 1 : 0); Add(over);
                Real(start.X); Real(start.Y);
            }
            Add(Teams[0].Goals * 64 + Teams[1].Goals);
            Real(Ball.P.X);
            Real(Ball.P.Y);
            Real(Ball.H);
            for (int i = 0; i < 22; i++)
            {
                var p = Players[i];
                Real(p.P.X);
                Real(p.P.Y);
                Real(p.Stamina);
                Add(p.Spot * 32 + p.Who.Number);
            }
            return sum;
        }
    }
}
