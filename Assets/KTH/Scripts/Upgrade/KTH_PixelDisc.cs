using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 증강 노드용 도트 모양을 만든다. 진화 노드는 원, 업그레이드 노드는 둥근 네모다. 크기마다 도트 수를 다르게 찍어서
/// 노드 크기가 달라도 도트 하나의 굵기는 모두 같다.
/// </summary>
public static class KTH_PixelDisc
{
    private static readonly Dictionary<(int diameter, bool square, bool ring), Sprite> cache =
        new Dictionary<(int diameter, bool square, bool ring), Sprite>();

    /// <summary>한 도트 굵기의 테두리.</summary>
    public static Sprite GetRing(int diameter, bool square) => GetOrCreate(diameter, square, true);

    /// <summary>명암과 곰팡이 얼룩이 있는 안쪽 면.</summary>
    public static Sprite GetFill(int diameter, bool square) => GetOrCreate(diameter, square, false);

    private static Sprite GetOrCreate(int diameter, bool square, bool ring)
    {
        if (cache.TryGetValue((diameter, square, ring), out Sprite cached) && cached != null) return cached;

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
                if (!IsInside(x, y, diameter, square)) continue;
                if (IsEdge(x, y, diameter, square) != ring) continue;
                byte value = ring ? (byte)255 : Shade(x, y, diameter);
                pixels[y * diameter + x] = new Color32(value, value, value, 255);
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);

        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, diameter, diameter), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        cache[(diameter, square, ring)] = sprite;
        return sprite;
    }

    /// <summary>해당 도트 칸이 모양 안에 들어가는지.</summary>
    public static bool IsInside(int x, int y, int diameter, bool square)
    {
        float radius = diameter * 0.5f;
        float dx = Mathf.Abs(x + 0.5f - radius) / radius, dy = Mathf.Abs(y + 0.5f - radius) / radius;
        float power = square ? 6f : 2f; // 지수가 클수록 네모에 가까워진다.
        return Mathf.Pow(dx, power) + Mathf.Pow(dy, power) <= 1f;
    }

    private static bool IsEdge(int x, int y, int diameter, bool square)
    {
        return !IsInside(x - 1, y, diameter, square) || !IsInside(x + 1, y, diameter, square)
            || !IsInside(x, y - 1, diameter, square) || !IsInside(x, y + 1, diameter, square);
    }

    // 왼쪽 위가 밝고 오른쪽 아래가 어두운 3단계 명암. 경계는 바둑판 무늬로 섞는다.
    private static byte Shade(int x, int y, int diameter)
    {
        float radius = diameter * 0.5f;
        float light = ((y + 0.5f - radius) - (x + 0.5f - radius)) / radius;
        if ((x + y) % 2 == 0) light += 0.18f;

        uint hash = (uint)(x * 73856093 ^ y * 19349663 ^ diameter * 83492791);
        hash = (hash ^ (hash >> 13)) * 1274126177u;
        bool spot = (hash >> 16) % 100 < 7;

        if (light < -0.55f || spot) return 150;
        return light > 0.7f ? (byte)255 : (byte)200;
    }
}
