using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// --pace=SECONDS: plays a match between computers as it is played on a screen, without waiting for the screen, and says how long every picture took. Cost looks at one moment over and
// over; this sees what somebody at the screen sees: the pictures that come late. Say what else the machine was doing when a figure is passed on.
internal sealed class Pace : Checks
{
    private readonly float seconds;
    private readonly List<double> pictures = [], graphics = [], processor = [];
    private readonly System.Diagnostics.Stopwatch clock = new();
    private double run;

    public Pace(Game game, string length) : base(game)
    {
        seconds = float.Parse(length, System.Globalization.CultureInfo.InvariantCulture);
        Stills.Choose(game);
        game.Prepare(5);
        game.Enter(Game.Stage.Live);
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        RenderingServer.ViewportSetMeasureRenderTime(game.GetViewport().GetViewportRid(), true);
    }

    public override void Frame()
    {
        double took = clock.Elapsed.TotalMilliseconds;
        clock.Restart();
        run += took / 1000;
        // The first ten seconds the engine still compiles what it draws with.
        if (run < 10) return;
        pictures.Add(took);
        var view = Game.GetViewport().GetViewportRid();
        graphics.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(view));
        processor.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(view) + RenderingServer.GetFrameSetupTimeCpu());
        if (run < 10 + seconds) return;
        double At(List<double> some, double share) => some.Order().ElementAt(Math.Min(some.Count - 1, (int)(some.Count * share)));
        // The mean of the slowest hundredth, as pictures a second.
        double lows = 1000 / pictures.OrderDescending().Take(Math.Max(1, pictures.Count / 100)).Average();
        var size = (Vector2)Game.GetWindow().Size * Game.GetViewport().Scaling3DScale;
        GD.Print($"{size.X:F0} x {size.Y:F0}, {Settings.Qualities[Game.settings.Quality.Value]}, {pictures.Count} pictures in {seconds:F0} s: {1000 / pictures.Average():F0} a second, one percent lows {lows:F0}");
        GD.Print($"a picture takes {At(pictures, .5):F1} ms, one in twenty {At(pictures, .95):F1}, one in a hundred {At(pictures, .99):F1}, the slowest {pictures.Max():F1}; longer than 16.7 ms: {100.0 * pictures.Count(p => p > 16.7) / pictures.Count:F1} %");
        GD.Print($"the graphics card {At(graphics, .5):F1} ms, one in a hundred {At(graphics, .99):F1}; the engine's drawing on the processor {At(processor, .5):F1} ms, one in a hundred {At(processor, .99):F1}; graphics memory {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1e6:F0} MB");
        Finish(true);
        run = double.MinValue;
    }
}