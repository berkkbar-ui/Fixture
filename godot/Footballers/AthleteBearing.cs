using Godot;
using System;

// How he holds himself when nothing else asks for his body. The clips stand square and upright; a footballer stands on one leg with the other loose, one hip higher than the other, shoulders
// the other way and rounded, elbows bent and no two limbs alike, and he runs with his trunk ahead of his hips. Added to the pose of the gait, so that every action clip still replaces it.
internal sealed partial class Athlete
{
    private void Bear(BodyFrame p, float time)
    {
        float free = p.Holding || p.Keeper && p.Alert ? .25f : 1, still = (1 - moving) * (1 - .7f * ready) * free;
        if (still > .01f)
        {
            // Now and then he changes the leg he stands on, which takes him a second.
            float beat = time * (.16f + .02f * (self % 5)) + self * 1.7f, side = MathF.Tanh(5 * MathF.Sin(beat)), breath = MathF.Sin(time * 1.5f + self);
            float own = .75f + .5f * (self * 7 % 10) / 10f, w = still * own;
            pose.Hips += new Vector3(.034f * side, -.010f, 0) * w;
            Add(Bone.Hips, new Vector3(0, .05f * side, .075f * side) * w);
            Add(Bone.Spine, new Vector3(-.035f, -.03f * side, -.075f * side) * w);
            Add(Bone.Ribs, new Vector3(-.045f - .006f * breath, -.02f * side, -.035f * side) * w);
            Add(Bone.Chest, new Vector3(-.055f - .010f * breath, -.03f * side, 0) * w);
            // The chin stays level while the back is round.
            Add(Bone.Neck, new Vector3(.06f, 0, .02f * side) * w);
            Add(Bone.Head, new Vector3(.05f, .06f * MathF.Sin(beat * 1.7f), .03f * side) * w);
            for (int i = 0; i < 2; i++)
            {
                float out_ = i == 0 ? -1 : 1, loose = .5f + .5f * out_ * side, uneven = (self * (3 + i) % 7) / 7f;
                Add(Bone.Clav(i), new Vector3(0, .09f * out_, -.05f * out_) * w);
                // Hanging arms turn in and come forward a little; the elbows are never straight.
                Add(Bone.Arm(i), new Vector3(.05f + .10f * uneven, 0, .03f * out_) * w);
                Add(Bone.Fore(i), new Vector3(0, out_ * (.16f + .22f * uneven + .06f * loose), 0) * w);
                Add(Bone.Thigh(i), new Vector3(0, -.13f * out_, .035f * out_) * w);
            }
        }
        if (moving > .01f)
        {
            // Sprinters lean by 8 to 12 degrees, joggers by half of that.
            float lead = moving * free * (.025f + .085f * Ease(2.5f, 8, p.Speed));
            Add(Bone.Spine, new Vector3(-lead * .55f, 0, 0));
            Add(Bone.Ribs, new Vector3(-lead * .45f, 0, 0));
            Add(Bone.Chest, new Vector3(-lead * .35f, 0, 0));
            Add(Bone.Neck, new Vector3(lead * .65f, 0, 0));
            Add(Bone.Head, new Vector3(lead * .45f, 0, 0));
        }

        // Turned in the frame of the bone that it hangs from, by an angle about each axis: x backwards, y to the left, z to the left side.
        void Add(int bone, Vector3 by) => pose.Q[bone] = (Turned(by) * pose.Q[bone]).Normalized();
    }
}
