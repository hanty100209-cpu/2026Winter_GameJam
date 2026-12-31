using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// 마디나 줄기를 잡아당겨 균사를 쏘는 입력 처리.
/// 마우스는 어디로든 자유롭게 움직이고, 화살표 길이만 사거리 안으로 제한된다.
/// 뿌리를 얻은 뒤에는, 화살표를 당긴 채 멈춰서 꾹 누르고 있으면 뿌리가 마우스 쪽으로 자란다. 떼면 멈춘다.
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
    private const float GrabGrowth = 1.5f; // 잡을 것이 없을 때 찾는 거리를 한 번에 넓히는 배수

    private LineRenderer shaft;
    private LineRenderer head;
    private LineRenderer circle;
    private Material lineMaterial;

    /// <summary>능력이 반영된 사거리.</summary>
    private float MaxLength => network.Stats.Get(KTH_MyceliumStat.ShootLength, JunBalance.Current.mold.shootLength);

    private bool aiming;
    private Vector2 origin;
    private Vector2 pressPoint;
    private Vector2 direction;
    private float length;
    private float pressTime = float.NegativeInfinity; // 아직 아무것도 잡지 못한 누르기를 시작한 시각
    private float holdTime;      // 화살표를 당긴 채 멈춰 있은 시간
    private Vector2 holdScreen;  // 멈춘 것으로 보고 재기 시작한 마우스 위치 (픽셀)

    /// <summary>발사할 수 있을 만큼 당겨서 화살표가 보이는지.</summary>
    public bool HasArrow => aiming && length >= settings.MinLength;
    public Vector2 Origin => origin;
    public Vector2 Direction => direction;
    public float Length => length;
    /// <summary>강공(뿌리)이 모인 정도 (0~1). 화살표를 당긴 채 멈춰 있는 동안 차오르고, 1이 되면 뿌리가 나간다.</summary>
    public float Charge => HasArrow && network.HasRoot ? Mathf.Clamp01(holdTime / Mathf.Max(0.01f, JunBalance.Current.root.holdTime)) : 0f;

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
        if (network != null) network.EndRoot();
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

        if (!network.Day.CanShoot || Time.timeScale == 0f)
        {
            aiming = false;
            network.EndRoot();
            return;
        }
        if (network.IsRooting)
        {
            if (pointer.press.isPressed) network.AimRoot(mouse);
            else network.EndRoot();
            return;
        }

        if (!aiming)
        {
            bool isOverUI = IsPointerOverUI();
            if (pointer.press.wasPressedThisFrame) pressTime = isOverUI ? float.NegativeInfinity : Time.unscaledTime;
            if (isOverUI || !TryFindGrabPoint(mouse, out Vector2 grabPoint)) return;
            DrawCircle(grabPoint, 0.18f, settings.ArrowColor);
            if (!pointer.press.isPressed || Time.unscaledTime - pressTime > settings.LateGrabTime) return;

            aiming = true;
            pressTime = float.NegativeInfinity;
            origin = grabPoint;
            pressPoint = mouse;
            holdScreen = pointer.position.ReadValue();
            holdTime = 0f;
        }

        UpdateAim(mouse);

        if (!pointer.press.isPressed)
        {
            if (HasArrow) network.Shoot(origin, direction, length); // 너무 짧게 당겼으면 쏘지 않는다
            aiming = false;
            HideLines();
            return;
        }
        if (IsHeldStill(pointer.position.ReadValue()))
        {
            aiming = false;
            network.StartRoot(origin, mouse);
            return;
        }
        DrawAim();
    }

    /// <summary>화살표를 당긴 채 정해진 시간만큼 멈춰 있었는지. 마우스를 움직이면 처음부터 다시 잰다.</summary>
    private bool IsHeldStill(Vector2 screenPoint)
    {
        if (!network.HasRoot) return false;
        JunBalance.RootRules rules = JunBalance.Current.root;
        if (!HasArrow || Vector2.Distance(screenPoint, holdScreen) > rules.holdSlip)
        {
            holdScreen = screenPoint;
            holdTime = 0f;
            return false;
        }
        holdTime += Time.deltaTime;
        return holdTime >= rules.holdTime;
    }

    /// <summary>
    /// 가까운 줄기를 먼저 찾고, 없을 때만 보정 거리까지 조금씩 넓힌다. 처음부터 넓게 찾으면 바로 옆 가지 대신 먼 마디가 잡힌다.
    /// '잔가지 잇기'가 있으면 같은 거리에 줄기가 없을 때 잔가지도 잡는다.
    /// </summary>
    private bool TryFindGrabPoint(Vector2 mouse, out Vector2 grabPoint)
    {
        bool canGrabTwig = network.Stats.Has(KTH_MyceliumStat.TwigGrab);
        float farthest = Mathf.Max(settings.GrabRadius, settings.AssistRadius, settings.AssistScreen * GetViewHeight());
        for (float radius = settings.GrabRadius; ; radius = Mathf.Min(radius * GrabGrowth, farthest))
        {
            if (network.TryFindGrabPoint(mouse, radius, out grabPoint, true)) return true;
            if (canGrabTwig && network.TryFindGrabPoint(mouse, radius, out grabPoint)) return true;
            if (radius >= farthest) return false;
        }
    }

    /// <summary>균사가 있는 평면에서 화면에 담기는 높이 (유닛).</summary>
    private float GetViewHeight()
    {
        if (targetCamera == null) return 0f;
        if (targetCamera.orthographic) return targetCamera.orthographicSize * 2f;
        float distance = Mathf.Abs(network.transform.position.z - targetCamera.transform.position.z);
        return 2f * distance * Mathf.Tan(targetCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
    }

    private void UpdateAim(Vector2 mouse)
    {
        Vector2 pull = mouse - pressPoint;
        direction = (settings.Slingshot ? -pull : pull).normalized;
        length = Mathf.Min(pull.magnitude * settings.PullScale, MaxLength); // 마우스가 아니라 화살표만 제한
    }

    private void DrawAim()
    {
        DrawCircle(origin, MaxLength, settings.RangeColor);
        if (!HasArrow) return;

        Color color = settings.ArrowColor;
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
        line.widthMultiplier = settings.ArrowWidth;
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
