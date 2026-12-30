using Godot;

// From the picture of the start into the first page. The game is ready when this begins, and the page under it already listens: the name goes to its place on the page while
// the green gives way to the colours of the two teams. Nobody waits for it.
internal sealed class Entrance
{
    // In seconds: until the name has arrived, and when the green begins to go and is gone. By then the name has passed what stands in the middle of the page.
    private const float Way = .62f, Melts = .36f, Gone = .78f;
    // The first pictures take long, and the window may still grow. They all show the picture of the start.
    private const int Still = 4;
    // While it runs, the page leaves out the name.
    public static bool Running { get; private set; }
    private readonly CanvasLayer layer = new() { Layer = 2 };
    private readonly ColorRect green = new() { MouseFilter = Control.MouseFilterEnum.Ignore, Material = Shaders.Material("start") };
    private readonly Painter paint;
    private readonly Menu menu;
    private readonly SceneTree tree;
    private int seen;
    private float time;

    public Entrance(Node parent, Menu menu)
    {
        this.menu = menu;
        tree = parent.GetTree();
        parent.AddChild(layer);
        layer.AddChild(green);
        paint = new Painter(layer, Draw);
        Running = true;
        tree.ProcessFrame += Step;
        Step();
    }

    private Vector2 Screen => layer.GetViewport().GetVisibleRect().Size;

    private void Step()
    {
        // A picture that comes late does not make the name jump.
        if (seen++ >= Still) time += Mathf.Min((float)layer.GetProcessDeltaTime(), 1 / 40f);
        green.Size = Screen;
        ((ShaderMaterial)green.Material).SetShaderParameter("size", Screen);
        green.Modulate = new(Colors.White, 1 - Mathf.SmoothStep(Melts, Gone, time));
        paint.Board.QueueRedraw();
        if (time < Gone && menu.Seen == Menu.Page.Home) return;
        tree.ProcessFrame -= Step;
        Running = false;
        menu.Paint.Board.QueueRedraw();
        layer.QueueFree();
    }

    private void Draw()
    {
        // Slow at both ends. The size changes by equal shares and not by equal steps, so that it looks even.
        float t = Mathf.Clamp(time / Way, 0, 1), way = t * t * t * (t * (6 * t - 15) + 10);
        float first = 150 * Mathf.Max(Screen.X / 1920, Screen.Y / 1080), high = first * Mathf.Pow(HomeScreen.Name.Z / first, way);
        // The left end of the name in the middle of the screen, and in the corner of the page, which stays in the middle of a screen of another shape.
        Vector2 from = (Screen - new Vector2(Painter.Long(first), first)) / 2, to = (Screen - new Vector2(1600, 900)) / 2 + new Vector2(HomeScreen.Name.X, HomeScreen.Name.Y);
        var at = from.Lerp(to, way);
        paint.Logo(at.X, at.Y, high, Palette.White);
    }
}
