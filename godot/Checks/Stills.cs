using Godot;
using FootballSim;
using System;
using System.Linq;
using System.Collections.Generic;

// --stills=VIEW:TICK[,VIEW:TICK...]: pictures of a CPU match, saved to the user data folder as still-VIEW-TICK.png.
// --flat leaves the stadium out, so that menus and graphics are there in a second. --studio leaves only the stands and the goals out. --pad names the buttons of a gamepad.
// --size=480x560 draws smaller pictures, which without a graphics card is much quicker.
// The views model, legs, hands, head, front, profile, eyes, joy (the head with a cheering face) and rear show one person alone, chosen by the tick: 0 to 24. --clubs=2,3 picks the clubs.
// --look=-30,20,0 turns their eyes and head so many degrees to the right and up, and a 1 at the end shuts the lids.
// --hour=0, 1 or 2 plays it in the afternoon, evening or at night. --camera=0 to 4 chooses the camera that follows play, --height and --zoom=0 to 10 how it stands, --quality=0 to 3 how much is drawn.
// --each=0-3-2,1-4-0 takes every view once more for each hour, camera and quality, in one go, as still-VIEW-TICK-0-3-2.png.
// --display=0 to 2 is how much of the match graphics is there.
//   home, menu, settings, keys, credits, online, pause, ask, choose (an open value), code (the letters for a gamepad): the menus     room: the break before an online match, TICK is a step from 0 to 7
//      practice: 0 free, 1 receive, 2 turn, 3 pass. Add 4 for defensive pressure.
//      squad: the home squad with player TICK chosen     intro: TICK is hundredths of a second into the opening scenes
//   live: the television picture         cam: the same without graphics
//   kick:                                the same while somebody holds a shot, as soon as the home side has the ball after TICK
//   goal, card, corner, freekick, half:  the first such incident of the match, plus TICK ticks
//   wall, cross, spot, shootout:         a staged free kick at goal, wide free kick, penalty or shootout, plus TICK ticks
//   body, face, back, side, keeper:      close to the player on the ball, or to the home keeper
//   posture:                             six men at every pace, from the side (0) or from in front (1), or a whole stride at 1.4 m/s (14)
//   someone:                             close to somebody by chance a while later in the same match, or 60 ticks later from TICK 100 on
internal sealed class Stills : Checks
{
    private static readonly string[] Known = ("home menu settings keys credits squad online ask choose code pause room intro live practice kick cam goal card corner freekick half full wall cross goalkick spot shootout"
        + " body face back side keeper posture someone model legs hands head front profile eyes joy rear signs party flip").Split(' ');
    private readonly List<(string View, int Tick)> views = [];
    private readonly string[] each = Game.Option("--each")?.Split(',') ?? [];
    private int now, settle, chosen, turn;
    private float angle, near;
    private Moment waiting;

    public Stills(Game game, string list) : base(game)
    {
        foreach (string part in list.Split(','))
        {
            var pair = part.Split(':');
            if (!Known.Contains(pair[0]))
            {
                GD.PrintErr($"FAIL there is no view {pair[0]}. There are: {string.Join(" ", Known)}");
                System.Environment.Exit(1);
            }
            views.Add((pair[0], pair.Length > 1 ? int.Parse(pair[1]) : 0));
        }
        Choose(game);
        game.GetViewport().Disable3D = Game.Option("--flat") != null;
        if (Game.Option("--pad") != null) Prompts.Pad = true;
        game.Prepare();
        RenderingServer.ViewportSetMeasureRenderTime(game.GetViewport().GetViewportRid(), true);
    }

    // The light, the clubs, the quality and the size that the command line asks for, or else those given here.
    public static void Choose(Game game, string? usual = null, bool studio = false)
    {
        if (int.TryParse(Game.Option("--hour"), out int hour)) game.fixture.Hour = hour;
        if (Game.Option("--clubs") is string clubs) (game.fixture.Teams[0], game.fixture.Teams[1]) = (Lineup.Of(clubs[0] - '0'), Lineup.Of(clubs[2] - '0'));
        if (int.TryParse(Game.Option("--camera"), out int camera))
        {
            game.settings.Camera.Value = camera;
            game.Apply();
        }
        if (int.TryParse(Game.Option("--height"), out int height)) game.settings.Height.Value = height;
        if (int.TryParse(Game.Option("--zoom"), out int zoom)) game.settings.Zoom.Value = zoom;
        if (int.TryParse(Game.Option("--display"), out int display)) game.settings.Display.Value = display;
        game.Apply();
        if (int.TryParse(Game.Option("--quality"), out int quality))
        {
            game.settings.Quality.Value = quality;
            game.Apply();
        }
        // After the quality, which goes back to the size of the settings.
        if ((Game.Option("--size") ?? usual)?.Split('x') is [var wide, var high])
        {
            game.GetWindow().Mode = Window.ModeEnum.Windowed;
            game.GetWindow().Size = new(int.Parse(wide), int.Parse(high));
        }
        if (studio || Game.Option("--studio") != null) game.stadium.Empty();
        game.audio.Stop();
    }

    public override bool Stepping => false;
    public override bool Drawing => false;

    public override void Frame()
    {
        if (settle == 0)
        {
            if (now >= views.Count)
            {
                Finish(true);
                return;
            }
            Arrange(views[now].View, views[now].Tick);
            if (each.Length > 0) Turn(each[turn = 0]);
            settle = each.Length > 0 ? 6 : 3;
        }
        else if (--settle == 0)
        {
            var (view, tick) = views[now];
            string path = System.IO.Path.Combine(OS.GetUserDataDir(), $"still-{view}-{tick}{(each.Length > 0 ? "-" + each[turn] : "")}.png");
            Game.GetViewport().GetTexture().GetImage().SavePng(path);
            ulong triangles = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame), draws = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
            GD.Print($"{path}  tick {Game.match.Tick}  {Game.match.State}  {Game.director.Now}  {triangles / 1e6:0.00} million triangles in {draws} draws, {RenderingServer.ViewportGetMeasuredRenderTimeGpu(Game.GetViewport().GetViewportRid()):0} ms");
        }
        if (settle > 0)
        {
            Show(views[now].View, views[now].Tick);
            return;
        }
        if (++turn < each.Length)
        {
            Turn(each[turn]);
            settle = 6;
            return;
        }
        now++;
    }

    // The same moment at another hour, from another camera, at another quality.
    private void Turn(string how)
    {
        int[] to = [.. how.Split('-').Select(int.Parse)];
        (Game.settings.Camera.Value, Game.settings.Quality.Value) = (to[1], to[2]);
        var size = Game.GetWindow().Size;
        Game.Apply();
        Game.GetWindow().Size = size;
        Game.stadium.Time = Game.fixture.Hour = to[0];
    }

    // The break before an online match, against a friend who sits in this process, one step after the other.
    private void Break(int step)
    {
        var (online, friend) = (Game.online, new Scenarios.Opponent { Team = Lineup.Of(1) });
        online.Close();
        online.Reach = () => new Lobby(friend.Service.Player("we", friend.Wan.End(0)));
        if (step == 7) Game.fixture.Half = 0;
        void Pass(int ticks) { for (int i = 0; i < ticks; i++) { friend.Tick(); online.Tick(); Game.menu.Refresh(); } }
        Game.Enter(Game.Stage.Menu);
        Game.menu.Enter(Menu.Page.Online);
        if (step == 0)
        {
            // Looking for a match, which takes a second.
            online.Join("KRT47");
            Game.menu.Enter(Menu.Page.Room);
            Pass(20);
            return;
        }
        online.Open("KRT47");
        Game.menu.Enter(Menu.Page.Room);
        Pass(200);
        if (step == 1) return;
        friend.Lobby.Join("KRT47");
        Pass(300);
        // 2: both are editing. 3: he is ready while we look at our squad. 4: he is ready. 5: we are, and he is not.
        friend.Ready = step is 3 or 4;
        if (step == 3) Game.menu.Squad(0);
        if (step == 5) online.Room!.Say(true);
        // 6: he has gone.
        if (step == 6) friend.Leave();
        Pass(120);
        if (step < 7) return;
        // 7: after the match, which he wants to play again.
        friend.Ready = true;
        online.Room!.Say(true);
        while (online.Line == null) Pass(1);
        Game.tape.Foresight.Blind = true;
        for (int i = 0; i < 200000 && Game.stage != Game.Stage.Result; i++)
        {
            friend.Tick();
            Game.Advance(online.Line, default);
            if (i % 60 == 0) Game.Picture(.5f, 0);
        }
        friend.Again(false);
        for (int i = 0; i < 60; i++) { friend.Tick(); Game.Advance(online.Line, default); }
    }

    private void Arrange(string view, int tick)
    {
        if (view is "model" or "head" or "front" or "profile" or "joy" or "eyes" or "rear" or "legs" or "hands" or "signs" or "party" or "flip" or "posture")
        {
            // tick is the number of the person here: 0 to 10 at home, 11 to 21 away, then the officials.
            Game.Enter(Game.Stage.Live);
            Game.cast.Dress(Game.fixture);
            return;
        }
        if (view == "practice")
        {
            Game.Train();
            for (int i = 0; i < tick % 4; i++) Game.Step(new Command { Practice = PracticeAction.Next }, null);
            if (tick >= 4) Game.Step(new Command { Practice = PracticeAction.Pressure }, null);
            Game.Picture(0, 0);
            return;
        }
        if (view == "room")
        {
            Break(tick);
            return;
        }
        if (view is "home" or "menu" or "settings" or "keys" or "credits" or "squad" or "online" or "ask" or "choose" or "code")
        {
            Game.Enter(Game.Stage.Menu);
            if (view == "menu")
            {
                Game.menu.Point("Opponent");
                Game.menu.Input(Key.None, JoyButton.A);
                Game.menu.Point(Club.All[Math.Min(tick, 3)].Name);
            }
            if (view == "settings")
            {
                Game.menu.Open(Menu.Page.Settings);
                Game.menu.Hover(tick % 100); if (tick >= 100) Game.menu.Input(Key.None, JoyButton.A);
            }
            if (view is "choose" or "code")
            {
                Game.menu.Open(view == "code" ? Menu.Page.Online : Menu.Page.Home);
                Game.menu.Point(view == "code" ? "Code" : "Difficulty");
                Game.menu.Input(Key.None, JoyButton.A);
            }
            if (view == "keys")
            {
                Game.menu.Open(Menu.Page.Keys);
                if (tick >= 10) { Game.menu.Point("Keyboard"); Game.menu.Input(Key.None, JoyButton.A); }
            }
            if (view == "credits") Game.menu.Open(Menu.Page.Credits);
            if (view == "online") Game.menu.Open(Menu.Page.Online);
            if (view == "ask") Game.menu.Leave();
            // The cursor on another row than the first.
            if (tick is > 0 and < 10 && view is not ("squad" or "menu" or "settings")) Game.menu.Hover(tick % 100); if (tick >= 100) Game.menu.Input(Key.None, JoyButton.A);
            if (view == "squad")
            {
                Game.menu.Open(Menu.Page.Squad);
                Game.menu.Hover(tick % 100); if (tick >= 100) Game.menu.Input(Key.None, JoyButton.A);
            }
            return;
        }
        Game.Enter(view == "intro" ? Game.Stage.Intro : Game.Stage.Live);
        if (view == "intro") return;
        int until = tick;
        if (view == "someone")
        {
            var chance = new Random(tick);
            until = Game.match.Tick + (tick < 100 ? chance.Next(900, 2600) : 60);
            int team = chance.Next(2);
            chosen = (Game.match.State == Phase.Goal ? Game.match.ScoringTeam : team) * 11 + chance.Next(11);
            (angle, near) = (chance.NextSingle() * Mathf.Tau, 1.2f + 1.6f * chance.NextSingle());
            // Or else --who, as a replay sees him.
            if (Game.Option("--who") is string who) (chosen, angle, near, until) = (int.Parse(who.Split(',')[now]), .45f, 4.6f, tick);
        }
        waiting = view switch { "goal" => Moment.Goal, "card" => Moment.Yellow, "corner" => Moment.Corner, "freekick" => Moment.Foul, "half" => Moment.HalfTime, "full" => Moment.FullTime, _ => Moment.KickOff };
        if (waiting != Moment.KickOff) Game.Prepare();
        var match = Game.match;
        var staged = view switch { "wall" or "cross" => Phase.FreeKick, "goalkick" => Phase.GoalKick, "spot" => Phase.Penalty, "shootout" => Phase.Shootout, _ => Phase.Play };
        if (staged != Phase.Play)
        {
            while (match.Tick < 1500 || match.State != Phase.Play) Step(false);
            match.Stage(staged, 0, new(match.Direction(0) * (view switch { "cross" => 36, "goalkick" => -47, _ => 30 }), view == "cross" ? 24 : 5));
            until = match.Tick + tick;
        }
        if (waiting != Moment.KickOff)
        {
            bool found = false;
            match.Happened += e => found |= e.Kind == waiting || waiting == Moment.Yellow && e.Kind == Moment.Red;
            while (!found && match.State != Phase.Finished) Step(false);
            until = match.Tick + tick;
        }
        // The last moments are drawn as well, so that poses and cameras have settled.
        while (match.Tick < until && (match.State != Phase.Finished || waiting == Moment.FullTime && until-- > 0)) Step(match.Tick > until - 60);
        if (view == "kick")
        {
            Command Read() => Game.home.Read(false, match, Game.director.Steer);
            while (match.State != Phase.Play || match.Carrier < 1 || match.Carrier > 10 || match.Carrier != match.Selected[0]) Step(true);
            var self = match.Players[match.Selected[0]];
            var shown = Game.cast.People[self.Id];
            for (int i = 0; i < 40; i++)
            {
                Hold(Game.home, i < 4 ? [Button.Right] : [Button.Right, Button.Shoot]);
                Game.Step(Read(), null);
                Game.Picture(1 / 120f, 0);
                if (i % 3 == 0) GD.Print($"{i} strikes in {self.KickStrike - match.Tick} ({self.KickKind} {self.KickStyle} foot {self.KickFoot}) trick {self.Trick} head {shown.Head.Y:F2} up, ball {match.Ball.H:F2}");
            }
        }
        if (view == "pause") Game.Enter(Game.Stage.Paused);

        void Step(bool draw)
        {
            // Somebody is at the controls of a dead ball that has been staged, and so sees where it goes.
            Game.Step(staged != Phase.Play && match.Tick > 1500 ? default(Command) : null, null);
            Game.director.Cue(0);
            if (draw) Game.Picture(1 / 120f, 0);
        }
    }

    // Side by side, after so many hundredths of a second: every sign that somebody gives with his arms, or the scorers who each celebrate in their own way.
    private void Row(bool party, int hundredths)
    {
        var signs = Enum.GetValues<Gesture>().Where(g => g is not (Gesture.None or Gesture.Sit or Gesture.Flag)).ToArray();
        int many = party ? 6 : signs.Length;
        Game.hud.Shown = false;
        for (float t = 0; t <= hundredths / 100f; t += 1 / 60f)
            Game.cast.Stage(i => i >= many ? BodyFrame.Standing(new(0, 0, 300), 0) with { Hidden = true }
                : BodyFrame.Standing(new((i - (many - 1) / 2f) * (party ? 1.7f : 1.05f), 0, 0), Mathf.Pi - .25f) with
                { Gesture = party ? Gesture.None : signs[i], Cheer = party ? t : -1, Party = party ? i : -1, Speed = party && t < 2.1f ? 6 : 0, Stride = party && t < 2.1f ? t * 9 % Mathf.Tau : 0 }, new(0, 0, 200), t);
        Game.director.SetFocus(0);
        Game.camera.Position = new(0, 1.5f, party ? 10.5f : 12.5f);
        Game.camera.LookAt(new Vector3(0, party ? 1.15f : 1, 0));
        Game.camera.Fov = 32;
    }

    // How they hold themselves, seen from the side (0) or from in front (1): at ease, ready to tackle, walking, jogging, running and sprinting. From 10 on it is one pace in
    // tenths of a metre a second, at eight moments of the stride from left to right.
    private void Posture(int side)
    {
        Game.hud.Shown = false;
        for (float t = 0; t <= 1.52f; t += 1 / 60f) Game.cast.Stage(i => Man(i, t), new(0, 0, 200), t);
        Game.camera.Position = new(0, 1.05f, 11.2f);
        Game.camera.LookAt(new Vector3(0, .95f, 0));
        Game.camera.Fov = side >= 10 ? 19 : 13;
        Game.director.SetFocus(0);
        Game.stadium.Near(Game.director.Subject);

        BodyFrame Man(int i, float t)
        {
            bool strides = side >= 10;
            if (i < 1 || i > (strides ? 8 : 6)) return BodyFrame.Standing(new(0, 0, 300), 0) with { Hidden = true };
            float speed = strides ? side / 10f : i switch { 1 or 2 => 0, 3 => 1.4f, 4 => 3, 5 => 5.5f, _ => 8 }, face = side != 1 ? Mathf.Pi / 2 : Mathf.Pi;
            // Steps a second grow with the speed.
            float beat = strides ? Mathf.Tau * speed / (2 * FootballSim.MathGame.StepLength(speed)) : Mathf.Tau * (.75f + .11f * speed);
            // They arrive at their places, as feet only find their steps under a body that moves.
            var way = new Vector3(-Mathf.Sin(face), 0, -Mathf.Cos(face)) * speed * (t - 1.5f);
            return BodyFrame.Standing(new Vector3((i - (strides ? 4.5f : 3.5f)) * (strides ? .9f : .74f), 0, 0) + way, face) with { Course = face, Speed = speed, Soon = speed, Stride = speed > 0 ? ((strides ? t - 1.5f : t) * beat + (strides ? (i - 1) * Mathf.Pi / 4 + 4 * Mathf.Tau : i)) % Mathf.Tau : 0, Carry = false, Alert = i == 2 && !strides };
        }
    }

    private void Show(string view, int tick)
    {
        // In the menus everything has had time to move to its place, and elsewhere they are gone.
        Game.menu.Refresh(1);
        if (view is "model" or "head" or "front" or "profile" or "joy" or "eyes" or "rear" or "legs" or "hands")
        {
            Game.hud.Shown = false;
            bool face = view is "head" or "front" or "profile" or "joy" or "eyes";
            Game.director.SetFocus(face ? 2.4f : view == "legs" ? 2 : view == "hands" ? .9f : 4.2f);
            Game.stadium.Near(Game.director.Subject);
            var hidden = BodyFrame.Standing(new(0, 0, 300), 0) with { Hidden = true };
            // The scorer's face, while his arms stay out of the way.
            float cheer = view == "joy" ? 2 : -1;
            // At half a second number 15 blinks.
            // Eyes and head to the right and up, and lids shut as when heading.
            float[] look = [.. (Game.Option("--look") ?? "0,0,0").Split(',').Select(a => Mathf.DegToRad(float.Parse(a, System.Globalization.CultureInfo.InvariantCulture)))];
            Game.cast.Stage(i => i == tick ? BodyFrame.Standing(Vector3.Zero, Mathf.Pi + view switch { "rear" => Mathf.Pi - .35f, "profile" => -1.40f, "front" or "eyes" => -Turned(0), _ => -Turned(31.5f) }) with { Cheer = cheer, Speed = cheer > 0 ? 1.6f : 0, Gaze = look[0], Nod = look[1], Contact = look[2] > 0 ? Touch.Header : Touch.None, Age = .02f } : hidden, new(-.5f, .11f, .1f), tick == 15 ? .9f : .5f);
            static float Turned(float usual) => global::Game.Option("--turn") is string turn ? Mathf.DegToRad(float.Parse(turn, System.Globalization.CultureInfo.InvariantCulture)) : Mathf.DegToRad(usual);
            if (face)
            {
                // Level with his eyes, however tall he is, and in front of the middle of his head.
                var man = Game.cast.People[tick];
                var middle = man.Head + man.Forward * (view == "eyes" ? .08f : .03f) + Vector3.Up * .04f;
                Game.camera.Position = middle + Vector3.Back * 2.4f;
                Game.camera.LookAt(middle);
                Game.camera.Fov = view == "eyes" ? 1.8f : 9.6f;
                return;
            }
            Game.camera.Position = view switch { "legs" => new(0, .75f, 2), "hands" => new(.30f, .95f, 1.05f), _ => new(0, 1.15f, 4.2f) };
            Game.camera.LookAt(new Vector3(view == "hands" ? .24f : 0, view == "hands" ? .88f : view == "legs" ? .55f : .95f, 0));
            Game.camera.Fov = 29;
            return;
        }
        if (view == "posture")
        {
            Posture(tick);
            return;
        }
        if (view == "flip")
        {
            // One celebration at eight moments from left to right: tick is its number in Match.Rejoice.
            Game.hud.Shown = false;
            for (float t = 0; t <= 3.75f; t += 1 / 60f)
                Game.cast.Stage(i =>
                {
                    if (i is 0 or > 8) return BodyFrame.Standing(new(0, 0, 300), 0) with { Hidden = true };
                    float own = t - (8 - i) * .17f;
                    return BodyFrame.Standing(new((i - 4.5f) * 1.5f, 0, 0), Mathf.Pi - .9f) with { Cheer = Mathf.Max(own, 0), Party = tick, Speed = own < 2.1f ? 6 : 0, Stride = own is > 0 and < 2.1f ? own * 9 % Mathf.Tau : 0 };
                }, new(0, 0, 200), t);
            Game.director.SetFocus(0);
            Game.camera.Position = new(0, 1.3f, 13);
            Game.camera.LookAt(new Vector3(0, 1.1f, 0));
            Game.camera.Fov = 22;
            return;
        }
        if (view is "signs" or "party")
        {
            Row(view == "party", tick);
            return;
        }
        if (view == "intro") Game.StageTime = tick / 100.0;
        bool menu = Game.stage == Game.Stage.Menu;
        // The coach has to come to rest first: the last two figures of the tick are twentieths of a second.
        for (int i = 0; view == "coach" && i < tick % 100; i++) Game.cast.Line.Show(.05f, Game.camera, Game.cast.Ball);
        if (view is not "pause") Game.Picture(menu ? 1 : view == "intro" ? 0 : 1e-5f, 0);
        if (view == "kick" && Game.Option("--close") != null)
        {
            var him = Game.cast.People[Game.match.Selected[0]];
            Game.camera.Position = him.Position + new Vector3(0, 1.4f, 5);
            Game.camera.LookAt(him.Position + Vector3.Up);
            Game.camera.Fov = 40;
            return;
        }
        if (view is not ("body" or "face" or "back" or "side" or "keeper" or "someone" or "coach"))
        {
            if (view == "cam") Game.hud.Shown = false;
            return;
        }
        Game.hud.Shown = false;
        Game.director.SetFocus(0);
        var who = view == "coach" ? Game.cast.Line.Coach(Game.match.State == Phase.Goal ? Game.match.ScoringTeam : 0) : Game.cast.People[view == "keeper" ? 0 : view == "someone" ? chosen : Game.match.Last];
        var side = who.Forward.Cross(Vector3.Up);
        (Vector3 at, float height, float fov) = view switch
        {
            "face" => (who.Forward * 1.15f + side * .25f, 1.68f, 26),
            "back" => (who.Forward * -3 + side * .9f, 1.7f, 36),
            "side" => (side * 3.6f, 1.05f, 38),
            "someone" => (who.Forward.Rotated(Vector3.Up, angle) * near, 1.55f, near > 3 ? 11 : 44),
            _ => (who.Forward * 3.2f + side * 1.1f, 1.25f, 36)
        };
        if (view == "someone" && near > 3)
        {
            // As a replay sees him: his face, from a little to the side.
            Game.camera.Position = who.Head + who.Facing.Rotated(Vector3.Up, angle) * near + Vector3.Up * .1f;
            Game.camera.LookAt(who.Head + Vector3.Down * .02f);
            Game.camera.Fov = 9;
            return;
        }
        Game.camera.Position = who.Position + at + Vector3.Up * height;
        Game.camera.LookAt(who.Position + Vector3.Up * (view == "face" ? 1.62f : view == "someone" ? near > 3 ? 1.52f : .75f + .7f / near : .95f));
        Game.camera.Fov = fov;
        Game.stadium.Look(Game.camera);
    }
}
