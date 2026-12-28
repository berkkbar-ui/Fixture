using Godot;
using System;
using System.Linq;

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
    private bool automatic;

    // choice: one of Names. most: the largest share at the chosen quality.
    public void Set(int choice, float most)
    {
        automatic = choice == 0 && !Settings.Tested;
        best = Array.FindIndex(Steps, s => s <= most);
        if (automatic) step = Math.Max(step, best);
        Show(automatic ? Steps[step] : choice == 0 ? most : Fixed[choice]);
        if (automatic) RenderingServer.ViewportSetMeasureRenderTime(view.GetViewportRid(), true);
    }

    private void Show(float share)
    {
        view.Scaling3DMode = share < 1 ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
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
        times[count++] = card > 0 ? card : dt * 1000;
        if (count < Seen) return;
        count = 0;
        Array.Sort(times);
        float usual = times[Seen / 2];
        // Some of the work does not get less with fewer points, so a step down may go further than needed. The way back up finds that out.
        if (usual > (card > 0 ? Limit : 1000 / 45f) && step < Steps.Length - 1)
        {
            while (step < Steps.Length - 1 && usual * Share(Steps[++step]) / Share(view.Scaling3DScale) > Limit) { }
            barred = Patience;
            Show(Steps[step]);
        }
        else if (card > 0 && step > best && barred <= 0 && usual * Share(Steps[step - 1]) / Share(Steps[step]) < Room) Show(Steps[--step]);
    }

    private static float Share(float side) => side * side;
}
