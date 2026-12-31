using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// The ground: lighting, turf, stands, crowd, advertising and video screens. tools/blender/venue.py builds the models and
// the seat list, crowd.py and grass.py the pictures. Everything here is set up once; per frame only shader values change.
internal sealed class Stadium
{
    private readonly Node3D root = new();
    private readonly ShaderMaterial net, crowd, boards, ribbon;
    private readonly Godot.Environment environment;
    private readonly DirectionalLight3D sun, house;
    // What comes back from the bright side of the ground onto people: soft, without a shadow, from where the cameras stand. A face in the shade keeps its shape, and a dark shirt does not go black.
    private readonly DirectionalLight3D back = new() { LightCullMask = People, LightSpecular = .25f, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly, RotationDegrees = new(-16, 18, 0) };
    private readonly DirectionalLight3D[] floods;
    private readonly ShaderMaterial sky;
    // The stands, the boards and the lamps as the ball, boots and eyes mirror them: one picture of all sides from the middle of the pitch, taken when the light changes.
    private readonly ReflectionProbe mirror = new()
    {
        Position = new(0, 3, 0), Size = new(150, 60, 116), BoxProjection = true, Interior = false, MaxDistance = 260, UpdateMode = ReflectionProbe.UpdateModeEnum.Once,
        AmbientMode = ReflectionProbe.AmbientModeEnum.Disabled, CullMask = Bowl | Ground, EnableShadows = false
    };
    private readonly StandardMaterial3D lamps = new() { AlbedoColor = new Color("f4f7ff"), EmissionEnabled = true, Emission = new Color("eaf1ff"), Roughness = .3f };
    private readonly Label score;
    private readonly SubViewport screen;
    private readonly float[] mood = new float[2];
    private float near;
    private ShaderMaterial? turf;
    private readonly Blades blades;
    private Occasion occasion = null!;

    public Stadium(Node3D parent)
    {
        parent.AddChild(root);
        net = Shaders.Material("net");
        crowd = Shaders.Material("crowd");
        lit.Add(crowd);
        crowd.SetShaderParameter("people", Shaders.Picture("crowd.png"));
        crowd.SetShaderParameter("masks", Shaders.Picture("crowd_masks.png"));
        var adverts = Adverts();
        boards = Led(adverts, .92f, 16, 9);
        ribbon = Led(adverts, 1, 22, 0);
        (screen, score) = Screen();
        (sun, floods, house, sky, environment) = Light();
        root.AddChild(back);
        foreach (string name in new[] { "Pitch", "Goals", "Stadium" }) Build(name);
        Seat();
        blades = new Blades(root, turf!);
        root.AddChild(mirror);
    }

    // Everything here, the light and the air included.
    public bool Shown { set => root.Visible = value; }

    // Only the light and the grass stay, for pictures of single people.
    public void Empty()
    {
        foreach (var child in root.GetChildren())
            if (child is Node3D node and not Light3D && node.Name != "Pitch") node.Visible = false;
    }

    // 0 low to 3 ultra.
    public int Detail
    {
        set
        {
            detail = value;
            blades.Detail = value;
            foreach (var many in seats) many.Visible = true;
            occasion.Visible = value > 0;
            foreach (var model in models.Values) model.Visible = true;
            environment.SsaoEnabled = value > 1;
            environment.GlowEnabled = value > 0;
            mirror.Visible = value > 0;
            sun.ShadowEnabled = true;
            sun.DirectionalShadowMaxDistance = value == 0 ? 110 : 170;
            sun.DirectionalShadowBlendSplits = value > 1;
            near = -1;
            Near(0);
            // In the evening the sun's shadow is the one that counts.
            for (int i = 0; i < 4; i++) floods[i].ShadowEnabled = !sun.Visible && (value > 1 || i % 2 == 0);
            // How many times every point of the picture looks into the map of a shadow: once and evenly, or 8 or 16 times. With fewer than 8 the edge of a shadow is a pattern of dots, which lies like a
            // net over skin and shirts. Four floodlights have four maps.
            RenderingServer.DirectionalSoftShadowFilterSetQuality(value == 0 ? RenderingServer.ShadowQuality.Hard : value > 2 && sun.Visible ? RenderingServer.ShadowQuality.SoftHigh : RenderingServer.ShadowQuality.SoftMedium);
        }
    }

    // What a quality adds to the light, and what stands here anyway, each with the way to leave it out.
    public IEnumerable<(string Name, Action Without)> Parts(int quality)
    {
        yield return ("the shadows", () => { foreach (var light in floods.Append(sun)) light.ShadowEnabled = false; });
        yield return ("the crowd and the seats", () => { foreach (var many in seats) many.Visible = false; occasion.Visible = false; });
        yield return ("the stands", () => models["Stadium"].Visible = false);
        yield return ("the pitch", () => models["Pitch"].Visible = false);
        if (quality == 0) yield break;
        yield return ("ambient occlusion", () => environment.SsaoEnabled = false);
        yield return ("glow", () => environment.GlowEnabled = false);
        yield return ("the stadium in reflections", () => mirror.Visible = false);
    }
    private readonly List<MultiMeshInstance3D> seats = [];
    private readonly Dictionary<string, Node3D> models = [];

    // Club colours for the supporters, the light ribbon and the screens.
    public void Dress(Color home, Color away)
    {
        crowd.SetShaderParameter("home", home);
        crowd.SetShaderParameter("away", away);
        ribbon.SetShaderParameter("wash", home);
        occasion.Dress(home, away);
    }

    public void Show(string text)
    {
        if (score.Text == text) return;
        score.Text = text;
        screen.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    // Spend the first quarter of the shadow map on a close subject. subject: metres to it, 0 for a wide picture.
    public void Near(float subject)
    {
        float reach = subject <= 0 || subject > 9 ? 0 : subject < 2.5f ? 4 : 12;
        if (reach == near) return;
        near = reach;
        // Every map draws everybody once more. From the stand, 50 to 90 m from play, two are enough for the sun and one for each of the floodlights.
        bool wide = reach == 0;
        // The simple renderer takes everything beyond the first of several maps to be in the shade: the whole pitch, seen from the stand.
        sun.DirectionalShadowMode = Shaders.Simple ? DirectionalLight3D.ShadowMode.Orthogonal : wide || detail == 0 ? DirectionalLight3D.ShadowMode.Parallel2Splits : DirectionalLight3D.ShadowMode.Parallel4Splits;
        sun.DirectionalShadowSplit1 = wide ? .5f : reach / sun.DirectionalShadowMaxDistance;
        foreach (var flood in floods)
        {
            flood.DirectionalShadowMode = wide ? DirectionalLight3D.ShadowMode.Orthogonal : DirectionalLight3D.ShadowMode.Parallel2Splits;
            if (!wide) flood.DirectionalShadowSplit1 = reach / flood.DirectionalShadowMaxDistance;
            // Soft by a fixed amount. Worked out from the size of the lamps, as the engine can do, it left bright dots in the shadow under every chin.
            // Counted in points of the map, and those are twice as large when one map covers everything.
            flood.ShadowBlur = wide ? .9f : 1.8f;
        }
    }

    // Whether nothing of the stands or the roof is between two points.
    public bool Clear(Vector3 from, Vector3 to)
    {
        solid ??= [.. models["Stadium"].FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().Select(m => (m.GlobalTransform.AffineInverse(), m.Mesh.GenerateTriangleMesh()))];
        return solid.All(s => s.Mesh.IntersectSegment(s.Into * from, s.Into * to).Count == 0);
    }
    private (Transform3D Into, TriangleMesh Mesh)[]? solid;

    // Once the camera is in its place.
    public void Look(Camera3D camera) => blades.Follow(camera);

    // Where a scorer celebrates, and how much the people near him surge towards him, from 0 to 1.
    public void Surge(float dt, Vector3 scorer, bool now)
    {
        surge = Mathf.MoveToward(surge, now ? 1 : 0, dt * .8f);
        crowd.SetShaderParameter("scorer", new Vector3(scorer.X, scorer.Z, surge));
    }
    private float surge;

    // home and away: how excited the supporters of each side are, from 0, quiet, to 1, a goal. impact and age: where and how long ago the ball met the net.
    public void Update(float dt, float home, float away, Vector3 impact, float age)
    {
        // Supporters rise faster than they settle.
        for (int t = 0; t < 2; t++)
        {
            float to = t == 0 ? home : away;
            mood[t] = Mathf.Lerp(mood[t], to, 1 - Mathf.Exp(-dt * (to > mood[t] ? 5 : 1.1f)));
        }
        crowd.SetShaderParameter("mood", new Vector2(mood[0], mood[1]));
        occasion.Update(new(mood[0], mood[1]));
        net.SetShaderParameter("impact", impact);
        net.SetShaderParameter("age", age);
    }

    // The light at one hour: the sun, the four floodlights, what lights the stands, the sky and the air. Around is where the sun stands in the photograph of the sky (tools/skies.py),
    // below 0 for a night without one, and Sky the light of all of that sky on level ground. On a clear day the sun gives four to five times as much. Air of density d hides
    // 1 - exp(-d x) of what lies x metres away behind its own light.
    // Turf is what the shaded grass gets from the lit pitch around it.
    private sealed record Hour(Vector3 Sun, string SunColor, float SunEnergy, float Floods, float House, string Photo, float Around, Vector3 Sky,
        string Haze, float Density, float Exposure, float Lamps, float Boards, float Spill, float Fill, Vector3 Turf, string BackColor, float Back);

    private static readonly Hour[] Hours =
    [
        // Afternoon: the sun stands over the main stand, whose roof shades the near side of the pitch.
        new(new(-46, -64, 0), "ffefd8", 3.9f, 0, .05f, "sky_afternoon.hdr", .5947f, new(.74f, .84f, 1.02f), "a9bdd3", .00025f, .84f, 1.2f, .50f, .55f, .70f, new(.45f, .42f, .12f), "dfe8ff", .55f),
        // Evening: low and warm from behind one corner, long shadows, the floodlights already on.
        new(new(-27, 62, 0), "ffcda0", 3.5f, .36f, .06f, "sky_evening.hdr", .6030f, new(.25f, .29f, .41f), "b39c8c", .00045f, 1.12f, 7, .50f, .75f, .40f, new(.16f, .15f, .04f), "cfd8f4", .42f),
        // Night: four floodlit corners, and stands lit by little more than what spills over.
        new(new(-58, -34, 0), "ffffff", 0, .94f, .34f, "sky_evening.hdr", -1, new(.012f, .018f, .034f), "26344c", .0008f, 1.02f, 14, .42f, 1.0f, .16f, new(.03f, .03f, .01f), "eef2ff", .16f)
    ];
    public static readonly string[] HourNames = ["Afternoon", "Evening", "Night"];

    // Shadows of the bowl itself fall in the sun only: the floodlights hang above everything that could be in their way.
    internal const uint Bowl = 2;
    // Everybody on and beside the pitch, for the light that is only for them.
    internal const uint People = 8;
    // The grass, which is mirrored as well, while the people on it are not.
    private const uint Ground = 4;
    private int hour = -1, detail = 2;

    public int Time
    {
        set
        {
            if (hour == value) return;
            hour = value;
            var h = Hours[value];
            sun.Visible = h.SunEnergy > 0;
            (sun.RotationDegrees, sun.LightColor, sun.LightEnergy) = (h.Sun, new Color(h.SunColor), h.SunEnergy);
            house.Visible = h.House > 0;
            house.LightEnergy = h.House;
            (back.LightColor, back.LightEnergy) = (new Color(h.BackColor), h.Back * (Shaders.Simple ? .5f : 1));
            for (int i = 0; i < floods.Length; i++) (floods[i].Visible, floods[i].LightEnergy) = (h.Floods > 0, h.Floods * Banks[i]);
            sky.SetShaderParameter("photo", Shaders.Picture(h.Photo));
            sky.SetShaderParameter("around", h.Around);
            sky.SetShaderParameter("light", h.Sky);
            sky.SetShaderParameter("ground", Bounced(h));
            // What the lit stands around the pitch send back into the shade, from all sides.
            (environment.AmbientLightColor, environment.AmbientLightEnergy) = (new Color("dcdee0"), h.Fill);
            foreach (var stands in lit) stands.SetShaderParameter("spill", Vector3.One * h.Spill);
            // And grass gets too little of the sky from it.
            var fill = h.Turf + (Shaders.Simple ? Vector3.One * 3.5f : default);
            turf!.SetShaderParameter("fill", fill);
            blades.Fill = h.Turf + (Shaders.Simple ? Vector3.One * 1.6f : default);
            environment.FogLightColor = new Color(h.Haze);
            environment.FogDensity = h.Density;
            environment.TonemapExposure = h.Exposure * (Shaders.Simple ? 1.12f : 1);
            lamps.EmissionEnergyMultiplier = h.Lamps;
            boards.SetShaderParameter("glare", h.Boards);
            ribbon.SetShaderParameter("glare", h.Boards);
            // A probe takes its picture again whenever it has moved.
            mirror.Position = new(0, 3 + .01f * value, 0);
            Detail = detail;
        }
    }

    // The light that comes from below and fills the shade under chins and brows: what falls on level ground, from the sun, the four floodlights and the sky, times the
    // share that the ground returns. A matt surface sends it evenly to all sides (Lambert). Below him a man sees grass (GREEN in turf.gdshaderinc), and towards the edges
    // boards, concrete and people. Half and half of both is by eye: the engine has one such light for the pitch and the stands.
    private static readonly Vector3 Grass = new(.062f, .118f, .024f), Around = new(.10f, .10f, .10f);
    private static Vector3 Bounced(Hour h)
    {
        var light = Linear(h.SunColor) * h.SunEnergy * Mathf.Sin(Mathf.DegToRad(-h.Sun.X)) + Linear(FloodColor) * h.Floods * 4 * Mathf.Sin(Mathf.DegToRad(FloodDrop)) + h.Sky;
        return light * (Grass + Around) / 2;
    }
    private static Vector3 Linear(string color)
    {
        var c = new Color(color).SrgbToLinear();
        return new(c.R, c.G, c.B);
    }

    // How steeply the floodlights shine down, in degrees. Real ones have 4200 to 6200 K (UEFA Stadium Lighting Guide 2023), and the cameras are balanced to
    // them, so that on television they are white.
    private const float FloodDrop = 44;
    // The banks are never alike, and the difference is what gives a face and a shirt their shape at night. They add up to four.
    private static readonly float[] Banks = [1.65f, 1.15f, .50f, .70f];
    private const string FloodColor = "ffffff";

    private (DirectionalLight3D, DirectionalLight3D[], DirectionalLight3D, ShaderMaterial, Godot.Environment) Light()
    {
        var sun = new DirectionalLight3D
        {
            // Soft by a fixed amount, like the floodlights below. Worked out from the size of the sun it takes up to 96 looks into the map for every point of the picture.
            ShadowEnabled = true,
            DirectionalShadowSplit2 = .30f,
            DirectionalShadowSplit3 = .52f,
            ShadowBias = .03f,
            ShadowNormalBias = 1.1f,
            ShadowBlur = 1.1f
        };
        root.AddChild(sun);
        // Four banks of lamps under the roof, one over each corner. Each throws a pale shadow of its own.
        var floods = new DirectionalLight3D[4];
        for (int i = 0; i < 4; i++)
        {
            floods[i] = new DirectionalLight3D
            {
                RotationDegrees = new(-FloodDrop, 52 + (i / 2 * 180) + (i % 2 * 76), 0),
                LightColor = new Color(FloodColor),
                LightCullMask = ~Bowl,
                SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly,
                ShadowEnabled = true,
                ShadowCasterMask = ~Bowl,
                DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits,
                DirectionalShadowSplit1 = .4f,
                DirectionalShadowMaxDistance = 130,
                ShadowBias = .04f,
                ShadowNormalBias = 1.2f,
                Visible = false
            };
            root.AddChild(floods[i]);
        }
        // What the lamps spill into the stands.
        var house = new DirectionalLight3D
        {
            RotationDegrees = new(-62, 20, 0),
            LightColor = new Color("dfe8ff"),
            LightCullMask = Bowl,
            SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly,
            Visible = false
        };
        root.AddChild(house);
        // The lamps in the ceiling of the players' tunnel.
        root.AddChild(new OmniLight3D { Position = new(0, 1.5f, -45), OmniRange = 9, LightEnergy = 1.4f, LightSpecular = 0, LightColor = new Color("fff1dc") });
        var sky = Shaders.Material("sky");
        var result = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = sky, RadianceSize = Sky.RadianceSizeEnum.Size128, ProcessMode = Sky.ProcessModeEnum.Quality },
            // Three parts of the light in the shade come from the sky, one from the stands and the pitch around. Only that one has an energy of its own.
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = .75f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            // The simple renderer has more contrast of its own: with as much on top faces were burnt and eyes were black holes.
            TonemapAgxContrast = Shaders.Simple ? 1 : 1.43f,
            // AgX takes colour out of whatever is bright, and with it the difference between two kits.
            AdjustmentEnabled = true,
            AdjustmentSaturation = 1.04f,
            SsaoEnabled = true,
            SsaoRadius = .55f,
            SsaoIntensity = 2.6f,
            SsaoPower = 1.5f,
            SsaoLightAffect = .18f,
            GlowEnabled = true,
            GlowIntensity = .35f,
            GlowBloom = .02f,
            GlowHdrThreshold = 1.4f,
            FogEnabled = true,
            FogSkyAffect = 0
        };
        root.AddChild(new WorldEnvironment { Environment = result });
        return (sun, floods, house, sky, result);
    }

    private void Build(string name)
    {
        var model = GD.Load<PackedScene>($"res://models/{name}.glb").Instantiate<Node3D>();
        root.AddChild(models[name] = model);
        foreach (MeshInstance3D mesh in model.FindChildren("*", "MeshInstance3D", true, false))
            for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
                mesh.SetSurfaceOverrideMaterial(i, Surface(mesh.Mesh.SurfaceGetMaterial(i).ResourceName));
        if (name == "Stadium")
            foreach (MeshInstance3D mesh in model.FindChildren("*", "MeshInstance3D", true, false)) mesh.Layers = Bowl;
        if (name == "Pitch")
            foreach (MeshInstance3D mesh in model.FindChildren("*", "MeshInstance3D", true, false))
            {
                mesh.Layers |= Ground;
                Level(mesh);
            }
    }

    // The grass gets a mesh of its own, without a shadow. It lies below everything, so it cannot throw one on anything, but it would fill every map of every light.
    private static void Level(MeshInstance3D pitch)
    {
        var all = pitch.Mesh;
        ArrayMesh grass = new(), rest = new();
        List<Material> worn = [];
        MeshInstance3D? lawn = null;
        for (int i = 0; i < all.GetSurfaceCount(); i++)
        {
            bool turf = all.SurfaceGetMaterial(i).ResourceName == "Turf";
            (turf ? grass : rest).AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, all.SurfaceGetArrays(i));
            var material = pitch.GetSurfaceOverrideMaterial(i);
            if (turf) lawn = new() { Mesh = grass, MaterialOverride = material, Layers = pitch.Layers, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            else worn.Add(material);
        }
        if (lawn == null) return;
        pitch.Mesh = rest;
        for (int i = 0; i < worn.Count; i++) pitch.SetSurfaceOverrideMaterial(i, worn[i]);
        pitch.AddChild(lawn);
    }

    private Material Surface(string name) => name switch
    {
        "Turf" => turf = Turf(),
        "Net" => net,
        "Boards" => boards,
        "Ribbon" => ribbon,
        "Flag" => Shaders.Material("flag"),
        "Glass" => Shaders.Material("glass"),
        "Screen" => new StandardMaterial3D { AlbedoColor = Colors.Black, EmissionEnabled = true, EmissionTexture = screen.GetTexture(), EmissionEnergyMultiplier = 1.3f, Roughness = .4f },
        "Lamp" => lamps,
        "Post" => new StandardMaterial3D { AlbedoColor = new Color("f3f5f6"), Roughness = .28f, ClearcoatEnabled = true },
        "Pole" => new StandardMaterial3D { AlbedoColor = new Color("f0c21b"), Roughness = .5f },
        "Skylight" => new StandardMaterial3D { AlbedoColor = new Color(.80f, .88f, .93f, .42f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = .3f, CullMode = BaseMaterial3D.CullModeEnum.Disabled },
        "Shelter" => new StandardMaterial3D { AlbedoColor = new Color(.62f, .74f, .80f, .28f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = .08f, CullMode = BaseMaterial3D.CullModeEnum.Disabled },
        // What can be seen of the lit concourse through a stair mouth or a door.
        "Mouth" => new StandardMaterial3D { AlbedoColor = new Color("1b1917"), Roughness = .9f, EmissionEnabled = true, Emission = new Color("ffd9a8"), EmissionEnergyMultiplier = .045f },
        "Dark" => new StandardMaterial3D { AlbedoColor = new Color("0c0e11"), Roughness = .8f },
        "Bench" => new StandardMaterial3D { AlbedoColor = new Color("16191f"), Roughness = .42f },
        "Concrete" => Structure("8b8a86", .92f, .6f),
        "Stair" => Structure("8f8d86", .9f, .5f),
        "Wall" => Structure("9b9ea2", .8f, .4f),
        "Cladding" => Structure("59616c", .55f, .25f),
        "Roof" => Structure("d3d7dc", .6f, .18f),
        "Track" => Structure("6e7378", .95f, .5f),
        "Truss" => Structure("dfe3e7", .45f, .08f),
        "Steel" => Structure("8f969e", .4f, .08f, .6f),
        _ => throw new InvalidOperationException("No surface for " + name)
    };

    // Everything in the stands that the lamps spill light on: see spill.gdshaderinc.
    private readonly List<ShaderMaterial> lit = [];
    private ShaderMaterial Structure(string color, float roughness, float grime, float metallic = 0)
    {
        var m = Shaders.Material("structure");
        lit.Add(m);
        m.SetShaderParameter("tint", new Color(color));
        m.SetShaderParameter("roughness", roughness);
        m.SetShaderParameter("grime", grime);
        m.SetShaderParameter("metallic", metallic);
        m.SetShaderParameter("detail", Shaders.Picture("concrete.jpg"));
        return m;
    }

    private static ShaderMaterial Turf()
    {
        var m = Shaders.Material("turf");
        m.SetShaderParameter("blades", Shaders.Picture("grass.jpg"));
        m.SetShaderParameter("bumps", Shaders.Picture("grass_normal.jpg"));
        m.SetShaderParameter("ground", Shaders.Picture("ground.jpg"));
        return m;
    }

    private static ShaderMaterial Led(Texture2D adverts, float height, float span, float hold)
    {
        var m = Shaders.Material("boards");
        m.SetShaderParameter("adverts", adverts);
        m.SetShaderParameter("height", height);
        m.SetShaderParameter("span", span);
        m.SetShaderParameter("hold", hold);
        return m;
    }

    private SubViewport Page(int width, int height)
    {
        var page = new SubViewport { Size = new(width, height), Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
        root.AddChild(page);
        return page;
    }

    // Eight invented sponsors, one strip each.
    private ViewportTexture Adverts()
    {
        const int width = 2048, strip = 128;
        (string Text, string Back, string Ink)[] sponsors =
        [
            ("NORTHGATE BANK", "0b2a5b", "ffffff"), ("VOLTRA ENERGY", "f4c20d", "14171d"), ("MERIDIAN AIR", "b3122a", "ffffff"), ("", "ffffff", "195f33"),
            ("ARDEN TYRES", "e8e9ea", "15181d"), ("LUMEN MOBILE", "0f7a5f", "ffffff"), ("CASTELL COFFEE", "3b2115", "f2dcc0"), ("POLAR SPRING", "0a6fb5", "ffffff")
        ];
        var page = Page(width, strip * sponsors.Length);
        var font = GD.Load<Font>("res://fonts/Print.ttf");
        for (int i = 0; i < sponsors.Length; i++)
        {
            var (text, back, ink) = sponsors[i];
            page.AddChild(new ColorRect { Color = new Color(back), Position = new(0, i * strip), Size = new(width, strip) });
            for (int k = 0; k < 2; k++)
            {
                // The game's own board has its mark and name.
                if (text == "")
                {
                    var (mark, word) = (GD.Load<Texture2D>("res://textures/mark.png"), GD.Load<Texture2D>("res://textures/word.png"));
                    const float high = 92;
                    float x = k * width / 2 + 200;
                    Picture(mark, x);
                    Picture(word, x + high * mark.GetWidth() / mark.GetHeight());
                    void Picture(Texture2D what, float left) => page.AddChild(new Sprite2D
                    {
                        Texture = what, Centered = false, Modulate = new Color(ink), Position = new(left, i * strip + (strip - high) / 2), Scale = Vector2.One * high / what.GetHeight()
                    });
                    continue;
                }
                page.AddChild(new ColorRect { Color = new Color(ink), Position = new(k * width / 2 + 34, i * strip + 40), Size = new(48, 48), Rotation = i % 3 * .26f });
                Print(page, text, font, 104, new(k * width / 2 + 110, i * strip), new(width / 2 - 130, strip), new Color(ink));
            }
        }
        return page.GetTexture();
    }

    private (SubViewport, Label) Screen()
    {
        var page = Page(832, 396);
        page.AddChild(new ColorRect { Color = Palette.Night, Size = new(832, 396) });
        var label = Print(page, "", GD.Load<Font>("res://fonts/Figures.ttf"), 118, Vector2.Zero, new(832, 396), Colors.White, true);
        return (page, label);
    }

    private static Label Print(Node page, string text, Font font, int size, Vector2 at, Vector2 box, Color ink, bool centre = false)
    {
        var label = new Label { Text = text, Position = at, Size = box, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = centre ? HorizontalAlignment.Center : HorizontalAlignment.Left };
        label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", ink);
        page.AddChild(label);
        return label;
    }

    // One seat and one spectator card per place, in sectors around the bowl so that those behind the camera are skipped.
    private void Seat()
    {
        const string path = "res://models/Seats.bin";
        const int sectors = 14, stride = 16;
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read) ?? throw new InvalidOperationException(path);
        if (file.GetBuffer(4).GetStringFromAscii() != "SEAT") throw new InvalidOperationException("Not a seat list: " + path);
        int count = (int)file.Get32();
        var raw = file.GetBuffer(count * 10L);
        var places = new List<float>[sectors];
        for (int s = 0; s < sectors; s++) places[s] = new List<float>(count / sectors * stride * 2);
        var rng = new Random(116);
        var loud = new List<(Vector3, bool)>();
        for (int i = 0; i < count; i++)
        {
            float Metres(int k) => BitConverter.ToInt16(raw, i * 10 + k * 2) / 100f;
            float x = Metres(0), y = Metres(1), z = Metres(2), turn = Metres(3) / 100 * Mathf.Tau, sky = raw[i * 10 + 8] / 255f;
            int row = raw[i * 10 + 9];
            float cos = Mathf.Cos(turn), sin = Mathf.Sin(turn), angle = Mathf.Atan2(z, x) / Mathf.Tau + .5f;
            // The away supporters have the corner beside their bench, across from the camera.
            bool visitors = angle is > .30f and < .385f;
            // Flags are swung in the lower tier behind the home goal and among the visitors.
            if (y < 13 && y > 3 && (visitors ? i % 53 == 0 : x < -59 && Mathf.Abs(z) < 26 && i % 47 == 0)) loud.Add((new(x, y, z), visitors));
            places[Math.Min((int)(angle * sectors), sectors - 1)].AddRange([cos, 0, sin, x, 0, 1, 0, y, -sin, 0, cos, z,
                rng.NextSingle(), sky, visitors ? 1 : 0, rng.NextSingle()]);
        }
        occasion = new Occasion(root, loud);
        var chair = Chair();
        var card = new QuadMesh { Size = new(1.05f, 2.1f), CenterOffset = new(0, 1.05f, 0) };
        var seat = Shaders.Material("seat");
        lit.Add(seat);
        foreach (var sector in places)
        {
            var buffer = sector.ToArray();
            Spread(chair, seat, buffer);
            // Cards turn to the camera, so their box is a little wider than their places.
            Spread(card, crowd, buffer).ExtraCullMargin = 1;
        }
    }

    private MultiMeshInstance3D Spread(Mesh mesh, Material material, float[] buffer)
    {
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = buffer.Length / 16 };
        many.Buffer = buffer;
        var result = new MultiMeshInstance3D { Multimesh = many, MaterialOverride = material, Layers = Bowl, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        root.AddChild(result);
        seats.Add(result);
        return result;
    }

    // A tip-up seat: a pan and a back, facing +z. There are 37 000 of them, so not a point more than that takes.
    private static ArrayMesh Chair()
    {
        (Vector3 Low, Vector3 High)[] faces = [(new(.22f, .46f, .24f), new(.22f, .45f, -.17f)), (new(.22f, .47f, -.17f), new(.22f, .84f, -.25f))];
        var mirrored = new Vector3(-1, 1, 1);
        List<Vector3> points = [], normals = [];
        List<int> index = [];
        foreach (var (low, high) in faces)
        {
            Vector3 a = low * mirrored, b = high * mirrored;
            foreach (int k in new[] { 0, 1, 2, 0, 2, 3 }) index.Add(points.Count + k);
            points.AddRange([a, b, high, low]);
            normals.AddRange(Enumerable.Repeat((high - a).Cross(b - a).Normalized(), 4));
        }
        var all = new Godot.Collections.Array();
        all.Resize((int)Mesh.ArrayType.Max);
        all[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        all[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        all[(int)Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, all);
        return mesh;
    }
}
