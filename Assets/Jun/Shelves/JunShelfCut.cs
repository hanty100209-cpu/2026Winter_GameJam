using System.Collections.Generic;
using UnityEngine;

// 절단면은 선반 로컬 X 기준. 유리, 프레임, 철망의 원래 재질과 UV를 보존한다.
internal static class JunShelfCut
{
    // 각 타일이 양 끝의 마감 면까지 포함한다. 부서진 타일의 삼각형만 뺀다.
    public static void SelectPanels(Mesh source, Mesh target, byte[] wear)
    {
        var indices = source.triangles;
        int perPanel = indices.Length / wear.Length;
        int length = 0;
        for (int i = 0; i < wear.Length; i++)
        {
            if (wear[i] == byte.MaxValue) continue;
            System.Array.Copy(indices, i * perPanel, indices, length, perPanel);
            length += perPanel;
        }
        if (target.vertexCount == 0)
        {
            target.vertices = source.vertices;
            target.normals = source.normals;
            target.tangents = source.tangents;
            target.uv = source.uv;
        }
        target.SetTriangles(indices, 0, length, 0);
    }

    struct Vertex
    {
        public Vector3 position, normal;
        public Vector2 uv;
        public float x;
    }

    static int Clip(Vertex[] input, int count, Vertex[] output, float plane, bool keepRight)
    {
        if (count < 3) return 0;
        int used = 0;
        Vertex a = input[count - 1];
        for (int i = 0; i < count; i++)
        {
            Vertex b = input[i];
            if ((a.x < plane && b.x > plane) || (a.x > plane && b.x < plane))
            {
                float t = (plane - a.x) / (b.x - a.x);
                output[used++] = new Vertex {
                    x = plane, position = Vector3.Lerp(a.position, b.position, t),
                    normal = Vector3.Lerp(a.normal, b.normal, t).normalized,
                    uv = Vector2.Lerp(a.uv, b.uv, t)
                };
            }
            if (keepRight ? b.x >= plane : b.x <= plane) output[used++] = b;
            a = b;
        }
        return used;
    }

    public static void Rebuild(Mesh source, Mesh target, Matrix4x4 local, List<Vector2> spans)
    {
        var v = source.vertices;
        var n = source.normals;
        var uv = source.uv;
        var points = new Vertex[v.Length];
        for (int i = 0; i < v.Length; i++)
            points[i] = new Vertex {
                x = local.MultiplyPoint3x4(v[i]).x, position = v[i],
                normal = n[i], uv = i < uv.Length ? uv[i] : Vector2.zero
            };

        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var coords = new List<Vector2>();
        var triangles = new List<int>[source.subMeshCount];
        var a = new Vertex[6];
        var b = new Vertex[6];
        for (int sub = 0; sub < triangles.Length; sub++)
        {
            var indices = source.GetTriangles(sub);
            var output = triangles[sub] = new List<int>();
            foreach (Vector2 span in spans)
            {
                for (int i = 0; i < indices.Length; i += 3)
                {
                    for (int j = 0; j < 3; j++) a[j] = points[indices[i + j]];
                    int count = Clip(a, 3, b, span.x - .0001f, true);
                    count = Clip(b, count, a, span.y + .0001f, false);
                    if (count < 3) continue;
                    int start = vertices.Count;
                    for (int j = 0; j < count; j++)
                    {
                        vertices.Add(a[j].position);
                        normals.Add(a[j].normal);
                        coords.Add(a[j].uv);
                        if (j < 2) continue;
                        output.Add(start);
                        output.Add(start + j - 1);
                        output.Add(start + j);
                    }
                }
            }
        }
        // 철망과 유리 선반은 절단된 쪽에만 얇은 금속 마감재를 댄다.
        float min = local.MultiplyPoint3x4(source.bounds.min).x;
        float max = local.MultiplyPoint3x4(source.bounds.max).x;
        foreach (var span in spans)
        {
            if (span.x > Mathf.Min(min, max) + .001f) EndPlate(span.x, 1);
            if (span.y < Mathf.Max(min, max) - .001f) EndPlate(span.y, -1);
        }
        void EndPlate(float x, int side)
        {
            var bounds = source.bounds;
            var center = bounds.center;
            center.x = (x + side * .018f - local.m03) / local.m00;
            var ext = bounds.extents;
            ext.x = .018f / Mathf.Abs(local.m00);
            ext.y *= 1.025f;
            ext.z *= 1.007f;
            var output = triangles[triangles.Length - 1];
            for (int axis = 0; axis < 3; axis++)
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var normal = Vector3.zero;
                normal[axis] = sign;
                var u = Vector3.zero;
                u[(axis + 1) % 3] = 1;
                var vAxis = Vector3.Cross(normal, u);
                int start = vertices.Count;
                for (int k = 0; k < 4; k++)
                {
                    float a = k == 1 || k == 2 ? 1f : -1f, b = k >= 2 ? 1f : -1f;
                    vertices.Add(center + Vector3.Scale(ext, normal + u * a + vAxis * b));
                    normals.Add(normal);
                    coords.Add(new Vector2((a + 1) * .5f, (b + 1) * .5f));
                }
                output.AddRange(new[] {start, start+1, start+2, start, start+2, start+3});
            }
        }

        target.Clear();
        target.indexFormat = vertices.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        target.SetVertices(vertices);
        target.SetNormals(normals);
        target.SetUVs(0, coords);
        target.subMeshCount = triangles.Length;
        for (int sub = 0; sub < triangles.Length; sub++) target.SetTriangles(triangles[sub], sub);
        if (vertices.Count > 0) target.RecalculateTangents();
    }
}
