using UnityEngine;

/// <summary>균사의 성장, 곁가지, 마디, 벽 충돌, 감염 속도 수치. 플레이 중에 바꾼 값도 바로 적용되고 저장된다.</summary>
[CreateAssetMenu(fileName = "KTH_MyceliumSettings", menuName = "KTH/Mycelium Settings")]
public class KTH_MyceliumSettings : ScriptableObject
{
    [Header("성장")]
    [SerializeField, Min(0.1f)] private float growSpeed = 5f;
    [Tooltip("점과 점 사이 거리 (최소, 최대)")]
    [SerializeField] private Vector2 stepLength = new Vector2(0.11f, 0.19f);
    [Tooltip("구불거리는 정도")]
    [SerializeField, Range(0f, 1f)] private float wobble = 0.25f;
    [SerializeField, Min(1)] private int mainThickness = 2;
    [Tooltip("균사가 시작되는 둥근 점의 지름 (픽셀)")]
    [SerializeField, Min(1)] private int nodePixelSize = 5;

    [Header("곁가지")]
    [Tooltip("메인 줄기에서 잔가지가 돋을 확률")]
    [SerializeField, Range(0f, 1f)] private float branchChance = 0.17f;
    [Tooltip("잔가지에서 또 잔가지가 돋을 확률")]
    [SerializeField, Range(0f, 1f)] private float subBranchChance = 0.2f;
    [SerializeField, Min(0)] private int maxBranchDepth = 3;

    [Header("마디에서 더 나아가기")]
    [Tooltip("마디마다 이 범위에서 확률이 정해진다 (최소, 최대)")]
    [SerializeField] private Vector2 continueChance = new Vector2(0.2f, 0.6f);
    [Tooltip("자동으로 이어 자랄 때마다 확률에 곱하는 값")]
    [SerializeField, Range(0f, 1f)] private float continueDecay = 0.7f;
    [SerializeField, Min(0.1f)] private float continueLength = 2f;
    [Tooltip("이어 자랄 때 앞 방향에서 벌어질 수 있는 각도")]
    [SerializeField, Range(0f, 90f)] private float continueSpread = 45f;

    [Header("싹틔움 (노드를 사야 생긴다)")]
    [Tooltip("싹이 자라는 길이")]
    [SerializeField, Min(0.1f)] private float sproutLength = 1.5f;

    [Header("자동 성장 (노드를 사야 생긴다)")]
    [Tooltip("자동 성장의 기준 주기 (초). 성장은 끊기지 않고 이어지며, 노드로 주기를 줄이면 그 비율만큼 빨라진다")]
    [SerializeField, Min(0.2f)] private float autoGrowInterval = 3f;

    [Header("폭발적 성장 (노드를 사야 생긴다)")]
    [Tooltip("평소보다 몇 배 길게 자라는지")]
    [SerializeField, Min(1f)] private float burstLengthScale = 2.5f;
    [Tooltip("평소보다 몇 배 빠르게 자라는지")]
    [SerializeField, Min(1f)] private float burstSpeedScale = 3f;

    [Header("음식 추적 (노드를 사야 생긴다)")]
    [Tooltip("1유닛 자라는 동안 음식 쪽으로 꺾을 수 있는 각도")]
    [SerializeField, Min(0f)] private float foodTurnAngle = 120f;

    [Header("포자 (노드를 사야 생긴다)")]
    [Tooltip("날아가는 거리 (최소, 최대)")]
    [SerializeField] private Vector2 sporeDistance = new Vector2(2f, 3.5f);
    [SerializeField, Min(0.1f)] private float sporeSpeed = 6f;
    [Tooltip("터질 때 감염시키고 균사가 뻗는 반지름. 포자 폭발 위력의 기본값")]
    [SerializeField, Min(0.1f)] private float sporeRadius = 0.8f;
    [Tooltip("터질 때 뻗는 균사 가닥 수")]
    [SerializeField, Min(0)] private int sporeThreads = 5;

    [Header("개화 (노드를 사야 생긴다)")]
    [Tooltip("음식 가장자리에서 곰팡이가 터져 나가는 거리. 개화 범위의 기본값")]
    [SerializeField, Min(0.1f)] private float bloomRadius = 1.8f;
    [Tooltip("터질 때 뻗는 균사 가닥 수")]
    [SerializeField, Min(0)] private int bloomThreads = 18;

    [Header("벽 충돌 (꺾임 노드를 사기 전에는 벽에서 멈춘다)")]
    [Tooltip("벽으로 취급할 레이어. 여러 개를 고를 수 있다")]
    [SerializeField] private LayerMask wallLayers;
    [Tooltip("온 방향에서 이 각도 안쪽으로는 자라지 않는다")]
    [SerializeField, Range(0f, 60f)] private float backExcludeAngle = 40f;
    [Tooltip("벽면에서 최소 이 각도만큼 떨어져 자란다")]
    [SerializeField, Range(0f, 40f)] private float wallExcludeAngle = 12f;
    [Tooltip("튕길 때마다 남은 길이에 곱하는 값. 작을수록 튕긴 뒤 짧게 뻗는다")]
    [SerializeField, Range(0f, 1f)] private float bounceLengthScale = 0.5f;
    [SerializeField, Min(0.01f)] private float wallGap = 0.05f;

    [Header("감염 속도")]
    [Tooltip("닿은 뒤 정해진 범위까지 퍼지는 속도 (유닛/초)")]
    [SerializeField, Min(0.01f)] private float infectionSpreadSpeed = 0.5f;
    [Tooltip("정해진 범위까지 퍼진 뒤에도 계속 번지는 느린 속도 (유닛/초). 0이면 거기서 멈춘다")]
    [SerializeField, Min(0f)] private float infectionCreepSpeed = 0.05f;
    [Tooltip("균사가 한 번 더 닿을 때마다 빨라지는 비율. 0.3이면 +30%. 느리게 번지는 속도에도 적용된다")]
    [SerializeField, Min(0f)] private float infectionSpeedPerContact = 0.3f;

    public float GrowSpeed => growSpeed;
    public Vector2 StepLength => stepLength;
    public float Wobble => wobble;
    public int MainThickness => mainThickness;
    public int NodePixelSize => nodePixelSize;
    public float BranchChance => branchChance;
    public float SubBranchChance => subBranchChance;
    public int MaxBranchDepth => maxBranchDepth;
    public Vector2 ContinueChance => continueChance;
    public float ContinueDecay => continueDecay;
    public float ContinueLength => continueLength;
    public float ContinueSpread => continueSpread;
    public LayerMask WallLayers => wallLayers;
    public float BackExcludeAngle => backExcludeAngle;
    public float WallExcludeAngle => wallExcludeAngle;
    public float SproutLength => sproutLength;
    public float AutoGrowInterval => autoGrowInterval;
    public float BurstLengthScale => burstLengthScale;
    public float BurstSpeedScale => burstSpeedScale;
    public float FoodTurnAngle => foodTurnAngle;
    public Vector2 SporeDistance => sporeDistance;
    public float SporeSpeed => sporeSpeed;
    public float SporeRadius => sporeRadius;
    public int SporeThreads => sporeThreads;
    public float BloomRadius => bloomRadius;
    public int BloomThreads => bloomThreads;
    public float BounceLengthScale => bounceLengthScale;
    public float WallGap => wallGap;
    public float InfectionSpreadSpeed => infectionSpreadSpeed;
    public float InfectionCreepSpeed => infectionCreepSpeed;
    public float InfectionSpeedPerContact => infectionSpeedPerContact;

    private void OnValidate()
    {
        sporeDistance.x = Mathf.Max(0f, sporeDistance.x);
        sporeDistance.y = Mathf.Max(sporeDistance.x, sporeDistance.y);
        stepLength.x = Mathf.Max(0.02f, stepLength.x);
        stepLength.y = Mathf.Max(stepLength.x, stepLength.y);
        continueChance.x = Mathf.Clamp01(continueChance.x);
        continueChance.y = Mathf.Clamp(continueChance.y, continueChance.x, 1f);
    }
}
