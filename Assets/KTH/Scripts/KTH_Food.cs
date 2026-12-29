using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using Random = UnityEngine.Random;

[RequireComponent(typeof(SpriteRenderer))]
public class KTH_Food : MonoBehaviour
{
    [Tooltip("KTH_FoodRewards.csv의 음식ID. 완전히 감염되면 이 줄에 적힌 재화를 준다")]
    [SerializeField] private string foodId = "Default";

    [Header("감염")]
    [Tooltip("한 번 닿았을 때 빠르게 퍼지는 감염 반지름 (최소, 최대). 그 뒤로는 천천히 계속 번진다")]
    [SerializeField] private Vector2 infectionRange = new Vector2(0.4f, 0.9f);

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
    private readonly List<Vector2> samplePoints = new List<Vector2>();  // 모든 표본점
    private readonly List<Vector2> healthyPoints = new List<Vector2>(); // 아직 감염되지 않은 표본점
    private SpriteRenderer spriteRenderer;
    private Collider2D foodCollider;
    private KTH_FoodModel model;
    private MaterialPropertyBlock block;
    private KTH_FoodManager manager;
    private KTH_FoodReward reward;
    private Matrix4x4 lastMatrix;
    private int spotCount;
    private float rushSpeed;

    /// <summary>KTH_FoodRewards.csv의 음식ID.</summary>
    public string FoodId => foodId;
    /// <summary>감염된 면적 비율 (0~1).</summary>
    public float InfectionRatio { get; private set; }
    /// <summary>균사가 닿은 횟수. 많을수록 감염이 빠르고 넓게 퍼진다.</summary>
    public int ContactCount { get; private set; }
    public bool IsInfected => spotCount > 0;
    public bool IsFullyInfected { get; private set; }

    /// <summary>음식마다 다른 규칙. 닿은 위치를 받아 감염 범위의 배율을 돌려준다. 0이면 그 접촉은 감염되지 않는다.</summary>
    public Func<Vector2, float> InfectRule { get; set; }
    /// <summary>이 음식만의 감염 속도 배율.</summary>
    public float SpeedScale { get; set; } = 1f;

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
        reward = manager.GetReward(foodId, this);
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
        if (IsFullyInfected) GiveCurrency(reward.nutritionPerSecond * Time.deltaTime, reward.moisturePerSecond * Time.deltaTime);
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
        if (InfectRule != null) rangeScale *= InfectRule(worldPoint);
        if (rangeScale <= 0f) return;
        ContactCount++;

        Vector2 point = WorldToFood().MultiplyPoint3x4(new Vector3(worldPoint.x, worldPoint.y, transform.position.z));
        float range = Random.Range(infectionRange.x, infectionRange.y) * rangeScale;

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

    /// <summary>이제부터 범위에 상관없이 이 속도(유닛/초)로 끝까지 번진다.</summary>
    public void Rush(float speed) => rushSpeed = Mathf.Max(rushSpeed, speed);

    /// <summary>감염 부위의 반지름을 줄여 되돌린다. 다 줄어들면 감염되지 않은 상태가 된다.</summary>
    public void Recover(float amount)
    {
        if (IsFullyInfected || spotCount == 0) return;
        float rangeScale = manager.GetRangeScale(ContactCount);
        for (int i = spotCount - 1; i >= 0; i--)
        {
            spots[i].z -= amount;
            targetRadii[i] = Mathf.Min(targetRadii[i], spots[i].z / rangeScale);
            if (spots[i].z > 0f) continue;
            spotCount--;
            spots[i] = spots[spotCount];
            targetRadii[i] = targetRadii[spotCount];
        }
        if (spotCount == 0) ContactCount = 0;

        healthyPoints.Clear();
        foreach (Vector2 point in samplePoints)
        {
            if (!IsCovered(point)) healthyPoints.Add(point);
        }
        InfectionRatio = 1f - (float)healthyPoints.Count / samplePoints.Count;
        ApplyToRenderer();
    }

    // 정해진 범위까지는 빠르게, 그 뒤로는 완전히 감염될 때까지 천천히 번진다.
    private bool GrowSpots()
    {
        if (IsFullyInfected || spotCount == 0) return false;

        float growth = manager.GetSpreadSpeed(ContactCount) * SpeedScale * Time.deltaTime;
        float creep = manager.GetCreepSpeed(ContactCount) * SpeedScale * Time.deltaTime;
        float rangeScale = manager.GetRangeScale(ContactCount);
        bool changed = false;
        for (int i = 0; i < spotCount; i++)
        {
            float target = targetRadii[i] * rangeScale;
            float radius = spots[i].z < target ? Mathf.Min(spots[i].z + growth, target) : spots[i].z + creep;
            if (rushSpeed > 0f) radius = spots[i].z + Mathf.Max(growth, rushSpeed * Time.deltaTime);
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
        InfectionRatio = 1f - (float)healthyPoints.Count / samplePoints.Count;
        if (InfectionRatio < manager.FullInfectionRatio) return;

        InfectionRatio = 1f;
        IsFullyInfected = true;
        GiveCurrency(reward.nutrition, reward.moisture);
        onFullyInfected.Invoke();
        manager.NotifyFullyInfected(this);
    }

    private void GiveCurrency(float nutrition, float moisture)
    {
        KTH_CurrencyManager currency = KTH_CurrencyManager.Instance;
        if (currency == null) return;
        currency.Add(KTH_Currency.Nutrition, nutrition * manager.GetGain(KTH_Currency.Nutrition));
        currency.Add(KTH_Currency.Moisture, moisture * manager.GetGain(KTH_Currency.Moisture));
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
        }
        if (healthyPoints.Count == 0) healthyPoints.Add(Vector2.zero);
        samplePoints.AddRange(healthyPoints);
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

    private void OnValidate()
    {
        infectionRange.x = Mathf.Max(0.01f, infectionRange.x);
        infectionRange.y = Mathf.Max(infectionRange.x, infectionRange.y);
    }
}
