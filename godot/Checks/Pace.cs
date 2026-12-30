using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// --pace=SECONDS: how evenly a match runs on this machine in the normal game loop, without waiting for the screen. Ten seconds go by first, in which shaders compile.
//   --quality, --size, --hour, --seed and --clubs as for --stills
internal sealed class Pace : Checks
{
    private const double Warm = 10;
    private readonly double seconds;
    private readonly List<double> frames = [], graphics = [], processor = [];
    private readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    private double last;
    private bool done;

    public Pace(Game game, string seconds) : base(game)
    {
        this.seconds = seconds == "" ? 20 : double.Parse(seconds, System.Globalization.CultureInfo.InvariantCulture);
        Stills.Choose(game, "1920x1080");
        game.Prepare();
        game.Enter(Game.Stage.Live);
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        RenderingServer.ViewportSetMeasureRenderTime(game.GetViewport().GetViewportRid(), true);
    }

    public override void Frame()
    {
        double now = clock.Elapsed.TotalMilliseconds, frame = now - last;
        last = now;
        if (now < Warm * 1000 || done) return;
        frames.Add(frame);
        var view = Game.GetViewport();
        graphics.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(view.GetViewportRid()));
        processor.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(view.GetViewportRid()) + RenderingServer.GetFrameSetupTimeCpu());
        if (now < (Warm + seconds) * 1000) return;
        done = true;
        double[] sorted = [.. frames.Order()];
        double At(double share) => sorted[Math.Min(sorted.Length - 1, (int)(sorted.Length * share))];
        // The mean of the slowest hundredth, as frame rate.
        double low = 1000 / sorted.Skip(sorted.Length * 99 / 100).Average();
        GD.Print($"{RenderingServer.GetVideoAdapterName()}, {view.GetWindow().Size.X}x{view.GetWindow().Size.Y} at {view.Scaling3DScale:P0}, {Settings.Qualities[Game.settings.Quality.Value]}, hour {Game.fixture.Hour}: "
            + $"{sorted.Length} pictures, mean {frames.Average():F2} ms ({1000 / frames.Average():F0} a second), median {At(.5):F2}, 99 % {At(.99):F2}, slowest {sorted[^1]:F1} ms, 1 % low {low:F0} a second, "
            + $"graphics card {graphics.Average():F2} ms, the engine's drawing on the processor {processor.Average():F2} ms, {frames.Count(f => f > 16.7) * 100.0 / frames.Count:F1} % over 16.7 ms, "
            + $"video memory {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1e6:F0} MB");
        Finish(true);
    }
}