using Godot;
using FootballSim;

// The spare balls on their cones along the pitch, where whoever takes a throw-in fetches one, and the ball that he has left behind.
internal sealed class Spares
{
    private readonly MultiMeshInstance3D balls;
    private readonly MeshInstance3D left;
    private int gone = -1;

    public Spares(Node3D parent, Mesh ball, Material leather)
    {
        balls = Rows(parent, ball, leather, MathGame.R + Match.Cone);
        // A small rubber cone with its tip cut off, in which the ball sits.
        var cone = new CylinderMesh { TopRadius = .062f, BottomRadius = .115f, Height = Match.Cone + .03f, RadialSegments = 20, Rings = 1, CapTop = false, CapBottom = false };
        Rows(parent, cone, new StandardMaterial3D { AlbedoColor = new Color("d4581f"), Roughness = .75f, CullMode = BaseMaterial3D.CullModeEnum.Disabled }, cone.Height / 2);
        left = new MeshInstance3D { Mesh = ball, MaterialOverride = leather, Visible = false };
        parent.AddChild(left);
    }

    private static MultiMeshInstance3D Rows(Node3D parent, Mesh mesh, Material look, float height)
    {
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = Match.Spares };
        for (int i = 0; i < Match.Spares; i++) many.SetInstanceTransform(i, new(new Basis(new Vector3(.3f, 1, .2f).Normalized(), i * 1.7f), Place(i, height)));
        var rows = new MultiMeshInstance3D { Multimesh = many, MaterialOverride = look };
        parent.AddChild(rows);
        return rows;
    }

    private static Vector3 Place(int i, float height)
    {
        var at = Match.SpareSpot(i);
        return new(at.X, height, -at.Y);
    }

    public void Show(Picture now)
    {
        left.Visible = now.Left.HasValue;
        if (now.Left is Ball old) left.Position = new(old.P.X, old.H, -old.P.Y);
        if (now.Spare == gone) return;
        if (gone >= 0) Put(gone, 1);
        gone = now.Spare;
        if (gone >= 0) Put(gone, 0);
    }

    // One that is in play is not on its cone.
    private void Put(int i, float size) => balls.Multimesh.SetInstanceTransform(i, new(new Basis(new Vector3(.3f, 1, .2f).Normalized(), i * 1.7f).Scaled(Vector3.One * Mathf.Max(size, .001f)), Place(i, MathGame.R + Match.Cone)));
}
