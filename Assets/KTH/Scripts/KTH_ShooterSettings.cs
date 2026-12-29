using UnityEngine;

/// <summary>균사 발사의 조준과 화살표 수치. 플레이 중에 바꾼 값도 바로 적용되고 저장된다.</summary>
[CreateAssetMenu(fileName = "KTH_ShooterSettings", menuName = "KTH/Shooter Settings")]
public class KTH_ShooterSettings : ScriptableObject
{
    [Header("조준")]
    [Tooltip("켜면 새총처럼 당긴 반대쪽으로, 끄면 마우스 쪽으로 쏜다")]
    [SerializeField] private bool slingshot;
    [SerializeField, Min(0.1f)] private float maxLength = 3.5f;
    [Tooltip("이보다 짧게 당기면 발사를 취소한다")]
    [SerializeField, Min(0f)] private float minLength = 0.25f;
    [Tooltip("당긴 거리 대비 화살표 길이 배율")]
    [SerializeField, Min(0.1f)] private float pullScale = 1.8f;
    [Tooltip("마디나 가지를 잡을 수 있는 거리")]
    [SerializeField, Min(0.01f)] private float grabRadius = 0.4f;
    [Tooltip("조준 보정. 잡을 수 있는 거리 안에 아무것도 없으면 이 거리까지 넓혀 가장 가까운 균사를 잡아 준다. 위의 거리보다 작으면 보정하지 않는다")]
    [SerializeField, Min(0f)] private float assistRadius = 0.7f;
    [Tooltip("균사에 닿기 전에 조금 일찍 눌렀어도, 누른 채로 이 시간(초) 안에 닿으면 잡는다")]
    [SerializeField, Min(0f)] private float lateGrabTime = 0.2f;

    [Header("수분 소모")]
    [Tooltip("화살표 길이 1당 쓰는 수분. 한 발의 소모량은 올림하고, 0이면 수분을 쓰지 않는다")]
    [SerializeField, Min(0f)] private float moisturePerLength = 2f;

    [Header("화살표")]
    [SerializeField] private Color arrowColor = new Color(0.95f, 0.93f, 0.85f);
    [Tooltip("수분이 모자라 쏠 수 없을 때의 화살표 색")]
    [SerializeField] private Color blockedColor = new Color(0.95f, 0.35f, 0.3f);
    [SerializeField] private Color rangeColor = new Color(0.95f, 0.93f, 0.85f, 0.3f);
    [SerializeField, Min(0.005f)] private float arrowWidth = 0.05f;
    [SerializeField, Min(0f)] private float arrowHeadSize = 0.25f;
    [SerializeField] private int sortingOrder = 20;

    public bool Slingshot => slingshot;
    public float MaxLength => maxLength;
    public float MinLength => minLength;
    public float PullScale => pullScale;
    public float GrabRadius => grabRadius;
    public float AssistRadius => assistRadius;
    public float LateGrabTime => lateGrabTime;
    public float MoisturePerLength => moisturePerLength;
    public Color ArrowColor => arrowColor;
    public Color BlockedColor => blockedColor;
    public Color RangeColor => rangeColor;
    public float ArrowWidth => arrowWidth;
    public float ArrowHeadSize => arrowHeadSize;
    public int SortingOrder => sortingOrder;
}
