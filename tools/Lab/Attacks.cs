using FootballSim;

// How attacks go: how many possessions get into the last third and the box, what ends them there, and what the man on the ball chooses.
internal static class Attacks
{
    public static void Run(int games, int half)
    {
        var all = Enumerable.Range(0, games).AsParallel().Select(i => One((uint)(i * 97 + 3), half)).ToArray();
        double S(string k) => all.Sum(d => d.GetValueOrDefault(k)) / games;
        foreach (var part in new[] { "reach", "end", "third", "box", "came" })
            Console.WriteLine($"{part,-6} " + string.Join("  ", all.SelectMany(d => d.Keys).Distinct().Where(k => k.StartsWith(part + " ")).OrderByDescending(S).Select(k => $"{k[(part.Length + 1)..]} {S(k):0.0}")));
        Safety(all);
    }

    private static void Safety(Dictionary<string, double>[] all)
    {
        foreach (var kind in new[] { "pass", "thru", "carry" })
            Console.WriteLine($"{kind} thought safe by tenths, share that arrived (and how many): " + string.Join("  ", Enumerable.Range(0, 11).Select(t =>
            {
                double his = all.Sum(d => d.GetValueOrDefault($"safe {kind} {t}:his")), lost = all.Sum(d => d.GetValueOrDefault($"safe {kind} {t}:lost"));
                return his + lost < 5 ? "" : $".{t}: {100 * his / (his + lost):0} % ({his + lost})";
            })));
    }

    private static Dictionary<string, double> One(uint seed, int half)
    {
        var m = new Match(seed, Lineup.Of((int)(seed % 4)), Lineup.Of((int)(seed / 4 % 4)), half, false);
        var sums = new Dictionary<string, double>();
        // What came of a choice in the last third within four seconds: a shot, or the ball lost.
        var waiting = new List<(int Tick, int Team, int Shots, string What)>();
        void Count(string what) => sums[what] = sums.GetValueOrDefault(what) + 1;
        string meant = "";
        int kicks = 0, done = 0, side = 0;
        string sent = "";
        // Whether his side still has the ball a second after he chose to keep it.
        string carry = "";
        int carrier = 0, carryTick = 0;
        m.Log = line =>
        {
            int arrow = line.IndexOf("-> ");
            if (arrow < 0 || m.Carrier < 0) return;
            float ax = m.Ball.P.X * m.Direction(m.Carrier / 11);
            if (ax > 18) Count((Match.InBox(m.Ball.P, m.Direction(m.Carrier / 11)) ? "box " : "third ") + line[(arrow + 3)..].Split(' ')[0]);
            if (line.Contains("-> Pass") || line.Contains("-> Through")) meant = (line.Contains("-> Pass") ? "pass " : "thru ") + (int)(float.Parse(line[(line.LastIndexOf(' ') + 1)..]) * 10);
            string what = line[(arrow + 3)..].Split(' ')[0];
            int by = m.Carrier / 11;
            if (what == "None" && carry == "") (carry, carrier, carryTick) = ("carry " + (int)(float.Parse(line[(line.LastIndexOf(' ') + 1)..]) * 10), by, m.Tick);
            if (ax > 18 && !waiting.Any(w => w.What == what && m.Tick - w.Tick < 120)) waiting.Add((m.Tick, by, m.Teams[by].Shots - 0, what));
        };
        int team = -1; float far = -60; int shots = 0;
        // What became of the ball between two possessions: passed, or got away from a man who ran with it, and how close the next one was then.
        int before = -1, kicked = 0; string loose = "";
        while (m.State != Phase.Finished)
        {
            m.Step();
            if (m.Carrier < 0 && before >= 0) loose = m.Teams[before / 11].Attempts + m.Teams[before / 11].Shots > kicked ? m.Players[before].KickKind.ToString() : "touch";
            if (m.Carrier >= 0)
            {
                if (before >= 0 && before / 11 != m.Carrier / 11) loose = "taken";
                kicked = m.Teams[m.Carrier / 11].Attempts + m.Teams[m.Carrier / 11].Shots;
            }
            before = m.Carrier;
            if (m.Teams[0].Attempts + m.Teams[1].Attempts > kicks)
            {
                kicks = m.Teams[0].Attempts + m.Teams[1].Attempts;
                (sent, side) = (meant, m.Last / 11);
                done = m.Teams[side].Completed;
                meant = "";
            }
            else if (sent != "" && m.Carrier >= 0)
            {
                Count($"safe {sent}:{(m.Carrier / 11 == side ? "his" : "lost")}");
                sent = "";
            }
            if (carry != "" && (m.Tick - carryTick > 120 || m.State != Phase.Play || m.Carrier >= 0 && m.Carrier / 11 != carrier))
            {
                Count($"safe {carry}:{(m.State != Phase.Play || m.Carrier >= 0 && m.Carrier / 11 != carrier ? "lost" : "his")}");
                carry = "";
            }
            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                var w = waiting[i];
                bool shot = m.Teams[w.Team].Shots > w.Shots, lost = m.Carrier >= 0 && m.Carrier / 11 != w.Team || m.State != Phase.Play;
                if (!shot && !lost && m.Tick - w.Tick < 480) continue;
                Count($"came {w.What}:{(shot ? "shot" : lost ? "lost" : "kept")}");
                waiting.RemoveAt(i);
            }
            if (m.State != Phase.Play || m.Carrier < 0) continue;
            int now = m.Carrier / 11;
            if (now != team)
            {
                if (team >= 0)
                {
                    Count("reach all");
                    if (far > 0) Count("reach half"); if (far > 18) Count("reach third"); if (far > 36) Count("reach box");
                    int s = m.Teams[team].Shots;
                    if (s > shots) Count("reach shot");
                    if (far > 18 && s == shots) Count($"end {loose}>{m.Players[m.Last].Contact}");
                }
                (team, far, shots) = (now, -60, m.Teams[now].Shots);
            }
            var b = m.Ball.P;
            float at = b.X * m.Direction(now);
            far = Math.Max(far, at > 36 && !Match.InBox(b, m.Direction(now)) ? 35 : at);
        }
        return sums;
    }
}
