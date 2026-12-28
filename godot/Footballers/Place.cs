using Godot;

// Where a man stands, which way he is turned and how large he is. Everybody asks for that dozens of times in every picture, for himself and for those around him, and
// asking the engine takes longer than the answer. So it is kept here, and the engine is told once.
internal sealed class Place(Node3D node)
{
    private Transform3D here = Transform3D.Identity, back = Transform3D.Identity;
    private bool visible = true;

    public Transform3D Here => here;
    public Vector3 Position => here.Origin;
    public Basis Basis => here.Basis;
    public float Size { get; private set; } = 1;

    public bool Visible
    {
        get => visible;
        set
        {
            if (visible != value) node.Visible = visible = value;
        }
    }

    // size: 1 is that of his model. It stays until it is changed.
    public void Resize(float size)
    {
        Size = size;
        Stand(here.Origin, here.Basis.GetEuler().Y);
    }

    public void Stand(Vector3 at, float heading)
    {
        here = new(new Basis(Vector3.Up, heading).Scaled(Vector3.One * Size), at);
        back = here.AffineInverse();
        node.Transform = here;
    }

    public Vector3 ToLocal(Vector3 at) => back * at;
    public Vector3 ToGlobal(Vector3 at) => here * at;
}
