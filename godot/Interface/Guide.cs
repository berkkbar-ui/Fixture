// What every button does, in the words of the game: for the page Controls, and beside a dead ball for whoever has it. This is the layout that Controls reads.
internal static class Guide
{
    public static readonly (string Name, (string Key, string What)[] Rows)[] Sections =
    [
        ("With the ball", [("L", "Move and aim"), ("A", "Pass"), ("Y", "Through ball"), ("X", "Lob, from the wing a cross"), ("B", "Shoot"), ("RT", "Sprint"), ("LT", "Shield the ball"), ("RB", "Run with close control, held"), ("LB", "Send somebody on a run")]),
        ("Another kind of kick", [("RB+A", "Driven pass"), ("LB+A", "Pass and go"), ("RB+Y", "Hard through ball"), ("LB+Y", "Lobbed through ball"), ("RB+X", "Low and hard"), ("LB+X", "High"),
            ("RB+B", "Curled shot"), ("LB+B", "Chip"), ("LB+RB+B", "Power shot"), ("B, B", "Low shot"), ("B, A", "Fake shot")]),
        ("Skill moves", [("R up", "Stepover"), ("R left / R right", "Feint"), ("R down", "Drag back"), ("LB+R", "Turn round the man"), ("RT+R", "Knock the ball ahead")]),
        ("Defending", [("LB", "Change player"), ("R", "Change player that way"), ("A", "Contain, held"), ("LT", "Jockey"), ("RB", "A team-mate presses, held"), ("B", "Standing tackle"), ("X", "Slide tackle, again to get up"),
            ("RB+B", "Hard tackle"), ("Y", "Keeper comes out, held")]),
        ("Set pieces", [("L", "Aim"), ("B", "Shoot, longer held is harder"), ("X", "Cross or long ball"), ("A", "Short pass"), ("Y", "Wall: jump"), ("LT / RT", "Wall: move across"), ("R", "Keeper at a penalty: dive")]),
        ("Goalkeeper", [("A", "Throw"), ("X / B", "Kick"), ("Y", "Ball to his feet")]),
        ("Team", [("D left / D right", "More careful or bolder"), ("D up", "Orders for a moment"), ("D down, D down", "Bring on the best substitute"), ("A", "Skip a stoppage")])
    ];

    // While the ball is dead.
    public static readonly (string Key, string What)[]
        AtGoal = [("L", "Aim"), ("B", "Shoot"), ("X", "Cross"), ("A", "Pass")],
        FarOff = [("L", "Aim"), ("X", "Long ball"), ("A", "Pass")],
        IntoBox = [("L", "Aim"), ("X", "Cross"), ("A", "Pass")],
        InWall = [("Y", "Jump"), ("LT / RT", "Move across")],
        FromSpot = [("L", "Aim"), ("B", "Shoot")],
        OnLine = [("L", "Move"), ("R", "Dive")],
        ByLine = [("L", "Aim"), ("A", "Short"), ("X", "Long")],
        WithBall = [("L", "Move"), ("A", "Pass"), ("B", "Shoot"), ("X", "Lob, cross"), ("Y", "Through ball"), ("RT", "Sprint")],
        Without = [("L", "Move"), ("LB", "Change player"), ("A", "Contain"), ("B", "Tackle"), ("X", "Slide tackle"), ("RT", "Sprint")];
}
