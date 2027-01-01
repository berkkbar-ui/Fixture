using Godot;
using FootballSim;
using System;

// Where the ball would go if the kick were let go of now: the first metres of its way as a row of short strokes that fade, a small ring where it comes down, and at
// a shot four corners on the goal line, as far apart as it may stray. The same for a dead ball and for one in play.
internal sealed class Sight
{
    // How fast it comes and goes, a second.
    private const float Quick = 9;
    private readonly MeshInstance3D marker;
    private readonly ShaderMaterial paint = Shaders.Material("sight");
    private readonly Ribbon way;
    private readonly Marker landing;
    private readonly Vector3[] flown = new Vector3[600];
    private readonly Ball[] path = new Ball[400];
    private Match? ahead;
    private int looked = -1, count;
    private float strength;
    private bool wanted;

    public Sight(Node3D parent)
    {
        marker = new MeshInstance3D { Mesh = new QuadMesh(), MaterialOverride = paint, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        parent.AddChild(marker);
        way = new Ribbon(parent);
        landing = new Marker(parent, Colors.White, .32f, .05f, .5f, .9f);
    }

    // Whether somebody wants to see it. What a held kick will do is worked out all the same, for whom it finds.
    public bool On;
    public bool Shown => marker.Visible && wanted;
    // Half the width of the marker in metres.
    public float Wide { get; private set; }
    // Its middle on the goal line, across and up.
    public Vector2 Spot { get; private set; }
    // What the kick in play that is being held would bring, or null.
    public Match.Kicked? Held { get; private set; }

    public void Hide() => marker.Visible = way.Visible = landing.Visible = wanted = false;

    // Play the kick that a side holds on a copy of the match, once for every other tick. stick: where it points at present.
    public void Look(Match match, int team, System.Numerics.Vector2 stick)
    {
        if (match.Tick == looked || match.Tick == looked + 1 && Held is Match.Kicked previous
            && previous.For == match.Players[match.Selected[team]].KickTarget) return;
        looked = match.Tick;
        Held = match.Foretell(ahead ??= match.Snapshot(), team, stick, path, out int length);
        if (Held == null) return;
        count = Math.Min(length, flown.Length);
        for (int i = 0; i < count; i++) flown[i] = Place(path[i]);
    }

    // Another match. The copy goes with the old one: it can only follow a match that was set up like its own, with halves of the same length.
    public void Load()
    {
        ahead = null;
        Rest();
        Hide();
    }

    // Nobody holds a kick.
    public void Rest() => (Held, looked) = (null, -1);

    // A kick in play. end: the goal line it goes for.
    public void Play(float end, Vector3 camera)
    {
        if (!On || Held is not Match.Kicked kick) { wanted = false; return; }
        wanted = true;
        way.Visible = true;
        way.Lay(flown.AsSpan(0, count), camera);
        landing.Visible = !kick.Shot && kick.For < 0 || kick.Air && !kick.Shot;
        if (landing.Visible) landing.Place(Place(kick.End));
        marker.Visible = kick.Shot;
        if (kick.Shot) Mark(kick.End, end, new(kick.Stray.X, kick.Stray.Y));
    }

    // A dead ball. power and style: of the kick as it is being charged, or as it has been ordered.
    public void Show(Match match, float power, Style style, Vector3 camera)
    {
        bool penalty = match.State is Phase.Penalty or Phase.Shootout, shot = penalty || match.Shooting;
        var ball = match.Preview(power, style, out var spread);
        var start = ball.P;
        float end = (penalty ? Mathf.Sign(match.Routine.Mark.X) : match.Direction(match.Last / 11)) * MathGame.End, whole = Mathf.Abs(end - start.X);
        // A shot up to just before the goal line, where it could strike a post and come back. Anything else until it comes down.
        count = 0;
        while (count < flown.Length && (shot ? Mathf.Abs(ball.P.X - start.X) < whole - .4f : count < 10 || ball.H > MathGame.R + .02f))
        {
            ball.Step();
            flown[count++] = Place(ball);
        }
        (wanted, strength) = (true, 1);
        way.Visible = !penalty;
        way.Strength = 1;
        if (way.Visible) way.Lay(flown.AsSpan(0, count), camera);
        landing.Visible = false;
        marker.Visible = shot;
        if (shot) Mark(ball.Carried(end), end, new(spread.X, spread.Y));
    }

    // It comes at once and goes softly.
    public void Settle(float dt)
    {
        strength = Mathf.MoveToward(strength, wanted ? 1 : 0, dt * Quick);
        way.Strength = strength;
        landing.Strength = strength;
        paint.SetShaderParameter("strength", strength);
        if (strength <= 0) Hide();
    }

    private static Vector3 Place(Ball ball) => new(ball.P.X, ball.H, -ball.P.Y);

    // The ellipse where a ball crosses the goal line.
    private void Mark(Ball ball, float end, Vector2 spread)
    {
        Spot = new Vector2(-ball.P.Y, ball.H);
        Wide = spread.X;
        var half = spread + Vector2.One * .15f;
        ((QuadMesh)marker.Mesh).Size = half * 2;
        marker.Position = new Vector3(end, ball.H, -ball.P.Y);
        marker.Rotation = new Vector3(0, end > 0 ? -Mathf.Pi / 2 : Mathf.Pi / 2, 0);
        paint.SetShaderParameter("half_size", half);
        paint.SetShaderParameter("spread", spread);
        // Another colour, and crossed out, once the middle of it misses the goal.
        paint.SetShaderParameter("tint", ball.InMouth ? Colors.White : Palette.Alert);
        paint.SetShaderParameter("missed", ball.InMouth ? 0 : 1);
    }
}
