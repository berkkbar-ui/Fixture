using Godot;
using FootballSim;
using System;
using System.Linq;
using System.Collections.Generic;

// --cost=TICK or --cost=goal: how long this machine takes for one picture of the match at that tick, or of the scorer as he celebrates the first goal, at each
// quality, and what it drew. --cost=hud: what the graphics over the match cost the processor for a picture, also with --headless. With --parts it also leaves out one thing after the other. With --headless only what the game itself needs of the processor.
internal sealed class Cost : Checks
{
    private const int Celebrating = 330;
    // A processor that draws takes seconds for a picture, and always the same.
    private static readonly bool Slow = RenderingServer.GetVideoAdapterType() == RenderingDevice.DeviceType.Cpu;
    private static readonly int Warm = Slow ? 8 : 60, Pictures = Slow ? 2 : 60;
    // The engine draws with shaders that can do everything, and are slow, until it has compiled the right ones on the side: then the count of those stands still.
    private double compiled;
    private readonly List<(int Quality, string Name, Action Without)> runs = [];
    private readonly List<double> graphics = [], ours = [];
    private readonly System.Diagnostics.Stopwatch clock = new();
    private int run, frame;

    public Cost(Game game, string when) : base(game)
    {
        Stills.Choose(game);
        game.Prepare(5);
        if (when == "hud")
        {
            game.Enter(Game.Stage.Live);
            hud = true;
            return;
        }
        bool scored = false;
        game.match.Happened += e => scored |= e.Kind == Moment.Goal;
        if (!int.TryParse(when, out int until))
        {
            while (!scored) game.Step(null, null);
            until = game.match.Tick + Celebrating;
        }
        game.Enter(Game.Stage.Live);
        if (DisplayServer.GetName() == "headless")
        {
            Alone();
            return;
        }
        while (game.match.Tick < until)
        {
            game.Step(null, null);
            // The director follows the story of a goal from picture to picture.
            if (scored) game.Picture(1 / 120f, 0);
        }
        RenderingServer.ViewportSetMeasureRenderTime(game.GetViewport().GetViewportRid(), true);
        // --quality=N looks at that one only.
        foreach (int quality in int.TryParse(Game.Option("--quality"), out int one) ? [one] : Enumerable.Range(0, Settings.Qualities.Length))
        {
            runs.Add((quality, "everything", () => { }));
            if (Game.Option("--parts") == null) continue;
            foreach (var (name, without) in game.Parts(quality)) runs.Add((quality, "without " + name, without));
        }
    }

    // Without a screen: what the game itself needs of the processor, for a second of the match and for a picture of it, at 60 pictures a second.
    private void Alone()
    {
        // Until .NET has seen what is done over and over it runs code that it has put together in haste. That takes most of a minute.
        const int warm = 3600, pictures = 3600;
        double match = 0;
        for (int i = 0; i < warm + pictures; i++)
        {
            if (i == warm) match = 0;
            clock.Restart();
            Game.Step(null, null);
            Game.Step(null, null);
            match += clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            Game.Picture(1 / 60f, 0);
            if (i >= warm) ours.Add(clock.Elapsed.TotalMilliseconds);
        }
        GD.Print($"The match needs {match / 60:F1} ms for a second of play, a picture {Middle(ours):F2} ms, the slowest in a hundred {ours.Order().ElementAt(ours.Count * 99 / 100):F2} ms, "
            + $"{GC.CollectionCount(0)} collections of garbage");
        Finish(true);
    }

    public override bool Stepping => false;
    public override bool Drawing => false;

    // Two ticks and a picture at a time, as at 60 pictures a second. The engine asks for the graphics between two of them.
    private readonly bool hud;
    private (int Drawings, double Spent, long Made) before;
    private void Graphics()
    {
        const int warm = 2400, pictures = 3600;
        // Somebody is at the controls and holds a kick now and then, so that his signs are there as well.
        Game.Step(new Command { Move = new(MathF.Sin(frame * .01f), MathF.Cos(frame * .013f)), Sprint = frame % 300 < 150, Action = frame % 240 == 0 ? Act.Pass : Act.None, Power = .3f }, null);
        Game.Step(default(Command), null);
        Game.Picture(1 / 60f, 0);
        if (++frame == warm) before = Game.hud.Cost;
        if (frame < warm + pictures) return;
        var (drawings, spent, made) = Game.hud.Cost;
        GD.Print($"The graphics over the match: drawn {drawings - before.Drawings} times in {pictures} pictures, {(spent - before.Spent) / pictures * 1000:F0} microseconds and {(made - before.Made) / pictures} bytes of garbage a picture");
        Finish(true);
    }

    public override void Frame()
    {
        if (hud) { Graphics(); return; }
        // Without a screen everything has been said.
        if (runs.Count == 0) return;
        var view = Game.GetViewport().GetViewportRid();
        double now = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsSpecialization) + RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsDraw)
            + RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsSurface) + RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsMesh);
        if (now != compiled && frame > 0)
        {
            (compiled, frame) = (now, 1);
            graphics.Clear();
            ours.Clear();
        }
        if (frame > Warm) graphics.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(view) + RenderingServer.ViewportGetMeasuredRenderTimeGpu(view));
        if (frame > Warm + Pictures)
        {
            string Drawn(RenderingServer.ViewportRenderInfoType kind) => $"{RenderingServer.ViewportGetRenderInfo(view, kind, RenderingServer.ViewportRenderInfo.DrawCallsInFrame)} draws "
                + $"{RenderingServer.ViewportGetRenderInfo(view, kind, RenderingServer.ViewportRenderInfo.PrimitivesInFrame) / 1e6:F2} M triangles";
            GD.Print($"{Settings.Qualities[runs[run].Quality],-7} {runs[run].Name,-28} {Middle(graphics),7:F1} ms, of ours {Middle(ours):F2} ms, "
                + $"picture {Drawn(RenderingServer.ViewportRenderInfoType.Visible)}, shadows {Drawn(RenderingServer.ViewportRenderInfoType.Shadow)}");
            Game.GetViewport().GetTexture().GetImage().SavePng($"user://cost-{run}.png");
            (frame, run) = (0, run + 1);
            graphics.Clear();
            ours.Clear();
        }
        if (run == runs.Count)
        {
            float Of(RenderingServer.RenderingInfo what) => RenderingServer.GetRenderingInfo(what) / 1e6f;
            GD.Print($"Memory: graphics {Of(RenderingServer.RenderingInfo.VideoMemUsed):F0} MB, of it textures {Of(RenderingServer.RenderingInfo.TextureMemUsed):F0} and buffers "
                + $"{Of(RenderingServer.RenderingInfo.BufferMemUsed):F0}; the engine {OS.GetStaticMemoryUsage() / 1e6:F0}, the code {GC.GetTotalMemory(true) / 1e6:F0}, the process {System.Environment.WorkingSet / 1e6:F0}");
            Finish(true);
            return;
        }
        if (frame++ == 0)
        {
            Game.settings.Quality.Value = runs[run].Quality;
            Game.Apply();
            runs[run].Without();
        }
        clock.Restart();
        Game.Picture(1 / 60f, 0);
        ours.Add(clock.Elapsed.TotalMilliseconds);
    }

    private static double Middle(List<double> values) => values.Order().ElementAt(values.Count / 2);
}
