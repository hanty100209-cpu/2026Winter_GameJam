using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Image나 Text를 CrtLight 머티리얼로 빛나게 한다. 글자나 그림 한 칸의 자리를 셰이더에 알려 준다.
/// 색은 Image나 Text의 Color를 따른다. 잘라 늘리는 그림(Sliced, Tiled)에는 맞지 않는다.
/// </summary>
public class JunCrtLight : BaseMeshEffect
{
    protected override void OnEnable()
    {
        base.OnEnable();
        Canvas canvas = GetComponentInParent<Canvas>(true);
        if (canvas != null)
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;
    }

    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive()) return;

        var quad = new UIVertex[4];
        for (int start = 0; start + 3 < mesh.currentVertCount; start += 4)
        {
            for (int i = 0; i < 4; i++) mesh.PopulateUIVertex(ref quad[i], start + i);

            Vector2 center = (quad[0].position + quad[2].position) * 0.5f;
            Vector2 uvMin = Vector2.Min(quad[0].uv0, quad[2].uv0);
            Vector2 uvMax = Vector2.Max(quad[0].uv0, quad[2].uv0);

            // 글자는 아틀라스에 돌아누워 있을 수 있어서, 가로세로로 1만큼 갈 때 UV가 얼마나 변하는지 직접 잰다.
            Vector2 first = quad[1].position - quad[0].position;
            Vector2 second = quad[2].position - quad[1].position;
            Vector2 firstUv = quad[1].uv0 - quad[0].uv0;
            Vector2 secondUv = quad[2].uv0 - quad[1].uv0;
            bool sideFirst = Mathf.Abs(first.x) > Mathf.Abs(first.y);
            float width = sideFirst ? first.x : second.x;
            float height = sideFirst ? second.y : first.y;
            if (Mathf.Approximately(width, 0f) || Mathf.Approximately(height, 0f)) continue;
            Vector2 perX = (sideFirst ? firstUv : secondUv) / width;
            Vector2 perY = (sideFirst ? secondUv : firstUv) / height;

            for (int i = 0; i < 4; i++)
            {
                Vector4 uv = quad[i].uv0;
                uv.z = Mathf.Sign(quad[i].position.x - center.x);
                uv.w = Mathf.Sign(quad[i].position.y - center.y);
                quad[i].uv0 = uv;
                quad[i].uv1 = new Vector4(uvMin.x, uvMin.y, uvMax.x, uvMax.y);
                quad[i].uv2 = new Vector4(perX.x, perX.y, perY.x, perY.y);
                mesh.SetUIVertex(quad[i], start + i);
            }
        }
    }
}
