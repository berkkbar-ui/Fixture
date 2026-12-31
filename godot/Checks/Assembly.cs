using Godot;
using FootballSim;
using System;
using System.Collections.Generic;
using System.Linq;

internal sealed partial class Scenarios
{
    // Whether every man is all there and in one piece: each of the ten bodies, outfield and goalkeeper, at every pace, in every gesture and at the ends of what he does, and all 22 with the
    // referee in a match. Measured on the points of the finished picture, not on what the rig meant to do. None of these may be released:
    // a limb around which there is nothing for 3 cm (a missing arm, a glove, boot or sock that floats), skin 12 mm out of the clothes over it, a hand or a forearm 3 cm in his own trunk or thigh.
    private void Assembly()
    {
        GD.Print("Bodies, clothes, gloves and boots in one piece");
        // 72 men and 36 heads, each of them twice. No two men of a club have the same one, and none of the officials and coaches looks like somebody who begins the match.
        var worn = Athlete.Heads.SelectMany(club => club).ToArray();
        Check(worn.Length == 72 && worn.GroupBy(h => h).Count(g => g.Count() == 2) == Athlete.Men, $"{worn.Length} men wear {worn.Distinct().Count()} heads, each twice");
        for (int club = 0; club < 4; club++)
        {
            Check(Athlete.Heads[club].Distinct().Count() == Squads.Clubs[club].Players.Length, $"{Squads.Clubs[club].Name}: {Athlete.Heads[club].Distinct().Count()} men with a head of their own");
            for (int other = club + 1; other < 4; other++)
                Check(Athlete.Heads[club].Take(11).Intersect(Athlete.Heads[other].Take(11)).Count() <= 2, $"{Squads.Clubs[club].Name} and {Squads.Clubs[other].Name}: at most two heads twice on the pitch");
        }
        var eleven = Game.fixture.Teams.SelectMany(team => team.Players.ToArray().Select(p => Athlete.Heads[team.Club][p.Number - 1])).ToArray();
        var others = Enumerable.Range(0, 5).Select(i => Athlete.Stranger(Game.fixture, i)).ToArray();
        Check(others.Distinct().Count() == 5 && !others.Intersect(eleven).Any(), $"officials and coaches have heads {string.Join(", ", others)}, none of them on the pitch");
        const float gap = .030f, bare = .012f, inside = .030f;
        Game.cast.Dress(Game.fixture);
        var man = People[5];
        // Each body with short sleeves and with long ones. Goalkeepers only have long ones.
        foreach (string body in Enumerable.Range(0, 10).SelectMany(n => n is 4 or 9 ? new[] { $"{n}L" } : [$"{n}", $"{n}L"]))
        {
            man.Wear(body[0] - '0', body.EndsWith('L'));
            Check(man.Shapes == 8, $"body {body}: its clothes have {man.Shapes} of 8 shapes");
            var worst = new Worst();
            foreach (var (name, frame, time) in Extremes())
            {
                man.Render(frame, time - .3f, 0, People);
                man.Render(frame, time, 0, People);
                worst.Add(name, man.Faults());
            }
            worst.Tell(this, $"body {body}", gap, bare, inside);
        }
        // Kicks, headers, tackles, falls, dives and throws, as they come.
        Game.cast.Dress(Game.fixture);
        var all = new Worst();
        for (uint seed = 1; seed <= 3; seed++)
        {
            m = new Match(seed);
            tape = new Tape();
            tape.Load(m, People);
            for (int tick = 0; tick < 3600; tick++)
            {
                m.Step();
                tape.Record();
                if (tick % 3 != 0) continue;
                var picture = tape.Read(tape.Now - Tape.Lag).A;
                for (int i = 0; i < 22; i++) People[i].Render(picture.Bodies[i], tape.Now / 120f, 0, People);
                if (tick % 90 == 0) for (int i = 0; i < 22; i++) if (!picture.Bodies[i].Hidden) all.Add($"match {seed}, tick {m.Tick}, player {i}", People[i].Faults());
            }
        }
        all.Tell(this, "in a match", gap, bare, inside);

        static IEnumerable<(string, BodyFrame, float)> Extremes()
        {
            // Away from everybody else, who would push his arms.
            var still = BodyFrame.Standing(new(200, 0, 200), 0);
            for (float t = 0; t < 4; t += .8f) yield return ("standing", still, 10 + t);
            yield return ("on his toes", still with { Alert = true }, 11);
            foreach (float speed in new[] { 1.4f, 3, 5.5f, 8 })
                for (int phase = 0; phase < 8; phase++)
                    yield return ($"{speed:F1} m/s", still with { Speed = speed, Soon = speed, Stride = phase * Mathf.Tau / 8 }, 12);
            foreach (float way in new[] { 1.57f, -1.57f, 3.1f })
                for (int phase = 0; phase < 4; phase++) yield return ("sideways and back", still with { Speed = 2.5f, Soon = 2.5f, Course = way, Stride = phase * Mathf.Tau / 4 }, 12);
            foreach (float lean in new[] { -.45f, .45f }) yield return ("in a bend", still with { Speed = 6, Soon = 6, Lean = lean, Stride = 1 }, 12);
            yield return ("tired", still with { Tired = 1 }, 12);
            yield return ("tired and running", still with { Tired = 1, Speed = 4, Soon = 4, Stride = 2 }, 12);
            foreach (var gesture in Enum.GetValues<Gesture>())
                if (gesture != Gesture.Sit) foreach (float t in new[] { .3f, .6f, 1.5f, 3 }) yield return ($"{gesture}", still with { Gesture = gesture, Target = new(8, 1, -12) }, 20 + t);
        }
    }

    // The worst of many pictures, and how many were over the line.
    private sealed class Worst
    {
        private readonly List<(string Name, float Far, string Where)>[] seen = [[], [], []];

        public void Add(string name, ((float Far, string Where) Gap, (float Far, string Where) Bare, (float Far, string Where) Inside) faults)
        {
            seen[0].Add((name, faults.Gap.Far, faults.Gap.Where));
            seen[1].Add((name, faults.Bare.Far, faults.Bare.Where));
            seen[2].Add((name, faults.Inside.Far, faults.Inside.Where));
        }

        public void Tell(Scenarios to, string who, params float[] limits)
        {
            string[] what = ["nothing around his {0} for {1:F1} cm", "skin of the {0} {1:F1} cm out of the clothes", "a hand or forearm {1:F1} cm in his {0}"];
            for (int k = 0; k < 3; k++)
            {
                var worst = seen[k].MaxBy(s => s.Far);
                int over = seen[k].Count(s => s.Far > limits[k]);
                to.Check(over == 0, $"{who}: {string.Format(what[k], worst.Where == "" ? "limbs" : worst.Where, worst.Far * 100)} at worst ({worst.Name}), {over} of {seen[k].Count} pictures over {limits[k] * 100:F1}");
            }
        }
    }
}