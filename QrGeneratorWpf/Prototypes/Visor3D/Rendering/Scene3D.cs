namespace QrGeneratorWpf.Prototypes.Visor3D.Rendering;

public sealed class Scene3D
{
    private int _nextId = 1;

    public List<SceneObject> Objects { get; } = new();
    public SceneObject? SelectedObject { get; private set; }

    public SceneObject AddObject(string name, MeshData mesh)
    {
        var obj = new SceneObject
        {
            Id = _nextId++,
            Name = name,
            Mesh = mesh
        };

        Objects.Add(obj);
        return obj;
    }

    public void RemoveObject(SceneObject obj)
    {
        Objects.Remove(obj);
        if (ReferenceEquals(SelectedObject, obj))
        {
            SelectedObject = null;
        }
    }

    public void SelectObject(SceneObject? obj)
    {
        SelectedObject = obj;
    }
}
