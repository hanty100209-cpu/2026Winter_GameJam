using UnityEngine;

/// <summary>냉장고 문에 붙은 제목 글자 하나. 위쪽을 축으로 달랑거리고, 끌어서 옮길 수 있다.</summary>
public class JunTitleMagnet : MonoBehaviour
{
    // 글자가 들어가 있어야 하는 범위 (문 앞면 좌표). 손잡이와 화면 아래로 잘린 곳은 뺀다.
    static readonly Rect DoorArea = Rect.MinMaxRect(0.03f, -0.88f, 1.06f, 1f);
    const float PickHeight = 0.1f;

    [SerializeField] BoxCollider area;

    float restAngle, swing, swingSpeed, height, hoverTime, dragTilt;
    Vector2 position, grab;
    bool dragging, hovered;

    static int dropCount;

    public Collider Area => area;
    public int DropOrder { get; private set; }
    public float BaseHeight { get; set; }
    public float Thickness => area.size.z * transform.localScale.z;

    public bool Hovered
    {
        set
        {
            if (value && !hovered) swingSpeed += swing >= 0f ? 190f : -190f;
            hovered = value;
            hoverTime = 0f;
        }
    }

    public bool Overlaps(JunTitleMagnet other)
    {
        Vector2 gap = position - other.position;
        Vector2 size = (area.size * transform.localScale.x + other.area.size * other.transform.localScale.x) * 0.5f;
        return Mathf.Abs(gap.x) < size.x && Mathf.Abs(gap.y) < size.y;
    }

    /// <summary>위쪽 가운데가 topCenter인 정사각형과 겹치는지.</summary>
    public bool Overlaps(Vector2 topCenter, float size)
    {
        Vector2 half = area.size * transform.localScale.x * 0.5f;
        Vector2 gap = position - topCenter;
        return Mathf.Abs(gap.x) < half.x + size * 0.5f && gap.y > -size && gap.y < half.y * 2f;
    }

    public void SetUp(BoxCollider collider) => area = collider;

    void Awake()
    {
        position = transform.localPosition;
        restAngle = Mathf.DeltaAngle(0f, transform.localEulerAngles.z);
    }

    public void Jiggle(float power) => swingSpeed += Random.Range(0.5f, 1f) * power * (Random.value < 0.5f ? -1f : 1f);

    public void Pick(Vector2 point)
    {
        dragging = true;
        grab = position - point;
    }

    public void DragTo(Vector2 point)
    {
        Vector2 target = point + grab;
        Vector2 size = area.size * transform.localScale.x; // 원점은 글자 위쪽 가운데다.
        target.x = Mathf.Clamp(target.x, DoorArea.xMin + size.x * 0.5f, DoorArea.xMax - size.x * 0.5f);
        target.y = Mathf.Clamp(target.y, DoorArea.yMin + size.y, DoorArea.yMax);
        Vector2 next = Vector2.Lerp(position, target, 1f - Mathf.Exp(-22f * Time.deltaTime));
        // 끄는 쪽의 반대로 아래가 끌려온다.
        float speed = (next.x - position.x) / Mathf.Max(Time.deltaTime, 0.001f);
        dragTilt = Mathf.Clamp(-speed * 22f, -40f, 40f);
        position = next;
    }

    public void Drop()
    {
        dragging = false;
        DropOrder = ++dropCount;
        dragTilt = 0f;
        restAngle = Random.Range(-7f, 7f);
        swingSpeed += 60f;
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.03f);
        float target = dragTilt;
        if (hovered && !dragging)
        {
            hoverTime += dt;
            target = Mathf.Sin(hoverTime * 9f) * 5f; // 올려 두는 동안 조금씩 계속 흔들린다.
        }
        swingSpeed += ((target - swing) * 190f - swingSpeed * 5.5f) * dt;
        swing += swingSpeed * dt;
        height = Mathf.Lerp(height, dragging ? PickHeight : hovered ? BaseHeight + 0.012f : BaseHeight, 1f - Mathf.Exp(-(dragging ? 18f : 30f) * dt));

        transform.localPosition = new Vector3(position.x, position.y, -height);
        transform.localRotation = Quaternion.Euler(0f, 0f, restAngle + swing);
    }
}
