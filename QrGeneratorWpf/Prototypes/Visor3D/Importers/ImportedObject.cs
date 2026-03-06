using System.Numerics;

namespace QrGeneratorWpf.Prototypes.Visor3D.Importers;

public sealed class ImportedObject
{
    public required string Name { get; set; }
    public required float[] Vertices { get; set; }
    public required uint[] Indices { get; set; }
    public required Vector3 BoundsMin { get; set; }
    public required Vector3 BoundsMax { get; set; }
    public Vector3 BaseColor { get; set; } = new(0.75f, 0.75f, 0.78f);
}
