using Godot;
using FootballSim;

// What the taker of a dead ball sees before he strikes: the way the ball is going to take, as a line of dots, and at a shot an ellipse on the goal line where it is
// heading, as wide as it may stray.
internal sealed class Sight
{
    private const int Dots = 28;
    // How far off the first dots are and how large, in metres, close to the camera and far away from it.
    private const float Near = .05f, Far = .17f;
    private readonly MeshInstance3D marker;
    private readonly ShaderMaterial paint = Shaders.Material("sight");
    private readonly MultiMeshInstance3D way;
    private readonly Vector3[] flown = new Vector3[600];

    public Sight(Node3D parent)
    {
        marker = new MeshInstance3D { Mesh = new QuadMesh(), MaterialOverride = paint, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        way = new MultiMeshInstance3D
        {
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 12, Rings = 6 },
                InstanceCount = Dots
            },
            MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha },
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        parent.AddChild(marker);
        parent.AddChild(way);
    }

    public bool Shown => marker.Visible;
    // Half the width of the marker in metres.
    public float Wide { get; private set; }
    // Its middle on the goal line, across and up.
    public Vector2 Spot { get; private set; }

    public void Hide() => marker.Visible = way.Visible = false;

    // power and style: of the kick as it is being charged, or as it has been ordered.
    public void Show(Match match, float power, Style style)
    {
        bool penalty = match.State is Phase.Penalty or Phase.Shootout, shot = penalty || match.Shooting;
        var ball = match.Preview(power, style, out var spread);
        var start = ball.P;
        float end = (penalty ? Mathf.Sign(match.Routine.Mark.X) : match.Direction(match.Last / 11)) * MathGame.End, whole = Mathf.Abs(end - start.X);
        // A shot up to just before the goal line, where it could strike a post and come back. Anything else until it comes down.
        int count = 0;
        while (count < flown.Length && (shot ? Mathf.Abs(ball.P.X - start.X) < whole - .4f : count < 10 || ball.H > MathGame.R + .02f))
        {
            ball.Step();
            flown[count++] = new(ball.P.X, ball.H, -ball.P.Y);
        }
        way.Visible = !penalty && count > Dots;
        if (way.Visible) Trace(count, match.Shooting ? .72f : .97f);
        marker.Visible = shot;
        if (!shot) return;
        float rest = Mathf.Abs(ball.Velocity.X) > 1 ? (end - ball.P.X) / ball.Velocity.X : 0;
        ball.P += ball.Velocity * rest;
        ball.H = Mathf.Max(MathGame.R, ball.H + ball.Lift * rest);
        Spot = new Vector2(-ball.P.Y, ball.H);
        Wide = spread.X;
        var half = new Vector2(spread.X, spread.Y) + Vector2.One * .15f;
        ((QuadMesh)marker.Mesh).Size = half * 2;
        marker.Position = new Vector3(end, ball.H, -ball.P.Y);
        marker.Rotation = new Vector3(0, end > 0 ? -Mathf.Pi / 2 : Mathf.Pi / 2, 0);
        paint.SetShaderParameter("half_size", half);
        paint.SetShaderParameter("spread", new Vector2(spread.X, spread.Y));
        // Another colour, and crossed out, once the middle of it misses the goal.
        paint.SetShaderParameter("tint", ball.InMouth ? Palette.Yellow : Palette.Amber);
        paint.SetShaderParameter("missed", ball.InMouth ? 0 : 1);
    }

    // Dots at even times along a share of the way, which fade out towards its end. They grow with the distance, so that they look alike.
    private void Trace(int count, float share)
    {
        for (int i = 0; i < Dots; i++)
        {
            float part = (i + 1f) / Dots;
            var at = flown[Mathf.Min((int)(count * share * part), count - 1)];
            float size = Mathf.Lerp(Near, Far, Mathf.Min(1, at.DistanceTo(flown[0]) / 45));
            way.Multimesh.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * size), at));
            way.Multimesh.SetInstanceColor(i, new Color(1, 1, 1, .9f * (1 - .75f * part * part)));
        }
    }
}
