using Godot;
using System;

// The grass around the camera, blade by blade. From the stand nobody sees it, so it is there only while the camera is low: in replays, behind a dead ball and beside the players.
internal sealed class Blades
{
    // Metres above the grass from which on nothing is left of it, the side of the square in which the tufts lie, and tufts to a metre.
    private const float Low = 4.5f, Side = 13;
    private const int Dense = 21;
    private readonly MultiMeshInstance3D stand;
    private readonly ShaderMaterial paint = Shaders.Material("blades");

    public Blades(Node3D parent, ShaderMaterial turf)
    {
        foreach (string sheet in new[] { "blades", "bumps", "ground" }) paint.SetShaderParameter(sheet, turf.GetShaderParameter(sheet));
        paint.SetShaderParameter("side", Side);
        paint.SetShaderParameter("reach", Side / 2);
        int across = (int)(Side * Dense), count = across * across;
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = Tuft(), InstanceCount = count };
        var chance = new Random(4);
        // In any order, so that the first half of them stands as evenly as all.
        var order = new int[count];
        for (int i = 0; i < count; i++) order[i] = i;
        chance.Shuffle(order);
        float step = Side / across;
        // Each tuft: twelve numbers for where it stands, and four by chance.
        var all = new float[count * 16];
        for (int i = 0; i < count; i++)
        {
            int at = i * 16;
            (all[at], all[at + 5], all[at + 10]) = (1, 1, 1);
            all[at + 3] = (order[i] % across + chance.NextSingle()) * step;
            all[at + 11] = (order[i] / across + chance.NextSingle()) * step;
            for (int k = 12; k < 16; k++) all[at + k] = chance.NextSingle();
        }
        many.Buffer = all;
        stand = new()
        {
            Multimesh = many, MaterialOverride = paint, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            // The shader moves them, so where they seem to be says nothing about whether they are in the picture.
            CustomAabb = new(new(-200, -2, -200), new(400, 4, 400))
        };
        parent.AddChild(stand);
    }

    // 0 low to 3 ultra: none, half of them, and all from high on.
    private bool wanted = true;
    // See fill in turf.gdshaderinc.
    public Vector3 Fill { set => paint.SetShaderParameter("fill", value); }

    public int Detail
    {
        set
        {
            wanted = value > 0;
            stand.Multimesh.VisibleInstanceCount = value > 1 ? -1 : stand.Multimesh.InstanceCount / 2;
        }
    }

    // Every picture. The thickest part lies where the camera looks, but not further off than it can be told apart.
    public void Follow(Camera3D camera)
    {
        var from = camera.GlobalPosition;
        stand.Visible = wanted && from.Y < Low;
        if (!stand.Visible) return;
        var look = -camera.GlobalBasis.Z;
        var flat = new Vector2(look.X, look.Z);
        float ahead = Mathf.Min(look.Y < -.05f ? from.Y / -look.Y * flat.Length() : 9, Side * .42f);
        var middle = new Vector2(from.X, from.Z) + flat.Normalized() * ahead;
        paint.SetShaderParameter("middle", middle);
    }

    // Seven blades that lean apart: a triangle each, 5 mm wide at the foot.
    private static ArrayMesh Tuft()
    {
        const int count = 7;
        var points = new Vector3[count * 3];
        for (int i = 0; i < count; i++)
        {
            float round = i * 2.4f, far = .003f + .0036f * i;
            Vector3 foot = new(Mathf.Cos(round) * far, 0, Mathf.Sin(round) * far), wide = new(-Mathf.Sin(round * 1.7f) * .0034f, 0, Mathf.Cos(round * 1.7f) * .0034f);
            (points[i * 3], points[i * 3 + 1], points[i * 3 + 2]) = (foot - wide, foot + wide, foot * 1.9f + Vector3.Up * (.72f + .045f * i));
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points;
        var normals = new Vector3[points.Length];
        Array.Fill(normals, Vector3.Up);
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
