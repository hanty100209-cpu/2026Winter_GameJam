using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace JCY
{
    /// <summary>
    /// 한 점에서 가지를 사방으로 터뜨린다. 포자와 음식 폭발이 함께 쓴다.
    /// 균사 캔버스에 직접 그리고 음식도 감염시키지만, KTH_MyceliumNetwork가 키우는 가지와는 따로 자란다.
    /// 터진 가지의 끝에는 마디가 생기며, 플레이어는 마디와 가지 중간을 모두 잡아당길 수 있다.
    /// 필요한 능력이 자동으로 붙여 주므로 씬에 없어도 된다.
    /// </summary>
    [RequireComponent(typeof(KTH_MyceliumNetwork))]
    public class BranchBurst_JCY : MonoBehaviour
    {
        private const int MaxDepth = 2;
        private const float WallGap = 0.05f;
        private const float CellSize = 0.5f; // 가지를 나눠 담는 칸의 크기 (유닛)
        private const int EdgeSearchSteps = 7;
        private const float MaxLean = 0.5f; // 음식에서 돋는 짧은 실이 바깥 방향에서 기울 수 있는 각도 (라디안)

        // 실이 돋는 깊이. 음식 가운데가 0, 겉이 1이다. 터지는 순간에는 음식이 부풀어 있으므로, 줄어든 뒤에도 떨어져 보이지 않게 안쪽으로 잡는다.
        private static readonly Vector2 RootDepth = new Vector2(0.45f, 0.8f);

        // 앞이 막히면 이 각도(라디안)만큼 비켜 본다.
        private static readonly float[] DetourAngles = { 0.5f, -0.5f, 1f, -1f };

        private class Tip
        {
            public Vector2 Position;
            public float Heading;
            public float Drift;
            public float Remaining;
            public float Budget;
            public float Delay;
            public int Depth;
            public float RushSpeed; // 0보다 크면 닿은 음식이 이 속도로 끝까지 썩는다
            public KTH_Food Food; // 지금 지나는 중인 음식 (연속 감염 방지)
        }

        [Tooltip("1초에 자라는 길이. 손으로 쏜 가지보다 빨라야 터지는 느낌이 난다.")]
        [SerializeField, Min(0.1f)] private float growSpeed = 9f;
        [Tooltip("가지마다 이 시간(초) 안에서 조금씩 어긋나게 튀어나온다.")]
        [SerializeField, Min(0f)] private float stagger = 0.22f;
        [SerializeField] private Vector2 stepLength = new Vector2(0.11f, 0.19f);
        [SerializeField, Range(0f, 1f)] private float wobble = 0.25f;
        [SerializeField, Range(0f, 1f)] private float twigChance = 0.17f;
        [Tooltip("벽으로 취급할 레이어. KTH_MyceliumSettings의 Wall Layers와 맞춘다.")]
        [SerializeField] private LayerMask wallLayers = 1 << 6;

        [Header("터진 자리에 몰리는 균사")]
        [Tooltip("긴 가지 하나마다 터진 자리 둘레에 돋는 짧은 실의 수. 0이면 긴 가지만 나온다.")]
        [SerializeField, Min(0)] private int coreThreadsPerBranch = 4;
        [Tooltip("짧은 실의 길이. 가장 긴 가지에 대한 비율이다. 최소, 최대.")]
        [SerializeField] private Vector2 coreLength = new Vector2(0.12f, 0.45f);

        private readonly List<Tip> tips = new List<Tip>();
        private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();
        private readonly HashSet<Vector2> nodePositions = new HashSet<Vector2>();
        private readonly Dictionary<Vector2Int, List<(Vector2 from, Vector2 to)>> branchCells = new Dictionary<Vector2Int, List<(Vector2 from, Vector2 to)>>(); // 칸마다 지나가는 가지
        private KTH_MyceliumNetwork network;
        private KTH_MyceliumCanvas canvas;

        /// <summary>터진 가지가 한 점 자랄 때마다 (이전 위치, 새 위치).</summary>
        public event Action<Vector2, Vector2> Grew;

        /// <summary>지금 터져 나가는 가지가 있는지.</summary>
        public bool IsGrowing => tips.Count > 0;

        /// <summary>터지며 생긴 마디인지.</summary>
        public bool IsBurstNode(Vector2 position) => nodePositions.Contains(position);

        /// <summary>
        /// center에서 가지 count개를 바깥으로 터뜨린다. source가 있으면 그 음식의 겉모양을 따라 돋는다.
        /// rushSpeed가 0보다 크면 가지에 감염된 음식이 그 속도(유닛/초)로 끝까지 썩는다.
        /// </summary>
        public void Burst(Vector2 center, int count, Vector2 lengthRange, KTH_Food source = null, float rushSpeed = 0f)
        {
            float turn = Mathf.PI * 2f / count;
            float firstHeading = Random.Range(0f, Mathf.PI * 2f);
            var headings = new float[count];
            for (int i = 0; i < count; i++)
            {
                float heading = headings[i] = firstHeading + turn * i + Random.Range(-0.25f, 0.25f);
                Vector2 start = FindRoot(center, heading, source, out float buried);
                if (source != null && IsBlocked(center, start)) continue;

                tips.Add(new Tip
                {
                    Position = start,
                    Heading = heading,
                    Remaining = buried + Random.Range(lengthRange.x, lengthRange.y),
                    Delay = Random.value * stagger,
                    RushSpeed = rushSpeed,
                    Food = source
                });
            }
            AddCore(center, count * coreThreadsPerBranch, lengthRange.y, headings, source, rushSpeed);
        }

        /// <summary>
        /// heading 방향으로 실이 돋을 자리. 음식의 실제 겉모양을 따르고 깊이도 저마다 달라서, 뿌리들이 둥근 테두리로 늘어서지 않는다.
        /// buried는 그 자리에서 음식 겉까지의 거리이다. 가지에 더해 주면 음식 밖으로 뻗는 길이가 그대로 유지된다.
        /// </summary>
        private static Vector2 FindRoot(Vector2 center, float heading, KTH_Food source, out float buried)
        {
            buried = 0f;
            if (source == null) return center;

            Vector2 direction = ToDirection(heading);
            float inside = 0f;
            float outside = source.Radius * 1.5f; // 네모난 음식의 모서리까지 닿는 거리
            for (int i = 0; i < EdgeSearchSteps; i++)
            {
                float middle = (inside + outside) * 0.5f;
                Vector2 point = center + direction * middle;
                if ((source.ClosestPoint(point) - point).sqrMagnitude < 1e-6f) inside = middle;
                else outside = middle;
            }
            float depth = inside * Random.Range(RootDepth.x, RootDepth.y);
            buried = inside - depth;
            return center + direction * depth;
        }

        /// <summary>
        /// 터진 자리에 짧고 가는 실을 빽빽하게 돋운다. 가운데일수록 촘촘하고, 끝에 마디는 생기지 않는다.
        /// 음식에서는 긴 가지의 밑동마다 다발로 몰려 돋는다. 고르게 돋으면 음식 둘레에 동그란 테가 생긴다.
        /// </summary>
        private void AddCore(Vector2 center, int count, float maxLength, float[] branchHeadings, KTH_Food source, float rushSpeed)
        {
            for (int i = 0; i < count; i++)
            {
                float heading = (i + Random.value) * Mathf.PI * 2f / count;
                float lean = 0f;
                if (source != null)
                {
                    float spread = Mathf.PI / branchHeadings.Length;
                    heading = branchHeadings[Random.Range(0, branchHeadings.Length)] + (Random.value - Random.value) * spread;
                    lean = Random.Range(-MaxLean, MaxLean);
                }
                Vector2 start = FindRoot(center, heading, source, out float buried);
                if (source != null && IsBlocked(center, start)) continue;

                tips.Add(new Tip
                {
                    Position = start,
                    Heading = heading + lean,
                    // 제곱해서 대부분은 짧고 몇 가닥만 길게 만든다.
                    Remaining = buried + maxLength * Mathf.Lerp(coreLength.x, coreLength.y, Random.value * Random.value),
                    Delay = Random.value * stagger * 0.5f, // 긴 가지보다 먼저 돋아 눈길을 모은다
                    Depth = 1,
                    RushSpeed = rushSpeed,
                    Food = source
                });
            }
        }

        /// <summary>잡아당길 수 있는 마디를 만든다. 다른 마디처럼 따로 그리지 않고, 여기서는 포자가 나오지 않는다.</summary>
        public void AddNode(Vector2 position)
        {
            nodePositions.Add(position);

            // 네트워크가 마디를 찾을 때 쓰는 목록에 함께 넣어야 잡아당길 수 있다.
            if (network.Nodes is List<KTH_MyceliumNode> nodes) nodes.Add(new KTH_MyceliumNode(position, 0f));
        }

        /// <summary>두 점을 가지로 잇는다.</summary>
        public void Connect(Vector2 from, Vector2 to) => Draw(from, to, 0, Thickness);

        /// <summary>
        /// 터진 가지 위에서 position에 가장 가까운 점을 찾는다. 플레이어가 잡을 때만 쓴다.
        /// 네트워크의 가지 목록에 넣으면 쥐, NPC, 포자의 반응까지 달라지므로 따로 찾는다.
        /// </summary>
        public bool TryFindBranchPoint(Vector2 position, float radius, out Vector2 point)
        {
            point = position;
            bool found = false;
            float best = radius * radius;
            Vector2Int min = ToCell(position - Vector2.one * radius);
            Vector2Int max = ToCell(position + Vector2.one * radius);
            for (int y = min.y; y <= max.y; y++)
            {
                for (int x = min.x; x <= max.x; x++)
                {
                    if (!branchCells.TryGetValue(new Vector2Int(x, y), out List<(Vector2 from, Vector2 to)> cell)) continue;
                    foreach ((Vector2 from, Vector2 to) in cell)
                    {
                        Vector2 line = to - from;
                        float t = Mathf.Clamp01(Vector2.Dot(position - from, line) / Mathf.Max(line.sqrMagnitude, 1e-6f));
                        Vector2 closest = from + line * t;
                        float distance = (closest - position).sqrMagnitude;
                        if (distance > best) continue;
                        best = distance;
                        point = closest;
                        found = true;
                    }
                }
            }
            return found;
        }

        private void Draw(Vector2 from, Vector2 to, int depth, int thickness)
        {
            canvas.DrawSegment(from, to, depth, thickness);

            Vector2Int min = ToCell(Vector2.Min(from, to));
            Vector2Int max = ToCell(Vector2.Max(from, to));
            for (int y = min.y; y <= max.y; y++)
            {
                for (int x = min.x; x <= max.x; x++)
                {
                    var key = new Vector2Int(x, y);
                    if (!branchCells.TryGetValue(key, out List<(Vector2 from, Vector2 to)> cell)) branchCells.Add(key, cell = new List<(Vector2 from, Vector2 to)>());
                    cell.Add((from, to));
                }
            }
        }

        // 화면에서 지워진 가지는 잡히지 않게 한다.
        private void OnErased(Vector2 center, float radius)
        {
            Vector2 reach = Vector2.one * (radius + CellSize); // 가운데가 범위 안인 가지가 걸친 칸을 모두 본다
            Vector2Int min = ToCell(center - reach);
            Vector2Int max = ToCell(center + reach);
            for (int y = min.y; y <= max.y; y++)
            {
                for (int x = min.x; x <= max.x; x++)
                {
                    if (!branchCells.TryGetValue(new Vector2Int(x, y), out List<(Vector2 from, Vector2 to)> cell)) continue;
                    cell.RemoveAll(branch => ((branch.from + branch.to) * 0.5f - center).sqrMagnitude <= radius * radius);
                }
            }
        }

        private void OnCleared() => branchCells.Clear();

        private static Vector2Int ToCell(Vector2 position) => Vector2Int.FloorToInt(position / CellSize);

        /// <summary>두 점 사이가 벽이나 캔버스 테두리로 막혀 있는지.</summary>
        public bool IsBlocked(Vector2 from, Vector2 to)
        {
            return canvas.TryHitBorder(from, to, WallGap, out _, out _) || Physics2D.Linecast(from, to, wallLayers);
        }

        private int Thickness => Mathf.Max(1, network.Stats.GetInt(KTH_MyceliumStat.Thickness, 2));

        private void Awake()
        {
            network = GetComponent<KTH_MyceliumNetwork>();
            canvas = GetComponentInChildren<KTH_MyceliumCanvas>();
            if (canvas == null) canvas = FindFirstObjectByType<KTH_MyceliumCanvas>();
            if (canvas == null) return;
            canvas.Cleared += OnCleared;
            canvas.Erased += OnErased;
        }

        private void OnDestroy()
        {
            if (canvas == null) return;
            canvas.Cleared -= OnCleared;
            canvas.Erased -= OnErased;
        }

        private void Update()
        {
            float deltaTime = Mathf.Min(Time.deltaTime, 0.1f);

            // 자라는 도중에 새 가지가 목록 뒤에 붙으므로 뒤에서부터 돈다.
            for (int i = tips.Count - 1; i >= 0; i--)
            {
                Tip tip = tips[i];
                tip.Delay -= deltaTime;
                if (tip.Delay > 0f) continue;

                tip.Budget += deltaTime * growSpeed;
                bool alive = true;
                while (alive && tip.Budget > 0f) alive = Step(tip);
                if (alive) continue;

                tips.RemoveAt(i);
                if (tip.Depth == 0) AddNode(tip.Position);
            }
        }

        /// <summary>한 점만큼 자란다. 더 자랄 수 없으면 false.</summary>
        private bool Step(Tip tip)
        {
            float step = Mathf.Min(Random.Range(stepLength.x, stepLength.y), tip.Remaining);
            tip.Drift = tip.Drift * 0.75f + Random.Range(-wobble, wobble);
            if (!TryFindNext(tip, step, out Vector2 next)) return false;

            Vector2 previous = tip.Position;
            InfectFood(tip, next);
            Draw(previous, next, tip.Depth, tip.Depth == 0 ? Thickness : 1);
            tip.Position = next;
            tip.Remaining -= step;
            tip.Budget -= step;
            Grew?.Invoke(previous, next);

            if (tip.Depth < MaxDepth && tip.Remaining > stepLength.y * 2f && Random.value < twigChance) AddTwig(tip);
            return tip.Remaining > 0.01f;
        }

        private bool TryFindNext(Tip tip, float step, out Vector2 next)
        {
            float heading = tip.Heading + tip.Drift;
            next = tip.Position + ToDirection(heading) * step;
            if (!IsBlocked(tip.Position, next)) return true;

            foreach (float angle in DetourAngles)
            {
                next = tip.Position + ToDirection(heading + angle) * step;
                if (IsBlocked(tip.Position, next)) continue;
                tip.Heading = heading + angle;
                tip.Drift = 0f;
                return true;
            }
            return false;
        }

        private void InfectFood(Tip tip, Vector2 next)
        {
            KTH_Food touching = null;
            Physics2D.Linecast(tip.Position, next, ContactFilter2D.noFilter, hits);
            foreach (RaycastHit2D hit in hits)
            {
                KTH_Food food = hit.collider.GetComponentInParent<KTH_Food>();
                if (food == null) continue;
                touching = food;
                if (food == tip.Food) continue;
                network.InfectFood(food, hit.point);
                // 달걀처럼 아직 막혀 있는 음식은 감염되지 않으므로 빨라지지도 않는다.
                if (tip.RushSpeed > 0f && food.IsInfected) food.Rush(tip.RushSpeed);
            }
            tip.Food = touching;
        }

        private void AddTwig(Tip tip)
        {
            float side = Random.value < 0.5f ? -1f : 1f;
            tips.Add(new Tip
            {
                Position = tip.Position,
                Heading = tip.Heading + tip.Drift + side * Random.Range(0.4f, 0.95f),
                Remaining = tip.Remaining * Random.Range(0.3f, 0.75f),
                Depth = tip.Depth + 1,
                RushSpeed = tip.RushSpeed,
                Food = tip.Food
            });
        }

        private static Vector2 ToDirection(float radians) => new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
    }
}
