using Godot;
using System;

// A strip along the way of a ball: flat on the grass while it rolls, and turned to the camera while it flies.
internal sealed class Ribbon
{
    // Pieces it is made of, and half its width in metres close to the camera and far away from it.
    private const int Pieces = 40;
    private const float Near = .025f, Far = .11f;
    // Metres of it that are shown: which way it sets off, and not where it ends.
    private const float Long = 16;
    private readonly ImmediateMesh strip = new();
    private readonly MeshInstance3D shown;
    private readonly ShaderMaterial paint = Shaders.Material("way");

    public Ribbon(Node parent)
    {
        shown = new() { Mesh = strip, MaterialOverride = paint, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        parent.AddChild(shown);
    }

    public bool Visible { get => shown.Visible; set => shown.Visible = value; }

    public float Strength { set => paint.SetShaderParameter("strength", value); }

    public void Lay(ReadOnlySpan<Vector3> way, Vector3 camera)
    {
        strip.ClearSurfaces();
        int last = 0;
        for (float gone = 0; last < way.Length - 1 && gone < Long; last++) gone += way[last].DistanceTo(way[last + 1]);
        if (last < 2) return;
        strip.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
        for (int i = 0; i <= Pieces; i++)
        {
            float part = i / (float)Pieces;
            Vector3 at = At(way, last * part), along = At(way, last * Mathf.Min(1, part + .02f)) - At(way, last * Mathf.Max(0, part - .02f));
            float aloft = Mathf.SmoothStep(.15f, .6f, at.Y);
            var sight = (camera - at).Normalized();
            var side = along.Cross(Vector3.Up.Lerp(sight, aloft)).Normalized() * Mathf.Lerp(Near, Far, Mathf.Clamp(at.DistanceTo(camera) / 45, 0, 1));
            at.Y = Mathf.Max(at.Y - .08f * (1 - aloft), .035f);
            strip.SurfaceSetUV(new(part, 0));
            strip.SurfaceAddVertex(at + side);
            strip.SurfaceSetUV(new(part, 1));
            strip.SurfaceAddVertex(at - side);
        }
        strip.SurfaceEnd();
    }

    private static Vector3 At(ReadOnlySpan<Vector3> way, float place)
    {
        int i = Math.Min((int)place, way.Length - 2);
        return way[i].Lerp(way[i + 1], place - i);
    }
}
