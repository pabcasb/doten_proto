using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using QrGeneratorWpf.Prototypes.Visor3D.Rendering;

namespace QrGeneratorWpf.Prototypes.Visor3D.ViewModels;

public sealed class Visor3DViewModel : INotifyPropertyChanged
{
    private SceneObjectItemViewModel? _selectedObject;
    private ToolMode _toolMode = ToolMode.Select;
    private string _statusText = "Ready";
    private string _fpsText = "FPS: --";
    private string _selectedText = "Selected: None";

    public ObservableCollection<SceneObjectItemViewModel> Objects { get; } = new();

    public SceneObjectItemViewModel? SelectedObject
    {
        get => _selectedObject;
        set
        {
            if (ReferenceEquals(_selectedObject, value))
            {
                return;
            }

            _selectedObject = value;
            OnPropertyChanged();
            SelectedText = $"Selected: {value?.Name ?? "None"}";
            SyncTransformFieldsFromSelection();
        }
    }

    public ToolMode ToolMode
    {
        get => _toolMode;
        set
        {
            if (_toolMode == value)
            {
                return;
            }

            _toolMode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CurrentModeText));
        }
    }

    public string CurrentModeText => $"Mode: {ToolMode}";

    public string StatusText
    {
        get => _statusText;
        set
        {
            if (_statusText == value)
            {
                return;
            }

            _statusText = value;
            OnPropertyChanged();
        }
    }

    public string FpsText
    {
        get => _fpsText;
        set
        {
            if (_fpsText == value)
            {
                return;
            }

            _fpsText = value;
            OnPropertyChanged();
        }
    }

    public string SelectedText
    {
        get => _selectedText;
        set
        {
            if (_selectedText == value)
            {
                return;
            }

            _selectedText = value;
            OnPropertyChanged();
        }
    }

    public string PositionX { get; set; } = "0";
    public string PositionY { get; set; } = "0";
    public string PositionZ { get; set; } = "0";
    public string RotationX { get; set; } = "0";
    public string RotationY { get; set; } = "0";
    public string RotationZ { get; set; } = "0";
    public string ScaleX { get; set; } = "1";
    public string ScaleY { get; set; } = "1";
    public string ScaleZ { get; set; } = "1";

    public event PropertyChangedEventHandler? PropertyChanged;

    public SceneObjectItemViewModel AddObject(SceneObject sceneObject)
    {
        var item = new SceneObjectItemViewModel
        {
            Name = sceneObject.Name,
            SceneObject = sceneObject
        };

        Objects.Add(item);
        SelectedObject = item;
        return item;
    }

    public void RemoveSelected()
    {
        if (SelectedObject is null)
        {
            return;
        }

        Objects.Remove(SelectedObject);
        SelectedObject = Objects.FirstOrDefault();
    }

    public void SelectBySceneObject(SceneObject? sceneObject)
    {
        SelectedObject = sceneObject is null
            ? null
            : Objects.FirstOrDefault(x => ReferenceEquals(x.SceneObject, sceneObject));
    }

    public bool TryBuildTransform(out Transform3D transform)
    {
        transform = new Transform3D();

        if (!TryParse(PositionX, out var px) ||
            !TryParse(PositionY, out var py) ||
            !TryParse(PositionZ, out var pz) ||
            !TryParse(RotationX, out var rx) ||
            !TryParse(RotationY, out var ry) ||
            !TryParse(RotationZ, out var rz) ||
            !TryParse(ScaleX, out var sx) ||
            !TryParse(ScaleY, out var sy) ||
            !TryParse(ScaleZ, out var sz))
        {
            return false;
        }

        transform.Position = new System.Numerics.Vector3(px, py, pz);
        transform.RotationDegrees = new System.Numerics.Vector3(rx, ry, rz);
        transform.Scale = new System.Numerics.Vector3(sx, sy, sz);
        return true;
    }

    public void SyncTransformFieldsFromSelection()
    {
        var t = SelectedObject?.SceneObject.Transform;
        if (t is null)
        {
            PositionX = "0";
            PositionY = "0";
            PositionZ = "0";
            RotationX = "0";
            RotationY = "0";
            RotationZ = "0";
            ScaleX = "1";
            ScaleY = "1";
            ScaleZ = "1";
        }
        else
        {
            PositionX = t.Position.X.ToString("0.###");
            PositionY = t.Position.Y.ToString("0.###");
            PositionZ = t.Position.Z.ToString("0.###");
            RotationX = t.RotationDegrees.X.ToString("0.###");
            RotationY = t.RotationDegrees.Y.ToString("0.###");
            RotationZ = t.RotationDegrees.Z.ToString("0.###");
            ScaleX = t.Scale.X.ToString("0.###");
            ScaleY = t.Scale.Y.ToString("0.###");
            ScaleZ = t.Scale.Z.ToString("0.###");
        }

        OnPropertyChanged(nameof(PositionX));
        OnPropertyChanged(nameof(PositionY));
        OnPropertyChanged(nameof(PositionZ));
        OnPropertyChanged(nameof(RotationX));
        OnPropertyChanged(nameof(RotationY));
        OnPropertyChanged(nameof(RotationZ));
        OnPropertyChanged(nameof(ScaleX));
        OnPropertyChanged(nameof(ScaleY));
        OnPropertyChanged(nameof(ScaleZ));
    }

    private static bool TryParse(string value, out float number)
    {
        return float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out number)
               || float.TryParse(value, out number);
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
