using Godot;
using FootballSim;
using System;

internal sealed class StadiumAudio
{
    // The stadium all around, and the ticks of the menus.
    private readonly AudioStreamPlayer murmur, singing, step, choice;
    // What happens on the pitch is heard from where it happens.
    private readonly AudioStreamPlayer3D boot, whistle, metal, net, tackle, clap, strike;
    public readonly Rumble Rumble = new();
    // Something is heard on the pitch: what, and where.
    public event Action<string, Vector3>? Heard;
    // Whether a power shot can be heard.
    public bool Thumps => strike.Playing;
    public readonly Crowd Stands;
    public float Crowd = .8f, Effects = .8f, Referee = .7f;
    private System.Numerics.Vector2 lastVelocity;
    private Phase last;
    private float pressure;
    private static float Gain(float linear) => linear <= 0 ? -80 : Mathf.LinearToDb(linear);
    private Match match = null!;
    private double excited, blowIn;
    // How much of the ground sings and claps along, from 0 to 1. It takes them some seconds to join in.
    private float along;
    private int blows;
    private System.Numerics.Vector2 blowAt;

    public StadiumAudio(Node parent)
    {
        Echo();
        // Two layers of one real crowd: the murmur that never ends, and the end that sings and claps when the ball is near a goal or something has happened.
        murmur = Bed(parent, "Murmur");
        singing = Bed(parent, "Singing");
        metal = Voice(parent, nameof(metal), 4);
        net = Voice(parent, nameof(net), 4);
        tackle = Voice(parent, nameof(tackle), 5);
        clap = Voice(parent, nameof(clap), 5);
        whistle = Voice(parent, nameof(whistle), 4);
        boot = Voice(parent, nameof(boot), 5);
        strike = Voice(parent, nameof(strike), 5);
        parent.AddChild(step = new AudioStreamPlayer { Stream = GD.Load<AudioStream>("res://sounds/Step.ogg") });
        parent.AddChild(choice = new AudioStreamPlayer { Stream = GD.Load<AudioStream>("res://sounds/Choice.ogg") });
        Stands = new(parent);
    }

    // What is heard on the pitch comes back from the stands: the nearest are some 45 m from the middle, the furthest three times as far.
    private const string Pitch = "Pitch";
    private const float Speed = 343, Stand = 45;
    private static void Echo()
    {
        if (AudioServer.GetBusIndex(Pitch) >= 0) return;
        int bus = AudioServer.BusCount;
        AudioServer.AddBus(bus);
        AudioServer.SetBusName(bus, Pitch);
        // Crowds and cloth swallow the high notes, and the open roof lets most of the rest out: how much of it stays is a guess that nobody has heard yet.
        AudioServer.AddBusEffect(bus, new AudioEffectReverb { PredelayMsec = 1000 * 2 * Stand / Speed, PredelayFeedback = .22f, RoomSize = .82f, Damping = .72f, Hipass = .12f, Wet = .16f, Dry = 1, Spread = 1 });
    }

    private static AudioStreamPlayer Bed(Node parent, string name)
    {
        var recording = GD.Load<AudioStreamOggVorbis>($"res://sounds/{name}.ogg");
        recording.Loop = true;
        var bed = new AudioStreamPlayer { Stream = recording, VolumeDb = -80 };
        parent.AddChild(bed);
        bed.Play();
        return bed;
    }

    // One of several recordings, never the same twice running, and each time a little higher or lower and louder or softer: no two kicks sound alike.
    public static AudioStreamRandomizer Takes(string name, int count, float pitch, float volume)
    {
        var takes = new AudioStreamRandomizer { PlaybackMode = AudioStreamRandomizer.PlaybackModeEnum.RandomNoRepeats, RandomPitch = pitch, RandomVolumeOffsetDb = volume };
        for (int i = 1; i <= count; i++) takes.AddStream(-1, GD.Load<AudioStream>($"res://sounds/{name}{i}.ogg"));
        return takes;
    }

    // As loud as it is from the camera that follows play, a little louder close by, and fainter from the far end.
    private static AudioStreamPlayer3D Voice(Node parent, string name, int takes)
    {
        var voice = new AudioStreamPlayer3D { Name = name, Stream = Takes(name.Capitalize(), takes, 1.04f, 1.5f), MaxPolyphony = 3, UnitSize = 60, MaxDb = 4, AttenuationFilterDb = 0, Bus = Pitch };
        parent.AddChild(voice);
        return voice;
    }

    private void Play(AudioStreamPlayer3D voice, System.Numerics.Vector2 at, float height = .2f)
    {
        voice.Position = new(at.X, height, -at.Y);
        voice.Play();
        Heard?.Invoke(voice.Name, voice.Position);
    }

    // The cursor of a menu has moved, or something was chosen.
    public void Click(bool chosen)
    {
        var voice = chosen ? choice : step;
        voice.VolumeDb = Gain(Effects) - (chosen ? 18 : 22);
        voice.Play();
    }

    // Follow a new match. known: the same match as far as it is certain, for what the crowd and the referee make of it.
    public void Load(Match match, Match known, Fixture fixture)
    {
        Stands.Load(known, fixture);
        excited = along = 0;
        blows = 0;
        match.Contacted += Strike;
        known.Happened += Hear;
        this.match = match;
        Array.Fill(struck, -1000);
        Array.Fill(tapped, -1000);
        Array.Fill(tackled, -1000);
        rang = -1000;
        Rewind();
    }

    // An online match has gone back. What is heard again was heard already.
    public void Rewind() => (lastVelocity, last) = (match.Ball.Velocity, match.State);

    // The ticks at which each man was last heard to strike, touch and tackle, and the frame of the goal to ring.
    private readonly int[] struck = new int[22], tapped = new int[22], tackled = new int[22];
    private int rang;

    // Whether this is a new sound and not the same one, which a correction has moved by a few ticks.
    private bool New(ref int before)
    {
        bool fresh = Math.Abs(match.Tick - before) > 8;
        before = match.Tick;
        return fresh;
    }

    private void Hear(Incident e)
    {
        switch (e.Kind)
        {
            case Moment.Goal:
                excited = 14;
                Play(net, match.Ball.P, 1);
                Rumble.Goal(match.ScoringTeam);
                break;
            case Moment.Miss or Moment.Save:
                excited = Math.Max(excited, 4);
                break;
            case Moment.Foul or Moment.Offside or Moment.Penalty or Moment.KickOff or Moment.HalfTime or Moment.FullTime:
                // Once for a stop, twice for the break and three times for the end.
                blows = e.Kind == Moment.FullTime ? 3 : e.Kind == Moment.HalfTime ? 2 : 1;
                blowIn = 0;
                blowAt = match.Ball.P;
                break;
        }
    }

    private void Strike(ContactEvent e)
    {
        if (!New(ref struck[e.Player])) return;
        if (e.Save || e.Kind == Kick.Header)
        {
            Play(clap, e.Point, e.PointHeight);
            return;
        }
        if (e.Kind == Kick.Throw) return;
        bool power = e.Kind == Kick.Shot && match.Players[e.Player].KickStyle == Style.Power;
        if (e.Kind == Kick.Shot) Rumble.Shot(e.Player, power);
        if (power)
        {
            strike.PitchScale = .92f;
            strike.VolumeDb = Gain(Effects) - 3;
            Play(strike, e.Point);
            return;
        }
        // A ball struck hard is a thump, one that is passed a knock. The harder, the louder and the deeper.
        float speed = Math.Min(30, match.Ball.Velocity.Length());
        var voice = speed > 18 ? strike : boot;
        voice.PitchScale = 1.18f - .008f * speed;
        voice.VolumeDb = Gain(Effects) - 16 + .4f * speed;
        Play(voice, e.Point);
    }

    public void Tick()
    {
        var b = match.Ball;
        pressure = match.State == Phase.Play ? Math.Clamp((Math.Abs(b.P.X) - 25) / 22, 0, 1) : pressure * .995f;
        // Post or bar: the ball changes course sharply at the frame of the goal.
        if (last == Phase.Play && Math.Abs(b.P.X) > 52.2f && Math.Abs(b.P.Y) < 4.2f && match.State == Phase.Play &&
            System.Numerics.Vector2.Distance(lastVelocity, b.Velocity) > 11 && New(ref rang))
        {
            Play(metal, b.P, b.H);
            Rumble.Frame();
        }
        (lastVelocity, last) = (b.Velocity, match.State);
        foreach (var p in match.Players)
        {
            if (p.TouchTick == match.Tick && New(ref tapped[p.Id]))
            {
                boot.PitchScale = 1.25f;
                boot.VolumeDb = Gain(Effects) - 22;
                Play(boot, b.P);
            }
            if (p.LastAction == match.Tick && p.Contact == Touch.Tackle && New(ref tackled[p.Id]))
            {
                Play(tackle, b.P);
                Rumble.Tackle(p.Id);
            }
        }
    }

    public void Stop()
    {
        murmur.Stop(); singing.Stop(); net.Stop(); metal.Stop(); clap.Stop(); tackle.Stop();
        boot.Stop(); strike.Stop();
        whistle.Stop();
        Stands.Stop();
    }

    public void Update(double dt, bool playing)
    {
        Stands.Level = Crowd;
        Stands.Update((float)dt, pressure, playing);
        if (blows > 0 && (blowIn -= dt) <= 0)
        {
            Play(whistle, blowAt, 1.7f);
            (blows, blowIn) = (blows - 1, .75);
        }
        excited = Math.Max(0, excited - dt);
        float stir = (float)Math.Min(1, excited / 3);
        along = Mathf.MoveToward(along, playing ? Math.Max(pressure, stir) : 0, (float)dt * (stir > along ? .6f : .15f));
        murmur.VolumeDb = Gain(Crowd) - 12 + 5 * pressure + 3 * stir;
        singing.VolumeDb = Gain(Crowd * along) - 13;
        whistle.VolumeDb = Gain(Referee) - 12;
        metal.VolumeDb = net.VolumeDb = clap.VolumeDb = tackle.VolumeDb = Gain(Effects) - 7;
    }

    // Once for each picture, before anything else. Godot 4.8 changes the volume of a voice by giving it a new note of it, and throws the old one away in the next picture without asking
    // whether the thread that mixes still reads it. If that thread is held up for so long, the game ends (AudioServer::_cleanup_lists and _mix_step). It holds this lock while it mixes: whoever
    // has had it once knows that the notes of the picture before are read, and that the next mix takes the new ones.
    public static void Wait()
    {
        AudioServer.Lock();
        AudioServer.Unlock();
    }
}
