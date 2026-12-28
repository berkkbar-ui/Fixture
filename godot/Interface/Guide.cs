// What every button does, in the words of the game: for the page Controls, and beside a dead ball for whoever has it. This is the layout that Controls reads.
internal static class Guide
{
    public static readonly (string Name, (string Key, string What)[] Rows)[] Sections =
    [
        ("Moving", [("L", "Move"), ("RT", "Sprint"), ("RB", "Run with close control, held"), ("LB", "Move side-on, held"), ("LT", "Shield the ball"), ("RT", "Without a direction: stop the ball"),
            ("RT+R", "Knock the ball ahead"), ("R up", "Stepover"), ("R left / R right", "Feint, held a ball roll"), ("R down", "Drag back"), ("LB+R", "Turn round the man"), ("B, A / X, A", "Fake shot or cross")]),
        ("Passing", [("A", "Pass, longer held goes further"), ("RB+A", "Driven pass"), ("LB+A", "Pass and go"), ("LB+RB+A", "Pass and follow it"), ("Y", "Through ball"), ("RB+Y", "Hard through ball"), ("LB+Y", "Lobbed through ball"),
            ("Y, Y", "Dinked through ball"), ("LB+RB+Y", "Driven lob through"), ("LB", "Send somebody on a run"), ("RB", "Ask somebody to come short"), ("RB", "Held as a pass comes: let it run")]),
        ("Shooting", [("B", "Shoot, longer held goes higher"), ("RB+B", "Curled shot"), ("B, B", "Low driven shot"), ("LB+B", "Chip"), ("LB+RB+B", "Power shot"), ("X", "Lob, from the wing a cross"), ("RB+X", "Low hard cross, flat long ball"),
            ("LB+X", "High cross"), ("X, X", "Cross along the ground"), ("LB+RB+X", "Driven cross")]),
        ("Defending", [("LB", "Change player"), ("R", "Change player that way"), ("A", "Contain, held"), ("RB", "A team-mate presses, held"), ("LT", "Jockey"), ("LT+RT", "Jockey at a run"), ("B", "Standing tackle, held pulls the shirt"),
            ("RB+B", "Hard tackle"), ("X", "Slide tackle, again to get up"), ("RB+X", "Hard slide tackle"), ("Y", "Keeper comes out, held")]),
        ("Set pieces", [("L", "Aim: the mark goes where you push"), ("R", "Bend, and dip of a shot"), ("B", "Shoot, longer held is harder"), ("LB+B", "Driven free kick"), ("X", "Cross or long ball, longer held is flatter"), ("A", "Short pass"),
            ("LT", "Call a man short"), ("Y", "Wall: jump"), ("A", "Wall: one runs out"), ("LT / RT", "Wall: move across"), ("RB", "Wall: creep forward"), ("R", "Keeper at a penalty: dive")]),
        ("Goalkeeper", [("A", "Throw"), ("X / B", "Kick"), ("RB+A", "Hard throw"), ("RB+X", "Hard flat kick"), ("Y", "Ball to his feet")]),
        ("Tactics", [("D up", "Orders for a moment"), ("D left", "Game plan"), ("D right", "Attack more or less"), ("D down, D down", "Bring on the best substitute"), ("RT+A", "The same, while play stands"), ("A", "Skip a stoppage")])
    ];

    // While the ball is dead.
    public static readonly (string Key, string What)[]
        AtGoal = [("L", "Aim"), ("R", "Bend and dip"), ("B", "Shoot"), ("LB+B", "Drive"), ("X", "Cross"), ("A", "Pass")],
        FarOff = [("L", "Aim"), ("R", "Bend"), ("X", "Long ball"), ("A", "Short")],
        IntoBox = [("L", "Aim"), ("R", "Bend"), ("X", "Cross"), ("A", "Short"), ("LT", "Call a man short"), ("LB", "Take over a man")],
        InWall = [("Y", "Jump"), ("LT / RT", "Move across"), ("RB", "Creep forward"), ("A", "Charge")],
        FromSpot = [("L", "Aim"), ("B", "Run up and shoot"), ("RB+B", "Placed"), ("LB+B", "Chip"), ("LT / RT", "Slow / fast")],
        OnLine = [("L", "Move"), ("R", "Dive")],
        ByLine = [("L", "Walk, aim"), ("A", "Short"), ("X", "Long"), ("LB", "Take over a man")],
        WithBall = [("L", "Move"), ("A", "Pass"), ("B", "Shoot"), ("X", "Lob, cross"), ("Y", "Through ball"), ("RT", "Sprint")],
        Without = [("L", "Move"), ("LB", "Change player"), ("A", "Contain"), ("B", "Tackle"), ("X", "Slide tackle"), ("RT", "Sprint")];
}
