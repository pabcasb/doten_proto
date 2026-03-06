using Silk.NET.OpenGL;

namespace QrGeneratorWpf.Prototypes.Visor3D.Rendering;

public sealed class ShaderProgram : IDisposable
{
    private readonly GL _gl;
    public uint Handle { get; }

    public ShaderProgram(GL gl, string vertexSource, string fragmentSource, IReadOnlyDictionary<string, uint>? attributeBindings = null)
    {
        _gl = gl;
        var vertexShader = CompileShader(ShaderType.VertexShader, vertexSource);
        var fragmentShader = CompileShader(ShaderType.FragmentShader, fragmentSource);

        Handle = _gl.CreateProgram();
        _gl.AttachShader(Handle, vertexShader);
        _gl.AttachShader(Handle, fragmentShader);

        if (attributeBindings is not null)
        {
            foreach (var binding in attributeBindings)
            {
                _gl.BindAttribLocation(Handle, binding.Value, binding.Key);
            }
        }

        _gl.LinkProgram(Handle);

        _gl.GetProgram(Handle, ProgramPropertyARB.LinkStatus, out var linked);
        if (linked == 0)
        {
            var log = _gl.GetProgramInfoLog(Handle);
            throw new InvalidOperationException($"Error enlazando shader program: {log}");
        }

        _gl.DetachShader(Handle, vertexShader);
        _gl.DetachShader(Handle, fragmentShader);
        _gl.DeleteShader(vertexShader);
        _gl.DeleteShader(fragmentShader);
    }

    public void Use()
    {
        _gl.UseProgram(Handle);
    }

    public int GetLocation(string name)
    {
        return _gl.GetUniformLocation(Handle, name);
    }

    public void Dispose()
    {
        _gl.DeleteProgram(Handle);
    }

    private uint CompileShader(ShaderType type, string source)
    {
        var shader = _gl.CreateShader(type);
        _gl.ShaderSource(shader, source);
        _gl.CompileShader(shader);

        _gl.GetShader(shader, ShaderParameterName.CompileStatus, out var compiled);
        if (compiled == 0)
        {
            var log = _gl.GetShaderInfoLog(shader);
            throw new InvalidOperationException($"Error compilando shader {type}: {log}");
        }

        return shader;
    }
}
