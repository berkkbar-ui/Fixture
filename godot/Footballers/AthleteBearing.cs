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
    // Half the width and the depth of his hips in shorts, with half a forearm.
    private const float Wide = .225f, Deep = .165f;

    // No arm goes through his own trunk: where a forearm or a hand would, it moves out to the side until it lies against him.
    private void OffHimself()
    {
        var hips = rig.G[Bone.Hips];
        // The trunk leans and bends: its middle at the height of a point lies on the way from the hips to the chest.
        var spine = hips.Inverse() * (rig.At[Bone.Chest] - rig.At[Bone.Hips]);
        for (int j = 0; j < 2; j++)
        {
            float side = j == 0 ? -1 : 1, far = 0;
            Vector3 wrist = rig.At[Bone.Hand(j)], palm = rig.PalmAt(j);
            foreach (var point in (ReadOnlySpan<Vector3>)[palm, wrist, wrist.Lerp(rig.At[Bone.Fore(j)], .5f)])
            {
                var at = hips.Inverse() * (point - rig.At[Bone.Hips]);
                at -= spine with { Y = 0 } * Mathf.Clamp(at.Y / spine.Y, 0, 1.6f);
                float across = at.Z / Deep, reach = Ease(-.40f, -.30f, at.Y) * (1 - Ease(.40f, .52f, at.Y));
                if (MathF.Abs(across) < 1) far = MathF.Max(far, (Wide * MathF.Sqrt(1 - across * across) - at.X * side) * reach);
            }
            if (far > .0005f) rig.ReachHand(j, wrist + hips * new Vector3(side * far, 0, 0), Ease(0, .03f, far));
        }
    }
}
