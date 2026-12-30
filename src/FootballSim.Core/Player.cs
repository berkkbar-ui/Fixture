using V = System.Numerics.Vector2;

namespace FootballSim
{
    // Who he is and what he is doing. Legs.cs says how he moves.
    public sealed partial class Player
    {
        public Player Copy() => (Player)MemberwiseClone();
        public int Id, Cooldown, LastAction, Decision;
        // How pressed the computer's man on the ball feels, from 0 to 1. He takes a moment to notice (see Match.Feel).
        public float Felt;
        // Tick of the latest tackle attempt, whether or not it reached the ball (read by presentation).
        public int TackleTick = -1000, DiveTick = -1000;
        // How well his latest standing tackle met the ball (see Match.ResolveLunge): 0 missed, for the picture.
        public float TackleMet;
        // Whether he went in hard, by order.
        public bool TackleHard;
        // How fast he throws himself into a slide, in m/s.
        public float SlidePace;
        // The latest jump, in a wall or over a leg (see Match.Rise).
        public int LeapTick = -1000;
        // Ticks left in a slide tackle or keeper dive (steering locked while > 0).
        public int Slide, Down, Bookings, Offences, FallTick = -999;
        public bool SentOff => Bookings >= 2;
        public int Team => Id / 11;
        // His place in the formation, as in Positions.Of. He begins in that of his number in the match and may be sent to another one.
        public int Spot;
        // Whether he has to be in his place as soon as he can.
        public bool Haste;
        // What is left of him for the rest of the match, from 1 at kick-off, and what a metre takes of it. His breath never comes back beyond it.
        public float Fresh = 1, Wear;
        public bool Keeper => Id % 11 == 0;

        public V P, Velocity, Face, Lean, Target;
        // The target as last planned, how far that plan moved it, and how far it moves in a tick until the next one.
        public V Planned, Shift, Drift;
        // Who he is, the place he plays and his role there. Strange is how little he knows that place, from 0 at home to .75.
        public Profile Who { get; private set; } = null!;
        public Position Place { get; private set; }
        public Role Role { get; private set; }
        public float Strange { get; private set; }
        // How far a stat is above 75, in the steps of Profile.
        public float Is(Stat stat) => Who.Scale(stat);
        // The same as a share of a perfect execution.
        public float Rate(Stat stat) => Rate(Who.Scale(stat));
        public static float Rate(float steps) => .885f + .09f * steps;
        public bool Has(Talent talent) => Who.Has(talent);

        // What his stats make of his body: top speed (m/s), push-off and grip in a bend (m/s²).
        public float Pace, Drive, Grip;
        // How he is built, from -1 (light and nimble) to 1 (heavy and strong), and 0 for an ordinary man and for keepers. It makes nobody better: what a light man gains in answering soon he
        // loses when somebody leans on him. Without it all of them moved alike, because a good stat is worth a few hundredths and no thumb feels that.
        public float Build;
        // How well he keeps a ball at his feet, on the scale of Is.
        public float Feet => .5f * (Is(Stat.Dribbling) + Is(Stat.BallControl));
        // Balance is what he has of it at this moment. Brace is 1 while leaning on an opponent and fades, BraceSide is where he is (+1 left).
        public float Balance = 1, Brace, BraceSide;
        public Touch Contact;
        public bool Rushing;
        // A CPU carrier keeping the ball until something better turns up.
        public bool Holds;
        public float Shield, Stamina = 1;
        // Preferred foot: 0 left, 1 right. WeakFoot scales accuracy with the other foot (0..1).
        public int Foot => Who.Foot;
        public float WeakFoot => .2f * Who.Weak;

        public void Be(Profile who, Position place, Role role)
        {
            (Who, Place, Role, Strange) = (who, place, role, 1 - who.Fit(place));
            Pace = 8 + .6f * Is(Stat.SprintSpeed);
            Drive = MathGame.PushOff * Beyond(Is(Stat.Acceleration), .08f, .11f) * (Has(Talent.Starter) ? 1.015f : 1);
            // More than his pace gains him, or the quick would be the slowest to turn.
            Grip = MathGame.Studs * Beyond(Is(Stat.Agility), .12f, .15f);
            Build = Math.Clamp((who[Stat.Strength] - .5f * (who[Stat.Agility] + who[Stat.Balance])) / 25, -1, 1);
        }

        // The best are nearer to what a body can do at all than the slow ones are to them.
        static float Beyond(float steps, float up, float down) => 1 + steps * (steps > 0 ? up : down);

        // Timed strike. KickStrike is the tick of boot (or head or hand) contact with the ball.
        public Kick KickKind;
        public int KickStart = -1000, KickStrike = -1000, KickFoot = 1, KickTarget = -1, KickResult;
        public V KickAim;
        public float KickPower;
        public bool KickHuman, KickGiveGo;
        public Assist KickAssist;
        public Act KickAct;
        public Style KickStyle;
        // Skill move: its start, the way in, the way out and the speed carried into it.
        public Trick Trick;
        public int TrickTick = -1000;
        public V TrickFrom, TrickExit;
        public float TrickSpeed;
        // He stands still in the wall until this tick.
        public int WallUntil = -1;
        // Low, sideways-on defending stance (read by presentation).
        public bool Jockeying;
        // Dribble touches: tick and foot of the latest touch, and its kind (0 close, 1 running, 2 knock-on, 3 first touch, 4 laid ready for a kick, 9 in a move).
        public int TouchTick = -1000, TouchFoot, TouchKind;
        // Goalkeeper hand contact: tick, ball centre at contact (x, y, height), catch or parry, hands used (1 L, 2 R, 3 both).
        public int SaveTick = -1000, SaveHands;
        public float SaveX, SaveY, SaveH;
        public bool SaveCatch, Holding;
        // Tick at which a keeper took the ball into his hands (see Match.HoldLimit).
        public int HoldTick = -1000;
        // Standing tackle lunge and its foot.
        public int LungeTick = -1000, LungeFoot = 1;
        // Where that boot is sent: to where the ball looked like being as it went out.
        public V LungeAt;
        // A collision stagger (presentation) and the tick a run was requested until.
        public int StumbleTick = -1000;
        public V StumbleDir;
        // A run off the ball, in one or two parts: until RunTurn he goes to RunTarget, then to RunNext. Before the ball is played he
        // goes no further than Early metres beyond the last defender but one.
        public int RunUntil = -1, RunTurn = -1;
        public V RunTarget, RunNext;
        public float Early;

        public void Dart(V target, int until, float early = -.3f)
        {
            RunTarget = RunNext = target;
            (RunUntil, RunTurn, Early) = (until, -1, early);
        }

        // The tick at which he means to meet a ball that is on its way (see Match.Meeting).
        public int MeetsAt = -1000;
        public V MeetsSpot, MeetsStick;

        // A long touch he has been asked for: until when, and which way.
        public int PushUntil = -1;
        public V PushWay;
        // Direction of the strike chosen at wind-up (the body turns toward it).
        public V KickDir;
        // How far his body deceives whoever tries to read the direction of a shot or cross from it: -1 to 1, mostly little.
        public float KickFeint;
        // A pressed action waiting for the ball (one-touch passes, volleys, headers).
        public Command Intent;
        public int IntentUntil = -1;
        // CPU plan for the next strike: receiver, destination and technique.
        public int PlanTarget = -1;
        public V PlanDest;
        public Act PlanAct;
        public float PlanPower;
        // Goalkeeper dive: its direction (none for a jump on the spot), the height the hands go to and how far they stay from full stretch.
        public V DiveDir;
        public float DiveH, DiveShort;
        public int DiveFor = -1000;
        // The backswing begins at most one full wind-up before contact; before that a first-time striker is still
        // running onto the ball (the presentation plays approach strides, then the swing).
        public int SwingStart => Math.Max(KickStart, KickStrike - MathGame.WindUp(KickKind, KickPower, KickStyle));
        // On the ground after a fall, until he has climbed back to his feet.
        public bool Grounded(int tick) => tick - FallTick < 165;
        public bool Tricking(int tick) => Trick != Trick.None && tick - TrickTick < Match.TrickTicks(Trick);
        public bool Kicking(int tick) => KickKind != Kick.None && tick <= KickStrike;
    }
}
