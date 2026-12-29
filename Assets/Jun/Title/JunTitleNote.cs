using UnityEngine;

/// <summary>문에 붙은 설정 포스트잇. 마우스를 올리면 아래쪽이 팔랑 들린다. 누르는 것은 JunTitle이 처리한다.</summary>
public class JunTitleNote : MonoBehaviour
{
    [SerializeField] BoxCollider area;
    [SerializeField] float hoverLift = 24f;

    Quaternion rest;
    float lift, speed;

    public Collider Area => area;
    public bool Hovered { get; set; }
    /// <summary>문에서 떨어진 거리. 자석 글자 위에 얹힐 때 커진다.</summary>
    public float BaseHeight { get; set; }

    void Awake() => rest = transform.localRotation;

    public void Jiggle(float power) => speed += power * 0.8f;

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.03f);
        float target = Hovered ? hoverLift + Mathf.Sin(Time.time * 7f) * 3f : 0f;
        speed += ((target - lift) * 130f - speed * 8f) * dt;
        lift += speed * dt;
        if (lift < 0f)
        {
            lift = 0f; // 문 안쪽으로는 접히지 않는다.
            speed = Mathf.Abs(speed) * 0.2f;
        }
        Vector3 position = transform.localPosition;
        position.z = Mathf.Lerp(position.z, -BaseHeight, 1f - Mathf.Exp(-20f * dt));
        transform.localPosition = position;
        transform.localRotation = rest * Quaternion.Euler(lift, 0f, 0f);
    }
}
