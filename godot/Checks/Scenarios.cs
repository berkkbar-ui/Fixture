using Godot;
using FootballSim;
using System;
using System.Collections.Generic;
using System.Linq;
using V = System.Numerics.Vector2;

// --scenarios: staged situations played through the real match, controls, menus and rig, then measured. --scenarios=Runs,Saves plays only these.
internal sealed partial class Scenarios(Game game) : Checks(game)
{
    private readonly List<string> failures = [];
    private Match m = null!;
    private Tape tape = null!;

    public override bool Stepping => false;
    public override bool Drawing => false;
    private Athlete[] People => Game.cast.People;

    public override void Frame()
    {
        Game.audio.Stop();
        Action[] all = [Levels, Menus, Orders, Colours, Buttons, Held, Runs, Posture, Everyone, Arms, Assembly, Ragged, Strikes, Skills, DeadBalls, Markers, Tackles, Header, Saves, Crowd, Sounds, Cameras, Fouled, Replays, Highlights, Replaced, Networked, Restarts, Adaptive, Drills];
        var asked = Game.Option("--scenarios")!.Split(',', StringSplitOptions.RemoveEmptyEntries);
        foreach (string name in asked.Except(all.Select(s => s.Method.Name))) Check(false, $"there is no scenario {name}");
        foreach (var scenario in all.Where(s => asked.Length == 0 || asked.Contains(s.Method.Name)))
        {
            try { scenario(); }
            catch (Exception e) { Check(false, $"{scenario.Method.Name} broke off: {e}"); }
        }
        GD.Print(failures.Count == 0 ? "SCENARIOS PASSED" : $"SCENARIOS FAILED ({failures.Count})");
        foreach (string f in failures) GD.Print("  " + f);
        Finish(failures.Count == 0);
    }

    // found: the figure, said if it is wrong. tools/known.txt excuses that one and no worse.
    private void Check(bool ok, string what, string found = "")
    {
        if (!ok && found != "") what += " => " + found;
        GD.Print((ok ? "  ok   " : "  FAIL ") + what);
        if (!ok) failures.Add(what);
    }

    private void Runs()
    {
        Run("sprint", 260, 120, t => new Command { Move = V.UnitX, Sprint = true }, 6.5f, .02f);
        Run("dribble", 360, 60, t => new Command { Move = t < 180 ? V.UnitX : new V(.7f, .7f) }, 4, .4f, true);
    }

    // The level is the opponent's. Against the computer the player's own team-mates stay at the baseline.
    private void Levels()
    {
        GD.Print("Difficulty");
        for (int level = 0; level < Fixture.Levels.Length; level++)
            foreach (bool two in new[] { false, true })
            {
                var match = new Fixture { Level = level, TwoPlayers = two }.Kickoff(1);
                Check(match.Level[1] == level && match.Level[0] == (two ? level : 2), $"{Fixture.Levels[level]}, {(two ? "two players: both sides" : "computer: the opponent only")}");
            }
        int?[] After(int level) => [.. new[] { -3, -1, 1, 2 }.Select(margin => new Fixture { Level = level }.Fitting(margin))];
        Check(After(0).SequenceEqual([null, null, null, 1]) && After(2).SequenceEqual([1, null, null, 3]) && After(3).SequenceEqual([2, null, null, null])
            && new Fixture { TwoPlayers = true }.Fitting(4) == null, "after a one-sided match the next level is suggested");
    }

    // How all 22 hold themselves, at ease and at every pace, over two strides. A knee bends by about 5 degrees in somebody who stands and straightens to less than
    // 20 once in each step of a walk. Ours come to 24, and to 36 at a jog, because a leg nearer its full length snaps when its foot lands. A runner's trunk leans forward by 5 to 10 degrees, 15 at the most: docs/realism.md.
    private void Posture()
    {
        GD.Print("Posture");
        Game.cast.Dress(Game.fixture);
        // A whistle can put him somewhere else, at rest, in the tick in which he plants his foot to turn.
        var halted = new Match(1);
        (halted.Players[9].Cut, halted.Players[9].Velocity) = (Player.Plant, default);
        var stopped = People[9].Capture(halted.Players[9], halted, -1, -1, null);
        People[9].Render(stopped, 0, 0, People);
        Check(stopped.CutAt.IsFinite() && People[9].Place(Bone.Foot(0)).IsFinite(), "a man who is stopped as he turns keeps his legs");
        // Whoever stands does so from the first picture on, also after a cut: then as well his knees are all but straight.
        float first = 0;
        for (int i = 0; i < 22; i++)
        {
            People[i].Render(BodyFrame.Standing(new(60 + i * 3, 0, 0), 0), .5f, 0, People);
            first = Mathf.Max(first, People[i].Squat);
        }
        Check(first < 14, "a man who stands is not in a squat in the first picture after a cut", $"both knees {first:F0} degrees");
        foreach (float speed in new[] { 0, 1.4f, 3, 5.5f, 8 })
        {
            var (straight, trunk, neck, squat) = (new float[22], new float[22], new float[22], new float[22]);
            // How far each arm comes ahead of the trunk and behind it, how much the elbow bends at least and at most, and how far inside the shoulder the hand gets.
            var (ahead, behind, open, bent, across) = (new float[22], new float[22], new float[22], new float[22], new float[22]);
            const int frames = 240, skipped = 120;
            for (int i = 0; i < 22; i++)
            {
                (straight[i], ahead[i], behind[i], open[i], across[i]) = (180, -180, 180, 180, -1);
                for (int f = 0; f < frames; f++)
                {
                    float t = f / 60f, stride = speed * t / StrideOf(speed);
                    People[i].Render(BodyFrame.Standing(new(i * 3, 0, -speed * t), 0) with { Speed = speed, Soon = speed, Stride = stride * Mathf.Tau % Mathf.Tau }, t, 0, People);
                    if (f < skipped) continue;
                    for (int leg = 0; leg < 2; leg++)
                    {
                        Vector3 hip = People[i].Place(Bone.Thigh(leg)), knee = People[i].Place(Bone.Leg(leg)), ankle = People[i].Place(Bone.Foot(leg));
                        straight[i] = Mathf.Min(straight[i], Mathf.RadToDeg((knee - hip).AngleTo(ankle - knee)));
                    }
                    // One leg is always under him or on its way there: both knees are never deeply bent at once.
                    squat[i] = Mathf.Max(squat[i], Mathf.Min(Knee(0), Knee(1)));
                    float Knee(int leg) => Mathf.RadToDeg((People[i].Place(Bone.Leg(leg)) - People[i].Place(Bone.Thigh(leg))).AngleTo(People[i].Place(Bone.Foot(leg)) - People[i].Place(Bone.Leg(leg))));
                    Vector3 up = (People[i].Place(Bone.Neck) - People[i].Place(Bone.Hips)).Normalized();
                    for (int arm = 0; arm < 2; arm++)
                    {
                        Vector3 shoulder = People[i].Place(Bone.Arm(arm)), elbow = People[i].Place(Bone.Fore(arm)), hand = People[i].Place(Bone.Hand(arm));
                        Vector3 way = elbow - shoulder;
                        float swing = Mathf.RadToDeg(Mathf.Atan2(way.Dot(up.Cross(Vector3.Right)), -way.Dot(up))), bend = Mathf.RadToDeg(way.AngleTo(hand - elbow));
                        (ahead[i], behind[i], open[i], bent[i]) = (Mathf.Max(ahead[i], swing), Mathf.Min(behind[i], swing), Mathf.Min(open[i], bend), Mathf.Max(bent[i], bend));
                        across[i] = Mathf.Max(across[i], (hand.X - shoulder.X) * (arm == 0 ? 1 : -1) * (shoulder.X < People[i].Place(Bone.Arm(1 - arm)).X == (arm == 0) ? 1 : -1));
                    }
                    trunk[i] += Ahead(Bone.Hips, Bone.Neck) / (frames - skipped);
                    neck[i] += Ahead(Bone.Neck, Bone.Head) / (frames - skipped);
                    float Ahead(int from, int to) => People[i].Place(to) - People[i].Place(from) is var d ? Mathf.RadToDeg(Mathf.Atan2(-d.Z, d.Y)) : 0;
                }
            }
            GD.Print($"  {speed:F1} m/s: the straightest knee {straight.Min():F0} to {straight.Max():F0} degrees, both bent at once {squat.Min():F0} to {squat.Max():F0}, the trunk {trunk.Min():F0} to {trunk.Max():F0} forward, the neck {neck.Min():F0} to {neck.Max():F0}");
            GD.Print($"      arms: ahead of the trunk {ahead.Average():F0} ({ahead.Min():F0} to {ahead.Max():F0}), behind it {-behind.Average():F0} ({-behind.Max():F0} to {-behind.Min():F0}), elbow {open.Average():F0} to {bent.Average():F0}, hand {across.Average() * 100:F0} cm inside the shoulder");
            Check(straight.Max() < (speed switch { < .1f => 12, 3 => 36, _ => 25 }) && trunk.Max() < 15, $"{speed:F1} m/s: legs that straighten and a trunk that stays up");
            Check(squat.Max() < (speed switch { < .1f => 12, < 2 => 38, _ => 48 }), $"{speed:F1} m/s: he does not squat as he goes", $"both knees {squat.Max():F0} degrees at worst");
        }

        // Metres of a whole stride, two steps.
        static float StrideOf(float speed) => speed < .1f ? 1 : 1.0f + .43f * speed;
    }

    // Half a minute of a match between computers: whoever runs stands on his feet instead of sliding over the grass, and no
    // chest changes its speed by more than 5 m/s from one tick to the next. A joint that turns 17 rad/s faster than a tick before snaps: that is
    // the hardest a knee is swung in a full kick, 2000 rad/s².
    // In a crowd, above all around a scorer, hands do not go through other people. Thirty pictures a second are enough here.
    private void Arms()
    {
        GD.Print("Arms among other people");
        Game.cast.Dress(Game.fixture);
        // Skin gives way by a centimetre where a man touches himself.
        foreach (var gesture in Enum.GetValues<Gesture>())
        {
            var worst = (Deep: -1f, Where: "", Who: 0);
            for (int i = 0; i < 22; i++)
                for (float time = 0; time < 4; time += .05f)
                {
                    People[i].Render(BodyFrame.Standing(new(i * 3, 0, 0), 0) with { Gesture = gesture, Target = new(i * 3 + 8, 1, -12) }, time, (int)gesture, People);
                    var (deep, where) = People[i].Tangled();
                    if (deep > worst.Deep) worst = (deep, where, i);
                }
            Check(worst.Deep < .012f, $"{gesture}: at most {worst.Deep * 100:F1} cm of a {worst.Where}, player {worst.Who}");
        }
        const int matches = 12, ticks = 1500;
        var (play, after, both) = (new double[matches], new double[matches], new double[matches]);
        for (uint seed = 1; seed <= matches; seed++)
        {
            m = new Match(seed);
            while (m.Tick < 1500 || m.State != Phase.Play) m.Step();
            tape = new Tape();
            tape.Load(m, People);
            var inside = new int[2];
            int crossed = 0, seen = 0;
            for (int tick = 0; tick < ticks + Match.Celebration; tick++)
            {
                // After a while the ball goes in, from open play and out of nobody's hands.
                bool party = tick >= ticks;
                if (tick == ticks)
                {
                    for (; m.State != Phase.Play || m.Carrier >= 0 || m.Advantage; tape.Record()) m.Step();
                    m.Last = 9;
                    m.Ball = new Ball { P = new(MathGame.End - .2f, 1), H = 1, Velocity = new(20, 0) };
                }
                m.Step();
                tape.Record();
                if (tick % 4 != 0) continue;
                var picture = tape.Read(tape.Now - Tape.Lag).A;
                for (int i = 0; i < 22; i++) People[i].Render(picture.Bodies[i], tape.Now / 120f, 0, People);
                for (int i = 0; i < 44; i++)
                {
                    bool through = false;
                    for (int k = 0; k < 22; k++)
                    {
                        var (low, high) = People[k].Trunk;
                        for (float part = .25f; part <= 1 && k != i / 2; part += .25f)
                        {
                            var at = People[i / 2].ForearmAt(i % 2, part);
                            float along = (at - low).Dot(high - low) / (high - low).LengthSquared();
                            through |= along is > 0 and < 1 && at.DistanceTo(low.Lerp(high, along)) < .1f;
                        }
                    }
                    if (through) inside[party ? 1 : 0]++;
                }
                if (party || m.State != Phase.Play) continue;
                seen++;
                if (Crossed()) crossed++;
            }
            Check(m.State == Phase.Goal, "a goal to celebrate");
            (play[seed - 1], after[seed - 1], both[seed - 1]) = (inside[0] * 4000.0 / (22 * ticks), inside[1] * 4000.0 / (22 * Match.Celebration), 100.0 * crossed / seen);
        }
        Below("an arm inside somebody in play, of 1000 pictures of a player", play, 2, "arms hardly ever go through other people");
        Below("the same after a goal", after, 1.5, "nor when they celebrate");
        // 0.4.4 had 5.1 %, before anything kept trunks apart.
        Below("two upright men in the same place, % of the pictures of open play", both, 2.5, "nobody stands inside somebody else");
    }

    // Whether the middles of two upright trunks are less than 15 cm apart, which is well inside a chest of 24.
    private bool Crossed()
    {
        for (int i = 0; i < 21; i++)
            for (int k = i + 1; k < 22; k++)
            {
                if (People[i].Position.DistanceTo(People[k].Position) > 1.2f) continue;
                var ((a, b), (c, d)) = (People[i].Trunk, People[k].Trunk);
                if ((b - a).Normalized().Y < .8f || (d - c).Normalized().Y < .8f) continue;
                var near = Geometry3D.GetClosestPointsBetweenSegments(a, b, c, d);
                if (near[0].DistanceTo(near[1]) < .15f) return true;
            }
        return false;
    }

    // The mean of what was counted in each of some matches, and what luck leaves possible above it, have to stay under a limit.
    private void Below(string what, double[] counted, double limit, string says)
    {
        double mean = counted.Average(), error = 2.58 * Math.Sqrt(counted.Sum(c => (c - mean) * (c - mean)) / (counted.Length - 1) / counted.Length);
        GD.Print($"  {what}: {mean:F2} +- {error:F2}");
        Check(mean + error < limit, says, $"{mean:F1} +- {error:F1}, limit {limit}");
    }

    // One match says anything from 5 to 20 snaps, so two dozen are watched, and what luck leaves possible above their mean has to stay under the limit as well.
    private void Everyone()
    {
        GD.Print("All players in five dozen matches");
        // --matches=N: fewer, for a first look.
        int matches = int.TryParse(Game.Option("--matches"), out int few) ? few : 60;
        var all = Enumerable.Range(1, matches).Select(seed => Watch((uint)seed * 7919, 1800)).ToArray();
        double[] Of(Func<(double Slip, double Slides, double Jumps, double Snaps), double> what) => [.. all.Select(what)];
        // Which joints, and what he was doing: without that nobody knows where to look.
        GD.Print("  snaps by joint: " + string.Join(", ", snapped.Where(s => s.Key.StartsWith("joint ")).OrderByDescending(s => s.Value).Take(8).Select(s => $"{s.Key[6..]} {s.Value}")));
        GD.Print("  and by what he did: " + string.Join(", ", snapped.Where(s => !s.Key.StartsWith("joint ")).OrderByDescending(s => s.Value).Take(10).Select(s => $"{s.Key} {s.Value}")));
        // Whoever walks always has a foot on the grass.
        GD.Print("  walkers with both feet in the air: " + string.Join(", ", afloat.OrderBy(a => a.Key).Select(a => $"{a.Key} {100.0 * a.Value.High / a.Value.All:F1}% of {a.Value.All / 120} s, at most {a.Value.Most * 100:F0} cm")));
        Check(afloat.Values.Sum(a => a.High) < .02 * afloat.Values.Sum(a => a.All), "whoever walks keeps a foot on the grass", $"{100.0 * afloat.Values.Sum(a => a.High) / afloat.Values.Sum(a => a.All):F1} % in the air, limit 2");
        // Nothing of an arm goes through his own body.
        GD.Print($"  arms more than 3 cm inside his own trunk or thighs: {100.0 * buried.Deep / buried.All:F2} % of the time, at most {buried.Most * 100:F0} cm");
        Check(buried.Deep < .01 * buried.All, "no arm goes through his own body", $"{100.0 * buried.Deep / buried.All:F2} % of the time");
        GD.Print($"  men who tip over by more than 28 degrees: {100.0 * tipped.Deep / tipped.All:F2} % of the time, at most {tipped.Most:F0}");
        GD.Print($"  one leg more than 2 cm inside the other: {100.0 * crossed.Deep / crossed.All:F2} % of the time, at most {crossed.Most * 100:F0} cm");
        Check(crossed.Deep < .008 * crossed.All, "no leg goes through the other", $"{100.0 * crossed.Deep / crossed.All:F2} % of the time");
        GD.Print($"  hips, shoulders, neck or head aslant by more than 12 degrees: {100.0 * aslant.Deep / aslant.All:F2} % of the time, at most {aslant.Most:F0}");
        Check(aslant.Deep < .02 * aslant.All, "hips, shoulders, neck and head are level", $"{100.0 * aslant.Deep / aslant.All:F2} % of the time");
        GD.Print($"  men who hang over to one side by more than 14 degrees: {100.0 * hangs.Deep / hangs.All:F2} % of the time, at most {hangs.Most:F0}");
        Check(hangs.Deep < .015 * hangs.All, "nobody hangs over to one side", $"{100.0 * hangs.Deep / hangs.All:F2} % of the time");
        Check(tipped.Deep < .01 * tipped.All, "nobody tips over", $"{100.0 * tipped.Deep / tipped.All:F2} % of the time");
        // Ankles bend no further than those of a man, see Rig.Relax. A foot in the air may swing past that for a moment, when he is pushed or changes his mind.
        foreach (var (kind, a) in ankles) GD.Print($"  ankles of feet that {kind}: {a.Up.X:F0} to {a.Up.Y:F0} degrees up, {a.Out.X:F0} to {a.Out.Y:F0} out, {a.Rolled.X:F0} to {a.Rolled.Y:F0} with the sole in, {100.0 * a.Over / a.All:F2} % further than a man's");
        Check(ankles["stand"].Over < .0005 * ankles["stand"].All && ankles["swing"].Over < .005 * ankles["swing"].All, "no ankle bends further than a man's");
        // One leg is always under him or on its way there, so its knee is all but straight. Both deeply bent is a squat, which nobody does who only goes somewhere.
        GD.Print("  the straighter knee: " + string.Join(", ", crouched.OrderByDescending(c => c.Value.Low).Select(c => $"{c.Key} {c.Value.Sum / c.Value.All:F0} degrees, over 50 in {100.0 * c.Value.Low / c.Value.All:F1}% of {c.Value.All / 120} s, at most {c.Value.Most:F0}")));
        Below("slip under a running player in m/s", Of(a => a.Slip), .2, "running feet hold the ground");
        Below("slides of a boot over 8 cm, a player and minute", Of(a => a.Slides), 2, "no boot slides over the grass where it should stand");
        Below("jumps, a player and minute", Of(a => a.Jumps), 4, "bodies move without jumps");
        Below("snaps of a joint, a player and minute", Of(a => a.Snaps), 10, "joints turn no harder than a human's");
    }

    private readonly System.Collections.Generic.SortedDictionary<string, (int Over, int All, Vector2 Up, Vector2 Out, Vector2 Rolled)> ankles = [];
    private (int Deep, int All, float Most) buried, crossed, tipped, hangs, aslant;
    private readonly System.Collections.Generic.Dictionary<string, int> snapped = [];

    private readonly System.Collections.Generic.Dictionary<string, (int Low, int All, double Sum, float Most)> crouched = [];
    private readonly System.Collections.Generic.SortedDictionary<string, (int High, int All, float Most)> afloat = [];

    private (double Slip, double Slides, double Jumps, double Snaps) Watch(uint seed, int most)
    {
        m = new Match(seed);
        tape = new Tape();
        Game.cast.Dress(Game.fixture);
        tape.Load(m, People);
        var (sole, chest, pace) = (new Vector3[22, 2], new Vector3[22], new Vector3[22]);
        var (joint, turning) = (new Quaternion[22, Bone.Count], new Vector3[22, Bone.Count]);
        // How far each sole has slid since it touched the grass, and how often that was far enough to see.
        var slid = new float[22, 2];
        int steps = 0, jumps = 0, snaps = 0, ticks = 0, live = 0, slides = 0;
        double slip = 0;
        while (ticks < most)
        {
            m.Step();
            Show();
            live = m.State == Phase.Play ? live + 1 : 0;
            if (live > 0) ticks++;
            for (int i = 0; i < 22; i++)
            {
                var (who, p) = (People[i], m.Players[i]);
                float least = 99;
                for (int f = 0; f < 2; f++)
                {
                    var at = who.SoleAt(f);
                    float way = new Vector2(at.X - sole[i, f].X, at.Z - sole[i, f].Z).Length();
                    if (who.SoleHeight(f) < .012f) least = Mathf.Min(least, way * 120);
                    // Faster than 5 m/s it is no longer a slide but the start of a step.
                    if (live <= 60 || p.Slide > 0 || p.Grounded(m.Tick) || p.Kicking(m.Tick)) slid[i, f] = 0;
                    else if (who.SoleHeight(f) < .012f && way * 120 < 5) slid[i, f] += way;
                    else
                    {
                        if (slid[i, f] > .08f) slides++;
                        slid[i, f] = 0;
                    }
                    sole[i, f] = at;
                }
                if (live > 60 && p.Slide <= 0 && !p.Grounded(m.Tick))
                {
                    float into = who.Crossed();
                    float tips = who.Tipped();
                    aslant = (aslant.Deep + (who.Aslant() > 12 ? 1 : 0), aslant.All + 1, Mathf.Max(aslant.Most, who.Aslant()));
                    hangs = (hangs.Deep + (who.Hanging() > 14 ? 1 : 0), hangs.All + 1, Mathf.Max(hangs.Most, who.Hanging()));
                    tipped = (tipped.Deep + (tips > 28 ? 1 : 0), tipped.All + 1, Mathf.Max(tipped.Most, tips));
                    crossed = (crossed.Deep + (into > .02f ? 1 : 0), crossed.All + 1, Mathf.Max(crossed.Most, into));
                }
                if (live > 60 && p.Slide <= 0 && !p.Grounded(m.Tick))
                    for (int f = 0; f < 2; f++)
                    {
                        float deep = who.Buried(f);
                        buried = (buried.Deep + (deep > .03f ? 1 : 0), buried.All + 1, Mathf.Max(buried.Most, deep));
                        var (up, turned, rolled) = who.Ankle(f);
                        string kind = who.Planted(f) ? "stand" : "swing";
                        bool over = up is < -55 or > 44 || turned is < -35 or > 40 || rolled is < -30 or > 38;
                        var widest = ankles.GetValueOrDefault(kind, (0, 0, new(up, up), new(turned, turned), new(rolled, rolled)));
                        ankles[kind] = (widest.Over + (over ? 1 : 0), widest.All + 1, Wider(widest.Up, up), Wider(widest.Out, turned), Wider(widest.Rolled, rolled));
                        static Vector2 Wider(Vector2 span, float to) => new(Mathf.Min(span.X, to), Mathf.Max(span.Y, to));
                    }
                float walks = p.Velocity.Length(), high = Mathf.Min(who.SoleHeight(0), who.SoleHeight(1));
                if (live > 60 && walks < 1.9f && !p.Kicking(m.Tick) && m.Tick - p.LastAction > 90 && m.Tick - p.TouchTick > 60 && p.Slide <= 0 && !p.Grounded(m.Tick))
                {
                    float ahead = System.Numerics.Vector2.Dot(p.Velocity, p.Face) / Mathf.Max(walks, .01f);
                    string way = walks < .25f ? "standing" : (p.Keeper ? "keeper " : "") + (ahead > .7f ? "forward" : ahead < -.7f ? "backward" : "sideways");
                    var a = afloat.GetValueOrDefault(way);
                    afloat[way] = (a.High + (high > .025f ? 1 : 0), a.All + 1, Mathf.Max(a.Most, high));
                }
                if (live > 60 && !p.Keeper && !p.Kicking(m.Tick) && (m.Tick - p.LastAction > 90 || who.Doing == "runs with the ball") && p.Slide <= 0 && !p.Grounded(m.Tick) && m.Tick - p.StumbleTick > 90)
                {
                    var c = crouched.GetValueOrDefault(who.Doing);
                    crouched[who.Doing] = (c.Low + (who.Squat > 50 ? 1 : 0), c.All + 1, c.Sum + who.Squat, Mathf.Max(c.Most, who.Squat));
                }
                var now = (who.ChestAt - chest[i]) * 120;
                if (live > 60)
                {
                    if (now.DistanceTo(pace[i]) > 5) jumps++;
                    if (least < 99 && System.Numerics.Vector2.Dot(p.Velocity, p.Face) > 2 && !p.Kicking(m.Tick) && m.Tick - p.LastAction > 50 && p.Slide <= 0 && !p.Grounded(m.Tick))
                    {
                        steps++;
                        slip += least;
                    }
                }
                (chest[i], pace[i]) = (who.ChestAt, now);
                for (int b = 0; b < Bone.Count; b++)
                {
                    var q = who.Joint(b);
                    var by = ticks == 0 ? Quaternion.Identity : (q * joint[i, b].Inverse()).Normalized();
                    var turn = new Vector3(by.X, by.Y, by.Z) * (by.W < 0 ? -240 : 240);
                    if (live > 60 && turn.DistanceTo(turning[i, b]) > 17)
                    {
                        snaps++;
                        void Note(string what) => snapped[what] = snapped.GetValueOrDefault(what) + 1;
                        Note($"joint {b}");
                        Note(p.Slide > 0 || p.Grounded(m.Tick) ? "down" : p.Kicking(m.Tick) || m.Tick - p.LastAction < 30 ? "kicking" : m.Tick - p.TouchTick < 30 ? "touching the ball" : m.Tick - p.LungeTick < 40 ? "tackling"
                            : p.Cut > 0 ? "planting a foot" : p.Velocity.Length() < 1 ? "standing" : p.Force.Length() > 6 ? "pushing hard" : p.Velocity.Length() > 5.5f ? "running" : "jogging");
                    }
                    (joint[i, b], turning[i, b]) = (q, turn);
                }
            }
        }
        double minutes = 22 * ticks / 7200.0;
        return (slip / steps, slides / minutes, jumps / minutes, snaps / minutes);
    }

    private static V Park(int id) => new(id * 2 - 22, id < 11 ? 31 : -31);

    // A match in open play with player 9 on the ball facing the away goal.
    private void Arena(uint seed = 7)
    {
        m = new Match(seed);
        tape = new Tape();
        Game.cast.Dress(Game.fixture);
        while (m.State != Phase.Play) m.Step(default(Command));
        tape.Load(m, People);
        m.GiveBall(9);
    }

    // One tick in which only the active players are free to move. Returns what the picture shows of one player.
    private BodyFrame Tick(int[] active, Command home = default, Command? away = null, int watch = 9)
    {
        foreach (var p in m.Players)
            if (!active.Contains(p.Id)) (p.P, p.Velocity) = (Park(p.Id), default);
        m.Step(home, away);
        var picture = Show(home, away);
        if (!m.Players.All(p => float.IsFinite(p.P.X + p.P.Y) && p.Stamina is >= 0 and <= 1) || !float.IsFinite(m.Ball.P.X + m.Ball.P.Y + m.Ball.H))
            throw new InvalidOperationException($"The match broke at tick {m.Tick}");
        return picture.Bodies[watch];
    }

    private Picture Show(Command? home = null, Command? away = null)
    {
        tape.Record(home, away);
        var picture = tape.Read(tape.Now - Tape.Lag).A;
        for (int i = 0; i < 22; i++) People[i].Render(picture.Bodies[i], tape.Now / 120f, 0, People);
        return picture;
    }

    private bool Upright(int id) => Mathf.Abs(People[id].HipsPitch) < .45f && Mathf.Abs(People[id].HipsRoll) < .2f && People[id].HipsY > .72f;

    // Boots on the ground, steps that hold their place and a body that faces its way.
    private void Run(string name, int ticks, int from, Func<int, Command> drive, float pace, float facing, bool carries = false)
    {
        GD.Print(name);
        Arena();
        var runner = People[9];
        var last = new Vector3[2];
        float deepest = 9, highest = 0, slip = 0, turn = 0, off = 0, heading = 0;
        int planted = 0, samples = 0;
        bool carried = true;
        for (int t = 0; t < ticks; t++)
        {
            Tick([9], drive(t));
            carried &= m.Carrier == 9 || t < 3;
            float yaw = Mathf.Atan2(-runner.Forward.X, -runner.Forward.Z);
            for (int i = 0; i < 2 && t > from; i++)
            {
                deepest = Mathf.Min(deepest, runner.SoleHeight(i));
                highest = Mathf.Max(highest, runner.SoleHeight(i));
                if (!runner.Planted(i)) continue;
                planted++;
                slip += new Vector2(runner.SoleAt(i).X - last[i].X, runner.SoleAt(i).Z - last[i].Z).Length() * 120;
            }
            if (t > from)
            {
                samples++;
                turn = Mathf.Max(turn, Mathf.Abs(Mathf.AngleDifference(heading, yaw)));
                var v = m.Players[9].Velocity;
                if (v.Length() > 3) off = Mathf.Max(off, 1 - runner.Forward.Dot(new Vector3(v.X, 0, -v.Y).Normalized()));
            }
            for (int i = 0; i < 2; i++) last[i] = runner.SoleAt(i);
            heading = yaw;
        }
        float speed = m.Players[9].Velocity.Length();
        GD.Print($"  speed {speed:F2} m/s, soles {deepest:F3} to {highest:F3} m, a foot planted {planted * 100 / samples} % of the time sliding {slip / Math.Max(1, planted):F2} m/s, turn {turn:F3} rad per tick, facing error {off:F3}");
        Check(deepest > -.012f, $"{name}: boots do not cut into the pitch");
        Check(planted > samples * .15f && slip / Math.Max(1, planted) < .35f, $"{name}: standing feet hold their place");
        Check(turn < .12f && off < facing, $"{name}: turns smoothly and faces its way");
        Check(speed > pace && (!carries || carried), $"{name}: keeps its pace{(carries ? " and the ball" : "")}");
    }

    // Press a button until the simulation reports the touch.
    private Touch Strike(int[] active, Command press, int actor = 9)
    {
        for (int t = 0; t < 90; t++)
        {
            Tick(active, press);
            var p = m.Players[actor];
            if (p.LastAction == m.Tick && p.Contact != Touch.Control) return p.Contact;
        }
        return Touch.None;
    }

    private void Strikes()
    {
        GD.Print("Kicks");
        foreach (var (name, order, touch, speed, swing) in new[]
        {
            ("pass", new Command { Action = Act.Pass, Move = V.UnitY }, Touch.Instep, 6f, .5f),
            ("lob", new Command { Action = Act.Loft, Move = V.UnitX, Power = .6f }, Touch.Instep, 8f, .5f),
            ("shot", new Command { Action = Act.Shoot, Power = .9f }, Touch.Laces, 20f, .9f),
            ("finesse shot", new Command { Action = Act.Shoot, Power = .7f, Style = Style.Finesse }, Touch.Laces, 16f, .7f),
            ("low shot", new Command { Action = Act.Shoot, Power = .6f, Style = Style.Low }, Touch.Laces, 18f, .7f),
            ("chip", new Command { Action = Act.Shoot, Power = .6f, Style = Style.Chip }, Touch.Laces, 6f, .5f)
        })
        {
            Arena();
            var p = m.Players[9];
            (p.P, p.Face) = (new V(36, 2), V.UnitX);
            m.Ball = new Ball { P = new V(36.5f, 2), H = MathGame.R };
            for (int t = 0; t < 40; t++) Tick([9, 8]);
            m.Players[8].P = p.P + new V(-.3f, 7);
            var got = Strike([9, 8], order);
            float left = m.Ball.Velocity.Length(), gap = 9, leg = 0;
            bool up = false;
            for (int t = 0; t < 200; t++)
            {
                var seen = Tick([9, 8]);
                if (Mathf.Abs(seen.Age) < .001f) gap = People[9].ToeAt(seen.Foot).DistanceTo(seen.Target) - MathGame.R;
                if (t < 50) leg = Mathf.Max(leg, People[9].ThighAngle(p.KickFoot));
                up |= t > 80 && Upright(9);
            }
            GD.Print($"  {name}: {left:F1} m/s, boot to ball {gap * 100:F1} cm, thigh {leg:F2} rad");
            Check(got == touch && left > speed, $"{name}: struck with the {touch.ToString().ToLowerInvariant()}");
            Check(Mathf.Abs(gap) < .05f, $"{name}: the boot meets the ball");
            Check(leg > swing, $"{name}: the leg follows through");
            Check(up, $"{name}: recovers its balance (pitch {People[9].HipsPitch:F2}, roll {People[9].HipsRoll:F2}, hips {People[9].HipsY:F2} m)");
        }
    }

    private void Skills()
    {
        GD.Print("Skill moves");
        foreach (var trick in new[] { Trick.Feint, Trick.Stepover, Trick.Drag, Trick.Spin, Trick.FakeShot })
        {
            Arena();
            for (int t = 0; t < 60; t++) Tick([9], new Command { Move = V.UnitX });
            Tick([9], new Command { Move = V.UnitX, Trick = trick, Look = V.UnitY });
            bool began = m.Players[9].Trick == trick, kept = true;
            float jump = 0;
            Vector3 hips = People[9].Position;
            for (int t = 0; t < 150; t++)
            {
                Tick([9], new Command { Move = V.UnitX });
                kept &= m.Carrier == 9;
                jump = Mathf.Max(jump, People[9].Position.DistanceTo(hips));
                hips = People[9].Position;
            }
            Check(began && kept && jump < .09f && Upright(9), $"{trick}: starts, keeps the ball and flows (largest step {jump * 100:F1} cm per tick)");
        }
    }

    // A free kick over a jumping wall, a corner to a marked place and a penalty, taken with the sticks and buttons.
    private void DeadBalls()
    {
        GD.Print("Set pieces");
        float leap = 0, sole = 9, slowest = 99, furthest = 0;
        var gaps = new List<float>();
        foreach (var spot in new V[] { new(30, 5), new(28, -9), new(32, 0), new(27, 11), new(33, -5), new(29, 2) })
        {
            Set(Phase.FreeKick, spot);
            while (!m.Placed) Pass(new Command { Look = V.UnitY });
            var taker = m.Players[m.Last];
            int run = m.Tick;
            bool struck = false;
            for (int t = 0; t < 420 && m.State == Phase.Play; t++)
            {
                var seen = Pass(new Command { Action = t == 0 ? Act.Shoot : Act.None, Power = .7f, Move = V.UnitY }, new Command { Rush = m.Tick > run + 40 });
                if (!struck && taker.LastAction == m.Tick) (struck, slowest) = (true, Mathf.Min(slowest, m.Ball.Velocity.Length()));
                var a = seen.Bodies[taker.Id];
                if (struck && Mathf.Abs(a.Age) < .001f) gaps.Add(People[taker.Id].ToeAt(a.Foot).DistanceTo(a.Target) - MathGame.R);
                for (int i = 12; i < 22; i++)
                {
                    leap = Mathf.Max(leap, seen.Bodies[i].Position.Y);
                    if (seen.Bodies[i].Position.Y > .3f) sole = Mathf.Min(sole, People[i].Position.Y + Mathf.Min(People[i].SoleHeight(0), People[i].SoleHeight(1)));
                }
            }
        }
        if (gaps.Count > 0) furthest = gaps.Max(Mathf.Abs);
        GD.Print($"  {gaps.Count} free kicks, the slowest {slowest:F1} m/s, boot to ball {string.Join(", ", gaps.Select(g => $"{g * 100:F1}"))} cm, wall {leap:F2} m up, soles {sole:F2} m");
        Check(gaps.Count == 6 && slowest > 17 && furthest < .05f, "every free kick is struck after a run-up, boot on ball");
        Check(leap > .35f && sole > .2f, "the wall jumps, feet and all");

        Set(Phase.Corner, new(MathGame.End - .45f, 33.55f));
        while (!m.Placed) Pass(default);
        var before = m.Routine.Mark;
        for (int t = 0; t < 40; t++) Pass(new Command { Move = -V.UnitY });
        var mark = m.Routine.Mark;
        Check(before.Y - mark.Y > 2, "the stick moves the mark of a corner");
        var down = new V(99, 99);
        bool flew = false;
        for (int t = 0; t < 500 && down.X > 90; t++)
        {
            Pass(new Command { Action = t == 0 ? Act.Cross : Act.None, Power = .5f });
            flew |= m.Ball.Lift > 1 && m.Ball.Velocity.Length() > 10;
            if (flew && m.Ball.Lift < 0 && m.Ball.H < 2.2f) down = m.Ball.P;
            else if (flew && m.Players.Any(p => p.LastAction == m.Tick)) break;
        }
        Check(flew && (down.X > 90 || V.Distance(down, mark) < 4.5f), $"the corner comes down near the mark ({(down.X > 90 ? "headed before" : $"{V.Distance(down, mark):F1} m off")})");

        Set(Phase.Penalty, default);
        for (int t = 0; t < 70; t++) Pass(default);
        Check(m.State == Phase.Penalty && m.Ball.Velocity == V.Zero, "a penalty waits for the taker");
        bool shot = false;
        float aim = 0;
        for (int t = 0; t < 420 && m.State == Phase.Penalty; t++)
        {
            Pass(new Command { Action = t == 10 ? Act.Shoot : Act.None, Power = .5f, Move = t < 5 ? V.UnitX : V.UnitY * .6f });
            if (!shot && m.Ball.Velocity.X > 10) (shot, aim) = (true, m.Ball.P.Y + m.Ball.Velocity.Y * (MathGame.End - m.Ball.P.X) / m.Ball.Velocity.X);
        }
        Check(shot && aim is > .8f and < 4.5f, $"the penalty goes to the side the stick points to ({aim:F1} m)");

        void Set(Phase kind, V spot)
        {
            Arena();
            m.Stage(kind, 0, spot);
        }
        Picture Pass(Command home, Command? away = null)
        {
            m.Step(home, away);
            return Show(home, away);
        }
    }

    // The marker of a shot, and the jolt and the thump of a power shot, with the whole game running and real keys.
    private void Markers()
    {
        GD.Print("Markers and power shots");
        var (match, sight) = (Game.match, Game.cast.Sight);
        Check(!Game.settings.Guide.On, "nobody gets help with aiming who has not asked for it");
        void Begin(bool two, uint seed = 7)
        {
            Game.fixture.TwoPlayers = two;
            Game.Prepare(seed);
            Game.Enter(Game.Stage.Live);
            match = Game.match;
            while (match.State != Phase.Play) match.Step(default(Command), two ? default(Command) : null);
        }
        void Go(int ticks, params Button[] held)
        {
            Hold(Game.home, held);
            for (int i = 0; i < ticks; i++)
            {
                Game.Step(Game.home.Read(Game.fixture.TwoPlayers, match, Game.director.Steer), Game.fixture.TwoPlayers ? default(Command) : null);
                Game.Picture(1 / 120f, 0);
            }
        }

        Begin(false);
        Go(1);
        // Freeze the camera and put one player, then the ball, under the centre of the radar.
        var centre = Game.GetViewport().GetVisibleRect().Size * .5f + new Vector2(0, 324);
        var origin = Game.camera.ProjectRayOrigin(centre);
        var ray = Game.camera.ProjectRayNormal(centre);
        var under = origin + ray * ((1 - origin.Y) / ray.Y);
        var snapshot = match.Snapshot();
        foreach (var p in match.Players) p.P = match.Ball.P;
        Check(!Game.hud.RadarObscuresPlay(), "radar clear at kick-off");
        match.Players[4].P = new V(under.X, -under.Z);
        Check(Game.hud.RadarObscuresPlay(), "radar clears a player away from the ball");
        match.Players[4].P = match.Ball.P;
        match.Ball.P = new V(under.X, -under.Z);
        match.Ball.H = 1;
        Check(Game.hud.RadarObscuresPlay(), "radar clears the ball");
        match.Restore(snapshot);
        Begin(false);
        match.Stage(Phase.FreeKick, 0, new V(30, 5));
        for (int i = 0; i < 1500 && !match.Placed; i++) Go(1);
        Go(60);
        Go(30, Button.Shoot);
        Check(!sight.Shown, "and none is there while a free kick is held");
        Game.settings.Guide.On = true;
        foreach (bool two in new[] { false, true })
        {
            Begin(two);
            match.Stage(Phase.FreeKick, 0, new V(30, 5));
            for (int i = 0; i < 1500 && !match.Placed; i++) Go(1);
            Go(60);
            // Before he puts anything into it the marker stands for a kick of ordinary strength.
            float quiet = sight.Wide;
            bool shown = sight.Shown;
            // Along the goal and past both posts.
            float jump = 0;
            foreach (var way in new[] { Button.Right, Button.Left })
                for (int i = 0; i < 260; i++)
                {
                    var last = sight.Spot;
                    Go(1, way);
                    jump = Mathf.Max(jump, last.DistanceTo(sight.Spot));
                }
            Check(jump < .1f, $"free kick: the marker glides, {jump * 100:F0} cm at most from one tick to the next");
            Go(Controls.FullCharge - 4, Button.Shoot);
            Check(shown && sight.Shown && sight.Wide > 1.3f * quiet, $"free kick, {(two ? "two players" : "one player")}: the marker grows from {quiet:F2} to {sight.Wide:F2} m");
            for (int i = 0; i < 300 && match.Placed; i++) Go(1);
            Go(2);
            Check(!sight.Shown, "and is gone once the ball is away");
        }

        Begin(false);
        match.Stage(Phase.Penalty, 0, default);
        Go(70);
        float small = sight.Wide;
        bool seen = sight.Shown;
        Go(Controls.FullCharge, Button.Shoot);
        Check(seen && sight.Shown && sight.Wide > 1.3f * small, $"penalty: the marker grows from {small:F2} to {sight.Wide:F2} m with power");
        Go(1);

        bool any = false;
        foreach (bool two in new[] { false, true })
            for (int team = two ? 0 : 1; team < 2; team++)
            {
                Begin(two);
                match.Stage(Phase.Penalty, team, default);
                for (int i = 0; i < 200; i++) { Go(1); any |= sight.Shown; }
            }
        Check(!any, "nobody sees a marker at the other side's penalty or with two players at one screen");

        // Sample both lengths independently. Possession in one CPU match can
        // leave too few human kicks, so use fixed fixtures until there are 300
        // eligible ticks. Every eligible tick contributes, including a miss.
        int usual = Game.fixture.Half;
        const int samples = 300;
        foreach (int half in new[] { 0, Fixture.HalfMinutes.Length - 1 })
        {
            Game.fixture.Half = half;
            int late = half == 0 ? 0 : (Fixture.HalfMinutes[0] + 1) * 60 * 120;
            int held = 0, told = 0;
            for (uint seed = 7; seed <= 10 && held < samples; seed++)
            {
                Begin(false, seed);
                while (match.Clock < late) match.Step();
                for (int i = 0; i < 14400 && held < samples; i++)
                {
                    bool ours = match.State == Phase.Play && match.Carrier > 0 && match.Carrier == match.Selected[0];
                    Go(1, ours ? [Button.Right, Button.Pass] : []);
                    // A CPU kick started before the handover is not a held input.
                    var player = match.Players[match.Selected[0]];
                    if (match.State != Phase.Play || !player.Kicking(match.Tick) || !player.KickHuman) continue;
                    held++;
                    if (sight.Held != null) told++;
                }
            }
            Check(held >= samples && told > held * .8f, $"preview on {told} of {held} held ticks with {Fixture.HalfMinutes[half]}-minute halves");
        }
        Game.fixture.Half = usual;
        Game.settings.Guide.On = false;

        // The same power shot with and without the shake.
        var looks = new System.Collections.Generic.List<Vector3>[2];
        int struck = 0;
        bool thump = false;
        for (int k = 0; k < 2; k++)
        {
            Begin(false);
            Game.director.Shakes = k == 1;
            foreach (var p in match.Players.Where(p => p.Id != 9 && !p.Keeper)) (p.P, p.Velocity) = (Park(p.Id), default);
            match.Players[9].P = new V(28, 0);
            match.Ball = new Ball { P = new V(28.5f, 0), H = MathGame.R };
            match.GiveBall(9);
            looks[k] = [];
            Go(1);
            Go(20, Button.Switch, Button.Press, Button.Shoot);
            for (int i = 0; i < 200; i++)
            {
                Go(1);
                if (match.Players[9].LastAction == match.Tick) (struck, thump) = (i, Game.audio.Thumps);
                looks[k].Add(Game.camera.GlobalTransform.Basis.Z);
            }
        }
        float Apart(int from, int to) => Enumerable.Range(from, to - from).Max(i => looks[0][i].DistanceTo(looks[1][i]));
        Check(struck > 0 && thump, "a power shot has a sound of its own");
        Check(Apart(0, struck) < 1e-6f && Apart(struck, struck + 40) > .0015f && Apart(struck + 70, 200) < 1e-6f,
            $"the camera jolts by {Mathf.RadToDeg(Apart(struck, struck + 40)):F2} degrees and is still again within half a second");
        Game.director.Shakes = true;
        Game.fixture.TwoPlayers = false;
    }

    // Away player 12 stands on the ball and home player 9 meets him from the front, from close by or at pace.
    private void Tackles()
    {
        foreach (bool slide in new[] { false, true })
        {
            string name = slide ? "sliding tackle" : "standing tackle";
            GD.Print(name);
            Arena();
            Player a = m.Players[9], o = m.Players[12];
            (o.P, o.Face, o.Velocity) = (default, V.UnitX, default);
            (a.P, a.Face, a.Velocity) = (new V(slide ? 8 : 1.35f, 0), -V.UnitX, new V(slide ? -7 : 0, 0));
            m.GiveBall(12);
            m.Ball = new Ball { P = new V(.45f, 0), H = MathGame.R };
            for (int t = 0; t < (slide ? 0 : 20); t++) Tick([9, 12], new Command(), new Command());
            float lowest = 9, thigh = 0;
            bool touched = false, lost = false, slid = false;
            for (int t = 0; t < 300; t++)
            {
                bool go = !touched && t < 90 && (!slide || V.Distance(a.P, m.Ball.P) < 3.1f);
                var seen = Tick([9, 12], new Command { Move = slide ? -V.UnitX : default, Sprint = slide, Action = go ? slide ? Act.Slide : Act.Tackle : Act.None }, new Command { Move = V.UnitX * .001f });
                slid |= seen.Slide;
                lowest = Mathf.Min(lowest, People[9].HipsY);
                thigh = Mathf.Max(thigh, Mathf.Max(People[9].ThighAngle(0), People[9].ThighAngle(1)));
                if (a.LastAction == m.Tick && a.Contact == Touch.Tackle && !touched) (touched, lost) = (true, m.Carrier != 12);
            }
            GD.Print($"  hips down to {lowest:F2} m, thigh {thigh:F2} rad");
            Check(touched && lost, $"{name}: wins the ball");
            Check(slid == slide && (slide ? lowest < .5f : lowest > .6f && thigh > .5f), $"{name}: {(slide ? "goes to ground" : "lunges on its feet")}");
            Check(Upright(9), $"{name}: gets up again");
        }
    }

    private void Header()
    {
        GD.Print("Header");
        Arena();
        var p = m.Players[9];
        (p.P, p.Face, p.Velocity, p.Cooldown) = (new V(10, 0), V.UnitX, default, 0);
        m.Last = 8;
        m.Release(new Ball { P = new V(17, 0), H = 1.6f, Lift = 5.4f, Velocity = new V(-8, 0) });
        float rest = 0, peak = 0;
        var touch = Touch.None;
        for (int t = 0; t < 260; t++)
        {
            Tick([9], new Command { Action = t == 60 ? Act.Shoot : Act.None });
            if (t == 5) rest = People[9].HipsY;
            if (p.LastAction == m.Tick && p.Contact == Touch.Header) touch = Touch.Header;
            peak = Mathf.Max(peak, People[9].HipsY);
        }
        GD.Print($"  hips from {rest:F2} to {peak:F2} m");
        Check(touch == Touch.Header, "a high ball is headed");
        Check(peak > rest + .12f && Upright(9), "the player jumps for it and lands on his feet");
    }

    // Shots at the away keeper from many places, played by the real simulation.
    private void Saves()
    {
        GD.Print("Saves");
        int saves = 0, right = 0, left = 0, wrong = 0, down = 0;
        // A match of its own for every shot: from one seed all of them would share a single draw of how well he reads them.
        uint shot = 11;
        float worst = 0, low = 9, high = 0;
        foreach (float y in new[] { -9f, -3f, 3f, 9f })
            foreach (float at in new[] { -2.4f, -1.2f, 1.2f, 2.4f })
                foreach (float height in new[] { .2f, 1.7f })
                {
                    Arena(shot++);
                    var k = m.Players[11];
                    for (int t = 0; t < 40; t++) Tick([11], watch: 11);
                    m.Last = 9;
                    var ball = new Ball { P = new V(32, y), H = MathGame.R };
                    ball.Launch(new V(MathGame.End, at), height, 21);
                    m.Release(ball, true);
                    float roll = 0, reach = 0, side = 0;
                    int saved = -1;
                    bool up = false;
                    for (int t = 0; t < 420 && (saved < 0 || t < saved + 230); t++)
                    {
                        var seen = Tick([11], watch: 11);
                        if (saved < 0 && k.SaveTick == m.Tick) (saved, side) = (t, (k.SaveX - k.P.X) * k.Face.Y - (k.SaveY - k.P.Y) * k.Face.X);
                        if (m.Tick == k.SaveTick + Tape.Lag) worst = Mathf.Max(worst, People[11].GloveGap(seen.Target));
                        if (saved < 0) continue;
                        up |= t > saved + 60 && Upright(11);
                        reach = Mathf.Max(reach, People[11].HandHeight());
                        if (Mathf.Abs(People[11].HipsRoll) > Mathf.Abs(roll)) roll = People[11].HipsRoll;
                    }
                    if (saved < 0) continue;
                    saves++;
                    if (roll < -.3f) right++; else if (roll > .3f) left++;
                    if (height > 1) high = Mathf.Max(high, reach); else low = Mathf.Min(low, reach);
                    if (Mathf.Abs(side) > .6f && Mathf.Abs(roll) > .3f && Mathf.Sign(roll) == Mathf.Sign(side)) wrong++;
                    if (!up) down++;
                }
        GD.Print($"  {saves} of 32 saved, dives {right} right and {left} left, {wrong} the wrong way, {down} not back on their feet, palm to ball centre at worst {worst:F2} m, hands {low:F2} to {high:F2} m");
        Check(saves is >= 12 and <= 28, "the keeper stops many of these shots, not all", $"{saves} of 32, limits 12 and 28");
        Check(right > 2 && left > 2 && wrong == 0, "he dives to both sides, always towards the ball");
        Check(worst < .24f, "his gloves meet the ball");
        Check(high > low + .3f, "high shots are reached higher than low ones");
        Check(down == 0, "he gets up after every save");
    }
}
