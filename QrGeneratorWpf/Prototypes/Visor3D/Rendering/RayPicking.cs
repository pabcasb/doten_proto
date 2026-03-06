using System.Numerics;

namespace QrGeneratorWpf.Prototypes.Visor3D.Rendering;

public static class RayPicking
{
    public static bool TryCreateRay(
        float x,
        float y,
        float viewportWidth,
        float viewportHeight,
        Matrix4x4 view,
        Matrix4x4 projection,
        out Vector3 origin,
        out Vector3 direction)
    {
        origin = Vector3.Zero;
        direction = Vector3.UnitZ;

        if (viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        var nx = (2f * x / viewportWidth) - 1f;
        var ny = 1f - (2f * y / viewportHeight);

        var viewProjection = view * projection;
        if (!Matrix4x4.Invert(viewProjection, out var inv))
        {
            return false;
        }

        var nearPoint = Unproject(new Vector3(nx, ny, 0f), inv);
        var farPoint = Unproject(new Vector3(nx, ny, 1f), inv);

        origin = nearPoint;
        direction = Vector3.Normalize(farPoint - nearPoint);
        return direction.LengthSquared() > 0;
    }

    public static bool IntersectsAabb(Vector3 rayOrigin, Vector3 rayDirection, Vector3 boundsMin, Vector3 boundsMax, out float distance)
    {
        distance = 0f;
        var tmin = float.MinValue;
        var tmax = float.MaxValue;

        for (var axis = 0; axis < 3; axis++)
        {
            var origin = GetAxis(rayOrigin, axis);
            var direction = GetAxis(rayDirection, axis);
            var min = GetAxis(boundsMin, axis);
            var max = GetAxis(boundsMax, axis);

            if (MathF.Abs(direction) < 0.00001f)
            {
                if (origin < min || origin > max)
                {
                    return false;
                }

                continue;
            }

            var inv = 1f / direction;
            var t1 = (min - origin) * inv;
            var t2 = (max - origin) * inv;

            if (t1 > t2)
            {
                (t1, t2) = (t2, t1);
            }

            tmin = MathF.Max(tmin, t1);
            tmax = MathF.Min(tmax, t2);

            if (tmax < tmin)
            {
                return false;
            }
        }

        distance = tmin < 0 ? tmax : tmin;
        return distance >= 0;
    }

    public static (Vector3 Min, Vector3 Max) TransformBounds(Vector3 localMin, Vector3 localMax, Matrix4x4 model)
    {
        var corners = new[]
        {
            new Vector3(localMin.X, localMin.Y, localMin.Z),
            new Vector3(localMin.X, localMin.Y, localMax.Z),
            new Vector3(localMin.X, localMax.Y, localMin.Z),
            new Vector3(localMin.X, localMax.Y, localMax.Z),
            new Vector3(localMax.X, localMin.Y, localMin.Z),
            new Vector3(localMax.X, localMin.Y, localMax.Z),
            new Vector3(localMax.X, localMax.Y, localMin.Z),
            new Vector3(localMax.X, localMax.Y, localMax.Z)
        };

        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);

        foreach (var corner in corners)
        {
            var transformed = Vector3.Transform(corner, model);
            min = Vector3.Min(min, transformed);
            max = Vector3.Max(max, transformed);
        }

        return (min, max);
    }

    private static Vector3 Unproject(Vector3 ndc, Matrix4x4 inverseViewProjection)
    {
        var clip = new Vector4(ndc, 1f);
        var world = Vector4.Transform(clip, inverseViewProjection);
        return new Vector3(world.X, world.Y, world.Z) / world.W;
    }

    private static float GetAxis(Vector3 value, int axis)
    {
        return axis switch
        {
            0 => value.X,
            1 => value.Y,
            _ => value.Z
        };
    }
}
