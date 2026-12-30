using Godot;
using System;
using System.Collections.Generic;

// What makes a match an occasion besides the crowd: flags that are swung over the heads of the loudest supporters, photographers behind the goals and stewards in front of the stands.
// Three draws for all of them.
internal sealed class Occasion
{
    private readonly ShaderMaterial flags = Shaders.Material("banner");
    private readonly ShaderMaterial[] people = new ShaderMaterial[2];
    private readonly MultiMeshInstance3D[] all = new MultiMeshInstance3D[3];

    // seats: where flags are swung, and whether by visitors.
    public Occasion(Node3D parent, List<(Vector3 At, bool Visitors)> seats)
    {
        var chance = new Random(7);
        var rows = new List<float>();
        void Put(Vector3 at, float turn, float a, float b, float c, float d)
        {
            float cos = Mathf.Cos(turn), sin = Mathf.Sin(turn);
            rows.AddRange([cos, 0, sin, at.X, 0, 1, 0, at.Y, -sin, 0, cos, at.Z, a, b, c, d]);
        }
        foreach (var (at, visitors) in seats) Put(at + Vector3.Up * 1.5f, Mathf.Atan2(-at.X, -at.Z), chance.NextSingle(), visitors ? 1 : 0, chance.NextSingle(), chance.NextSingle());
        var cloth = new PlaneMesh { Size = new(2.1f, 1.35f), SubdivideWidth = 11, SubdivideDepth = 2, Orientation = PlaneMesh.OrientationEnum.Z, CenterOffset = new(1.05f, 1.15f, 0) };
        all[0] = Spread(cloth, flags);
        // Photographers sit behind the boards on both goal lines, in bibs. The goal is in the middle.
        for (int end = -1; end <= 1; end += 2)
            for (int i = 0; i < 26; i++)
                if (chance.NextSingle() < .8f) Put(new(end * (58.0f + .25f * chance.NextSingle()), -.12f, (i - 12.5f) * 2.05f + chance.NextSingle() * .6f), 0, chance.NextSingle(), 1, 1, chance.NextSingle());
        var card = new QuadMesh { Size = new(1.05f, 2.1f), CenterOffset = new(0, 1.05f, 0) };
        all[1] = Spread(card, people[0] = Workers("e8641c"));
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 12; i++)
            {
                float x = (i - 5.5f) * 9.4f + (chance.NextSingle() - .5f) * 2;
                if (side > 0 || Mathf.Abs(x) > 21) Put(new(x, 0, side * 40.2f), 0, chance.NextSingle(), 1, 2, chance.NextSingle());
                if (i < 7) Put(new(side * 59.3f, 0, (i - 3) * 9.8f), 0, chance.NextSingle(), 1, 2, chance.NextSingle());
            }
        all[2] = Spread(card, people[1] = Workers("c6dc2a"));

        ShaderMaterial Workers(string bib)
        {
            var made = Shaders.Material("crowd");
            made.SetShaderParameter("people", Shaders.Picture("crowd.png"));
            made.SetShaderParameter("masks", Shaders.Picture("crowd_masks.png"));
            made.SetShaderParameter("bib", new Color(bib));
            made.SetShaderParameter("works", true);
            return made;
        }

        MultiMeshInstance3D Spread(Mesh mesh, Material material)
        {
            var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = rows.Count / 16 };
            many.Buffer = [.. rows];
            rows.Clear();
            var made = new MultiMeshInstance3D { Multimesh = many, MaterialOverride = material, Layers = Stadium.Bowl, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 3 };
            parent.AddChild(made);
            return made;
        }
    }

    public bool Visible { set { foreach (var part in all) part.Visible = value; } }

    public void Dress(Color home, Color away)
    {
        flags.SetShaderParameter("home", home);
        flags.SetShaderParameter("away", away);
    }

    public void Update(Vector2 mood) => flags.SetShaderParameter("mood", mood);
}