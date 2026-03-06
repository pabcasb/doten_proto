using System.Numerics;
using QrGeneratorWpf.Prototypes.Visor3D.Importers;

namespace QrGeneratorWpf.Tests;

public sealed class ObjImporterTests
{
    [Fact]
    public void Import_TriangulatesQuad_AndGeneratesNormals()
    {
        var obj = """
                  o Quad
                  v 0 0 0
                  v 1 0 0
                  v 1 1 0
                  v 0 1 0
                  f 1 2 3 4
                  """;

        var file = WriteTempFile(obj, ".obj");
        try
        {
            var importer = new ObjImporter();
            var result = importer.Import(file);

            var single = Assert.Single(result.Objects);
            Assert.Equal("Quad", single.Name);
            Assert.Equal(6u, (uint)single.Indices.Length);

            for (var i = 0; i < single.Vertices.Length; i += 8)
            {
                var normal = new Vector3(single.Vertices[i + 3], single.Vertices[i + 4], single.Vertices[i + 5]);
                Assert.True(normal.Length() > 0.5f);
            }
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void Import_AppliesMaterialColor_WhenMtlIsPresent()
    {
        var folder = Path.Combine(Path.GetTempPath(), "obj-importer-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        var mtlPath = Path.Combine(folder, "sample.mtl");
        var objPath = Path.Combine(folder, "sample.obj");

        File.WriteAllText(mtlPath, """
                                   newmtl MatA
                                   Kd 0.2 0.4 0.8
                                   """);

        File.WriteAllText(objPath, """
                                   mtllib sample.mtl
                                   usemtl MatA
                                   o Triangle
                                   v 0 0 0
                                   v 1 0 0
                                   v 0 1 0
                                   f 1 2 3
                                   """);

        try
        {
            var importer = new ObjImporter();
            var result = importer.Import(objPath);

            var single = Assert.Single(result.Objects);
            Assert.Equal(new Vector3(0.2f, 0.4f, 0.8f), single.BaseColor);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }

    private static string WriteTempFile(string content, string extension)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + extension);
        File.WriteAllText(path, content);
        return path;
    }
}
