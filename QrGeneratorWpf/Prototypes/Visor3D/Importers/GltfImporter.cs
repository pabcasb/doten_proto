using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace QrGeneratorWpf.Prototypes.Visor3D.Importers;

public sealed class GltfImporter
{
    private const uint JsonChunkType = 0x4E4F534A;
    private const uint BinChunkType = 0x004E4942;

    public ImportedScene Import(string filePath)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("No se encontro el archivo glTF.", filePath);
        }

        var ext = Path.GetExtension(filePath).ToLowerInvariant();
        byte[]? embeddedBinary = null;
        GltfDocument gltf;

        if (ext == ".glb")
        {
            (gltf, embeddedBinary) = LoadGlb(filePath);
        }
        else
        {
            var json = File.ReadAllText(filePath);
            gltf = DeserializeGltf(json);
        }

        var baseDir = Path.GetDirectoryName(filePath) ?? string.Empty;
        var buffers = LoadBuffers(gltf, baseDir, embeddedBinary);
        var scene = new ImportedScene();

        var sceneIndex = gltf.Scene ?? 0;
        if (gltf.Scenes is null || gltf.Scenes.Count == 0 || sceneIndex < 0 || sceneIndex >= gltf.Scenes.Count)
        {
            throw new InvalidOperationException("El glTF no contiene una escena valida.");
        }

        var rootNodes = gltf.Scenes[sceneIndex].Nodes ?? new List<int>();
        foreach (var nodeIndex in rootNodes)
        {
            ProcessNode(gltf, buffers, nodeIndex, Matrix4x4.Identity, scene);
        }

        if (scene.Objects.Count == 0)
        {
            throw new InvalidOperationException("El glTF no contiene primitivas renderizables en modo TRIANGLES.");
        }

        return scene;
    }

    private static (GltfDocument Gltf, byte[]? BinChunk) LoadGlb(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length < 20)
        {
            throw new InvalidOperationException("Archivo GLB invalido.");
        }

        var magic = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0, 4));
        if (magic != 0x46546C67)
        {
            throw new InvalidOperationException("Cabecera GLB invalida.");
        }

        var version = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4, 4));
        if (version != 2)
        {
            throw new InvalidOperationException($"Version GLB no soportada: {version}");
        }

        var offset = 12;
        string? json = null;
        byte[]? bin = null;

        while (offset + 8 <= bytes.Length)
        {
            var chunkLength = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset, 4));
            var chunkType = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 4, 4));
            offset += 8;

            if (offset + chunkLength > bytes.Length)
            {
                throw new InvalidOperationException("Chunk GLB fuera de rango.");
            }

            var chunkData = bytes.AsSpan(offset, chunkLength).ToArray();
            offset += chunkLength;

            if (chunkType == JsonChunkType)
            {
                json = Encoding.UTF8.GetString(chunkData).TrimEnd('\0', ' ', '\n', '\r', '\t');
            }
            else if (chunkType == BinChunkType)
            {
                bin = chunkData;
            }
        }

        if (json is null)
        {
            throw new InvalidOperationException("GLB sin chunk JSON.");
        }

        return (DeserializeGltf(json), bin);
    }

    private static GltfDocument DeserializeGltf(string json)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        var model = JsonSerializer.Deserialize<GltfDocument>(json, options);
        if (model is null)
        {
            throw new InvalidOperationException("No se pudo parsear el JSON glTF.");
        }

        return model;
    }

    private static byte[][] LoadBuffers(GltfDocument gltf, string baseDir, byte[]? embeddedBinary)
    {
        var list = new List<byte[]>();
        if (gltf.Buffers is null)
        {
            return list.ToArray();
        }

        for (var i = 0; i < gltf.Buffers.Count; i++)
        {
            var buffer = gltf.Buffers[i];
            if (string.IsNullOrWhiteSpace(buffer.Uri))
            {
                if (i == 0 && embeddedBinary is not null)
                {
                    list.Add(embeddedBinary);
                    continue;
                }

                throw new InvalidOperationException("Buffer glTF sin URI ni chunk binario.");
            }

            if (buffer.Uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                list.Add(ReadDataUri(buffer.Uri));
                continue;
            }

            var bufferPath = Path.Combine(baseDir, buffer.Uri.Replace('/', Path.DirectorySeparatorChar));
            list.Add(File.ReadAllBytes(bufferPath));
        }

        return list.ToArray();
    }

    private static byte[] ReadDataUri(string uri)
    {
        var comma = uri.IndexOf(',');
        if (comma < 0)
        {
            throw new InvalidOperationException("Data URI invalida en glTF.");
        }

        var meta = uri[..comma];
        var payload = uri[(comma + 1)..];
        if (meta.Contains(";base64", StringComparison.OrdinalIgnoreCase))
        {
            return Convert.FromBase64String(payload);
        }

        return Encoding.UTF8.GetBytes(Uri.UnescapeDataString(payload));
    }

    private static void ProcessNode(GltfDocument gltf, byte[][] buffers, int nodeIndex, Matrix4x4 parentWorld, ImportedScene output)
    {
        if (gltf.Nodes is null || nodeIndex < 0 || nodeIndex >= gltf.Nodes.Count)
        {
            return;
        }

        var node = gltf.Nodes[nodeIndex];
        var local = BuildLocalMatrix(node);
        var world = local * parentWorld;

        if (node.Mesh.HasValue && gltf.Meshes is not null && node.Mesh.Value >= 0 && node.Mesh.Value < gltf.Meshes.Count)
        {
            var mesh = gltf.Meshes[node.Mesh.Value];
            var namePrefix = string.IsNullOrWhiteSpace(node.Name) ? (mesh.Name ?? $"Node{nodeIndex}") : node.Name;
            AppendMeshPrimitives(gltf, buffers, mesh, world, namePrefix!, output);
        }

        if (node.Children is null)
        {
            return;
        }

        foreach (var child in node.Children)
        {
            ProcessNode(gltf, buffers, child, world, output);
        }
    }

    private static Matrix4x4 BuildLocalMatrix(GltfNode node)
    {
        if (node.Matrix is { Count: 16 })
        {
            return new Matrix4x4(
                node.Matrix[0], node.Matrix[1], node.Matrix[2], node.Matrix[3],
                node.Matrix[4], node.Matrix[5], node.Matrix[6], node.Matrix[7],
                node.Matrix[8], node.Matrix[9], node.Matrix[10], node.Matrix[11],
                node.Matrix[12], node.Matrix[13], node.Matrix[14], node.Matrix[15]);
        }

        var t = node.Translation is { Count: 3 }
            ? new Vector3(node.Translation[0], node.Translation[1], node.Translation[2])
            : Vector3.Zero;

        var s = node.Scale is { Count: 3 }
            ? new Vector3(node.Scale[0], node.Scale[1], node.Scale[2])
            : Vector3.One;

        var q = node.Rotation is { Count: 4 }
            ? new Quaternion(node.Rotation[0], node.Rotation[1], node.Rotation[2], node.Rotation[3])
            : Quaternion.Identity;

        return Matrix4x4.CreateScale(s)
               * Matrix4x4.CreateFromQuaternion(q)
               * Matrix4x4.CreateTranslation(t);
    }

    private static void AppendMeshPrimitives(GltfDocument gltf, byte[][] buffers, GltfMesh mesh, Matrix4x4 world, string namePrefix, ImportedScene output)
    {
        if (mesh.Primitives is null)
        {
            return;
        }

        for (var i = 0; i < mesh.Primitives.Count; i++)
        {
            var primitive = mesh.Primitives[i];
            if (primitive.Mode.HasValue && primitive.Mode.Value != 4)
            {
                continue;
            }

            if (primitive.Attributes is null || !primitive.Attributes.TryGetValue("POSITION", out var posAccessorIndex))
            {
                continue;
            }

            var positions = ReadVec3Accessor(gltf, buffers, posAccessorIndex);
            if (positions.Length == 0)
            {
                continue;
            }

            var normals = primitive.Attributes.TryGetValue("NORMAL", out var normalIndex)
                ? ReadVec3Accessor(gltf, buffers, normalIndex)
                : Array.Empty<Vector3>();

            var uvs = primitive.Attributes.TryGetValue("TEXCOORD_0", out var uvIndex)
                ? ReadVec2Accessor(gltf, buffers, uvIndex)
                : Array.Empty<Vector2>();

            var indices = primitive.Indices.HasValue
                ? ReadIndexAccessor(gltf, buffers, primitive.Indices.Value)
                : Enumerable.Range(0, positions.Length).Select(x => (uint)x).ToArray();

            if (indices.Length < 3)
            {
                continue;
            }

            var transformedPositions = new Vector3[positions.Length];
            var transformedNormals = new Vector3[positions.Length];

            for (var v = 0; v < positions.Length; v++)
            {
                transformedPositions[v] = Vector3.Transform(positions[v], world);

                Vector3 n;
                if (v < normals.Length)
                {
                    n = Vector3.TransformNormal(normals[v], world);
                    n = n.LengthSquared() > 0 ? Vector3.Normalize(n) : Vector3.UnitY;
                }
                else
                {
                    n = Vector3.Zero;
                }

                transformedNormals[v] = n;
            }

            if (normals.Length == 0)
            {
                transformedNormals = ComputeNormals(transformedPositions, indices);
            }

            var interleaved = new float[positions.Length * 8];
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);

            for (var v = 0; v < transformedPositions.Length; v++)
            {
                var p = transformedPositions[v];
                var n = transformedNormals[v];
                var uv = v < uvs.Length ? uvs[v] : Vector2.Zero;
                var offset = v * 8;

                interleaved[offset] = p.X;
                interleaved[offset + 1] = p.Y;
                interleaved[offset + 2] = p.Z;
                interleaved[offset + 3] = n.X;
                interleaved[offset + 4] = n.Y;
                interleaved[offset + 5] = n.Z;
                interleaved[offset + 6] = uv.X;
                interleaved[offset + 7] = uv.Y;

                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }

            var color = GetPrimitiveColor(gltf, primitive.Material);
            output.Objects.Add(new ImportedObject
            {
                Name = $"{namePrefix}_P{i + 1}",
                Vertices = interleaved,
                Indices = indices,
                BoundsMin = min,
                BoundsMax = max,
                BaseColor = color
            });
        }
    }

    private static Vector3 GetPrimitiveColor(GltfDocument gltf, int? materialIndex)
    {
        if (!materialIndex.HasValue || gltf.Materials is null || materialIndex.Value < 0 || materialIndex.Value >= gltf.Materials.Count)
        {
            return new Vector3(0.75f, 0.75f, 0.78f);
        }

        var m = gltf.Materials[materialIndex.Value];
        if (m.PbrMetallicRoughness?.BaseColorFactor is { Count: >= 3 } color)
        {
            return new Vector3(color[0], color[1], color[2]);
        }

        return new Vector3(0.75f, 0.75f, 0.78f);
    }

    private static Vector3[] ComputeNormals(Vector3[] positions, uint[] indices)
    {
        var normals = new Vector3[positions.Length];
        for (var i = 0; i < indices.Length; i += 3)
        {
            var i0 = (int)indices[i];
            var i1 = (int)indices[i + 1];
            var i2 = (int)indices[i + 2];

            var normal = Vector3.Cross(positions[i1] - positions[i0], positions[i2] - positions[i0]);
            if (normal.LengthSquared() > 0)
            {
                normal = Vector3.Normalize(normal);
            }

            normals[i0] += normal;
            normals[i1] += normal;
            normals[i2] += normal;
        }

        for (var i = 0; i < normals.Length; i++)
        {
            normals[i] = normals[i].LengthSquared() > 0 ? Vector3.Normalize(normals[i]) : Vector3.UnitY;
        }

        return normals;
    }

    private static Vector3[] ReadVec3Accessor(GltfDocument gltf, byte[][] buffers, int accessorIndex)
    {
        var accessor = gltf.Accessors![accessorIndex];
        if (accessor.Type != "VEC3" || accessor.ComponentType != 5126)
        {
            throw new InvalidOperationException("Accessor VEC3 no soportado (se espera FLOAT).");
        }

        var bytes = GetAccessorBytes(gltf, buffers, accessorIndex, out var stride);
        var result = new Vector3[accessor.Count];

        for (var i = 0; i < accessor.Count; i++)
        {
            var baseOffset = i * stride;
            result[i] = new Vector3(
                BitConverter.ToSingle(bytes, baseOffset),
                BitConverter.ToSingle(bytes, baseOffset + 4),
                BitConverter.ToSingle(bytes, baseOffset + 8));
        }

        return result;
    }

    private static Vector2[] ReadVec2Accessor(GltfDocument gltf, byte[][] buffers, int accessorIndex)
    {
        var accessor = gltf.Accessors![accessorIndex];
        if (accessor.Type != "VEC2" || accessor.ComponentType != 5126)
        {
            return Array.Empty<Vector2>();
        }

        var bytes = GetAccessorBytes(gltf, buffers, accessorIndex, out var stride);
        var result = new Vector2[accessor.Count];

        for (var i = 0; i < accessor.Count; i++)
        {
            var baseOffset = i * stride;
            result[i] = new Vector2(
                BitConverter.ToSingle(bytes, baseOffset),
                BitConverter.ToSingle(bytes, baseOffset + 4));
        }

        return result;
    }

    private static uint[] ReadIndexAccessor(GltfDocument gltf, byte[][] buffers, int accessorIndex)
    {
        var accessor = gltf.Accessors![accessorIndex];
        if (accessor.Type != "SCALAR")
        {
            throw new InvalidOperationException("Accessor de indices no es SCALAR.");
        }

        var bytes = GetAccessorBytes(gltf, buffers, accessorIndex, out var stride);
        var result = new uint[accessor.Count];

        for (var i = 0; i < accessor.Count; i++)
        {
            var baseOffset = i * stride;
            result[i] = accessor.ComponentType switch
            {
                5121 => bytes[baseOffset],
                5123 => BitConverter.ToUInt16(bytes, baseOffset),
                5125 => BitConverter.ToUInt32(bytes, baseOffset),
                _ => throw new InvalidOperationException("ComponentType de indices no soportado.")
            };
        }

        return result;
    }

    private static byte[] GetAccessorBytes(GltfDocument gltf, byte[][] buffers, int accessorIndex, out int stride)
    {
        var accessor = gltf.Accessors![accessorIndex];
        if (!accessor.BufferView.HasValue || gltf.BufferViews is null)
        {
            throw new InvalidOperationException("Accessor sin bufferView.");
        }

        var view = gltf.BufferViews[accessor.BufferView.Value];
        var source = buffers[view.Buffer];

        var elementSize = GetElementSize(accessor.ComponentType, accessor.Type);
        stride = view.ByteStride ?? elementSize;

        var viewOffset = view.ByteOffset ?? 0;
        var accessorOffset = accessor.ByteOffset ?? 0;
        var start = viewOffset + accessorOffset;

        if (start + (accessor.Count - 1) * stride + elementSize > source.Length)
        {
            throw new InvalidOperationException("Accessor fuera de rango del buffer.");
        }

        var data = new byte[stride * accessor.Count];
        Buffer.BlockCopy(source, start, data, 0, data.Length);
        return data;
    }

    private static int GetElementSize(int componentType, string type)
    {
        var scalarSize = componentType switch
        {
            5120 => 1,
            5121 => 1,
            5122 => 2,
            5123 => 2,
            5125 => 4,
            5126 => 4,
            _ => throw new InvalidOperationException("ComponentType no soportado.")
        };

        var components = type switch
        {
            "SCALAR" => 1,
            "VEC2" => 2,
            "VEC3" => 3,
            "VEC4" => 4,
            "MAT4" => 16,
            _ => throw new InvalidOperationException("Tipo de accessor no soportado.")
        };

        return scalarSize * components;
    }

    private sealed class GltfDocument
    {
        [JsonPropertyName("scene")]
        public int? Scene { get; set; }

        [JsonPropertyName("scenes")]
        public List<GltfScene>? Scenes { get; set; }

        [JsonPropertyName("nodes")]
        public List<GltfNode>? Nodes { get; set; }

        [JsonPropertyName("meshes")]
        public List<GltfMesh>? Meshes { get; set; }

        [JsonPropertyName("materials")]
        public List<GltfMaterial>? Materials { get; set; }

        [JsonPropertyName("buffers")]
        public List<GltfBuffer>? Buffers { get; set; }

        [JsonPropertyName("bufferViews")]
        public List<GltfBufferView>? BufferViews { get; set; }

        [JsonPropertyName("accessors")]
        public List<GltfAccessor>? Accessors { get; set; }
    }

    private sealed class GltfScene
    {
        [JsonPropertyName("nodes")]
        public List<int>? Nodes { get; set; }
    }

    private sealed class GltfNode
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("mesh")]
        public int? Mesh { get; set; }

        [JsonPropertyName("children")]
        public List<int>? Children { get; set; }

        [JsonPropertyName("matrix")]
        public List<float>? Matrix { get; set; }

        [JsonPropertyName("translation")]
        public List<float>? Translation { get; set; }

        [JsonPropertyName("rotation")]
        public List<float>? Rotation { get; set; }

        [JsonPropertyName("scale")]
        public List<float>? Scale { get; set; }
    }

    private sealed class GltfMesh
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("primitives")]
        public List<GltfPrimitive>? Primitives { get; set; }
    }

    private sealed class GltfPrimitive
    {
        [JsonPropertyName("attributes")]
        public Dictionary<string, int>? Attributes { get; set; }

        [JsonPropertyName("indices")]
        public int? Indices { get; set; }

        [JsonPropertyName("mode")]
        public int? Mode { get; set; }

        [JsonPropertyName("material")]
        public int? Material { get; set; }
    }

    private sealed class GltfMaterial
    {
        [JsonPropertyName("pbrMetallicRoughness")]
        public GltfPbr? PbrMetallicRoughness { get; set; }
    }

    private sealed class GltfPbr
    {
        [JsonPropertyName("baseColorFactor")]
        public List<float>? BaseColorFactor { get; set; }
    }

    private sealed class GltfBuffer
    {
        [JsonPropertyName("uri")]
        public string? Uri { get; set; }
    }

    private sealed class GltfBufferView
    {
        [JsonPropertyName("buffer")]
        public int Buffer { get; set; }

        [JsonPropertyName("byteOffset")]
        public int? ByteOffset { get; set; }

        [JsonPropertyName("byteStride")]
        public int? ByteStride { get; set; }
    }

    private sealed class GltfAccessor
    {
        [JsonPropertyName("bufferView")]
        public int? BufferView { get; set; }

        [JsonPropertyName("byteOffset")]
        public int? ByteOffset { get; set; }

        [JsonPropertyName("componentType")]
        public int ComponentType { get; set; }

        [JsonPropertyName("count")]
        public int Count { get; set; }

        [JsonPropertyName("type")]
        public string Type { get; set; } = "SCALAR";
    }
}
