using System.Numerics;

namespace QrGeneratorWpf.Prototypes.Visor3D.Rendering;

public static class PrimitiveMeshFactory
{
    public static MeshData CreateUvSphere(float radius = 1f, int slices = 24, int stacks = 16)
    {
        slices = Math.Clamp(slices, 8, 128);
        stacks = Math.Clamp(stacks, 6, 128);
        radius = MathF.Max(0.01f, radius);

        var vertices = new List<float>();
        var indices = new List<uint>();

        for (var y = 0; y <= stacks; y++)
        {
            var v = y / (float)stacks;
            var phi = v * MathF.PI;
            var sinPhi = MathF.Sin(phi);
            var cosPhi = MathF.Cos(phi);

            for (var x = 0; x <= slices; x++)
            {
                var u = x / (float)slices;
                var theta = u * MathF.PI * 2f;
                var sinTheta = MathF.Sin(theta);
                var cosTheta = MathF.Cos(theta);

                var nx = sinPhi * cosTheta;
                var ny = cosPhi;
                var nz = sinPhi * sinTheta;

                var px = nx * radius;
                var py = ny * radius;
                var pz = nz * radius;

                vertices.Add(px);
                vertices.Add(py);
                vertices.Add(pz);
                vertices.Add(nx);
                vertices.Add(ny);
                vertices.Add(nz);
                vertices.Add(u);
                vertices.Add(v);
            }
        }

        var row = slices + 1;
        for (var y = 0; y < stacks; y++)
        {
            for (var x = 0; x < slices; x++)
            {
                var i0 = (uint)(y * row + x);
                var i1 = i0 + 1;
                var i2 = i0 + (uint)row;
                var i3 = i2 + 1;

                indices.Add(i0);
                indices.Add(i2);
                indices.Add(i1);

                indices.Add(i1);
                indices.Add(i2);
                indices.Add(i3);
            }
        }

        return new MeshData
        {
            InterleavedVertices = vertices.ToArray(),
            Indices = indices.ToArray(),
            LocalBoundsMin = new Vector3(-radius, -radius, -radius),
            LocalBoundsMax = new Vector3(radius, radius, radius)
        };
    }
}
