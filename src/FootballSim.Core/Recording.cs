using System.IO.Compression;
using System.Runtime.InteropServices;

namespace FootballSim
{
    // An online match as one of the two machines saw it, for the case that they came apart: with what it began, every command of both players,
    // and this machine's checksums. The same match can then be played anywhere, and shows which machine went wrong: Lab -- replay FILE.
    public sealed class Recording
    {
        const string Mark = "KICKOFF1";
        // In ticks: extra time, a shoot-out and every stoppage included, no match comes near it.
        const int Longest = 4 * 3600 * 120;

        public int Protocol { get; private init; } = Netplay.Protocol;
        public string Machine { get; private init; } = $"{RuntimeInformation.OSDescription}, {RuntimeInformation.ProcessArchitecture}";
        public required MatchSetup Setup { get; init; }
        // The side of this machine.
        public required int Team { get; init; }
        // Packed commands by tick, the first of them for tick 1.
        public required IReadOnlyList<(ulong Home, ulong Away)> Commands { get; init; }
        // This machine's checksums after every 120 ticks.
        public required IReadOnlyList<uint> Checksums { get; init; }
        // Where the two were seen to differ, and the checksum of the other machine there.
        public required int Tick { get; init; }
        public required uint Theirs { get; init; }

        public void Save(string path)
        {
            using var w = new BinaryWriter(new GZipStream(File.Create(path), CompressionLevel.Optimal));
            w.Write(Mark);
            w.Write(Protocol);
            w.Write(Machine);
            w.Write((byte)Team);
            w.Write(Setup.Seed);
            w.Write(Setup.HalfSeconds);
            w.Write(Setup.Knockout);
            w.Write((byte)Setup.HomeLevel);
            w.Write((byte)Setup.AwayLevel);
            Span<byte> team = new byte[Lineup.Size];
            foreach (var side in new[] { Setup.Home, Setup.Away })
            {
                side.Write(team);
                w.Write(team);
            }
            w.Write(Commands.Count);
            foreach (var (home, away) in Commands) { w.Write(home); w.Write(away); }
            w.Write(Checksums.Count);
            foreach (uint sum in Checksums) w.Write(sum);
            w.Write(Tick);
            w.Write(Theirs);
        }

        // Whatever is wrong with the file is an InvalidDataException.
        public static Recording Load(string path)
        {
            using var r = new BinaryReader(new GZipStream(File.OpenRead(path), CompressionMode.Decompress));
            try { return Read(r); }
            catch (Exception error) when (error is EndOfStreamException or FormatException) { throw new InvalidDataException("The recording is damaged.", error); }
        }

        static Recording Read(BinaryReader r)
        {
            if (r.ReadString() != Mark) throw new InvalidDataException("This is no recording of a match.");
            int protocol = r.ReadInt32();
            string machine = r.ReadString();
            int team = r.ReadByte();
            uint seed = r.ReadUInt32();
            int half = r.ReadInt32();
            bool knockout = r.ReadBoolean();
            int homeLevel = r.ReadByte(), awayLevel = r.ReadByte();
            Lineup Side() => Lineup.Read(r.ReadBytes(Lineup.Size)) ?? throw new InvalidDataException("The recording holds a line-up that cannot be.");
            Lineup home = Side(), away = Side();
            if (team > 1 || half is < Netplay.Shortest or > Netplay.Longest || homeLevel > 3 || awayLevel > 3) throw new InvalidDataException("The recording holds a match that cannot be.");
            // Who sent the file has written these numbers, and memory is set aside by them.
            int Count(int most) => r.ReadInt32() is >= 0 and int n && n <= most ? n : throw new InvalidDataException("The recording says that it is longer than any match.");
            var commands = new (ulong, ulong)[Count(Longest)];
            for (int i = 0; i < commands.Length; i++) commands[i] = (r.ReadUInt64(), r.ReadUInt64());
            var sums = new uint[Count(Longest / Netplay.Audit)];
            for (int i = 0; i < sums.Length; i++) sums[i] = r.ReadUInt32();
            return new()
            {
                Protocol = protocol,
                Machine = machine,
                Setup = new(seed, home, away, half, knockout, homeLevel, awayLevel),
                Team = team,
                Commands = commands,
                Checksums = sums,
                Tick = r.ReadInt32(),
                Theirs = r.ReadUInt32()
            };
        }

        // Plays the match again on this machine, tick by tick.
        public IEnumerable<Match> Replay()
        {
            var match = Setup.Kickoff();
            foreach (var (home, away) in Commands)
            {
                match.Step(Wire.Unpack(home), Wire.Unpack(away));
                yield return match;
            }
        }
    }
}
