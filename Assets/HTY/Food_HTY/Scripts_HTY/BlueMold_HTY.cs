using UnityEngine;

namespace HTY.Food
{
    /// <summary>
    /// 푸른 곰팡이가 핀 음식에 붙는다. 이 음식이 들어간 요리는 맛있어져서 아무도 죽지 않는다.
    /// 음식이 새것으로 바뀌면 함께 사라진다.
    /// </summary>
    [RequireComponent(typeof(KTH_Food), typeof(SpriteRenderer))]
    public class BlueMold_HTY : MonoBehaviour
    {
        static readonly int MoldDarkId = Shader.PropertyToID("_MoldDark");
        static readonly int MoldLightId = Shader.PropertyToID("_MoldLight");
        static readonly Color Dark = new Color(0.10f, 0.20f, 0.46f);
        static readonly Color Light = new Color(0.55f, 0.82f, 1f);

        public static bool IsOn(KTH_Food food) => food.TryGetComponent(out BlueMold_HTY _);

        // KTH_Food는 있던 값을 유지한 채 감염 범위만 바꾸므로 색은 한 번만 넣으면 된다.
        void Awake()
        {
            var spriteRenderer = GetComponent<SpriteRenderer>();
            var block = new MaterialPropertyBlock();
            spriteRenderer.GetPropertyBlock(block);
            block.SetColor(MoldDarkId, Dark);
            block.SetColor(MoldLightId, Light);
            spriteRenderer.SetPropertyBlock(block);
        }
    }
}
