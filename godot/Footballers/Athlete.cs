using Godot;
using System.Collections.Generic;

// One footballer on the pitch: body, face, kit and the markers under his feet. AthleteLook.cs says who he is, AthleteFrame.cs samples a player from the
// simulation, AthletePose.cs turns that sample into a pose, and Rig.cs puts the pose on the skeleton.
internal sealed partial class Athlete
{
    private readonly Node3D node = new();
    private readonly Place body;
    private Rig rig = null!;
    private readonly float[] reaching = new float[2];
    private readonly Dictionary<(MotionClip, bool), Vector3> strikes = new();
    private float sink, dirt = -1;
    private Vector3 trail, trailRate;
    private readonly Marker ring, nextRing;
    private readonly MeshInstance3D chevron;
    private readonly ShaderMaterial arrow = Shaders.Material("pointer");
    // Where the stick of whoever steers him points, as a heading. Without one the ring shows where he looks.
    public float? Steered;
    private readonly MeshInstance3D? prop;
    private readonly int id;

    // id: 0 to 21 are the players, then the referee and his assistants, then the coaches and substitutes.
    public Athlete(Node3D parent, int id)
    {
        this.id = id;
        body = new(node);
        parent.AddChild(node);
        Become(-1, id);
        var color = Palette.Markers[id / 11 % 2];
        ring = new(parent, color, Wide, .05f, .14f, 1, true);
        nextRing = new(parent, color, .44f, .028f, 0, .7f, false, 8);
        arrow.SetShaderParameter("tint", color);
        chevron = new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One * 2 }, MaterialOverride = arrow, ExtraCullMargin = 2, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
        parent.AddChild(chevron);
        if (id is < 22 or >= Tape.People) return;
        // A card for the referee, a flag for the assistants.
        prop = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = id == 22 ? new(.075f, .105f, .002f) : new(.30f, .26f, .004f) },
            MaterialOverride = new StandardMaterial3D { Roughness = .5f, AlbedoColor = new Color("f4631e") },
            Visible = id > 22
        };
        node.AddChild(prop);
        if (id == 22) return;
        prop.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = .008f, BottomRadius = .009f, Height = .52f, RadialSegments = 8, Rings = 1 },
            MaterialOverride = new StandardMaterial3D { Roughness = .5f, AlbedoColor = new Color("23262c") },
            Position = new(-.15f, -.13f, 0)
        });
    }

    public bool Shown => body.Visible;

    // The colour of the marks of his side has been changed.
    public void Tint(Color color)
    {
        ring.Tint = nextRing.Tint = color;
        arrow.SetShaderParameter("tint", color);
    }

    // The markers under his feet and over his head, see Render. Whoever is taken over has the ring close in on him for a moment, so that the eye that was on somebody else is led to him.
    private const float Wide = 1.05f, Close = .5f, Closes = .22f;
    private float taken;
    private void Point(int mark, float dt = 0)
    {
        if (mark == 1 && taken < Closes)
        {
            taken = marked == 1 ? taken + dt : 0;
            float there = Mathf.SmoothStep(0, 1, Mathf.Min(taken / Closes, 1));
            ring.Radius = Mathf.Lerp(Wide, Close, there);
            ring.Strength = Mathf.Lerp(.35f, 1, there);
        }
        if (mark == marked) return;
        if (mark != 1) taken = 0;
        marked = mark;
        ring.Visible = mark == 1;
        chevron.Visible = mark > 0;
        arrow.SetShaderParameter("hollow", mark == 2 ? 1 : 0);
        nextRing.Visible = mark == 2;
    }
    private int marked = -1;

    public void Visible(bool on)
    {
        body.Visible = on;
        if (!on) Point(0);
    }
}
