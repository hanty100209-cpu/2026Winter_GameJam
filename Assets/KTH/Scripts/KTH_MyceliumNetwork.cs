using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// 균사의 성장과 충돌을 담당한다. 수치는 모두 JunBalance에 있고, 강화는 Stats에 더해진다.
/// - 음식: 닿은 지점을 감염시키고 계속 자란다.
/// - 벽: 튕기는 횟수가 남아 있으면 무작위 방향으로 꺾이고, 없으면 멈춘다. 벽을 뚫는 것은 뿌리뿐이다.
/// - 줄기 끝: 마디가 생기고, 싹틔움이 있으면 조금 더 자란다. 자동 성장이 있으면 천천히 계속 자란다.
/// 뿌리는 KTH_MyceliumNetwork.Root.cs, 포자와 버섯은 JunSpores, 연쇄는 JunChain, 하루의 흐름은 JunDay가 맡는다.
/// </summary>
public partial class KTH_MyceliumNetwork : MonoBehaviour
{
    /// <summary>지금 자라고 있는 균사 끝.</summary>
    private class Tip
    {
        public Vector2 position;
        public float heading;   // 기본 진행 방향 (라디안)
        public float drift;     // 구불거림 (라디안)
        public float remaining; // 남은 길이
        public float budget;    // 이번 프레임에 자랄 수 있는 길이
        public int depth;       // 0 = 줄기, 1 이상 = 가지
        public int bounces;
        public bool isSprout;
        public bool isAuto;     // 자동 성장으로 이어 자라는 끝. 가까운 음식과 포자로 휜다
        public bool isSpore;    // 포자가 터지며 나온 줄기
        public bool isRootTwig; // 뿌리에서 돋은 가지. 손을 떼면 같이 멈춘다
        public float speedScale = 1f;
        public KTH_Food lastFood; // 마지막으로 닿은 음식. 지나온 음식으로 되돌아가지 않게 한다
        public KTH_Food food;     // 지금 지나는 중인 음식 (연속 감염 방지)
        public Vector2 goal;      // 자동 성장이 향하는 곳
        public bool hasGoal;
        public float nextLook;
    }

    private struct Segment
    {
        public Vector2 from;
        public Vector2 to;
        public bool isTwig; // 잔가지. 여기서는 이어 쏠 수 없다
    }

    [SerializeField] private KTH_MyceliumCanvas canvas;
    [Tooltip("균사가 시작되는 위치들. 비어 있으면 이 오브젝트의 위치에서 시작한다.")]
    [SerializeField] private Transform[] startPoints;
    [Tooltip("벽 충돌과 시작점 모습")]
    [SerializeField] private KTH_MyceliumSettings settings;

    private const float SegmentCellSize = 0.5f; // 가지를 나눠 담는 칸의 크기 (유닛)
    private const int RedirectAttempts = 24;
    private const float AutoGrowStep = 0.03f; // 도트 한 칸쯤. 크면 뚝뚝 끊겨 보인다
    private const float AutoLookInterval = 0.2f;
    private const float StartSafeRadius = 1f; // 시작 마디에서 이 거리 안은 갉아먹히지 않는다

    private readonly List<KTH_MyceliumNode> nodes = new List<KTH_MyceliumNode>();
    private readonly List<Vector2> startPositions = new List<Vector2>(); // 갉아먹혀도 다시 쏠 수 있게 지키는 마디들
    private readonly List<Segment> segments = new List<Segment>();
    private readonly Dictionary<Vector2Int, List<int>> segmentCells = new Dictionary<Vector2Int, List<int>>(); // 칸마다 지나가는 가지의 번호
    private int indexedSegments; // segments 중 segmentCells에 넣은 개수
    private readonly List<Tip> tips = new List<Tip>();
    private readonly List<Tip> stemEnds = new List<Tip>(); // 다 자라서 멈춘 줄기 끝. 자동 성장이 이어서 키운다.
    private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();
    private readonly Dictionary<Collider2D, KTH_Food> foodByCollider = new Dictionary<Collider2D, KTH_Food>();

    /// <summary>마디가 새로 생겼을 때.</summary>
    public event Action<KTH_MyceliumNode> NodeCreated;

    /// <summary>균사, 포자, 감염된 NPC가 음식에 닿았을 때 (음식, 닿은 위치).</summary>
    public event Action<KTH_Food, Vector2> FoodTouched;

    /// <summary>균사가 벽이나 캔버스 테두리에 부딪쳤을 때 (위치, 벽면의 바깥 방향).</summary>
    public event Action<Vector2, Vector2> WallHit;

    /// <summary>쏜 줄기가 뿌리로만 부술 수 있는 층 칸막이에 닿았을 때 (위치).</summary>
    public event Action<Vector2> Resisted;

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
    public IReadOnlyList<KTH_MyceliumNode> Nodes => nodes;
    public KTH_MyceliumSettings Settings => settings;
    public bool IsGrowing => tips.Count > 0 || IsRooting;

    public JunDay Day { get; private set; }
    public JunChain Chain { get; private set; }
    public JunSpores Spores { get; private set; }

    private static JunBalance.MoldRules Mold => JunBalance.Current.mold;

    private void Reset()
    {
        canvas = GetComponentInChildren<KTH_MyceliumCanvas>();
    }

    private void Awake()
    {
        if (settings == null)
        {
            Debug.LogError($"{name}: KTH_MyceliumSettings가 비어 있습니다. 메뉴 KTH > 매니저와 설정 연결하기를 실행하세요.", this);
            enabled = false;
            return;
        }
        Day = GetOrAdd<JunDay>();
        Chain = GetOrAdd<JunChain>();
        Spores = GetOrAdd<JunSpores>();
        JunHint.Create(this);
    }

    private T GetOrAdd<T>() where T : Component => TryGetComponent(out T found) ? found : gameObject.AddComponent<T>();

    private void Start() => CreateStartNodes();

    private void CreateStartNodes()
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

    /// <summary>자란 균사와 포자를 모두 지우고 시작점에서 다시 시작한다. 능력은 남는다.</summary>
    public void Clear()
    {
        CancelRoot();
        nodes.Clear();
        segments.Clear();
        segmentCells.Clear();
        indexedSegments = 0;
        tips.Clear();
        stemEnds.Clear();
        foodByCollider.Clear();
        startPositions.Clear();
        canvas.Clear();
        Spores.Clear();
        Chain.Clear();
        CreateStartNodes();
    }

    private void Update()
    {
        if (!Day.IsRunning) return;
        float deltaTime = Mathf.Min(Time.deltaTime, 0.1f);
        GrowStems(deltaTime);
        GrowStemEnds(deltaTime);
        GrowRoot(deltaTime);
    }

    private void GrowStems(float deltaTime)
    {
        float growth = deltaTime * Stats.Get(KTH_MyceliumStat.GrowSpeed, Mold.growSpeed) * Chain.Speed;
        for (int i = tips.Count - 1; i >= 0; i--)
        {
            Tip tip = tips[i];
            tip.budget += growth * tip.speedScale * JunZones.At(tip.position.y).grow;

            bool alive = true;
            while (alive && tip.budget > 0f) alive = Step(tip);
            if (alive) continue;

            tips.RemoveAt(i);
            if (tip.depth == 0) FinishStem(tip);
        }
    }

    /// <summary>자동 성장 능력이 있으면 멈춘 줄기 끝을 끊김 없이 천천히 키운다.</summary>
    private void GrowStemEnds(float deltaTime)
    {
        float autoSpeed = Stats.Get(KTH_MyceliumStat.AutoGrowSpeed, 0f);
        if (autoSpeed <= 0f) return;

        float growth = deltaTime * autoSpeed * Chain.Speed;
        for (int i = stemEnds.Count - 1; i >= 0; i--)
        {
            Tip end = stemEnds[i];
            end.budget += growth;

            bool alive = true;
            while (alive && end.budget >= AutoGrowStep) alive = Advance(end, AutoGrowStep, Random.value < 0.2f);
            if (alive) continue;

            stemEnds.RemoveAt(i);
            AddNode(end.position);
        }
    }

    /// <summary>해당 위치에서 균사를 발사한다. 마디가 아닌 가지 중간이면 마디를 새로 만든다.</summary>
    public void Shoot(Vector2 origin, Vector2 direction, float length)
    {
        if (length <= 0f || direction == Vector2.zero) return;
        if (!nodes.Exists(node => node.Position == origin)) AddNode(origin);
        stemEnds.RemoveAll(end => end.position == origin); // 여기서 이어 쏘면 더는 끝이 아니다.
        Tip tip = AddTip(origin, Mathf.Atan2(direction.y, direction.x), length, 0, null);
        if (tip == null) return;
        Shot?.Invoke(origin);
        if (Random.value >= Stats.Get(KTH_MyceliumStat.BurstChance, 0f)) return;

        tip.remaining *= Mold.burstLengthScale;
        tip.speedScale = Mold.burstSpeedScale;
        BurstStarted?.Invoke(origin);
    }

    /// <summary>
    /// 한 점에서 사방으로 짧은 균사를 터뜨린다. 가운데에는 이어 쏠 수 있는 마디가 생긴다.
    /// isSpore면 포자가 터진 것이라, 포자 폭발+ 능력이 있어야 다른 포자를 터뜨린다.
    /// </summary>
    public void Scatter(Vector2 center, int count, float length, Vector2 lengthRange, float speed, bool isSpore)
    {
        AddNode(center);
        float turn = Random.Range(-Mathf.PI, Mathf.PI);
        for (int i = 0; i < count; i++)
        {
            float heading = turn + (i + Random.Range(-0.3f, 0.3f)) * Mathf.PI * 2f / count;
            // 가지로 취급해서, 끝나도 마디나 포자가 또 생기지 않는다.
            Tip tip = AddTip(center, heading, length * Random.Range(lengthRange.x, lengthRange.y), 1, null);
            if (tip == null) return;
            tip.speedScale = speed;
            tip.isSpore = isSpore;
        }
    }

    /// <summary>능력이 반영된 범위로 음식을 감염시키고 알린다. 포자나 NPC가 옮기는 감염도 이것을 불러야 HUD와 레시피 북에 기록된다.</summary>
    public void InfectFood(KTH_Food food, Vector2 point)
    {
        food.Infect(point, Stats.Get(KTH_MyceliumStat.InfectionRange, 1f));
        FoodTouched?.Invoke(food, point);
    }

    /// <summary>폭발로 감염시킨다. '대감염'이 있으면 닿을 때마다 그만큼 더 썩으므로, 이미 썩어 가던 음식에도 듣는다.</summary>
    public void BlastFood(KTH_Food food, Vector2 point)
    {
        InfectFood(food, point);
        if (Stats.Has(KTH_MyceliumStat.BlastInfect)) food.InfectTo(food.InfectionRatio + JunBalance.Current.infect.blastRatio);
    }

    /// <summary>from에서 to로 가는 길이 벽에 막히는지 검사한다. end는 막힌 곳이나 to이다.</summary>
    public bool IsBlocked(Vector2 from, Vector2 to, out Vector2 end)
    {
        end = to;
        Vector2 path = to - from;
        return path != Vector2.zero && FindWall(from, path.normalized, path.magnitude, out end, out _);
    }

    /// <summary>direction으로 length만큼 가는 길에 벽이 있으면 벽면의 바깥 방향을 알려 준다.</summary>
    public bool TryHitWall(Vector2 origin, Vector2 direction, float length, out Vector2 normal) =>
        FindWall(origin, direction, length, out _, out normal);

    /// <summary>주어진 위치에서 가장 가까운 마디를 찾고, 없으면 가지 위의 점을 찾는다. stemOnly면 잔가지는 빼고 줄기만 본다.</summary>
    public bool TryFindGrabPoint(Vector2 position, float radius, out Vector2 grabPoint, bool stemOnly = false)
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
        Vector2 nearest = position;
        IndexSegments();
        ForEachSegment(position - Vector2.one * radius, position + Vector2.one * radius, segment =>
        {
            if (stemOnly && segment.isTwig) return;
            Vector2 line = segment.to - segment.from;
            float t = Mathf.Clamp01(Vector2.Dot(position - segment.from, line) / Mathf.Max(line.sqrMagnitude, 1e-6f));
            Vector2 closest = segment.from + line * t;
            float distance = (closest - position).sqrMagnitude;
            if (distance > best) return;
            best = distance;
            nearest = closest;
            found = true;
        });
        if (found) grabPoint = nearest;
        return found;
    }

    private void ForEachSegment(Vector2 min, Vector2 max, Action<Segment> visit)
    {
        Vector2Int first = ToCell(min), last = ToCell(max);
        for (int y = first.y; y <= last.y; y++)
        {
            for (int x = first.x; x <= last.x; x++)
            {
                if (!segmentCells.TryGetValue(new Vector2Int(x, y), out List<int> cell)) continue;
                foreach (int index in cell) visit(segments[index]);
            }
        }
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

    /// <summary>min과 max로 정한 네모에서 균사가 뻗어 있는 비율 (0~1). 네모를 cell 크기의 칸으로 나누어 잰다.</summary>
    public float GetCoverage(Vector2 min, Vector2 max, int cell)
    {
        IndexSegments();
        Vector2Int first = ToCell(min), last = ToCell(max);
        int filled = 0, total = 0;
        for (int y = first.y; y <= last.y; y += cell)
        {
            for (int x = first.x; x <= last.x; x += cell)
            {
                total++;
                if (HasSegment(x, y, cell)) filled++;
            }
        }
        return total > 0 ? (float)filled / total : 0f;
    }

    private bool HasSegment(int left, int bottom, int size)
    {
        for (int y = bottom; y < bottom + size; y++)
        {
            for (int x = left; x < left + size; x++)
            {
                if (segmentCells.TryGetValue(new Vector2Int(x, y), out List<int> found) && found.Count > 0) return true;
            }
        }
        return false;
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
        Vector2 reach = Vector2.one * (radius + Mold.step.y); // 가운데가 범위 안인 가지가 걸친 칸을 모두 본다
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
        float length = Mathf.Min(Random.Range(Mold.step.x, Mold.step.y), tip.remaining);
        bool canGrow = Advance(tip, length, true);
        if (tip.isSprout) SproutGrew?.Invoke(tip.position);
        return canGrow && tip.remaining > 0.01f;
    }

    /// <summary>length만큼 나아가며 선을 긋는다. 벽에 막혀 더 갈 수 없으면 false.</summary>
    private bool Advance(Tip tip, float length, bool canBranch)
    {
        if (tip.isAuto) TurnToGoal(tip, length);
        tip.drift = tip.drift * 0.75f + Random.Range(-Mold.wobble, Mold.wobble);
        Vector2 direction = ToDirection(tip.heading + tip.drift);

        bool hitWall = FindWall(tip.position, direction, length, out Vector2 next, out Vector2 normal, out RaycastHit2D contact);
        float moved = Vector2.Distance(tip.position, next);
        TouchFoods(tip, direction, moved);
        Spores.Touch(next, tip.isSpore);
        if (tip.depth == 0) Spores.TouchMushrooms(next);

        AddSegment(tip.position, next, tip.depth);
        tip.position = next;
        tip.remaining -= moved;
        tip.budget -= Mathf.Max(moved, 0.001f);

        if (hitWall)
        {
            WallHit?.Invoke(next, normal);
            if (IsShotStem(tip) && contact && contact.collider.TryGetComponent(out JunShelf shelf) && shelf.IsFloor) Resisted?.Invoke(next);
            if (tip.depth > 0 || ++tip.bounces > Stats.GetInt(KTH_MyceliumStat.Bounces, Mold.bounces)) return false;
            if (!TryRedirect(next, direction, normal, out float newHeading)) return false;
            tip.heading = newHeading;
            tip.drift = 0f;
            if (Stats.Has(KTH_MyceliumStat.BounceBoost))
            {
                tip.remaining = Mathf.Max(tip.remaining, 0.8f) * Mold.bounceBoost;
                tip.speedScale *= Mold.bounceBoost;
            }
            else tip.remaining *= Mold.bounceLengthScale;
        }
        else if (canBranch)
        {
            TryBranch(tip);
        }
        return true;
    }

    /// <summary>자동으로 자라는 끝은 가까운 음식이나 포자 쪽으로 조금씩 휜다.</summary>
    private void TurnToGoal(Tip tip, float length)
    {
        if (Time.time >= tip.nextLook)
        {
            tip.nextLook = Time.time + AutoLookInterval * Random.Range(0.8f, 1.2f);
            tip.hasGoal = TryFindGoal(tip, out tip.goal);
        }
        Vector2 toGoal = tip.goal - tip.position;
        if (!tip.hasGoal || toGoal.sqrMagnitude < 0.0001f) return;
        float wanted = Mathf.Atan2(toGoal.y, toGoal.x) * Mathf.Rad2Deg;
        tip.heading = Mathf.MoveTowardsAngle(tip.heading * Mathf.Rad2Deg, wanted, Mold.foodTurnAngle * length) * Mathf.Deg2Rad;
    }

    private bool TryFindGoal(Tip tip, out Vector2 goal)
    {
        goal = default;
        float range = Mold.autoSense, nearest = range;
        if (range <= 0f || KTH_FoodManager.Instance == null) return false;
        foreach (KTH_Food food in KTH_FoodManager.Instance.Foods)
        {
            // 음식을 감싸는 네모까지의 거리는 실제 거리보다 길 수 없으므로, 이것만으로 먼 음식을 거를 수 있다.
            if (food.IsFullyInfected || food == tip.lastFood || food.Bounds.SqrDistance(new Vector3(tip.position.x, tip.position.y, food.Bounds.center.z)) >= nearest * nearest) continue;
            Vector2 point = food.ClosestPoint(tip.position);
            float distance = Vector2.Distance(point, tip.position);
            if (distance >= nearest || IsBlocked(tip.position, point, out _)) continue; // 벽 너머 음식은 못 느낀다
            nearest = distance;
            goal = point;
        }
        if (Spores.TryFindNear(tip.position, nearest, out Vector2 spore))
        {
            goal = spore;
            return true;
        }
        return nearest < range;
    }

    /// <summary>지나가는 길에 있는 음식을 감염시킨다.</summary>
    private void TouchFoods(Tip tip, Vector2 direction, float length)
    {
        KTH_Food touching = null;
        Physics2D.Raycast(tip.position, direction, ContactFilter2D.noFilter, hits, length);
        for (int i = 0; i < hits.Count; i++)
        {
            RaycastHit2D hit = hits[i];
            KTH_Food food = GetFood(hit.collider);
            if (food == null) continue;
            touching = food;
            tip.lastFood = food;
            if (food == tip.food) continue;
            if (tip.isSpore) BlastFood(food, hit.point);
            else InfectFood(food, hit.point);
        }
        tip.food = touching;
    }

    /// <summary>직접 쏜 줄기인지. 가지나 포자, 저절로 자라는 끝은 아니다.</summary>
    private static bool IsShotStem(Tip tip) => tip.depth == 0 && !tip.isAuto;

    private KTH_Food GetFood(Collider2D hit)
    {
        if (!foodByCollider.TryGetValue(hit, out KTH_Food food)) foodByCollider.Add(hit, food = hit.GetComponentInParent<KTH_Food>());
        return food;
    }

    private bool FindWall(Vector2 origin, Vector2 direction, float length, out Vector2 end, out Vector2 normal)
        => FindWall(origin, direction, length, out end, out normal, out _);

    /// <summary>벽을 찾는다. contact는 캔버스 테두리에 막혔으면 비어 있다.</summary>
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
        float clearLength = Mold.step.y * 2f;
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
        if (tip.depth >= Mold.maxBranchDepth || tip.remaining < Mold.step.y * 2f) return;
        float chance = tip.depth == 0
            ? Stats.Get(KTH_MyceliumStat.BranchChance, Mold.branchChance)
            : Stats.Get(KTH_MyceliumStat.SubBranchChance, Mold.subBranchChance);
        if (Random.value >= chance) return;

        float side = Random.value < 0.5f ? -1f : 1f;
        float heading = tip.heading + tip.drift + side * Random.Range(0.4f, 0.95f);
        Tip branch = AddTip(tip.position, heading, Mathf.Min(tip.remaining, 3f) * Random.Range(0.3f, 0.75f), tip.depth + 1, tip.food);
        if (branch == null) return;
        branch.speedScale = tip.speedScale;
        branch.isSpore = tip.isSpore;
        branch.isRootTwig = tip.isRootTwig;
    }

    /// <summary>줄기가 끝난 자리에 마디를 만들고, 싹을 틔우거나 자동 성장으로 넘긴다.</summary>
    private void FinishStem(Tip tip)
    {
        AddNode(tip.position);
        StemFinished?.Invoke(tip.position, ToDirection(tip.heading));
        bool stuck = tip.remaining > 0.01f; // 길이가 남았는데 끝났다면 벽에 갇힌 것
        if (stuck || TrySprout(tip)) return;
        tip.remaining = float.PositiveInfinity; // 벽에 막힐 때까지 자란다.
        tip.budget = 0f;
        tip.bounces = 0;
        tip.isAuto = true;
        stemEnds.Add(tip);
    }

    /// <summary>싹틔움: 끝까지 자란 줄기가 그 방향으로 조금 더 자란다. 싹에서 또 싹이 트지는 않는다.</summary>
    private bool TrySprout(Tip tip)
    {
        if (tip.isSprout || Random.value >= Stats.Get(KTH_MyceliumStat.SproutChance, 0f)) return false;
        float angle = Mold.sproutSpread * Mathf.Deg2Rad;
        Tip sprout = AddTip(tip.position, tip.heading + Random.Range(-angle, angle), Stats.Get(KTH_MyceliumStat.SproutLength, Mold.sproutLength), 0, tip.food);
        if (sprout == null) return false;
        sprout.isSprout = true;
        Sprouted?.Invoke(tip.position);
        return true;
    }

    // 처음에는 줄기가 없으므로 어디서 시작하는지 보이게 점을 찍는다. 다른 마디는 줄기만 보인다.
    private void AddStartNode(Vector2 position)
    {
        if (!startPositions.Contains(position)) startPositions.Add(position);
        AddNode(position);
        canvas.DrawDot(position, settings.NodePixelSize);
    }

    private void AddNode(Vector2 position)
    {
        var node = new KTH_MyceliumNode(position);
        nodes.Add(node);
        NodeCreated?.Invoke(node);
    }

    /// <summary>새 끝을 만든다. 너무 많으면 게임이 멈추지 않도록 null을 돌려준다.</summary>
    private Tip AddTip(Vector2 position, float heading, float length, int depth, KTH_Food food)
    {
        if (tips.Count >= (depth > 0 ? Mold.maxTwigs : Mold.maxStems)) return null;
        var tip = new Tip
        {
            position = position,
            heading = heading,
            remaining = length,
            depth = depth,
            food = food,
            lastFood = food
        };
        tips.Add(tip);
        return tip;
    }

    private void AddSegment(Vector2 from, Vector2 to, int depth)
    {
        segments.Add(new Segment { from = from, to = to, isTwig = depth > 0 });
        DrawSegment(from, to, depth);
    }

    private void DrawSegment(Vector2 from, Vector2 to, int depth) =>
        canvas.DrawSegment(from, to, depth, depth == 0 ? Mathf.Max(1, Stats.GetInt(KTH_MyceliumStat.Thickness, Mold.thickness)) : 1);

    private static Vector2 ToDirection(float radians)
    {
        return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
    }
}
