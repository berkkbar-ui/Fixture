using Godot;
using FootballSim;
using System;
using System.Collections.Generic;
using System.Linq;
using V = System.Numerics.Vector2;

// What surrounds the match: the crowd, the cameras, and the pictures at the breaks.
internal sealed partial class Scenarios
{
    // Whole matches without pictures: the crowd answers every event, and sings.
    private void Crowd()
    {
        GD.Print("Crowd");
        ulong start = Time.GetTicksMsec();
        const int matches = 6;
        var crowd = new Crowd(Game) { Level = .01f };
        var calls = new List<(int Tick, string Name)>();
        Match match = null!;
        crowd.Called += name => calls.Add((match.Tick, name));
        int events = 0, unanswered = 0, chants = 0;
        for (uint seed = 1; seed <= matches; seed++)
        {
            var fixture = new Fixture();
            (fixture.Teams[0], fixture.Teams[1]) = (Lineup.Of((int)seed % 4), Lineup.Of((int)seed / 4 % 4));
            match = fixture.Kickoff(seed);
            calls.Clear();
            crowd.Load(match, fixture);
            var heard = new List<Incident>();
            match.Happened += heard.Add;
            for (int rest = 1200; rest > 0;)
            {
                if (match.State == Phase.Finished) rest--;
                match.Step();
                if (match.Tick % 4 == 0) crowd.Update(4 / 120f, 0, match.State == Phase.Play);
            }
            foreach (var e in heard)
            {
                if (e.Kind is not (Moment.Goal or Moment.Yellow or Moment.Red or Moment.Save or Moment.Miss or Moment.HalfTime or Moment.FullTime)) continue;
                events++;
                if (!calls.Any(c => Math.Abs(c.Tick - e.Tick) < 3)) unanswered++;
            }
            chants += calls.Count(c => c.Name.StartsWith("Chant"));
        }
        GD.Print($"  {Time.GetTicksMsec() - start} ms, {events} events and {chants / matches} chants a match in {matches} matches");
        Check(unanswered == 0, $"the crowd answers every goal, card, save, miss and whistle for a break ({unanswered} missed)");
        Check(chants >= matches * 2, "the stands sing");
        crowd.Stop();
    }

    // What happens on the pitch is heard from there, and the gamepad shakes in the hands of whoever has a man in it.
    private void Sounds()
    {
        GD.Print("Sounds of the pitch and the gamepad");
        const int matches = 4;
        ulong start = Time.GetTicksMsec();
        var (audio, pads) = (Game.audio, Controls.Pretended);
        var (heard, shaken) = (new Dictionary<string, List<(int Tick, Vector3 At)>>(), new List<(int Tick, float Heavy)>());
        void Hear(string name, Vector3 at)
        {
            if (!heard.TryGetValue(name, out var all)) heard[name] = all = [];
            all.Add((m.Tick, at));
        }
        void Shake(int pad, float light, float heavy) => shaken.Add((m.Tick, heavy));
        audio.Heard += Hear;
        audio.Rumble.Shaken += Shake;
        bool on = audio.Rumble.On;
        audio.Rumble.On = true;
        Controls.Pretended = [0];
        int kicks = 0, mute = 0, away = 0, shots = 0, still = 0, stops = 0, whistles = 0, frames = 0;
        for (uint seed = 1; seed <= matches; seed++)
        {
            var fixture = new Fixture();
            m = fixture.Kickoff(seed);
            heard.Clear();
            shaken.Clear();
            audio.Load(m, m, fixture);
            Hold(side, Button.Sprint);
            side.Read(false, m);
            audio.Rumble.Load(m, side);
            m.Contacted += e =>
            {
                if (e.Kind == Kick.Throw) return;
                kicks++;
                var last = heard.Values.SelectMany(h => h).Where(h => m.Tick - h.Tick <= 8).ToList();
                if (last.Count == 0) mute++;
                else if (!last.Any(h => V.Distance(new(h.At.X, -h.At.Z), e.Point) < .5f)) away++;
                if (e.Kind != Kick.Shot || m.Selected[side.Team] != e.Player) return;
                shots++;
                if (!shaken.Any(s => m.Tick - s.Tick <= 8)) still++;
            };
            m.Happened += e =>
            {
                if (e.Kind is Moment.Foul or Moment.Offside or Moment.HalfTime or Moment.FullTime) stops += e.Kind == Moment.FullTime ? 3 : e.Kind == Moment.HalfTime ? 2 : 1;
            };
            for (int rest = 60; rest > 0;)
            {
                if (m.State == Phase.Finished) rest--;
                m.Step();
                audio.Tick();
                if (m.Tick % 12 == 0 || m.State == Phase.Finished) audio.Update(.1, m.State == Phase.Play);
            }
            whistles += heard.GetValueOrDefault("whistle")?.Count ?? 0;
            frames += heard.GetValueOrDefault("metal")?.Count ?? 0;
        }
        Hold(side);
        audio.Heard -= Hear;
        audio.Rumble.Shaken -= Shake;
        (audio.Rumble.On, Controls.Pretended) = (on, pads);
        GD.Print($"  {kicks} kicks, {shots} shots of the steered man, {whistles} whistles for {stops} blows, the frame of the goal {frames} times in {matches} matches");
        Check(kicks > 0 && mute == 0, $"every kick is heard ({mute} missed)");
        Check(away == 0, $"from where the ball was played ({away} elsewhere)");
        Check(shots > 0 && still == 0, $"the gamepad shakes at each shot of the man its player steers ({still} missed)");
        Check(whistles >= stops, "the referee blows once for a stop, twice for the break and three times for the end");
        GD.Print($"  {Time.GetTicksMsec() - start} ms");
        audio.Stop();

        // Another thread holds up the mixing, as a machine with too much to do would. The picture must not go on before it is done, see StadiumAudio.Wait.
        using var began = new System.Threading.ManualResetEventSlim();
        bool done = false;
        var busy = new System.Threading.Thread(() =>
        {
            AudioServer.Lock();
            began.Set();
            System.Threading.Thread.Sleep(150);
            System.Threading.Volatile.Write(ref done, true);
            AudioServer.Unlock();
        });
        busy.Start();
        began.Wait();
        StadiumAudio.Wait();
        bool waited = System.Threading.Volatile.Read(ref done);
        busy.Join();
        Check(waited, "a picture waits for the thread that mixes the sound");
    }

    // Each camera, height and zoom: the ball stays in the picture during a match, no stand or roof hides it, and the stick goes where the picture points.
    private void Cameras()
    {
        GD.Print("Cameras");
        var (settings, director, camera) = (Game.settings, Game.director, Game.GetViewport().GetCamera3D());
        var before = (settings.Camera.Value, settings.Height.Value, settings.Zoom.Value);
        var size = Game.GetViewport().GetVisibleRect().Size;
        for (int view = 0; view < BroadcastCamera.Names.Length; view++)
            foreach (var (height, zoom) in new[] { (0, 0), (5, 5), (10, 10) })
            {
                (settings.Camera.Value, settings.Height.Value, settings.Zoom.Value) = (view, height, zoom);
                Game.Apply();
                Game.Prepare(3);
                Game.Enter(Game.Stage.Live);
                m = Game.match;
                int lost = 0, hidden = 0, frames = 0, wrong = 0;
                float tall = 0;
                while (frames < 900)
                {
                    m.Step();
                    Game.tape.Record();
                    if (m.Tick % 2 != 0) continue;
                    Game.Picture(1 / 60f, 0);
                    if (m.State != Phase.Play || director.Now != Director.View.Play) continue;
                    frames++;
                    var ball = Game.cast.Ball;
                    var at = camera.UnprojectPosition(ball) / size;
                    if (camera.IsPositionBehind(ball) || at.X is < .02f or > .98f || at.Y is < .02f or > .98f) lost++;
                    if (frames % 10 == 0 && !Game.stadium.Clear(camera.Position, ball)) hidden++;
                    // Up on the stick is away from the camera, and right is right.
                    var (up, right) = (director.Steer(new(0, 1)), director.Steer(new(1, 0)));
                    Vector2 Seen(float x, float height, float y) => camera.UnprojectPosition(new(ball.X + x, height, ball.Z - y)) / size;
                    var foot = Seen(0, 0, 0);
                    if (Seen(right.X, 0, right.Y).X < foot.X + .005f || Seen(up.X, 0, up.Y).Y > foot.Y - .002f) wrong++;
                    tall += foot.Y - Seen(0, 1.8f, 0).Y;
                }
                GD.Print($"  {BroadcastCamera.Names[view]}, height {height}, zoom {zoom}: a man is {100 * tall / frames:F1} % of the picture, ball lost in {lost} of {frames} pictures and behind the stadium in {hidden} of {frames / 10}, stick wrong in {wrong}");
                Check(lost == 0 && hidden == 0 && wrong == 0, $"{BroadcastCamera.Names[view]}, height {height}, zoom {zoom}: sees the ball, and the stick matches the picture");
            }
        (settings.Camera.Value, settings.Height.Value, settings.Zoom.Value) = before;
        Game.Apply();
        Game.Enter(Game.Stage.Menu);
    }

    // A man is brought down within reach of the goal, and every picture is drawn until the free kick is taken: his face, then the view over the ball.
    private void Fouled()
    {
        GD.Print("A foul in front of goal");
        for (uint seed = 1; ; seed++)
        {
            Game.Prepare(seed);
            m = Game.match;
            while (m.State != Phase.Play) m.Step(default(Command));
            foreach (var p in m.Players) (p.P, p.Velocity) = (Park(p.Id), default);
            var (victim, tackler) = (m.Players[9], m.Players[12]);
            (victim.P, victim.Face) = (new(28, 5), V.UnitX);
            (tackler.P, tackler.Face, tackler.Velocity) = (new(27.2f, 5), V.UnitX, V.UnitX * 2.4f);
            m.Ball = new Ball { P = new(28.9f, 5), H = MathGame.R };
            m.GiveBall(9);
            (tackler.LungeTick, tackler.LungeAt) = (m.Tick + 1 - Match.Lunge, m.Ball.P);
            m.Step(default(Command));
            if (m.Teams[1].Fouls > 0) break;
        }
        Game.Enter(Game.Stage.Live);
        var views = new List<Director.View>();
        for (int tick = 0; tick < 3000 && !(m.State == Phase.Play && views.Contains(Director.View.Taker)); tick++)
        {
            Game.Step(null, null);
            Game.Picture(1 / 120f, 0);
            if (views.Count == 0 || views[^1] != Game.director.Now) views.Add(Game.director.Now);
        }
        Check(views.IndexOf(Director.View.Reaction) is >= 0 and var face && views.IndexOf(Director.View.Taker) > face, $"the man fouled, then the view over the ball: {string.Join(", ", views)}");
        Game.Enter(Game.Stage.Menu);
    }

    // Remembers what was live, and whether each replay of a goal shows just that, before and after the ball crosses the line.
    private sealed class Witness(Game game)
    {
        private readonly Dictionary<int, (Vector3 Ball, Vector3 Man)> live = [];
        private readonly Dictionary<Director.View, (bool Before, bool After)> seen = [];
        public int Goals, Wrong, Pictures;
        public string Missing = "";

        // Once a tick, after the director has chosen.
        public void Look()
        {
            // Online the last pictures may still change.
            int then = game.tape.Now - Tape.Lag - Netplay.Horizon;
            if (then > 0) live[then] = Of(game.tape.Read(then).A);
            var (view, moment) = (game.director.Now, (int)game.director.Moment);
            if (game.match.State == Phase.Goal && view is Director.View.HighReplay or Director.View.ShotReplay or Director.View.LowReplay)
            {
                Pictures++;
                var picture = Of(game.director.Read(moment).A);
                if (!live.TryGetValue(moment, out var was) || was != picture) Wrong++;
                bool over = Mathf.Abs(picture.Ball.X) > MathGame.End;
                var (before, after) = seen.GetValueOrDefault(view);
                seen[view] = (before | !over, after | over);
            }
            else if (seen.Count > 0)
            {
                Goals++;
                foreach (var angle in new[] { Director.View.HighReplay, Director.View.ShotReplay, Director.View.LowReplay })
                    if (seen.GetValueOrDefault(angle) != (true, true)) Missing += $" {angle} of goal {Goals}";
                seen.Clear();
            }
        }

        private static (Vector3 Ball, Vector3 Man) Of(Picture p) => (new(p.Ball.P.X, p.Ball.H, p.Ball.P.Y), p.Bodies[9].Position + p.Bodies[20].Position);
        public string Told => $"{Goals} goals, {Pictures} pictures of replays, {Wrong} of them not as they were live, without the goal:{(Missing == "" ? " none" : Missing)}";
    }

    // Goals from open play, a free kick and a penalty, each with its three replays.
    private void Replays()
    {
        GD.Print("Replays");
        foreach (var kind in new[] { Phase.Play, Phase.FreeKick, Phase.Penalty })
        {
            Witness witness;
            void Go()
            {
                Game.Step(null, null);
                Game.director.Cue(0);
                witness.Look();
            }
            for (uint seed = 1; ; seed++)
            {
                Game.Prepare(seed);
                m = Game.match;
                witness = new(Game);
                while (m.State != Phase.Play) Go();
                if (kind == Phase.Play)
                {
                    foreach (var p in m.Players) (p.P, p.Velocity) = (Park(p.Id), default);
                    (m.Players[9].P, m.Players[9].Face) = (new(40, 3), V.UnitX);
                    m.Ball = new Ball { P = new(40.6f, 3), H = MathGame.R };
                    m.GiveBall(9);
                }
                else m.Stage(kind, 0, new(33, 4));
                for (int i = 0; i < 1800 && m.State != Phase.Goal; i++)
                {
                    // Nobody in goal but at a penalty, so that it does not take a hundred free kicks.
                    if (kind == Phase.FreeKick) m.Players[11].P = new(MathGame.End - 1, 30);
                    Go();
                }
                if (m.State == Phase.Goal && m.ScoringTeam == 0) break;
            }
            for (int i = 0; i <= Match.GoalBreak && witness.Goals == 0; i++) Go();
            Check(witness is { Goals: 1, Wrong: 0, Missing: "" }, $"a goal from {kind}: {witness.Told}");
        }
        Game.Enter(Game.Stage.Menu);
    }

    // A whole short match: the best moments are shown at half-time and at the end, close-ups fill the stoppages, and the scorer is mobbed.
    private void Highlights()
    {
        GD.Print("Pictures at the breaks");
        var (views, scenes) = (new Dictionary<(Phase, Director.View), int>(), new List<Reel.Scene>());
        int shots = 0, goals = 0, mobbed = 0, stoppages = 0, faces = 0;
        // Half-time needs something to show, and there is a goal to celebrate.
        uint seed = 10;
        while (!Eventful(Game.fixture.Kickoff(seed))) seed++;
        Game.Prepare(seed);
        m = Game.match;
        m.Happened += e =>
        {
            if (e.Kind is Moment.Goal or Moment.Save or Moment.Miss) shots++;
        };
        var state = m.State;
        bool face = false;
        for (int after = 0; after < 3600;)
        {
            if (m.State == Phase.Finished) after++;
            Game.Step(null, null);
            if (m.State == Phase.Goal && m.Break == Match.GoalBreak - 700 && !m.OwnGoal)
            {
                goals++;
                if (m.Players.Count(p => p.Team == m.ScoringTeam && p.Id != m.Last && MathGame.Dist(p.P, m.Players[m.Last].P) < 2.5f) >= 3) mobbed++;
            }
            if (m.State != state)
            {
                if (state is Phase.FreeKick or Phase.GoalKick or Phase.Corner)
                {
                    stoppages++;
                    if (face) faces++;
                }
                // The players take their places for a free kick in the same stoppage.
                if (state != Phase.Stopped) face = false;
                state = m.State;
            }
            Game.director.Cue(0);
            var now = Game.director.Now;
            face |= now is Director.View.Reaction;
            views[(m.State, now)] = views.GetValueOrDefault((m.State, now)) + 1;
            if (Game.director.Scene is Reel.Scene scene && (scenes.Count == 0 || scenes[^1] != scene)) scenes.Add(scene);
        }
        foreach (var ((phase, view), ticks) in views.OrderBy(v => v.Key.Item1).Where(v => v.Key.Item1 != Phase.Play)) GD.Print($"  {phase}: {view} {ticks / 120f:F1} s");
        GD.Print($"  {shots} goals, saves and misses, scenes {string.Join(", ", scenes.Select(s => $"{s.What.Kind} {s.Minute}"))}. {faces} of {stoppages} stoppages with a close-up, {mobbed} of {goals} scorers mobbed");
        Check(views.ContainsKey((Phase.Interval, Director.View.Best)) && views.ContainsKey((Phase.Finished, Director.View.Best)), "the best moments are shown at half-time and at the end");
        Check(scenes.Distinct().All(s => s.Frames.Length > Reel.After && s.Frames[^1].Ball.P != s.Frames[0].Ball.P), "each scene is a moving one");
        Check(goals > 0 && mobbed == goals, "team-mates reach the scorer before the replays");
        Check(faces * 2 >= stoppages, "most stoppages show the man concerned");

        static bool Eventful(Match m)
        {
            int before = 0, goals = 0;
            m.Happened += e =>
            {
                if (m.Period == 0 && e.Kind is Moment.Goal or Moment.Save or Moment.Miss) before++;
                // In a shootout nobody runs to the scorer.
                if (e.Kind == Moment.Goal && !m.OwnGoal && m.State != Phase.Shootout) goals++;
            };
            while (m.State != Phase.Finished) m.Step(null, null);
            return before > 0 && goals > 0;
        }
    }

    // A scorer who goes off after his goal: the replay still names and shows him, and not the man who came on for him.
    private void Replaced()
    {
        GD.Print("A scorer who has been replaced");
        const int scorer = 9, bench = 6;
        Game.Prepare(10);
        m = Game.match;
        while (m.Tick < 1500 || m.State != Phase.Play || m.Carrier >= 0) Game.Step(null, null);
        int before = m.Players[scorer].Who.Number;
        m.Last = scorer;
        m.Ball = new Ball { P = new(MathGame.End - .2f, 1), H = 1, Velocity = new(20, 0) };
        while (m.State != Phase.Goal && m.Tick < 3000) Game.Step(null, null);
        Game.Step(Match.Bring(bench, m.Players[scorer]), null);
        Reel.Scene? goal = null;
        while (goal == null && m.State != Phase.Finished)
        {
            Game.Step(null, null);
            Game.director.Cue(0);
            if (m.State is Phase.Interval or Phase.Finished && Game.director.Scene is Reel.Scene { What: { Kind: Moment.Goal, Player: scorer } } scene) goal = scene;
        }
        int now = m.Players[scorer].Who.Number;
        Check(m.ChangesMade(0) > 0 && now != before, "somebody has come on for the scorer");
        Check(goal != null && goal.Men[scorer] == before, "the scene of his goal names him");
        Game.cast.Swap(Game.playing, goal?.Men);
        int shown = People[scorer].Number;
        Game.cast.Swap(Game.playing, null);
        Check(shown == before && People[scorer].Number == now, "and shows him, until the match goes on");
        Game.Enter(Game.Stage.Menu);
    }
}
