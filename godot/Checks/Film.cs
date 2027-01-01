using Godot;
using FootballSim;
using System;
using System.Linq;
using System.Collections.Generic;

// --film=MOVE[:N],MOVE[:N]...: every picture of the Nth such move of a CPU match, saved to the user data folder as film-MOVE-N-0001.png and so on.
// MOVE is a kick (pass, through, loft, cross, shot, clear), power (a power shot), header, save, dive, catch (in a dive), chest, block, stab, slide, duel, fall, stumble, cheer, scorer, goal, touch, start, stop, turn, cut (a foot planted for a sharp turn), throw (a throw-in), pickup (of its ball), walk, run or a tick.
// Or else what somebody at the keyboard does: freekick, penalty, powershot or aim (a pass, a ball over the top and a shot, held for long) with everything on the screen, and dribble (a jog, turns, a sprint, a stop and a feint).
// --fps=30, 60 or 120 (60)     --from=side, front, back, feet or heels, close to his boots, arms, wrist, knees, television, or pitchside, a long lens on the man with the ball (side)     --before=1.0 --after=1.2 seconds     --alone hides everybody else     --seed, --clubs, --hour, --quality (0) and --size (640x360) as for --stills
internal sealed class Film : Checks
{
    private sealed record Take(string Name, int Number)
    {
        public int Found, Tick = int.MaxValue, Who;
        public Vector3 Spot, Ahead;
        public bool Played => Keys.ContainsKey(Name);
    }

    // Which keys are held from when to when, in ticks after the taker is ready.
    private static readonly Dictionary<string, (int From, int To, Button Key)[]> Keys = new()
    {
        ["freekick"] = [(20, 90, Button.Right), (100, 150, Button.Left), (170, 192, Button.Shoot)],
        ["penalty"] = [(60, 86, Button.Shoot), (70, 260, Button.Up), (70, 260, Button.Left)],
        ["dribble"] = [(0, 130, Button.Right), (130, 220, Button.Up), (220, 300, Button.Left), (300, 460, Button.Right), (330, 460, Button.Sprint), (500, 620, Button.Right), (560, 568, Button.LookUp), (620, 700, Button.Down),
            (700, 790, Button.Down), (700, 790, Button.Shield)],
        ["aim"] = [(0, 60, Button.Right), (20, 48, Button.Pass), (150, 330, Button.Right), (210, 260, Button.Cross), (480, 700, Button.Right), (480, 640, Button.Sprint), (650, 710, Button.Down), (650, 690, Button.Shoot)],
        ["powershot"] = [(0, 190, Button.Right), (0, 130, Button.Sprint), (142, 184, Button.Up), (138, 176, Button.Switch), (138, 176, Button.Press), (142, 170, Button.Shoot)]
    };
    private int ready;

    // What the person at the keyboard does at this tick of a take.
    private Command? Hands()
    {
        var take = takes[now];
        if (!take.Played) return null;
        if (take.Name != "freekick" || Game.match.Placed) ready++;
        Hold(Game.home, [.. Keys[take.Name].Where(k => ready >= k.From && ready < k.To).Select(k => k.Key)]);
        // Nobody may come and take the ball away.
        if (take.Name == "dribble") foreach (var p in Game.match.Players) if (p.Id != 9 && !p.Keeper) p.P = new(-45, p.Id * 2 - 32);
        return Game.home.Read(false, Game.match, Game.director.Steer);
    }

    private readonly Take[] takes;
    private readonly string from = Game.Option("--from") ?? "side";
    private readonly int fps = int.Parse(Game.Option("--fps") ?? "60"),
        before = (int)(120 * float.Parse(Game.Option("--before") ?? "1.0", System.Globalization.CultureInfo.InvariantCulture)), after = (int)(120 * float.Parse(Game.Option("--after") ?? "1.2", System.Globalization.CultureInfo.InvariantCulture));
    private readonly bool alone = Game.Option("--alone") != null;
    // The two that show the ground as it is in a match.
    private bool Whole => from is "television" or "pitchside";
    private Vector3 aim;
    private int now, saved = -1;

    public Film(Game game, string moves) : base(game)
    {
        takes = [.. moves.ToLowerInvariant().Split(',').Select(m => m.Split(':')).Select(m => new Take(m[0], m.Length > 1 ? int.Parse(m[1]) : 1))];
        // Small, plain and without the stands: movement shows as well, and a computer without a graphics card draws it in a tenth of the time.
        if (Game.Option("--quality") == null)
        {
            game.settings.Quality.Value = 0;
            game.Apply();
        }
        Stills.Choose(game, "640x360", !Whole);
        Restart();
        while (takes.Any(t => !t.Played && t.Found < t.Number) && game.match.State != Phase.Finished)
        {
            game.Step(null, null);
            foreach (var take in takes)
                for (int i = 0; i < 22 && !take.Played && take.Found < take.Number; i++)
                {
                    // --who=N: only of this man.
                    if (int.TryParse(Game.Option("--who"), out int only) && only != i) continue;
                    if (!(int.TryParse(take.Name, out int tick) ? game.match.Tick == tick && i == game.match.Last : Starts(take.Name, i)) || ++take.Found < take.Number) continue;
                    var body = game.tape.Read(game.tape.Now).A.Bodies[i];
                    (take.Who, take.Tick, take.Spot, take.Ahead) = (i, game.match.Tick, body.Position, new Vector3(-Mathf.Sin(body.Heading), 0, -Mathf.Cos(body.Heading)));
                    GD.Print($"{take.Name} {take.Number}: player {i}, tick {take.Tick}, {body.Speed:F1} m/s");
                }
        }
        takes = [.. takes.Where(t => t.Played || t.Tick < int.MaxValue).OrderBy(t => t.Tick)];
        if (!Whole)
        {
            game.stadium.Detail = 0;
            game.camera.CullMask &= ~Stadium.Bowl;
        }
        Restart();
        if (takes.Length > 0) Wind();
    }

    private void Restart()
    {
        Game.Prepare();
        Game.Enter(Game.Stage.Live);
        Game.tape.Foresight.Blind = true;
    }

    // Play on, or once more from the start, to where the next take begins. The poses settle over half a second before the first picture.
    private void Wind()
    {
        saved = -1;
        if (takes[now].Played)
        {
            Restart();
            var match = Game.match;
            while (match.State != Phase.Play) match.Step(null, null);
            ready = 0;
            if (takes[now].Name is "powershot" or "dribble") Break(match, takes[now].Name == "dribble" ? -20 : 22);
            else if (takes[now].Name != "aim") match.Stage(takes[now].Name == "penalty" ? Phase.Penalty : Phase.FreeKick, 0, new(31, 7));
            for (int i = 0; i < 60 || takes[now].Name == "freekick" && !match.Placed; i++)
            {
                Game.Step(default(Command), null);
                Game.Picture(1 / 120f, 0);
            }
            takes[now].Tick = match.Tick;
            return;
        }
        int first = takes[now].Tick - before;
        if (Game.match.Tick > first - 80) Restart();
        // The television captions age on the tape clock. Skipping it can put a
        // goal from the first half on top of a substitution in the second.
        if (from != "television")
            while (Game.match.Tick < first - 400) Game.match.Step(null, null);
        while (Game.match.Tick < first)
        {
            Game.tape.Foresight.Blind = Game.match.Tick < first - 80;
            Game.Step(null, null);
            if (Game.match.Tick > first - 60) Game.Picture(1 / 120f, 0);
        }
    }

    // A forward away on his own, with everybody but the goalkeeper behind him.
    private static void Break(Match match, float x)
    {
        foreach (var p in match.Players)
            if (!p.Keeper) (p.P, p.Velocity) = (new(Math.Min(p.P.X, x - 14), x < 0 ? p.Id - 32 : p.P.Y), default);
        match.Players[9].P = new(x, -3);
        match.Ball = new Ball { P = new(x + .5f, -3), H = MathGame.R };
        match.GiveBall(9);
    }

    public override bool Stepping => false;
    public override bool Drawing => false;

    // Whether a move begins at the latest tick.
    private bool Starts(string name, int i)
    {
        var tape = Game.tape;
        BodyFrame b = tape.Read(tape.Now).A.Bodies[i], old = tape.Read(tape.Now - 48).A.Bodies[i], just = tape.Read(tape.Now - 1).A.Bodies[i];
        bool now = b.Age == 0;
        // Course and speed six tenths of a second ago, against now and a tick ago.
        var then = tape.Read(tape.Now - 72).A.Bodies[i];
        bool Turned(BodyFrame x) => x.Speed > 2.5f && then.Speed > 2.5f && Mathf.Abs(Mathf.AngleDifference(then.Course, x.Course)) > 1.6f;
        return name switch
        {
            "header" => now && b.Contact == Touch.Header,
            "save" => now && b.Contact == Touch.Save,
            "dive" => now && b.Contact == Touch.Save && b.Dive != 0,
            "catch" => b.Keeper && b.Holding && !just.Holding && b.Dive != 0,
            "chest" => now && b.Contact == Touch.Chest,
            "block" => now && b.Contact == Touch.Block,
            "stab" => now && b.Contact is Touch.Tackle or Touch.Block && !b.Slide,
            "slide" => now && b.Contact == Touch.Tackle && b.Slide,
            "duel" => b.Brace.Length() > .5f && old.Brace.Length() < .1f && just.Brace.Length() <= .5f && b.Speed > 2.5f,
            "fall" => b.Fall < .004f,
            "stumble" => b.Stumble < .004f,
            "cheer" => b.Cheer >= 0 && just.Cheer < 0,
            "scorer" => i == Game.match.Last && Game.match.State == Phase.Goal && Game.match.Break == Match.GoalBreak,
            "goal" => i == 0 && Game.match.State == Phase.Goal && Game.match.Break == Match.GoalBreak,
            "touch" => b.Tap < .004f && b.TouchKind == 3,
            "rest" => b.Rests && !just.Rests,
            "start" => b.Speed > 3 && just.Speed <= 3 && old.Speed < .8f,
            "stop" => b.Speed < 1 && just.Speed >= 1 && old.Speed > 4,
            "turn" => Turned(b) && !Turned(just),
            "cut" => b.Cut < .005f && just.Speed > 4,
            // Between two paces of a walk, for four tenths of a second.
            "walk" => !b.Keeper && b.Speed is > .9f and < 1.7f && old.Speed is > .9f and < 1.7f && !(just.Speed is > .9f and < 1.7f && tape.Read(tape.Now - 49).A.Bodies[i].Speed is > .9f and < 1.7f),
            "run" => b.Speed > 7 && just.Speed <= 7,
            "throw" => now && b.Kick == Kick.Throw && !b.Keeper,
            "pickup" => b.Stoop > .5f && just.Stoop <= .5f,
            "power" => now && b.Contact == Touch.Laces && b.Style == Style.Power,
            _ => now && b.Contact is Touch.Instep or Touch.Laces && b.Kick.ToString().Equals(name, StringComparison.OrdinalIgnoreCase)
        };
    }

    public override void Frame()
    {
        if (now == takes.Length)
        {
            Finish(true);
            return;
        }
        var take = takes[now];
        // A picture can be read once the frame after it has begun.
        if (saved >= 0) Game.GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(OS.GetUserDataDir(), $"film-{take.Name}-{take.Number}-{saved:D4}.png"));
        if (Game.match.Tick >= take.Tick + after)
        {
            if (++now < takes.Length) Wind();
            return;
        }
        for (int i = 0; i < 120 / fps; i++) Game.Step(Hands(), null);
        Game.Picture(1f / fps, 0);
        saved++;
        Game.hud.Shown = take.Played && take.Name != "dribble" || from == "television";
        if (from == "pitchside")
        {
            // Beside the pitch, a little ahead of him.
            var him = Game.cast.People[Game.match.Last].Position + Vector3.Up * .95f;
            aim = saved == 0 ? him : aim.Lerp(him, 1 - Mathf.Exp(-5f / fps));
            Game.camera.Position = new(aim.X * .9f + 3, 1.7f, 38.5f);
            Game.camera.LookAt(aim);
            Game.camera.Fov = Mathf.RadToDeg(2 * Mathf.Atan(1.5f / Game.camera.Position.DistanceTo(aim)));
            Game.director.SetFocus(Game.camera.Position.DistanceTo(aim));
            return;
        }
        if (from == "television" || take.Played && take.Name is not "dribble" && from == "side") return;
        if (take.Played) (take.Who, take.Spot, take.Ahead) = (9, Game.cast.People[9].Position, Vector3.Right);
        // A camera on the grass that follows the player only by turning, so that a sliding foot shows. It runs along with a staged shot.
        var side = take.Ahead.Cross(Vector3.Up);
        var place = take.Spot + (from switch { "front" => take.Ahead * 5, "back" => take.Ahead * -5, _ => side * 5.2f + take.Ahead }) + Vector3.Up * 1.1f;
        Game.director.SetFocus(5);
        Game.camera.Position = place;
        Game.camera.LookAt(Game.cast.People[take.Who].Position + Vector3.Up * .85f);
        Game.camera.Fov = 32;
        // Feet and shins from as low as they stand, running along with him.
        if (from == "arms")
        {
            var him = Game.cast.People[take.Who].Position;
            Game.camera.Position = him + side * 2.1f + take.Ahead * 1.2f + Vector3.Up * 1.35f;
            Game.camera.LookAt(him + Vector3.Up * 1.18f);
            Game.camera.Fov = 24;
            Game.director.SetFocus(2.4f);
        }
        if (from == "knees")
        {
            var him = Game.cast.People[take.Who].Place(Bone.Leg(1));
            Game.camera.Position = him + side * 1.0f + take.Ahead * 1.1f + Vector3.Up * .15f;
            Game.camera.LookAt(him);
            Game.camera.Fov = 24;
            Game.director.SetFocus(1.45f);
        }
        if (from == "wrist")
        {
            var him = Game.cast.People[take.Who].Place(Bone.Hand(1));
            Game.camera.Position = him + side * 1.1f + take.Ahead * .5f + Vector3.Up * .25f;
            Game.camera.LookAt(him + Vector3.Up * .08f);
            Game.camera.Fov = 24;
            Game.director.SetFocus(1.2f);
        }
        if (from is "feet" or "heels")
        {
            var him = Game.cast.People[take.Who].Position;
            Game.camera.Position = him + (from == "feet" ? side * 1.7f + take.Ahead * .5f : take.Ahead * -1.7f + side * .4f) + Vector3.Up * .32f;
            Game.camera.LookAt(him + Vector3.Up * .27f);
            Game.camera.Fov = 34;
            Game.director.SetFocus(1.7f);
        }
        // Only what is near counts here. Without the rest a computer without a graphics card draws ten times as fast.
        foreach (var other in Game.cast.People)
            if (alone && other != Game.cast.People[take.Who] || other.Position.DistanceTo(Game.cast.People[take.Who].Position) > 6) other.Visible(false);
    }
}
