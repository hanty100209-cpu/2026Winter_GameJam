using UnityEngine;
using UnityEngine.UI;

/// <summary>Image를 NodeCrt 머티리얼로 빛나게 한다. 빛이 번질 자리만큼 그림 둘레를 넓혀 준다.</summary>
public class JunNodeCrt : BaseMeshEffect
{
    [Tooltip("그림 밖으로 넓히는 도트 수")]
    [SerializeField, Range(0, 6)] private int border = 3;

    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive() || mesh.currentVertCount != 4 || graphic is not Image { sprite: not null } image) return;
        Vector2 dots = image.sprite.rect.size;
        Rect rect = graphic.rectTransform.rect;
        var vertex = new UIVertex();
        for (int i = 0; i < 4; i++)
        {
            mesh.PopulateUIVertex(ref vertex, i);
            var side = new Vector2(Mathf.Sign(vertex.position.x - rect.center.x), Mathf.Sign(vertex.position.y - rect.center.y));
            vertex.position += (Vector3)(side * (rect.size / dots * border));
            vertex.uv0 += (Vector4)(side * border / dots);
            mesh.SetUIVertex(vertex, i);
        }
    }
}
