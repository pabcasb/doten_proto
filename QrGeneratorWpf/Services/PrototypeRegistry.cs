using QrGeneratorWpf.Models;

namespace QrGeneratorWpf.Services;

public static class PrototypeRegistry
{
    public static IReadOnlyList<PrototypeInfo> GetAll()
    {
        return new List<PrototypeInfo>
        {
            new()
            {
                Id = "qr",
                Name = "QR Generator",
                Description = "Generate and export QR images as PNG.",
                Category = "Utilities"
            },
            new()
            {
                Id = "todo",
                Name = "TodoList",
                Description = "Task board with priority, status, ordering and persistence.",
                Category = "Productivity"
            },
            new()
            {
                Id = "speech",
                Name = "Speech To Text",
                Description = "Voice transcription using Azure AI Speech.",
                Category = "AI"
            },
            new()
            {
                Id = "visor3d",
                Name = "Visor 3D (OBJ/glTF)",
                Description = "OpenGL 3D viewer/editor for OBJ, glTF and GLB.",
                Category = "3D"
            }
        };
    }
}
