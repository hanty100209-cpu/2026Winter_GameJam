using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// 균사의 성장과 충돌을 담당한다.
/// - 음식: 닿은 지점을 감염시키고 계속 자란다.
/// - 벽: 온 방향과 부딪친 방향을 뺀 나머지 중 무작위 방향으로 꺾인다. 꺾임 능력이 없으면 멈춘다.
/// - 줄기 끝: 마디가 생기고, 마디의 확률에 따라 앞으로 더 뻗는다.
/// - 싹틔움: 줄기가 끝날 때 확률로 짧은 줄기가 하나 더 자란다.
/// - 자동 성장: 줄기의 맨 끝이 벽에 막힐 때까지 천천히 계속 자란다.
/// 수치 강화는 Stats에 업그레이드를 적용하고, 새 기능은 아래 이벤트에 연결해서 붙인다.
/// </summary>
public class KTH_MyceliumNetwork : MonoBehaviour
{
    /// <summary>지금 자라고 있는 균사 끝.</summary>
    private class Tip
    {
        public Vector2 position;
        public float heading;   // 기본 진행 방향 (라디안)
        public float drift;     // 구불거림 (라디안)
        public float remaining; // 남은 길이
        public float budget;    // 이번 프레임에 자랄 수 있는 길이
        public int depth;       // 0 = 줄기, 1 이상 = 곁가지
        public int generation;  // 자동으로 이어 자란 횟수
        public int bounces;
        public bool isSprout;
        public KTH_Food food;   // 지금 지나는 중인 음식 (연속 감염 방지)
    }

    private struct Segment
    {
        public Vector2 from;
        public Vector2 to;
    }

    [SerializeField] private KTH_MyceliumCanvas canvas;
    [Tooltip("균사가 시작되는 위치들. 비어 있으면 이 오브젝트의 위치에서 시작한다.")]
    [SerializeField] private Transform[] startPoints;

    [Tooltip("성장과 충돌 수치")]
    [SerializeField] private KTH_MyceliumSettings settings;
    [Tooltip("시작할 때 한 단계씩 적용할 업그레이드. 같은 것을 여러 번 넣으면 그만큼 레벨이 오른다")]
    [SerializeField] private KTH_MyceliumUpgrade[] startingUpgrades;

    private const int RedirectAttempts = 24;
    private const float AutoGrowStep = 0.06f;
    private const float SproutAngle = 50f;       // 열린 곳에서 싹이 벌어지는 각도
    private const float StuckSproutAngle = 120f; // 벽에 막힌 끝에서는 옆으로도 나올 수 있게 넓힌다

    private readonly List<KTH_MyceliumNode> nodes = new List<KTH_MyceliumNode>();
    private readonly List<Segment> segments = new List<Segment>();
    private readonly List<Tip> tips = new List<Tip>();
    private readonly List<Tip> stemEnds = new List<Tip>(); // 다 자라서 멈춘 줄기 끝. 자동 성장이 이어서 키운다.
    private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();

    /// <summary>마디가 새로 생겼을 때.</summary>
    public event Action<KTH_MyceliumNode> NodeCreated;

    /// <summary>균사가 음식에 닿았을 때 (음식, 닿은 위치).</summary>
    public event Action<KTH_Food, Vector2> FoodTouched;

    /// <summary>균사가 벽이나 캔버스 테두리에 부딪쳤을 때 (위치, 벽면의 바깥 방향).</summary>
    public event Action<Vector2, Vector2> WallHit;

    /// <summary>싹이 텄을 때 (위치).</summary>
    public event Action<Vector2> Sprouted;

    /// <summary>싹이 한 점 자랄 때마다 (자란 끝의 위치).</summary>
    public event Action<Vector2> SproutGrew;

    /// <summary>업그레이드가 반영된 능력치.</summary>
    public KTH_MyceliumStats Stats { get; } = new KTH_MyceliumStats();
    public KTH_MyceliumSettings Settings => settings;
    public IReadOnlyList<KTH_MyceliumNode> Nodes => nodes;
    public bool IsGrowing => tips.Count > 0;

    private void Reset()
    {
        canvas = GetComponentInChildren<KTH_MyceliumCanvas>();
    }

    private void Awake()
    {
        if (settings != null)
        {
            ApplyStartingUpgrades();
            return;
        }
        Debug.LogError($"{name}: KTH_MyceliumSettings가 비어 있습니다. 메뉴 KTH > 매니저와 설정 연결하기를 실행하세요.", this);
        enabled = false;
    }

    private void ApplyStartingUpgrades()
    {
        if (startingUpgrades == null) return;
        foreach (KTH_MyceliumUpgrade upgrade in startingUpgrades)
        {
            if (upgrade != null) Stats.TryApply(upgrade);
        }
    }

    private void Start()
    {
        if (startPoints == null || startPoints.Length == 0)
        {
            AddStartNode(transform.position);
            return;
        }
        foreach (Transform point in startPoints)
        {
            if (point != null) AddStartNode(point.position);
        }
    }

    private void Update()
    {
        GrowStems();
        GrowStemEnds();
    }

    private void GrowStems()
    {
        float growth = Mathf.Min(Time.deltaTime, 0.1f) * Stats.Get(KTH_MyceliumStat.GrowSpeed, settings.GrowSpeed);
        for (int i = tips.Count - 1; i >= 0; i--)
        {
            Tip tip = tips[i];
            tip.budget += growth;

            bool alive = true;
            while (alive && tip.budget > 0f) alive = Step(tip);
            if (alive) continue;

            tips.RemoveAt(i);
            if (tip.depth == 0) FinishStem(tip);
        }
    }

    /// <summary>자동 성장 능력이 있으면 멈춘 줄기 끝을 천천히 키운다.</summary>
    private void GrowStemEnds()
    {
        float growth = Mathf.Min(Time.deltaTime, 0.1f) * Stats.Get(KTH_MyceliumStat.AutoGrowSpeed, 0f);
        if (growth <= 0f) return;

        for (int i = stemEnds.Count - 1; i >= 0; i--)
        {
            Tip end = stemEnds[i];
            end.budget += growth;

            bool alive = true;
            while (alive && end.budget >= AutoGrowStep) alive = Advance(end, AutoGrowStep, false);
            if (alive) continue;

            stemEnds.RemoveAt(i);
            AddNode(end.position, end.generation);
        }
    }

    /// <summary>해당 위치에서 균사를 발사한다. 마디가 아닌 가지 중간이면 마디를 새로 만든다.</summary>
    public void Shoot(Vector2 origin, Vector2 direction, float length)
    {
        if (length <= 0f || direction == Vector2.zero) return;
        if (!nodes.Exists(node => node.Position == origin)) AddNode(origin, 0);
        stemEnds.RemoveAll(end => end.position == origin); // 여기서 이어 쏘면 더는 끝이 아니다.
        AddTip(origin, Mathf.Atan2(direction.y, direction.x), length, 0, 0, null);
    }

    /// <summary>주어진 위치에서 가장 가까운 마디를 찾고, 없으면 가지 위의 점을 찾는다.</summary>
    public bool TryFindGrabPoint(Vector2 position, float radius, out Vector2 grabPoint)
    {
        grabPoint = position;
        bool found = false;
        float best = radius * radius;

        foreach (KTH_MyceliumNode node in nodes)
        {
            float distance = (node.Position - position).sqrMagnitude;
            if (distance > best) continue;
            best = distance;
            grabPoint = node.Position;
            found = true;
        }
        if (found) return true;

        foreach (Segment segment in segments)
        {
            Vector2 line = segment.to - segment.from;
            float t = Mathf.Clamp01(Vector2.Dot(position - segment.from, line) / Mathf.Max(line.sqrMagnitude, 1e-6f));
            Vector2 closest = segment.from + line * t;
            float distance = (closest - position).sqrMagnitude;
            if (distance > best) continue;
            best = distance;
            grabPoint = closest;
            found = true;
        }
        return found;
    }

    /// <summary>한 점만큼 자란다. 더 자랄 수 없으면 false.</summary>
    private bool Step(Tip tip)
    {
        float length = Mathf.Min(Random.Range(settings.StepLength.x, settings.StepLength.y), tip.remaining);
        bool canGrow = Advance(tip, length, true);
        if (tip.isSprout) SproutGrew?.Invoke(tip.position);
        return canGrow && tip.remaining > 0.01f;
    }

    /// <summary>length만큼 나아가며 선을 긋는다. 벽에 막혀 더 갈 수 없으면 false.</summary>
    private bool Advance(Tip tip, float length, bool canBranch)
    {
        tip.drift = tip.drift * 0.75f + Random.Range(-settings.Wobble, settings.Wobble);
        Vector2 direction = ToDirection(tip.heading + tip.drift);

        bool hitWall = Cast(tip, direction, length, out Vector2 next, out Vector2 normal);
        float moved = Vector2.Distance(tip.position, next);

        AddSegment(tip.position, next, tip.depth);
        tip.position = next;
        tip.remaining -= moved;
        tip.budget -= moved;

        if (hitWall)
        {
            WallHit?.Invoke(next, normal);
            if (++tip.bounces > Stats.GetInt(KTH_MyceliumStat.Bounces, 0)) return false;
            if (!TryRedirect(next, direction, normal, out float newHeading)) return false;
            tip.heading = newHeading;
            tip.remaining *= settings.BounceLengthScale;
            tip.drift = 0f;
        }
        else if (canBranch)
        {
            TryBranch(tip);
        }
        return true;
    }

    /// <summary>진행 경로를 검사하며 음식은 감염시키고, 벽을 만나면 그 앞에서 멈춘다.</summary>
    private bool Cast(Tip tip, Vector2 direction, float length, out Vector2 end, out Vector2 normal)
    {
        bool blocked = FindWall(tip.position, direction, length, out end, out normal);
        float reach = Vector2.Distance(tip.position, end);

        KTH_Food touching = null;
        Physics2D.Raycast(tip.position, direction, ContactFilter2D.noFilter, hits, reach);
        foreach (RaycastHit2D hit in hits)
        {
            KTH_Food food = hit.collider.GetComponentInParent<KTH_Food>();
            if (food == null) continue;
            touching = food;
            if (food == tip.food) continue;
            food.Infect(hit.point, Stats.Get(KTH_MyceliumStat.InfectionRange, 1f));
            FoodTouched?.Invoke(food, hit.point);
        }
        tip.food = touching;
        return blocked;
    }

    private bool FindWall(Vector2 origin, Vector2 direction, float length, out Vector2 end, out Vector2 normal)
    {
        bool blocked = canvas.TryHitBorder(origin, origin + direction * length, settings.WallGap, out end, out normal);

        RaycastHit2D hit = Physics2D.Raycast(origin, direction, length + settings.WallGap, settings.WallLayers);
        if (!hit) return blocked;

        float distance = Mathf.Max(0f, hit.distance - settings.WallGap);
        if (distance <= Vector2.Distance(origin, end))
        {
            end = origin + direction * distance;
            normal = hit.normal;
            blocked = true;
        }
        return blocked;
    }

    /// <summary>온 방향과 벽 방향을 제외한 나머지 중에서 막히지 않은 방향을 무작위로 고른다.</summary>
    private bool TryRedirect(Vector2 position, Vector2 incoming, Vector2 normal, out float heading)
    {
        float clearLength = settings.StepLength.y * 2f;
        for (int i = 0; i < RedirectAttempts; i++)
        {
            heading = Random.Range(-Mathf.PI, Mathf.PI);
            Vector2 candidate = ToDirection(heading);
            if (Vector2.Angle(candidate, -incoming) < settings.BackExcludeAngle) continue;
            if (Vector2.Angle(candidate, normal) > 90f - settings.WallExcludeAngle) continue;
            if (FindWall(position, candidate, clearLength, out _, out _)) continue;
            return true;
        }
        heading = 0f;
        return false;
    }

    private void TryBranch(Tip tip)
    {
        if (tip.depth >= Stats.GetInt(KTH_MyceliumStat.BranchDepth, settings.MaxBranchDepth) || tip.remaining < settings.StepLength.y * 2f) return;
        if (Random.value >= Stats.Get(KTH_MyceliumStat.BranchChance, settings.BranchChance)) return;

        float side = Random.value < 0.5f ? -1f : 1f;
        float heading = tip.heading + tip.drift + side * Random.Range(0.4f, 0.95f);
        AddTip(tip.position, heading, tip.remaining * Random.Range(0.3f, 0.75f), tip.depth + 1, tip.generation, tip.food);
    }

    /// <summary>줄기가 끝난 자리에 마디를 만들고, 그 마디의 확률로 앞으로 더 뻗는다.</summary>
    private void FinishStem(Tip tip)
    {
        KTH_MyceliumNode node = AddNode(tip.position, tip.generation);
        bool stuck = tip.remaining > 0.01f; // 길이가 남았는데 끝났다면 벽에 갇힌 것
        bool sprouted = TrySprout(tip, stuck);
        if (stuck) return;
        if (Random.value >= node.ContinueChance)
        {
            if (!sprouted) AddStemEnd(tip);
            return;
        }

        float spread = settings.ContinueSpread * Mathf.Deg2Rad;
        float length = Stats.Get(KTH_MyceliumStat.ContinueLength, settings.ContinueLength)
            * Mathf.Pow(settings.BounceLengthScale, tip.bounces); // 튕긴 줄기는 이어 자랄 때도 짧게
        AddTip(tip.position, tip.heading + Random.Range(-spread, spread), length, 0, tip.generation + 1, tip.food);
    }

    /// <summary>싹틔움 확률로 줄기 끝에서 짧은 줄기를 하나 더 틔운다. 싹에서 또 싹이 트지는 않는다.</summary>
    private bool TrySprout(Tip tip, bool stuck)
    {
        if (tip.isSprout || Random.value >= Stats.Get(KTH_MyceliumStat.SproutChance, 0f)) return false;

        float angle = (stuck ? StuckSproutAngle : SproutAngle) * Mathf.Deg2Rad;
        for (int i = 0; i < RedirectAttempts; i++)
        {
            float heading = tip.heading + Random.Range(-angle, angle);
            if (FindWall(tip.position, ToDirection(heading), settings.StepLength.y * 2f, out _, out _)) continue;

            AddTip(tip.position, heading, settings.SproutLength, 0, tip.generation + 1, tip.food).isSprout = true;
            Sprouted?.Invoke(tip.position);
            return true;
        }
        return false;
    }

    private void AddStemEnd(Tip tip)
    {
        tip.remaining = float.PositiveInfinity; // 벽에 막힐 때까지 자란다.
        tip.budget = 0f;
        stemEnds.Add(tip);
    }

    // 처음에는 줄기가 없으므로 어디서 시작하는지 보이게 점을 찍는다. 다른 마디는 줄기만 보인다.
    private void AddStartNode(Vector2 position)
    {
        AddNode(position, 0);
        canvas.DrawDot(position, settings.NodePixelSize);
    }

    private KTH_MyceliumNode AddNode(Vector2 position, int generation)
    {
        float baseChance = Random.Range(settings.ContinueChance.x, settings.ContinueChance.y);
        float chance = Stats.Get(KTH_MyceliumStat.ContinueChance, baseChance) * Mathf.Pow(settings.ContinueDecay, generation);
        var node = new KTH_MyceliumNode(position, Mathf.Clamp01(chance));
        nodes.Add(node);
        NodeCreated?.Invoke(node);
        return node;
    }

    private Tip AddTip(Vector2 position, float heading, float length, int depth, int generation, KTH_Food food)
    {
        var tip = new Tip
        {
            position = position,
            heading = heading,
            remaining = length,
            depth = depth,
            generation = generation,
            food = food
        };
        tips.Add(tip);
        return tip;
    }

    private void AddSegment(Vector2 from, Vector2 to, int depth)
    {
        segments.Add(new Segment { from = from, to = to });
        int thickness = depth == 0 ? Mathf.Max(1, Stats.GetInt(KTH_MyceliumStat.Thickness, settings.MainThickness)) : 1;
        canvas.DrawSegment(from, to, depth, thickness);
    }

    private static Vector2 ToDirection(float radians)
    {
        return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
    }
}
