using System.Numerics;

namespace QrGeneratorWpf.Prototypes.Visor3D.Rendering;

public sealed class Transform3D
{
    public Vector3 Position { get; set; } = Vector3.Zero;
    public Vector3 RotationDegrees { get; set; } = Vector3.Zero;
    public Vector3 Scale { get; set; } = Vector3.One;

    public Matrix4x4 ToModelMatrix()
    {
        var radians = RotationDegrees * (MathF.PI / 180f);
        return Matrix4x4.CreateScale(Scale)
               * Matrix4x4.CreateFromYawPitchRoll(radians.Y, radians.X, radians.Z)
               * Matrix4x4.CreateTranslation(Position);
    }
}
