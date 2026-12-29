using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(SpriteRenderer))]
public class KTH_Food : MonoBehaviour
{
    [Tooltip("JunBalance 음식 표의 ID. 영양, 수분, 껍질, 감염 범위를 이 줄에서 읽는다")]
    [SerializeField] private string foodId = "Default";

    [Header("이벤트")]
    [SerializeField] private UnityEvent onFirstInfected = new UnityEvent();
    [SerializeField] private UnityEvent onFullyInfected = new UnityEvent();

    private const int MaxSpots = 16; // KTH_FoodInfection.shader의 MAX_SPOTS와 같아야 한다.
    private const int SampleGrid = 16;

    private static readonly int SpotsId = Shader.PropertyToID("_Spots");
    private static readonly int SpotCountId = Shader.PropertyToID("_SpotCount");
    private static readonly int FullId = Shader.PropertyToID("_Full");
    private static readonly int WorldToFoodId = Shader.PropertyToID("_WorldToFood");

    private readonly Vector4[] spots = new Vector4[MaxSpots]; // xy = 위치, z = 현재 반지름
    private readonly float[] targetRadii = new float[MaxSpots];
    private readonly List<Vector2> healthyPoints = new List<Vector2>(); // 아직 감염되지 않은 표본점
    private SpriteRenderer spriteRenderer;
    private Collider2D foodCollider;
    private KTH_FoodModel model;
    private MaterialPropertyBlock block;
    private KTH_FoodManager manager;
    private Matrix4x4 lastMatrix;
    private int spotCount, sampleCount;
    private float brokenShell; // 지금까지 깎인 껍질
    private float size = 1f;   // 넓이의 제곱근
    private int floor;
    private float pierceScale = 1f;
    private JunBalance.Food row;
    private int rowVersion = -1; // 표를 고치면 다시 찾는다

    /// <summary>JunBalance 음식 표의 ID.</summary>
    public string FoodId => foodId;
    /// <summary>감염된 면적 비율 (0~1).</summary>
    public float InfectionRatio { get; private set; }
    /// <summary>균사가 닿은 횟수. 많을수록 감염이 빠르고 넓게 퍼진다.</summary>
    public int ContactCount { get; private set; }
    public bool IsInfected => spotCount > 0;
    public bool IsFullyInfected { get; private set; }

    /// <summary>영양, 수분, 껍질이 적힌 줄. 표에 없으면 null.</summary>
    public JunBalance.Food Row
    {
        get
        {
            if (rowVersion == JunBalance.Version) return row;
            rowVersion = JunBalance.Version;
            return row = JunBalance.Current.FindFood(foodId);
        }
    }
    /// <summary>놓여 있는 층.</summary>
    public JunBalance.Zone Zone => JunBalance.Current.GetZone(floor);
    public int Floor => floor;
    /// <summary>남은 껍질의 단단함. 0이 되어야 감염된다.</summary>
    public float Shell => Mathf.Max(0f, (Row?.shell ?? 0f) - brokenShell);
    /// <summary>껍질이 깎인 정도 (0~1).</summary>
    public float ShellWorn => Shell > 0f ? brokenShell / (brokenShell + Shell) : 1f;
    /// <summary>다 썩으면서 준 영양과 수분.</summary>
    public float GivenNutrition { get; private set; }
    public float GivenMoisture { get; private set; }

    public UnityEvent OnFirstInfected => onFirstInfected;
    public UnityEvent OnFullyInfected => onFullyInfected;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        foodCollider = GetComponentInChildren<Collider2D>();
        model = GetComponent<KTH_FoodModel>();
        block = new MaterialPropertyBlock();
        manager = KTH_FoodManager.Instance;
        if (manager == null)
        {
            Debug.LogError($"{name}: 씬에 KTH_FoodManager가 없습니다. 메뉴 KTH > 매니저와 설정 연결하기를 실행하세요.", this);
            enabled = false;
            return;
        }
        spriteRenderer.sharedMaterial = manager.FoodMaterial;
    }

    private void OnEnable()
    {
        if (manager != null) manager.Register(this);
    }

    private void OnDisable()
    {
        if (manager != null) manager.Unregister(this);
    }

    private void Start()
    {
        if (Row == null) Debug.LogError($"{name}: 음식 ID '{foodId}'이(가) JunBalance의 음식 표에 없습니다.", this);
        floor = JunZones.FloorAt(Bounds.min.y + 0.3f);
        CreateSamples();
        ApplyToRenderer();
    }

    private void Update()
    {
        bool changed = GrowSpots();
        if (changed) UpdateInfectionRatio();
        // 화면 밖에서는 계산만 하고, 다시 보일 때 KTH_FoodModel이 RefreshRenderer를 부른다.
        bool isVisible = model == null || model.IsOnScreen;
        if (isVisible && (changed || lastMatrix != transform.localToWorldMatrix)) ApplyToRenderer();
    }

    /// <summary>음식 가운데에서 가장자리까지의 대략적인 거리.</summary>
    public float Radius => foodCollider != null ? Mathf.Max(foodCollider.bounds.extents.x, foodCollider.bounds.extents.y) : 0f;

    /// <summary>음식을 감싸는 네모. 멀리 있는 음식을 빠르게 걸러 낼 때 쓴다.</summary>
    public Bounds Bounds => foodCollider != null ? foodCollider.bounds : new Bounds(transform.position, Vector3.zero);

    /// <summary>주어진 위치에서 가장 가까운 음식 위의 점. 음식 안쪽이면 그 위치 그대로이다.</summary>
    public Vector2 ClosestPoint(Vector2 worldPoint)
    {
        return foodCollider != null ? foodCollider.ClosestPoint(worldPoint) : (Vector2)transform.position;
    }

    /// <summary>닿은 지점을 감염시킨다. 빠르게 퍼지는 범위는 이때 정해지며, rangeScale로 넓힐 수 있다.</summary>
    public void Infect(Vector2 worldPoint, float rangeScale = 1f)
    {
        if (IsFullyInfected) return;
        if (Shell > 0f) return; // 껍질을 먼저 깨야 한다
        ContactCount++;

        Vector2 point = WorldToFood().MultiplyPoint3x4(new Vector3(worldPoint.x, worldPoint.y, transform.position.z));
        JunBalance.InfectRules rules = JunBalance.Current.infect;
        float range = (rules.rangeBase + rules.rangePerSize * size) * (Row?.range ?? 1f) * Random.Range(1f, Mathf.Max(1f, rules.rangeMax)) * rangeScale;

        if (spotCount == MaxSpots)
        {
            // 자리가 다 차면 가장 가까운 감염 부위를 넓힌다.
            targetRadii[FindNearestSpot(point)] += range * 0.5f;
            return;
        }

        spots[spotCount] = new Vector4(point.x, point.y, 0f, 0f);
        targetRadii[spotCount] = range;
        spotCount++;
        if (spotCount == 1) onFirstInfected.Invoke();
    }

    /// <summary>이미 닿은 자리들을 한꺼번에 넓혀, 감염된 면적이 바로 ratio(0~1)가 되게 한다. 이미 그만큼 썩었으면 그대로다.</summary>
    public void InfectTo(float ratio)
    {
        if (IsFullyInfected || !IsInfected) return;
        int left = Mathf.CeilToInt(Mathf.Clamp01(ratio) * sampleCount) - (sampleCount - healthyPoints.Count);
        if (left <= 0) return;

        // 표본점마다 감염 부위가 얼마나 더 커져야 닿는지 재서, 모자란 수만큼 덮일 때까지 넓힌다.
        var gaps = new List<float>(healthyPoints.Count);
        foreach (Vector2 point in healthyPoints)
        {
            float gap = float.MaxValue;
            for (int i = 0; i < spotCount; i++) gap = Mathf.Min(gap, Vector2.Distance(spots[i], point) - spots[i].z);
            gaps.Add(gap);
        }
        gaps.Sort();
        float growth = Mathf.Max(0f, gaps[left - 1]) + 0.001f;
        for (int i = 0; i < spotCount; i++) spots[i].z += growth;
        UpdateInfectionRatio();
        ApplyToRenderer();
    }

    /// <summary>껍질을 깎는다. 껍질이 없거나 이번에 깨졌으면 true.</summary>
    public bool Crack(float amount)
    {
        if (Shell <= 0f) return true;
        brokenShell += amount;
        if (Shell > 0f) return false;
        if (TryGetComponent(out KTH_FoodBreak shell)) shell.Break();
        return true;
    }

    /// <summary>뿌리가 파고든 음식은 속부터 scale배 빨리 썩는다.</summary>
    public void Pierce(float scale) => pierceScale = Mathf.Max(pierceScale, scale);

    /// <summary>이 음식이 준 영양과 수분을 적어 둔다. 숫자로 빨려 드는 방울의 양이 된다.</summary>
    public void SetGiven(float nutrition, float moisture)
    {
        GivenNutrition = nutrition;
        GivenMoisture = moisture;
    }

    /// <summary>주어진 위치가 음식 안쪽인지.</summary>
    public bool Contains(Vector2 worldPoint) =>
        foodCollider != null && foodCollider.bounds.SqrDistance(new Vector3(worldPoint.x, worldPoint.y, foodCollider.bounds.center.z)) <= 0f && foodCollider.OverlapPoint(worldPoint);

    // 정해진 범위까지는 빠르게, 그 뒤로는 완전히 감염될 때까지 천천히 번진다.
    private bool GrowSpots()
    {
        if (IsFullyInfected || spotCount == 0 || !manager.IsRunning) return false;

        float speed = pierceScale * Zone.infect * (manager.FoodSpeed?.Invoke(foodId) ?? 1f) * Time.deltaTime;
        float growth = manager.GetSpreadSpeed(ContactCount) * speed;
        float creep = manager.GetCreepSpeed(ContactCount) * speed;
        float rangeScale = manager.GetRangeScale(ContactCount);
        bool changed = false;
        for (int i = 0; i < spotCount; i++)
        {
            float target = targetRadii[i] * rangeScale;
            float radius = spots[i].z < target ? Mathf.Min(spots[i].z + growth, target) : spots[i].z + creep;
            if (radius == spots[i].z) continue;
            spots[i].z = radius;
            changed = true;
        }
        return changed;
    }

    private void UpdateInfectionRatio()
    {
        for (int i = healthyPoints.Count - 1; i >= 0; i--)
        {
            if (IsCovered(healthyPoints[i])) healthyPoints.RemoveAt(i);
        }
        InfectionRatio = 1f - (float)healthyPoints.Count / sampleCount;
        if (InfectionRatio >= manager.FullInfectionRatio) FinishInfection();
    }

    /// <summary>바로 다 썩게 한다.</summary>
    public void FinishInfection()
    {
        if (IsFullyInfected) return;
        InfectionRatio = 1f;
        IsFullyInfected = true;
        ApplyToRenderer();
        onFullyInfected.Invoke();
        manager.NotifyFullyInfected(this);
    }

    private bool IsCovered(Vector2 point)
    {
        for (int i = 0; i < spotCount; i++)
        {
            if (((Vector2)spots[i] - point).sqrMagnitude <= spots[i].z * spots[i].z) return true;
        }
        return false;
    }

    private int FindNearestSpot(Vector2 point)
    {
        int nearest = 0;
        for (int i = 1; i < spotCount; i++)
        {
            if (((Vector2)spots[i] - point).sqrMagnitude < ((Vector2)spots[nearest] - point).sqrMagnitude) nearest = i;
        }
        return nearest;
    }

    /// <summary>감염 면적을 재기 위해 콜라이더 안쪽에 표본점을 깐다.</summary>
    private void CreateSamples()
    {
        Matrix4x4 worldToFood = WorldToFood();
        if (foodCollider == null)
        {
            Debug.LogWarning($"{name}: Collider2D가 없어서 균사가 닿을 수 없습니다.", this);
        }
        else
        {
            Bounds bounds = foodCollider.bounds;
            for (int y = 0; y < SampleGrid; y++)
            {
                for (int x = 0; x < SampleGrid; x++)
                {
                    var point = new Vector3(
                        Mathf.Lerp(bounds.min.x, bounds.max.x, (x + 0.5f) / SampleGrid),
                        Mathf.Lerp(bounds.min.y, bounds.max.y, (y + 0.5f) / SampleGrid),
                        transform.position.z);
                    if (foodCollider.OverlapPoint(point)) healthyPoints.Add(worldToFood.MultiplyPoint3x4(point));
                }
            }
            size = Mathf.Sqrt(bounds.size.x * bounds.size.y * healthyPoints.Count / (SampleGrid * SampleGrid));
        }
        if (healthyPoints.Count == 0) healthyPoints.Add(Vector2.zero);
        sampleCount = healthyPoints.Count;
    }

    // 크기를 뺀 음식 기준 좌표. 음식이 움직이거나 돌아도 감염 부위가 따라가고, 반지름은 월드 단위로 유지된다.
    private Matrix4x4 WorldToFood()
    {
        return Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one).inverse;
    }

    /// <summary>지금의 감염 상태를 화면에 반영한다.</summary>
    public void RefreshRenderer()
    {
        if (manager != null) ApplyToRenderer();
    }

    private void ApplyToRenderer()
    {
        lastMatrix = transform.localToWorldMatrix;
        spriteRenderer.GetPropertyBlock(block); // 스프라이트가 넣어 둔 _MainTex를 유지한다.
        block.SetVectorArray(SpotsId, spots);
        block.SetFloat(SpotCountId, spotCount);
        block.SetFloat(FullId, IsFullyInfected ? 1f : 0f);
        block.SetMatrix(WorldToFoodId, WorldToFood());
        spriteRenderer.SetPropertyBlock(block);
    }
}
