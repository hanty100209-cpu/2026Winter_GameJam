using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 증강 노드용 동그란 포자 모양을 만든다. 크기마다 도트 수를 다르게 찍어서 노드 크기가 달라도 도트 하나의 굵기는 모두 같다.
/// </summary>
public static class KTH_PixelDisc
{
    private const float RingWidth = 2f; // 테두리 굵기 (도트)

    private static readonly Dictionary<(int diameter, bool ring), Sprite> cache = new Dictionary<(int diameter, bool ring), Sprite>();

    /// <summary>바깥이 밝고 안쪽이 어두운 두 겹 테두리.</summary>
    public static Sprite GetRing(int diameter) => GetOrCreate(diameter, true);

    /// <summary>명암과 얼룩이 있는 안쪽 면.</summary>
    public static Sprite GetFill(int diameter) => GetOrCreate(diameter, false);

    private static Sprite GetOrCreate(int diameter, bool ring)
    {
        if (cache.TryGetValue((diameter, ring), out Sprite cached) && cached != null) return cached;

        var texture = new Texture2D(diameter, diameter, TextureFormat.RGBA32, false)
        {
            name = $"KTH_PixelDisc_{diameter}",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[diameter * diameter];
        for (int y = 0; y < diameter; y++)
        {
            for (int x = 0; x < diameter; x++)
            {
                if (!IsInside(x, y, diameter)) continue;
                float depth = diameter * 0.5f - Distance(x, y, diameter); // 가장자리에서 들어온 거리
                bool isRing = depth < RingWidth;
                if (isRing != ring) continue;
                byte value = !ring ? Shade(x, y, diameter) : depth < 1f ? (byte)255 : (byte)140;
                pixels[y * diameter + x] = new Color32(value, value, value, 255);
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);

        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, diameter, diameter), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        cache[(diameter, ring)] = sprite;
        return sprite;
    }

    /// <summary>해당 도트 칸이 모양 안에 들어가는지.</summary>
    public static bool IsInside(int x, int y, int diameter) => Distance(x, y, diameter) <= diameter * 0.5f;

    private static float Distance(int x, int y, int diameter) => new Vector2(x + 0.5f - diameter * 0.5f, y + 0.5f - diameter * 0.5f).magnitude;

    // 가장자리로 갈수록 밝아지는 막. 경계는 바둑판 무늬로 섞는다.
    private static byte Shade(int x, int y, int diameter)
    {
        float edge = Distance(x, y, diameter) / (diameter * 0.5f);
        if ((x + y) % 2 == 0) edge += 0.07f;

        uint hash = (uint)(x * 73856093 ^ y * 19349663 ^ diameter * 83492791);
        hash = (hash ^ (hash >> 13)) * 1274126177u;
        if ((hash >> 16) % 100 < 4) return 245;
        return edge > 0.86f ? (byte)255 : edge > 0.7f ? (byte)200 : (byte)155;
    }
}
