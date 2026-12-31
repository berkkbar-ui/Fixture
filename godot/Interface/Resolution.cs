using Godot;
using System;

// How many points the stadium is drawn with, as a share of the screen's height. Automatic draws fewer as long as the graphics card cannot keep up, and more again
// when it has time to spare. Menus and match display always have the full sharpness of the screen.
internal sealed class Resolution(Viewport view)
{
    // The first one is found out while playing.
    public static readonly string[] Names = ["Automatic", "100 %", "85 %", "70 %", "50 %"];
    private static readonly float[] Fixed = [1, 1, .85f, .7f, .5f], Steps = [1, .85f, .77f, .67f, .59f, .5f];
    // What a picture may take, in ms: 60 a second need 16.7, and whoever is above the second number has to give up a step. Below the first one, worked out for the next
    // larger step, there is room for it. The gap between them keeps it from going back and forth.
    private const float Room = 11.5f, Limit = 15;
    // Pictures that are looked at before a change, seconds of rest after one, because the engine builds everything anew, and how long a step is left alone that failed.
    private const int Seen = 40;
    private const float Rest = 1.5f, Patience = 45;
    private readonly float[] times = new float[Seen];
    private int count, step, best;
    private float rest, barred;
    private int judged = -1;
    private bool automatic, forced;

    // A check looks at how this decides, and nothing else about it: everything else that is tried out has the same picture every time, automatic or not.
    internal void Force() => forced = true;

    // choice: one of Names. most: the largest share at the chosen quality.
    public void Set(int choice, float most, int quality)
    {
        automatic = choice == 0 && (forced || !Settings.Tested);
        best = Array.FindIndex(Steps, s => s <= most);
        // Another quality is judged from the top again, and not by what the one before it could not do. Any other setting leaves the step alone.
        if (automatic) step = quality != judged ? best : Math.Max(step, best);
        if (quality != judged) barred = 0;
        (judged, struggles) = (quality, 0);
        Show(automatic ? Steps[step] : choice == 0 ? most : Fixed[choice]);
        if (automatic) RenderingServer.ViewportSetMeasureRenderTime(view.GetViewportRid(), true);
    }

    private void Show(float share)
    {
        view.Scaling3DMode = share < 1 && !Shaders.Simple ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
        // Fewer points are drawn up to the size of the screen as crisply as the filter can: a quarter more contrast at the edges than usual, at no cost.
        view.FsrSharpness = 0;
        view.Scaling3DScale = share;
        (count, rest) = (0, Rest);
    }

    // After every picture. dt: seconds since the last one.
    public void Watch(float dt)
    {
        if (!automatic) return;
        (rest, barred) = (rest - dt, barred - dt);
        if (rest > 0) return;
        // Not every driver says how long the card took. Then the time between two pictures has to do. It never shows that there is time to spare, because pictures wait for the screen.
        float card = (float)RenderingServer.ViewportGetMeasuredRenderTimeGpu(view.GetViewportRid());
        Take(card > 0 ? card : dt * 1000, card > 0);
    }

    // How long a picture took, in ms, and whether that is the graphics card's own time.
    internal void Take(float ms, bool card)
    {
        times[count++] = ms;
        if (count < Seen) return;
        count = 0;
        Array.Sort(times);
        // The middle one hides a card that is slow now and then: on an RTX 2060 it was 13.7 ms while one picture in nine came too late. So a step down goes by the slowest in seven.
        float slow = times[Seen * 85 / 100], usual = times[Seen / 2], limit = card ? Limit : 1000 / 45f;
        if (slow > limit && step < Steps.Length - 1)
        {
            // Some of the work does not get less with fewer points, so a step down may go further than needed. The way back up finds that out.
            while (step < Steps.Length - 1 && slow * Share(Steps[++step]) / Share(view.Scaling3DScale) > Limit) { }
            (barred, struggles) = (Patience, 0);
            Show(Steps[step]);
        }
        // As small as it gets and still too slow: only less detail helps. The time between two pictures does not prove that, for a screen with 30 a second looks the same.
        else if (slow > limit && card) { if (++struggles >= Enough) { (struggles, barred) = (0, Patience); Struggling?.Invoke(); } }
        else if (card && step > best && barred <= 0 && usual * Share(Steps[step - 1]) / Share(Steps[step]) < Room) { Show(Steps[--step]); struggles = 0; }
        else struggles = 0;
    }

    // How many times in a row the smallest picture has to be too slow before Struggling says so.
    private const int Enough = 3;
    private int struggles;
    // The picture has been as small as it goes for a while, and is still not fast enough.
    public event Action? Struggling;

    private static float Share(float side) => side * side;
}
