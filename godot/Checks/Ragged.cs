using FootballSim;
using Godot;
using System;

internal sealed partial class Scenarios
{
    // Matches on a computer that stutters: pictures of nearly the same moment, pictures long after the last one, and everything between, as they come in an online match on a busy machine. All other
    // checks have sixty even pictures a second, and so a foot could fly 14 m away and a number that is none end a match online while every one of them passed.
    private void Ragged()
    {
        GD.Print("Uneven pictures");
        Game.cast.Dress(Game.fixture);
        var dice = new Random(5);
        float worst = 0;
        int lost = 0, pictures = 0;
        string where = "";
        for (uint seed = 41; seed <= 46; seed++)
        {
            m = new Match(seed);
            tape = new Tape();
            tape.Load(m, People);
            // Late in a long session, where a time in seconds has few digits left behind the point.
            float time = seed * 100;
            for (int tick = 0; tick < 3600; tick++)
            {
                m.Step();
                tape.Record();
                if (tick % 2 != 0) continue;
                for (int again = dice.Next(6) == 0 ? 2 : 1; again > 0; again--)
                {
                    time += dice.Next(9) switch { 0 => 0, 1 => 1e-6f, 2 => 1e-4f, 3 => 1e-3f, 4 => .05f, 5 => .098f, 6 => .104f, _ => 1 / 60f };
                    var picture = tape.Read(tape.Now - Tape.Lag + dice.NextSingle()).A;
                    for (int i = 0; i < 22; i++)
                    {
                        People[i].Render(picture.Bodies[i], time, 0, People);
                        if (picture.Bodies[i].Hidden) continue;
                        pictures++;
                        if (People[i].Lost) lost++;
                        for (int f = 0; f < 2; f++)
                        {
                            float far = People[i].AnkleAt(f).DistanceTo(People[i].Place(Bone.Thigh(f)));
                            if (float.IsNaN(far)) far = 99;
                            if (far > worst) (worst, where) = (far, $"match {seed}, tick {m.Tick}, player {i}");
                        }
                    }
                }
            }
        }
        Check(worst < 1.1f, "no foot leaves its leg", $"{worst:F2} m from the hip at worst, {where}");
        Check(lost == 0, "no number goes astray", $"{lost} of {pictures} pictures");
    }
}
