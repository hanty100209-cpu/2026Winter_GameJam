using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>노드 사이를 균사처럼 살짝 휜 도트 선으로 잇는다.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class KTH_AugmentLines : MaskableGraphic
{
    public struct Line
    {
        public Vector2 from;
        public Vector2 to;
        public Color color;
        public float progress;   // 0이면 안 보이고 1이면 끝까지 이어진다
        public bool growFromEnd; // 켜면 to에서 from 쪽으로 자란다
    }

    [Tooltip("선이 휘는 정도")]
    [SerializeField, Range(0f, 0.3f)] private float bend = 0.07f;

    private readonly List<Line> lines = new List<Line>();
    private float pixelSize = 6f;

    /// <summary>선을 다시 그린다. pixelSize는 도트 하나의 크기.</summary>
    public void SetLines(IEnumerable<Line> newLines, float newPixelSize)
    {
        lines.Clear();
        lines.AddRange(newLines);
        pixelSize = newPixelSize;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();
        for (int i = 0; i < lines.Count; i++) AddLine(helper, lines[i], i % 2 == 0 ? 1f : -1f);
    }

    private void AddLine(VertexHelper helper, Line line, float side)
    {
        if (line.progress <= 0f) return;
        Vector2 direction = line.to - line.from;
        Vector2 normal = new Vector2(-direction.y, direction.x);
        int steps = Mathf.Max(1, Mathf.CeilToInt(direction.magnitude / pixelSize * 2f));
        Vector2Int previous = new Vector2Int(int.MinValue, 0);

        for (int i = 0; i <= steps; i++)
        {
            float t = (float)i / steps;
            if ((line.growFromEnd ? 1f - t : t) > line.progress) continue;
            Vector2 point = line.from + direction * t + normal * (Mathf.Sin(t * Mathf.PI) * bend * side);
            Vector2Int cell = Vector2Int.FloorToInt(point / pixelSize);
            if (cell == previous) continue;
            previous = cell;
            AddDots(helper, cell, t < 0.45f ? 2 : 1, line.color); // 부모 쪽은 굵고 끝은 가늘게
        }
    }

    private void AddDots(VertexHelper helper, Vector2Int cell, int thickness, Color color)
    {
        Vector2 min = (Vector2)cell * pixelSize;
        Vector2 max = min + Vector2.one * (thickness * pixelSize);
        int first = helper.currentVertCount;
        helper.AddVert(min, color, Vector4.zero);
        helper.AddVert(new Vector3(min.x, max.y), color, Vector4.zero);
        helper.AddVert(max, color, Vector4.zero);
        helper.AddVert(new Vector3(max.x, min.y), color, Vector4.zero);
        helper.AddTriangle(first, first + 1, first + 2);
        helper.AddTriangle(first + 2, first + 3, first);
    }
}
