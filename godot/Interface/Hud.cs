using Godot;
using FootballSim;
using System;
using System.Collections.Generic;

// The television graphics over a match. Here is what they know and in what order they are drawn. HudPlay.cs has everything that stands there while the ball
// is in play, HudStory.cs what tells of something that has happened.
internal sealed partial class Hud
{
    // What moves with the players is drawn for every picture. All the rest lies on a board of its own, which is only drawn again when something on it has changed.
    private readonly Painter paint, quick;
    // What the graphics over the match have cost so far.
    public (int Drawings, double Spent, long Made) Cost => (paint.Drawings, paint.Spent + quick.Spent, paint.Made + quick.Made);
    // Who plays each side.
    private Controls[] controls = [];
    private Match match = null!, known = null!;
    private Fixture fixture = null!;
    private Director director = null!;
    private Tape tape = null!;
    // The caption at the bottom of the picture.
    private Incident news;
    private string newsName = "";
    private int newsAt;
    private float newsAge = 99, reveal;
    private string clock = "00:00", minute = "", scoreline = "";
    private int clockSeconds = -1;
    private readonly int[] reds = new int[2];
    // The latest word to the side at each controller, and when it was given.
    private readonly (int Mentality, Call Plan, string Text, int At)[] told = new (int, Call, string, int)[2];

    // The edges of everything that is always there.
    private const float Rim = Screen.Left, Edge = Screen.Right, Upper = 50;

    // What is on screen besides the match itself.
    public bool Shown { get => paint.Board.Visible; set => paint.Board.Visible = quick.Board.Visible = value; }
    public float IntroTime = -1;
    private float ahead;

    // How much of it somebody wants to see.
    public enum Shows { Everything, Balanced, Least }
    public Shows Display = Shows.Balanced;

    public Hud(CanvasLayer layer) => (paint, quick) = (new Painter(layer, Draw), new Painter(layer, Play));

    // known: the same match as far as it is certain, from which the score and the news come. pads: who plays each side.
    public void Load(Match m, Match known, Fixture f, Director d, Tape t, Controls[] pads)
    {
        (match, this.known, fixture, director, tape, controls) = (m, known, f, d, t, pads);
        (Line, Notice) = (null, "");
        newsAt = factAt = changedAt = -10000;
        changes.Clear();
        (clockSeconds, fact, factMinute) = (-1, -1, 0);
        Array.Clear(goals);
        Array.Clear(reds);
        Array.Fill(who, -1);
        Array.Clear(given);
        Array.Clear(named);
        seenKeys.Clear();
        shownKeys = null;
        for (int side = 0; side < 2; side++) told[side] = (0, m.Strategy(side), "", -10000);
        f.Story.Clear();
        known.Happened += Hear;
    }

    private void Hear(Incident e)
    {
        if (e.Kind == FootballSim.Moment.Red) reds[e.Player / 11]++;
        // The row of kicks tells the story of a shootout.
        if (known.State == Phase.Shootout) return;
        if (e.Kind == FootballSim.Moment.Change)
        {
            if (tape.Now - changedAt > ChangeShown * 120) changes.Clear();
            (changedAt, changedBy) = (tape.Now, e.Player / 11);
            changes.Add((changedBy, fixture.Player(e.Player), fixture.Named(changedBy, e.Other)));
            // Whoever comes on has not scored yet.
            goals[e.Player] = 0;
            return;
        }
        if (e.Kind is not (FootballSim.Moment.Goal or FootballSim.Moment.Yellow or FootballSim.Moment.Red or FootballSim.Moment.Offside or FootballSim.Moment.Penalty)) return;
        news = e;
        // He may be replaced while his name is still shown.
        newsName = fixture.Player(e.Player);
        newsAt = tape.Now;
        if (e.Kind is FootballSim.Moment.Goal or FootballSim.Moment.Yellow or FootballSim.Moment.Red) fixture.Story.Add(((float)known.Minute, e.Kind == FootballSim.Moment.Goal ? known.ScoringTeam : e.Player / 11, e.Kind));
        if (e.Kind == FootballSim.Moment.Goal) headline = Headline(e);
        minute = $"{(int)known.Minute + 1}'";
        scoreline = $"{known.Teams[0].Goals} - {known.Teams[1].Goals}";
    }

    // fraction: how far the picture is past the last tick.
    public void Update(float fraction)
    {
        newsAge = (tape.Now + fraction - newsAt) / 120;
        ahead = fraction;
        // After the match the page of the result has them.
        bool panel = match.State == Phase.Interval && director.Now == Director.View.Ground;
        reveal = panel ? Mathf.Clamp((director.Shown + fraction) / 60, 0, 1) : 0;
        for (int t = 0; t < 2; t++) if (fixture.Ours(t)) Listen(t);
        float dt = (float)paint.Board.GetProcessDeltaTime();
        bool said = tipFor > 0;
        tipFor = Mathf.Max(0, tipFor - dt);
        moving = said || tipFor > 0;
        for (int t = 0; t < 2; t++) Name(t, dt);
        if (Playing) Duck(dt);
        quick.Board.QueueRedraw();
        // Whatever comes, goes or runs is drawn for every picture, a change at once, and the clock ten times a second.
        moving |= IntroTime >= 0 || newsAge < 8 || tape.Now - changedAt < (ChangeShown + 1) * 120 || tape.Now - factAt < 5 * 120 || reveal is > 0 and < 1 || director.Wipe(ahead) >= 0
            || Math.Min(tape.Now - told[0].At, tape.Now - told[1].At) < (Said + .5f) * 120;
        var now = (match.State, match.Placed, match.Advantage, director.Now, director.Replaying, director.Scene, controls[0].Offer, controls[1].Offer, controls[0].Gamepad, Notice, known.Teams[0].Goals + known.Teams[1].Goals + reds[0] + reds[1], Display);
        rested += dt;
        if (!moving && now.Equals(drawn) && rested < Rests) return;
        (drawn, rested) = (now, 0);
        paint.Board.QueueRedraw();
    }

    // Whether something on the calm board is on its way in or out. What it said when it was last drawn, and how long ago that was. For so many seconds it may stay as it is.
    private bool moving;
    private object drawn = "";
    private float rested;
    private const float Rests = .1f;

    // Whether the ball is in play before the camera that follows it, and somebody can steer.
    private bool Playing => !director.Replaying && IntroTime < 0 && director.Now == Director.View.Play && match.State != Phase.Interval;

    // What moves with the players.
    private void Play()
    {
        if (match == null || director.Replaying || IntroTime >= 0 || match.State == Phase.Interval) return;
        if (Playing && Display != Shows.Least) Radar();
        if (director.Now is Director.View.Play or Director.View.Taker or Director.View.Box && match.State != Phase.Goal)
            for (int t = 0; t < 2; t++) if (fixture.Ours(t)) Over(t);
    }

    // Who has come on for whom at the latest stoppage.
    private readonly List<(int Team, string On, string Off)> changes = [];
    private int changedAt, changedBy;
    private const float ChangeShown = 5.5f;

    // The minute of a match as the clock in the corner shows it.
    public static string Clock(Match match) => match.State == Phase.Interval ? match.IntervalTitle : $"{(int)match.Minute + 1}'";

    public static readonly string[] Mentalities = ["Ultra defensive", "Defensive", "Balanced", "Attacking", "Ultra attacking"];
    private static readonly Call[] Orders = [Call.Trap, Call.Hunt, Call.Swap, Call.Join];
    private readonly bool[,] inForce = new bool[2, 4];

    public static string Name(Call call) => call switch
    {
        Call.Counter => "Counter-attack",
        Call.Pressure => "High pressure",
        Call.Possession => "Possession",
        Call.LongBall => "Long ball",
        Call.Trap => "Offside trap",
        Call.Hunt => "Team press",
        Call.Swap => "Swap wings",
        Call.Join => "Centre-back forward",
        _ => "Balanced"
    };

    // Notice a change of mentality, plan or order, to show it for a moment.
    private void Listen(int t)
    {
        var (mentality, plan) = (match.Mentality(t), match.Strategy(t));
        if (mentality != told[t].Mentality) told[t] = (mentality, plan, Mentalities[mentality + Match.Boldest], tape.Now);
        else if (plan != told[t].Plan) told[t] = (mentality, plan, Name(plan), tape.Now);
        for (int i = 0; i < Orders.Length; i++)
        {
            bool on = match.InForce(t, Orders[i]);
            if (on && !inForce[t, i]) told[t] = (mentality, plan, Name(Orders[i]), tape.Now);
            inForce[t, i] = on;
        }
    }

    private static float Ease(double t) => Mathf.SmoothStep(0, 1, Mathf.Clamp((float)t, 0, 1));

    private void Draw()
    {
        if (match == null) return;
        corner = Upper;
        paint.Fade = 1;
        if (IntroTime >= 0)
        {
            Intro();
            if (Meter) FrameRate();
            return;
        }
        if (director.Replaying) ReplayTag();
        else
        {
            // The figures at half time have the score themselves.
            if (reveal <= 0) ScoreBug();
            if (director.Now is Director.View.Play or Director.View.Taker or Director.View.Box && match.State != Phase.Goal)
            {
                // Behind a dead ball the radar would only hide it, and between the halves nobody is steered.
                bool rest = match.State == Phase.Interval;
                if (Playing && Display != Shows.Least) RadarGround();
                for (int t = 0; t < 2 && !rest; t++)
                {
                    PlayerBar(t);
                    if (!fixture.Ours(t)) continue;
                    Tactics(t);
                }
                DeadBall();
                if (match.State != Phase.Shootout) Fact();
                Offer();
            }
        }
        if (reveal > 0) 
        {
            // The same as in the pause, without anything to do.
            paint.Fade = Ease(reveal * 2.5f);
            Below(260);
            Facts.Side(paint);
            Facts.Score(paint, fixture, known, match.IntervalTitle, 370);
            Facts.Story(paint, fixture, known, 684);
            Facts.Figures(paint, known, fixture, 762);
            paint.Fade = 1;
        }
        else if (!director.Replaying)
        {
            Caption();
            Changes();
        }
        if (match.Break > 60 && match.State is Phase.Goal or Phase.Interval) Skip();
        Wipe();
        if (Meter) FrameRate();
        if (Line != null) Connection();
        if (Notice != "") Notify();
        else if (tipFor > 0) Tip();
    }

    // Something the game says by itself, and not about the other player: for a while, and only while the other line is quiet.
    private string tip = "";
    private float tipFor;
    public void Tell(string text, float seconds) { if (text != "") (tip, tipFor) = (text, seconds); }

    // The signs at the upper right stand one below the other. How high the next one goes.
    private float corner;

    // The line of an online match, to show how good it is, and what there is to say about it.
    public Netplay? Line;
    public string Notice = "";

    // Four bars, one less for each 50 ms that a command takes there and back, and the time itself.
    private void Connection()
    {
        if (Line!.Link != Link.Playing) return;
        int ms = (int)(Line.Trip * 1000), bars = Line.Waiting ? 0 : Math.Clamp(4 - ms / 50, 1, 4);
        const float x = Edge - 112;
        float y = corner;
        Plate(x, y, 112, 32);
        for (int i = 0; i < 4; i++) paint.Box(x + 14 + i * 7, y + 21 - i * 4, 5, 5 + i * 4, i >= bars ? Palette.Track : bars > 1 ? Palette.White : Palette.Alert);
        paint.Text(Painter.Number(Math.Min(ms, 999)), x + 78, y + 22, 16, Palette.White, -1, Painter.Figures);
        paint.Text("ms", x + 82, y + 22, 14, Palette.Dim);
    }

    private void Notify()
    {
        float w = Painter.Width(Notice, 19) + 80, x = 800 - w * .5f;
        Plate(x, 104, w, 48);
        paint.Icon(Icon.Wait, x + 32, 128, 22, Palette.Alert);
        paint.Text(Notice, x + 56, 135, 19, Palette.White);
    }

    private void Tip()
    {
        float w = Painter.Width(tip, 19) + 80, x = 800 - w * .5f;
        Plate(x, 104, w, 48);
        paint.Icon(Icon.Pad, x + 32, 128, 22, Palette.Dim);
        paint.Text(tip, x + 56, 135, 19, Palette.White);
    }

    public bool Meter;

    private void FrameRate()
    {
        double rate = Engine.GetFramesPerSecond();
        Plate(Edge - 96, corner, 96, 32);
        paint.Text(Painter.Number(Math.Min((int)rate, 999)), Edge - 42, corner + 22, 16, rate < 55 ? Palette.Alert : Palette.White, -1, Painter.Figures);
        paint.Text("fps", Edge - 38, corner + 22, 14, Palette.Dim);
        corner += 40;
    }
}
