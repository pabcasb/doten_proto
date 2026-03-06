using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Avalonia;
using Avalonia.Input;
using Avalonia.OpenGL;
using Avalonia.OpenGL.Controls;
using Silk.NET.OpenGL;

namespace QrGeneratorWpf.Prototypes.Visor3D.Rendering;

public sealed class GlViewport3DControl : OpenGlControlBase
{
    private const float PointerOrbitSensitivity = 0.008f;
    private const float PointerPanSensitivity = 0.01f;

    private readonly Scene3D _scene = new();
    private readonly OrbitCamera _camera = new();
    private readonly List<RenderObject> _renderObjects = new();
    private readonly Stopwatch _fpsStopwatch = Stopwatch.StartNew();
    private long _frames;

    private GL? _glApi;
    private ShaderProgram? _meshShader;
    private ShaderProgram? _lineShader;
    private GlLineSet? _gridLines;
    private Point _lastPointer;
    private bool _isOrbiting;
    private bool _isPanning;
    private string? _lastRenderError;

    public ToolMode ToolMode { get; set; } = ToolMode.Select;
    public SceneObject? SelectedObject => _scene.SelectedObject;
    public string SelectedObjectName => _scene.SelectedObject?.Name ?? "None";

    public event Action<SceneObject?>? SelectedObjectChanged;
    public event Action<float>? FpsUpdated;
    public event Action<string>? RenderError;
    public event Action<string>? RenderInfo;

    public GlViewport3DControl()
    {
        Focusable = true;
    }

    public SceneObject AddObject(string name, MeshData mesh, Vector3 color)
    {
        var obj = _scene.AddObject(name, mesh);
        obj.Color = color;

        if (_glApi is not null)
        {
            _renderObjects.Add(new RenderObject(obj, new GlMeshHandle(_glApi, mesh)));
        }

        return obj;
    }

    public void DeleteSelected()
    {
        var selected = _scene.SelectedObject;
        if (selected is null)
        {
            return;
        }

        var render = _renderObjects.FirstOrDefault(r => ReferenceEquals(r.Object, selected));
        if (render is not null)
        {
            render.Mesh.Dispose();
            _renderObjects.Remove(render);
        }

        _scene.RemoveObject(selected);
        SelectedObjectChanged?.Invoke(null);
    }

    public void SelectObject(SceneObject? obj)
    {
        _scene.SelectObject(obj);
        SelectedObjectChanged?.Invoke(obj);
    }

    public void FocusSelected()
    {
        var selected = _scene.SelectedObject;
        if (selected is null)
        {
            return;
        }

        var model = selected.Transform.ToModelMatrix();
        var (min, max) = RayPicking.TransformBounds(selected.Mesh.LocalBoundsMin, selected.Mesh.LocalBoundsMax, model);
        var center = (min + max) * 0.5f;
        var radius = (max - min).Length() * 0.5f;
        _camera.Focus(center, Math.Max(0.4f, radius));
    }

    public void FocusAll()
    {
        if (_scene.Objects.Count == 0)
        {
            _camera.Reset();
            return;
        }

        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);

        foreach (var obj in _scene.Objects)
        {
            var (objMin, objMax) = RayPicking.TransformBounds(obj.Mesh.LocalBoundsMin, obj.Mesh.LocalBoundsMax, obj.Transform.ToModelMatrix());
            min = Vector3.Min(min, objMin);
            max = Vector3.Max(max, objMax);
        }

        var center = (min + max) * 0.5f;
        var radius = (max - min).Length() * 0.5f;
        _camera.Focus(center, Math.Max(0.4f, radius));
    }

    public void ResetCamera()
    {
        _camera.Reset();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        Focus();
        _lastPointer = e.GetPosition(this);

        var point = _lastPointer;
        var properties = e.GetCurrentPoint(this).Properties;
        if (properties.IsRightButtonPressed)
        {
            _isOrbiting = true;
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        if (properties.IsMiddleButtonPressed || (properties.IsLeftButtonPressed && e.KeyModifiers.HasFlag(KeyModifiers.Shift)))
        {
            _isPanning = true;
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        if (properties.IsLeftButtonPressed)
        {
            var picked = PickObject(point);
            _scene.SelectObject(picked);
            SelectedObjectChanged?.Invoke(picked);
            e.Handled = true;
        }

        base.OnPointerPressed(e);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        var point = e.GetPosition(this);
        var delta = point - _lastPointer;
        _lastPointer = point;

        if (_isOrbiting)
        {
            _camera.Orbit((float)(-delta.X * PointerOrbitSensitivity), (float)(-delta.Y * PointerOrbitSensitivity));
            e.Handled = true;
        }

        if (_isPanning)
        {
            _camera.Pan((float)(delta.X * PointerPanSensitivity), (float)(-delta.Y * PointerPanSensitivity));
            e.Handled = true;
        }

        base.OnPointerMoved(e);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        _isOrbiting = false;
        _isPanning = false;
        e.Pointer.Capture(null);
        base.OnPointerReleased(e);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        _camera.Zoom((float)e.Delta.Y);
        e.Handled = true;
        base.OnPointerWheelChanged(e);
    }

    protected override void OnOpenGlInit(GlInterface gl)
    {
        _glApi = GL.GetApi(name => gl.GetProcAddress(name));

        _meshShader = new ShaderProgram(
            _glApi,
            VertexShaderSource,
            FragmentShaderSource,
            new Dictionary<string, uint>
            {
                ["inPosition"] = 0,
                ["inNormal"] = 1,
                ["inUv"] = 2
            });

        _lineShader = new ShaderProgram(
            _glApi,
            LineVertexShaderSource,
            LineFragmentShaderSource,
            new Dictionary<string, uint>
            {
                ["inPosition"] = 0,
                ["inColor"] = 1
            });
        _gridLines = GlLineSet.CreateGridAndAxis(_glApi);

        _glApi.Enable(EnableCap.DepthTest);

        var version = _glApi.GetStringS(StringName.Version);
        if (!string.IsNullOrWhiteSpace(version))
        {
            RenderInfo?.Invoke($"OpenGL: {version}");
        }

        foreach (var obj in _scene.Objects)
        {
            _renderObjects.Add(new RenderObject(obj, new GlMeshHandle(_glApi, obj.Mesh)));
        }
    }

    protected override void OnOpenGlDeinit(GlInterface gl)
    {
        foreach (var renderObject in _renderObjects)
        {
            renderObject.Mesh.Dispose();
        }

        _renderObjects.Clear();
        _gridLines?.Dispose();
        _lineShader?.Dispose();
        _meshShader?.Dispose();
        _gridLines = null;
        _lineShader = null;
        _meshShader = null;
        _glApi = null;
    }

    protected override unsafe void OnOpenGlRender(GlInterface gl, int fb)
    {
        if (_glApi is null || _meshShader is null || _lineShader is null || _gridLines is null)
        {
            RequestNextFrameRendering();
            return;
        }

        try
        {
            var width = Math.Max(1, (int)Bounds.Width);
            var height = Math.Max(1, (int)Bounds.Height);

            _glApi.BindFramebuffer(FramebufferTarget.Framebuffer, (uint)fb);

            _glApi.Viewport(0, 0, (uint)width, (uint)height);
            _glApi.ClearColor(0.12f, 0.13f, 0.15f, 1f);
            _glApi.Clear((uint)(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit));

            var view = _camera.GetViewMatrix();
            var projection = _camera.GetProjectionMatrix(width / (float)height);

            _lineShader.Use();
            UploadMatrix(_glApi, _lineShader.GetLocation("uView"), view);
            UploadMatrix(_glApi, _lineShader.GetLocation("uProjection"), projection);
            _gridLines.Draw(_glApi);

            _meshShader.Use();
            UploadMatrix(_glApi, _meshShader.GetLocation("uView"), view);
            UploadMatrix(_glApi, _meshShader.GetLocation("uProjection"), projection);

            foreach (var renderObject in _renderObjects)
            {
                var model = renderObject.Object.Transform.ToModelMatrix();
                var isSelected = ReferenceEquals(renderObject.Object, _scene.SelectedObject);
                var color = isSelected
                    ? Vector3.Clamp(renderObject.Object.Color + new Vector3(0.15f, 0.1f, 0.05f), Vector3.Zero, Vector3.One)
                    : renderObject.Object.Color;

                UploadMatrix(_glApi, _meshShader.GetLocation("uModel"), model);
                _glApi.Uniform3(_meshShader.GetLocation("uColor"), color.X, color.Y, color.Z);
                renderObject.Mesh.Draw();
            }

            PublishFps();
            _lastRenderError = null;
        }
        catch (Exception ex)
        {
            if (!string.Equals(_lastRenderError, ex.Message, StringComparison.Ordinal))
            {
                _lastRenderError = ex.Message;
                RenderError?.Invoke($"Render error: {ex.Message}");
            }
        }
        finally
        {
            _glApi.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        }

        RequestNextFrameRendering();
    }

    private static unsafe void UploadMatrix(GL gl, int location, Matrix4x4 matrix)
    {
        if (location < 0)
        {
            return;
        }

        var columnMajor = Matrix4x4.Transpose(matrix);
        gl.UniformMatrix4(location, 1, false, (float*)&columnMajor);
    }

    private SceneObject? PickObject(Point point)
    {
        var width = Math.Max(1f, (float)Bounds.Width);
        var height = Math.Max(1f, (float)Bounds.Height);
        var view = _camera.GetViewMatrix();
        var projection = _camera.GetProjectionMatrix(width / height);

        if (!RayPicking.TryCreateRay((float)point.X, (float)point.Y, width, height, view, projection, out var origin, out var direction))
        {
            return null;
        }

        SceneObject? nearest = null;
        var nearestDistance = float.MaxValue;

        foreach (var obj in _scene.Objects)
        {
            var (min, max) = RayPicking.TransformBounds(obj.Mesh.LocalBoundsMin, obj.Mesh.LocalBoundsMax, obj.Transform.ToModelMatrix());
            if (RayPicking.IntersectsAabb(origin, direction, min, max, out var distance) && distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = obj;
            }
        }

        return nearest;
    }

    private void PublishFps()
    {
        _frames++;
        var elapsed = _fpsStopwatch.Elapsed.TotalSeconds;
        if (elapsed < 1d)
        {
            return;
        }

        var fps = (float)(_frames / elapsed);
        _frames = 0;
        _fpsStopwatch.Restart();
        FpsUpdated?.Invoke(fps);
    }

    private sealed class RenderObject
    {
        public RenderObject(SceneObject obj, GlMeshHandle mesh)
        {
            Object = obj;
            Mesh = mesh;
        }

        public SceneObject Object { get; }
        public GlMeshHandle Mesh { get; }
    }

    private const string VertexShaderSource = """
    #version 150
    in vec3 inPosition;
    in vec3 inNormal;
    in vec2 inUv;

    uniform mat4 uModel;
    uniform mat4 uView;
    uniform mat4 uProjection;

    void main()
    {
        gl_Position = uProjection * uView * uModel * vec4(inPosition, 1.0);
    }
    """;

    private const string FragmentShaderSource = """
    #version 150
    uniform vec3 uColor;

    out vec4 outColor;

    void main()
    {
        outColor = vec4(uColor, 1.0);
    }
    """;

    private const string LineVertexShaderSource = """
    #version 150
    in vec3 inPosition;
    in vec3 inColor;

    uniform mat4 uView;
    uniform mat4 uProjection;

    out vec3 vColor;

    void main()
    {
        vColor = inColor;
        gl_Position = uProjection * uView * vec4(inPosition, 1.0);
    }
    """;

    private const string LineFragmentShaderSource = """
    #version 150
    in vec3 vColor;
    out vec4 outColor;

    void main()
    {
        outColor = vec4(vColor, 1.0);
    }
    """;

    private sealed class GlLineSet : IDisposable
    {
        private readonly uint _vao;
        private readonly uint _vbo;
        private readonly uint _vertexCount;
        private readonly GL _gl;

        private GlLineSet(GL gl, uint vao, uint vbo, uint vertexCount)
        {
            _gl = gl;
            _vao = vao;
            _vbo = vbo;
            _vertexCount = vertexCount;
        }

        public unsafe static GlLineSet CreateGridAndAxis(GL gl)
        {
            var vertices = new List<float>();

            const int gridHalf = 10;
            const float step = 1f;
            var gridColor = new Vector3(0.82f, 0.82f, 0.84f);
            for (var i = -gridHalf; i <= gridHalf; i++)
            {
                AddLine(vertices, new Vector3(i * step, 0, -gridHalf * step), new Vector3(i * step, 0, gridHalf * step), gridColor);
                AddLine(vertices, new Vector3(-gridHalf * step, 0, i * step), new Vector3(gridHalf * step, 0, i * step), gridColor);
            }

            AddLine(vertices, new Vector3(0, 0, 0), new Vector3(2.2f, 0, 0), new Vector3(0.88f, 0.2f, 0.2f));
            AddLine(vertices, new Vector3(0, 0, 0), new Vector3(0, 2.2f, 0), new Vector3(0.2f, 0.78f, 0.2f));
            AddLine(vertices, new Vector3(0, 0, 0), new Vector3(0, 0, 2.2f), new Vector3(0.22f, 0.42f, 0.9f));

            var data = vertices.ToArray();

            var vao = gl.GenVertexArray();
            var vbo = gl.GenBuffer();
            gl.BindVertexArray(vao);
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, vbo);
            gl.BufferData<float>(BufferTargetARB.ArrayBuffer, data, BufferUsageARB.StaticDraw);

            const uint stride = 6 * sizeof(float);
            gl.EnableVertexAttribArray(0);
            gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, (void*)0);
            gl.EnableVertexAttribArray(1);
            gl.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, (void*)(3 * sizeof(float)));

            gl.BindVertexArray(0);
            return new GlLineSet(gl, vao, vbo, (uint)(data.Length / 6));
        }

        public void Draw(GL gl)
        {
            gl.BindVertexArray(_vao);
            gl.DrawArrays(PrimitiveType.Lines, 0, _vertexCount);
            gl.BindVertexArray(0);
        }

        public void Dispose()
        {
            _gl.DeleteBuffer(_vbo);
            _gl.DeleteVertexArray(_vao);
        }

        private static void AddLine(List<float> buffer, Vector3 start, Vector3 end, Vector3 color)
        {
            AddVertex(buffer, start, color);
            AddVertex(buffer, end, color);
        }

        private static void AddVertex(List<float> buffer, Vector3 p, Vector3 c)
        {
            buffer.Add(p.X);
            buffer.Add(p.Y);
            buffer.Add(p.Z);
            buffer.Add(c.X);
            buffer.Add(c.Y);
            buffer.Add(c.Z);
        }
    }
}
