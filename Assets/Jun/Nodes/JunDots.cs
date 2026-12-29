using UnityEngine;
using UnityEngine.UI;

/// <summary>도트와 빛을 그리는 도구. Jun/NodeGlow 셰이더를 쓰는 그림에서만 쓴다.</summary>
public static class JunDots
{
    /// <summary>꽉 찬 사각형.</summary>
    public static void Box(VertexHelper helper, Vector2 min, Vector2 max, Color32 color) =>
        Quad(helper, min, max, color, Vector4.zero, Vector4.zero, Vector4.zero, Vector4.zero);

    /// <summary>가운데에서 바깥으로 옅어지는 둥근 빛.</summary>
    public static void Light(VertexHelper helper, Vector2 center, float radius, Color color) => Round(helper, center, radius, color, 1f, 0f);

    /// <summary>반지름이 rim인 테두리를 따라 안팎으로 번지는 빛. reach는 바깥으로 번지는 거리.</summary>
    public static void Rim(VertexHelper helper, Vector2 center, float rim, float reach, Color color) =>
        Round(helper, center, rim + reach, color, 2f, rim / (rim + reach));

    /// <summary>from에서 to까지 선을 따라 양옆으로 번지는 빛.</summary>
    public static void Beam(VertexHelper helper, Vector2 from, Vector2 to, float width, Color color)
    {
        Vector2 forward = (to - from).normalized;
        Vector2 side = new Vector2(-forward.y, forward.x) * width;
        int first = helper.currentVertCount;
        helper.AddVert(from - side, color, new Vector4(0f, -1f, 1f));
        helper.AddVert(from + side, color, new Vector4(0f, 1f, 1f));
        helper.AddVert(to + side, color, new Vector4(0f, 1f, 1f));
        helper.AddVert(to - side, color, new Vector4(0f, -1f, 1f));
        Close(helper, first);
    }

    /// <summary>size칸짜리 동그란 포자. 3칸부터 안쪽이 밝고, 4칸부터 모서리를 깎는다.</summary>
    public static void Spore(VertexHelper helper, Vector2 center, int size, float dot, Color color)
    {
        Vector2 min = Snap(center - Vector2.one * (size * dot * 0.5f), dot);
        Vector2 all = Vector2.one * (size * dot);
        if (size < 3)
        {
            Box(helper, min, min + all, color);
            return;
        }
        if (size == 3) Box(helper, min, min + all, color);
        else
        {
            // 겹치면 반투명할 때 진해지므로 세 토막으로 나눈다.
            var cutX = new Vector2(dot, 0f);
            var cutY = new Vector2(0f, dot);
            Box(helper, min + cutX, min + all - cutX, color);
            Box(helper, min + cutY, new Vector2(min.x + dot, min.y + all.y - dot), color);
            Box(helper, new Vector2(min.x + all.x - dot, min.y + dot), min + all - cutY, color);
        }
        Color core = Color.Lerp(color, Color.white, 0.65f);
        core.a = color.a;
        Vector2 corner = min + new Vector2(dot, (size - 2) * dot);
        Box(helper, corner, corner + Vector2.one * dot, core);
    }

    public static Vector2 Snap(Vector2 point, float dot) => new Vector2(Mathf.Round(point.x / dot), Mathf.Round(point.y / dot)) * dot;

    public static Color Fade(Color color, float alpha)
    {
        color.a *= alpha;
        return color;
    }

    private static void Round(VertexHelper helper, Vector2 center, float radius, Color color, float kind, float rim)
    {
        Vector2 half = Vector2.one * radius;
        Quad(helper, center - half, center + half, color,
            new Vector4(-1f, -1f, kind, rim), new Vector4(-1f, 1f, kind, rim), new Vector4(1f, 1f, kind, rim), new Vector4(1f, -1f, kind, rim));
    }

    private static void Quad(VertexHelper helper, Vector2 min, Vector2 max, Color32 color, Vector4 a, Vector4 b, Vector4 c, Vector4 d)
    {
        int first = helper.currentVertCount;
        helper.AddVert(min, color, a);
        helper.AddVert(new Vector3(min.x, max.y), color, b);
        helper.AddVert(max, color, c);
        helper.AddVert(new Vector3(max.x, min.y), color, d);
        Close(helper, first);
    }

    private static void Close(VertexHelper helper, int first)
    {
        helper.AddTriangle(first, first + 1, first + 2);
        helper.AddTriangle(first + 2, first + 3, first);
    }
}
