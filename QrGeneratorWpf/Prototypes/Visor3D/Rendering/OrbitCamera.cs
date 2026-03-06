using System.Numerics;

namespace QrGeneratorWpf.Prototypes.Visor3D.Rendering;

public sealed class OrbitCamera
{
    public Vector3 Target { get; private set; } = Vector3.Zero;
    public float Yaw { get; private set; } = 0.55f;
    public float Pitch { get; private set; } = 0.32f;
    public float Distance { get; private set; } = 6f;

    public Matrix4x4 GetViewMatrix()
    {
        var position = GetPosition();
        return Matrix4x4.CreateLookAt(position, Target, Vector3.UnitY);
    }

    public Matrix4x4 GetProjectionMatrix(float aspectRatio)
    {
        var safeAspect = aspectRatio <= 0 ? 1f : aspectRatio;
        const float near = 0.05f;
        const float far = 2000f;
        var fov = 45f * (MathF.PI / 180f);
        var f = 1f / MathF.Tan(fov * 0.5f);

        return new Matrix4x4(
            f / safeAspect, 0f, 0f, 0f,
            0f, f, 0f, 0f,
            0f, 0f, (far + near) / (near - far), -1f,
            0f, 0f, (2f * far * near) / (near - far), 0f);
    }

    public Vector3 GetPosition()
    {
        var x = Target.X + Distance * MathF.Cos(Pitch) * MathF.Sin(Yaw);
        var y = Target.Y + Distance * MathF.Sin(Pitch);
        var z = Target.Z + Distance * MathF.Cos(Pitch) * MathF.Cos(Yaw);
        return new Vector3(x, y, z);
    }

    public void Orbit(float deltaX, float deltaY)
    {
        Yaw += deltaX;
        Pitch = Math.Clamp(Pitch + deltaY, -1.45f, 1.45f);
    }

    public void Pan(float deltaX, float deltaY)
    {
        var forward = Vector3.Normalize(Target - GetPosition());
        var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
        var up = Vector3.Normalize(Vector3.Cross(right, forward));

        Target += (-right * deltaX) + (up * deltaY);
    }

    public void Zoom(float wheelDelta)
    {
        var zoomFactor = 1f - (wheelDelta * 0.12f);
        if (zoomFactor <= 0)
        {
            zoomFactor = 0.1f;
        }

        Distance = Math.Clamp(Distance * zoomFactor, 0.4f, 300f);
    }

    public void Focus(Vector3 center, float radius)
    {
        Target = center;
        var safeRadius = Math.Max(0.2f, radius);
        var halfFov = 45f * (MathF.PI / 180f) * 0.5f;
        var fitDistance = safeRadius / MathF.Sin(halfFov);
        Distance = Math.Clamp(fitDistance * 1.15f, 0.4f, 300f);
    }

    public void Reset()
    {
        Target = Vector3.Zero;
        Yaw = 0.55f;
        Pitch = 0.32f;
        Distance = 6f;
    }
}
