using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// 마디나 가지를 잡아당겨 균사를 쏘는 입력 처리.
/// 마우스는 어디로든 자유롭게 움직이고, 화살표 길이만 사거리 안으로 제한된다.
/// </summary>
public class KTH_MyceliumShooter : MonoBehaviour
{
    [SerializeField] private KTH_MyceliumNetwork network;
    [Tooltip("비어 있으면 Main Camera를 쓴다.")]
    [SerializeField] private Camera targetCamera;

    [Tooltip("조준과 화살표 수치")]
    [SerializeField] private KTH_ShooterSettings settings;
    [SerializeField, HideInInspector] private Shader lineShader;

    private const int CircleSegments = 48;

    private LineRenderer shaft;
    private LineRenderer head;
    private LineRenderer circle;
    private Material lineMaterial;

    /// <summary>업그레이드가 반영된 사거리.</summary>
    private float MaxLength => network.Stats.Get(KTH_MyceliumStat.ShootLength, settings.MaxLength);

    /// <summary>지금 조준한 길이로 쏠 때 쓰는 수분.</summary>
    private int MoistureCost => Mathf.CeilToInt(length * network.Stats.Get(KTH_MyceliumStat.MoistureCost, settings.MoisturePerLength));
    private bool CanPay => KTH_CurrencyManager.Instance.Get(KTH_Currency.Moisture) >= MoistureCost;

    [SerializeField, Min(.1f)] private float rootHoldSeconds = .55f;
    private float aimStarted;
    private bool RootAim => network.RootEnabled && Time.time - aimStarted >= rootHoldSeconds;

    private bool aiming;
    private Vector2 origin;
    private Vector2 pressPoint;
    private Vector2 direction;
    private float length;
    private float pressTime = float.NegativeInfinity; // 아직 아무것도 잡지 못한 누르기를 시작한 시각

    private void Reset()
    {
        network = GetComponentInChildren<KTH_MyceliumNetwork>();
        lineShader = Shader.Find("Sprites/Default");
    }

    private void Awake()
    {
        if (settings == null)
        {
            Debug.LogError($"{name}: KTH_ShooterSettings가 비어 있습니다. 메뉴 KTH > 매니저와 설정 연결하기를 실행하세요.", this);
            enabled = false;
        }
        if (KTH_CurrencyManager.Instance == null)
        {
            Debug.LogError($"{name}: 씬에 KTH_CurrencyManager가 없어 균사를 쏠 수 없습니다. 메뉴 KTH > 매니저와 설정 연결하기를 실행하세요.", this);
            enabled = false;
        }
        if (targetCamera == null) targetCamera = Camera.main;
        lineMaterial = new Material(lineShader != null ? lineShader : Shader.Find("Sprites/Default"));
        shaft = CreateLine("KTH_ArrowShaft", 2, false);
        head = CreateLine("KTH_ArrowHead", 3, false);
        circle = CreateLine("KTH_RangeCircle", CircleSegments, true);
    }

    private void OnDisable()
    {
        aiming = false;
        if (shaft != null) HideLines();
    }

    private void OnDestroy()
    {
        Destroy(lineMaterial);
    }

    private void Update()
    {
        HideLines();
        Pointer pointer = Pointer.current;
        if (pointer == null || !TryGetWorldPoint(pointer.position.ReadValue(), out Vector2 mouse)) return;

        if (!aiming)
        {
            bool isOverUI = IsPointerOverUI();
            if (pointer.press.wasPressedThisFrame) pressTime = isOverUI ? float.NegativeInfinity : Time.unscaledTime;
            if (isOverUI || !TryFindGrabPoint(mouse, out Vector2 grabPoint)) return;
            DrawCircle(grabPoint, 0.18f, settings.ArrowColor);
            if (!pointer.press.isPressed || Time.unscaledTime - pressTime > settings.LateGrabTime) return;

            aiming = true;
            aimStarted = Time.time;
            pressTime = float.NegativeInfinity;
            origin = grabPoint;
            pressPoint = mouse;
        }

        UpdateAim(mouse);

        if (!pointer.press.isPressed)
        {
            aiming = false;
            HideLines();
            TryShoot();
            return;
        }
        DrawAim();
    }

    /// <summary>가까운 균사를 먼저 찾고, 없을 때만 보정 거리까지 넓힌다. 처음부터 넓게 찾으면 바로 옆 가지 대신 먼 마디가 잡힌다.</summary>
    private bool TryFindGrabPoint(Vector2 mouse, out Vector2 grabPoint)
    {
        return TryFindGrabPoint(mouse, settings.GrabRadius, out grabPoint)
            || (settings.AssistRadius > settings.GrabRadius && TryFindGrabPoint(mouse, settings.AssistRadius, out grabPoint));
    }

    // 포자나 음식이 터지며 나온 가지는 네트워크의 가지가 아니라서 따로 찾는다.
    private bool TryFindGrabPoint(Vector2 mouse, float radius, out Vector2 grabPoint)
    {
        return network.TryFindGrabPoint(mouse, radius, out grabPoint)
            || (network.TryGetComponent(out JCY.BranchBurst_JCY burst) && burst.TryFindBranchPoint(mouse, radius, out grabPoint));
    }

    /// <summary>수분을 내고 쏜다. 너무 짧게 당겼거나 수분이 모자라면 쏘지 않는다.</summary>
    private void TryShoot()
    {
        if (length < settings.MinLength) return;
        if (KTH_CurrencyManager.Instance.TrySpend(KTH_Currency.Moisture, MoistureCost)) network.Shoot(origin, direction, length, RootAim);
    }

    private void UpdateAim(Vector2 mouse)
    {
        Vector2 pull = mouse - pressPoint;
        direction = (settings.Slingshot ? -pull : pull).normalized;
        length = Mathf.Min(pull.magnitude * settings.PullScale, MaxLength); // 마우스가 아니라 화살표만 제한
    }

    private void DrawAim()
    {
        Color ring = settings.RangeColor;
        if (network.RootEnabled)
        {
            float charge = Mathf.Clamp01((Time.time - aimStarted) / rootHoldSeconds);
            ring = Color.Lerp(ring, new Color(1f, .64f, .17f, .72f), charge * charge);
        }
        DrawCircle(origin, MaxLength, ring);
        if (length < settings.MinLength) return;

        Color color = !CanPay ? settings.BlockedColor : RootAim ? new Color(1f, 0.64f, 0.17f) : settings.ArrowColor;
        Vector2 end = origin + direction * length;
        SetPoint(shaft, 0, origin);
        SetPoint(shaft, 1, end);
        Show(shaft, color);

        SetPoint(head, 0, end + Rotate(direction, 150f) * settings.ArrowHeadSize);
        SetPoint(head, 1, end);
        SetPoint(head, 2, end + Rotate(direction, -150f) * settings.ArrowHeadSize);
        Show(head, color);
    }

    private void DrawCircle(Vector2 center, float radius, Color color)
    {
        for (int i = 0; i < CircleSegments; i++)
        {
            float angle = i * 360f / CircleSegments;
            SetPoint(circle, i, center + Rotate(Vector2.right, angle) * radius);
        }
        Show(circle, color);
    }

    // 설정을 그릴 때마다 읽어서, 플레이 중에 바꾼 값이 바로 보이게 한다.
    private void Show(LineRenderer line, Color color)
    {
        line.startColor = line.endColor = color;
        line.widthMultiplier = settings.ArrowWidth * (line != circle && RootAim ? 2.2f : 1f);
        line.sortingOrder = settings.SortingOrder;
        line.enabled = true;
    }

    private void HideLines()
    {
        shaft.enabled = head.enabled = circle.enabled = false;
    }

    /// <summary>원근/직교 카메라 모두에서 균사가 있는 평면 위의 좌표를 구한다.</summary>
    private bool TryGetWorldPoint(Vector2 screenPoint, out Vector2 world)
    {
        world = Vector2.zero;
        if (targetCamera == null) return false;

        var plane = new Plane(Vector3.forward, network.transform.position);
        Ray ray = targetCamera.ScreenPointToRay(screenPoint);
        if (!plane.Raycast(ray, out float distance)) return false;
        world = ray.GetPoint(distance);
        return true;
    }

    private static bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    private void SetPoint(LineRenderer line, int index, Vector2 point)
    {
        line.SetPosition(index, new Vector3(point.x, point.y, network.transform.position.z));
    }

    private static Vector2 Rotate(Vector2 vector, float degrees)
    {
        return Quaternion.Euler(0f, 0f, degrees) * vector;
    }

    private LineRenderer CreateLine(string lineName, int pointCount, bool loop)
    {
        var lineObject = new GameObject(lineName);
        lineObject.transform.SetParent(transform, false);
        var line = lineObject.AddComponent<LineRenderer>();
        line.sharedMaterial = lineMaterial;
        line.useWorldSpace = true;
        line.loop = loop;
        line.positionCount = pointCount;
        line.enabled = false;
        return line;
    }
}
