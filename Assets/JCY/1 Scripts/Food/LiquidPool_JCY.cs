using System;
using UnityEngine;

namespace JCY
{
    /// <summary>
    /// 선반 위에 고인 액체 웅덩이 한 개. 균사와 같은 굵기의 도트로 그린다.
    /// 떨어진 방울이 쌓이면 옆으로 낮게 퍼지고, 선반 끝에 닿으면 아래로 넘쳐흐른다. 시간이 지나면 말라서 사라진다.
    /// FoodLeak_JCY가 만든다.
    /// </summary>
    public class LiquidPool_JCY : MonoBehaviour
    {
        private const int PixelsPerUnit = 32;  // 균사 캔버스의 도트 크기와 맞춘다.
        private const int SortingOrder = 1;    // 음식(0)보다 위, 균사(10)보다 아래.
        private const int MaxHeight = 8;       // 도트
        private const float Reach = 6f;        // 처음 떨어진 곳에서 좌우로 퍼질 수 있는 거리
        private const float FilmHeight = 2f;   // 이 두께(도트)까지 얇아지면 더 퍼지지 않는다
        private const float StepTime = 1f / 30f;
        private const float DripVolume = 4f;   // 이만큼 넘치면 방울 하나가 떨어진다

        private FoodLiquid_JCY liquid;
        private Collider2D shelf;
        private Texture2D texture;
        private Sprite sprite;
        private Color32[] pixels;
        private float[] heights;      // 세로줄마다 고인 높이(도트)
        private float[] flows;        // i번째 줄에서 i+1번째 줄로 가는 양
        private float[] driedHeights; // 마르기 시작할 때의 높이
        private Vector2 origin;       // 왼쪽 아래 구석의 월드 위치
        private bool leftOpen, rightOpen; // 선반이 끝나서 넘쳐흐를 수 있는지
        private float leftSpill, rightSpill;
        private float stepTimer;
        private float quietTime;      // 마지막 방울이 떨어진 뒤 지난 시간
        private float dried;          // 마른 정도 (0~1)

        /// <summary>선반 끝에서 한 방울이 넘쳤을 때 (액체, 위치, 바깥 방향 -1 또는 1).</summary>
        public event Action<FoodLiquid_JCY, Vector2, float> Spilled;

        public static LiquidPool_JCY Create(FoodLiquid_JCY liquid, Collider2D shelf, Vector2 point, float z, int layer, LayerMask wallLayers)
        {
            var poolObject = new GameObject($"LiquidPool_JCY ({liquid.FoodId})") { layer = layer };
            var pool = poolObject.AddComponent<LiquidPool_JCY>();
            pool.Init(liquid, shelf, point, z, wallLayers);
            return pool;
        }

        /// <summary>이 액체가 이 자리에 떨어지면 이 웅덩이에 합쳐지는지.</summary>
        public bool Accepts(FoodLiquid_JCY newLiquid, Collider2D newShelf, Vector2 point)
        {
            int column = GetColumn(point.x);
            return dried <= 0f && liquid == newLiquid && shelf == newShelf && column >= 0 && column < heights.Length;
        }

        /// <summary>떨어진 방울만큼 고인다. volume은 도트 수이다.</summary>
        public void Add(float x, float volume)
        {
            int column = Mathf.Clamp(GetColumn(x), 0, heights.Length - 1);
            heights[column] += volume;
            quietTime = 0f;
        }

        private void Init(FoodLiquid_JCY newLiquid, Collider2D newShelf, Vector2 point, float z, LayerMask wallLayers)
        {
            liquid = newLiquid;
            shelf = newShelf;
            float left = FindEnd(point, -1f, wallLayers, out leftOpen);
            float right = FindEnd(point, 1f, wallLayers, out rightOpen);

            // 도트가 균사와 어긋나 보이지 않게 격자에 맞춘다.
            origin = new Vector2(Mathf.Round(left * PixelsPerUnit) / PixelsPerUnit, point.y);
            int width = Mathf.Max(1, Mathf.RoundToInt((right - origin.x) * PixelsPerUnit));
            heights = new float[width];
            flows = new float[width];
            driedHeights = new float[width];
            pixels = new Color32[width * MaxHeight];

            texture = new Texture2D(width, MaxHeight, TextureFormat.RGBA32, false)
            {
                name = "LiquidPool_JCY",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            sprite = Sprite.Create(texture, new Rect(0, 0, width, MaxHeight), Vector2.zero, PixelsPerUnit, 0, SpriteMeshType.FullRect);
            transform.position = new Vector3(origin.x, origin.y, z);
            var spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprite;
            spriteRenderer.sortingOrder = SortingOrder;
            Redraw();
        }

        // 옆으로 어디까지 퍼질 수 있는지. 벽에 막히면 그 앞에 고이고, 선반이 끝나면 넘쳐흐른다.
        private float FindEnd(Vector2 point, float side, LayerMask wallLayers, out bool open)
        {
            open = false;
            Vector2 start = point + Vector2.up * 0.05f;
            float edge = side < 0f ? shelf.bounds.min.x : shelf.bounds.max.x;
            float distance = Mathf.Min(Reach, Mathf.Abs(edge - point.x));
            RaycastHit2D wall = Physics2D.Raycast(start, Vector2.right * side, distance + 0.05f, wallLayers);
            if (wall) return wall.point.x;

            open = distance < Reach;
            return point.x + side * distance;
        }

        private void Update()
        {
            quietTime += Time.deltaTime;
            if (quietTime > liquid.LingerTime || dried > 0f)
            {
                if (dried <= 0f) heights.CopyTo(driedHeights, 0);
                dried += Time.deltaTime / liquid.FadeTime;
                if (dried >= 1f)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            stepTimer += Mathf.Min(Time.deltaTime, 0.1f);
            if (stepTimer < StepTime) return;
            while (stepTimer >= StepTime)
            {
                stepTimer -= StepTime;
                if (dried <= 0f) Spread();
            }
            if (dried > 0f) Dry();
            Redraw();
        }

        private void OnDestroy()
        {
            Destroy(sprite);
            Destroy(texture);
        }

        private int GetColumn(float x) => Mathf.FloorToInt((x - origin.x) * PixelsPerUnit);

        // ---------- 퍼지기 ----------

        /// <summary>높은 곳에서 낮은 곳으로 흐른다. 얇은 막이 되면 표면 장력처럼 멈춘다.</summary>
        private void Spread()
        {
            int last = heights.Length - 1;
            for (int i = 0; i < last; i++)
            {
                float difference = heights[i] - heights[i + 1];
                float spare = Mathf.Max(0f, Mathf.Max(heights[i], heights[i + 1]) - FilmHeight);
                flows[i] = Mathf.Sign(difference) * Mathf.Min(Mathf.Abs(difference) * 0.25f, spare * 0.5f);
            }
            for (int i = 0; i < last; i++)
            {
                heights[i] -= flows[i];
                heights[i + 1] += flows[i];
            }
            if (leftOpen) Spill(0, -1f, ref leftSpill);
            if (rightOpen) Spill(last, 1f, ref rightSpill);
        }

        private void Spill(int column, float side, ref float spill)
        {
            float amount = Mathf.Max(0f, heights[column] - FilmHeight) * 0.5f;
            heights[column] -= amount;
            spill += amount;
            if (spill < DripVolume) return;
            spill -= DripVolume;
            float x = origin.x + (side < 0f ? 0f : (float)heights.Length / PixelsPerUnit);
            Spilled?.Invoke(liquid, new Vector2(x + side * 0.05f, origin.y), side);
        }

        /// <summary>줄마다 조금씩 다른 속도로 말라서 군데군데 끊어지며 사라진다.</summary>
        private void Dry()
        {
            for (int i = 0; i < heights.Length; i++)
            {
                float speed = Mathf.Lerp(1f, 1.8f, Mathf.PerlinNoise(origin.x * 7.3f + i * 0.13f, origin.y));
                heights[i] = Mathf.Max(0f, driedHeights[i] * (1f - dried * speed));
            }
        }

        // ---------- 그리기 ----------

        private int GetHeight(int column)
        {
            return column < 0 || column >= heights.Length ? 0 : Mathf.Clamp(Mathf.CeilToInt(heights[column] - 0.3f), 0, MaxHeight);
        }

        private void Redraw()
        {
            int width = heights.Length;
            float alpha = 1f - dried * dried;
            for (int x = 0; x < width; x++)
            {
                int height = GetHeight(x);
                // 양 끝은 한 단 낮춰서 둥글게 마무리한다.
                if (height > 1 && (GetHeight(x - 1) == 0 || GetHeight(x + 1) == 0)) height = 1;
                for (int y = 0; y < MaxHeight; y++)
                {
                    Color color = Color.clear;
                    if (y < height)
                    {
                        // 윗면은 군데군데 빛나고 바닥은 어두워서 도톰하게 고인 것처럼 보인다.
                        bool shine = y == height - 1 && Mathf.PerlinNoise(origin.x + x * 0.21f, 3.7f) > 0.5f;
                        color = shine ? liquid.Highlight : y == 0 && height > 1 ? liquid.Shade : liquid.Color;
                        color.a *= alpha;
                    }
                    pixels[y * width + x] = color;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }
    }
}
