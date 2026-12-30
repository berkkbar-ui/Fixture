using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Light bodies for people who are small in the picture, and for everybody's shadow. A full one has 29 000 points in nine parts, and the graphics card bends all of
// them for every picture, however far away he is. These are made from the coarser steps that Godot's import leaves in every model, so there is one source for all.
internal static class Light
{
    // How far their outline may be off, in metres. On the first one a point of the picture is never larger than that (Athlete.Fit), and no shadow map is finer than
    // the second.
    private const float Seen = .01f, Cast = .05f;
    // A coarse body that is a little thinner than the one it belongs to throws no shadow on it by mistake.
    private const float Thinner = .012f;

    // One surface of a model, with nothing in it that it does not use. Coarser: further steps, by how far they are off.
    private sealed record Part(string Slot, Vector3[] At, Vector3[] Normal, float[]? Tangent, Color[]? Colour, Vector2[]? Uv, Vector2[]? Uv2, int[] Bones, float[] Weights,
        int[] Index, (float Off, int[] Index)[] Coarser);

    private static readonly Dictionary<(string, float), Part[]> known = [];

    // Body and head of one man as one mesh, and the name of each surface: see Skin for the bones they hang from.
    public static (ArrayMesh Mesh, string[] Slots) Body(string body, Mesh trunk, string face, Mesh head, int bones)
    {
        var parts = Both(body, trunk, face, head, bones, Seen).GroupBy(p => p.Slot).Select(Merge).ToArray();
        var mesh = new ArrayMesh();
        foreach (var part in parts) Add(mesh, part);
        return (mesh, [.. parts.Select(p => p.Slot)]);
    }

    // The same as one surface, for shadows only.
    public static ArrayMesh Shadow(string body, Mesh trunk, string face, Mesh head, int bones)
    {
        var whole = Merge(Both(body, trunk, face, head, bones, Cast).Where(p => p.Slot is not "Eye"));
        var mesh = new ArrayMesh();
        Add(mesh, whole with { At = [.. whole.At.Zip(whole.Normal, (at, n) => at - n * Thinner)], Tangent = null, Colour = null, Uv = null, Uv2 = null });
        return mesh;
    }

    // What the bones of a body do for its skin, and after them those of the head for its own.
    public static Skin Skin(Skin trunk, Skin head)
    {
        var both = new Skin();
        foreach (var from in new[] { trunk, head })
            for (int i = 0; i < from.GetBindCount(); i++)
            {
                string bone = from.GetBindName(i);
                if (bone == "") both.AddBind(from.GetBindBone(i), from.GetBindPose(i));
                else both.AddNamedBind(bone, from.GetBindPose(i));
            }
        return both;
    }

    private static IEnumerable<Part> Both(string body, Mesh trunk, string face, Mesh head, int bones, float off) =>
        Take(body, trunk, off).Concat(Take(face, head, off).Select(p => p with { Bones = [.. p.Bones.Select(b => b + bones)] }));

    private static Part[] Take(string name, Mesh mesh, float off)
    {
        if (!known.TryGetValue((name, off), out var parts)) known[(name, off)] = parts = [.. Enumerable.Range(0, mesh.GetSurfaceCount()).Select(s => Take(mesh, s, off))];
        return parts;
    }

    private static Part Take(Mesh mesh, int surface, float off)
    {
        var all = mesh.SurfaceGetArrays(surface);
        var at = all[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        List<(float Off, int[] Index)> steps = [(0, all[(int)Mesh.ArrayType.Index].AsInt32Array())];
        // Without a screen there are no steps, and the whole surface does.
        if (RenderingServer.MeshGetSurface(mesh.GetRid(), surface).TryGetValue("lods", out var coarser))
            foreach (var step in coarser.AsGodotArray<Godot.Collections.Dictionary>())
            {
                var raw = step["index_data"].AsByteArray();
                // The engine keeps short numbers as long as they are enough.
                bool brief = at.Length <= 65536;
                var index = new int[raw.Length / (brief ? 2 : 4)];
                for (int i = 0; i < index.Length; i++) index[i] = brief ? BitConverter.ToUInt16(raw, i * 2) : BitConverter.ToInt32(raw, i * 4);
                steps.Add((step["edge_length"].AsSingle(), index));
            }
        int first = steps.FindLastIndex(s => s.Off <= off);
        var places = new Dictionary<int, int>();
        foreach (int i in steps[first].Index) places.TryAdd(i, places.Count);
        int[] used = [.. places.Keys];
        T[] Of<T>(T[] from, int each)
        {
            var to = new T[used.Length * each];
            for (int i = 0; i < used.Length; i++) Array.Copy(from, used[i] * each, to, i * each, each);
            return to;
        }
        // An array that a surface does not have is nil.
        T[]? Maybe<[MustBeVariant] T>(Mesh.ArrayType type, Func<Variant, T[]> read, int each) => all[(int)type].VariantType == Variant.Type.Nil ? null : Of(read(all[(int)type]), each);
        return new(Name(mesh, surface), Of(at, 1), Maybe(Mesh.ArrayType.Normal, v => v.AsVector3Array(), 1)!, Maybe(Mesh.ArrayType.Tangent, v => v.AsFloat32Array(), 4),
            Maybe(Mesh.ArrayType.Color, v => v.AsColorArray(), 1), Maybe(Mesh.ArrayType.TexUV, v => v.AsVector2Array(), 1), Maybe(Mesh.ArrayType.TexUV2, v => v.AsVector2Array(), 1),
            Maybe(Mesh.ArrayType.Bones, v => v.AsInt32Array(), 4)!, Maybe(Mesh.ArrayType.Weights, v => v.AsFloat32Array(), 4)!,
            [.. steps[first].Index.Select(i => places[i])],
            // A coarser step uses a part of the points of the finer one.
            [.. steps.Skip(first + 1).Where(s => s.Index.All(places.ContainsKey)).Select(s => (s.Off, s.Index.Select(i => places[i]).ToArray()))]);
    }

    // The hands wear the same skin as the arms.
    private static string Name(Mesh mesh, int surface) => mesh.SurfaceGetMaterial(surface).ResourceName.Split('.')[0] is var name && name == "Hand" ? "Skin" : name;

    private static Part Merge(IEnumerable<Part> parts)
    {
        Part[] all = [.. parts];
        if (all.Length == 1) return all[0];
        var start = new int[all.Length];
        for (int i = 1; i < all.Length; i++) start[i] = start[i - 1] + all[i - 1].At.Length;
        T[]? Joined<T>(Func<Part, T[]?> of) => all.Any(p => of(p) == null) ? null : [.. all.SelectMany(p => of(p)!)];
        int[] Shifted(Func<Part, int[]> of) => [.. all.SelectMany((p, i) => of(p).Select(k => k + start[i]))];
        // Each part takes its own next step, so together they have as many as the one with the fewest.
        var steps = Enumerable.Range(0, all.Min(p => p.Coarser.Length)).Select(k => (all.Max(p => p.Coarser[k].Off), Shifted(p => p.Coarser[k].Index)));
        return new(all[0].Slot, Joined(p => p.At)!, Joined(p => p.Normal)!, Joined(p => p.Tangent), Joined(p => p.Colour), Joined(p => p.Uv), Joined(p => p.Uv2),
            Joined(p => p.Bones)!, Joined(p => p.Weights)!, Shifted(p => p.Index), [.. steps]);
    }

    private static void Add(ArrayMesh mesh, Part part)
    {
        var all = new Godot.Collections.Array();
        all.Resize((int)Mesh.ArrayType.Max);
        all[(int)Mesh.ArrayType.Vertex] = part.At;
        all[(int)Mesh.ArrayType.Normal] = part.Normal;
        if (part.Tangent != null) all[(int)Mesh.ArrayType.Tangent] = part.Tangent;
        if (part.Colour != null) all[(int)Mesh.ArrayType.Color] = part.Colour;
        if (part.Uv != null) all[(int)Mesh.ArrayType.TexUV] = part.Uv;
        if (part.Uv2 != null) all[(int)Mesh.ArrayType.TexUV2] = part.Uv2;
        all[(int)Mesh.ArrayType.Bones] = part.Bones;
        all[(int)Mesh.ArrayType.Weights] = part.Weights;
        all[(int)Mesh.ArrayType.Index] = part.Index;
        var steps = new Godot.Collections.Dictionary();
        foreach (var (off, index) in part.Coarser) steps[off] = index;
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, all, null, steps);
        // The engine reads both while .NET no longer sees a use for them. Collected in that moment they are gone under its hands: "used when there was no value for the given key",
        // and then the game is gone too. It happened once in some thirty starts.
        GC.KeepAlive(steps);
        GC.KeepAlive(all);
    }
}
