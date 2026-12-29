using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>모든 음식이 함께 쓰는 감염 설정과 곰팡이 색을 한곳에서 관리한다. 씬에 하나만 둔다. 감염 수치와 보상은 JunBalance에 있다.</summary>
[DisallowMultipleComponent]
public class KTH_FoodManager : MonoBehaviour
{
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
    private KTH_MyceliumNetwork network;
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

    /// <summary>음식 ID마다 감염 속도에 곱하는 배율. 도감의 해석도를 KthLink_HTY가 이어 준다. 비어 있으면 1이다.</summary>
    public Func<string, float> FoodSpeed { get; set; }

    /// <summary>감염 면적이 이 비율을 넘으면 완전 감염이 된다. 즉시 완료 능력이 있으면 그만큼 낮아진다.</summary>
    public float FullInfectionRatio => Mathf.Clamp(1f - GetStat(KTH_MyceliumStat.InstantInfect, 0f), 0.05f, JunBalance.Current.infect.fullRatio);

    public void Register(KTH_Food food) => foods.Add(food);
    public void Unregister(KTH_Food food) => foods.Remove(food);
    public void NotifyFullyInfected(KTH_Food food) => FullyInfected?.Invoke(food);

    /// <summary>감염이 번지는 때인지. 하루가 끝난 뒤나 메뉴를 보는 동안에는 멈춘다.</summary>
    public bool IsRunning => Network == null || Network.Day == null || Network.Day.IsRunning;

    private KTH_MyceliumNetwork Network
    {
        get
        {
            if (network == null) network = FindFirstObjectByType<KTH_MyceliumNetwork>();
            return network;
        }
    }

    private float GetStat(KTH_MyceliumStat stat, float baseValue) => Network != null ? Network.Stats.Get(stat, baseValue) : baseValue;

    private static JunBalance.InfectRules Rules => JunBalance.Current.infect;

    /// <summary>닿은 횟수에 따른 감염 속도 (유닛/초).</summary>
    public float GetSpreadSpeed(int contacts) => Rules.spread * SpeedScale(contacts);

    /// <summary>정해진 범위를 다 채운 뒤 천천히 번지는 속도 (유닛/초).</summary>
    public float GetCreepSpeed(int contacts) => Rules.creep * SpeedScale(contacts) * GetStat(KTH_MyceliumStat.CreepSpeed, 1f);

    /// <summary>닿은 횟수에 따른 감염 범위 배율.</summary>
    public float GetRangeScale(int contacts) => 1f + Rules.rangePerContact * ExtraContacts(contacts);

    private float SpeedScale(int contacts) => (1f + Rules.speedPerContact * ExtraContacts(contacts)) * GetStat(KTH_MyceliumStat.InfectionSpeed, 1f);

    // 첫 접촉은 기본값 그대로이고, 두 번째 접촉부터 강해진다.
    private static int ExtraContacts(int contacts) => Mathf.Clamp(contacts, 1, Mathf.Max(1, Rules.maxContacts)) - 1;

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
