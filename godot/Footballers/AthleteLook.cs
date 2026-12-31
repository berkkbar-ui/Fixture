using Godot;
using FootballSim;
using System;
using System.Collections.Generic;

// Beside the pitch: the colour of jacket and trousers and that of the shoulders, whose crest is on the chest, and whether he is the coach.
internal sealed record Tracksuit(Color Cloth, Color Yoke, int Side, bool Coach);

// What a man looks like: his head, his build, his kit. Heads and bodies are separate models, and every head fits every body (tools/blender/heads.py).
internal sealed partial class Athlete
{
    // Whose head it is, by club and shirt number: numbers of MEN and MIXED in tools/blender. 72 men have 36 heads, each of them twice: once in the first or second club and once in the third or
    // fourth. First elevens of two clubs share two heads at most, and nobody plays beside a man who was made from the same photograph.
    internal static readonly int[][] Heads =
    [
        [34, 13, 11, 20, 35, 33, 19, 12, 0, 17, 25, 14, 27, 31, 10, 16, 23, 18],
        [15, 26, 7, 22, 2, 3, 1, 9, 24, 8, 29, 5, 21, 30, 32, 28, 4, 6],
        [19, 3, 10, 23, 4, 7, 6, 5, 18, 28, 35, 12, 0, 29, 24, 13, 26, 25],
        [31, 21, 17, 15, 27, 32, 16, 14, 30, 11, 22, 34, 33, 2, 1, 20, 8, 9]
    ];
    internal const int Men = 36;
    private const string Fair = "0 1 3 4 7 8 14 15 18 19 20 21 23 24 32 35";
    // The third and the fourth club see most heads for a second time: with hair of another colour, cut shorter, and skin that has seen more or less of the sun.
    private static readonly (Vector3 Fair, Vector3 Brown, float Tan)[] Twins =
    [
        (Vector3.One, Vector3.One, 1), (Vector3.One, Vector3.One, 1), (new(1.34f, 1.22f, 1.02f), new(1.35f, 1.15f, 1), 1.05f), (new(.55f, .50f, .48f), new(.7f, .7f, .75f), .93f),
        // The officials and the coaches, whose heads may be those of men on a bench.
        (new(.42f, .38f, .36f), new(1.5f, 1.3f, 1.1f), 1.08f)
    ];
    // And nobody has quite the same colour of hair as the next: a little darker, lighter, or more red.
    private static readonly Vector3[] Shades = [Vector3.One, new(.72f, .72f, .74f), new(1.22f, 1.16f, 1.08f), new(1.22f, .98f, .82f), new(.88f, .86f, .84f), new(1.10f, 1.02f, .92f)];
    private static readonly Color[] EyeColours = [new("2b180d"), new("3d2614"), new("4b4227"), new("3a4e5c"), new("434f49"), new("4c331b"), new("5d7a8c")];
    // The outfield bodies of BODIES in footballer.py: how tall in metres and how strong, 0 to 1. Goalkeepers have two of their own, with gloves.
    private static readonly (int Body, float Tall, float Strong)[] Builds = [(0, 1.80f, .5f), (1, 1.87f, .5f), (2, 1.70f, .4f), (3, 1.89f, .95f), (5, 1.77f, .15f), (6, 1.74f, .85f), (7, 1.83f, .85f), (8, 1.91f, .2f)];
    private static readonly int[] Keepers = [4, 9];

    private Node3D? model;
    private MeshInstance3D mesh = null!, head = null!;
    private string[] slots = [], headSlots = [];
    // What stands for both while he is small in the picture, and what throws his shadow then: see Light.
    private MeshInstance3D light = null!, cast = null!;
    private string[] lightSlots = [];
    private bool small;
    // Which body and head he has, which twin of that head he is, and a number of his own for everything that makes him differ from others.
    private int build = -1, face = -1, twin, self;
    // Whether he wears a shirt with long sleeves: goalkeepers, and one in four of the others.
    private bool sleeves;

    // Turn into a man of a club, by his shirt number, or without a club into somebody else. A club's men look the same in every match, wherever they play.
    public void Become(int club, int number, int? stranger = null)
    {
        self = club < 0 ? 200 + number : club * 20 + number;
        body.Resize(.980f + self * 13 % 9 * .005f);
        twin = club < 0 ? Twins.Length - 1 : club;
        var man = club < 0 ? null : Squads.Clubs[club].Players[number - 1];
        bool long_ = man != null && (man.Keeper || self * 11 % 4 == 0);
        Assemble(man == null ? Builds[number % 2].Body : man.Keeper ? Keepers[(club + number / 11) % 2] : Built(man), stranger ?? (club < 0 ? number % Men : Heads[club][number - 1]), long_);
    }
    // The number on his back.
    public int Number => self % 20;

    // A head for the officials and the coaches: one that nobody in either squad has, and then one of somebody on a bench, the last ones first. No two of them get the same.
    public static int Stranger(Fixture fixture, int which)
    {
        var worn = new int[Men];
        foreach (var team in fixture.Teams)
        {
            foreach (var man in team.Bench) worn[Heads[team.Club][man.Number - 1]] = Math.Max(worn[Heads[team.Club][man.Number - 1]], 100 - man.Number);
            foreach (var man in team.Players) worn[Heads[team.Club][man.Number - 1]] = 100;
        }
        var order = new int[Men];
        for (int i = 0; i < Men; i++) order[i] = i;
        Array.Sort(order, (a, b) => (worn[a], a).CompareTo((worn[b], b)));
        return order[which % Men];
    }

    // Those who win headers are tall and those who win duels are strong.
    private static int Built(Profile man)
    {
        // Chance has a say as well, or a squad would look like brothers: the same for him in every match.
        int dice = (man.Number * 7919 + man[Stat.Heading] * 31 + man[Stat.Strength]) % 97;
        float tall = 1.81f + ((man[Stat.Heading] + man[Stat.Jumping]) / 2f - 70) * .0040f + (dice % 13 - 6) * .009f, strong = Mathf.Clamp((man[Stat.Strength] - 52) / 36f + (dice % 7 - 3) * .09f, 0, 1);
        int best = 0;
        float miss = 99;
        foreach (var (build, t, s) in Builds)
        {
            float off = Mathf.Abs(t - tall) * 9 + Mathf.Abs(s - strong);
            if (off < miss) (best, miss) = (build, off);
        }
        return best;
    }

    // Bodies and heads stay loaded once somebody has worn them. Loading one again while .NET throws its old copy away fails: "Handle is not initialized" (Godot 4.8).
    private static readonly Dictionary<string, PackedScene> models = [];
    private static Node3D Model(string name)
    {
        if (!models.TryGetValue(name, out var scene)) models[name] = scene = GD.Load<PackedScene>($"res://models/{name}.glb");
        return scene.Instantiate<Node3D>();
    }

    private void Assemble(int newBuild, int newFace, bool newSleeves)
    {
        if (build == newBuild && face == newFace && sleeves == newSleeves) return;
        (build, face, sleeves) = (newBuild, newFace, newSleeves);
        if (model != null)
        {
            node.RemoveChild(model);
            model.QueueFree();
        }
        string figure = $"Body{build}{(sleeves ? "L" : "")}";
        model = Model(figure);
        node.AddChild(model);
        mesh = (MeshInstance3D)model.FindChildren("*", "MeshInstance3D", true, false)[0];
        // The rig measures itself, so contacts stay exact whatever his size.
        rig = new Rig(model);
        head = Attach(Model($"Head{face}"), rig.Skeleton, Necks[build]);
        // Dives and jumps leave the box of the rest pose.
        var box = mesh.CustomAabb = head.CustomAabb = new Aabb(new(-1.6f, -.2f, -1.6f), new(3.2f, 3, 3.2f));
        (slots, headSlots) = (Slots(mesh), Slots(head));
        var (whole, named) = Light.Body(figure, mesh.Mesh, $"Head{face}", head.Mesh, mesh.Skin.GetBindCount());
        var shadow = Light.Shadow(figure, mesh.Mesh, $"Head{face}", head.Mesh, mesh.Skin.GetBindCount());
        // One skin for all of them: the engine works out every bone again for each.
        var skin = mesh.Skin = Light.Skin(mesh.Skin, head.Skin);
        rig.Skeleton.AddChild(light = new() { Mesh = whole, Skin = skin, CustomAabb = box, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        rig.Skeleton.AddChild(cast = new() { Mesh = shadow, Skin = skin, CustomAabb = box, CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly, MaterialOverride = Dark });
        light.Skeleton = cast.Skeleton = new("..");
        // People have a light of their own, see Stadium.
        mesh.Layers = head.Layers = light.Layers = 1 | Stadium.People;
        lightSlots = named;
        Change(small);
        strikes.Clear();
        dirt = -1;
        FindFace();
        FindDrapes();
        foreach (var gait in Gaits) rig.FindSteps(gait, Vector3.Forward);
        foreach (var gait in new[] { Upright, Driving, Loose, Easy, Stroll, Bend, Launch }) rig.FindSteps(gait, Vector3.Forward);
        rig.FindSteps(WalkBack, Vector3.Back);
        rig.FindSteps(JogBack, Vector3.Back);
        rig.FindSteps(StepRight, Vector3.Right);
        rig.FindSteps(Shuffle, Vector3.Right);
    }

    // How much wider the neck of each body is than that of the first, as BODIES in footballer.py has it.
    private static readonly float[] Necks = [0, 0, -.03f, .06f, 0, -.05f, .05f, .04f, -.04f, 0];

    // The library's heads measure 24.4 cm from the chin to the crown, and men of 1.80 m have 23.4 (ANSUR II). But over a loose shirt and the shoulders of an athlete a head of that size looks like
    // that of a smaller man, and faces are what one knows people by: so they are larger than life.
    private const float Skull = 1.06f;

    // Puts a head on the neck of a body. It was made on that of the first body, so it moves as far as the necks are apart, grows as the head of this one does, and its neck
    // gets as wide as the collar around it, a little more than it was made for the skull that is larger than life.
    private static MeshInstance3D Attach(Node3D from, Skeleton3D onto, float wider)
    {
        var part = (MeshInstance3D)from.FindChildren("*", "MeshInstance3D", true, false)[0];
        var own = (Skeleton3D)from.FindChildren("*", "Skeleton3D", true, false)[0];
        Vector3 there = Joint(onto, "Neck"), here = Joint(own, "Neck"), middle = new(0, 0, -.012f);
        float size = there.DistanceTo(Joint(onto, "Head")) / here.DistanceTo(Joint(own, "Head"));
        var girth = Basis.FromScale(new(1.03f + wider, 1, 1.03f + wider));
        var skin = new Skin();
        for (int i = 0; i < part.Skin.GetBindCount(); i++)
        {
            string bone = part.Skin.GetBindName(i);
            // The neck about its axis, and the skull about the joint that it nods on.
            var place = bone switch { "Neck" => About(girth, middle), "Head" => About(Basis.FromScale(Vector3.One * Skull), Joint(own, "Head") - here), _ => Transform3D.Identity };
            place = new Transform3D(Basis.FromScale(Vector3.One * size), there) * place * new Transform3D(Basis.Identity, -here);
            skin.AddNamedBind(bone, onto.GetBoneGlobalRest(onto.FindBone(bone)).AffineInverse() * place);
        }
        part.GetParent().RemoveChild(part);
        part.Owner = null;
        from.QueueFree();
        onto.AddChild(part);
        part.Transform = Transform3D.Identity;
        part.Skin = skin;
        part.Skeleton = new("..");
        return part;

        static Transform3D About(Basis how, Vector3 point) => new(how, point - how * point);
        static Vector3 Joint(Skeleton3D of, string bone) => of.GetBoneGlobalRest(of.FindBone(bone)).Origin;
    }

    private static string[] Slots(MeshInstance3D of)
    {
        var names = new string[of.Mesh.GetSurfaceCount()];
        for (int s = 0; s < names.Length; s++) names[s] = of.Mesh.SurfaceGetMaterial(s).ResourceName.Split('.')[0];
        return names;
    }

    private static readonly StandardMaterial3D Dark = new();

    // points: how many of the picture's points a metre at his place takes. From close by he is his full self.
    public void Fit(float points)
    {
        // Between the two he stays as he is, or a camera that stands on the border would change him all the time.
        if (points < (small ? 110 : 95) != small) Change(!small);
    }

    // Whether he throws a shadow while he is small in the picture.
    public bool Shaded
    {
        set
        {
            if (shaded == value) return;
            shaded = value;
            cast.Visible = small && shaded;
        }
    }
    private bool shaded = true;

    private void Change(bool to)
    {
        small = to;
        light.Visible = small;
        cast.Visible = small && shaded;
        mesh.Visible = head.Visible = !small;
        // Only the one that is shown hears about eyes and faces.
        eyesShown = new(9, 9);
        (armsShown, legsShown) = (new(9, 9, 9, 9), new(9, 9, 9, 9));
        Array.Fill(shown, -1);
    }

    // Sweat and grass stains, 0 to 1. Some fall more often than others.
    public void Soil(float share)
    {
        share *= id >= 22 ? .25f : .55f + self * 7 % 11 * .045f;
        if (Mathf.Abs(share - dirt) < .01f) return;
        dirt = share;
        mesh.SetInstanceShaderParameter("dirt", share);
        head.SetInstanceShaderParameter("dirt", share);
        light.SetInstanceShaderParameter("dirt", share);
    }

    // Dress a player of a club, or an official when there is no club. glaring: the colour of a goalkeeper, or null for the others. captain: whether he wears the
    // armband. beside: what somebody beside the pitch wears.
    public void Kit(Club? club, Color? glaring, Texture2D letters, bool captain = false, Tracksuit? beside = null)
    {
        ResetPose();
        bool keeper = glaring != null, plain = keeper || club == null;
        var suit = beside?.Cloth;
        var shirt = glaring ?? club?.Shirt ?? suit ?? Club.Official;
        var shorts = club == null ? suit ?? new Color("15171b") : keeper ? shirt.Darkened(.55f) : club.Shorts;
        // A coach is twenty years older than his players, and his hair shows it.
        float grey = beside is { Coach: true } ? .6f : 0;
        bool fair = $" {Fair} ".Contains($" {face} ");
        var dye = (fair ? Twins[twin].Fair : Twins[twin].Brown) * Shades[self * 5 % Shades.Length];
        int[] eyes = fair ? [3, 4, 6, 2] : [1, 5, 2];
        var worn = new Dictionary<string, Material>();
        foreach (var (on, names) in new[] { (mesh, slots), (head, headSlots), (light, lightSlots) })
            for (int s = 0; s < names.Length; s++)
            {
                string slot = names[s] == "Hand" ? "Skin" : names[s];
                if (!worn.TryGetValue(slot, out var material)) worn[slot] = material = Of(slot);
                on.SetSurfaceOverrideMaterial(s, on == head && slot == "Head" ? Haired((ShaderMaterial)material, dye, grey) : material);
            }

        Material Of(string slot) => slot switch
        {
            "Shirt" => Cloth(0),
            "Shorts" => Cloth(1),
            "Socks" => Cloth(2),
            "Boots" => Boots(suit != null),
            "Glove" => Made("glove", ("colour", shirt), ("relief", Shaders.Picture("limbs_relief.png")), ("grain", Shaders.Picture("concrete.jpg"))),
            "Skin" => Made("skin", ("limbs", Shaders.Picture("limbs.png")), ("relief", Shaders.Picture("limbs_relief.png")), ("grain", Shaders.Picture("concrete.jpg")), ("colours", Shaders.Picture($"head{face}.webp")), ("tan_", Twins[twin].Tan), ("suited", suit != null), ("suit", shorts)),
            "Eye" => Made("eye", ("colour", EyeColours[eyes[(face * 5 + twin) % eyes.Length]]), ("seed", self * 1.7f)),
            "Strands" => Made("strands", ("colours", Shaders.Picture($"head{face}_hair.webp")), ("dye", dye), ("grey", grey)),
            "Head" => Made("head", ("colours", Shaders.Picture($"head{face}.webp")), ("relief", Shaders.Picture($"head{face}_relief.webp")), ("dye", dye), ("grey", grey), ("tan_", Twins[twin].Tan)),
            _ => throw new InvalidOperationException("Nothing to wear for " + slot)
        };

        Material Cloth(int part)
        {
            var second = beside?.Yoke ?? (plain ? shirt.Lerp(Colors.Black, .45f) : club!.Second);
            var trim = plain ? shirt.Darkened(.72f) : club!.Trim;
            var print = !plain ? club!.Print : Readable(shirt);
            string cut = part == 1 ? "shorts" : sleeves ? "long" : "shirt";
            Texture2D Drape(string pose) => part == 2 ? Shaders.Picture("folds_shorts_stand.png") : Shaders.Picture($"folds_{cut}_{pose}.png");
            return Made("cloth",
                ("part", part), ("primary", part == 1 ? shorts : part == 2 ? plain ? shorts : shirt.Darkened(.06f) : shirt), ("secondary", second), ("trim", part == 1 ? shirt : trim),
                ("print", part == 1 ? Readable(shorts) : print), ("stand", Drape("stand")), ("run", Drape("run")), ("raise", Drape("up")), ("bow", Drape("crouch")),
                ("seams", Shaders.Picture($"seams_{(part == 2 ? "shorts" : cut)}.png")), ("sheet", Shaders.Picture($"kit{(plain ? Club.KeeperSheet : club!.Index)}.png")),
                ("bands", plain ? new Vector3(0, .010f, 0) : club!.Bands), ("letters", letters), ("grain", Shaders.Picture("concrete.jpg")),
                ("outline", print.Luminance > .5f ? trim.Darkened(.2f) : second.Luminance > .5f ? second : shirt),
                ("cell", Shirts.Place(id)), ("badge", Shirts.Place(Shirts.Badge + (beside?.Side ?? id / 11 % 2))), ("suited", suit != null), ("lettered", club != null),
                ("captain", captain), ("long_sleeves", part == 0 && sleeves), ("seed", self * .37f));
        }
    }
    // The skin of the head with its hair in layers over it.
    private const int HairLayers = 6;
    private Material Haired(ShaderMaterial skin, Vector3 dye, float grey)
    {
        var scalp = (ShaderMaterial)skin.Duplicate();
        Material last = scalp;
        for (int k = 1; k <= HairLayers; k++)
        {
            var layer = Made("hair", ("colours", Shaders.Picture($"head{face}.webp")), ("dye", dye), ("grey", grey), ("layer", k / (float)HairLayers));
            last.NextPass = layer;
            last = layer;
        }
        return scalp;
    }

    private static Color Readable(Color on) => on.Luminance > .42f ? new("10141c") : new("fbfbf6");

    // What is sold to professionals: loud colours, and now and then black or white leather. Each man has his own pair.
    private static readonly (string Upper, string Accent, string Sole, float Leather)[] Pairs =
    [
        ("14161a", "e9e9e4", "1a1c20", 1), ("e6e6e0", "15171b", "c9c9c2", 1), ("e8501c", "1a1c22", "20232a", 0), ("c8e234", "15181d", "23262c", 0), ("18a4d4", "f0f0ea", "e4e4de", 0),
        ("d92a63", "f0f0ea", "1c1f24", 0), ("eceae4", "d8321f", "d8321f", 0), ("1b2a52", "e8c23a", "e8c23a", 0), ("26282d", "39d0b4", "1a1c20", 0)
    ];

    private Material Boots(bool trainers)
    {
        var (upper, accent, sole, leather) = trainers ? ("1c1e23", "e9e9e4", "e4e4de", 0) : Pairs[(self * 5 + 2) % Pairs.Length];
        return Made("boots", ("upper", new Color(upper)), ("accent", new Color(accent)), ("sole", new Color(sole)), ("leather", leather), ("grain", Shaders.Picture("concrete.jpg")));
    }
    private static ShaderMaterial Made(string shader, params ReadOnlySpan<(string Name, Variant Value)> settings)
    {
        var made = Shaders.Material(shader);
        foreach (var (name, value) in settings) made.SetShaderParameter(name, value);
        return made;
    }
}
