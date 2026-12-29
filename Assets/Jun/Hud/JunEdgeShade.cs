using UnityEngine;
using UnityEngine.UI;

/// <summary>노드 창의 위아래 가장자리를 어둡게 묻는다. 노드가 영양 숫자나 '다음 날로' 글자와 겹쳐 보이지 않게 한다.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class JunEdgeShade : MaskableGraphic
{
    [Tooltip("완전히 가리는 높이")]
    [SerializeField, Min(0f)] private float solid = 110f;
    [Tooltip("그 밖으로 옅어지는 높이")]
    [SerializeField, Min(0f)] private float fade = 70f;

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();
        Rect rect = rectTransform.rect;
        AddEdge(helper, rect, rect.yMax, -1f);
        AddEdge(helper, rect, rect.yMin, 1f);
    }

    private void AddEdge(VertexHelper helper, Rect rect, float edge, float inward)
    {
        Color clear = color;
        clear.a = 0f;
        int first = helper.currentVertCount;
        AddRow(edge, color);
        AddRow(edge + inward * solid, color);
        AddRow(edge + inward * (solid + fade), clear);
        for (int row = first; row < first + 4; row += 2)
        {
            helper.AddTriangle(row, row + 1, row + 3);
            helper.AddTriangle(row, row + 3, row + 2);
        }

        void AddRow(float y, Color rowColor)
        {
            helper.AddVert(new Vector3(rect.xMin, y), rowColor, Vector2.zero);
            helper.AddVert(new Vector3(rect.xMax, y), rowColor, Vector2.zero);
        }
    }
}
