using UnityEngine;

namespace JCY
{
    /// <summary>가루와 방울 파티클이 함께 쓰는 둥근 그림. 색은 파티클이 입힌다.</summary>
    public static class RoundParticle_JCY
    {
        private const int Size = 32;
        private const float EdgeSoftness = 3f; // 가장자리가 부드러워지는 폭(픽셀)

        private static Texture2D texture;

        /// <summary>둥근 파티클용 머티리얼을 새로 만든다. 다 쓰면 만든 쪽에서 Destroy한다.</summary>
        public static Material CreateMaterial()
        {
            if (texture == null) texture = CreateTexture();
            return new Material(Shader.Find("Sprites/Default")) { mainTexture = texture };
        }

        private static Texture2D CreateTexture()
        {
            var pixels = new Color32[Size * Size];
            float center = (Size - 1) * 0.5f;
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    float alpha = Mathf.Clamp01((center - distance) / EdgeSoftness);
                    pixels[y * Size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            var result = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
            {
                name = "RoundParticle_JCY",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            result.SetPixels32(pixels);
            result.Apply(true);
            return result;
        }
    }
}
