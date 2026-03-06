using System.Globalization;
using System.Numerics;

namespace QrGeneratorWpf.Prototypes.Visor3D.Importers;

public sealed class ObjImporter
{
    public ImportedScene Import(string filePath)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("No se encontro el archivo OBJ.", filePath);
        }

        var scene = new ImportedScene();
        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var materialLibrary = new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase);

        ObjObjectBuilder currentBuilder = new("Object_1");
        string? activeMaterial = null;
        scene.Objects.Clear();
        var objDirectory = Path.GetDirectoryName(filePath) ?? string.Empty;

        foreach (var raw in File.ReadLines(filePath))
        {
            var line = raw.Trim();
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }

            var chunks = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (chunks.Length == 0)
            {
                continue;
            }

            switch (chunks[0])
            {
                case "mtllib":
                    if (chunks.Length > 1)
                    {
                        var mtlPath = Path.Combine(objDirectory, chunks[1]);
                        foreach (var pair in LoadMaterials(mtlPath))
                        {
                            materialLibrary[pair.Key] = pair.Value;
                        }
                    }

                    break;
                case "usemtl":
                    activeMaterial = chunks.Length > 1 ? chunks[1] : null;
                    currentBuilder.MaterialName = activeMaterial;
                    break;
                case "o":
                case "g":
                    CommitBuilder(scene, currentBuilder, materialLibrary);
                    currentBuilder = new ObjObjectBuilder(chunks.Length > 1 ? chunks[1] : $"Object_{scene.Objects.Count + 1}");
                    currentBuilder.MaterialName = activeMaterial;
                    break;
                case "v":
                    if (chunks.Length >= 4)
                    {
                        positions.Add(new Vector3(
                            ParseFloat(chunks[1]),
                            ParseFloat(chunks[2]),
                            ParseFloat(chunks[3])));
                    }

                    break;
                case "vt":
                    if (chunks.Length >= 3)
                    {
                        uvs.Add(new Vector2(ParseFloat(chunks[1]), ParseFloat(chunks[2])));
                    }

                    break;
                case "vn":
                    if (chunks.Length >= 4)
                    {
                        normals.Add(Vector3.Normalize(new Vector3(ParseFloat(chunks[1]), ParseFloat(chunks[2]), ParseFloat(chunks[3]))));
                    }

                    break;
                case "f":
                    ParseFace(chunks, currentBuilder, positions, uvs, normals);
                    break;
            }
        }

        CommitBuilder(scene, currentBuilder, materialLibrary);
        if (scene.Objects.Count == 0)
        {
            throw new InvalidOperationException("El OBJ no contiene caras renderizables.");
        }

        return scene;
    }

    private static Dictionary<string, Vector3> LoadMaterials(string mtlPath)
    {
        var result = new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(mtlPath))
        {
            return result;
        }

        string? current = null;
        foreach (var raw in File.ReadLines(mtlPath))
        {
            var line = raw.Trim();
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }

            var chunks = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (chunks.Length == 0)
            {
                continue;
            }

            if (chunks[0] == "newmtl" && chunks.Length > 1)
            {
                current = chunks[1];
                continue;
            }

            if (chunks[0] == "Kd" && chunks.Length >= 4 && current is not null)
            {
                result[current] = new Vector3(ParseFloat(chunks[1]), ParseFloat(chunks[2]), ParseFloat(chunks[3]));
            }
        }

        return result;
    }

    private static void ParseFace(
        IReadOnlyList<string> chunks,
        ObjObjectBuilder builder,
        IReadOnlyList<Vector3> positions,
        IReadOnlyList<Vector2> uvs,
        IReadOnlyList<Vector3> normals)
    {
        if (chunks.Count < 4)
        {
            return;
        }

        var polygonIndices = new List<uint>();
        for (var i = 1; i < chunks.Count; i++)
        {
            var vertexIndex = ParseVertexToken(chunks[i], builder, positions, uvs, normals);
            polygonIndices.Add(vertexIndex);
        }

        for (var i = 1; i < polygonIndices.Count - 1; i++)
        {
            builder.Indices.Add(polygonIndices[0]);
            builder.Indices.Add(polygonIndices[i]);
            builder.Indices.Add(polygonIndices[i + 1]);
        }
    }

    private static uint ParseVertexToken(
        string token,
        ObjObjectBuilder builder,
        IReadOnlyList<Vector3> positions,
        IReadOnlyList<Vector2> uvs,
        IReadOnlyList<Vector3> normals)
    {
        if (builder.VertexMap.TryGetValue(token, out var cached))
        {
            return cached;
        }

        var slices = token.Split('/');
        var p = ResolveIndex(slices, 0, positions.Count);
        var t = ResolveIndex(slices, 1, uvs.Count);
        var n = ResolveIndex(slices, 2, normals.Count);

        var vertex = new ObjVertex
        {
            Position = positions[p],
            TexCoord = t >= 0 ? uvs[t] : Vector2.Zero,
            Normal = n >= 0 ? normals[n] : Vector3.Zero
        };

        var newIndex = (uint)builder.Vertices.Count;
        builder.Vertices.Add(vertex);
        builder.VertexMap[token] = newIndex;
        return newIndex;
    }

    private static int ResolveIndex(string[] slices, int slot, int sourceCount)
    {
        if (slot >= slices.Length || string.IsNullOrWhiteSpace(slices[slot]))
        {
            return -1;
        }

        var index = int.Parse(slices[slot], CultureInfo.InvariantCulture);
        if (index > 0)
        {
            return index - 1;
        }

        return sourceCount + index;
    }

    private static float ParseFloat(string value)
    {
        return float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    private static void CommitBuilder(ImportedScene scene, ObjObjectBuilder builder, IReadOnlyDictionary<string, Vector3> materialLibrary)
    {
        if (builder.Indices.Count == 0 || builder.Vertices.Count == 0)
        {
            return;
        }

        EnsureNormals(builder);

        var interleaved = new float[builder.Vertices.Count * 8];
        var boundsMin = new Vector3(float.MaxValue);
        var boundsMax = new Vector3(float.MinValue);

        for (var i = 0; i < builder.Vertices.Count; i++)
        {
            var v = builder.Vertices[i];
            var offset = i * 8;
            interleaved[offset] = v.Position.X;
            interleaved[offset + 1] = v.Position.Y;
            interleaved[offset + 2] = v.Position.Z;
            interleaved[offset + 3] = v.Normal.X;
            interleaved[offset + 4] = v.Normal.Y;
            interleaved[offset + 5] = v.Normal.Z;
            interleaved[offset + 6] = v.TexCoord.X;
            interleaved[offset + 7] = v.TexCoord.Y;

            boundsMin = Vector3.Min(boundsMin, v.Position);
            boundsMax = Vector3.Max(boundsMax, v.Position);
        }

        var color = new Vector3(0.75f, 0.75f, 0.78f);
        if (!string.IsNullOrWhiteSpace(builder.MaterialName) && materialLibrary.TryGetValue(builder.MaterialName, out var mtlColor))
        {
            color = mtlColor;
        }

        scene.Objects.Add(new ImportedObject
        {
            Name = builder.Name,
            Vertices = interleaved,
            Indices = builder.Indices.ToArray(),
            BoundsMin = boundsMin,
            BoundsMax = boundsMax,
            BaseColor = color
        });
    }

    private static void EnsureNormals(ObjObjectBuilder builder)
    {
        var needsNormals = builder.Vertices.Any(v => v.Normal.LengthSquared() < 0.0001f);
        if (!needsNormals)
        {
            return;
        }

        var accumulation = new Vector3[builder.Vertices.Count];
        for (var i = 0; i < builder.Indices.Count; i += 3)
        {
            var i0 = (int)builder.Indices[i];
            var i1 = (int)builder.Indices[i + 1];
            var i2 = (int)builder.Indices[i + 2];

            var p0 = builder.Vertices[i0].Position;
            var p1 = builder.Vertices[i1].Position;
            var p2 = builder.Vertices[i2].Position;

            var normal = Vector3.Cross(p1 - p0, p2 - p0);
            if (normal.LengthSquared() > 0)
            {
                normal = Vector3.Normalize(normal);
            }

            accumulation[i0] += normal;
            accumulation[i1] += normal;
            accumulation[i2] += normal;
        }

        for (var i = 0; i < builder.Vertices.Count; i++)
        {
            var n = accumulation[i];
            if (n.LengthSquared() > 0)
            {
                n = Vector3.Normalize(n);
            }
            else
            {
                n = Vector3.UnitY;
            }

            var v = builder.Vertices[i];
            v.Normal = n;
            builder.Vertices[i] = v;
        }
    }

    private sealed class ObjObjectBuilder
    {
        public ObjObjectBuilder(string name)
        {
            Name = string.IsNullOrWhiteSpace(name) ? "Object" : name;
        }

        public string Name { get; }
        public string? MaterialName { get; set; }
        public List<ObjVertex> Vertices { get; } = new();
        public List<uint> Indices { get; } = new();
        public Dictionary<string, uint> VertexMap { get; } = new(StringComparer.Ordinal);
    }

    private struct ObjVertex
    {
        public Vector3 Position;
        public Vector3 Normal;
        public Vector2 TexCoord;
    }
}
