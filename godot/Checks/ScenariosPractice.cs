using FootballSim;
using Godot;
using System.Linq;

internal sealed partial class Scenarios
{
    // From the first page onto the practice pitch and back, with the keys that somebody would press.
    private void Drills()
    {
        GD.Print("Practice");
        Game.settings.Path = Kept;
        Game.Enter(Game.Stage.Menu);
        Go("Practice");
        Hit(Key.Enter);
        m = Game.match;
        Check(Game.stage == Game.Stage.Live && m.Practice && m.Carrier == 9, "one press on the first page leads to a ball");
        Game.Picture(0, 0);
        var goal = new Vector3(m.Direction(0) * MathGame.End, 1.2f, 0);
        Check(Game.camera.IsPositionInFrustum(goal + Vector3.Back * 3.66f)
            && Game.camera.IsPositionInFrustum(goal - Vector3.Back * 3.66f)
            && Game.camera.IsPositionInFrustum(Game.cast.People[11].Position), "both posts and the keeper are visible at reset");
        // Bodies and the camera follow, also when everybody suddenly stands somewhere else.
        float worst = 0;
        int lost = 0, balls = 0, laid = m.Laid, far = 0;
        for (int i = 0; i < 120 * 40; i++)
        {
            Hold(Game.home, (i / 90 % 5) switch { 0 => [Button.Right, Button.Sprint], 1 => [Button.Up, Button.Right], 2 => i % 90 < 20 ? [Button.Right, Button.Shoot] : [], 3 => i % 90 < 8 ? [Button.TacticDown] : [Button.Down], _ => i % 90 < 10 ? [Button.Up, Button.Pass] : [] });
            Game.Step(Game.home.Read(false, m, Game.director.Steer), null);
            if (m.Laid != laid) (laid, balls) = (m.Laid, balls + 1);
            if (i % 2 != 0) continue;
            Game.Picture(1 / 60f, 0);
            foreach (var p in m.Players.Where(p => !p.SentOff))
            {
                var man = Game.cast.People[p.Id];
                if (man.Lost) lost++;
                for (int f = 0; f < 2; f++) worst = Mathf.Max(worst, man.AnkleAt(f).DistanceTo(man.Place(Bone.Thigh(f))));
            }
            // The ball is in the picture, whatever happens.
            var ball = new Vector3(m.Ball.P.X, m.Ball.H, -m.Ball.P.Y);
            if (m.State == Phase.Play && m.Tick - m.Laid > 30 && Mathf.Abs(m.Ball.P.X) < MathGame.End && !Game.camera.IsPositionInFrustum(ball)) far++;
        }
        Hold(Game.home);
        Check(balls >= 10, $"{balls} balls in 40 seconds, most of them asked for");
        Check(worst < 1.1f && lost == 0, $"nobody is torn apart when another ball comes ({worst:F2} m from hip to ankle at most, {lost} lost)");
        Check(far == 0, $"the camera keeps the ball ({far} pictures without it)");
        Check(!Game.cast.People.Take(22).Where((_, i) => m.Players[i].SentOff).Any(a => a.Shown), "nobody else stands about");
        foreach (var action in new[] { PracticeAction.Next, PracticeAction.Next, PracticeAction.Next, PracticeAction.Pressure })
        {
            Game.Step(new Command { Practice = action }, null);
            Game.Picture(0, 0);
            Check(Game.camera.IsPositionInFrustum(goal + Vector3.Back * 3.66f)
                && Game.camera.IsPositionInFrustum(goal - Vector3.Back * 3.66f)
                && Game.camera.IsPositionInFrustum(Game.cast.People[11].Position), $"{m.Lesson} includes the goal and keeper");
        }
        Check(Game.cast.People[13].Shown && Game.camera.IsPositionInFrustum(Game.cast.People[13].Position),
            "the defender is in view from the first picture with pressure");
        Game.Pause();
        Check(Game.menu.RowName == "Resume" && !Game.menu.Values.Contains("Team and tactics"), "a pause has only what makes sense here");
        for (int i = 0; i < 4; i++) { Hit(Key.Tab); Check(Game.menu.Now != Menu.Page.Squad, $"{Game.menu.Now} beside it"); }
        Game.menu.Open(Menu.Page.Pause);
        Go("Leave practice");
        Hit(Key.Enter);
        Check(Game.stage == Game.Stage.Menu && !Game.match.Practice, "and one press leads back to the match that comes next");
        Forget();
    }
}
