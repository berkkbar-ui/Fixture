using Godot;
using FootballSim;
using System;

// What somebody says with his arms, see AthleteSigns.cs. Officials: Point, the two cards, Flag, and Advantage with both arms. Those beside the pitch sit, fold their arms, put
// their hands on their hips and shake their fists. Players ask for the ball, clap, rest their hands on their knees and celebrate.
internal enum Gesture { None, Point, YellowCard, RedCard, Flag, Advantage, Sit, Fold, Akimbo, Fists, Call, Clap, Knees, Sky, Ear, Wide, Heart }

// How somebody goes down: flat on his chest, over his shoulder and up again, backwards on his seat, on his hands and a knee, or on his hip.
internal enum Tumble { Flat, Roll, Back, Hands, Side }

// Everything the rig needs to show one player at one tick. Soon is how fast he will go the same way 0.12 seconds later,
// and Take is a number that stays the same for a whole action, to choose one of several clips with. Held counts the seconds a ball has been in his hands
// and is below 0 without one; Caught says so a moment before. Brace points from his body to the opponent he leans on, as far as he does,
// and Knock the way the last knock sent him. Cut is the time since he planted a foot to turn sharply, CutFoot which one and CutAt where on the pitch. Party is how the scorer celebrates, below 0 for everybody else. Stoop is how far
// he is down on a ball that he picks up. Way is where his next touch sends the ball, Hop the time since he was at the top of a jump over a man who slides in,
// Craft how good he is on the ball from 0 to 1, Rests that he stands with a sole on it, DueStride his stride at the next touch, and Tired how much of his strength is gone. Ages are seconds since an event; negative ages lead up to it.
internal readonly record struct BodyFrame(Vector3 Position, float Heading, float Speed, float Course, float Soon,
    float Stride, float Lean, float Pitch, float Shield, Vector3 Brace, Vector3 Knock, bool Carry, bool Alert,
    Touch Contact, Kick Kick, float Age, float Duration, float Power, Style Style, int Foot, Vector3 Target,
    bool Keeper, bool Slide, float Dive, float Altitude, int Hands, float Grip, float Held, bool Caught,
    float Gaze, float Nod, float Cheer, float Gloom, float Fall, float Stumble,
    int TouchFoot, float Tap, int TouchKind, Vector3 Dribble, Trick Skill, float SkillAge,
    float Due, int DueFoot, int DueKind, Vector3 Meet,
    int Take, Tumble Down,
    Gesture Gesture, bool Hidden, int Party = -1, float Cut = 9, int CutFoot = 0, Vector3 CutAt = default, float Stoop = 0,
    Vector3 Way = default, float Hop = 9, float Craft = .5f, bool Rests = false, float DueStride = 0, float Tired = 0)
{
    public bool Holding => Held >= 0;

    // Someone who only stands or walks.
    public static BodyFrame Standing(Vector3 position, float heading) => new(position, heading, 0, heading, 0, 0, 0, 0, 0, default, default, false, false,
        Touch.None, Kick.None, 99, 1, 0, Style.Normal, 1, default, false, false, 0, 0, 0, 0, -1, false, 0, 0, -1, -1, 99, 99, 0, 99, 0, default, Trick.None, 99,
        99, 0, 0, default,
        0, Tumble.Flat,
        Gesture.None, false);

    // The body between two recorded ticks.
    public static BodyFrame Blend(BodyFrame a, BodyFrame b, float t)
    {
        if (t <= 0 || a.Position.DistanceSquaredTo(b.Position) > 9) return a;
        float d = b.Stride - a.Stride, dt = t / 120f;
        if (d < -Mathf.Pi) d += Mathf.Tau;
        if (d > Mathf.Pi) d -= Mathf.Tau;
        return a with
        {
            Position = a.Position.Lerp(b.Position, t),
            Heading = Mathf.LerpAngle(a.Heading, b.Heading, t),
            Speed = Mathf.Lerp(a.Speed, b.Speed, t),
            Stride = Mathf.PosMod(a.Stride + d * t, Mathf.Tau),
            Lean = Mathf.Lerp(a.Lean, b.Lean, t),
            Pitch = Mathf.Lerp(a.Pitch, b.Pitch, t),
            Brace = a.Brace.Lerp(b.Brace, t),
            Course = Mathf.LerpAngle(a.Course, b.Course, t),
            Gaze = Mathf.Lerp(a.Gaze, b.Gaze, t),
            Nod = Mathf.Lerp(a.Nod, b.Nod, t),
            Cheer = a.Cheer < 0 ? a.Cheer : a.Cheer + dt,
            Gloom = a.Gloom < 0 ? a.Gloom : a.Gloom + dt,
            Fall = a.Fall + dt,
            Stumble = a.Stumble + dt,
            SkillAge = a.SkillAge + dt,
            Age = a.Age + dt,
            Cut = a.Cut + dt,
            Hop = a.Hop + dt,
            Held = a.Held < 0 ? a.Held : a.Held + dt,
            Tap = a.Tap + dt,
            Due = a.Due > 9 ? a.Due : Math.Max(0, a.Due - dt),
            Stoop = Mathf.Lerp(a.Stoop, b.Stoop, t),
            Grip = Mathf.Lerp(a.Grip, b.Grip, t)
        };
    }
}

// The action a player has under way, as the fields of Athlete below.
internal readonly record struct Doing(Touch Action, Kick Kick, int Foot, float Duration, float Power, Style Style, Vector3 Contact, Vector3 TouchPoint,
    int Tick, bool Sliding, float Dive, float Altitude, Tumble Tumble, int Still, int CutTick, int CutFoot, Vector3 CutAt, int HopTick);

internal sealed partial class Athlete
{
    private Touch action;
    private Kick kick;
    private int foot, actionTick;
    private float duration, power;
    private Style style;
    private Vector3 contact, touchPoint;
    private bool sliding;
    private float dive, altitude;
    private Tumble tumble;

    // All that Capture remembers from one tick to the next.
    public Doing Memory
    {
        get => new(action, kick, foot, duration, power, style, contact, touchPoint, actionTick, sliding, dive, altitude, tumble, still, cutTick, cutFoot, cutAt, hopTick);
        set => (action, kick, foot, duration, power, style, contact, touchPoint, actionTick, sliding, dive, altitude, tumble, still, cutTick, cutFoot, cutAt, hopTick) = value;
    }

    // When, with which foot and where he last planted it to turn sharply.
    private int cutTick, cutFoot;
    private Vector3 cutAt;

    // The foot comes down ahead of him to brake, and away from where he wants to go to push him there: further, the sharper the turn. About as far from under the hips as
    // in filmed cuts, 0.3 to 0.45 m.
    private void TrackCut(Player p, int tick)
    {
        float pace = p.Velocity.Length();
        // Nobody turns sharply below 2.2 m/s. Whoever does so at rest was put somewhere else in the same tick, by a whistle, and has no way to turn from.
        // A small change of direction needs no foot put out for it: it is made in the stride.
        if (p.Cut != Player.Plant || pace < 1 || Mathf.Abs(p.CutWay) < .6f) return;
        (cutTick, cutFoot) = (tick, p.PlantFoot);
        float sharp = Mathf.Min(1, Mathf.Abs(p.CutWay) / 1.4f), half = Mathf.Abs(p.CutWay) / 2;
        System.Numerics.Vector2 old = p.Velocity / pace, side = new(-old.Y, old.X);
        // Against the change of his velocity, which points halfway between backwards and the new way.
        float turn = Math.Sign(p.CutWay) * (Mathf.Pi / 2 + half);
        var away = -(old * Mathf.Cos(turn) + side * Mathf.Sin(turn));
        // The foot outside the turn goes out for it. Caught on the other one he pushes off under his hips, or he would cross his legs.
        bool outside = p.PlantFoot == (p.CutWay > 0 ? 1 : 0);
        cutAt = World(p.P + p.Velocity * (Player.Landing / 120f + .05f) + away * (outside ? .26f + .16f * sharp : .08f), 0);
    }

    // The tick at which he is highest over the legs of an opponent who slides in at him.
    private int hopTick;
    // Ticks from the push-off of such a jump to its top.
    private const int Rise = 26;

    // A runner jumps over a slide that is about to pass under him. One who is brought down by it falls instead.
    private void TrackHop(Player p, Match match)
    {
        float pace = p.Velocity.Length();
        if (match.Tick < hopTick + 40 || pace < 2.5f || match.State != Phase.Play || p.Kicking(match.Tick) || p.Slide > 0 || p.Grounded(match.Tick)) return;
        for (int i = (1 - p.Team) * 11; i < (2 - p.Team) * 11; i++)
        {
            var foe = match.Players[i];
            if (foe.Slide == 0 || foe.Keeper) continue;
            // His legs, a good half metre ahead of his hips, against this man's feet.
            System.Numerics.Vector2 gap = foe.P + foe.Face * .55f - p.P, closing = foe.Velocity - p.Velocity;
            float when = -System.Numerics.Vector2.Dot(gap, closing) / Math.Max(.01f, closing.LengthSquared());
            if (when < .08f || when > Rise / 120f || (gap + closing * when).Length() > .6f) continue;
            hopTick = match.Tick + Math.Max(10, (int)(when * 120));
            return;
        }
    }

    // Ticks he has stood still, and how many of them make a rest.
    private int still;
    private const int Settled = 120;

    // Before the first tick of a match. Not when somebody else takes his place: that happens while drawing, also in a replay, and the match goes on meanwhile.
    public void Forget() => Memory = new Doing { Foot = 1, Tick = -1000, CutTick = -1000, HopTick = -1000 };

    private static Vector3 World(System.Numerics.Vector2 p, float h) => new(p.X, h, -p.Y);

    // Sample a player after a simulation tick. Called once per tick, in order: it remembers the action under way.
    public BodyFrame Capture(Player p, Match match, float cheer, float gloom, ContactEvent? hit)
    {
        TrackAction(p, match);
        TrackCut(p, match.Tick);
        TrackHop(p, match);
        if (p.FallTick == match.Tick) tumble = WayDown(p, match);
        if (p.TouchTick == match.Tick) touchPoint = World(match.Ball.P, match.Ball.H);
        if (hit is ContactEvent e && !e.Save)
        {
            foot = Math.Clamp(e.Foot, 0, 1);
            contact = World(e.Ball, e.BallHeight);
        }
        float stoop = match.Stoop(p);
        float grip = p.Holding ? 1 : p.Keeper ? 1 - Ease(.015f, .17f, (match.Tick - p.SaveTick) / 120f) : Ease(.3f, 1, stoop);
        int hands = p.Holding || stoop > 0 ? 3 : p.SaveHands;
        float held = !p.Holding ? -1 : (match.Tick - p.HoldTick) / 120f;
        var ball = match.Seen;
        var target = grip > 0 ? !p.Keeper || held > Hug || p.HoldTick > p.SaveTick ? World(ball.P, ball.H) : new Vector3(p.SaveX, p.SaveH, -p.SaveY) : contact;
        // A thrown ball is held in both hands until it leaves them, and they part from the place where it did.
        if (action == Touch.Control && kick == Kick.Throw)
        {
            float gone = Math.Max(0, match.Tick - actionTick) / 120f;
            if (gone < .15f)
            {
                grip = 1 - Ease(0, .15f, gone);
                hands = 3;
                target = World(match.Ball.P - match.Ball.Velocity * gone, match.Ball.H - match.Ball.Lift * gone);
            }
        }
        var face = p.Face;
        bool moving = match.State is not (Phase.Interval or Phase.Finished);
        float speed = moving ? p.Velocity.Length() : 0;
        // Lean is the simulation's smoothed acceleration, 0.016 per m/s². Balance needs its tangent to match a/g; runners show about two thirds.
        const float g = .016f * 9.81f;
        float across = (p.Lean.X * face.Y - p.Lean.Y * face.X) / g, along = (p.Lean.X * face.X + p.Lean.Y * face.Y) / g;
        var toBall = ball.P - p.P;
        float far = toBall.Length(), gaze = 0, nod = 0;
        if (far > .3f)
        {
            gaze = Mathf.Clamp(Mathf.Atan2(face.X * toBall.Y - face.Y * toBall.X, face.X * toBall.X + face.Y * toBall.Y), -1.15f, 1.15f);
            nod = Mathf.Atan2(ball.H - 1.65f, far);
        }
        // A dribbler glances between the ball and the pitch ahead.
        float craft = Math.Clamp(.5f + .4f * p.Is(Stat.Dribbling), 0, 1);
        bool dribbling = p.Id == match.Carrier && match.State == Phase.Play && !match.Placed;
        if (dribbling)
        {
            // The better he is with it, the less he has to look at it.
            gaze *= .4f;
            nod = -.50f + .26f * craft - .16f * Mathf.Sin(match.Tick * .021f + p.Id);
        }
        // Knees bend before a jump in the wall and after it.
        int leap = match.Tick - p.LeapTick;
        bool alert = leap is > -24 and < 0 or > Match.LeapTicks and < Match.LeapTicks + 16 || p.Keeper ? far < 34 && match.Carrier != p.Id : p.Jockeying || p.Rushing && far < 3.5f;
        still = speed < (still > Settled ? .5f : .15f) ? still + 1 : 0;
        // With time on the ball he puts a sole on it.
        bool rests = dribbling && still > 30 && far is > .2f and < .8f && match.Tick - p.TouchTick > 24 && p.Shield <= 0 && !p.Kicking(match.Tick) && ball.H < .2f && toBall.X * face.X + toBall.Y * face.Y > .15f;
        if (rests) target = World(ball.P, ball.H);
        var rest = cheer >= 0 ? Gesture.None : Manner(p, match, speed, far, gloom, ref target);
        int party = cheer >= 0 && match.State == Phase.Goal && !match.OwnGoal && p.Id == match.Last ? (int)match.Party : -1;
        return new BodyFrame(World(p.P, Match.Rise(p, match.Tick)), Mathf.Atan2(-face.X, face.Y), speed, speed > .05f ? Mathf.Atan2(-p.Velocity.X, p.Velocity.Y) : Mathf.Atan2(-face.X, face.Y), speed,
            p.Stride, Mathf.Atan(across) * .66f, Mathf.Atan(along) * .4f, p.Shield, Pressed(p, match), Turned(p, p.StumbleDir), p.Id == match.Carrier, alert,
            action, kick, (match.Tick - actionTick) / 120f, duration, power, style, foot, target,
            p.Keeper, sliding, dive, altitude, hands, grip, held, p.Holding,
            gaze, nod, cheer, gloom, (match.Tick - p.FallTick) / 120f, (match.Tick - p.StumbleTick) / 120f,
            p.TouchFoot, (match.Tick - p.TouchTick) / 120f, p.TouchKind, touchPoint, match.Tick - p.TrickTick < 130 ? p.Trick : Trick.None, (match.Tick - p.TrickTick) / 120f, 99, 0, 0, default,
            // While somebody holds the button his strike is put off from tick to tick. What stays the same is when he began.
            ((kick != Kick.None ? p.KickStart : actionTick) & 0xffff) * 5 + p.Id, tumble,
            rest, p.SentOff && match.State != Phase.Stopped, party, (match.Tick - cutTick) / 120f, cutFoot, cutAt, stoop, default, (match.Tick - hopTick) / 120f, craft, rests, Tired: 1 - p.Stamina);
    }

    // The latest strike, tackle, dive or touch, which the pose plays out over the following ticks.
    // The lead-in to something he does a moment from now.
    public BodyFrame Prepare(BodyFrame now, Deed deed, int tick)
    {
        float left = (deed.Tick - tick) / 120f;
        bool misjudged = now.Contact == Touch.Save && now.Slide && deed.Ball.Y < Overhead;
        // The hands of a keeper find their way to the ball, also when he is in the air already.
        float grip = deed.Contact == Touch.Save ? Ease(Foresight.Ahead / 120f, 0, left) : 0;
        if (grip > now.Grip) now = now with { Target = deed.Ball, Hands = 3, Grip = grip };
        if (now.Age < .2f && !misjudged || now.Fall < 1.9f || now.Contact == Touch.Save && now.Dive != 0 && now.Age < .5f) return now;
        // Whoever has to reach sideways is at full stretch when he meets the ball.
        float side = (deed.Ball - now.Position).Dot(new Vector3(Mathf.Cos(now.Heading), 0, -Mathf.Sin(now.Heading)));
        float way = deed.Contact == Touch.Save ? Reach(side) : 0;
        return now with
        {
            Contact = deed.Contact, Kick = Kick.None, Age = (way != 0 ? Stretch : 0) - left, Slide = false, Target = deed.Ball, Foot = side < 0 ? 0 : 1,
            Dive = way, Altitude = Mathf.Clamp((deed.Ball.Y - .15f) / 1.8f, 0, 1)
        };
    }

    // A keeper takes a ball below this height with his feet on the ground.
    private const float Overhead = 1.7f;
    private static float Reach(float side) => Mathf.Abs(side) < .55f ? 0 : side < 0 ? -1 : 1;

    // Ticks before a header at which his knees bend and his arms go up for it.
    private const int Climb = 40;

    private void TrackAction(Player p, Match match)
    {
        if (p.Kicking(match.Tick) && match.Tick >= (p.KickKind == Kick.Header ? Math.Min(p.SwingStart, p.KickStrike - Climb) : p.SwingStart))
        {
            // Strikes are known in advance, so the swing leads up to the planned contact.
            action = p.KickKind switch
            {
                Kick.Header => Touch.Header,
                Kick.Throw => Touch.Control,
                Kick.Shot or Kick.Volley or Kick.Punt => Touch.Laces,
                _ => Touch.Instep
            };
            kick = p.KickKind;
            actionTick = p.KickStrike;
            duration = Math.Max(1, actionTick - p.SwingStart) / 120f;
            power = p.KickPower;
            style = p.KickStyle;
            foot = p.KickFoot;
            sliding = false;
            var point = MathGame.ContactPoint(p.P, p.Face, foot, p.KickKind);
            float height = kick is Kick.Header or Kick.Volley or Kick.Punt ? match.Ball.After(Math.Max(0, actionTick - match.Tick)).H : MathGame.R;
            contact = World(point, height);
            return;
        }
        // A tackle attempt comes from the simulation; a committed run-in becomes a slide, a stab otherwise.
        if (p.TackleTick == match.Tick && match.Tick - actionTick > 40)
        {
            // A standing tackle leads up to the tick at which the boot is there, and first of all he runs the step or two that it takes.
            bool slides = p.Slide > 0;
            foot = p.LungeFoot;
            Begin(Touch.Tackle, slides ? match.Tick : p.LungeTick + Match.Lunge);
            (sliding, power) = (slides, 1);
            contact = World(slides ? p.P + p.Face * .8f : p.LungeTick > match.Tick ? match.Ball.After(p.LungeTick + Match.Lunge - match.Tick).P : p.LungeAt, MathGame.R);
        }
        if (action == Touch.Tackle && !sliding)
        {
            if (p.LungeTick <= match.Tick && match.Tick < p.LungeTick + Match.Lunge) contact = World(p.LungeAt, MathGame.R);
            // Whether he got it says how he comes out of it.
            if (p.LungeTick + Match.Lunge == match.Tick) power = p.TackleMet;
        }
        if (p.Keeper && p.DiveTick == match.Tick)
        {
            Begin(Touch.Save, match.Tick);
            // No direction means a jump on the spot, for a ball above his head.
            sliding = p.DiveDir == default;
            dive = sliding ? 0 : Side(p, p.P + p.DiveDir) < 0 ? -1 : 1;
            altitude = Mathf.Clamp((p.DiveH - .15f) / 1.8f, 0, 1);
            contact = World(p.P + p.Face * .2f, Mathf.Clamp(p.DiveH, 1.9f, 2.75f));
        }
        if (p.LastAction == match.Tick && p.Contact is not Touch.Control)
        {
            // He jumped, but the ball drops into his arms.
            if (action == Touch.Save && sliding && p.SaveTick == match.Tick && p.SaveH < Overhead) action = Touch.None;
            bool underway = action == p.Contact && (action == Touch.Tackle || action == Touch.Save) && match.Tick - actionTick < 70;
            bool struck = kick != Kick.None && actionTick == match.Tick;
            if (!underway && !struck)
            {
                Begin(p.Contact, match.Tick);
                // A touch he did not plan happens where the ball is now.
                if (action is Touch.Header or Touch.Chest or Touch.Block) contact = World(match.Ball.P, match.Ball.H);
                if (action == Touch.Block) foot = Side(p, match.Ball.P) < 0 ? 0 : 1;
                if (action == Touch.Save)
                {
                    sliding = false;
                    dive = Reach(Side(p, new(p.SaveX, p.SaveY)));
                    altitude = Mathf.Clamp((p.SaveH - .15f) / 1.8f, 0, 1);
                    // The arms are already at the ball: enter the dive at full stretch.
                    if (dive != 0) actionTick -= (int)(Stretch * 120);
                }
            }
        }
    }

    // A runner goes on the way he ran. A slower man falls away from the one who brought him down.
    private static Tumble WayDown(Player p, Match match)
    {
        float near = 9, ahead = 0;
        for (int i = (1 - p.Team) * 11; i < (2 - p.Team) * 11; i++)
        {
            var to = match.Players[i].P - p.P;
            if (to.Length() >= near) continue;
            near = to.Length();
            ahead = System.Numerics.Vector2.Dot(to, p.Face) / Math.Max(near, .01f);
        }
        float pace = System.Numerics.Vector2.Dot(p.Velocity, p.Face), across = Math.Abs(Turned(p, p.StumbleDir).X);
        // Swept from the side he goes down on his hip, caught lightly from behind on his hands, and at a sprint he rolls.
        return pace < 2 && ahead > -.3f || ahead > .5f && pace < 4 ? Tumble.Back : across > .6f && pace < 6.5f ? Tumble.Side
            : pace > 5.5f || pace > 3.5f && (match.Tick + p.Id) % 3 == 0 ? Tumble.Roll : (match.Tick + p.Id) % 2 == 0 ? Tumble.Hands : Tumble.Flat;
    }

    private void Begin(Touch what, int tick)
    {
        action = what;
        kick = Kick.None;
        actionTick = tick;
        sliding = false;
    }

    // A direction on the pitch as his body sees it: x to his right, z behind him.
    private static Vector3 Turned(Player p, System.Numerics.Vector2 way) =>
        new(way.X * p.Face.Y - way.Y * p.Face.X, 0, -way.X * p.Face.X - way.Y * p.Face.Y);

    // Where the opponent is who leans on him.
    private static Vector3 Pressed(Player p, Match match)
    {
        if (p.Brace <= .01f) return default;
        System.Numerics.Vector2 best = default;
        float near = 1.4f;
        for (int i = 11 - p.Team * 11; i < 22 - p.Team * 11; i++)
        {
            var to = match.Players[i].P - p.P;
            float far = to.Length();
            if (far >= near || far < .01f) continue;
            (near, best) = (far, to / far);
        }
        return Turned(p, best) * p.Brace;
    }

    // How far a point lies to his right, or to his left below 0.
    private static float Side(Player p, System.Numerics.Vector2 point) =>
        (point.X - p.P.X) * p.Face.Y - (point.Y - p.P.Y) * p.Face.X;
}
