using UnityEngine;

/// <summary>균사의 시작점 모습과 벽 충돌 설정. 성장, 감염, 능력 수치는 JunBalance에 있다.</summary>
[CreateAssetMenu(fileName = "KTH_MyceliumSettings", menuName = "KTH/Mycelium Settings")]
public class KTH_MyceliumSettings : ScriptableObject
{
    [Tooltip("균사가 시작되는 둥근 점의 지름 (픽셀)")]
    [SerializeField, Min(1)] private int nodePixelSize = 5;

    [Header("벽 충돌 (튕기기 노드를 사기 전에는 벽에서 멈춘다)")]
    [Tooltip("벽으로 취급할 레이어. 여러 개를 고를 수 있다")]
    [SerializeField] private LayerMask wallLayers;
    [Tooltip("온 방향에서 이 각도 안쪽으로는 자라지 않는다")]
    [SerializeField, Range(0f, 60f)] private float backExcludeAngle = 40f;
    [Tooltip("벽면에서 최소 이 각도만큼 떨어져 자란다")]
    [SerializeField, Range(0f, 40f)] private float wallExcludeAngle = 12f;
    [SerializeField, Min(0.01f)] private float wallGap = 0.05f;

    public int NodePixelSize => nodePixelSize;
    public LayerMask WallLayers => wallLayers;
    public float BackExcludeAngle => backExcludeAngle;
    public float WallExcludeAngle => wallExcludeAngle;
    public float WallGap => wallGap;
}
