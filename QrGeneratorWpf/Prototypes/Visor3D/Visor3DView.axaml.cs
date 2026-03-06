using System.Numerics;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using QrGeneratorWpf.Prototypes.Visor3D.Importers;
using QrGeneratorWpf.Prototypes.Visor3D.Rendering;
using QrGeneratorWpf.Prototypes.Visor3D.ViewModels;

namespace QrGeneratorWpf.Prototypes.Visor3D;

public partial class Visor3DView : Window
{
    private readonly Visor3DViewModel _viewModel;
    private readonly GlViewport3DControl _viewport;
    private readonly ObjImporter _objImporter;
    private readonly GltfImporter _gltfImporter;

    public Visor3DView()
    {
        InitializeComponent();

        _viewModel = new Visor3DViewModel();
        _viewport = this.FindControl<GlViewport3DControl>("ViewportControl") ?? throw new InvalidOperationException("No se encontro ViewportControl.");
        _objImporter = new ObjImporter();
        _gltfImporter = new GltfImporter();

        DataContext = _viewModel;

        _viewport.SelectedObjectChanged += ViewportOnSelectedObjectChanged;
        _viewport.FpsUpdated += fps => _viewModel.FpsText = $"FPS: {fps:0}";
        _viewport.RenderError += message => _viewModel.StatusText = message;
        _viewport.RenderInfo += message => _viewModel.StatusText = message;

        AddStartupSphere();

        if (this.FindControl<ListBox>("ObjectListBox") is { } list)
        {
            list.SelectionChanged += (_, _) =>
            {
                _viewport.SelectObject(_viewModel.SelectedObject?.SceneObject);
                _viewModel.SyncTransformFieldsFromSelection();
            };
        }
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void AddStartupSphere()
    {
        try
        {
            var sphereMesh = PrimitiveMeshFactory.CreateUvSphere(radius: 1.0f, slices: 32, stacks: 24);
            var sphere = _viewport.AddObject("DemoSphere", sphereMesh, new Vector3(0.82f, 0.56f, 0.28f));
            var vmItem = _viewModel.AddObject(sphere);
            _viewModel.SelectedObject = vmItem;
            _viewport.SelectObject(sphere);
            _viewport.FocusAll();
            _viewModel.StatusText = "Escena inicial: esfera demo centrada. Si no se ve, hay problema de render.";
        }
        catch (Exception ex)
        {
            _viewModel.StatusText = $"No se pudo crear esfera demo: {ex.Message}";
        }
    }

    private async void LoadObj_OnClick(object? sender, RoutedEventArgs e)
    {
        if (StorageProvider is null || !StorageProvider.CanOpen)
        {
            _viewModel.StatusText = "No se pudo abrir el diálogo de archivos en este entorno.";
            return;
        }

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Seleccionar modelo 3D",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Modelos 3D")
                {
                    Patterns = new[] { "*.obj", "*.gltf", "*.glb", "*.OBJ", "*.GLTF", "*.GLB" }
                },
                new FilePickerFileType("Wavefront OBJ")
                {
                    Patterns = new[] { "*.obj" }
                },
                new FilePickerFileType("glTF")
                {
                    Patterns = new[] { "*.gltf", "*.glb" }
                }
            }
        });

        var file = files.FirstOrDefault();
        if (file is null)
        {
            _viewModel.StatusText = "Carga cancelada.";
            return;
        }

        try
        {
            var path = file.TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(path))
            {
                _viewModel.StatusText = "No se pudo obtener la ruta local del archivo.";
                return;
            }

            var importedScene = ImportScene(path);
            var normalizeScale = NormalizeImportedSceneForViewport(importedScene);

            SceneObjectItemViewModel? firstLoaded = null;
            foreach (var imported in importedScene.Objects)
            {
                var mesh = new MeshData
                {
                    InterleavedVertices = imported.Vertices,
                    Indices = imported.Indices,
                    LocalBoundsMin = imported.BoundsMin,
                    LocalBoundsMax = imported.BoundsMax
                };

                var added = _viewport.AddObject(imported.Name, mesh, imported.BaseColor);
                var vmItem = _viewModel.AddObject(added);
                firstLoaded ??= vmItem;
            }

            if (firstLoaded is not null)
            {
                _viewModel.SelectedObject = firstLoaded;
                _viewport.SelectObject(firstLoaded.SceneObject);
            }

            _viewport.FocusAll();
            var ext = Path.GetExtension(path).ToLowerInvariant();
            _viewModel.StatusText = $"Modelo {ext} cargado: {importedScene.Objects.Count} objeto(s), auto-fit x{normalizeScale:0.###}.";
        }
        catch (Exception ex)
        {
            _viewModel.StatusText = $"No se pudo cargar el modelo: {ex.Message}";
        }
    }

    private ImportedScene ImportScene(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext switch
        {
            ".obj" => _objImporter.Import(path),
            ".gltf" or ".glb" => _gltfImporter.Import(path),
            _ => throw new InvalidOperationException("Formato no soportado. Usa OBJ, glTF o GLB.")
        };
    }

    private static float NormalizeImportedSceneForViewport(ImportedScene scene)
    {
        if (scene.Objects.Count == 0)
        {
            return 1f;
        }

        var globalMin = new Vector3(float.MaxValue);
        var globalMax = new Vector3(float.MinValue);

        foreach (var obj in scene.Objects)
        {
            globalMin = Vector3.Min(globalMin, obj.BoundsMin);
            globalMax = Vector3.Max(globalMax, obj.BoundsMax);
        }

        var center = (globalMin + globalMax) * 0.5f;
        var size = globalMax - globalMin;
        var maxDim = MathF.Max(size.X, MathF.Max(size.Y, size.Z));
        if (maxDim <= 0.0001f)
        {
            maxDim = 1f;
        }

        var targetSize = 8f;
        var scale = targetSize / maxDim;

        foreach (var obj in scene.Objects)
        {
            var vertices = obj.Vertices;
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);

            for (var i = 0; i < vertices.Length; i += 8)
            {
                var p = new Vector3(vertices[i], vertices[i + 1], vertices[i + 2]);
                p = (p - center) * scale;

                vertices[i] = p.X;
                vertices[i + 1] = p.Y;
                vertices[i + 2] = p.Z;

                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }

            obj.BoundsMin = min;
            obj.BoundsMax = max;
        }

        return scale;
    }

    private void ApplyTransform_OnClick(object? sender, RoutedEventArgs e)
    {
        var selected = _viewModel.SelectedObject?.SceneObject;
        if (selected is null)
        {
            _viewModel.StatusText = "Selecciona un objeto antes de aplicar transformaciones.";
            return;
        }

        if (!_viewModel.TryBuildTransform(out var transform))
        {
            _viewModel.StatusText = "Revisa los valores numéricos de transformación.";
            return;
        }

        selected.Transform.Position = transform.Position;
        selected.Transform.RotationDegrees = transform.RotationDegrees;
        selected.Transform.Scale = Vector3.Max(transform.Scale, new Vector3(0.001f));
        _viewModel.SyncTransformFieldsFromSelection();
        _viewModel.StatusText = "Transformación aplicada.";
    }

    private void ResetCamera_OnClick(object? sender, RoutedEventArgs e)
    {
        _viewport.ResetCamera();
        _viewModel.StatusText = "Cámara reseteada.";
    }

    private void FocusSelected_OnClick(object? sender, RoutedEventArgs e)
    {
        _viewport.FocusSelected();
        _viewModel.StatusText = "Focus aplicado al seleccionado.";
    }

    private void FrameAll_OnClick(object? sender, RoutedEventArgs e)
    {
        _viewport.FocusAll();
        _viewModel.StatusText = "Frame All aplicado.";
    }

    private void DeleteObject_OnClick(object? sender, RoutedEventArgs e)
    {
        _viewport.DeleteSelected();
        _viewModel.RemoveSelected();
        _viewModel.StatusText = "Objeto eliminado.";
    }

    private void SelectMode_OnClick(object? sender, RoutedEventArgs e)
    {
        SetMode(ToolMode.Select);
    }

    private void MoveMode_OnClick(object? sender, RoutedEventArgs e)
    {
        SetMode(ToolMode.Move);
    }

    private void RotateMode_OnClick(object? sender, RoutedEventArgs e)
    {
        SetMode(ToolMode.Rotate);
    }

    private void ScaleMode_OnClick(object? sender, RoutedEventArgs e)
    {
        SetMode(ToolMode.Scale);
    }

    private void SetMode(ToolMode mode)
    {
        _viewModel.ToolMode = mode;
        _viewport.ToolMode = mode;
        _viewModel.StatusText = $"Herramienta actual: {mode}.";
    }

    private void ViewportOnSelectedObjectChanged(SceneObject? selected)
    {
        _viewModel.SelectBySceneObject(selected);
    }
}
