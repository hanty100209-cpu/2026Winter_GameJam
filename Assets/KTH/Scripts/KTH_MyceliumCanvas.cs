using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 균사가 그려지는 텍스처. 시작점과 추가점을 잇는 선분을 한 장의 마스크 텍스처에 덧그린다.
/// 마스크 값은 가지 단계(굵은 줄기 = 1, 잔가지일수록 작음)이고, 실제 색은 셰이더가 입힌다.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class KTH_MyceliumCanvas : MonoBehaviour
{
    [Header("캔버스 (월드 단위)")]
    [SerializeField] private Vector2 size = new Vector2(20f, 11f);
    [Tooltip("1유닛당 픽셀 수. 낮을수록 도트가 굵어진다.")]
    [SerializeField, Min(1)] private int pixelsPerUnit = 32;
    [SerializeField] private int sortingOrder = 10;
    [SerializeField, HideInInspector] private Shader shader;

    // 가지 단계별 마스크 값. KTH_Mycelium.shader의 색 구분 기준과 맞춘 값이다.
    private static readonly byte[] DepthValues = { 255, 170, 85 };

    private Texture2D texture;
    private Sprite sprite;
    private Material material;
    private byte[] pixels;
    private int width;
    private int height;
    private bool dirty;

    // 캔버스가 크면 매 프레임 통째로 올리는 것이 느리므로, 타일로 나눠 바뀐 곳만 올린다.
    private const int TileSize = 64;
    private const int MaxPartialTiles = 48; // 이보다 많이 바뀌면 통째로 올리는 편이 낫다
    private readonly List<int> dirtyTiles = new List<int>();
    private bool[] isTileDirty;
    private int tileColumns;
    private bool allDirty;
    private Texture2D tileTexture;

    private void Reset()
    {
        shader = Shader.Find("KTH/Mycelium");
    }

    private void Awake()
    {
        int maxSize = SystemInfo.maxTextureSize;
        width = Mathf.Clamp(Mathf.RoundToInt(size.x * pixelsPerUnit), 1, maxSize);
        height = Mathf.Clamp(Mathf.RoundToInt(size.y * pixelsPerUnit), 1, maxSize);
        size = new Vector2(width, height) / pixelsPerUnit;
        pixels = new byte[width * height];

        texture = new Texture2D(width, height, TextureFormat.R8, false, true)
        {
            name = "KTH_MyceliumMask",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        tileColumns = (width + TileSize - 1) / TileSize;
        isTileDirty = new bool[tileColumns * ((height + TileSize - 1) / TileSize)];
        if ((SystemInfo.copyTextureSupport & CopyTextureSupport.Basic) != 0)
        {
            tileTexture = new Texture2D(TileSize, TileSize, TextureFormat.R8, false, true) { name = "KTH_MyceliumTile" };
        }
        sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f),
            pixelsPerUnit, 0, SpriteMeshType.FullRect);
        material = new Material(shader != null ? shader : Shader.Find("KTH/Mycelium"));

        var spriteRenderer = GetComponent<SpriteRenderer>();
        spriteRenderer.sprite = sprite;
        spriteRenderer.sharedMaterial = material;
        spriteRenderer.sortingOrder = sortingOrder;

        Clear();
        Upload();
    }

    private void LateUpdate()
    {
        // 한 프레임에 선분을 아무리 많이 그려도 GPU 업로드는 한 번만 한다.
        if (dirty) Upload();
    }

    private void OnDestroy()
    {
        Destroy(sprite);
        Destroy(texture);
        Destroy(tileTexture);
        Destroy(material);
    }

    public void Clear()
    {
        System.Array.Clear(pixels, 0, pixels.Length);
        dirty = allDirty = true;
    }

    /// <summary>두 점을 잇는 선분을 덧그린다. depth 0이 줄기, 클수록 잔가지.</summary>
    public void DrawSegment(Vector2 from, Vector2 to, int depth, int thickness)
    {
        byte value = DepthValues[Mathf.Clamp(depth, 0, DepthValues.Length - 1)];
        Vector2Int a = WorldToPixel(from);
        Vector2Int b = WorldToPixel(to);

        // 브레젠험 직선
        int dx = Mathf.Abs(b.x - a.x), dy = -Mathf.Abs(b.y - a.y);
        int sx = a.x < b.x ? 1 : -1, sy = a.y < b.y ? 1 : -1;
        int error = dx + dy;
        while (true)
        {
            Stamp(a.x, a.y, thickness, value);
            if (a == b) break;
            int doubled = error * 2;
            if (doubled >= dy) { error += dy; a.x += sx; }
            if (doubled <= dx) { error += dx; a.y += sy; }
        }
    }

    /// <summary>둥근 점을 찍는다.</summary>
    public void DrawDot(Vector2 position, int diameter)
    {
        Vector2Int p = WorldToPixel(position);
        float center = (diameter - 1) * 0.5f;
        for (int y = 0; y < diameter; y++)
        {
            for (int x = 0; x < diameter; x++)
            {
                float dx = x - center, dy = y - center;
                if (dx * dx + dy * dy > diameter * diameter * 0.25f) continue;
                Stamp(p.x - diameter / 2 + x, p.y - diameter / 2 + y, 1, DepthValues[0]);
            }
        }
    }

    /// <summary>둥근 범위 안에 그려진 균사를 지운다.</summary>
    public void Erase(Vector2 position, float radius)
    {
        Vector2Int center = WorldToPixel(position);
        int reach = Mathf.CeilToInt(radius * pixelsPerUnit);
        float limit = radius * pixelsPerUnit * radius * pixelsPerUnit;
        for (int y = Mathf.Max(center.y - reach, 0); y <= Mathf.Min(center.y + reach, height - 1); y++)
        {
            for (int x = Mathf.Max(center.x - reach, 0); x <= Mathf.Min(center.x + reach, width - 1); x++)
            {
                int dx = x - center.x, dy = y - center.y;
                int index = y * width + x;
                if (dx * dx + dy * dy > limit || pixels[index] == 0) continue;
                pixels[index] = 0;
                MarkDirty(x, y);
            }
        }
    }

    /// <summary>from에서 to로 갈 때 캔버스 테두리에 닿는지 검사한다. 테두리도 벽으로 취급한다.</summary>
    public bool TryHitBorder(Vector2 from, Vector2 to, float margin, out Vector2 point, out Vector2 normal)
    {
        Vector2 center = transform.position;
        Vector2 half = size * 0.5f - Vector2.one * margin;
        Vector2 a = from - center, b = to - center;
        float nearest = float.MaxValue;
        normal = Vector2.zero;

        if (Mathf.Abs(b.x) > half.x)
        {
            float side = Mathf.Sign(b.x);
            nearest = CrossTime(a.x, b.x, side * half.x);
            normal = new Vector2(-side, 0f);
        }
        if (Mathf.Abs(b.y) > half.y)
        {
            float side = Mathf.Sign(b.y);
            float time = CrossTime(a.y, b.y, side * half.y);
            if (time < nearest)
            {
                nearest = time;
                normal = new Vector2(0f, -side);
            }
        }

        bool hit = nearest <= 1f;
        point = hit ? Vector2.Lerp(from, to, nearest) : to;
        return hit;
    }

    private static float CrossTime(float from, float to, float border)
    {
        float distance = to - from;
        return Mathf.Approximately(distance, 0f) ? 0f : Mathf.Clamp01((border - from) / distance);
    }

    private Vector2Int WorldToPixel(Vector2 world)
    {
        Vector2 local = world - (Vector2)transform.position + size * 0.5f;
        return Vector2Int.FloorToInt(local * pixelsPerUnit);
    }

    private void Stamp(int startX, int startY, int thickness, byte value)
    {
        int endX = Mathf.Min(startX + thickness, width);
        int endY = Mathf.Min(startY + thickness, height);
        for (int y = Mathf.Max(startY, 0); y < endY; y++)
        {
            for (int x = Mathf.Max(startX, 0); x < endX; x++)
            {
                int index = y * width + x;
                // 잔가지가 줄기 위를 지나가도 줄기 색이 지워지지 않게 큰 값을 남긴다.
                if (pixels[index] >= value) continue;
                pixels[index] = value;
                MarkDirty(x, y);
            }
        }
    }

    private void MarkDirty(int x, int y)
    {
        dirty = true;
        int tile = y / TileSize * tileColumns + x / TileSize;
        if (isTileDirty[tile]) return;
        isTileDirty[tile] = true;
        dirtyTiles.Add(tile);
    }

    private void Upload()
    {
        if (allDirty || tileTexture == null || dirtyTiles.Count > MaxPartialTiles)
        {
            texture.SetPixelData(pixels, 0);
            texture.Apply(false);
        }
        else
        {
            foreach (int tile in dirtyTiles) UploadTile(tile);
        }

        foreach (int tile in dirtyTiles) isTileDirty[tile] = false;
        dirtyTiles.Clear();
        dirty = allDirty = false;
    }

    /// <summary>타일 하나만 작은 텍스처에 담아 올린 뒤, GPU에서 제자리에 복사한다.</summary>
    private void UploadTile(int tile)
    {
        int startX = tile % tileColumns * TileSize;
        int startY = tile / tileColumns * TileSize;
        int tileWidth = Mathf.Min(TileSize, width - startX);
        int tileHeight = Mathf.Min(TileSize, height - startY);

        NativeArray<byte> data = tileTexture.GetRawTextureData<byte>();
        for (int y = 0; y < tileHeight; y++)
        {
            NativeArray<byte>.Copy(pixels, (startY + y) * width + startX, data, y * TileSize, tileWidth);
        }
        tileTexture.Apply(false);
        Graphics.CopyTexture(tileTexture, 0, 0, 0, 0, tileWidth, tileHeight, texture, 0, 0, startX, startY);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.7f, 0.9f, 0.6f, 0.6f);
        Gizmos.DrawWireCube(transform.position, size);
    }
}
