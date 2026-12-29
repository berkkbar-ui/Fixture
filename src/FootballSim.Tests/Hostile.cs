using System.IO.Compression;

namespace FootballSim.Tests;

// Whatever arrives from outside is somebody else's work: packets of the other machine, commands in them, a recording that was passed on. None of it may stop the game, slow it down or
// make it set memory aside. A match that somebody spoils in this way may end, though.
public class Hostile(ITestOutputHelper log)
{
    private static readonly MatchSetup Setup = new(77, Lineup.Of(0), Lineup.Of(1), 60, false, 2, 2);

    // A line on which somebody listens and sends everything on, together with spoilt copies of what he has heard: true packets with a few bytes changed, cut off, longer than they
    // should be or from long ago. Rubbish would be thrown away at once, whereas these get as far as a packet can.
    private sealed class Spoilt(IChannel line, Random dice, int copies) : IChannel
    {
        private readonly List<byte[]> heard = new();

        public void Send(ReadOnlySpan<byte> packet)
        {
            line.Send(packet);
            if (heard.Count < 400) heard.Add(packet.ToArray()); else heard[dice.Next(400)] = packet.ToArray();
            for (int i = 0; i < copies; i++)
            {
                byte[] copy = [.. heard[dice.Next(heard.Count)]];
                // A false version or a false team in the greeting rightly ends it. So that is not tried in every round.
                if (copy[0] is 1 or 8 && dice.Next(300) > 0) continue;
                if (dice.Next(4) == 0) Array.Resize(ref copy, dice.Next(1, 1171));
                for (int n = dice.Next(1, 6); n > 0; n--) copy[dice.Next(3) == 0 ? dice.Next(Math.Min(24, copy.Length)) : dice.Next(copy.Length)] = (byte)(dice.Next(3) switch { 0 => 0, 1 => 255, _ => dice.Next(256) });
                // To leave and to turn somebody away are honest messages, and would end the round before anything has been tried.
                if (copy[0] is 4 or 5 && dice.Next(2000) > 0) copy[0] = 3;
                line.Send(copy);
            }
        }

        public int Receive(Span<byte> buffer) => line.Receive(buffer);
    }

    // From the meeting in the room to a match under way, over and over.
    [Fact]
    public void SpoiltPacketsNeverStopTheGame()
    {
        int began = 0, played = 0;
        Parallel.For(0, 60, seed =>
        {
            var dice = new Random(seed);
            var wan = new Wan(2, 4, .05, seed);
            Room[] rooms = [new(new Spoilt(wan.End(0), dice, 3), true, Lineup.Of(0), 60, 9), new(new Spoilt(wan.End(1), dice, 3), false, Lineup.Of(1), 60)];
            foreach (var room in rooms) room.Say(true);
            for (; wan.Now < 1200; wan.Now++)
                foreach (var room in rooms)
                {
                    if (room.Match == null) room.Tick(); else room.Match.Advance(Wire.Unpack((ulong)dice.NextInt64()));
                    if (room.Match?.World is not Match world) continue;
                    // Whoever plays on plays the match that was agreed on.
                    Assert.Equal((Lineup.Of(0), Lineup.Of(1), 60), (room.Match.Setup.Home, room.Match.Setup.Away, room.Match.Setup.HalfSeconds));
                    if (wan.Now % 100 == 0) Sound(world);
                }
            foreach (var room in rooms)
            {
                if (room.Match?.World?.Tick > 120) Interlocked.Increment(ref began);
                if (room.Match?.Link == Link.Playing) Interlocked.Increment(ref played);
            }
        });
        log.WriteLine($"{began} of 120 got into a match, {played} are still in it");
        Assert.True(began > 60, "little has been tried if hardly anybody gets into a match");
    }

    // Somebody sends as fast as he can. What is read in a tick has an end, and the match goes on.
    [Fact]
    public void AFloodOfPacketsDoesNotHoldUpTheMatch()
    {
        var flood = new Flood();
        var room = new Room(flood, true, Lineup.Of(0), 60);
        room.Tick();
        Assert.InRange(flood.Read, 1, 64);
        var wan = new Wan(1, 0, 0, 1);
        Netplay host = new(wan.End(0), Setup), guest = new(wan.End(1));
        for (; wan.Now < 200; wan.Now++) { host.Advance(default); guest.Advance(default); }
        Assert.Equal(Link.Playing, host.Link);
        flood = new Flood();
        var alone = new Netplay(flood, Setup);
        alone.Advance(default);
        Assert.InRange(flood.Read, 1, 64);
    }

    private sealed class Flood : IChannel
    {
        public int Read;
        public void Send(ReadOnlySpan<byte> packet) { }
        public int Receive(Span<byte> buffer) { Read++; buffer[..40].Fill(3); return Read > 1_000_000 ? throw new InvalidOperationException("no end to it") : 40; }
    }

    // Every pattern of bits is a command that somebody can send.
    [Fact]
    public void AnyCommandAtAllIsHarmless() => Parallel.For(0, 40, seed =>
    {
        var dice = new Random(seed);
        var match = new Match((uint)seed + 1, Lineup.Of(seed % 4), Lineup.Of((seed + 1) % 4), 60, knockout: true);
        Command home = default, away = default;
        while (match.State != Phase.Finished && match.Tick < 120 * 600)
        {
            if (dice.Next(8) == 0) home = Wire.Unpack((ulong)dice.NextInt64(long.MinValue, long.MaxValue));
            if (dice.Next(8) == 0) away = Wire.Unpack((ulong)dice.NextInt64(long.MinValue, long.MaxValue));
            match.Step(home, away);
            if (match.Tick % 200 == 0) Sound(match);
        }
        Assert.Equal(Phase.Finished, match.State);
    });

    private static void Sound(Match m)
    {
        Assert.True(float.IsFinite(m.Ball.P.X + m.Ball.P.Y + m.Ball.H + m.Ball.Velocity.X + m.Ball.Velocity.Y + m.Ball.Lift), $"the ball is at {m.Ball.P}, {m.Ball.H}");
        Assert.All(m.Players, p => Assert.True(MathF.Abs(p.P.X) < 58 && MathF.Abs(p.P.Y) < 40, $"{p.Id} is at {p.P}"));
    }

    // A recording is passed on from one person to another. Every one that is spoilt is turned down as such.
    [Fact]
    public void ASpoiltRecordingIsTurnedDown()
    {
        string path = Path.Combine(Path.GetTempPath(), $"hostile-{Environment.ProcessId}.match");
        try
        {
            new Recording { Setup = Setup, Team = 0, Commands = new (ulong, ulong)[240], Checksums = [1, 2], Tick = 240, Theirs = 3 }.Save(path);
            Assert.Equal(240, Recording.Load(path).Commands.Count);
            byte[] whole;
            using (var from = new GZipStream(File.OpenRead(path), CompressionMode.Decompress)) { var all = new MemoryStream(); from.CopyTo(all); whole = all.ToArray(); }
            var dice = new Random(4);
            int turned = 0;
            long before = GC.GetTotalAllocatedBytes(true);
            for (int i = 0; i < 4000; i++)
            {
                byte[] copy = [.. whole];
                if (dice.Next(3) == 0) Array.Resize(ref copy, dice.Next(copy.Length));
                // Most of it is commands, of which none is wrong: the head is what has to be tried.
                for (int n = dice.Next(1, 5); n > 0 && copy.Length > 0; n--) copy[dice.Next(Math.Min(copy.Length, 2 * Lineup.Size + 120))] = (byte)dice.Next(256);
                if (i % 5 == 0) File.WriteAllBytes(path, copy);
                else using (var to = new GZipStream(File.Create(path), CompressionLevel.Fastest)) to.Write(copy);
                try { Recording.Load(path); }
                catch (InvalidDataException) { turned++; }
            }
            double each = (GC.GetTotalAllocatedBytes(true) - before) / 4000.0 / 1024;
            log.WriteLine($"{turned} of 4000 turned down, {each:F0} KB each");
            Assert.True(turned > 1000);
            Assert.True(each < 4096, "a few false bytes must not cost much memory");
        }
        finally { File.Delete(path); }
    }
}
