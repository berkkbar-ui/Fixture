using Godot;
using System;

// How the picture is kept smooth on a graphics card that is not strong enough. There is none here, so its times are invented.
internal sealed partial class Scenarios
{
    // What a picture takes: at full size and High quality, for all but one in eight and for that one, in ms. Fewer points take less, but not all of it goes away.
    private void Adaptive()
    {
        GD.Print("The picture keeps up with the graphics card");
        var view = Game.GetViewport();
        // Two minutes at 60 a second, beginning at High. Returns the quality and the share of points in the end, how many changes there were, and how many pictures of the last minute came late.
        (int Quality, float Share, int Changes, float Late) Play(float usual, float slow, bool card = true)
        {
            var dice = new Random(3);
            var points = new Resolution(view);
            points.Force();
            int quality = 2, changes = 0, late = 0;
            void Set() => points.Set(0, quality == 0 ? .77f : 1, quality);
            points.Struggling += () => { if (quality > 0) { quality--; Set(); } };
            Set();
            for (int i = 0; i < 7200; i++)
            {
                float share = view.Scaling3DScale, ms = (i % 8 == dice.Next(8) ? slow : usual) * new[] { .42f, .67f, 1 }[quality] * (.2f + .8f * share * share);
                if (i >= 3600 && ms > 16.7f) late++;
                points.Take(ms, card);
                if (view.Scaling3DScale != share) changes++;
            }
            return (quality, view.Scaling3DScale, changes, late / 3600f);
        }
        void Say(string what, (int Quality, float Share, int Changes, float Late) r, bool ok) => Check(ok, $"{what}: {Settings.Qualities[r.Quality]} at {r.Share:P0} after {r.Changes} changes, {r.Late:P1} of the pictures late");
        var fast = Play(6, 8);
        Say("a fast card stays as it is", fast, fast is { Quality: 2, Share: 1, Changes: 0 });
        // The RTX 2060 in PROGRESS.md: 73 a second on average, and one picture in nine over 16.7 ms.
        var night = Play(13, 19);
        Say("a card that is slow now and then draws fewer points and keeps its quality", night, night is { Quality: 2, Share: < 1 and >= .7f, Late: < .01f });
        var weak = Play(50, 60);
        Say("a weak one gives up detail and not only points", weak, weak is { Quality: < 2, Late: < .01f });
        var screen = Play(33, 34, false);
        Say("a slow screen without a clock in the driver does not cost quality", screen, screen.Quality == 2);
        // Medium has as many points as High, so it is the quality and not their number that begins anew.
        var next = new Resolution(view);
        next.Force();
        next.Set(0, 1, 2);
        for (int i = 0; i < 400; i++) next.Take(90, true);
        float floor = view.Scaling3DScale;
        next.Set(0, 1, 2);
        bool kept = view.Scaling3DScale == floor;
        next.Set(0, 1, 1);
        Check(floor == .5f && kept && view.Scaling3DScale == 1, "another quality begins with all points, and another setting changes nothing");
        view.Scaling3DScale = 1;
        // And in the game itself: a word on the picture, and never below Low.
        Game.settings.Path = Kept;
        Game.Enter(Game.Stage.Live);
        for (int i = 0; i < 4; i++) Game.Strained();
        Check(Game.settings.Quality.Value == 0, "the game goes down to Low and no further");
        Game.Enter(Game.Stage.Menu);
        Game.settings.Restore();
        Game.Apply();
        Forget();
    }
}
