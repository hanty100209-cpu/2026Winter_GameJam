using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 노드 사이를 빛나는 균사로 곧게 잇는다. 가로, 세로, 45도로만 뻗고, 그렇게 닿지 않으면 한 번 꺾는다.
/// 아직 열지 않은 길은 점선이다.
/// </summary>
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
        public bool isDotted;    // 아직 열지 않은 길

        // 색이 한쪽 끝에서부터 번질 때 쓴다. spread가 1이면 전부 color이다.
        public Color oldColor;
        public float spread;
        public bool spreadFromEnd;
    }

    [Tooltip("선의 굵기 (도트)")]
    [SerializeField, Range(1, 6)] private int thickness = 2;
    [Tooltip("선 옆으로 번지는 빛의 폭")]
    [SerializeField, Min(0f)] private float glowWidth = 20f;
    [SerializeField, Range(0f, 1f)] private float glowStrength = 0.4f;
    [Tooltip("이어진 선을 따라 흐르는 포자")]
    [SerializeField] private JunLineFlow flow;

    private readonly List<Line> lines = new List<Line>();
    private float pixelSize = 4f;

    /// <summary>선을 다시 그린다. 달라진 것이 없으면 아무 일도 하지 않는다. pixelSize는 도트 하나의 크기.</summary>
    public void SetLines(List<Line> newLines, float newPixelSize)
    {
        if (pixelSize == newPixelSize && IsSame(newLines)) return;
        lines.Clear();
        lines.AddRange(newLines);
        pixelSize = newPixelSize;
        flow.SetLines(lines, pixelSize);
        SetVerticesDirty();
    }

    /// <summary>꺾이는 곳. 45도로 먼저 가고 나머지를 곧게 간다.</summary>
    private static Vector2 GetCorner(Line line)
    {
        Vector2 gap = line.to - line.from;
        float diagonal = Mathf.Min(Mathf.Abs(gap.x), Mathf.Abs(gap.y));
        return line.from + new Vector2(Mathf.Sign(gap.x), Mathf.Sign(gap.y)) * diagonal;
    }

    public static float GetLength(Line line)
    {
        Vector2 corner = GetCorner(line);
        return (corner - line.from).magnitude + (line.to - corner).magnitude;
    }

    /// <summary>선 위의 점. t가 0이면 from, 1이면 to이다.</summary>
    public static Vector2 GetPoint(Line line, float t)
    {
        Vector2 corner = GetCorner(line);
        float first = (corner - line.from).magnitude, second = (line.to - corner).magnitude;
        float at = t * (first + second);
        return at < first ? Vector2.Lerp(line.from, corner, at / first) : Vector2.Lerp(corner, line.to, second > 0f ? (at - first) / second : 1f);
    }

    private bool IsSame(List<Line> newLines)
    {
        if (lines.Count != newLines.Count) return false;
        for (int i = 0; i < lines.Count; i++)
        {
            Line a = lines[i], b = newLines[i];
            if (a.progress != b.progress || a.color != b.color || a.from != b.from || a.to != b.to || a.growFromEnd != b.growFromEnd
                || a.isDotted != b.isDotted || a.spread != b.spread || a.oldColor != b.oldColor || a.spreadFromEnd != b.spreadFromEnd) return false;
        }
        return true;
    }

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();
        foreach (Line line in lines)
        {
            if (line.progress <= 0f) continue;
            AddGlow(helper, line);
            AddDots(helper, line);
        }
    }

    private void AddGlow(VertexHelper helper, Line line)
    {
        float start = line.growFromEnd ? 1f - line.progress : 0f, end = line.growFromEnd ? 1f : line.progress;
        float strength = glowStrength * (line.isDotted ? 0.35f : 1f);
        float turn = (GetCorner(line) - line.from).magnitude / GetLength(line);
        float change = line.spreadFromEnd ? 1f - line.spread : line.spread;

        // 꺾이는 곳과 색이 바뀌는 곳에서 나눠 그린다.
        float middle = Mathf.Min(turn, change), late = Mathf.Max(turn, change);
        AddPart(0f, middle);
        AddPart(middle, late);
        AddPart(late, 1f);

        void AddPart(float from, float to)
        {
            from = Mathf.Max(from, start);
            to = Mathf.Min(to, end);
            if (to - from < 0.001f) return;
            float center = (from + to) * 0.5f;
            bool isSpread = (line.spreadFromEnd ? 1f - center : center) <= line.spread;
            JunDots.Beam(helper, GetPoint(line, from), GetPoint(line, to), glowWidth, JunDots.Fade(isSpread ? line.color : line.oldColor, strength));
        }
    }

    private void AddDots(VertexHelper helper, Line line)
    {
        // 45도로 갈 때도 한 칸에 도트 하나씩 놓이도록 칸 수를 센다.
        Vector2 gap = line.to - line.from;
        int steps = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(Mathf.Abs(gap.x), Mathf.Abs(gap.y)) / pixelSize));
        Vector2 corner = GetCorner(line);
        float first = Mathf.Max(Mathf.Abs(corner.x - line.from.x), Mathf.Abs(corner.y - line.from.y)) / pixelSize;
        Vector2 half = Vector2.one * (thickness * pixelSize * 0.5f);
        for (int i = 0; i <= steps; i++)
        {
            if (line.isDotted && i % 6 >= 3) continue;
            float t = (float)i / steps;
            if ((line.growFromEnd ? 1f - t : t) > line.progress) continue;
            Vector2 place = i < first ? Vector2.Lerp(line.from, corner, i / first) : Vector2.Lerp(corner, line.to, (i - first) / Mathf.Max(0.001f, steps - first));
            Vector2 min = JunDots.Snap(place - half, pixelSize);
            bool isSpread = (line.spreadFromEnd ? 1f - t : t) <= line.spread;
            JunDots.Box(helper, min, min + half * 2f, isSpread ? line.color : line.oldColor);
        }
    }
}
