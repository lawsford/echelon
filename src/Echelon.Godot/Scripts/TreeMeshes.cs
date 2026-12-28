using System;
using Godot;

namespace Echelon.GodotClient;

/// <summary>
/// Low-poly tree meshes sized to a unit cylinder (radius 1, height 1, base at the origin) for GPU instancing.
/// Vertex colors only carry light/dark shading; the leaf color comes from the per-instance tint.
/// </summary>
public static class TreeMeshes
{
    public static ArrayMesh BuildConifer()
    {
        var st = Begin();
        AddCone(st, 4, 0.10f, 0.0f, 0.30f, 0.45f, 0.45f);
        AddCone(st, 7, 1.00f, 0.12f, 0.58f, 0.62f, 0.95f);
        AddCone(st, 7, 0.76f, 0.36f, 0.80f, 0.72f, 1.05f);
        AddCone(st, 7, 0.48f, 0.62f, 1.00f, 0.82f, 1.20f);
        st.GenerateNormals();
        return st.Commit();
    }

    public static ArrayMesh BuildBroadleaf()
    {
        var st = Begin();
        AddCone(st, 4, 0.12f, 0.0f, 0.55f, 0.45f, 0.45f);
        AddBlob(st, new Vector3(0f, 0.60f, 0f), new Vector3(0.80f, 0.38f, 0.80f));
        AddBlob(st, new Vector3(0.42f, 0.46f, 0.22f), new Vector3(0.56f, 0.26f, 0.56f));
        AddBlob(st, new Vector3(-0.40f, 0.50f, -0.18f), new Vector3(0.58f, 0.27f, 0.58f));
        AddBlob(st, new Vector3(0.04f, 0.44f, -0.46f), new Vector3(0.50f, 0.24f, 0.50f));
        st.GenerateNormals();
        return st.Commit();
    }

    private static SurfaceTool Begin()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetSmoothGroup(uint.MaxValue);
        return st;
    }

    private static void AddCone(SurfaceTool st, int sides, float radius, float y0, float y1, float baseShade, float tipShade)
    {
        var tip = new Vector3(0f, y1, 0f);
        for (int i = 0; i < sides; i++)
        {
            float a0 = Mathf.Tau * i / sides;
            float a1 = Mathf.Tau * (i + 1) / sides;
            var p0 = new Vector3(MathF.Cos(a0) * radius, y0, MathF.Sin(a0) * radius);
            var p1 = new Vector3(MathF.Cos(a1) * radius, y0, MathF.Sin(a1) * radius);
            AddOutwardTriangle(st, p0, p1, tip, new Vector3(0f, y0, 0f), v => v == tip ? tipShade : baseShade);
        }
    }

    private static void AddBlob(SurfaceTool st, Vector3 center, Vector3 radii)
    {
        const int sides = 7;
        ReadOnlySpan<float> ringY = stackalloc float[] { -0.55f, -0.10f, 0.62f };
        ReadOnlySpan<float> ringR = stackalloc float[] { 0.80f, 1.0f, 0.72f };
        var rings = new Vector3[3, sides];
        for (int r = 0; r < 3; r++)
        {
            for (int i = 0; i < sides; i++)
            {
                float a = Mathf.Tau * (i + r * 0.5f) / sides;
                rings[r, i] = center + new Vector3(MathF.Cos(a) * ringR[r], ringY[r], MathF.Sin(a) * ringR[r]) * radii;
            }
        }

        float Shade(Vector3 v) => 1.0f + 0.16f * (v.Y - center.Y) / radii.Y;
        var top = center + new Vector3(0f, radii.Y, 0f);
        for (int i = 0; i < sides; i++)
        {
            int j = (i + 1) % sides;
            for (int r = 0; r < 2; r++)
            {
                AddOutwardTriangle(st, rings[r, i], rings[r, j], rings[r + 1, i], center, Shade);
                AddOutwardTriangle(st, rings[r, j], rings[r + 1, j], rings[r + 1, i], center, Shade);
            }
            AddOutwardTriangle(st, rings[2, i], rings[2, j], top, center, Shade);
        }
    }

    private static void AddOutwardTriangle(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 inside, Func<Vector3, float> shade)
    {
        // Godot treats clockwise winding as front-facing, so the raw cross product must point inward
        if ((b - a).Cross(c - a).Dot((a + b + c) / 3f - inside) > 0f)
            (b, c) = (c, b);
        foreach (var v in new[] { a, b, c })
        {
            float s = shade(v);
            st.SetColor(new Color(s, s, s));
            st.AddVertex(v);
        }
    }
}
