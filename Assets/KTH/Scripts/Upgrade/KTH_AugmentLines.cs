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

        // 색이 한쪽 끝에서부터 번질 때 쓴다. spread가 1이면 전부 color이다.
        public Color oldColor;
        public float spread;
        public bool spreadFromEnd;
    }

    [Tooltip("선이 휘는 정도")]
    [SerializeField, Range(0f, 0.3f)] private float bend = 0.07f;

    private readonly List<Line> lines = new List<Line>();
    private float pixelSize = 6f;

    /// <summary>선을 다시 그린다. 달라진 것이 없으면 아무 일도 하지 않는다. pixelSize는 도트 하나의 크기.</summary>
    public void SetLines(List<Line> newLines, float newPixelSize)
    {
        if (pixelSize == newPixelSize && IsSame(newLines)) return;
        lines.Clear();
        lines.AddRange(newLines);
        pixelSize = newPixelSize;
        SetVerticesDirty();
    }

    /// <summary>index번째 선 위의 점. t가 0이면 from, 1이면 to이다.</summary>
    public Vector2 GetPoint(Line line, int index, float t)
    {
        Vector2 direction = line.to - line.from;
        var normal = new Vector2(-direction.y, direction.x);
        float side = index % 2 == 0 ? 1f : -1f; // 번갈아 반대쪽으로 휜다
        return line.from + direction * t + normal * (Mathf.Sin(t * Mathf.PI) * bend * side);
    }

    private bool IsSame(List<Line> newLines)
    {
        if (lines.Count != newLines.Count) return false;
        for (int i = 0; i < lines.Count; i++)
        {
            Line a = lines[i], b = newLines[i];
            if (a.progress != b.progress || a.color != b.color || a.from != b.from || a.to != b.to || a.growFromEnd != b.growFromEnd
                || a.spread != b.spread || a.oldColor != b.oldColor || a.spreadFromEnd != b.spreadFromEnd) return false;
        }
        return true;
    }

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();
        for (int i = 0; i < lines.Count; i++) AddLine(helper, lines[i], i);
    }

    private void AddLine(VertexHelper helper, Line line, int index)
    {
        if (line.progress <= 0f) return;
        int steps = Mathf.Max(1, Mathf.CeilToInt((line.to - line.from).magnitude / pixelSize * 2f));
        // 가로나 세로로 이어진 도트는 사각형 하나로 묶어서 그린다.
        bool hasRun = false;
        Vector2Int first = default, last = default, step = default;
        int thickness = 0;
        bool isSpread = false;

        for (int i = 0; i <= steps; i++)
        {
            float t = (float)i / steps;
            if ((line.growFromEnd ? 1f - t : t) > line.progress) continue;
            Vector2Int cell = Vector2Int.FloorToInt(GetPoint(line, index, t) / pixelSize);
            if (hasRun && cell == last) continue;

            int cellThickness = t < 0.45f ? 2 : 1; // 부모 쪽은 굵고 끝은 가늘게
            bool cellSpread = (line.spreadFromEnd ? 1f - t : t) <= line.spread;
            Vector2Int move = cell - last;
            bool isStraight = Mathf.Abs(move.x) + Mathf.Abs(move.y) == 1 && (first == last || move == step);
            if (hasRun && cellThickness == thickness && cellSpread == isSpread && isStraight)
            {
                step = move;
                last = cell;
                continue;
            }
            if (hasRun) AddDots(helper, first, last, thickness, isSpread ? line.color : line.oldColor);
            hasRun = true;
            isSpread = cellSpread;
            first = last = cell;
            thickness = cellThickness;
        }
        if (hasRun) AddDots(helper, first, last, thickness, isSpread ? line.color : line.oldColor);
    }

    /// <summary>from부터 to까지 한 줄로 이어진 도트를 그린다.</summary>
    private void AddDots(VertexHelper helper, Vector2Int from, Vector2Int to, int thickness, Color color)
    {
        Vector2 min = (Vector2)Vector2Int.Min(from, to) * pixelSize;
        Vector2 max = (Vector2)(Vector2Int.Max(from, to) + Vector2Int.one * thickness) * pixelSize;
        int first = helper.currentVertCount;
        helper.AddVert(min, color, Vector4.zero);
        helper.AddVert(new Vector3(min.x, max.y), color, Vector4.zero);
        helper.AddVert(max, color, Vector4.zero);
        helper.AddVert(new Vector3(max.x, min.y), color, Vector4.zero);
        helper.AddTriangle(first, first + 1, first + 2);
        helper.AddTriangle(first + 2, first + 3, first);
    }
}
