using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>모든 음식이 함께 쓰는 감염 설정과 곰팡이 색을 한곳에서 관리한다. 씬에 하나만 둔다. 감염 속도는 KTH_MyceliumSettings에 있다.</summary>
[DisallowMultipleComponent]
public class KTH_FoodManager : MonoBehaviour
{
    [Header("감염 공통")]
    [Tooltip("이 비율 이상 감염되면 완전 감염으로 처리한다")]
    [SerializeField, Range(0.1f, 1f)] private float fullInfectionRatio = 0.95f;

    [Header("많이 닿을수록 강해지는 감염")]
    [Tooltip("균사가 한 번 더 닿을 때마다 넓어지는 비율. 이미 감염된 부위도 함께 넓어진다")]
    [SerializeField, Min(0f)] private float rangePerContact = 0.15f;
    [Tooltip("이 횟수까지만 강해진다. 감염 속도에도 적용된다")]
    [SerializeField, Min(1)] private int maxContacts = 10;

    [Header("완전 감염 보상")]
    [Tooltip("음식별 영양과 수분. KTH_FoodRewards.csv")]
    [SerializeField] private TextAsset rewardCsv;

    [Header("곰팡이 모습")]
    [SerializeField] private Color moldDark = new Color(0.18f, 0.28f, 0.22f);
    [SerializeField] private Color moldLight = new Color(0.66f, 0.80f, 0.58f);
    [SerializeField] private Color moldEdge = new Color(0.95f, 0.93f, 0.85f);
    [Tooltip("1유닛당 곰팡이 도트 수")]
    [SerializeField, Min(1f)] private float moldPixelsPerUnit = 32f;
    [SerializeField, HideInInspector] private Shader shader;

    private static readonly int MoldDarkId = Shader.PropertyToID("_MoldDark");
    private static readonly int MoldLightId = Shader.PropertyToID("_MoldLight");
    private static readonly int MoldEdgeId = Shader.PropertyToID("_MoldEdge");
    private static readonly int PixelsPerUnitId = Shader.PropertyToID("_PixelsPerUnit");

    private static KTH_FoodManager instance;
    private Material foodMaterial;
    private KTH_FoodRewardTable rewards;
    private KTH_MyceliumNetwork network;
    private KTH_MyceliumSettings myceliumSettings;
    private readonly List<KTH_Food> foods = new List<KTH_Food>();

    /// <summary>씬에 있는 매니저. 음식의 Awake가 먼저 불려도 찾을 수 있다. 없으면 null.</summary>
    public static KTH_FoodManager Instance
    {
        get
        {
            if (instance == null) instance = FindFirstObjectByType<KTH_FoodManager>();
            return instance;
        }
    }

    /// <summary>씬에 켜져 있는 모든 음식.</summary>
    public IReadOnlyList<KTH_Food> Foods => foods;

    /// <summary>음식이 완전히 감염됐을 때.</summary>
    public event Action<KTH_Food> FullyInfected;

    /// <summary>감염 면적이 이 비율을 넘으면 완전 감염이 된다. 즉시 완료 능력이 있으면 그만큼 낮아진다.</summary>
    public float FullInfectionRatio => Mathf.Clamp(1f - GetStat(KTH_MyceliumStat.InstantInfect, 0f), 0.05f, fullInfectionRatio);

    public void Register(KTH_Food food) => foods.Add(food);
    public void Unregister(KTH_Food food) => foods.Remove(food);
    public void NotifyFullyInfected(KTH_Food food) => FullyInfected?.Invoke(food);

    /// <summary>능력이 반영된 재화 획득 배율.</summary>
    public float GetGain(KTH_Currency currency)
    {
        return GetStat(currency == KTH_Currency.Nutrition ? KTH_MyceliumStat.NutritionGain : KTH_MyceliumStat.MoistureGain, 1f);
    }

    private KTH_MyceliumNetwork Network
    {
        get
        {
            if (network == null) network = FindFirstObjectByType<KTH_MyceliumNetwork>();
            return network;
        }
    }

    private float GetStat(KTH_MyceliumStat stat, float baseValue) => Network != null ? Network.Stats.Get(stat, baseValue) : baseValue;

    // 균사가 쓰는 SO를 그대로 읽으므로 플레이 중에 바꾼 속도도 바로 반영된다.
    private KTH_MyceliumSettings MyceliumSettings
    {
        get
        {
            if (myceliumSettings != null) return myceliumSettings;
            if (Network != null) myceliumSettings = Network.Settings;
            if (myceliumSettings == null)
            {
                Debug.LogError("감염 속도를 읽을 KTH_MyceliumSettings를 씬의 KTH_MyceliumNetwork에서 찾지 못해 기본값을 씁니다.", this);
                myceliumSettings = ScriptableObject.CreateInstance<KTH_MyceliumSettings>();
            }
            return myceliumSettings;
        }
    }

    /// <summary>닿은 횟수에 따른 감염 속도 (유닛/초).</summary>
    public float GetSpreadSpeed(int contacts) => MyceliumSettings.InfectionSpreadSpeed * SpeedScale(contacts);

    /// <summary>정해진 범위를 다 채운 뒤 천천히 번지는 속도 (유닛/초).</summary>
    public float GetCreepSpeed(int contacts) => MyceliumSettings.InfectionCreepSpeed * SpeedScale(contacts);

    /// <summary>닿은 횟수에 따른 감염 범위 배율.</summary>
    public float GetRangeScale(int contacts) => 1f + rangePerContact * ExtraContacts(contacts);

    /// <summary>CSV에서 음식의 보상을 찾는다. 없으면 에러를 남기고 보상 없음으로 처리한다.</summary>
    public KTH_FoodReward GetReward(string foodId, Object context)
    {
        if (rewardCsv == null)
        {
            Debug.LogError("KTH_FoodManager의 Reward Csv가 비어 있습니다. 메뉴 KTH > 매니저와 설정 연결하기를 실행하세요.", this);
            return default;
        }
        rewards ??= new KTH_FoodRewardTable(rewardCsv);
        if (rewards.TryGet(foodId, out KTH_FoodReward reward)) return reward;
        Debug.LogError($"{context.name}: 음식 ID '{foodId}'이(가) {rewardCsv.name}.csv에 없습니다. 있는 ID: {string.Join(", ", rewards.Ids)}", context);
        return default;
    }

    private float SpeedScale(int contacts)
    {
        return (1f + MyceliumSettings.InfectionSpeedPerContact * ExtraContacts(contacts)) * GetStat(KTH_MyceliumStat.InfectionSpeed, 1f);
    }

    // 첫 접촉은 기본값 그대로이고, 두 번째 접촉부터 강해진다.
    private int ExtraContacts(int contacts) => Mathf.Clamp(contacts, 1, maxContacts) - 1;

    /// <summary>모든 음식이 공유하는 머티리얼.</summary>
    public Material FoodMaterial
    {
        get
        {
            if (foodMaterial == null)
            {
                foodMaterial = new Material(shader != null ? shader : Shader.Find("KTH/Food Infection"));
                ApplyLook();
            }
            return foodMaterial;
        }
    }

    private void Awake() => gameObject.AddComponent<KTH_FoodPoseGuard>();

    private void Reset()
    {
        shader = Shader.Find("KTH/Food Infection");
    }

    private void OnValidate()
    {
        // 플레이 중에 색을 바꾸면 모든 음식에 바로 반영된다.
        if (foodMaterial != null) ApplyLook();
    }

    private void OnDestroy()
    {
        Destroy(foodMaterial);
    }

    private void ApplyLook()
    {
        foodMaterial.SetColor(MoldDarkId, moldDark);
        foodMaterial.SetColor(MoldLightId, moldLight);
        foodMaterial.SetColor(MoldEdgeId, moldEdge);
        foodMaterial.SetFloat(PixelsPerUnitId, moldPixelsPerUnit);

        // 3D 음식 모델(KTH_FoodInfection3D.shader)은 전역 값을 읽는다. 전역 값은 색 공간이 자동으로 바뀌지 않아 직접 바꿔 넣는다.
        Shader.SetGlobalVector(MoldDarkId, moldDark.linear);
        Shader.SetGlobalVector(MoldLightId, moldLight.linear);
        Shader.SetGlobalVector(MoldEdgeId, moldEdge.linear);
        Shader.SetGlobalFloat(PixelsPerUnitId, moldPixelsPerUnit);
    }
}
