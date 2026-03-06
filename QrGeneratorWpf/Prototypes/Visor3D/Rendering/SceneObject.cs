using System.Numerics;

namespace QrGeneratorWpf.Prototypes.Visor3D.Rendering;

public sealed class SceneObject
{
    public required int Id { get; init; }
    public required string Name { get; init; }
    public required MeshData Mesh { get; init; }
    public Transform3D Transform { get; } = new();
    public Vector3 Color { get; set; } = new(0.75f, 0.75f, 0.78f);
}
