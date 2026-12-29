using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>이어진 균사를 따라 흘러가는 포자.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class JunLineFlow : MaskableGraphic
{
    [Tooltip("1초에 흘러가는 거리")]
    [SerializeField, Min(0f)] private float speed = 70f;
    [Tooltip("포자 사이의 거리")]
    [SerializeField, Min(20f)] private float spacing = 130f;

    private List<KTH_AugmentLines.Line> lines;
    private float dot = 4f;

    public void SetLines(List<KTH_AugmentLines.Line> newLines, float dotSize)
    {
        lines = newLines;
        dot = dotSize;
    }

    private void Update()
    {
        if (lines != null) SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();
        if (lines == null) return;
        for (int i = 0; i < lines.Count; i++)
        {
            KTH_AugmentLines.Line line = lines[i];
            if (line.isDotted || line.progress < 1f || line.spread < 1f) continue;
            float length = KTH_AugmentLines.GetLength(line);
            Color color = Color.Lerp(line.color, Color.white, 0.5f);
            for (float at = Mathf.Repeat(Time.unscaledTime * speed + i * 47f, spacing); at < length; at += spacing)
            {
                Vector2 place = KTH_AugmentLines.GetPoint(line, at / length);
                JunDots.Light(helper, place, dot * 6f, JunDots.Fade(line.color, 0.6f));
                JunDots.Spore(helper, place, 3, dot, color);
            }
        }
    }
}
