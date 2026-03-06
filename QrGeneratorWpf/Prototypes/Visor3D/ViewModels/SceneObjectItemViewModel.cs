using QrGeneratorWpf.Prototypes.Visor3D.Rendering;

namespace QrGeneratorWpf.Prototypes.Visor3D.ViewModels;

public sealed class SceneObjectItemViewModel
{
    public required string Name { get; init; }
    public required SceneObject SceneObject { get; init; }

    public override string ToString()
    {
        return Name;
    }
}
