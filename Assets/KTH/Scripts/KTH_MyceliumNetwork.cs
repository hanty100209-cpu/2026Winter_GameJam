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
/// - 자동 성장: 줄기의 맨 끝이 벽에 막힐 때까지 천천히 계속 자란다. 주기가 짧을수록 빠르다.
/// - 폭발적 성장: 쏠 때 확률로 훨씬 길고 빠르게 자란다.
/// - 음식 추적: 가까운 음식 쪽으로 줄기가 휜다.
/// 포자와 개화는 KTH_MoldBurst가 맡는다.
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
        public bool root;
        public float speedScale = 1f; // 폭발적 성장이면 1보다 크다
        public KTH_Food lastFood;     // 마지막으로 닿은 음식. 지나온 음식으로 되돌아가지 않게 한다
        public KTH_Food food;   // 지금 지나는 중인 음식 (연속 감염 방지)
        public List<KTH_Food> pierced; // 이번 발에 뚫은 음식. 직접 쏜 줄기만 가진다
    }

    private struct Segment
    {
        public Vector2 from;
        public Vector2 to;
    }

    /// <summary>음식 추적에서 먼 음식을 거르려고 프레임마다 한 번 적어 두는 음식의 범위.</summary>
    private struct FoodBox
    {
        public KTH_Food food;
        public Vector2 min;
        public Vector2 max;
    }

    [SerializeField] private KTH_MyceliumCanvas canvas;
    [Tooltip("균사가 시작되는 위치들. 비어 있으면 이 오브젝트의 위치에서 시작한다.")]
    [SerializeField] private Transform[] startPoints;

    [Tooltip("성장과 충돌 수치")]
    [SerializeField] private KTH_MyceliumSettings settings;
    [Tooltip("시작할 때 한 단계씩 적용할 업그레이드. 같은 것을 여러 번 넣으면 그만큼 레벨이 오른다")]
    [SerializeField] private KTH_MyceliumUpgrade[] startingUpgrades;

    private const float SegmentCellSize = 0.5f; // 가지를 나눠 담는 칸의 크기 (유닛)
    private const int RedirectAttempts = 24;
    private const int MaxPierces = 3; // 한 발이 음식을 뚫고 힘을 얻는 횟수
    private const float AutoGrowStep = 0.03f; // 도트 한 칸쯤. 크면 뚝뚝 끊겨 보인다
    private const float MinAutoGrowInterval = 0.2f;
    private const float StartSafeRadius = 1f;    // 시작 마디에서 이 거리 안은 갉아먹히지 않는다
    private const float SproutAngle = 50f;       // 열린 곳에서 싹이 벌어지는 각도
    private const float StuckSproutAngle = 120f; // 벽에 막힌 끝에서는 옆으로도 나올 수 있게 넓힌다

    private readonly List<KTH_MyceliumNode> nodes = new List<KTH_MyceliumNode>();
    private readonly List<Vector2> startPositions = new List<Vector2>(); // 갉아먹혀도 다시 쏠 수 있게 지키는 마디들
    private readonly List<Segment> segments = new List<Segment>();
    private readonly Dictionary<Vector2Int, List<int>> segmentCells = new Dictionary<Vector2Int, List<int>>(); // 칸마다 지나가는 가지의 번호
    private int indexedSegments; // segments 중 segmentCells에 넣은 개수
    private readonly List<FoodBox> foodBoxes = new List<FoodBox>();
    private int foodBoxFrame = -1;
    private readonly List<Tip> tips = new List<Tip>();
    private readonly List<Tip> stemEnds = new List<Tip>(); // 다 자라서 멈춘 줄기 끝. 자동 성장이 이어서 키운다.
    private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();

    /// <summary>마디가 새로 생겼을 때.</summary>
    public event Action<KTH_MyceliumNode> NodeCreated;

    /// <summary>균사, 포자, 감염된 NPC가 음식에 닿았을 때 (음식, 닿은 위치).</summary>
    public event Action<KTH_Food, Vector2> FoodTouched;

    /// <summary>균사가 벽이나 캔버스 테두리에 부딪쳤을 때 (위치, 벽면의 바깥 방향).</summary>
    public event Action<Vector2, Vector2> WallHit;

    // 파괴 가능한 선반이 있는 씬에서만 구독한다.
    public event Action<RaycastHit2D> RootHit;
    public bool RootEnabled => RootHit != null;

    /// <summary>균사를 쐈을 때 (위치).</summary>
    public event Action<Vector2> Shot;

    /// <summary>폭발적 성장이 시작됐을 때 (위치).</summary>
    public event Action<Vector2> BurstStarted;

    /// <summary>줄기가 다 자랐을 때 (끝 위치, 진행 방향).</summary>
    public event Action<Vector2, Vector2> StemFinished;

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
            if (!TryGetComponent<KTH_MoldBurst>(out _)) gameObject.AddComponent<KTH_MoldBurst>();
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
            tip.budget += growth * tip.speedScale;

            bool alive = true;
            while (alive && tip.budget > 0f) alive = Step(tip);
            if (alive) continue;

            tips.RemoveAt(i);
            if (tip.depth == 0) FinishStem(tip);
        }
    }

    /// <summary>자동 성장 능력이 있으면 멈춘 줄기 끝을 끊김 없이 천천히 키운다.</summary>
    private void GrowStemEnds()
    {
        float autoSpeed = Stats.Get(KTH_MyceliumStat.AutoGrowSpeed, 0f);
        if (autoSpeed <= 0f) return;

        // 한 주기에 자랄 길이를 주기 전체에 고르게 나눈다. 주기가 절반이 되면 두 배로 빨리 자란다.
        float interval = Mathf.Max(MinAutoGrowInterval, Stats.Get(KTH_MyceliumStat.AutoGrowInterval, settings.AutoGrowInterval));
        float growth = Mathf.Min(Time.deltaTime, 0.1f) * autoSpeed * settings.AutoGrowInterval / interval;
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
    public void Shoot(Vector2 origin, Vector2 direction, float length) => Shoot(origin, direction, length, false);

    public void Shoot(Vector2 origin, Vector2 direction, float length, bool root)
    {
        if (length <= 0f || direction == Vector2.zero) return;
        if (!nodes.Exists(node => node.Position == origin)) AddNode(origin, 0);
        stemEnds.RemoveAll(end => end.position == origin); // 여기서 이어 쏘면 더는 끝이 아니다.
        Tip tip = AddTip(origin, Mathf.Atan2(direction.y, direction.x), length, 0, 0, null);
        tip.root = root && RootEnabled;
        tip.pierced = new List<KTH_Food>();
        Shot?.Invoke(origin);
        if (Random.value >= Stats.Get(KTH_MyceliumStat.BurstChance, 0f)) return;

        tip.remaining *= settings.BurstLengthScale;
        tip.speedScale = settings.BurstSpeedScale;
        BurstStarted?.Invoke(origin);
    }

    /// <summary>한 점에서 사방으로 짧은 균사를 터뜨린다. 가운데에는 이어 쏠 수 있는 마디가 생긴다.</summary>
    public void Scatter(Vector2 center, int count, float length)
    {
        AddNode(center, 0);
        float turn = Random.Range(-Mathf.PI, Mathf.PI);
        for (int i = 0; i < count; i++)
        {
            float heading = turn + (i + Random.Range(-0.3f, 0.3f)) * Mathf.PI * 2f / count;
            // 곁가지로 취급해서, 끝나도 마디나 포자가 또 생기지 않는다.
            AddTip(center, heading, length * Random.Range(0.65f, 1f), 1, 0, null).speedScale = settings.BurstSpeedScale;
        }
    }

    /// <summary>능력이 반영된 범위로 음식을 감염시키고 알린다. 포자나 NPC가 옮기는 감염도 이것을 불러야 HUD와 레시피 북에 기록된다.</summary>
    public void InfectFood(KTH_Food food, Vector2 point)
    {
        food.Infect(point, Stats.Get(KTH_MyceliumStat.InfectionRange, 1f));
        FoodTouched?.Invoke(food, point);
    }

    /// <summary>from에서 to로 가는 길이 벽에 막히는지 검사한다. end는 막힌 곳이나 to이다.</summary>
    public bool IsBlocked(Vector2 from, Vector2 to, out Vector2 end)
    {
        end = to;
        Vector2 path = to - from;
        return path != Vector2.zero && FindWall(from, path.normalized, path.magnitude, out end, out _);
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

        // 가지는 수만 개까지 늘어나므로 주변 칸에 있는 것만 본다.
        IndexSegments();
        Vector2Int min = ToCell(position - Vector2.one * radius);
        Vector2Int max = ToCell(position + Vector2.one * radius);
        for (int y = min.y; y <= max.y; y++)
        {
            for (int x = min.x; x <= max.x; x++)
            {
                if (!segmentCells.TryGetValue(new Vector2Int(x, y), out List<int> cell)) continue;
                foreach (int index in cell)
                {
                    Segment segment = segments[index];
                    Vector2 line = segment.to - segment.from;
                    float t = Mathf.Clamp01(Vector2.Dot(position - segment.from, line) / Mathf.Max(line.sqrMagnitude, 1e-6f));
                    Vector2 closest = segment.from + line * t;
                    float distance = (closest - position).sqrMagnitude;
                    if (distance > best) continue;
                    best = distance;
                    grabPoint = closest;
                    found = true;
                }
            }
        }
        return found;
    }

    /// <summary>min과 max로 정한 네모 안에서 from에 가장 가까운, 갉아먹을 수 있는 균사를 찾는다.</summary>
    public bool TryFindGnawPoint(Vector2 min, Vector2 max, Vector2 from, out Vector2 point)
    {
        Vector2 nearest = from;
        float best = float.MaxValue;

        void Check(Vector2 candidate)
        {
            if (candidate.x < min.x || candidate.x > max.x || candidate.y < min.y || candidate.y > max.y) return;
            float distance = (candidate - from).sqrMagnitude;
            if (distance >= best || IsNearStart(candidate)) return;
            best = distance;
            nearest = candidate;
        }

        foreach (KTH_MyceliumNode node in nodes) Check(node.Position);

        IndexSegments();
        Vector2Int minCell = ToCell(min);
        Vector2Int maxCell = ToCell(max);
        for (int y = minCell.y; y <= maxCell.y; y++)
        {
            for (int x = minCell.x; x <= maxCell.x; x++)
            {
                if (!segmentCells.TryGetValue(new Vector2Int(x, y), out List<int> cell)) continue;
                foreach (int index in cell) Check((segments[index].from + segments[index].to) * 0.5f);
            }
        }
        point = nearest;
        return best < float.MaxValue;
    }

    /// <summary>둥근 범위 안의 균사를 갉아먹어 없앤다. 없어진 곳에서는 이어 쏠 수 없다. 시작 마디 둘레는 지워지지 않는다.</summary>
    public void Gnaw(Vector2 center, float radius)
    {
        if (IsNearStart(center)) return;
        float limit = radius * radius;
        bool IsInside(Vector2 position) => (position - center).sqrMagnitude <= limit;

        nodes.RemoveAll(node => IsInside(node.Position) && !startPositions.Contains(node.Position));
        stemEnds.RemoveAll(end => IsInside(end.position)); // 끊긴 끝이 허공에서 계속 자라지 않게 한다

        // 가지의 번호가 밀리지 않도록 segments는 그대로 두고, 찾을 때 쓰는 칸에서만 뺀다.
        IndexSegments();
        Vector2 reach = Vector2.one * (radius + settings.StepLength.y); // 가운데가 범위 안인 가지가 걸친 칸을 모두 본다
        Vector2Int min = ToCell(center - reach);
        Vector2Int max = ToCell(center + reach);
        for (int y = min.y; y <= max.y; y++)
        {
            for (int x = min.x; x <= max.x; x++)
            {
                if (!segmentCells.TryGetValue(new Vector2Int(x, y), out List<int> cell)) continue;
                cell.RemoveAll(index => IsInside((segments[index].from + segments[index].to) * 0.5f));
            }
        }
        canvas.Erase(center, radius);
    }

    private bool IsNearStart(Vector2 position) =>
        startPositions.Exists(start => (start - position).sqrMagnitude < StartSafeRadius * StartSafeRadius);

    /// <summary>새로 자란 가지를 칸에 나눠 담는다. 일차가 바뀌어 segments가 비워졌으면 처음부터 다시 담는다.</summary>
    private void IndexSegments()
    {
        if (segments.Count < indexedSegments)
        {
            segmentCells.Clear();
            indexedSegments = 0;
        }
        for (; indexedSegments < segments.Count; indexedSegments++)
        {
            Segment segment = segments[indexedSegments];
            Vector2Int min = ToCell(Vector2.Min(segment.from, segment.to));
            Vector2Int max = ToCell(Vector2.Max(segment.from, segment.to));
            for (int y = min.y; y <= max.y; y++)
            {
                for (int x = min.x; x <= max.x; x++)
                {
                    var key = new Vector2Int(x, y);
                    if (!segmentCells.TryGetValue(key, out List<int> cell)) segmentCells.Add(key, cell = new List<int>());
                    cell.Add(indexedSegments);
                }
            }
        }
    }

    private static Vector2Int ToCell(Vector2 position) => Vector2Int.FloorToInt(position / SegmentCellSize);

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
        if (tip.depth == 0) TurnToFood(tip, length);
        tip.drift = tip.drift * 0.75f + Random.Range(-settings.Wobble, settings.Wobble);
        Vector2 direction = ToDirection(tip.heading + tip.drift);

        bool hitWall = Cast(tip, direction, length, out Vector2 next, out Vector2 normal);
        float moved = Vector2.Distance(tip.position, next);

        AddSegment(tip.position, next, tip.depth, tip.root);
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

    /// <summary>음식 추적 능력이 있으면 범위 안의 가장 가까운 음식 쪽으로 조금씩 휜다.</summary>
    private void TurnToFood(Tip tip, float length)
    {
        float range = Stats.Get(KTH_MyceliumStat.FoodSenseRange, 0f);
        if (range <= 0f || KTH_FoodManager.Instance == null) return;

        float nearest = range;
        Vector2 target = Vector2.zero;
        RefreshFoodBoxes();
        foreach (FoodBox box in foodBoxes)
        {
            // 음식을 감싸는 네모까지의 거리는 실제 거리보다 길 수 없으므로, 이것만으로 먼 음식을 거를 수 있다.
            float gapX = Mathf.Max(box.min.x - tip.position.x, tip.position.x - box.max.x, 0f);
            float gapY = Mathf.Max(box.min.y - tip.position.y, tip.position.y - box.max.y, 0f);
            if (gapX * gapX + gapY * gapY >= nearest * nearest) continue;

            KTH_Food food = box.food;
            if (food == null || !food.isActiveAndEnabled || food.IsFullyInfected || food == tip.lastFood) continue;
            Vector2 point = food.ClosestPoint(tip.position);
            float distance = Vector2.Distance(point, tip.position);
            if (distance >= nearest || IsBlocked(tip.position, point, out _)) continue; // 벽 너머 음식은 못 느낀다
            nearest = distance;
            target = point;
        }
        if (nearest >= range || nearest < 0.01f) return;

        Vector2 toFood = target - tip.position;
        float wanted = Mathf.Atan2(toFood.y, toFood.x) * Mathf.Rad2Deg;
        tip.heading = Mathf.MoveTowardsAngle(tip.heading * Mathf.Rad2Deg, wanted, settings.FoodTurnAngle * length) * Mathf.Deg2Rad;
    }

    private void RefreshFoodBoxes()
    {
        if (foodBoxFrame == Time.frameCount) return;
        foodBoxFrame = Time.frameCount;
        foodBoxes.Clear();
        foreach (KTH_Food food in KTH_FoodManager.Instance.Foods)
        {
            if (food.IsFullyInfected) continue;
            Bounds bounds = food.Bounds;
            foodBoxes.Add(new FoodBox { food = food, min = bounds.min, max = bounds.max });
        }
    }

    /// <summary>진행 경로를 검사하며 음식은 감염시키고, 벽을 만나면 그 앞에서 멈춘다.</summary>
    private bool Cast(Tip tip, Vector2 direction, float length, out Vector2 end, out Vector2 normal)
    {
        bool blocked = FindWall(tip.position, direction, length, out end, out normal, out RaycastHit2D contact);
        float reach = Vector2.Distance(tip.position, end);

        KTH_Food touching = null;
        Physics2D.Raycast(tip.position, direction, ContactFilter2D.noFilter, hits, reach);
        foreach (RaycastHit2D hit in hits)
        {
            KTH_Food food = hit.collider.GetComponentInParent<KTH_Food>();
            if (food == null) continue;
            touching = food;
            tip.lastFood = food;
            if (food == tip.food) continue;
            InfectFood(food, hit.point);
            if (hit.distance > 0f) Pierce(tip, food); // 0이면 그 음식 안에서 쏜 것이라 뚫은 것이 아니다
        }
        tip.food = touching;
        // 예측 검사, 자동 성장, 반사된 줄기는 추가 피해를 주지 않는다.
        if (tip.root && tip.bounces == 0 && contact) RootHit?.Invoke(contact);
        return blocked;
    }

    /// <summary>관통 능력이 있으면 직접 쏜 줄기가 음식을 뚫을 때마다 더 멀리 나아간다. 같은 음식은 한 발에 한 번만 센다.</summary>
    private void Pierce(Tip tip, KTH_Food food)
    {
        if (tip.pierced == null || tip.pierced.Count >= MaxPierces || tip.pierced.Contains(food)) return;
        tip.pierced.Add(food);
        tip.remaining += Stats.Get(KTH_MyceliumStat.PierceLength, 0f);
    }

    private bool FindWall(Vector2 origin, Vector2 direction, float length, out Vector2 end, out Vector2 normal)
        => FindWall(origin, direction, length, out end, out normal, out _);

    private bool FindWall(Vector2 origin, Vector2 direction, float length, out Vector2 end, out Vector2 normal, out RaycastHit2D contact)
    {
        contact = default;
        bool blocked = canvas.TryHitBorder(origin, origin + direction * length, settings.WallGap, out end, out normal);

        RaycastHit2D hit = Physics2D.Raycast(origin, direction, length + settings.WallGap, settings.WallLayers);
        if (!hit) return blocked;

        float distance = Mathf.Max(0f, hit.distance - settings.WallGap);
        if (distance <= Vector2.Distance(origin, end))
        {
            end = origin + direction * distance;
            contact = hit;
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
        float chance = tip.depth == 0
            ? Stats.Get(KTH_MyceliumStat.BranchChance, settings.BranchChance)
            : Stats.Get(KTH_MyceliumStat.SubBranchChance, settings.SubBranchChance);
        if (Random.value >= chance) return;

        float side = Random.value < 0.5f ? -1f : 1f;
        float heading = tip.heading + tip.drift + side * Random.Range(0.4f, 0.95f);
        AddTip(tip.position, heading, tip.remaining * Random.Range(0.3f, 0.75f), tip.depth + 1, tip.generation, tip.food).speedScale = tip.speedScale;
    }

    /// <summary>줄기가 끝난 자리에 마디를 만들고, 그 마디의 확률로 앞으로 더 뻗는다.</summary>
    private void FinishStem(Tip tip)
    {
        KTH_MyceliumNode node = AddNode(tip.position, tip.generation);
        StemFinished?.Invoke(tip.position, ToDirection(tip.heading));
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
        tip.root = false;
        stemEnds.Add(tip);
    }

    // 처음에는 줄기가 없으므로 어디서 시작하는지 보이게 점을 찍는다. 다른 마디는 줄기만 보인다.
    private void AddStartNode(Vector2 position)
    {
        if (!startPositions.Contains(position)) startPositions.Add(position);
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
            food = food,
            lastFood = food
        };
        tips.Add(tip);
        return tip;
    }

    private void AddSegment(Vector2 from, Vector2 to, int depth, bool root)
    {
        if (segments.Count < indexedSegments) IndexSegments(); // 밖에서 비웠으면 새로 담기 전에 칸도 비운다
        segments.Add(new Segment { from = from, to = to });
        int thickness = depth == 0 ? Mathf.Max(1, Stats.GetInt(KTH_MyceliumStat.Thickness, settings.MainThickness)) : 1;
        canvas.DrawSegment(from, to, depth, root ? thickness + 2 : thickness);
    }

    private static Vector2 ToDirection(float radians)
    {
        return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
    }
}
