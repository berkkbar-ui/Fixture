using Godot;
using FootballSim;
using System;
using System.Linq;

// A club's colours. The index in All is also its number in Squads.txt, which holds its name and players, and the number of its
// kit sheet (tools/blender/textures.py). All clubs and names are invented.
internal sealed record Club(string Short, Color Shirt, Color Shorts, Color Second, Color Trim, Color Print)
{
    public static readonly Club[] All =
    [
        new("MON", new("1f3f9f"), new("1f3f9f"), new("8c1738"), new("f0c04a"), new("ffd766")),
        new("TOR", new("c4151f"), new("f6f6f3"), new("16161a"), new("16161a"), new("ffffff")),
        new("STU", new("d2101a"), new("d2101a"), new("8f0a15"), new("ffffff"), new("ffffff")),
        new("VAL", new("f7f7f4"), new("f7f7f4"), new("d0941f"), new("1a2150"), new("1a2150"))
    ];
    // The change colours of the visitors, for matches in which somebody could take the two teams for one.
    private static readonly Club[] Changes =
    [
        All[0] with { Shirt = new("f2c94c"), Shorts = new("1f3f9f"), Second = new("e0b43a"), Trim = new("1f3f9f"), Print = new("1b2f78") },
        All[1] with { Shirt = new("f4f4f1"), Shorts = new("16161a"), Second = new("e2e2de"), Trim = new("c4151f"), Print = new("16161a") },
        All[2] with { Shirt = new("dfe5ec"), Shorts = new("20304f"), Second = new("cdd6e0"), Trim = new("20304f"), Print = new("20304f") },
        All[3] with { Shirt = new("43277f"), Shorts = new("43277f"), Second = new("372069"), Trim = new("e2b84c"), Print = new("f3cd68") }
    ];
    // Where each plays at home, and since when.
    private static readonly (string Ground, int Founded)[] Homes = [("Estadi del Far", 1899), ("Stadio della Torre", 1901), ("Hafenstadion", 1896), ("Estadio de la Corona", 1902)];
    public string Ground => Homes[Index].Ground;
    public int Founded => Homes[Index].Founded;
    public const int KeeperSheet = 4;
    // How wide the trim is on this club's shirt, in metres: the panel down each side, the cuffs, and the hem.
    public Vector3 Bands => Index switch { 0 => new(0, .022f, 0), 1 => new(0, .020f, 0), 2 => new(.022f, .020f, 0), _ => new(0, .020f, 0) };
    // As it stands in the register of clubs.
    public string Full => (Index switch { 0 => "FC ", 1 => "AC ", 2 => "SV ", _ => "Real " }) + Name;
    public int Index => Array.FindIndex(All, c => c.Short == Short);
    public string Name => Squads.Clubs[Index].Name;
    public Club Change => Changes[Index];
    // The names under which the settings file keeps what was changed about each club. They stay when a club is renamed, so that nobody loses his team.
    private static readonly string[] Files = ["HBR", "ATL", "UNI", "ROV"];
    public string File => Files[Index];
    // The colour that stands for the club where there is light instead of cloth: that of its shirt, unless it is white.
    public Color Light => Shirt.Luminance > .8f && Shirt.S < .2f ? Second : Shirt;

    // What a goalkeeper can wear, and what each side wears against each other one: whether the visitors change, and both keepers' colours.
    private static readonly Color[] KeeperShirts = [new("2fd0a0"), new("f59ac0"), new("f58220"), new("35b8e0"), new("b4dc3c"), new("0e8f86"), new("ff6f61"), new("9b6be0"), new("f7ee5a"), new("8c3b2a")];
    public static readonly Color Official = new("1c1f25");
    public const float Alike = .15f;
    private static readonly (bool Change, Color Home, Color Away)[,] Strips = Choose();
    public static (bool Change, Color Home, Color Away) Strip(int home, int away) => Strips[home, away];

    // The next club against which neither side has to change its shirts.
    public static int Unlike(int club) => Enumerable.Range(1, All.Length).Select(i => (club + i) % All.Length).First(other => !Strips[club, other].Change && !Strips[other, club].Change);

    private static (bool, Color, Color)[,] Choose()
    {
        var result = new (bool, Color, Color)[All.Length, All.Length];
        var grass = new Color("60903e");
        for (int h = 0; h < All.Length; h++)
            for (int a = 0; a < All.Length; a++)
            {
                bool change = h == a || Palette.Apart(All[h].Shirt, All[a].Shirt) < Alike;
                Color home = All[h].Shirt, away = (change ? Changes[a] : All[a]).Shirt;
                // As far as possible from everybody else on the pitch, and a little less strictly from the grass and from the keeper at the other end.
                float Clear(Color c) => Mathf.Min(Mathf.Min(Palette.Apart(c, home), Palette.Apart(c, away)), Mathf.Min(Palette.Apart(c, Official), Palette.Apart(c, grass) * 1.3f));
                var first = KeeperShirts.MaxBy(Clear);
                result[h, a] = (change, first, KeeperShirts.MaxBy(c => Mathf.Min(Clear(c), Palette.Apart(c, first) * 1.4f)));
            }
        return result;
    }
}

// What the two sides agree on before a match.
internal sealed class Fixture
{
    // What has happened in the match that is played: when, to which side, and what (see Hud.Hear).
    public readonly System.Collections.Generic.List<(float Minute, int Team, Moment Kind)> Story = [];
    public static readonly int[] HalfMinutes = [3, 4, 5, 6];
    public static readonly string[] Shapes = ["4-3-3", "4-4-2", "3-5-2", "4-2-3-1", "5-3-2", "3-4-3"], Levels = ["Beginner", "Amateur", "Professional", "World Class"];
    public readonly Lineup[] Teams = [Lineup.Of(0), Lineup.Of(1)];
    // Each club as it was last sent out, with everything that has been changed about it.
    private readonly Lineup?[] known = new Lineup?[global::Club.All.Length];
    public Lineup Known(int club) => known[club] ?? Lineup.Of(club);
    public void Send(int side, Lineup team) => Teams[side] = known[team.Club] = team;
    // Remember a club that does not play now.
    public void Keep(Lineup team) => known[team.Club] = team;
    public bool TwoPlayers;
    // The side of the person at this machine. When two play at it, the other side is the second one's.
    public int Seat;
    // Hour: when the match is played, see Stadium.HourNames.
    public int Half, Level = 2, Hour = 1;
    // Whether a match that is level goes on to extra time and penalties. A friendly may end in a draw. One against somebody on another machine always finds a winner.
    public bool Decided;
    // The level that would make for a closer match after one that was won or lost by so many goals, or null when this one fits.
    public int? Fitting(int margin) => TwoPlayers ? null : margin >= 2 && Level < Levels.Length - 1 ? Level + 1 : margin <= -2 && Level > 0 ? Level - 1 : null;

    // What a side wears. The visitors change when their shirts could be taken for the others, also by somebody who does not see every colour.
    public Club Club(int team) => global::Club.All[Teams[team].Club] is var club && team == 1 && global::Club.Strip(Teams[0].Club, Teams[1].Club).Change ? club.Change : club;
    public Color Keeper(int team) => global::Club.Strip(Teams[0].Club, Teams[1].Club) is var strip && team == 0 ? strip.Home : strip.Away;
    // Whether somebody at this machine plays this side.
    public bool Ours(int team) => team == Seat || TwoPlayers;
    // Players by their id in the match, 0 to 21.
    public int Number(int id) => (Match?.Players[id].Who ?? Teams[id / 11].Players[id % 11]).Number;
    public string Player(int id) => Named(id / 11, Number(id));
    public string Named(int team, int number) => Squads.Clubs[Teams[team].Club].Names[number - 1];
    // Who wears the armband, by his id in the match: the number ten, or the next in line while he is not on the pitch. then: the numbers of all 22 at
    // another moment.
    public int Captain(int team, int[]? then = null)
    {
        foreach (int number in (ReadOnlySpan<int>)[10, 4, 8, 3, 7, 6, 2, 5, 9])
            for (int id = team * 11 + 1; id < team * 11 + 11; id++)
                if ((then?[id] ?? Number(id)) == number) return id;
        return team * 11 + 1;
    }
    // The match that is played with it, in which others may have come on.
    public Match? Match;

    // What was agreed with an opponent on another machine. The hour is this machine's own affair.
    public static Fixture Agreed(MatchSetup setup, int seat, int hour)
    {
        var fixture = new Fixture { Seat = seat, Hour = hour, Half = Math.Max(0, Array.IndexOf(HalfMinutes, setup.HalfSeconds / 60)) };
        (fixture.Teams[0], fixture.Teams[1]) = (setup.Home, setup.Away);
        return fixture;
    }

    // The level is the opponent's. Against the computer the player's own team-mates stay at Professional.
    public Match Kickoff(uint seed) =>
        new MatchSetup(seed, Teams[0], Teams[1], HalfMinutes[Half] * 60, Decided, TwoPlayers ? Level : 2, Level).Kickoff();
}
