using System.Collections.Generic;
using UnityEngine;

// 절단면은 선반 로컬 X 기준. 유리, 프레임, 철망의 원래 재질과 UV를 보존한다.
internal static class JunShelfCut
{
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
