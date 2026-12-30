using Godot;

// What the recordings do not have. They are of rested men, and of thinner ones.
internal sealed partial class Athlete
{
    // A tired man's trunk sinks over his hips, his shoulders come forward, his arms get heavy and his head goes down when nothing happens near him.
    private void Bear(BodyFrame p)
    {
        float worn = Ease(.25f, .75f, p.Tired) * (p.Holding || p.Keeper ? 0 : 1), slow = 1 - Ease(2, 6, p.Speed);
        if (worn < .01f) return;
        Add(Bone.Spine, new Vector3(-.05f, 0, 0) * worn);
        Add(Bone.Ribs, new Vector3(-.05f, 0, 0) * worn);
        Add(Bone.Chest, new Vector3(-.06f, 0, 0) * worn);
        Add(Bone.Neck, new Vector3(.10f - .12f * slow, 0, 0) * worn);
        for (int i = 0; i < 2; i++) Add(Bone.Clav(i), new Vector3(0, i == 0 ? -.10f : .10f, 0) * worn);

        // Turned in the frame of the bone that it hangs from, by an angle about each axis: x backwards, y to the left, z to the left side.
        void Add(int bone, Vector3 by) => pose.Q[bone] = (Turned(by) * pose.Q[bone]).Normalized();
    }

    // How far out an upper arm hangs at rest, in radians, and how close a wrist comes to the middle of the body, in metres for a man of 1.80 m: beside the thigh and the shorts over it.
    private const float ArmOut = .10f, WristOut = .245f;

    // The men who were recorded wore markers on their hips and thighs and kept their arms away from them. Without anything to do an arm hangs down: the whole of it turns in about the
    // shoulder, and the elbow bends in front of him and not out to the side.
    private void Hang(BodyFrame p)
    {
        float idle = (1 - Ease(1.8f, 4, p.Speed)) * (1 - busy) * (p.Keeper ? 1 - Ease(0, 1, ready) : 1);
        if (idle < .01f || p.Holding || p.Gesture != Gesture.None || p.Cheer >= 0) return;
        for (int i = 0; i < 2; i++)
        {
            float way = i == 0 ? -1 : 1;
            var shoulder = rig.At[Bone.Arm(i)];
            // The upper arm first, and then the forearm as far as the wrist stays beside the thigh.
            var down = rig.At[Bone.Fore(i)] - shoulder;
            float open = Mathf.Atan2(down.X * way, -down.Y);
            if (down.Y > -.1f) continue;
            rig.Turn(Bone.Arm(i), new Quaternion(Vector3.Back, -way * Mathf.Max(open - ArmOut, 0) * idle));
            var low = rig.At[Bone.Hand(i)] - rig.At[Bone.Fore(i)];
            if (low.Y > -.08f) continue;
            float splay = Mathf.Atan2(low.X * way, -low.Y), least = Mathf.Atan2(WristOut * rig.Shin / .432f - rig.At[Bone.Fore(i)].X * way, -low.Y);
            rig.Turn(Bone.Fore(i), new Quaternion(Vector3.Back, -way * (splay - Mathf.Clamp(splay, Mathf.Max(least, -.05f), Mathf.Max(least, .06f))) * idle));
        }
    }
}
