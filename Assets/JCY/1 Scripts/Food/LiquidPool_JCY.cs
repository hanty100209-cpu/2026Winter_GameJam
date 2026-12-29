using System.Collections.Generic;
using UnityEngine;

namespace JCY
{
    /// <summary>
    /// 음식에서 새어 나온 액체 웅덩이 한 개. 균사와 같은 굵기의 도트로 그린다.
    /// 구멍에서 아래로 흘러내리며 번지고, 벽에 막히면 그 앞에 고인다. 시간이 지나면 구멍 쪽부터 곰팡이가 핀다.
    /// FoodLeak_JCY가 만든다.
    /// </summary>
    public class LiquidPool_JCY : MonoBehaviour
    {
        /// <summary>구멍 하나에서 흘러나오는 줄기. 갈 수 있는 도트 중 가장 흐르기 쉬운 곳부터 채운다.</summary>
        private class Stream
        {
            public readonly List<(float cost, int cell)> open = new List<(float, int)>(); // 최소 힙
            public readonly HashSet<int> visited = new HashSet<int>();
            public int volume;
            public int remaining;
            public float budget;
        }

        private const int PixelsPerUnit = 32;    // 균사 캔버스의 도트 크기와 맞춘다.
        private const int SortingOrder = 1;      // 음식(0)보다 위, 균사(10)보다 아래.
        private const float RedrawInterval = 1f / 15f;
        private const float SourBand = 0.3f;     // 곰팡이가 피기 전에 색이 먼저 변하는 폭
        private const float RotEnd = 1.35f;      // 모든 도트가 끝까지 썩는 진행도

        private static readonly Color MoldDark = new Color(0.18f, 0.28f, 0.22f);
        private static readonly Color MoldLight = new Color(0.66f, 0.80f, 0.58f);
        private static readonly Color MoldEdge = new Color(0.95f, 0.93f, 0.85f);

        private readonly List<Stream> streams = new List<Stream>();
        private readonly List<int> filledCells = new List<int>();
        private FoodLiquid_JCY liquid;
        private Collider2D foodCollider;
        private LayerMask wallLayers;
        private Texture2D texture;
        private Sprite sprite;
        private Color32[] pixels;
        private bool[] filled;
        private float[] rotOrder; // 도트마다 썩기 시작하는 진행도 (0~1)
        private Vector2 origin;   // 왼쪽 아래 구석의 월드 위치
        private Vector2 firstHole;
        private Vector2 noiseOffset;
        private int width;
        private int height;
        private float age;
        private float rot;
        private float redrawTimer;
        private bool dirty;

        /// <summary>지금 곰팡이가 번지는 중인지.</summary>
        public bool IsRotting => rot > 0f && rot < RotEnd;

        public static LiquidPool_JCY Create(KTH_Food food, FoodLiquid_JCY liquid, Vector2 hole, float reach, LayerMask wallLayers)
        {
            var poolObject = new GameObject($"LiquidPool_JCY ({food.FoodId})") { layer = food.gameObject.layer };
            var pool = poolObject.AddComponent<LiquidPool_JCY>();
            pool.Init(food, liquid, hole, reach, wallLayers);
            return pool;
        }

        /// <summary>hole에서 액체가 흘러나오기 시작한다. area는 새로 젖는 넓이(제곱유닛)이다.</summary>
        public void Pour(Vector2 hole, float area)
        {
            int cell = WorldToCell(hole);
            if (cell < 0) return;
            var stream = new Stream { volume = Mathf.Max(1, Mathf.RoundToInt(area * PixelsPerUnit * PixelsPerUnit)) };
            stream.remaining = stream.volume;
            Push(stream.open, 0f, cell);
            streams.Add(stream);
        }

        /// <summary>튄 방울이 떨어진 자리에 둥근 얼룩을 남긴다.</summary>
        public void Splat(Vector2 position, float radius)
        {
            Vector2 center = (position - origin) * PixelsPerUnit;
            float size = radius * PixelsPerUnit;
            int reach = Mathf.CeilToInt(size);
            int centerX = Mathf.FloorToInt(center.x), centerY = Mathf.FloorToInt(center.y);
            for (int y = centerY - reach; y <= centerY + reach; y++)
            {
                for (int x = centerX - reach; x <= centerX + reach; x++)
                {
                    if (x < 0 || y < 0 || x >= width || y >= height) continue;
                    if ((new Vector2(x + 0.5f, y + 0.5f) - center).sqrMagnitude > size * size) continue;
                    int cell = y * width + x;
                    if (!filled[cell] && !IsWall(cell)) Fill(cell);
                }
            }
        }

        /// <summary>젖은 곳 중 아무 데나 한 점.</summary>
        public Vector2 GetRandomPoint() => filledCells.Count > 0 ? CellToWorld(filledCells[Random.Range(0, filledCells.Count)]) : firstHole;

        private void Init(KTH_Food food, FoodLiquid_JCY newLiquid, Vector2 hole, float reach, LayerMask walls)
        {
            liquid = newLiquid;
            foodCollider = food.GetComponentInChildren<Collider2D>();
            wallLayers = walls;
            firstHole = hole;
            noiseOffset = new Vector2(Random.Range(0f, 500f), Random.Range(0f, 500f));

            Bounds bounds = foodCollider != null ? foodCollider.bounds : new Bounds(food.transform.position, Vector3.one);
            bounds.Expand(reach * 2f);
            // 도트가 균사와 어긋나 보이지 않게 격자에 맞춘다.
            origin = new Vector2(Mathf.Floor(bounds.min.x * PixelsPerUnit), Mathf.Floor(bounds.min.y * PixelsPerUnit)) / PixelsPerUnit;
            width = Mathf.CeilToInt(bounds.size.x * PixelsPerUnit);
            height = Mathf.CeilToInt(bounds.size.y * PixelsPerUnit);
            pixels = new Color32[width * height];
            filled = new bool[width * height];
            rotOrder = new float[width * height];

            texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "LiquidPool_JCY",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            sprite = Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.zero, PixelsPerUnit, 0, SpriteMeshType.FullRect);
            transform.position = new Vector3(origin.x, origin.y, food.transform.position.z);
            var spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprite;
            spriteRenderer.sortingOrder = SortingOrder;
            Redraw();
        }

        private void Update()
        {
            for (int i = streams.Count - 1; i >= 0; i--)
            {
                if (!Flow(streams[i])) streams.RemoveAt(i);
            }

            age += Time.deltaTime;
            if (age > liquid.RotDelay && rot < RotEnd)
            {
                rot = Mathf.Min(RotEnd, rot + RotEnd * Time.deltaTime / liquid.RotDuration);
                dirty = true;
            }

            redrawTimer -= Time.deltaTime;
            if (dirty && redrawTimer <= 0f) Redraw();
        }

        private void OnDestroy()
        {
            Destroy(sprite);
            Destroy(texture);
        }

        // ---------- 흐르기 ----------

        /// <summary>한 프레임만큼 흐른다. 처음에는 콸콸, 갈수록 졸졸 나온다. 다 나왔으면 false.</summary>
        private bool Flow(Stream stream)
        {
            float speed = Mathf.Lerp(0.15f, 1f, (float)stream.remaining / stream.volume);
            stream.budget += liquid.FlowSpeed * PixelsPerUnit * PixelsPerUnit * speed * Time.deltaTime;

            while (stream.budget >= 1f && stream.remaining > 0)
            {
                if (stream.open.Count == 0) return false;
                (float cost, int cell) = Pop(stream.open);
                if (!stream.visited.Add(cell)) continue;

                if (!filled[cell])
                {
                    Fill(cell);
                    stream.remaining--;
                    stream.budget -= 1f;
                }
                PushNeighbours(stream, cell, cost);
            }
            return stream.remaining > 0;
        }

        private void PushNeighbours(Stream stream, int cell, float cost)
        {
            int x = cell % width, y = cell / width;
            // 음식 겉면에서는 가는 줄기로 흘러내리고, 바닥에 닿으면 넓게 퍼진다.
            bool onFood = foodCollider != null && foodCollider.OverlapPoint(CellToWorld(cell));
            float side = onFood ? 5f : 1f;
            float up = onFood ? 10f : 2f;

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nextX = x + dx, nextY = y + dy;
                    if ((dx == 0 && dy == 0) || nextX < 0 || nextY < 0 || nextX >= width || nextY >= height) continue;
                    int next = nextY * width + nextX;
                    if (stream.visited.Contains(next) || IsWall(next)) continue;

                    float vertical = dy < 0 ? 0.45f : dy > 0 ? up : 0f;
                    float step = Mathf.Sqrt(dx * dx * side * side + vertical * vertical);
                    Push(stream.open, cost + step * Mathf.Lerp(0.4f, 1.6f, Noise(nextX, nextY, 0.11f)), next);
                }
            }
        }

        private void Fill(int cell)
        {
            filled[cell] = true;
            filledCells.Add(cell);
            float distance = Mathf.Clamp01(Vector2.Distance(CellToWorld(cell), firstHole) / 3f);
            rotOrder[cell] = distance * 0.55f + Noise(cell % width, cell / width, 0.16f) * 0.45f;
            dirty = true;
        }

        private bool IsWall(int cell) => Physics2D.OverlapPoint(CellToWorld(cell), wallLayers) != null;

        private Vector2 CellToWorld(int cell) => origin + new Vector2(cell % width + 0.5f, cell / width + 0.5f) / PixelsPerUnit;

        private int WorldToCell(Vector2 position)
        {
            int x = Mathf.FloorToInt((position.x - origin.x) * PixelsPerUnit);
            int y = Mathf.FloorToInt((position.y - origin.y) * PixelsPerUnit);
            return x < 0 || y < 0 || x >= width || y >= height ? -1 : y * width + x;
        }

        // ---------- 그리기 ----------

        private void Redraw()
        {
            dirty = false;
            redrawTimer = RedrawInterval;
            foreach (int cell in filledCells) pixels[cell] = GetColor(cell % width, cell / width, cell);
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        private Color GetColor(int x, int y, int cell)
        {
            // 위쪽 가장자리는 빛나고 아래쪽 가장자리는 어두워서 도톰하게 고인 것처럼 보인다.
            bool bottom = !IsFilled(x, y - 1) || !IsFilled(x + 1, y);
            bool shine = !bottom && IsFilled(x, y + 1) && !IsFilled(x, y + 2);
            float shade = bottom ? 1f : 0f;

            Color color = shine ? liquid.Highlight : Color.Lerp(liquid.Color, liquid.Shade, shade);
            float grain = Hash(x, y);
            float progress = rot - rotOrder[cell];
            if (rot <= 0f || progress <= -SourBand) return color;

            // 상한 색으로 먼저 변하고, 그 위에 곰팡이가 얼룩덜룩 핀다.
            float sour = Mathf.Clamp01((progress + SourBand) / SourBand);
            if (sour > grain) color = Color.Lerp(liquid.Sour, liquid.Sour * 0.72f, shade);
            color.a = 1f;
            if (progress <= 0f) return color;

            float patch = Noise(x + 900, y, 0.2f) * 0.8f + grain * 0.2f;
            if (patch < 0.42f) return color;
            if (patch < 0.46f || progress < 0.03f) return MoldEdge;
            float tone = Mathf.Floor(Mathf.Clamp01(Noise(x, y + 900, 0.35f) * 0.7f + grain * 0.4f - shade * 0.4f) * 4f) / 3f;
            return Color.Lerp(MoldDark, MoldLight, tone);
        }

        private bool IsFilled(int x, int y) => x >= 0 && y >= 0 && x < width && y < height && filled[y * width + x];

        private float Noise(int x, int y, float frequency)
        {
            return Mathf.Clamp01(Mathf.PerlinNoise(noiseOffset.x + x * frequency, noiseOffset.y + y * frequency));
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint hash = (uint)(x * 374761393 + y * 668265263);
                hash = (hash ^ (hash >> 13)) * 1274126177u;
                return ((hash ^ (hash >> 16)) & 0xffff) / 65536f;
            }
        }

        // ---------- 최소 힙 ----------

        private static void Push(List<(float cost, int cell)> heap, float cost, int cell)
        {
            heap.Add((cost, cell));
            int child = heap.Count - 1;
            while (child > 0)
            {
                int parent = (child - 1) / 2;
                if (heap[parent].cost <= heap[child].cost) break;
                (heap[parent], heap[child]) = (heap[child], heap[parent]);
                child = parent;
            }
        }

        private static (float cost, int cell) Pop(List<(float cost, int cell)> heap)
        {
            (float cost, int cell) top = heap[0];
            int last = heap.Count - 1;
            heap[0] = heap[last];
            heap.RemoveAt(last);

            int parent = 0;
            while (true)
            {
                int child = parent * 2 + 1;
                if (child >= last) break;
                if (child + 1 < last && heap[child + 1].cost < heap[child].cost) child++;
                if (heap[parent].cost <= heap[child].cost) break;
                (heap[parent], heap[child]) = (heap[child], heap[parent]);
                parent = child;
            }
            return top;
        }
    }
}
