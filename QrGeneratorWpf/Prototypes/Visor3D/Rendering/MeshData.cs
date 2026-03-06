using System.Numerics;

namespace QrGeneratorWpf.Prototypes.Visor3D.Rendering;

public sealed class MeshData
{
    public required float[] InterleavedVertices { get; init; }
    public required uint[] Indices { get; init; }
    public required Vector3 LocalBoundsMin { get; init; }
    public required Vector3 LocalBoundsMax { get; init; }
}
