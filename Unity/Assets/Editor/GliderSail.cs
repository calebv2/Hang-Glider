using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static HangGlider.GliderAirframe;

// One cross section runs around the spar sleeve, over the sail and back along
// its underside. Cloth and binding share the same vertices at every seam.
internal static class GliderSail
{

    internal static Vector3 RibPoint(int side, float span, int station)
    {
        // Stations 0..12 follow the underside of the supported panel seam.
        int index = station == 0 ? 0 : RingSize - station;
        return Point(side, span, index) - Vector3.up * .011f;
    }

    internal static void Build(int side, float start, float end, out Mesh cloth, out Mesh binding, out Mesh stitchBand)
    {
        var stations = new SortedSet<float> { start, end };
        for (int i = 1; i < 32; i++)
        {
            float value = i / 32f;
            if (value > start && value < end) stations.Add(value);
        }
        foreach (float value in new[] { .003f, .009f, .494f, .50f, .506f, .947f, .953f, .97f, .985f, .995f })
            if (value > start && value < end) stations.Add(value);

        float[] spans = stations.ToArray();
        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        var stitchUv = new List<Vector2>();
        var fabricFaces = new List<int>();
        var leatherFaces = new List<int>();
        var stitchFaces = new List<int>();
        for (int s = 0; s < spans.Length; s++)
        {
            float span = spans[s];
            float arc = 0;
            for (int k = 0; k < RingSize; k++)
            {
                var point = Point(side, span, k);
                var across = Point(side, Mathf.Min(1, span + .0005f), k)
                    - Point(side, Mathf.Max(0, span - .0005f), k);
                var along = Point(side, span, (k + 1) % RingSize) - Point(side, span, (k + RingSize - 1) % RingSize);
                points.Add(point);
                var normal = (side * Vector3.Cross(across, along)).normalized;
                float roll = Mathf.SmoothStep(0, .58f, Mathf.InverseLerp(.994f, 1f, span));
                normals.Add(Vector3.Slerp(normal, Vector3.right * side, roll));
                uv.Add(new Vector2(point.x, point.z + point.y * .33f));
                if (k > 0) arc += Vector3.Distance(point, points[points.Count - 2]);
                float bandStart = span < .25f ? .003f : span < .75f ? .494f : .947f;
                stitchUv.Add(new Vector2(arc / .026f, Mathf.Clamp01((span - bandStart) / .006f)));
                if (s == 0) continue;
                float mid = (spans[s - 1] + span) * .5f;
                bool leather = mid < .009f || Mathf.Abs(mid - .5f) < .006f || mid > .947f
                    || k < NoseSegments || (k >= LastTop - 1 && k <= LastTop + 1);
                bool seam = mid > .003f && mid < .009f || mid > .494f && mid < .5f || mid > .947f && mid < .953f;
                // Leave the sleeve underside continuous across the texture wrap.
                var faces = seam && k != RingSize - 1 ? stitchFaces : leather ? leatherFaces : fabricFaces;
                int a = (s - 1) * RingSize + k, b = (s - 1) * RingSize + (k + 1) % RingSize;
                Face(faces, a, a + RingSize, b + RingSize, side);
                Face(faces, a, b + RingSize, b, side);
            }
        }

        if (end == 1)
        {
            // Close the pocket with strips between opposite faces of the profile.
            int cap = points.Count;
            for (int k = 0; k < RingSize; k++)
            {
                var point = Point(side, 1, k);
                points.Add(point);
                normals.Add(normals[cap - RingSize + k]);
                uv.Add(new Vector2(point.z, point.y));
            }
            int top = NoseSegments / 2, bottom = top;
            for (int nextTop = top + 1; nextTop <= LastTop; nextTop++)
            {
                int nextBottom = (RingSize + bottom - 1) % RingSize;
                if (bottom != top) Face(leatherFaces, cap + top, cap + bottom, cap + nextBottom, side);
                Face(leatherFaces, cap + top, cap + nextBottom, cap + nextTop, side);
                top = nextTop;
                bottom = nextBottom;
            }
        }
        cloth = Surface("Sailcloth", points, normals, uv, fabricFaces);
        binding = Surface("Sewn binding", points, normals, uv, leatherFaces);
        stitchBand = stitchFaces.Count == 0 ? null : Surface("Saddle stitch", points, normals, stitchUv, stitchFaces);
    }

    static void Face(List<int> indices, int a, int b, int c, int side)
    {
        indices.Add(a);
        indices.Add(side > 0 ? b : c);
        indices.Add(side > 0 ? c : b);
    }

    static Mesh Surface(string name, List<Vector3> points, List<Vector3> normals, List<Vector2> uv, List<int> faces)
    {
        var used = faces.Distinct().ToArray();
        var remap = new int[points.Count];
        for (int i = 0; i < used.Length; i++) remap[used[i]] = i;
        var mesh = new Mesh { name = name };
        mesh.vertices = used.Select(i => points[i]).ToArray();
        mesh.normals = used.Select(i => normals[i]).ToArray();
        mesh.uv = used.Select(i => uv[i]).ToArray();
        mesh.triangles = faces.Select(i => remap[i]).ToArray();
        mesh.RecalculateBounds();
        return mesh;
    }
}
