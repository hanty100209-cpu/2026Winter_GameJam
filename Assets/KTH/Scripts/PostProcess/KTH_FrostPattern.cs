using UnityEngine;

/// <summary>
/// 화면 가장자리에서 안쪽으로 얼어 들어오는 성에 무늬를 만든다.
/// 구불구불한 줄기를 따라 끝이 뾰족한 얼음 날이 뭉쳐 자라고, 그 뒤에 서리가 옅게 깔린다.
/// R은 그 도트가 어는 차례(0이면 가장 먼저), G는 얼음의 밝기다.
/// </summary>
public static class KTH_FrostPattern
{
    // 길이는 모두 화면 세로를 1로 본 크기다.
    private const float StemSpacing = 0.032f;                   // 가장자리에서 줄기가 자라는 간격
    private const float StemMin = 0.05f, StemMax = 0.36f;
    private const float BladeMin = 0.04f, BladeMax = 0.13f;
    private const float BladeGap = 0.008f;                      // 줄기를 따라 날이 나는 간격
    private const float BladeWidth = 0.11f;                     // 날의 길이에 대한 굵기
    private const float CornerSharpness = 5f;                   // 작을수록 모서리의 서리가 더 깊다
    private const float HazeShine = 0.1f;

    private class Map
    {
        public int width, height;
        public float[] order, shine;
        private int seed;

        public float Next() => Hash(seed++, 7919);
        public float Range(float min, float max) => Mathf.Lerp(min, max, Next());
    }

    public static Color32[] Create(int width, int height)
    {
        var map = new Map { width = width, height = height, order = new float[width * height], shine = new float[width * height] };
        DrawHaze(map);
        DrawStems(map);

        var pixels = new Color32[width * height];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(ToByte(map.order[i]), ToByte(map.shine[i]), 0, 255);
        return pixels;
    }

    private static void DrawHaze(Map map)
    {
        float half = map.height * 0.5f;
        for (int y = 0; y < map.height; y++)
        {
            for (int x = 0; x < map.width; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f) / half;
                float edgeX = Mathf.Min(p.x, map.width / half - p.x);
                float edgeY = Mathf.Min(p.y, 2f - p.y);
                float edge = -Mathf.Log(Mathf.Exp(-CornerSharpness * edgeX) + Mathf.Exp(-CornerSharpness * edgeY)) / CornerSharpness;
                float rough = Noise(p * 4f) * 0.5f + Noise(p * 11f) * 0.3f + Noise(p * 29f) * 0.2f;

                int i = y * map.width + x;
                map.order[i] = edge * 2.6f + (rough - 0.3f) * 0.5f;
                map.shine[i] = HazeShine * (0.5f + rough);
            }
        }
    }

    private static void DrawStems(Map map)
    {
        float width = map.width, height = map.height;
        float perimeter = (width + height) * 2f;
        for (float at = 0f; at < perimeter; at += StemSpacing * height * map.Range(0.5f, 1.5f))
        {
            Vector2 start, inward;
            if (at < width) (start, inward) = (new Vector2(at, 0f), Vector2.up);
            else if (at < width * 2f) (start, inward) = (new Vector2(at - width, height - 1f), Vector2.down);
            else if (at < width * 2f + height) (start, inward) = (new Vector2(0f, at - width * 2f), Vector2.right);
            else (start, inward) = (new Vector2(width - 1f, at - width * 2f - height), Vector2.left);

            // 대부분은 짧고 몇 개만 길게 뻗는다. 가장자리와 나란히 눕는 것도 있어야 빈틈없이 찬다.
            float size = map.Next();
            DrawStem(map, start, Turn(inward, map.Range(-65f, 65f)), Mathf.Lerp(StemMin, StemMax, size * size) * height, inward);
        }
    }

    private static void DrawStem(Map map, Vector2 start, Vector2 direction, float length, Vector2 inward)
    {
        float gap = BladeGap * map.height;
        Vector2 p = start;
        int side = 1;
        float clump = 1f;
        for (float travelled = 0f; travelled < length; travelled += gap)
        {
            // 안쪽 끝으로 갈수록 날이 작아지고, 군데군데 크게 뭉친다.
            if (map.Next() < 0.25f) clump = map.Range(0.5f, 1.25f);
            float size = map.Range(BladeMin, BladeMax) * map.height * clump * (1f - 0.5f * travelled / length);
            float order = Mathf.Max(0f, Vector2.Dot(p - start, inward)) / (map.height * 0.5f);
            DrawBlade(map, p, Turn(direction, side * map.Range(14f, 48f)), size, order);
            if (map.Next() < 0.3f) DrawBlade(map, p, Turn(direction, map.Range(-14f, 14f)), size * 0.9f, order);

            side = map.Next() < 0.8f ? -side : side;
            direction = Turn(direction, map.Range(-9f, 9f));
            p += direction * gap;
        }
        DrawBlade(map, p, direction, BladeMin * 1.6f * map.height, Mathf.Max(0f, Vector2.Dot(p - start, inward)) / (map.height * 0.5f));
    }

    // 끝이 뾰족한 날 하나. 가운데 능선을 두고 한쪽은 밝고 한쪽은 어두워서 깎인 얼음처럼 보인다.
    private static void DrawBlade(Map map, Vector2 start, Vector2 direction, float length, float order)
    {
        var across = new Vector2(-direction.y, direction.x);
        float widest = Mathf.Max(0.8f, length * BladeWidth * 0.5f);
        float light = map.Range(0.75f, 1f);
        float lightSide = across.x + across.y > 0f ? 1f : -1f; // 빛은 늘 오른쪽 위에서 온다
        for (float along = 0f; along < length; along += 0.5f)
        {
            float t = along / length;
            float reach = widest * (t < 0.3f ? Mathf.Lerp(0.35f, 1f, t / 0.3f) : (1f - t) / 0.7f);
            for (float offset = -reach; offset <= reach; offset += 0.5f)
            {
                Vector2 p = start + direction * along + across * offset;
                int x = Mathf.RoundToInt(p.x), y = Mathf.RoundToInt(p.y);
                if (x < 0 || y < 0 || x >= map.width || y >= map.height) continue;

                // 능선에서 비스듬히 뻗는 잔결
                float grain = Mathf.Repeat(along - Mathf.Abs(offset) * 1.5f, 4f) < 1.5f ? 0.72f : 1f;
                float shine = Mathf.Abs(offset) < 0.5f ? 1f : (offset * lightSide > 0f ? 0.8f : 0.36f) * grain;

                int i = y * map.width + x;
                map.shine[i] = shine * light;
                map.order[i] = Mathf.Min(map.order[i], order + along / (map.height * 0.5f) * 0.6f);
            }
        }
    }

    private static Vector2 Turn(Vector2 v, float degrees)
    {
        float cos = Mathf.Cos(degrees * Mathf.Deg2Rad), sin = Mathf.Sin(degrees * Mathf.Deg2Rad);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
    }

    private static float Noise(Vector2 p)
    {
        int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y);
        float u = Mathf.SmoothStep(0f, 1f, p.x - x), v = Mathf.SmoothStep(0f, 1f, p.y - y);
        return Mathf.Lerp(Mathf.Lerp(Hash(x, y), Hash(x + 1, y), u), Mathf.Lerp(Hash(x, y + 1), Hash(x + 1, y + 1), u), v);
    }

    private static float Hash(int x, int y)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffff) / 65536f;
        }
    }

    private static byte ToByte(float value) => (byte)(Mathf.Clamp01(value) * 255f);
}
