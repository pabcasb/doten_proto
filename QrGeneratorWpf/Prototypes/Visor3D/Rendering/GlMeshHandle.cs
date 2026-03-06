using Silk.NET.OpenGL;

namespace QrGeneratorWpf.Prototypes.Visor3D.Rendering;

public sealed class GlMeshHandle : IDisposable
{
    private readonly GL _gl;
    public uint Vao { get; }
    public uint Vbo { get; }
    public uint Ebo { get; }
    public uint IndexCount { get; }

    public unsafe GlMeshHandle(GL gl, MeshData mesh)
    {
        _gl = gl;
        IndexCount = (uint)mesh.Indices.Length;

        Vao = _gl.GenVertexArray();
        Vbo = _gl.GenBuffer();
        Ebo = _gl.GenBuffer();

        _gl.BindVertexArray(Vao);

        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, Vbo);
        _gl.BufferData<float>(BufferTargetARB.ArrayBuffer, mesh.InterleavedVertices, BufferUsageARB.StaticDraw);

        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, Ebo);
        _gl.BufferData<uint>(BufferTargetARB.ElementArrayBuffer, mesh.Indices, BufferUsageARB.StaticDraw);

        const uint stride = 8 * sizeof(float);
        _gl.EnableVertexAttribArray(0);
        _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, (void*)0);

        _gl.EnableVertexAttribArray(1);
        _gl.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, (void*)(3 * sizeof(float)));

        _gl.EnableVertexAttribArray(2);
        _gl.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, stride, (void*)(6 * sizeof(float)));

        _gl.BindVertexArray(0);
    }

    public unsafe void Draw()
    {
        _gl.BindVertexArray(Vao);
        _gl.DrawElements(PrimitiveType.Triangles, IndexCount, DrawElementsType.UnsignedInt, (void*)0);
        _gl.BindVertexArray(0);
    }

    public void Dispose()
    {
        _gl.DeleteBuffer(Ebo);
        _gl.DeleteBuffer(Vbo);
        _gl.DeleteVertexArray(Vao);
    }
}
