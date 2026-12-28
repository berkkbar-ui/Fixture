using Godot;

// Screens differ in shape, and the picture fills all of them. A wider one than 16:9 shows more at the sides. A narrower one shows more above and below,
// so that nobody at the edge is lost.
internal static class Lens
{
    private const float Usual = 16 / 9f;

    // degrees: how much is seen from top to bottom on a screen of 16:9.
    public static void See(this Camera3D camera, float degrees)
    {
        var size = camera.GetViewport().GetVisibleRect().Size;
        float more = size.X < 1 ? 1 : Mathf.Max(1, Usual * size.Y / size.X);
        camera.Fov = Mathf.RadToDeg(2 * Mathf.Atan(Mathf.Tan(Mathf.DegToRad(degrees) * .5f) * more));
    }
}
