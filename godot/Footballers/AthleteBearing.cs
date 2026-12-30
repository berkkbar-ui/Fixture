using Godot;
using System;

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
}
