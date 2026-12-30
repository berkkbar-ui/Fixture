using Godot;
using System;

// How his shirt and shorts fall. Each was draped once as he stands, runs, holds his arms up and bends forward (tools/blender/garment.py), and what his limbs do says how much of
// each is seen now: in the shape of the cloth, and in the pictures of its folds (cloth.gdshader). Read from the finished pose, so nothing here changes how he moves.
internal sealed partial class Athlete
{
    private const int ShirtRunL = 0, ShirtRunR = 1, ShirtUpL = 2, ShirtUpR = 3, ShirtBow = 4, ShortsRunL = 5, ShortsRunR = 6, ShortsBow = 7;
    private static readonly string[] Drapes = ["ShirtRunL", "ShirtRunR", "ShirtUpL", "ShirtUpR", "ShirtBow", "ShortsRunL", "ShortsRunR", "ShortsBow"];
    // How far a limb was ahead in the draped poses, as the sine of its angle: both arms of a runner together, both thighs, and one thigh of a man who crouches.
    private const float Arms = 1.41f, Thighs = 1.32f, Crouch = .88f;
    private readonly int[] drapes = new int[Drapes.Length];
    private readonly float[] hung = new float[Drapes.Length];
    private Vector4 shirtHangs, shortsHang, armsShown = new(9, 9, 9, 9), legsShown = new(9, 9, 9, 9);

    private void FindDrapes()
    {
        for (int k = 0; k < Drapes.Length; k++) drapes[k] = mesh.FindBlendShapeByName(Drapes[k]);
        Array.Fill(hung, -1);
        (armsShown, legsShown) = (new(9, 9, 9, 9), new(9, 9, 9, 9));
    }

    private void Drape(float dt, bool jump)
    {
        // Which way the upper arms and thighs point, as chest and hips see it: ahead is -z.
        Vector3 Limb(int root, int bone, Vector3 rest) => rig.G[root].Inverse() * (rig.G[bone] * rest);
        Vector3 left = Limb(Bone.Chest, Bone.Arm(0), Vector3.Left), right = Limb(Bone.Chest, Bone.Arm(1), Vector3.Right);
        float thighL = -Limb(Bone.Hips, Bone.Thigh(0), Vector3.Down).Z, thighR = -Limb(Bone.Hips, Bone.Thigh(1), Vector3.Down).Z;
        // With the left leg ahead the right arm is.
        float swing = (left.Z - right.Z) / Arms, stride = (thighL - thighR) / Thighs, bow = Mathf.Clamp(Mathf.Min(thighL, thighR) / Crouch, 0, 1);
        var wantArms = new Vector4(Mathf.Clamp(swing, 0, 1), Mathf.Clamp(-swing, 0, 1), Ease(-.55f, .70f, left.Y), Ease(-.55f, .70f, right.Y));
        var wantLegs = new Vector4(Mathf.Clamp(stride, 0, 1), Mathf.Clamp(-stride, 0, 1), bow, 0);
        // Cloth comes a moment later than the limb that pulls it.
        float share = jump ? 1 : 1 - Mathf.Exp(-22 * dt);
        (shirtHangs, shortsHang) = (shirtHangs.Lerp(wantArms, share), shortsHang.Lerp(wantLegs, share));
        var on = small ? light : mesh;
        if (Far(shirtHangs, armsShown)) on.SetInstanceShaderParameter("arms", armsShown = shirtHangs);
        if (Far(shortsHang, legsShown)) on.SetInstanceShaderParameter("legs", legsShown = shortsHang);
        // Far away the shape of the cloth is less than a point of the picture.
        if (small) return;
        float raisedBoth = (shirtHangs.Z + shirtHangs.W) / 2, bent = shortsHang.Z * (1 - raisedBoth);
        Hang(ShirtRunL, shirtHangs.X * (1 - raisedBoth));
        Hang(ShirtRunR, shirtHangs.Y * (1 - raisedBoth));
        Hang(ShirtUpL, shirtHangs.Z);
        Hang(ShirtUpR, shirtHangs.W);
        Hang(ShirtBow, bent);
        // The shapes of the shorts stay unused: draped on a raised thigh, they throw up a flap between the legs in a sprint and let the thigh through. See HANDOFF.md.

        void Hang(int k, float much)
        {
            if (drapes[k] < 0 || Mathf.Abs(much - hung[k]) < .015f) return;
            mesh.SetBlendShapeValue(drapes[k], hung[k] = much);
        }

        static bool Far(Vector4 a, Vector4 b) => (a - b).LengthSquared() > 2e-4f;
    }
}
