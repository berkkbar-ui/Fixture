using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// The points of his body and clothes as the graphics card shows them in a pose, to check that he is all there (Checks/Assembly.cs).
internal sealed partial class Athlete
{
    // What a point hangs from: his trunk, an arm down to the elbow, what is below it, a thigh, or what is below the knee.
    internal enum Limb { Trunk, Arm0, Arm1, Hand0, Hand1, Thigh0, Thigh1, Shin0, Shin1 }
    internal sealed record Piece(string Slot, Vector3[] Rest, Vector3[][] Shapes, int[] Bones, float[] Weights, Limb[] Limbs, int[] Faces);
    private static readonly Dictionary<int, Piece[]> pieces = [];

    private Piece[] Pieces()
    {
        if (pieces.TryGetValue(build, out var known)) return known;
        var made = (ArrayMesh)mesh.Mesh;
        var names = Enumerable.Range(0, mesh.Skin.GetBindCount()).Select(i => mesh.Skin.GetBindName(i) is var n && n != "" ? n.ToString() : rig.Skeleton.GetBoneName(mesh.Skin.GetBindBone(i))).ToArray();
        return pieces[build] = [.. Enumerable.Range(0, made.GetSurfaceCount()).Select(s =>
        {
            var all = made.SurfaceGetArrays(s);
            var rest = all[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var (bones, weights) = (all[(int)Mesh.ArrayType.Bones].AsInt32Array(), all[(int)Mesh.ArrayType.Weights].AsFloat32Array());
            // As what each shape adds, however the engine keeps them.
            bool whole = made.BlendShapeMode == Mesh.BlendShapeMode.Normalized;
            Vector3[][] shapes = [.. made.SurfaceGetBlendShapeArrays(s).Select(a => a[(int)Mesh.ArrayType.Vertex].AsVector3Array().Select((v, i) => whole ? v - rest[i] : v).ToArray())];
            int each = bones.Length / rest.Length;
            return new Piece(slots[s], rest, shapes, bones, weights, [.. rest.Select((_, i) => Enumerable.Range(i * each, each).GroupBy(k => Part(names[bones[k]])).MaxBy(g => g.Sum(k => weights[k]))!.Key)], all[(int)Mesh.ArrayType.Index].AsInt32Array());
        })];

        static Limb Part(string bone)
        {
            string name = bone.TrimEnd('0', '1', '2', '3', '4');
            int side = name is "Finger" or "Bend" ? bone[^2] - '0' : bone[^1] - '0';
            return name switch
            {
                "Arm" or "Biceps" => Limb.Arm0 + side,
                "Elbow" or "Fore" or "Twist" or "Hand" or "Finger" or "Bend" => Limb.Hand0 + side,
                "Thigh" or "Quad" => Limb.Thigh0 + side,
                "Knee" or "Leg" or "Calf" or "Foot" or "Toe" => Limb.Shin0 + side,
                _ => Limb.Trunk
            };
        }
    }

    // For checks: one of the ten bodies, whoever he is.
    internal void Wear(int number, bool long_ = false) => Assemble(number, 0, long_);
    internal int Shapes => drapes.Count(d => d >= 0);

    // Every point where it is now.
    private (Piece Piece, Vector3[] At)[] Posed()
    {
        var bind = Enumerable.Range(0, mesh.Skin.GetBindCount()).Select(i =>
        {
            int bone = mesh.Skin.GetBindBone(i) is var b && b >= 0 ? b : rig.Skeleton.FindBone(mesh.Skin.GetBindName(i));
            return rig.Skeleton.GetBoneGlobalPose(bone) * mesh.Skin.GetBindPose(i);
        }).ToArray();
        float[] much = [.. Enumerable.Range(0, mesh.GetBlendShapeCount()).Select(mesh.GetBlendShapeValue)];
        return [.. Pieces().Select(p =>
        {
            var at = new Vector3[p.Rest.Length];
            int each = p.Bones.Length / at.Length;
            for (int i = 0; i < at.Length; i++)
            {
                var v = p.Rest[i];
                for (int s = 0; s < p.Shapes.Length; s++) if (much[s] != 0) v += p.Shapes[s][i] * much[s];
                for (int k = i * each; k < (i + 1) * each; k++) if (p.Weights[k] > 0) at[i] += bind[p.Bones[k]] * v * p.Weights[k];
            }
            return (p, at);
        })];
    }

    // What is wrong with how he is put together at the moment: the longest stretch of a limb around which nothing is to be seen, how far his skin comes out of his clothes, and how deep
    // an arm or a hand is in his trunk or a thigh, in metres, each with its place.
    internal ((float Far, string Where) Gap, (float Far, string Where) Bare, (float Far, string Where) Inside) Faults()
    {
        var shown = Posed();
        (float, string) gap = (0, ""), bare = (0, ""), inside = (0, "");
        const int Sectors = 6;
        for (int j = 0; j < 2; j++)
            foreach (var (name, a, b, from, limbs) in new[] { ("upper arm", Bone.Arm(j), Bone.Fore(j), .35f, new[] { Limb.Arm0 + j, Limb.Hand0 + j }), ("forearm", Bone.Fore(j), Bone.Hand(j), 0, [Limb.Arm0 + j, Limb.Hand0 + j]),
                ("thigh", Bone.Thigh(j), Bone.Leg(j), .45f, [Limb.Thigh0 + j, Limb.Shin0 + j]), ("shin", Bone.Leg(j), Bone.Foot(j), 0, [Limb.Thigh0 + j, Limb.Shin0 + j]) })
            {
                Vector3 start = rig.At[a], way = rig.At[b] - start, side = way.Cross(rig.G[a] * Vector3.Forward).Normalized(), up = way.Normalized().Cross(side);
                float length = way.Length();
                int rows = (int)(length / .025f);
                var (skin, cloth) = (new float[rows, Sectors], new float[rows, Sectors]);
                foreach (var (piece, at) in shown)
                    for (int i = 0; i < at.Length; i++)
                    {
                        if (!limbs.Contains(piece.Limbs[i])) continue;
                        float t = (at[i] - start).Dot(way) / (length * length);
                        if (t < 0 || t >= 1) continue;
                        var off = at[i] - start - way * t;
                        if (off.Length() is var r && r > .19f) continue;
                        // Below a bent elbow or knee the next part of the limb lies beside this one.
                        if (t < .85f && piece.Limbs[i] != limbs[name is "forearm" or "shin" ? 1 : 0]) continue;
                        var into = piece.Slot is "Skin" or "Hand" ? skin : cloth;
                        ref float far = ref into[(int)(t * rows), (int)(Mathf.PosMod(MathF.Atan2(off.Dot(side), off.Dot(up)) / Mathf.Tau, 1) * Sectors) % Sectors];
                        far = MathF.Max(far, r);
                    }
                int empty = 0;
                for (int i = (int)(from * rows); i < rows; i++)
                {
                    int seen = 0, covered = 0;
                    for (int s = 0; s < Sectors; s++) (seen, covered) = (seen + (skin[i, s] + cloth[i, s] > 0 ? 1 : 0), covered + (cloth[i, s] > 0 ? 1 : 0));
                    empty = seen < Sectors - 1 ? empty + 1 : 0;
                    Worse(ref gap, empty * length / rows, name);
                    for (int s = 0; s < Sectors && covered == Sectors; s++) if (skin[i, s] > 0) Worse(ref bare, skin[i, s] - cloth[i, s], name);
                }
            }
        // How far a point is from the line of a forearm and a hand.
        float Beside(Vector3 p, int j)
        {
            Vector3 from = rig.At[Bone.Fore(j)], way = rig.At[Bone.Hand(j)] + (rig.PalmAt(j) - rig.At[Bone.Hand(j)]) * 1.9f - from;
            return p.DistanceTo(from + way * Mathf.Clamp((p - from).Dot(way) / way.LengthSquared(), 0, 1));
        }

        // Against the surfaces themselves: a point is inside where the nearest triangle of clothes or thigh turns its back on it. A hand beside a thigh is not.
        var walls = new List<(Vector3 A, Vector3 B, Vector3 C, Vector3 Middle, Vector3 Out, bool Thigh)>();
        foreach (var (piece, at) in shown)
            for (int i = 0; piece.Slot is "Shirt" or "Shorts" or "Skin" && i < piece.Faces.Length; i += 3)
            {
                int x = piece.Faces[i], y = piece.Faces[i + 1], z = piece.Faces[i + 2];
                if (piece.Limbs[x] > Limb.Trunk && piece.Limbs[x] is not (Limb.Thigh0 or Limb.Thigh1)) continue;
                // Only what an arm can touch at the moment.
                if (Beside(at[x], 0) > .24f && Beside(at[x], 1) > .24f) continue;
                // The engine winds the front of a triangle clockwise.
                walls.Add((at[x], at[y], at[z], (at[x] + at[y] + at[z]) / 3, (at[z] - at[x]).Cross(at[y] - at[x]).Normalized(), piece.Limbs[x] != Limb.Trunk));
            }
        foreach (var (piece, at) in shown)
            for (int i = 0; i < at.Length; i += 61)
            {
                if (piece.Limbs[i] is not (Limb.Hand0 or Limb.Hand1) || piece.Slot == "Shirt") continue;
                float near = .15f;
                bool behind = false, thigh = false;
                foreach (var w in walls)
                {
                    if (w.Middle.DistanceSquaredTo(at[i]) > (near + .03f) * (near + .03f)) continue;
                    var on = Closest(at[i], w.A, w.B, w.C);
                    if (on.DistanceTo(at[i]) is var d && d < near) (near, behind, thigh) = (d, (at[i] - on).Dot(w.Out) < 0, w.Thigh);
                }
                if (behind) Worse(ref inside, near, thigh ? "thigh" : "trunk");
            }        return (gap, bare, inside);

        static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a, bp = p - b, cp = p - c;
            float d1 = ab.Dot(ap), d2 = ac.Dot(ap), d3 = ab.Dot(bp), d4 = ac.Dot(bp), d5 = ab.Dot(cp), d6 = ac.Dot(cp);
            if (d1 <= 0 && d2 <= 0) return a;
            if (d3 >= 0 && d4 <= d3) return b;
            if (d6 >= 0 && d5 <= d6) return c;
            if (d1 * d4 - d3 * d2 is var vc && vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / (d1 - d3));
            if (d5 * d2 - d1 * d6 is var vb && vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / (d2 - d6));
            if (d3 * d6 - d5 * d4 is var va && va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return b + (c - b) * ((d4 - d3) / (d4 - d3 + (d5 - d6)));
            float whole = va + vb + vc;
            return a + ab * (vb / whole) + ac * (vc / whole);
        }

        static void Worse(ref (float Far, string Where) worst, float far, string where)
        {
            if (far > worst.Far) worst = (far, where);
        }
    }
}