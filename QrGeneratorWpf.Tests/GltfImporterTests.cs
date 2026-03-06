using System.Numerics;
using System.Text;
using QrGeneratorWpf.Prototypes.Visor3D.Importers;

namespace QrGeneratorWpf.Tests;

public sealed class GltfImporterTests
{
    [Fact]
    public void Import_Gltf_DataUri_LoadsSingleTriangle()
    {
        var bin = BuildTriangleBuffer();
        var base64 = Convert.ToBase64String(bin);

        var json = $$"""
        {
          "asset": { "version": "2.0" },
          "buffers": [
            { "uri": "data:application/octet-stream;base64,{{base64}}", "byteLength": {{bin.Length}} }
          ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": 0, "byteLength": 36 },
            { "buffer": 0, "byteOffset": 36, "byteLength": 6 }
          ],
          "accessors": [
            { "bufferView": 0, "componentType": 5126, "count": 3, "type": "VEC3" },
            { "bufferView": 1, "componentType": 5123, "count": 3, "type": "SCALAR" }
          ],
          "meshes": [
            { "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1 } ] }
          ],
          "nodes": [ { "mesh": 0 } ],
          "scenes": [ { "nodes": [0] } ],
          "scene": 0
        }
        """;

        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".gltf");
        File.WriteAllText(path, json, Encoding.UTF8);

        try
        {
            var importer = new GltfImporter();
            var result = importer.Import(path);

            var single = Assert.Single(result.Objects);
            Assert.Equal(3u, (uint)single.Indices.Length);
            Assert.Equal(new Vector3(0.75f, 0.75f, 0.78f), single.BaseColor);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static byte[] BuildTriangleBuffer()
    {
        var bytes = new byte[42];
        var positions = new float[]
        {
            0f, 0f, 0f,
            1f, 0f, 0f,
            0f, 1f, 0f
        };

        Buffer.BlockCopy(positions, 0, bytes, 0, 36);
        var indices = new ushort[] { 0, 1, 2 };
        Buffer.BlockCopy(indices, 0, bytes, 36, 6);
        return bytes;
    }
}
