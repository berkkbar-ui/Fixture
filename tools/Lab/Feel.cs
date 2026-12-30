using FootballSim;
using V = System.Numerics.Vector2;

// How the match feels to somebody who plays it, in numbers: what the computer does about a man who stands still with the ball, what tackles and turns
// bring, whether keepers stop as many shots as real ones, whether the ball ever moves without a cause, and what the referee does with the time.
internal static class Feel
{
    private const float Dt = MathGame.Dt;
    private static readonly string[] Levels = ["Beginner", "Amateur", "Professional", "World Class"];

    public static void Run(string what, int size)
    {
        var parts = new (string Name, Action<int> Part)[] { ("idle", Idles), ("tackles", Tackles), ("keepers", Savings), ("turns", Turning), ("jumps", Jumping), ("referee", Refereed), ("reading", Read) };
        foreach (var (name, part) in parts)
            if (what is "all" || what == name) part(size);
    }

    private static double Share<T>(IReadOnlyCollection<T> some, Func<T, bool> what) => 100.0 * some.Count(what) / Math.Max(1, some.Count);
    private static double Middle(IEnumerable<double> some) { var all = some.Order().ToArray(); return all.Length == 0 ? 0 : all[all.Length / 2]; }

    // Moments of matches between computers, from which somebody else plays on.
    private static IEnumerable<Match> Moments(uint seed, int level, int every, Func<Match, bool> fits)
    {
        var m = new Match(seed, Lineup.Of((int)(seed % 4)), Lineup.Of((int)(seed / 4 % 4)), 240, false) { Level = { [0] = level, [1] = level } };
        for (int next = 0; m.State != Phase.Finished; m.Step())
        {
            if (m.Tick < next || m.State != Phase.Play || m.Placed || m.Carrier < 0) continue;
            var p = m.Players[m.Carrier];
            if (p.Keeper || p.Holding || p.Kicking(m.Tick) || p.Tricking(m.Tick) || !fits(m)) continue;
            next = m.Tick + every;
            yield return m.Snapshot();
        }
    }

    private static uint Seed(int i) => (uint)(i * 97 + 5);
    private static void Drive(Match m, int team, Command order) { if (team == 0) m.Step(order); else m.Step(null, order); }

    // ---- Standing still with the ball

    // Space: how far the nearest opponent is at first. Challenged, Lost: seconds until an opponent goes for the ball and until his side no longer has it, or
    // infinity if that takes longer than half a minute.
    internal readonly record struct Idle(float Space, double Challenged, double Lost);

    // He takes the ball in the middle of the pitch and does nothing more, or only holds the button that shields it.
    // within: only moments with an opponent as near as that are played on.
    internal static Idle[] Stand(int level, bool shield, int matches, float within = float.MaxValue) => [.. Enumerable.Range(0, matches).AsParallel().SelectMany(i =>
        Moments(Seed(i), level, 2400, m => Math.Abs(m.Ball.P.X) < 35).Where(m => m.Space(m.Carrier / 11, m.Players[m.Carrier].P) < within).Select(m =>
        {
            int team = m.Carrier / 11, start = m.Tick;
            float space = m.Space(team, m.Players[m.Carrier].P);
            double challenged = double.PositiveInfinity;
            for (int t = 0; t < 30 * 120; t++)
            {
                Drive(m, team, new Command { Jockey = shield });
                if (double.IsInfinity(challenged) && m.Players.Any(o => o.Team != team && (o.LungeTick >= start || o.Slide > 0 && !o.Keeper) && V.Distance(o.P, m.Ball.P) < 2)) challenged = t * Dt;
                if (m.State != Phase.Play || m.Last / 11 != team) return new Idle(space, challenged, t * Dt);
            }
            return new Idle(space, challenged, double.PositiveInfinity);
        }).ToArray())];

    private static void Idles(int size)
    {
        for (int level = 0; level < 4; level++)
            foreach (bool shield in new[] { false, true })
            {
                var all = Stand(level, shield, size);
                Console.WriteLine($"idle     {Levels[level],-12} {(shield ? "shielding" : "nothing  ")} {all.Length,4} times: challenged after {Middle(all.Select(r => r.Challenged)):0.0} s, within 2 s {Share(all, r => r.Challenged <= 2):0} % ({Share([.. all.Where(r => r.Space < 8)], r => r.Challenged <= 2):0} % with somebody within 8 m), " +
                    $"lost after {Middle(all.Select(r => r.Lost)):0.0} s, kept 10 s {Share(all, r => r.Lost > 10):0} %, kept 30 s {Share(all, r => double.IsInfinity(r.Lost)):0} %");
            }
        // A whole match without touching a button.
        var goals = Enumerable.Range(0, size * 5).AsParallel().Select(i =>
        {
            var m = new Match(Seed(i), Lineup.Of(i % 4), Lineup.Of(i / 4 % 4), 240, false) { Level = { [1] = 3 } };
            while (m.State != Phase.Finished) m.Step(new Command { Skip = true });
            return (m.Teams[0].Goals, m.Teams[1].Goals);
        }).ToArray();
        Console.WriteLine($"idle     nobody plays against World Class, {goals.Length} matches: goalless {Share(goals, g => g is (0, 0)):0} %, the computer scores {goals.Average(g => g.Item2):0.00} and lets in {goals.Average(g => g.Item1):0.00}");
    }

    // ---- Somebody who plays

    // A person of ordinary skill: runs at whoever has the ball and presses the button when he is there, takes the ball forwards, passes when somebody
    // closes him down and shoots when he is near enough. He only knows what is on the screen and points in eight directions.
    internal sealed class Somebody(int team, int seed)
    {
        private readonly Random chance = new(seed);
        private int next, change;
        private static V Eighth(V way) { float a = MathF.Round(MathF.Atan2(way.Y, way.X) / (MathF.PI / 4)) * MathF.PI / 4; return new V(MathF.Cos(a), MathF.Sin(a)); }

        public Command Play(Match m)
        {
            var order = new Command { Skip = true };
            var p = m.Players[m.Selected[team]];
            var goal = new V(m.Direction(team) * MathGame.End, 0);
            if (m.Carrier >= 0 && m.Carrier / 11 == team)
            {
                order.Move = Eighth(goal - p.P);
                float space = m.Space(team, p.P + order.Move * 1.5f);
                order.Sprint = space > 5;
                if (m.Tick < next) return order;
                float far = V.Distance(m.Ball.P, goal);
                if (m.Placed || far < 20 || space < 2.5f)
                {
                    next = m.Tick + 40 + chance.Next(30);
                    order.Action = far < 22 && !m.Players[m.Carrier].Holding && !m.Placed ? Act.Shoot : Act.Pass;
                    order.Power = order.Action == Act.Shoot ? .55f + .2f * chance.NextSingle() : .2f + .3f * chance.NextSingle();
                    if (order.Action == Act.Shoot) order.Move = new V(0, chance.Next(2) * 2 - 1);
                    else if (m.Players.Where(q => q.Team == team && q.Id != p.Id && !q.Keeper && !q.SentOff && V.Distance(q.P, p.P) is > 6 and < 25)
                        .MaxBy(q => m.Space(team, q.P) + .2f * (q.P.X - p.P.X) * m.Direction(team)) is Player mate) order.Move = Eighth(mate.P - m.Ball.P);
                }
                return order;
            }
            var way = m.Ball.P + m.Ball.Velocity * .25f - p.P;
            order.Move = way.Length() < .1f ? default : Eighth(way);
            order.Sprint = way.Length() > 3;
            if (m.Tick >= change && V.Distance(m.Players[m.NextSwitch(team)].P, m.Ball.P) < way.Length() - 4) (order.Action, change) = (Act.Switch, m.Tick + 60);
            else if (m.Tick >= next && m.Carrier >= 0 && V.Distance(p.P, m.Ball.P) < 1.35f + .3f * chance.NextSingle()) (order.Action, next) = (Act.Tackle, m.Tick + 50 + chance.Next(30));
            return order;
        }
    }

    // What a person's standing tackles bring in a match. Front, Back: those made from the side the other man looks to, with the ball in reach, and those
    // through his back. Kept: his side still has the ball two seconds after he won it.
    // Met: those that came down while an opponent had the ball within reach, and MetWon what they won.
    internal readonly record struct Duels(int Tried, int Won, int Kept, int Fouls, int Cards, int Goals, int Against, int Front, int FrontWon, int Back, int BackWon, int Met, int MetWon);

    internal static Duels[] Tackle(int level, int matches) => [.. Enumerable.Range(0, matches).AsParallel().Select(i =>
    {
        var m = new Match(Seed(i), Lineup.Of(i % 4), Lineup.Of(i / 4 % 4), 240, false) { Level = { [1] = level } };
        var hands = new Somebody(0, i);
        int cards = 0, kept = 0, won = 0, front = 0, frontWon = 0, back = 0, backWon = 0, met = 0, metWon = 0;
        var watched = new Queue<int>();
        m.Happened += e => { if (e.Kind is Moment.Yellow or Moment.Red && e.Player < 11) cards++; };
        while (m.State != Phase.Finished)
        {
            // The tick in which the boot of a tackle comes down.
            float side = 0;
            bool meets = false;
            if (m.Carrier >= 11)
                foreach (var p in m.Players)
                    if (p.Team == 0 && p.Id == m.Selected[0] && p.LungeTick + Match.Lunge == m.Tick + 1 && V.Distance(p.P, m.Ball.P) < 1.5f)
                        (side, meets) = (V.Dot(V.Normalize(p.P - m.Players[m.Carrier].P), m.Players[m.Carrier].Face), true);
            m.Step(hands.Play(m));
            bool taken = m.Teams[0].StandingWon > won;
            if (meets) { met++; if (taken) metWon++; }
            if (side > .5f) { front++; if (taken) frontWon++; }
            if (side < -.5f) { back++; if (taken) backWon++; }
            if (taken) { won = m.Teams[0].StandingWon; watched.Enqueue(m.Tick + 240); }
            if (watched.Count > 0 && m.Tick >= watched.Peek()) { watched.Dequeue(); if (m.Last / 11 == 0) kept++; }
        }
        var s = m.Teams[0];
        return new Duels(s.StandingTackles, s.StandingWon, kept, s.Fouls, cards, s.Goals, m.Teams[1].Goals, front, frontWon, back, backWon, met, metWon);
    })];

    private static void Tackles(int size)
    {
        for (int level = 0; level < 4; level++)
        {
            var all = Tackle(level, size * 4);
            double tried = all.Sum(r => r.Tried), won = all.Sum(r => r.Won), fouls = all.Sum(r => r.Fouls);
            Console.WriteLine($"tackles  {Levels[level],-12} {all.Length} matches of a person: {tried / all.Length:0.0} standing tackles a match, won {100 * won / tried:0} %, kept for 2 s {100 * all.Sum(r => r.Kept) / won:0} % of those, from the front {100.0 * all.Sum(r => r.FrontWon) / all.Sum(r => r.Front):0} % of {all.Sum(r => r.Front)}, through his back {100.0 * all.Sum(r => r.BackWon) / all.Sum(r => r.Back):0} % of {all.Sum(r => r.Back)}, " +
                $"fouls {fouls / all.Length:0.0} a match, booked {100 * all.Sum(r => r.Cards) / Math.Max(1, fouls):0} %, goals {all.Average(r => r.Goals):0.00} - {all.Average(r => r.Against):0.00}");
        }
    }

    // ---- Keepers

    // A shot on target in a match: from how far, and whether it went in or the keeper stopped it. The others hit a defender on the way.
    internal readonly record struct Faced(float Far, bool Goal, bool Saved);

    internal static Faced[] Shots(int level, int matches) => [.. Enumerable.Range(0, matches).AsParallel().SelectMany(i =>
    {
        var found = new List<Faced>();
        var m = new Match(Seed(i), Lineup.Of(i % 4), Lineup.Of(i / 4 % 4), 240, false) { Level = { [0] = level, [1] = level } };
        float far = -1;
        int struck = 0;
        m.Happened += e =>
        {
            if (far < 0 || m.Tick - struck > 400) return;
            if (e.Kind is Moment.Goal or Moment.Save) { found.Add(new Faced(far, e.Kind == Moment.Goal, e.Kind == Moment.Save)); far = -1; }
        };
        while (m.State != Phase.Finished)
        {
            (int home, int away) = (m.Teams[0].ShotsOnTarget, m.Teams[1].ShotsOnTarget);
            int shots = m.Teams[0].Shots + m.Teams[1].Shots;
            m.Step();
            if (m.Teams[0].Shots + m.Teams[1].Shots > shots) far = -1;
            int by = m.Teams[0].ShotsOnTarget > home ? 0 : m.Teams[1].ShotsOnTarget > away ? 1 : -1;
            if (by < 0) continue;
            (far, struck) = (V.Distance(m.Ball.P, new V(m.Direction(by) * MathGame.End, 0)), m.Tick);
        }
        return found;
    })];

    // Shots of a person with nobody in the way, all on target: which of them this keeper stops.
    internal static bool[] Stopped(int level, float far, int shots) =>
    [
        .. Enumerable.Range(0, shots).AsParallel().Select(i =>
        {
            var m = Alone(i);
            m.Level[1] = level;
            float across = (i % 7 - 3) * 2.2f, x = MathF.Sqrt(Math.Max(1, far * far - across * across));
            var (p, k) = (m.Players[9], m.Players[11]);
            (p.P, p.Face) = (new V(MathGame.End - x, across), V.UnitX);
            m.Ball = new Ball { P = p.P + new V(.5f, 0), H = MathGame.R };
            m.GiveBall(9);
            // The keeper has had the time to take his place.
            for (int t = 0; t < 120; t++) { m.Step(new Command()); }
            m.Step(new Command { Action = Act.Shoot, Power = .5f + .3f * (i % 5) / 4f, Move = new V(0, i % 2 == 0 ? 1 : -1) });
            for (int t = 0; t < 360 && m.State == Phase.Play && m.Teams[1].Saves == 0; t++) m.Step(new Command());
            return m.Teams[0].ShotsOnTarget == 0 ? -1 : m.Teams[0].Goals > 0 ? 0 : m.Teams[1].Saves > 0 ? 1 : -1;
        }).Where(r => r >= 0).Select(r => r == 1)
    ];

    private static readonly (float From, float To)[] Bands = [(0, 11), (11, 16.5f), (16.5f, 24), (24, 40)];

    private static void Savings(int size)
    {
        for (int level = 0; level < 4; level++)
        {
            var all = Shots(level, size * 25);
            Console.WriteLine($"keepers  {Levels[level],-12} {all.Length} shots on target in matches: stopped {Share(all, s => s.Saved):0} %;  " + string.Join("  ", Bands.Select(b =>
            {
                var some = all.Where(s => s.Far >= b.From && s.Far < b.To).ToArray();
                return $"{b.From}-{b.To} m {Share(some, s => s.Saved):0} % of {some.Length}";
            })) + "   a person's, nobody in the way: " + string.Join("  ", new[] { 8f, 12, 16, 20, 25 }.Select(f => $"{f} m {Share(Stopped(level, f, size * 60), s => s):0} %")));
        }
    }

    // ---- Turns with the ball

    // Nobody near: home 9 with the ball in the middle, all others at the side.
    private static Match Alone(int seed, int stats = 0)
    {
        // As good as that at everything but his pace: a faster man has more to turn.
        var him = Lineup.Of(0).Rated(stats == 0 ? 75 : stats);
        him = him.With(9, him.Players[9].With(Stat.SprintSpeed, 75));
        var m = stats == 0 ? new Match((uint)seed + 1) : new Match((uint)seed + 1, him, Lineup.Of(1).Rated(75));
        while (m.State != Phase.Play) m.Step(new Command { Skip = true });
        foreach (var q in m.Players)
            if (q.Id != 9) (q.P, q.Velocity) = (q.Keeper ? new V(m.Direction(q.Team) * -51, 0) : new V(q.Id * 2 - 44, q.Team == 0 ? 33 : -33), default);
        var p = m.Players[9];
        (p.P, p.Velocity, p.Face) = (V.Zero, default, V.UnitX);
        m.Ball = new Ball { P = new V(.5f, 0), H = MathGame.R };
        m.GiveBall(9);
        return m;
    }

    // Body, Ball: seconds until he and the ball go the new way (within 20 degrees, he at 60 % of the pace he had). Wide: how far the ball gets from him.
    internal readonly record struct Turn(double Body, double Ball, float Wide, bool Kept);

    internal static Turn[] Turns(float degrees, bool sprint, int stats, int times) => [.. Enumerable.Range(0, times).AsParallel().Select(i =>
    {
        var m = Alone(i, stats);
        var p = m.Players[9];
        // The others stay away, so that this measures him and nobody else.
        void Away() { foreach (var q in m.Players) if (q.Id != 9 && !q.Keeper) (q.P, q.Velocity) = (new V(q.Id * 2 - 44, q.Team == 0 ? 33 : -33), default); }
        for (int t = 0; t < 150 + i % 40; t++) { Away(); m.Step(new Command { Move = V.UnitX, Sprint = sprint }); }
        float a = (i % 2 == 0 ? degrees : -degrees) * MathF.PI / 180, before = p.Velocity.Length();
        var way = new V(MathF.Cos(a), MathF.Sin(a));
        double body = double.PositiveInfinity, ball = body;
        float wide = 0;
        for (int t = 1; t <= 300; t++)
        {
            Away();
            m.Step(new Command { Move = way, Sprint = sprint });
            float along = V.Dot(p.Velocity, way);
            if (double.IsInfinity(body) && along > .6f * before && along > .94f * p.Velocity.Length()) body = t * Dt;
            if (double.IsInfinity(ball) && V.Dot(m.Ball.Velocity, way) > .94f * m.Ball.Velocity.Length() && m.Ball.Velocity.Length() > 1) ball = t * Dt;
            wide = Math.Max(wide, V.Distance(m.Ball.P, p.P));
            if (m.Carrier != 9) return new Turn(body, ball, wide, false);
        }
        return new Turn(body, ball, wide, true);
    })];

    // The same turn in a match, with nobody within four metres when it begins: how often the ball is gone two seconds later.
    internal static double LostTurning(float degrees, bool sprint, int matches)
    {
        var all = Enumerable.Range(0, matches).AsParallel().SelectMany(i => Moments(Seed(i), 2, 240, m =>
        {
            var p = m.Players[m.Carrier];
            return m.Space(p.Team, p.P) > 4 && p.Velocity.Length() > 3 && Math.Abs(p.P.X) < 40 && Math.Abs(p.P.Y) < 26;
        }).Select((m, n) =>
        {
            int id = m.Carrier;
            float a = (n % 2 == 0 ? degrees : -degrees) * MathF.PI / 180;
            var way = MathGame.Rotate(MathGame.Unit(m.Players[id].Velocity), a);
            for (int t = 0; t < 240; t++)
            {
                Drive(m, id / 11, new Command { Move = way, Sprint = sprint });
                if (m.State != Phase.Play || m.Last / 11 != id / 11) return true;
            }
            return m.Carrier != id;
        }).ToArray()).ToArray();
        return Share(all, lost => lost);
    }

    private static void Turning(int size)
    {
        foreach (bool sprint in new[] { false, true })
            foreach (float degrees in new[] { 45f, 90, 135, 180 })
            {
                string by = string.Join("  ", new[] { 60, 75, 90 }.Select(stats =>
                {
                    var all = Turns(degrees, sprint, stats, size * 4);
                    return $"rated {stats}: he {Middle(all.Select(t => t.Body)):0.00} s, ball {Middle(all.Select(t => t.Ball)):0.00} s, at most {all.Average(t => t.Wide):0.0} m off, kept {Share(all, t => t.Kept):0} %";
                }));
                Console.WriteLine($"turns    {degrees,3} degrees {(sprint ? "sprinting" : "jogging  ")}  {by};  lost in a match {LostTurning(degrees, sprint, size):0} %");
            }
    }

    // ---- The ball

    // Where the ball moved further in a tick than it can by its own speed, or changed its speed with nobody touching it.
    internal static Dictionary<string, (int Times, double Worst)> Jumps(int matches, bool person)
    {
        var sum = new Dictionary<string, (int Times, double Worst)>();
        Parallel.For(0, matches, i =>
        {
            var mine = new Dictionary<string, (int Times, double Worst)>();
            void Note(string what, double by) { var (n, worst) = mine.GetValueOrDefault(what); mine[what] = (n + 1, Math.Max(worst, by)); }
            var m = new Match(Seed(i), Lineup.Of(i % 4), Lineup.Of(i / 4 % 4), 240, false);
            var hands = new Somebody(0, i);
            while (m.State != Phase.Finished)
            {
                var (before, state, held) = (m.Ball, m.State, m.Carrier >= 0 && m.Players[m.Carrier].Holding);
                if (person) m.Step(hands.Play(m)); else m.Step();
                if (state != Phase.Play || m.State != Phase.Play) continue;
                var now = m.Ball;
                var who = m.Carrier >= 0 ? m.Players[m.Carrier] : m.Players[m.Last];
                string doing = who.Holding ? held ? "held in the hands" : "taken into the hands" : who.Kicking(m.Tick) && who.TouchTick != m.Tick ? "during a backswing" : who.Tricking(m.Tick) ? "during a skill move" : who.KickStrike == m.Tick ? "at a kick"
                    : who.TouchTick == m.Tick ? who.TouchKind == 3 ? "at a first touch" : "at a dribble touch" : who.SaveTick == m.Tick ? "at a save" : who.LastAction == m.Tick ? "at another contact" : "with nobody touching it";
                float far = V.Distance(now.P, before.P) - Math.Max(now.Velocity.Length(), before.Velocity.Length()) * Dt, high = Math.Abs(now.H - before.H) - Math.Max(Math.Abs(now.Lift), Math.Abs(before.Lift)) * Dt;
                if (far > .02f) Note("moved " + doing, far);
                if (high > .02f) Note("height " + doing, high);
                before.Step();
                float push = V.Distance(now.Velocity, before.Velocity);
                if (push > .25f && doing is "during a backswing" or "with nobody touching it" && !who.Holding && push > .25f) Note("steered " + doing, push);
            }
            lock (sum) foreach (var (what, (n, worst)) in mine) { var (k, w) = sum.GetValueOrDefault(what); sum[what] = (k + n, Math.Max(w, worst)); }
        });
        return sum;
    }

    private static void Jumping(int size)
    {
        foreach (bool person in new[] { false, true })
            foreach (var (what, (times, worst)) in Jumps(size, person).OrderBy(j => j.Key))
                Console.WriteLine($"jumps    {(person ? "person  " : "computer")} {what,-40} {times / (double)size,8:0.0} a match, at most {worst:0.00} {(what.StartsWith("steered") ? "m/s" : "m")}");
    }

    // ---- The referee

    // How a half ends, and what happens between a decision and the next kick.
    internal sealed class Whistles
    {
        public int Halves, PenaltyLost, ShotInFlight, Attack;
        public double Added, InPlay;
        public Dictionary<string, List<double>> Stops = [];
        public Dictionary<string, List<double>> Moved = [];
    }

    internal static Whistles Referee(int matches)
    {
        var sum = new Whistles();
        Parallel.For(0, matches, i =>
        {
            var mine = new Whistles();
            var m = new Match(Seed(i), Lineup.Of(i % 4), Lineup.Of(i / 4 % 4), 240, false);
            string decision = "";
            int since = 0;
            bool penalty = false;
            m.Happened += e =>
            {
                if (e.Kind is Moment.Foul or Moment.Yellow or Moment.Red or Moment.Offside or Moment.Corner) decision = e.Kind.ToString();
                if (e.Kind == Moment.Penalty) penalty = true;
            };
            while (m.State != Phase.Finished)
            {
                var (state, at, tick) = (m.State, m.Ball.P, m.Tick);
                bool flying = m.Tick - m.ShotTick < 120 && m.Carrier < 0 && Math.Abs(m.Ball.Velocity.X) > 8;
                int with = m.Last / 11;
                bool attack = state == Phase.Play && !m.Placed && m.Ball.P.X * m.Direction(with) > 30;
                decision = "";
                m.Step();
                if (state is Phase.Penalty) penalty = false;
                if (state == Phase.Play) mine.InPlay++;
                if (state == Phase.Play && m.State is not (Phase.Play or Phase.Interval or Phase.Finished or Phase.Goal))
                {
                    since = m.Tick;
                    string kind = decision == "" ? m.State.ToString() : decision;
                    if (!mine.Moved.TryGetValue(kind, out var moved)) mine.Moved[kind] = moved = [];
                    moved.Add(V.Distance(at, m.Ball.P));
                    if (!mine.Stops.TryGetValue(kind, out var stops)) mine.Stops[kind] = stops = [];
                    stops.Add(m.State == Phase.Stopped ? m.Break * Dt : 0);
                }
                if (m.State is Phase.Interval or Phase.Finished && state is not (Phase.Interval or Phase.Goal))
                {
                    mine.Halves++;
                    mine.Added += m.Added * Dt;
                    if (penalty) mine.PenaltyLost++;
                    if (flying) mine.ShotInFlight++;
                    if (attack) mine.Attack++;
                    penalty = false;
                }
            }
            lock (sum)
            {
                sum.Halves += mine.Halves; sum.PenaltyLost += mine.PenaltyLost; sum.ShotInFlight += mine.ShotInFlight; sum.Attack += mine.Attack; sum.Added += mine.Added; sum.InPlay += mine.InPlay * Dt;
                foreach (var (from, to) in new[] { (mine.Stops, sum.Stops), (mine.Moved, sum.Moved) })
                    foreach (var (kind, some) in from) { if (!to.TryGetValue(kind, out var all)) to[kind] = all = []; all.AddRange(some); }
            }
        });
        return sum;
    }

    private static void Refereed(int size)
    {
        var w = Referee(size * 10);
        Console.WriteLine($"referee  {w.Halves} halves of 240 s: {w.Added / w.Halves:0} s added on average, ball in play {w.InPlay / w.Halves:0} s; blown while a shot was in the air {w.ShotInFlight}, during an attack in the last third {w.Attack}, with a penalty given and not taken {w.PenaltyLost}");
        foreach (var (kind, stops) in w.Stops.OrderBy(k => k.Key))
            Console.WriteLine($"referee  {kind,-9} {stops.Count,5} times: play stands still for {stops.Average():0.0} s before the restart is set up, and the ball moves {w.Moved[kind].Average():0.0} m in the tick of the whistle");
    }

    // ---- Interceptions

    // A pass along the ground that a defender could have got to before the man it was meant for, and whether his side took it.
    internal readonly record struct Pass(int Match, bool Reachable, bool Taken, bool Arrived);

    // level: that of the defenders. Those who pass are professionals each time, because the passes of beginners go to an opponent by themselves.
    internal static Pass[] Passed(int level, int matches) => [.. Enumerable.Range(0, matches).AsParallel().SelectMany(i =>
    {
        var found = new List<Pass>();
        var m = new Match(Seed(i), Lineup.Of(i % 4), Lineup.Of(i / 4 % 4), 240, false) { Level = { [1] = level } };
        bool struck = false;
        m.Contacted += e => struck |= !e.Save && e.Kind is Kick.Pass or Kick.Through;
        (int From, int To, bool Reachable) open = (-1, -1, false);
        while (m.State != Phase.Finished)
        {
            struck = false;
            m.Step();
            if (open.From >= 0 && (m.State != Phase.Play || m.Carrier >= 0 || m.Last != open.From))
            {
                if (m.State == Phase.Play) found.Add(new Pass(i, open.Reachable, m.Last / 11 != open.From / 11, m.Last / 11 == open.From / 11));
                open.From = -1;
            }
            if (struck && m.Receiver >= 0 && m.Receiver < 11 && m.State == Phase.Play) open = (m.Last, m.Receiver, Reachable(m));
        }
        return found;
    })];

    // Whether some opponent who sets out a quarter of a second after the kick, which is what a professional needs, gets to the line of the ball first.
    private static bool Reachable(Match m)
    {
        var b = m.Ball;
        var to = m.Players[m.Receiver];
        for (int k = 0; k < 240; k += 4)
        {
            for (int j = 0; j < 4; j++) b.Step();
            float t = (k + 4) * Dt;
            if (t > .3f && b.H < 1 && m.Players.Any(o => o.Team != to.Team && !o.SentOff && !o.Keeper && Reach(o, b.P, .25f) < t - .05f)) return true;
            if (Reach(to, b.P, .1f) <= t || Math.Abs(b.P.Y) > MathGame.Side || Math.Abs(b.P.X) > MathGame.End) return false;
        }
        return false;
    }

    private static float Reach(Player o, V at, float reaction)
    {
        var to = at - o.P;
        float far = Math.Max(.01f, to.Length());
        return reaction + (far < .7f ? 0 : o.RunTime(V.Dot(o.Velocity, to) / far, far - .7f));
    }

    private static void Read(int size)
    {
        for (int level = 0; level < 4; level++)
        {
            var all = Passed(level, size * 5);
            var some = all.Where(p => p.Reachable).ToArray();
            Console.WriteLine($"reading  {Levels[level],-12} {all.Length} passes along the ground: {Share(all, p => p.Arrived):0} % arrive; a defender could have been first at {some.Length} ({Share(all, p => p.Reachable):0} %) and took {Share(some, p => p.Taken):0} % of those, and {Share(all.Where(p => !p.Reachable).ToArray(), p => p.Taken):0} % of the others");
        }
    }
}
