using Godot;
using FootballSim;
using System;
using System.Linq;

// The menus, driven by real input, and the colours of everything that is drawn over the picture.
internal sealed partial class Scenarios
{
    private const string Kept = "user://scenario.cfg";
    private Menu menu = null!;
    private Settings kept = null!;
    private Fixture chosen = null!;
    private Controls first = null!, second = null!;

    private static bool Saved() => FileAccess.FileExists(Kept);
    private static void Forget() { if (Saved()) DirAccess.RemoveAbsolute(Kept); }
    private void Pad(JoyButton b) => menu.Input(Key.None, b);
    private void Press(Key k) => menu.Input(k, JoyButton.Invalid);
    // The value under the cursor to its next one, or back from its last: opened, one further, chosen.
    private void Next(bool pad)
    {
        bool last = menu.Row!.Pick!.Now() == menu.Row.Pick.Count - 1;
        if (pad) { Pad(JoyButton.A); Pad(last ? JoyButton.DpadUp : JoyButton.DpadDown); Pad(JoyButton.A); }
        else { Press(Key.Enter); Press(last ? Key.Up : Key.Down); Press(Key.Enter); }
    }
    private void Point(string row) { for (int i = 0; i == 0 || menu.RowName != row; i++) menu.Hover(i); }

    private void Menus()
    {
        GD.Print("Menus");
        (first, second) = (new Controls(false), new Controls(true));
        kept = new Settings(first, second) { Path = Kept };
        chosen = new Fixture();
        var layer = new CanvasLayer();
        Game.AddChild(layer);
        menu = new Menu(layer, chosen, kept, new Online(chosen));
        Forget();
        Homes();
        ChangeSquads();
        Pauses();
        ChangeSettings();
        ChangeKeys();
        Remembers();
        Asks();
        Forget();
        layer.QueueFree();

        // The menu and the scenes before a match are drawn, with people in them who have not been seen before.
        // Without a screen the window has 64 points a side, and everybody would count as far away.
        var window = Game.GetWindow();
        (var little, window.Size) = (window.Size, new(1920, 1080));
        Game.Enter(Game.Stage.Menu);
        Game.Picture(0, 0);
        Check(Game.cast.People[Game.fixture.Captain(0)].Shown && !Game.cast.People[20].Shown && !Game.cast.People[1].Shown, "the captain of the player's club has the first page to himself");
        bool whole = !Game.cast.People[Game.fixture.Captain(0)].Far;
        Game.menu.Enter(Menu.Page.Setup);
        Game.Picture(0, 0);
        bool stands = Game.camera.Position.Y > 1 && Game.cast.People[Game.fixture.Captain(0)].Shown && !Game.cast.People[1].Shown;
        Game.Enter(Game.Stage.Intro);
        for (Game.StageTime = 0; Game.StageTime < Parade.Length - .1; Game.StageTime += .5)
        {
            Game.Picture(.5f, 0);
            stands &= Game.camera.Position.Y > 1;
        }
        Check(stands && Game.cast.People[24].Shown, "the menu and the opening scenes are drawn");

        // A match that fails ends in the menu with a word about it, and the next one can begin.
        Game.Enter(Game.Stage.Live);
        Game.Picture(0, 0);
        Check(whole && Game.cast.People.Take(Game.match.Players.Length).All(a => a.Far), "a man is drawn in full from close by, and as a light body from the stand");
        window.Size = little;
        Game.Pause("The controller has lost its connection");
        Check(Game.stage == Game.Stage.Paused && Game.menu.Notice != "", "a lost controller pauses the match and says why");
        Game.Recover(new InvalidOperationException("a test of what happens when the game fails"));
        Check(Game.Errors!.Seen.TryDequeue(out string? logged) && logged.Contains("a test of what happens") && Game.Errors.Seen.IsEmpty, "a failure is written to the log");
        Check(Game.stage == Game.Stage.Menu && Game.menu.Notice.Contains("went wrong"), "a failure leads back to the menu");
    }

    private void Homes()
    {
        bool started = false;
        menu.Start = () => started = true;
        menu.Open(Menu.Page.Home);
        Pad(JoyButton.A);
        Check(menu.Now == Menu.Page.Setup && menu.RowName == "Kick off" && !started, "the first page leads to the match");
        Pad(JoyButton.A);
        Check(started, "which begins with the second press");
        Press(Key.Up);
        Check(menu.RowName is "Home team" or "Away team", $"up from kick off lead the teams: {menu.RowName}");
        // Each choice with either of the two, and back again.
        (string Row, Menu.Page Page, string Way)[] tiles = [("Kick off", Menu.Page.Setup, ""), ("Play online", Menu.Page.Online, "R"), ("My team", Menu.Page.Squad, "RR"), ("Settings", Menu.Page.Settings, "RRR")];
        foreach (var (row, page, way) in tiles)
            foreach (bool pad in new[] { true, false })
            {
                menu.Open(Menu.Page.Home);
                // To the right from the first word, and no press more than that.
                foreach (char to in way) if (pad) Pad(to == 'D' ? JoyButton.DpadDown : to == 'L' ? JoyButton.DpadLeft : JoyButton.DpadRight); else Press(to == 'D' ? Key.Down : to == 'L' ? Key.Left : Key.Right);
                Check(menu.RowName == row, $"{way.Length} presses lead to {row}: {menu.RowName}");
                if (pad) Pad(JoyButton.A); else Press(Key.Enter);
                bool there = menu.Now == page;
                if (pad) Pad(JoyButton.B); else Press(Key.Escape);
                Check(there && menu.Now == Menu.Page.Home, $"{row} opens and closes with {(pad ? "a pad" : "the keyboard")}");
            }
        Check(menu.Rows == 4, "the first page offers a match, one online, the team and the settings");
        // The main pages lie side by side: once round with a pad, and back with the keyboard. A page further in is none of them.
        menu.Open(Menu.Page.Home);
        Menu.Page[] beside = [Menu.Page.Setup, Menu.Page.Online, Menu.Page.Squad, Menu.Page.Settings, Menu.Page.Home];
        bool round = true;
        foreach (var page in beside) { Pad(JoyButton.RightShoulder); round &= menu.Now == page; }
        Pad(JoyButton.LeftShoulder);
        round &= menu.Now == Menu.Page.Settings;
        Press(Key.Escape);
        foreach (var page in beside) { round &= menu.Now != page; Press(Key.Tab); round &= menu.Now == page; }
        Check(round, "one button leads from each main page to the next and round to the first");
        menu.Enter(Menu.Page.Settings);
        menu.Enter(Menu.Page.Keys);
        Press(Key.Tab);
        Check(menu.Now == Menu.Page.Keys, "but not away from a page further in");
        // The same over a match.
        menu.Open(Menu.Page.Pause);
        menu.Load(chosen, chosen.Kickoff(1));
        round = true;
        foreach (var page in new[] { Menu.Page.Squad, Menu.Page.Keys, Menu.Page.Settings, Menu.Page.Pause }) { Pad(JoyButton.RightShoulder); round &= menu.Now == page; }
        Check(round, "and over a match from the pause to the team, the keys, the settings and back");
        Sticks();
        // Whatever can be reached with a mouse can be reached with the arrows.
        foreach (var page in new[] { Menu.Page.Home, Menu.Page.Setup, Menu.Page.Online, Menu.Page.Squad, Menu.Page.Settings, Menu.Page.Keys, Menu.Page.Pause, Menu.Page.Result })
        {
            menu.Open(page);
            // The rows with the keys are there once the list beside them stands on the keyboard.
            void Whole() { if (page == Menu.Page.Keys) Point("Keyboard"); }
            Whole();
            string values = menu.Values;
            int rows = menu.Rows, tried = 0;
            var seen = new System.Collections.Generic.HashSet<int> { menu.Cursor };
            while (tried < seen.Count)
            {
                int from = seen.ElementAt(tried++);
                foreach (var key in new[] { Key.Up, Key.Down, Key.Left, Key.Right })
                {
                    Whole();
                    menu.Hover(from);
                    Press(key);
                    seen.Add(menu.Cursor);
                }
            }
            Check(seen.Count == rows, $"{page}: the arrows reach {seen.Count} of {rows} rows");
            Whole();
            Check(menu.Values == values && !menu.Picking, $"{page}: moving about changes nothing");
        }
        Values();
        Forget();
    }

    // Every value of every page is opened, moved, left as it was, and changed, with a pad alone.
    private void Values()
    {
        foreach (var page in new[] { Menu.Page.Setup, Menu.Page.Squad, Menu.Page.Settings })
        {
            menu.Open(page);
            for (int row = 0; row < menu.Rows; row++)
            {
                menu.Hover(row);
                if (menu.Row!.Pick is not { Count: > 2 } pick) continue;
                string name = menu.RowName;
                int value = pick.Now(), other = value > 0 ? value - 1 : 1;
                Pad(JoyButton.A);
                bool open = menu.Picking;
                Pad(value > 0 != pick.Level ? JoyButton.DpadUp : JoyButton.DpadDown);
                bool same = menu.RowName == name && menu.Picked == other;
                Pad(JoyButton.B);
                bool left = !menu.Picking && menu.Now == page && menu.Row!.Pick!.Now() == value;
                Pad(JoyButton.A);
                Pad(value > 0 != pick.Level ? JoyButton.DpadUp : JoyButton.DpadDown);
                Pad(JoyButton.A);
                bool set = menu.RowName == name && menu.Row!.Pick!.Now() == other;
                Pad(JoyButton.A);
                Pad(value > 0 != pick.Level ? JoyButton.DpadDown : JoyButton.DpadUp);
                Pad(JoyButton.A);
                Check(open && same && left && set && menu.Row!.Pick!.Now() == value, $"{page}, {name}: opens, can be left, changes and changes back: {open} {same} {left} {set}");
            }
        }
        menu.Open(Menu.Page.Home);
    }

    // The stick moves the cursor like the cross, and either goes on while it is held.
    private void Sticks()
    {
        void Lean(float y) { Input.ParseInputEvent(new InputEventJoypadMotion { Device = 0, Axis = JoyAxis.LeftY, AxisValue = y }); Input.FlushBufferedEvents(); }
        int Steps(float seconds)
        {
            int steps = 0, last = menu.Cursor;
            for (float t = 0; t < seconds; t += 1 / 60f)
            {
                var (way, stick) = Controls.Pointing(menu.Held);
                menu.Hold(way, stick, 1 / 60f);
                if (menu.Cursor != last) (steps, last) = (steps + 1, menu.Cursor);
            }
            return steps;
        }
        Controls.Pretended = [0];
        menu.Open(Menu.Page.Settings);
        Lean(1);
        int first = Steps(.05f), soon = Steps(.25f), on = Steps(.5f);
        Lean(0);
        int after = Steps(.5f);
        // A thumb that slips to the side on its way down does not leave the column.
        menu.Open(Menu.Page.Settings);
        float column = menu.Row!.Area.Position.X;
        void Slip(float x, float y) { Input.ParseInputEvent(new InputEventJoypadMotion { Device = 0, Axis = JoyAxis.LeftX, AxisValue = x }); Lean(y); }
        Slip(.1f, .8f);
        Steps(.1f);
        Slip(.75f, .7f);
        Steps(.1f);
        Check(menu.Row!.Area.Position.X == column, "a stick that is not quite straight stays in its column");
        Slip(0, 0);
        Steps(.1f);
        Check(first == 1 && soon == 0 && on is >= 3 and <= 6 && after == 0, $"the stick moves the cursor once, then again and again: {first}, {soon}, {on}, and {after} once it is let go");
        // The first step of the cross is a press like any other.
        int gone = 0, stood = menu.Cursor;
        for (float t = 0; t < .9f; t += 1 / 60f)
        {
            menu.Hold(JoyButton.DpadDown, false, 1 / 60f);
            if (menu.Cursor != stood) (gone, stood) = (gone + 1, menu.Cursor);
        }
        Check(gone is >= 3 and <= 7, $"and so does the cross while it is held: {gone}");
        menu.Hold(JoyButton.Invalid, false, 0);
        Controls.Pretended = null;
        menu.Open(Menu.Page.Home);
    }

    // Once with a pad and once with the keyboard: two players change places, and a role changes.
    private void ChangeSquads()
    {
        foreach (bool pad in new[] { true, false })
        {
            void Choose() { if (pad) Pad(JoyButton.A); else Press(Key.Enter); }
            menu.Open(Menu.Page.Setup);
            Point(pad ? "Home team" : "Away team");
            int side = pad ? 0 : 1;
            var (before, by) = (chosen.Teams[side], pad ? "a pad" : "the keyboard");
            Choose();
            Check(menu.Now == Menu.Page.Squad, $"the team opens with {by}");
            Point("Place 9");
            Choose();
            Point("Place 10");
            Choose();
            var after = chosen.Teams[side];
            Check(after.Players[8] == before.Players[9] && after.Players[9] == before.Players[8], $"two players change places with {by}");
            var role = after.Roles[9];
            if (pad) Pad(JoyButton.X); else Press(Key.R);
            Check(chosen.Teams[side].Roles[9] != role, $"a role changes with {by}");
            // Somebody of the bench for one of the eleven, and nobody but a goalkeeper for the goalkeeper.
            Point("Place 4");
            Choose();
            Point("Bench 2");
            Choose();
            Check(chosen.Teams[side].Players[3].Number == 13 && chosen.Teams[side].Official, $"a substitute takes a place with {by}");
            Point("Bench 3");
            Choose();
            Point("Place 1");
            Choose();
            Check(chosen.Teams[side].Players[0].Keeper && menu.Notice.Contains("goalkeeper"), "a field player is not put in goal");
            Point("Formation");
            Next(pad);
            Check(chosen.Teams[side].Shape != after.Shape && chosen.Teams[side].Official, $"another formation with {by}, with the same men");
            Point("Plan");
            var plan = chosen.Teams[side].Plan;
            Next(pad);
            Check(chosen.Teams[side].Plan != plan, $"another plan with {by}");
            int rating = chosen.Teams[side].Rating;
            Point("Best eleven");
            Choose();
            Check(chosen.Teams[side].Rating >= rating && chosen.Teams[side].Official, "the best eleven is at least as good as any other");
            Point("Usual line-up");
            Choose();
            Check(chosen.Teams[side].Equals(Lineup.Of(chosen.Teams[side].Club)), "and the usual one comes back");
            if (pad) Pad(JoyButton.B); else Press(Key.Escape);
            Check(menu.Now == Menu.Page.Setup, $"and back with {by}");
        }
    }

    private void Pauses()
    {
        bool resumed = false;
        menu.Resume = () => resumed = true;
        menu.Open(Menu.Page.Pause);
        Point("Settings");
        Pad(JoyButton.A);
        Check(menu.Now == Menu.Page.Settings, "settings open from pause");
        Pad(JoyButton.B);
        Check(menu.Now == Menu.Page.Pause && !resumed, "B goes back one page");
        Pad(JoyButton.B);
        Check(resumed && !Saved(), "B resumes from pause, and looking around saves nothing");
    }

    // During a match the page for the team gives orders, which the match obeys once it goes on, and shows at once what they will come to.
    private void Orders()
    {
        GD.Print("Orders");
        foreach (bool pad in new[] { true, false })
        {
            Game.fixture.Send(0, Lineup.Of(0));
            Game.Prepare(4);
            Game.Enter(Game.Stage.Live);
            var m = Game.match;
            var menu = Game.menu;
            void Go(string row) { for (int i = 0; i == 0 || menu.RowName != row; i++) menu.Hover(i); }
            void Choose(string row) { Go(row); if (pad) menu.Input(Key.None, JoyButton.A); else menu.Input(Key.Enter, JoyButton.Invalid); }
            void Right(string row) { Choose(row); if (pad) menu.Input(Key.None, JoyButton.DpadDown); else menu.Input(Key.Down, JoyButton.Invalid); if (pad) menu.Input(Key.None, JoyButton.A); else menu.Input(Key.Enter, JoyButton.Invalid); }
            while (m.State != Phase.Play || m.Tick < 700) Game.Step(new Command(), null);
            Game.Enter(Game.Stage.Paused);
            Choose("Team and tactics");
            Check(menu.Now == Menu.Page.Squad, "the team is one step away from the pause page");
            var (shape, bold) = (m.Formation(0), m.Mentality(0));
            Right("Formation");
            Right("Mentality");
            Right("Plan");
            var plan = m.Strategy(0);
            Choose("Place 10");
            Choose("Place 9");
            Choose("Place 8");
            Choose("Bench 4");
            int comes = m.Lineup(0).Bench[3].Number;
            Check(m.Formation(0) == shape && menu.Notice.Contains("comes on"), $"nothing changes while the match stands still: {menu.Notice}");
            menu.GoBack();
            menu.GoBack();
            Check(Game.stage == Game.Stage.Live, "and two steps lead back to it");
            for (int i = 0; i < 12; i++) Game.Step(new Command(), null);
            Check(m.Formation(0) != shape && m.Mentality(0) == bold + 1 && m.Strategy(0) != plan && m.Waiting(0).Length == 1, $"then the side plays {m.Formation(0)}, bolder and by another plan, and one waits to come on");
            for (int i = 0; i < 120 * 400 && m.ChangesMade(0) == 0; i++)
            {
                Game.Step(new Command(), null);
                if (i % 60 == 0) Game.Picture(1 / 60f, 0);
            }
            Game.Picture(1 / 60f, 0);
            int man = Array.FindIndex(m.Players, 0, 11, p => p.Who.Number == comes);
            Check(m.ChangesMade(0) == 1 && man >= 0 && Game.playing.Number(man) == comes, "he comes on when the ball is out of play, with his own number and name");
        }
        Game.fixture.Send(0, Lineup.Of(0));
        Game.Enter(Game.Stage.Menu);
    }

    private void ChangeSettings()
    {
        menu.Open(Menu.Page.Settings);
        Check(kept.Groups.SelectMany(g => g.Settings).All(s => s.Help != ""), "every setting is explained");
        Point("Camera shake");
        Pad(JoyButton.A);
        var fresh = new Settings(first, second) { Path = Kept };
        fresh.Load();
        Check(!kept.Shake.On && !fresh.Shake.On, "the shake of the camera can be turned off, and stays off");
        Forget();
        Point("Crowd");
        kept.Crowd.Value = 10;
        Pad(JoyButton.A);
        Pad(JoyButton.DpadRight);
        Check(menu.RowName == "Crowd" && menu.Picking && !Saved(), "a level at its limit saves nothing");
        Pad(JoyButton.DpadLeft);
        Pad(JoyButton.A);
        Check(Mathf.IsEqualApprox(kept.Crowd.Share, .9f) && Saved(), "a changed level is saved");
        Point("Restore defaults");
        Pad(JoyButton.A);
        fresh.Load();
        Check(kept.Shake.On && kept.Crowd.Value == 8 && fresh.Shake.On && fresh.Crowd.Value == 8, "everything can be put back to its beginning");
        Point("Credits and licences");
        Pad(JoyButton.A);
        Check(menu.Now == Menu.Page.Credits, "the credits open from the settings");
        Pad(JoyButton.B);
        Check(menu.Now == Menu.Page.Settings, "and lead back to them");
        Forget();
    }

    private void ChangeKeys()
    {
        Point("Controls");
        Pad(JoyButton.A);
        Check(menu.Now == Menu.Page.Keys, "the keys have a page of their own");
        Point("Shoot / standing tackle");
        Pad(JoyButton.A);
        Press(Key.K);
        Check(menu.Listening && menu.Notice.Contains("player 1, pass") && !Saved(), $"a key in use is refused: {menu.Notice}");
        Press(Key.Kp6);
        Check(menu.Listening && menu.Notice.Contains("player 2, shoot"), $"also one of the other side: {menu.Notice}");
        Press(Key.Escape);
        Check(!menu.Listening && menu.Now == Menu.Page.Keys, "Escape only cancels the rebinding");
        Pad(JoyButton.A);
        Press(Key.V);
        Check(first.Bindings[(int)Button.Shoot] == Key.V && Saved(), "a free key is bound and saved");
        var (freshHome, freshAway) = (new Controls(false), new Controls(true));
        new Settings(freshHome, freshAway) { Path = Kept }.Load();
        Check(freshHome.Bindings.SequenceEqual(first.Bindings) && freshAway.Bindings.SequenceEqual(second.Bindings), "keys load again");
        string Hint(string button, Controls who) => Prompts.Of(button, who).Replace($"{Prompts.Typed}", "");
        Check(Hint("LB+B", first) == "U+V" && Hint("L", first) == "WASD" && Hint("L", second) == "Arrows", $"hints name the keys that are in use: {Hint("LB+B", first)}, {Hint("L", first)}, {Hint("LT / RT", second)}");
        Forget();
    }

    // The chosen match comes back the next time, and a damaged file does no harm.
    private void Remembers()
    {
        var match = new Fixture { TwoPlayers = true, Half = 3, Level = 0, Hour = 1 };
        // A club that does not play today was changed before.
        var before = Lineup.Of(1).Swap(2, 5);
        match.Send(0, before);
        kept.Remember(match);
        var team = Lineup.Of(2, Shape.ThreeFiveTwo).Swap(3, 9).Swap(1, 9);
        match.Send(0, team.With(9, Roles.Of(Positions.Line(team.Position(9)))[^1]));
        match.Send(1, Lineup.Of(3));
        Check(match.Known(1) == before, "another club, and the one before is still as it was changed");
        kept.Remember(match);
        var (recalled, fresh) = (new Fixture(), new Settings(first, second) { Path = Kept });
        fresh.Load();
        fresh.Recall(recalled);
        Check(recalled.Teams[0].Equals(match.Teams[0]) && recalled.Teams[1].Equals(match.Teams[1]) && recalled.Known(1).Equals(before) && (recalled.TwoPlayers, recalled.Half, recalled.Level, recalled.Hour) == (true, 3, 0, 1),
            "the kind of match and the line-up of every club are remembered");
        using (var damaged = FileAccess.Open(Kept, FileAccess.ModeFlags.Write))
            damaged.StoreString("[game]\nquality=77\nhelp=-3\ncrowd=9.0\n[match]\nhalf=\"x\"\nlevel=99\nhome=12\n[HBR]\nshape=-1\nplayers=PackedInt32Array(40, 3, 3)\nroles=PackedInt32Array(-1, 500)\n");
        fresh = new Settings(first, second) { Path = Kept };
        fresh.Load();
        fresh.Recall(recalled = new Fixture());
        Check(fresh.Quality.Value >= 0 && fresh.Quality.Value < Settings.Qualities.Length && fresh.Assist.Value == 0 && fresh.Crowd.Share == 1 && recalled.Teams[0].Club == 0 && recalled.Level == 2 && recalled.Half is >= 0 and < 4, "a damaged settings file does no harm");
        // Godot would build what these lines describe, and run it.
        using (var foreign = FileAccess.Open(Kept, FileAccess.ModeFlags.Write))
            foreign.StoreString("[match]\nlevel=1\naway=Object(Node,\"name\":\"x\")\nhome=Resource(\"res://project.godot\")\ntwo=true ; Object(Node)\nhour=[Object(Node,\n\"name\":\"y\")]\n[video]\nvsync=true\n[ATL]\nshape=1\n");
        fresh = new Settings(first, second) { Path = Kept };
        fresh.Load();
        fresh.Recall(recalled = new Fixture());
        fresh.Save();
        string left = FileAccess.GetFileAsString(Kept);
        Check(recalled.Level == 1 && !left.Contains("Object") && !left.Contains("Resource"), "from the settings of somebody else only what belongs there is read");
        using (var endless = FileAccess.Open(Kept, FileAccess.ModeFlags.Write)) endless.StoreString("[match]\nlevel=1\n" + new string('\n', 1 << 17));
        fresh = new Settings(first, second) { Path = Kept };
        fresh.Load();
        fresh.Recall(recalled = new Fixture());
        Check(recalled.Level == 2, "and nothing at all of a file that is far too long");
        // The help with passes as 0.5.0 saved it: assisted, semi and manual. Once saved anew the old line is gone and does not count again.
        var carried = new string[3];
        for (int old = 0; old < 3; old++)
        {
            using (var written = FileAccess.Open(Kept, FileAccess.ModeFlags.Write)) written.StoreString($"[game]\nassist={old}\n");
            (fresh = new Settings(first, second) { Path = Kept }).Load();
            carried[old] = fresh.Assist.Text;
            fresh.Assist.Value = 1 - fresh.Assist.Value;
            fresh.Save();
            (fresh = new Settings(first, second) { Path = Kept }).Load();
            carried[old] += " " + fresh.Assist.Text;
        }
        Check(carried is ["On Off", "On Off", "Off On"], $"the help with passes comes along from 0.5.0, and what is chosen now stays: {string.Join(", ", carried)}");
        Forget();
    }

    private void Asks()
    {
        bool closed = false, left = false;
        (menu.Close, menu.Quit) = (() => closed = true, () => left = true);
        menu.Open(Menu.Page.Home);
        Pad(JoyButton.B);
        Check(!closed && menu.Now == Menu.Page.Ask && menu.RowName == "Stay", "the game asks before it closes, and the first answer is to stay");
        Pad(JoyButton.A);
        Check(!closed && menu.Now == Menu.Page.Home, "staying leads back");
        Press(Key.Escape);
        Point("Quit the game");
        Press(Key.Enter);
        Check(closed, "the game can be left from its menu");
        menu.Open(Menu.Page.Pause);
        Point("Leave match");
        Press(Key.Enter);
        Press(Key.Escape);
        Check(!left && menu.Now == Menu.Page.Pause, "a match is not left by accident");
        Point("Leave match");
        Press(Key.Enter);
        Point("Leave");
        Press(Key.Enter);
        Check(left, "but it can be left");
    }

    // Text can be read, and teams, marks and signs can be told apart, whatever colours somebody sees.
    private void Colours()
    {
        static Color Grey(float light) => new(light, light, light);
        GD.Print("Colours");
        (string Name, Color Ink, Color On)[] texts =
        [
            ("text on the page", Palette.Ink, Palette.Paper), ("quiet text on the page", Palette.Quiet, Palette.Paper), ("text on a tile", Palette.Ink, Palette.Tile), ("quiet text on a tile", Palette.Quiet, Palette.Tile),
            ("text on the chosen tile", Palette.Ink, Palette.Lifted), ("quiet text on the chosen tile", Palette.Quiet, Palette.Lifted), ("the chosen row", Colors.White, Palette.Grass), ("text on a pitch", Colors.White, Palette.Turf), ("quiet text on glass over black", Palette.Quiet, Grey(Palette.Pane)), ("text on dark glass over white", Palette.White, Grey(1 - Palette.Page)), ("soft text on it", Grey(1 - Palette.Page).Lerp(Palette.White, Palette.Soft.A), Grey(1 - Palette.Page)), ("text on a sign", Palette.Ink, Palette.Rail),
            ("what is good on the page", Palette.Good, Palette.Paper), ("what is good on a tile", Palette.Good, Palette.Tile), ("what is good on the chosen tile", Palette.Good, Palette.Lifted),
            ("a notice", Palette.Paper, Palette.Amber), ("a warning on the page", Palette.Amber, Palette.Paper), ("a warning on a tile", Palette.Amber, Palette.Tile), ("a warning on the chosen tile", Palette.Amber, Palette.Lifted), ("a position on a white sign", Palette.Paper, Palette.Ink)
        ];
        foreach (var (name, ink, on) in texts) Check(Palette.Contrast(ink, on) >= 4.5f, $"{name}: contrast {Palette.Contrast(ink, on):F1}");
        Check(Palette.Apart(Palette.Ink, Palette.Amber) >= .2f && Palette.Apart(Palette.Ink, Palette.Good) >= .2f, $"good and bad are {Palette.Apart(Palette.Ink, Palette.Good):F2} and {Palette.Apart(Palette.Ink, Palette.Amber):F2} from what is neither");
        Check(Palette.Apart(Palette.Tile, Palette.Grass) >= .2f && Palette.Apart(Palette.Lifted, Palette.Grass) >= .2f, $"what is chosen is {Palette.Apart(Palette.Lifted, Palette.Grass):F2} from its tile");
        Check(Palette.Apart(Palette.Yellow, Palette.Red) >= .2f, $"the two cards are {Palette.Apart(Palette.Yellow, Palette.Red):F2} apart");
        Check(Palette.Apart(Palette.Markers[0], Palette.Markers[1]) >= Club.Alike, $"the markers of two players are {Palette.Apart(Palette.Markers[0], Palette.Markers[1]):F2} apart");
        // The first page and the match: on the night, on lime, and in the light of every club, both as strong as on a page and as strong as on a card.
        Color Dimmed(Color on) => on.Lerp(Colors.White, Palette.Dim.A);
        foreach (var (name, ink, on) in new[] { ("white on the night", Colors.White, Palette.Night), ("dim type on the night", Dimmed(Palette.Night), Palette.Night), ("the main button", Palette.Night, Palette.Lime), ("the main button when pressed", Palette.Night, Palette.Pressed),
            ("a chosen card", Palette.Night, Palette.White), ("a warning on the night", Palette.Alert, Palette.Night), ("what is good on the night", Palette.Plus, Palette.Night) })
            Check(Palette.Contrast(ink, on) >= 4.5f, $"{name}: contrast {Palette.Contrast(ink, on):F1}");
        foreach (var club in Club.All)
        {
            var (page, card) = (Palette.Glow(club.Light, .1f), Palette.Glow(club.Light));
            Check(Palette.Contrast(Colors.White, page) >= 4.5f && Palette.Contrast(Dimmed(card), card) >= 4.5f, $"in the light of {club.Name}: white {Palette.Contrast(Colors.White, page):F1} on a page, dim type {Palette.Contrast(Dimmed(card), card):F1} on a card");
        }
        Check(Palette.Apart(Palette.Plus, Palette.Alert) >= .15f, $"good and bad on the night are {Palette.Apart(Palette.Plus, Palette.Alert):F2} apart");
        foreach (var club in Club.All) Check(Palette.Contrast(club.Print, club.Shirt) >= 4.5f, $"the name of {club.Name} on its shirt: contrast {Palette.Contrast(club.Print, club.Shirt):F1}");
        for (int home = 0; home < Club.All.Length; home++)
            for (int away = 0; away < Club.All.Length; away++)
            {
                var match = new Fixture();
                (match.Teams[0], match.Teams[1]) = (Lineup.Of(home), Lineup.Of(away));
                Color a = match.Club(0).Shirt, b = match.Club(1).Shirt;
                float teams = Palette.Apart(a, b), keepers = 1;
                for (int side = 0; side < 2; side++)
                    foreach (var other in new[] { a, b, Club.Official }) keepers = Mathf.Min(keepers, Palette.Apart(match.Keeper(side), other));
                Check(teams >= Club.Alike && keepers >= .1f, $"{match.Club(0).Name} against {match.Club(1).Name}: shirts {teams:F2} apart, goalkeepers {keepers:F2} from everybody else");
            }
    }
}
